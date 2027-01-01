namespace CoC.Game;

/// <summary>
/// The whole table: the map, everything standing on it and the game played on it, split by subject over the
/// GameState.*.cs files. The placement limits: terrain is editable during map setup only, play starts once every player
/// has a starting field, on the map trimmed to its fields, with the tiles nobody starts on face down; nothing can be
/// put on a field before its tile is uncovered, city things stay on land, every wonder exists at most once, barbarians
/// own no city element but the settlement, the city rules of <see cref="CheckToggleCityElement"/>, the unit limits of
/// <see cref="CheckAddUnit"/>, and, when <see cref="LimitedPieces"/> is on, the piece counts of the box.
/// Every mutating method returns false (and changes nothing) when the change is not allowed.
/// </summary>
public sealed partial class GameState
{
    public const int MinSize = 3;
    public const int MaxSize = 40;

    /// <summary>Military units that fit on a land field.</summary>
    public const int ArmyLimit = 4;

    /// <summary>The same for the army of Xerxes, with him in it.</summary>
    public const int XerxesArmyLimit = 5;

    /// <summary>How many military units of the player fit on a field, with their leader among them or without.</summary>
    public int ArmyCap(PlayerColor color, bool leaderThere) =>
        leaderThere && LeaderOnMap(color) == Leader.Xerxes ? XerxesArmyLimit : ArmyLimit;

    /// <summary>The limit for what stands on the field now.</summary>
    public int ArmyLimitOn(Hex hex) =>
        hex.Units.Keys.Where(u => u.Type == UnitType.Leader)
            .Select(u => ArmyCap(u.Color, true))
            .DefaultIfEmpty(ArmyLimit)
            .Max();

    /// <summary>Settlers that fit on a field: all a player has in the box.</summary>
    public const int SettlerLimit = 4;

    /// <summary>Land units one ship can carry.</summary>
    public const int ShipCapacity = 2;

    /// <summary>Places around a settlement, for buildings and the wonder.</summary>
    public const int CitySlots = 4;

    /// <summary>The top of a resource track on a player's board.</summary>
    public const int ResourceLimit = 7;

    /// <summary>The most food a player keeps without storage.</summary>
    public const int FoodWithoutStorage = 2;

    /// <summary>The most ideas a player keeps with dogma.</summary>
    public const int IdeasWithDogma = 2;

    /// <summary>Where the food marker is put when the game starts; the other tracks are on nothing.</summary>
    public const int StartingFood = 2;

    /// <summary>Fewest player colors in a game; the barbarians come on top of them.</summary>
    public const int MinPlayers = 2;

    /// <summary>Most player colors in a game.</summary>
    public const int MaxPlayers = 8;

    // who is in the game once play has started; while the map is drawn it is whoever has a field to start on
    private readonly SortedSet<PlayerColor> _players =
        [PlayerColor.Blue, PlayerColor.Red, PlayerColor.Purple, PlayerColor.Yellow];

    // only what was changed during play; the rest is still what one starts with
    private readonly Dictionary<(PlayerColor Color, Resource Resource), int> _stock = [];

    // who has which advance, during play
    private readonly SortedSet<(PlayerColor Color, Advance Advance)> _advances = [];

    // the fields players start on, and whose each one is, in the order they were chosen; only while the map is drawn
    private readonly OrderedDictionary<HexCoord, PlayerColor> _starts = [];

    // the map, row by row
    private Hex[] _hexes = [];

    // clockwise round the standard table for four
    private readonly List<PlayerColor> _seating =
    [
        PlayerColor.Blue, PlayerColor.Red, PlayerColor.Purple, PlayerColor.Yellow,
        PlayerColor.Green, PlayerColor.Orange, PlayerColor.Pink, PlayerColor.Cyan,
    ];

    /// <summary>A map of that size without a single field.</summary>
    public GameState(int width, int height)
    {
        Build(width, height);
        Changed += ForgetUndo;
    }

    /// <summary>A new game: the table for four players, ready to have its unexplored fields drawn.</summary>
    public static GameState Standard()
    {
        var game = new GameState(MinSize, MinSize);
        game.LayStandardMap(StandardMap.SeatOrder.Take(4).ToList());
        return game;
    }

    /// <summary>Raised after every change of the table.</summary>
    public event Action? Changed;

    // tells of a change; in the middle of an action nothing is told until all of it is done
    private void Notify()
    {
        if (!_acting)
        {
            Changed?.Invoke();
        }
    }

    public int Width { get; private set; }

