namespace CoC.Game;

/// <summary>How hard the Intelligent Barbarian Opponent plays: its cards a turn and its objectives at the end.</summary>
public enum IboDifficulty
{
    Easy,
    Easier,
    Normal,
    Harder,
    Hard,
}

/// <summary>The actions the sign in the corner of an event card stands for in the turn of an IBO.</summary>
public enum IboAction
{
    Advance,
    Recruit,
    Attack,
    Construct,
    Influence,

    /// <summary>The action of the civilization: which one, its board says.</summary>
    Civ,
}

/// <summary>One press of the button in the turn of an IBO.</summary>
public enum IboStepKind
{
    Card,
    Advance,
    ScalePiece,
    Bonus,
    RevealWonder,
    WonderCheck,
    EventDraw,
    EventSign,
    EventText,
    EventEnd,
    Recruit,
    BuildShip,
    Settlers,
    Attack,
    Navy,
    Construct,
    Found,
    MoveSettler,
    Influence,
    CalmCities,
    Traditions,
    ChooseFirst,
    SummaryDone,
    EndTurn,

    // added for the overlays; saved games keep the numbers of those above
    LeaderAdvance,
    ConstructAgain,
    AfterRecruit,
    SprawlShift,
    Objectives,
}

/// <summary>A step still to be taken, with what it is about.</summary>
public sealed record IboStep(
    IboStepKind Kind, IboAction? Action = null, HexCoord? Field = null, CityElement? Element = null,
    AdvanceGroup? Group = null,
    // the cube of the advance comes from the supply, not off the event track
    bool Supply = false);

/// <summary>A city piece on the scale of the IBO; a settlement has a token of a resource with it.</summary>
public sealed record ScalePiece(CityElement Element, Resource? Token = null, bool Exhausted = false);

/// <summary>A city with its place on the city track, which orders the cities of the IBO.</summary>
public sealed record IboCity(HexCoord Field, int Rank);

/// <summary>Ships a city of the IBO has built while enemy ships lie off its port.</summary>
public sealed record IboBlockaded(HexCoord City, int Ships);

/// <summary>A great person's card the IBO drew, which the players may keep.</summary>
public sealed record IboQuestion(string Card);

/// <summary>What one IBO has besides what every color has.</summary>
public sealed partial class IboState
{
    /// <summary>The scale from the left, null where a slot is empty.</summary>
    public List<ScalePiece?> Scale { get; set; } = [];

    public List<IboCity> Cities { get; set; } = [];

    public List<IboBlockaded> Blockaded { get; set; } = [];

    /// <summary>The tokens a leader keeps: Imhotep's after recruiting and building, Darius's culture.</summary>
    public int Tokens { get; set; }

    /// <summary>The cubes the marauders of a player have left by this IBO.</summary>
    public int Marauded { get; set; }
}
