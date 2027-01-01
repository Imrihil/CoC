namespace CoC.Game;

public enum GamePhase
{
    MapSetup,
    Play,
}

/// <summary>The main actions of a turn; a player takes three.</summary>
public enum TurnAction
{
    Advance,
    FoundCity,
    ActivateCity,
    Move,
    Happiness,
    Influence,
}

public enum Terrain
{
    /// <summary>No field at all, only the old map under the board; what a new board is made of.</summary>
    None,

    /// <summary>For ships and the units they carry.</summary>
    Water,
    Plain,
    Forest,
    Mountains,
    Wasteland,

    /// <summary>Not drawn yet: the tile is drawn and laid when somebody gets to it.</summary>
    Unknown,
}

public enum PlayerColor
{
    Blue,
    Red,
    Purple,
    Yellow,
    Green,
    Orange,
    Pink,
    Cyan,
    Barbarians,
}

// buildings and wonders stand in the order of the advances they ask for, which is how the panel shows them
public enum CityElement
{
    Settlement,
    Port,
    Academy,
    Fortress,
    Temple,
    Market,
    Obelisk,
    Observatory,
}

public enum Wonder
{
    Gardens,
    Lighthouse,
    Library,
    Wall,
    Pyramid,
    Mausoleum,
    Arena,
    Statue,
}

public enum UnitType
{
    Settler,
    Infantry,
    Elephant,
    Cavalry,
    Leader,
    Ship,
}

public enum Mood
{
    None,
    Happy,
    Angry,
}

/// <summary>What a player keeps off the map: the five resources, and the two tokens.</summary>
public enum Resource
{
    Food,
    Wood,
    Ore,
    Gold,
    Ideas,
    MoodToken,
    CultureToken,

    /// <summary>A defeated unit the Aztecs keep: counted like a token, and only they have any.</summary>
    Captive,
}

/// <summary>
/// What every player has on their starting field when the game begins: a happy settlement, a settler or both, and
/// an army.
/// </summary>
public sealed record StartingSet(
    bool Settlement = true, int Settlers = 1, int Infantry = 0, int Cavalry = 0, int Elephants = 0)
{
    public int ArmySize() => Infantry + Cavalry + Elephants;
}

/// <summary>Why a unit cannot be added to a field.</summary>
public enum UnitRefusal
{
    None,
    NotPlaying,
    FieldHidden,
    NotInGame,
    NoField,
    NotForBarbarians,
    ShipOnLand,
    OtherPlayer,
    LeaderAlreadyOnMap,
    NoLeaderLeft,
    ArmyFull,
    SettlersFull,
    NoRoomOnShips,
    NoPieceLeft,
}

/// <summary>Why a city element or a wonder cannot be toggled on a field.</summary>
public enum CityRefusal
{
    None,
    NotHere,
    NotInGame,
    NeedsSettlement,
    NeedsAdvance,
    NotHappy,
    CityFull,
    CityTooBig,
    BarbarianCity,
    SettlementInUse,
    NotForBarbarians,
    NoPieceLeft,
    WonderTaken,
    NoSea,
    LastCity,
}

public static class ResourceKinds
{
    /// <summary>Tokens come from a common pool and have no upper limit.</summary>
    public static bool IsToken(this Resource resource) => resource is Resource.MoodToken or Resource.CultureToken;
}

public static class UnitTypes
{
    /// <summary>Military units count towards the army limit; settlers and ships do not.</summary>
    public static bool IsMilitary(this UnitType type) =>
        type is UnitType.Infantry or UnitType.Elephant or UnitType.Cavalry or UnitType.Leader;
}
