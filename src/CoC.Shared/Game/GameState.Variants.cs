namespace CoC.Game;

/// <summary>How much of an event card is carried out: all of it, the sign in its corner, or as its drawer says.</summary>
public enum EventRule
{
    Full,
    SignOnly,
    Choice,
}

/// <summary>When the game ends.</summary>
public enum GameLength
{
    /// <summary>After the sixth age.</summary>
    Standard,

    /// <summary>After the fourth, with a settler more at the start and two free advances between ages.</summary>
    Short,

    /// <summary>By a throw at the start of one of the last five rounds of seven ages.</summary>
    DieRoll,

    /// <summary>With the round in which a wonder is raised, among the last five of seven ages.</summary>
    Wonder,
}

/// <summary>The variants of the rulebook, chosen while the map is drawn.</summary>
/// <param name="RandomLeaders">A recruited leader is drawn by lot rather than picked.</param>
/// <param name="SharedWonders">Wonder cards lie on the table for anybody to raise.</param>
/// <param name="AlternativeHistory">Three leaders of any civilization are dealt to every player.</param>
public sealed record Variants(
    EventRule Events = EventRule.Full,
    GameLength Length = GameLength.Standard,
    bool RandomLeaders = false,
    bool SharedWonders = false,
    bool AlternativeHistory = false);

public sealed partial class GameState
{
    public const int ShortAges = 4;
    public const int LongAges = 7;

    /// <summary>The rounds at the end of the long game in which it may stop early.</summary>
    public const int LastRounds = 5;

    // what the reverse of the round track has on its last five rounds, the earliest first: the throws that end the
    // game there; past the seventh age it is over whatever was thrown
    private static readonly (int Low, int High)[] EndRanges = [(6, 6), (5, 6), (4, 6), (3, 6), (2, 6)];

    public Variants Variants { get; private set; } = new();

    public int LastAge => Variants.Length switch
    {
        GameLength.Short => ShortAges,
        GameLength.DieRoll or GameLength.Wonder => LongAges,
        _ => Ages,
    };

    /// <summary>Whether the game may stop with this round, being one of the last five of the long game.</summary>
    public bool IsClosingRound(int age, int round) =>
        Variants.Length is GameLength.DieRoll or GameLength.Wonder && ClosingPlace(age, round) >= 0;

    // how far into the last five rounds of the long game, from nought; negative before them
    private static int ClosingPlace(int age, int round) => (age - 1) * Rounds + round - (LongAges * Rounds - LastRounds) - 1;

    /// <summary>The throws that end the game in the round, where it is one a throw can end.</summary>
    public (int Low, int High)? EndingThrows(int age, int round) =>
        Variants.Length == GameLength.DieRoll && ClosingPlace(age, round) is >= 0 and < LastRounds
            ? EndRanges[ClosingPlace(age, round)]
            : null;

    /// <summary>Only while the map is drawn.</summary>
    public bool SetVariants(Variants variants)
    {
        if (variants == Variants || Phase != GamePhase.MapSetup || !Enum.IsDefined(variants.Events)
            || !Enum.IsDefined(variants.Length))
        {
            return false;
        }

        Variants = variants;
        // the short game puts another settler on the starting fields
        DrawStartingPieces();
        Notify();
        return true;
    }

    // for a save; games from before there were variants were all played with leaders drawn by lot
    internal void RestoreVariants(Variants? saved) =>
        Variants = saved is null ? new Variants(RandomLeaders: true)
            : Enum.IsDefined(saved.Events) && Enum.IsDefined(saved.Length) ? saved
            : new Variants();

    // the throw of the first player as one of the closing rounds begins: whether the game ends right there
    private bool EndsByThrow()
    {
        if (EndingThrows(Turn.Age, Turn.Round) is not var (low, high))
        {
            return false;
        }

        var thrown = Roll(Lots).Value;
        var ends = thrown >= low && thrown <= high;
        object needed = low == high ? low : new LogText(LogCode.Between, low, high);
        Write(Turn.First, null,
            new(ends ? LogCode.GameEndsByThrow : LogCode.GameGoesOnByThrow, thrown, needed), []);
        // a die once thrown stays thrown
        _drew = true;
        return ends;
    }
}
