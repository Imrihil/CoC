namespace CoC.Game;

/// <summary>The sides of a field, in the order <see cref="HexCoord.Neighbours"/> goes through them.</summary>
public enum HexSide
{
    UpLeft,
    UpRight,
    Left,
    Right,
    DownLeft,
    DownRight,
}

/// <summary>Position on the board in "odd-r" offset coordinates (odd rows are shifted right).</summary>
public readonly record struct HexCoord(int Column, int Row)
{
    public HexCoord Neighbour(HexSide side) => Neighbours().ElementAt((int)side);

    /// <summary>Where the middle of the field lies, a field's width being one, y growing downwards.</summary>
    // the rows lie closer than the fields are wide, and every second one half a field further right
    public (double X, double Y) Middle() => (Column + 0.5 * (Row & 1), Row * Math.Sqrt(3) / 2);

    /// <summary>How many fields apart the two are in a straight line: no way between them is shorter.</summary>
    public int Apart(HexCoord other)
    {
        // every second row stands half a field further right, so columns are counted along a slant
        var rows = other.Row - Row;
        var slant = other.Column - (other.Row - (other.Row & 1)) / 2 - (Column - (Row - (Row & 1)) / 2);
        return Math.Max(Math.Abs(rows), Math.Max(Math.Abs(slant), Math.Abs(rows + slant)));
    }

    /// <summary>The six positions around this one, some of which may lie outside the map.</summary>
    public IEnumerable<HexCoord> Neighbours()
    {
        // the rows above and below start half a field to the left of an even row, and in line with an odd one
        var left = Column - (Row % 2 == 0 ? 1 : 0);

        return
        [
            new(left, Row - 1), new(left + 1, Row - 1),
            new(Column - 1, Row), new(Column + 1, Row),
            new(left, Row + 1), new(left + 1, Row + 1),
        ];
    }
}

public sealed record PlacedWonder(Wonder Type, PlayerColor Color, PlayerColor? Builder = null);

/// <summary>A single board field. Only <see cref="GameState"/> changes it, so it can guard the placement limits.</summary>
public sealed partial class Hex(HexCoord coord)
{
    // ordered, so a building keeps its place around the settlement in the order it was built
    internal OrderedDictionary<CityElement, PlayerColor> MutableCityElements { get; } = [];

    internal SortedDictionary<(PlayerColor Color, UnitType Type), int> MutableUnits { get; } = [];

    internal List<PlacedWonder> MutableWonders { get; } = [];

    public HexCoord Coord { get; } = coord;

    public Terrain Terrain { get; internal set; } = Terrain.None;

    public Mood Mood { get; internal set; }

    public bool IsBarren { get; internal set; }

    /// <summary>The wonders of the city, in the order they were put up.</summary>
    public IReadOnlyList<PlacedWonder> Wonders => MutableWonders;

    /// <summary>
    /// The side of the city its port is on. A side rather than a field, so that it holds when the map moves; it
    /// means nothing without a port.
    /// </summary>
    public HexSide? PortSide { get; internal set; }

    /// <summary>What tells the city on the field from its founder's other ones; zero without a city.</summary>
    public int CityNumber { get; internal set; }

    /// <summary>
    /// Whose names the city goes by: the player it was founded by, whoever holds it now. None without a city.
    /// </summary>
    public PlayerColor? CityFounder { get; internal set; }

    /// <summary>Part of a starting tile: its terrain is given, and drawing the map at random leaves it alone.</summary>
    public bool IsStartTile { get; internal set; }

    /// <summary>Still under the fog: nothing of it is shown or can be placed on it. Only an empty field is.</summary>
    public bool IsHidden { get; internal set; }

    /// <summary>City elements present on the field, each in its own color, in the order they were added.</summary>
    public IReadOnlyDictionary<CityElement, PlayerColor> CityElements => MutableCityElements;

    public bool HasSettlement => CityElements.ContainsKey(CityElement.Settlement);

    /// <summary>Whose city stands here: the color of the settlement, none without one.</summary>
    public PlayerColor? CityOwner => CityElements.TryGetValue(CityElement.Settlement, out var owner) ? owner : null;

    /// <summary>City elements other than the settlement.</summary>
    public int BuildingCount => CityElements.Count - (HasSettlement ? 1 : 0);

    /// <summary>Places taken around the settlement: one per building and one per wonder.</summary>
    public int SlotsTaken => BuildingCount + Wonders.Count;

    /// <summary>Size of the city as the rules count it: the settlement, its buildings and its wonders.</summary>
    public int CitySize => (HasSettlement ? 1 : 0) + SlotsTaken;

    /// <summary>Number of units on the field per color and type.</summary>
    public IReadOnlyDictionary<(PlayerColor Color, UnitType Type), int> Units => MutableUnits;

    /// <summary>Bumped on every change, so the view can skip fields that did not change.</summary>
    public int Version { get; internal set; }

    /// <summary>False where the map has no field.</summary>
    public bool IsField => Terrain != Terrain.None;

    public bool IsLand => Terrain is not (Terrain.None or Terrain.Water or Terrain.Unknown);

    /// <summary>Lies with its parchment side up: not explored yet, or on a map being drawn still to be.</summary>
    public bool IsFaceDown => IsHidden || Terrain == Terrain.Unknown;

    public int ArmySize => Units.Where(u => u.Key.Type.IsMilitary()).Sum(u => u.Value);

    /// <summary>Everything but ships: what has to fit on the ships when the field is water.</summary>
    public int LandUnitCount => Units.Where(u => u.Key.Type != UnitType.Ship).Sum(u => u.Value);

    public bool IsEmpty =>
        CityElements.Count == 0 && Units.Count == 0 && Wonders.Count == 0 && Mood == Mood.None && !IsBarren;

    // a city of the color where none stood, or in the place of a village: no mood yet, known by its number
    internal void Found(PlayerColor color, int number)
    {
        MutableCityElements[CityElement.Settlement] = color;
        Mood = Mood.None;
        CityNumber = number;
        CityFounder = color;
        Version++;
    }

    // nothing of the city is left standing
    internal void Raze()
    {
        MutableCityElements.Clear();
        MutableWonders.Clear();
        Mood = Mood.None;
        CityNumber = 0;
        CityFounder = null;
        Version++;
    }
}