    public int Height { get; private set; }

    public GamePhase Phase { get; private set; } = GamePhase.MapSetup;

    /// <summary>
    /// How many quarters the map is turned clockwise on screen, 0 to 3. It is only how the table is looked at: the
    /// fields, their coordinates and their neighbours stay as they are.
    /// </summary>
    public int Turns { get; private set; }

    /// <summary>Whether only as many pieces can stand on the map as the <see cref="Box"/> holds.</summary>
    public bool LimitedPieces { get; private set; } = true;

    /// <summary>
    /// The player colors taking part: while the map is drawn those with a field to start on. The barbarians are not
    /// among them, they are always there.
    /// </summary>
    public IReadOnlyCollection<PlayerColor> Players =>
        Phase == GamePhase.MapSetup ? new SortedSet<PlayerColor>(_starts.Values) : _players;

    public bool Plays(PlayerColor color) => color == PlayerColor.Barbarians || Players.Contains(color);

    /// <summary>
    /// The color to act for: the wanted one if it plays, else the first player, else the barbarians, as on a map
    /// with no starting field yet.
    /// </summary>
    public PlayerColor Playing(PlayerColor wanted) =>
        Plays(wanted) ? wanted : Players.DefaultIfEmpty(PlayerColor.Barbarians).First();

    /// <summary>All fields, row by row.</summary>
    public IReadOnlyList<Hex> Hexes => _hexes;

    public Hex this[HexCoord coord] =>
        Contains(coord)
            ? _hexes[coord.Row * Width + coord.Column]
            : throw new ArgumentOutOfRangeException(nameof(coord), coord, "Field is outside the map.");

    public bool Contains(HexCoord coord) =>
        coord.Column >= 0 && coord.Column < Width && coord.Row >= 0 && coord.Row < Height;

    /// <summary>The limits can be put on only while no color has more starting fields than they allow.</summary>
    public bool CanSetLimitedPieces(bool limited) =>
        Phase == GamePhase.MapSetup && (!limited || StartFieldsFit(StartingSet));

    /// <summary>Chosen together with the map, before play starts.</summary>
    public bool SetLimitedPieces(bool limited)
    {
        if (LimitedPieces == limited || !CanSetLimitedPieces(limited))
        {
            return false;
        }

        LimitedPieces = limited;
        DrawStartingPieces();
        Notify();
        return true;
    }

    public bool HasPieceLeft(PlayerColor color, UnitType type) => !BoxLacks(color, type, 1);

    // whether the box does not hold that many more of the kind
    private bool BoxLacks(PlayerColor color, UnitType type, int more) =>
        LimitedPieces && OnMap(color, type) + more > Box.Count(color, type);

    public bool HasPieceLeft(PlayerColor color, CityElement element) =>
        !LimitedPieces
        || _hexes.Count(h => h.CityElements.TryGetValue(element, out var owner) && owner == color)
        // a rune stone is an obelisk put aside
        + (element == CityElement.Obelisk ? Turn.Runestones.Count(c => c == color) : 0)
        + Turn.Buried.Count(b => b.Color == color && b.Element == element)
        // what lies on the scale of an IBO is out of the supply too
        + IboScale(color).Count(piece => piece?.Element == element)
        < Box.Count(color, element);

    /// <summary>
    /// Whose field it is: the owner of its settlement before anyone else, then of whatever else of a color stands
    /// there. A field with nothing of anybody is the barbarians'.
    /// </summary>
    public PlayerColor ColorOf(HexCoord coord)
    {
        var hex = this[coord];
        if (hex.CityOwner is { } settled)
        {
            return settled;
        }

        if (hex.Units.Count > 0)
        {
            return hex.Units.Keys.First().Color;
        }

        // only an edited save has a building or a wonder without a settlement
        return hex.CityElements.Count > 0
            ? hex.CityElements.Values.First()
            : hex.Wonders.Count > 0 ? hex.Wonders[0].Color : PlayerColor.Barbarians;
    }

    private bool Touch(Hex hex)
    {
        hex.Version++;
        Notify();
        return true;
    }

    private void Build(int width, int height)
    {
        Width = Math.Clamp(width, MinSize, MaxSize);
        Height = Math.Clamp(height, MinSize, MaxSize);
        _hexes = new Hex[Width * Height];

        for (var row = 0; row < Height; row++)
        {
            for (var column = 0; column < Width; column++)
            {
                _hexes[row * Width + column] = new Hex(new HexCoord(column, row));
            }
        }
    }
}
