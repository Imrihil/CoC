namespace CoC.Game;

// drawing the map, saying who starts where, and opening play on it
public sealed partial class GameState
{
    /// <summary>All the player colors in the order of their turns; those who play take theirs in it.</summary>
    public IReadOnlyList<PlayerColor> Seating => _seating;

    /// <summary>Puts the color where the other one is, moving those between along by one.</summary>
    public bool MoveSeat(PlayerColor color, PlayerColor to)
    {
        var (from, at) = (_seating.IndexOf(color), _seating.IndexOf(to));
        if (Phase != GamePhase.MapSetup || from < 0 || at < 0 || from == at)
        {
            return false;
        }

        _seating.RemoveAt(from);
        _seating.Insert(at, color);
        Notify();
        return true;
    }

    // for a save: a color twice or the barbarians make it ignored; a save from before there were eight
    // colors holds only the four there were, and the rest take their seats after them
    internal void RestoreSeating(IReadOnlyList<PlayerColor> seating)
    {
        if (seating.Distinct().Count() != seating.Count || seating.Any(color => !_seating.Contains(color)))
        {
            return;
        }

        var rest = _seating.Where(color => !seating.Contains(color)).ToList();
        _seating.Clear();
        _seating.AddRange(seating);
        _seating.AddRange(rest);
    }

    /// <summary>Turns the map by quarters, clockwise for positive numbers; chosen while the map is drawn.</summary>
    public bool Rotate(int quarters)
    {
        if (Phase != GamePhase.MapSetup || quarters % 4 == 0)
        {
            return false;
        }

        RestoreTurns(Turns + quarters % 4);
        Notify();
        return true;
    }

    // for a save too, which holds it in every phase
    internal void RestoreTurns(int turns) => Turns = (turns % 4 + 4) % 4;

    /// <summary>What stands on every starting field.</summary>
    public StartingSet StartingSet { get; private set; } = new();

    /// <summary>The fields a player starts on, in the order they were chosen; only while the map is drawn.</summary>
    public IReadOnlyList<HexCoord> StartFields(PlayerColor color) =>
        [.. _starts.Where(s => s.Value == color).Select(s => s.Key)];

    public bool CanAcceptMap => Phase == GamePhase.MapSetup && Players.Count >= MinPlayers;

    /// <summary>Changes the map size, keeping the fields that still fit and what stands on them.</summary>
    public bool Resize(int width, int height)
    {
        if (Phase != GamePhase.MapSetup)
        {
            return false;
        }

        var previous = _hexes;
        Build(width, height);

        foreach (var old in previous.Where(old => Contains(old.Coord)))
        {
            Copy(old, this[old.Coord]);
        }

        foreach (var coord in _starts.Keys.Where(coord => !Contains(coord)).ToList())
        {
            _starts.Remove(coord);
        }

        // what a cut-off field had goes to the ones chosen after it
        DrawStartingPieces();

        Notify();
        return true;
    }

    public bool Paint(HexCoord coord, Terrain terrain)
    {
        var hex = this[coord];
        if (Phase != GamePhase.MapSetup || hex.Terrain == terrain)
        {
            return false;
        }

        hex.Terrain = terrain;
        if (terrain == Terrain.None)
        {
            hex.IsStartTile = false;
        }

        // a game starts on land only
        if ((!hex.IsLand && _starts.Remove(coord)) || Scenario is not null)
        {
            DrawStartingPieces();
        }

        return Touch(hex);
    }

    /// <summary>
    /// Leaves the terrain of the map to be drawn as the players explore it, except on the starting tiles, on the
    /// open sea and on the fields chosen to start on.
    /// </summary>
    public bool LeaveUnknown()
    {
        if (!CanLeaveUnknown)
        {
            return false;
        }

        foreach (var hex in ToLeave().ToList())
        {
            hex.Terrain = Terrain.Unknown;
            hex.Version++;
        }

        Notify();
        return true;
    }

    /// <summary>Whether there is a field whose terrain <see cref="LeaveUnknown"/> would take away.</summary>
    public bool CanLeaveUnknown => Phase == GamePhase.MapSetup && ToLeave().Any();

    private IEnumerable<Hex> ToLeave() => _hexes.Where(h =>
        h.IsField && h.Terrain is not (Terrain.Unknown or Terrain.Water) && !h.IsStartTile
        && !_starts.ContainsKey(h.Coord));

