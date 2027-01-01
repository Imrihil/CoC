namespace CoC.Game;

/// <summary>What the bot makes of something that can be done, in victory points.</summary>
/// <param name="Value">Null for what it would not do as the table stands.</param>
/// <param name="Best">Nothing else it can do by its actions and abilities is worth more to it.</param>
public readonly record struct BotWorth(double? Value, bool Best);

/// <summary>The moves of the bot waited for as it weighs them, read by what they are about.</summary>
public sealed class BotAppraisal(IReadOnlyList<(BotMove Move, double? Value)> moves)
{
    // what its actions and abilities are worth at most; answers and cards show no value, so they are not measured
    // against
    private readonly double? _best = moves
        .Where(one => ActionOf(one.Move) is not null
                      || one.Move is OtherMove { Kind: Choice.Ability or Choice.Deed })
        .Max(one => one.Value);

    /// <summary>Which of the six actions the move is; null for any other.</summary>
    public static TurnAction? ActionOf(BotMove move) => move switch
    {
        AdvanceMove or FreeAdvanceMove => TurnAction.Advance,
        FoundMove => TurnAction.FoundCity,
        CollectMove or BuildMove or WonderMove or RecruitMove => TurnAction.ActivateCity,
        MarchMove => TurnAction.Move,
        HappinessMove => TurnAction.Happiness,
        InfluenceMove => TurnAction.Influence,
        _ => null,
    };

    /// <summary>What the best of the moves asked about is worth; null where the bot has none of them.</summary>
    public BotWorth? Of(Func<BotMove, bool> which)
    {
        var found = moves.Where(one => which(one.Move)).ToList();
        if (found.Count == 0)
        {
            return null;
        }

        return Worth(found.Max(one => one.Value));
    }

    /// <summary>A value set beside what the actions of the bot are worth at most.</summary>
    public BotWorth Worth(double? value) => new(value, value is { } top && top >= _best);
}
