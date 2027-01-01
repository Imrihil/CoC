using System.Text.Json;
using System.Text.Json.Serialization;

namespace CoC.Game;

/// <summary>
/// Which bot plays a color. The number is the bot's generation, the first of its version and the one thing a save
/// knows it by: names may change at will, and a number once used is not given to another bot.
/// </summary>
public enum BotKind
{
    // decides at once, one move at a time
    Quick = 1,

    // weighs the table each of its moves leaves and plans the whole turn
    Thinking = 5,

    // the thinking bot that also takes stock of its position: a king with ministers, as it grows
    Court = 6,
}

/// <summary>The brain of each kind of bot, a fresh one for every color.</summary>
public static class BotBrains
{
    public static IBotBrain Create(BotKind kind) => kind switch
    {
        BotKind.Thinking => new ThinkingBrain(),
        BotKind.Court => new CourtBrain(),
        _ => new QuickBrain(),
    };

    /// <summary>
    /// The version of each bot, as a save keeps it. The second number goes up when the bot's play changes.
    /// </summary>
    public static string Version(BotKind kind) => kind switch
    {
        BotKind.Thinking => "5.2.0",
        BotKind.Court => "6.2.0",
        _ => "1.0.0",
    };
}

/// <summary>
/// A save keeps a bot as its version. Only the first number says which bot it is, so a game saved with an older play
/// of a bot goes on with the one there is now; a bot no longer there gives its color to the quick one.
/// </summary>
internal sealed class BotKindConverter : JsonConverter<BotKind>
{
    public override BotKind Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
        int.TryParse(reader.GetString()?.Split('.')[0], out var number) && Enum.IsDefined((BotKind)number)
            ? (BotKind)number
            : BotKind.Quick;

    public override void Write(Utf8JsonWriter writer, BotKind value, JsonSerializerOptions options) =>
        writer.WriteStringValue(BotBrains.Version(value));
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