    /// <summary>
    /// Makes a land field one a player starts on, or takes that away when it already is theirs. Whoever has such a
    /// field is in the game, and every one of them gets the same <see cref="StartingSet"/>.
    /// </summary>
    public bool ToggleStartField(HexCoord coord, PlayerColor color)
    {
        var hex = this[coord];
        if (Phase != GamePhase.MapSetup || color == PlayerColor.Barbarians)
        {
            return false;
        }

        if (_starts.TryGetValue(coord, out var owner))
        {
            if (owner != color)
            {
                return false;
            }

            _starts.Remove(coord);
        }
        else if (!hex.IsLand || !CanAddStartField(color))
        {
            return false;
        }
        else
        {
            _starts[coord] = color;
        }

        DrawStartingPieces();
        ProposeCivilizations();
        Notify();
        return true;
    }

    /// <summary>
    /// How many fields a color can start on when pieces are limited: one for each settlement in the box, or without a
    /// settlement one for each settler.
    /// </summary>
    public static int MostStartFields(StartingSet set) =>
        set.Settlement
            ? Box.Count(PlayerColor.Blue, CityElement.Settlement)
            : Box.Count(PlayerColor.Blue, UnitType.Settler);

    public bool CanAddStartField(PlayerColor color) =>
        !LimitedPieces || StartFields(color).Count < MostStartFields(StartingSet);

    public bool CanSetStartingSet(StartingSet set) =>
        Phase == GamePhase.MapSetup && IsPossible(set) && (!LimitedPieces || StartFieldsFit(set));

    // somebody has to be there to found or to hold a city: one settler at most, and no more army than a field holds
    private static bool IsPossible(StartingSet set) =>
        (set.Settlement || set.Settlers > 0)
        && set.Settlers is 0 or 1 && set is { Infantry: >= 0, Cavalry: >= 0, Elephants: >= 0 }
        && set.ArmySize() <= ArmyLimit;

    private bool StartFieldsFit(StartingSet set) =>
        _starts.Values.GroupBy(color => color).All(fields => fields.Count() <= MostStartFields(set));

    public bool SetStartingSet(StartingSet set)
    {
        if (set == StartingSet || !CanSetStartingSet(set))
        {
            return false;
        }

        StartingSet = set;
        DrawStartingPieces();
        Notify();
        return true;
    }

    /// <summary>
    /// Replaces the map with the rulebook's table for that many players, its unexplored fields still to be drawn.
    /// Colors already in the game get its starting fields first, others as needed.
    /// </summary>
    public bool UseStandardMap(int players)
    {
        if (Phase != GamePhase.MapSetup || players < MinPlayers || players > MaxPlayers)
        {
            return false;
        }

        Scenario = null;
        LayStandardMap(SeatedColors(players));
        ProposeCivilizations();
        Notify();
        return true;
    }

    /// <summary>
    /// Whether the map's shape or its starting fields are those of no standard table, so that laying one would lose
    /// them. Terrain does not count, and an empty map has nothing to lose.
    /// </summary>
    public bool IsCustomMap =>
        _hexes.Any(h => h.IsField) && !IsLikeScenario()
        && !Enumerable.Range(MinPlayers, MaxPlayers - MinPlayers + 1).Any(players => IsLike(StandardMap.For(players)));

    // the same fields, and the same seats taken by colors in the order they take them
    private bool IsLike(StandardMap.Layout layout)
    {
        var seats = layout.Seats.ToList();
        var colors = StandardMap.SeatOrder.Where(_starts.ContainsValue).ToList();
        return _starts.Count == seats.Count && colors.Count == seats.Count
            && seats.Zip(colors).All(s => _starts.TryGetValue(s.First, out var owner) && owner == s.Second)
            && _hexes.Where(h => h.IsField).Select(h => h.Coord).ToHashSet().SetEquals(layout.Fields.Select(f => f.Coord));
    }

    /// <summary>Whether there is a field on the map to take away; a starting field is always one.</summary>
    public bool CanClearMap => Phase == GamePhase.MapSetup && _hexes.Any(h => h.IsField);

    /// <summary>Takes every field away, to draw a map from nothing.</summary>
    public bool ClearMap()
    {
        if (!CanClearMap)
        {
            return false;
        }

        _starts.Clear();
        Scenario = null;
        Build(Width, Height);
        Notify();
        return true;
    }

    /// <summary>With something to draw with, the first player is drawn; without, the seating order decides.</summary>
    public bool AcceptMap(Random? draw = null) => CanAcceptMap && Play(draw);

