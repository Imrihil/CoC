namespace CoC.Game;

/// <summary>
/// Which bot plays a color: the classic one, the new one being improved against it, the planning one that
/// plans its whole turn on the new one's weighings, or the strategic one that plans towards a target state
/// for the end of the turn with an abstract horizon beyond it, or the master one that weighs the table each of its
/// moves leaves.
/// </summary>
public enum BotKind
{
    Classic,
    New,
    Planning,
    Strategic,
    Master,
}

/// <summary>The brain of each kind of bot, a fresh one for every color.</summary>
public static class BotBrains
{
    public static IBotBrain Create(BotKind kind) => kind switch
    {
        BotKind.New => new HeuristicBrain2(),
        BotKind.Planning => new HeuristicBrain3(),
        BotKind.Strategic => new HeuristicBrain4(),
        BotKind.Master => new HeuristicBrain5(),
        _ => new HeuristicBrain(),
    };
}

/// <summary>Chooses among the moves of a bot.</summary>
public interface IBotBrain
{
    /// <summary>
    /// The moves in the order they are to be tried: the first that the rules let through is the one made.
    /// </summary>
    IEnumerable<BotMove> Order(
        GameState game, PlayerColor color, IReadOnlyList<BotMove> moves, Random random);

    /// <summary>Told of the move that was made, for a brain that keeps count.</summary>
    void Made(GameState game, PlayerColor color, BotMove move)
    {
    }

    /// <summary>
    /// Thinks out ahead what <see cref="Order"/> would take long over, a short step for every item taken, so that a
    /// host with a single thread can let others in between; <see cref="Order"/> then finds it done. Empty where there
    /// is nothing long to think about.
    /// </summary>
    IEnumerable<bool> Think(GameState game, PlayerColor color, IReadOnlyList<BotMove> moves, Random random) => [];
}

/// <summary>A brain that also says what each move is worth to it, for whoever watches it play.</summary>
public interface IAppraisingBrain : IBotBrain
{
    /// <summary>
    /// What each of the moves is worth to it as the table stands, in victory points; null for one it would not make.
    /// Nothing is made and nothing it keeps count of is changed.
    /// </summary>
    IReadOnlyList<(BotMove Move, double? Value)> Appraise(
        GameState game, PlayerColor color, IReadOnlyList<BotMove> moves);
}

/// <summary>Plays the bot the table waits for, one move at a time.</summary>
public static class Bot
{
    /// <summary>
    /// One move of the bot due, its dice thrown with <paramref name="random"/>. Null with no bot due, or with nothing
    /// it could do, which would leave the table waiting for good. <paramref name="refused"/> is told of every move
    /// tried that the rules would not have.
    /// </summary>
    public static BotMove? Step(GameState game, IBotBrain brain, Random random, Action<BotMove>? refused = null)
    {
        if (game.BotDue is not { } color)
        {
            return null;
        }

        foreach (var move in brain.Order(game, color, BotMoves.For(game, color, random), random))
        {
            if (game.ByTheApp(() => move.Run(game, random)))
            {
                brain.Made(game, color, move);
                return move;
            }

            refused?.Invoke(move);
        }

        return null;
    }
}