    // AcceptMap without asking for starting fields, for tests that set a table up their own way
    internal bool Play(Random? draw = null)
    {
        if (Phase != GamePhase.MapSetup)
        {
            return false;
        }

        // the solo rules play with the wonders lying open
        if (HasIbo)
        {
            Variants = Variants with { SharedWonders = true };
        }

        // while the map is drawn, the starting fields still tell who plays
        DealCivilizations(draw);
        ShapeStartTiles(dealt: true);
        EnterPlay();
        Trim();
        NoteHomes();
        if (Variants.AlternativeHistory)
        {
            DealLeaders(draw ?? Lots);
        }

        if (draw is not null)
        {
            DrawFirstPlayer(draw);
        }

        SetUpIbos();
        NoteSetup();
        ConstructAtSetup();
        Notify();
        return true;
    }

    // what everybody starts with, written as it would be had it been done in play: the cities, the units, the cards
    private void NoteSetup()
    {
        foreach (var player in TurnOrder)
        {
            var cities = CityHexes(player).OrderBy(h => h.CityNumber).ToList();
            var camps = _hexes.Where(h => h.Units.Keys.Any(unit => unit.Color == player)).Except(cities);
            foreach (var field in cities.Concat(camps))
            {
                var city = cities.Contains(field) ? StoredCityName(field.Coord) : null;
                if (city is not null)
                {
                    Write(player, null, new(LogCode.FoundsCity, city), []);
                }

                var units = field.Units.Where(unit => unit.Key.Color == player)
                    .OrderBy(unit => unit.Key.Type)
                    .Select(unit => Some(unit.Value, unit.Key.Type))
                    .ToList();
                if (units.Count > 0)
                {
                    LogText recruited = new(LogCode.Recruits, LogText.List(LogCode.Commas, units));
                    Write(player, null, city is null ? recruited : new(LogCode.Dots, city, recruited), []);
                }
            }

            if (Variants.AlternativeHistory)
            {
                var leaders = LeadersOf(player).Select(leader => (object)leader.Leader);
                Write(player, null,
                    new(LogCode.AlternativeLeaders, LogText.List(LogCode.Commas, leaders)), []);
            }

            if (Cards is not null)
            {
                Write(player, null,
                    Drawn(player, new LogText(LogCode.GameStart), StartingCards(player)), []);
            }
        }
    }

    // one action and one objective; a scenario's advances were never taken up in play, so what that would have
    // brought is dealt with them, to those who take such cards
    private CardKind[] StartingCards(PlayerColor player) =>
    [
        CardKind.Action, CardKind.Objective,
        .. IsIbo(player) ? [] : ScenarioStartOf(player)?.Advances.SelectMany(DrawnWith) ?? [],
    ];

    // where each player starts, noted once the map has its final fields
    private void NoteHomes()
    {
        foreach (var player in Players)
        {
            var home = CityHexes(player).OrderBy(h => h.CityNumber).FirstOrDefault()
                       ?? _hexes.FirstOrDefault(h => h.Units.ContainsKey((player, UnitType.Settler)));
            if (home is not null)
            {
                Turn.Homes[player] = home.Coord;
            }
        }
    }

    // apart from AcceptMap for a save, whose coordinates have to hold until everything is in place
    internal void EnterPlay()
    {
        // whoever has a field to start on is in the game; a table set up without any, as tests do, keeps everybody
        if (_starts.Count > 0)
        {
            _players.Clear();
            _players.UnionWith(_starts.Values);
        }

        Phase = GamePhase.Play;
        GiveStartingAdvances();
        StartTurns();
        NumberCities();
        // the pieces stay, and where they were put has done its job
        _starts.Clear();
        // a scenario map is known from the start, rivers and all: only what was left unknown by hand lies face down
        foreach (var hex in _hexes)
        {
            hex.IsHidden = hex.IsField && (Scenario is null || hex.Terrain == Terrain.Unknown);
            hex.Version++;
        }

        // the starting tiles and the open sea lie face up, and so does a tile something already stands on
        foreach (var hex in _hexes.Where(hex => hex.IsStartTile || !hex.IsEmpty || IsOpenSea(hex)).ToList())
        {
            if (hex.IsHidden)
            {
                Explore(hex.Coord);
            }
        }
    }

    // a tile that is water all over has nothing to be drawn; one with a painted piece of sea still has
    private bool IsOpenSea(Hex hex) =>
        hex.Terrain == Terrain.Water && TileOf(hex.Coord).All(at => this[at].Terrain == Terrain.Water);

    /// <summary>
    /// The rows and columns without a single field go, so that play has no dead margins. Gaps inside the map stay:
    /// closing them would put fields next to each other that are not.
    /// </summary>
    internal void Trim()
    {
        var fields = _hexes.Where(hex => hex.IsField).ToList();
        if (fields.Count == 0)
        {
            return;
        }

        // how far right a field stands, in half fields: odd rows are shifted by one
        static int Across(HexCoord coord) => 2 * coord.Column + coord.Row % 2;

        var top = fields.Min(hex => hex.Coord.Row);
        var left = fields.Min(hex => Across(hex.Coord));
        var right = fields.Max(hex => Across(hex.Coord));
        var bottom = fields.Max(hex => hex.Coord.Row);

        // Moving the rows up by an odd number changes which of them are shifted, so the columns have to move by
        // an odd number of half fields too, or the map would fall out of shape.
        if ((left - top) % 2 != 0)
        {
            left--;
        }

        // that half step can ask for one column more than the widest map has: then an empty row stays on top
        if ((right - left) / 2 >= MaxSize)
        {
            top--;
            left++;
        }

        Build((right - left) / 2 + 1, bottom - top + 1);
        foreach (var old in fields)
        {
            Copy(old, this[new HexCoord((Across(old.Coord) - left) / 2, old.Coord.Row - top)]);
        }
    }

    /// <summary>
    /// Starts over on the scenario that was played, or else on the rulebook's table for as many players as there
    /// were, keeping who they are, what they start with and whether pieces are limited.
    /// </summary>
    public void Reset()
    {
        var colors = SeatedColors(Players.Count >= MinPlayers ? Players.Count : 4);
        Phase = GamePhase.MapSetup;
        Turn = new TurnState();
        _stock.Clear();
        _advances.Clear();
        if (Scenario is { } scenario)
        {
            LayScenarioAgain(scenario);
        }
        else
        {
            LayStandardMap(colors);
        }

        Notify();
    }

    // a table the app lays has the turns go clockwise round it, as the rulebook has them; the one who sat first of
    // those playing stays first. On a map drawn or changed by hand the order is the one chosen
    private void SeatClockwise()
    {
        var spots = _starts.ToDictionary(start => start.Value, start => start.Key.Middle());
        var (x, y) = (spots.Values.Average(spot => spot.X), spots.Values.Average(spot => spot.Y));
        var round = spots.OrderBy(spot => Math.Atan2(spot.Value.Y - y, spot.Value.X - x))
            .Select(spot => spot.Key)
            .ToList();
        var first = round.IndexOf(_seating.First(round.Contains));
        List<PlayerColor> seating = [.. round.Skip(first), .. round.Take(first), .. _seating.Except(round)];
        _seating.Clear();
        _seating.AddRange(seating);
    }

    // the colors in the game, then others until there are that many, in the order they take the seats
    private List<PlayerColor> SeatedColors(int players)
    {
        var chosen = StandardMap.SeatOrder.OrderByDescending(Plays).Take(players).ToList();
        return [.. StandardMap.SeatOrder.Where(chosen.Contains)];
    }

    private void LayStandardMap(IReadOnlyCollection<PlayerColor> colors)
    {
        var layout = StandardMap.For(colors.Count);
        _starts.Clear();
        Build(layout.Width, layout.Height);
        foreach (var field in layout.Fields)
        {
            var hex = this[field.Coord];
            hex.Terrain = field.Terrain;
            hex.IsStartTile = field.IsStartTile;
        }

        foreach (var (color, seat) in colors.Zip(layout.Seats))
        {
            _starts[seat] = color;
        }

        SeatClockwise();
        DrawStartingPieces();
        _division = Tiling.Divide(_hexes);
    }

    // While the map is drawn the only pieces on it show the starting fields, so they are redone as a whole.
    private void DrawStartingPieces()
    {
        foreach (var hex in _hexes.Where(hex => !hex.IsEmpty))
        {
            hex.MutableCityElements.Clear();
            hex.MutableUnits.Clear();
            hex.Mood = Mood.None;
            hex.PortSide = null;
            hex.Version++;
        }

        // the short game starts with a settler more
        var more = Variants.Length == GameLength.Short ? 1 : 0;

        // with limited pieces a color's units go to its fields in the order chosen, as long as the box has them
        var given = new Dictionary<(PlayerColor Color, UnitType Type), int>();
        foreach (var (coord, color) in _starts)
        {
            var hex = this[coord];
            if (ScenarioStartOf(color) is { } start)
            {
                // a scenario capital of three: the settlement, its fortress and the building of its board,
                // happy, with its army and a settler; a ship lies on the water next to it
                hex.MutableCityElements[CityElement.Settlement] = color;
                hex.MutableCityElements[CityElement.Fortress] = color;
                hex.MutableCityElements[start.Building] = color;
                hex.Mood = Mood.Happy;
                var seas = SeasNextTo(coord);
                if (start.Building == CityElement.Port && seas.Count > 0)
                {
                    hex.PortSide = SideTowards(coord, seas[0]);
                }

                Place(UnitType.Settler, 1 + more);
                Place(UnitType.Infantry, start.Infantry);
                Place(UnitType.Cavalry, start.Cavalry);
                Place(UnitType.Elephant, start.Elephants);
                if (start.Ships > 0 && seas.Count > 0)
                {
                    var shipHex = this[seas[0]];
                    shipHex.MutableUnits[(color, UnitType.Ship)] =
                        shipHex.Units.GetValueOrDefault((color, UnitType.Ship)) + start.Ships;
                    shipHex.Version++;
                }

                hex.Version++;
                continue;
            }

            if (StartingSet.Settlement)
            {
                hex.MutableCityElements[CityElement.Settlement] = color;
                // a city one starts with is a happy one
                hex.Mood = Mood.Happy;
            }

            Place(UnitType.Settler, StartingSet.Settlers + more);
            Place(UnitType.Infantry, StartingSet.Infantry);
            Place(UnitType.Cavalry, StartingSet.Cavalry);
            Place(UnitType.Elephant, StartingSet.Elephants);
            hex.Version++;

            void Place(UnitType type, int wanted)
            {
                var gone = given.GetValueOrDefault((color, type));
                var count = LimitedPieces ? Math.Min(wanted, Box.Count(color, type) - gone) : wanted;
                if (count > 0)
                {
                    hex.MutableUnits[(color, type)] = count;
                    given[(color, type)] = gone + count;
                }
            }
        }
    }

    internal IEnumerable<(PlayerColor Color, HexCoord Coord)> Starts => _starts.Select(s => (s.Value, s.Key));

    // for a save, which keeps it through play so that starting over has it again
    internal bool TryRestoreStartingSet(StartingSet set)
    {
        // an earlier version let infantry stand there on its own
        if (!set.Settlement && set.Settlers == 0)
        {
            set = set with { Settlement = true };
        }

        // and more than one settler on a field
        if (set.Settlers > 1)
        {
            set = set with { Settlers = 1 };
        }

        if (!IsPossible(set))
        {
            return false;
        }

        StartingSet = set;
        return true;
    }

    // for a save: the terrain goes in first
    internal bool TryRestoreStartFields(IEnumerable<(PlayerColor Color, HexCoord Coord)> fields)
    {
        foreach (var (color, coord) in fields)
        {
            if (color == PlayerColor.Barbarians || !Contains(coord) || !this[coord].IsLand || !_starts.TryAdd(coord, color))
            {
                return false;
            }
        }

        DrawStartingPieces();
        return true;
    }

    // for a save in play: who was in it
    internal void RestorePlayers(IEnumerable<PlayerColor> colors)
    {
        var playing = colors.Where(color => color != PlayerColor.Barbarians).Distinct().ToList();

        // a list too short to play with is ignored: everybody plays
        if (Phase == GamePhase.Play && playing.Count >= MinPlayers)
        {
            _players.Clear();
            _players.UnionWith(playing);
        }
    }

    private static void Copy(Hex from, Hex to)
    {
        to.Terrain = from.Terrain;
        to.IsStartTile = from.IsStartTile;
        to.IsHidden = from.IsHidden;
        to.IsBarren = from.IsBarren;
        to.Mood = from.Mood;
        to.MutableWonders.Clear();
        to.MutableWonders.AddRange(from.MutableWonders);
        to.PortSide = from.PortSide;
        to.CityNumber = from.CityNumber;
        to.CityFounder = from.CityFounder;

        foreach (var (element, color) in from.CityElements)
        {
            to.MutableCityElements[element] = color;
        }

        foreach (var (unit, count) in from.Units)
        {
            to.MutableUnits[unit] = count;
        }
    }
}
