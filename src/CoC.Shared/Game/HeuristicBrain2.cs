namespace CoC.Game;

/// <summary>
/// The new bot: a copy of <see cref="HeuristicBrain"/> as it stood when the two were split, so that the classic bot
/// stays the measure of every change made here. Improvements go in this copy only; once it wins against the classic
/// one, the classic one goes and this takes its name. Until then the two are meant to differ only where a change
/// here says so.
/// </summary>
public sealed partial class HeuristicBrain2 : IAppraisingBrain
{
    // a move that only takes back another
    private const double Never = -100;

    // what a move made as often as that loses, and from where down a move is one it does not make
    private const double Repeated = 50;

    // as often as one move is made in a turn before it loses its appeal: whatever can be done over and over for
    // nothing must not hold the turn for good
    private const int Often = 3;

    // of what the further groups of a march are worth, the part counted for the group that starts it
    private const double ChainShare = 0.7;

    // puts a march that takes no action before anything else
    private const double FreeFirst = 20;

    // of throwing the dice as they lie: a card is put down first only where it adds to that
    private const double ThrowScore = 5;

    // the least a move of its own choosing has to bring: what its shield shows as more than nothing
    private const double Least = 0.05 * PerPoint;

    private readonly Dictionary<string, int> _made = [];
    private (PlayerColor Color, int Age, int Round, GameStage Stage) _turn;

    public IEnumerable<BotMove> Order(
        GameState game, PlayerColor color, IReadOnlyList<BotMove> moves, Random random)
    {
        NewTurn(game);
        // with the turn its own to end, it does nothing that brings nothing, however the dice fall
        var free = moves.Any(move => move is EndTurnMove);
        return Weigh(game, color, moves)
            .Select(one => (one.Move, Score: one.Score - (Spent(color, one.Move) ? Repeated : 0)))
            .Where(one => !free || one.Move is EndTurnMove or EndMarchMove || one.Score > Least)
            .Select(one => (one.Move, Score: one.Score + random.NextDouble() * 0.2))
            .OrderByDescending(one => one.Score)
            .Select(one => one.Move)
            .ToList();
    }

    /// <summary>
    /// What each of the moves is worth to it as the table stands, in victory points; null for one it would not make.
    /// Nothing is made and nothing it keeps count of is changed.
    /// </summary>
    public IReadOnlyList<(BotMove Move, double? Value)> Appraise(
        GameState game, PlayerColor color, IReadOnlyList<BotMove> moves)
    {
        var counted = TurnOf(game) == _turn;
        var weighed = Weigh(game, color, moves).ToDictionary(
            one => one.Asked, one => one.Score - (counted && Spent(color, one.Move) ? Repeated : 0),
            (IEqualityComparer<BotMove>)ReferenceEqualityComparer.Instance);
        return
        [
            .. moves.Select(move => (move,
                weighed.TryGetValue(move, out var score) && score > -Repeated ? score / PerPoint : (double?)null)),
        ];
    }

    /// <summary>
    /// The moves it would make at all, its own candidates among them, each with what it is worth in points.
    /// For a bot that plans on this bot's weighings.
    /// </summary>
    internal List<(BotMove Move, double Points)> Weighed(
        GameState game, PlayerColor color, IReadOnlyList<BotMove> moves)
    {
        var counted = TurnOf(game) == _turn;
        return
        [
            .. Weigh(game, color, moves).Select(one => (one.Move,
                (one.Score - (counted && Spent(color, one.Move) ? Repeated : 0)) / PerPoint)),
        ];
    }

    // the moves it would make at all, each with its score before what is left to chance
    private List<(BotMove Asked, BotMove Move, double Score)> Weigh(
        GameState game, PlayerColor color, IReadOnlyList<BotMove> moves)
    {
        var view = new View(game, color);
        var scored = moves.Concat(Extra(view, moves))
            .Where(move => !view.Sours(move))
            .Where(move => move is not MarchMove march || !view.Bunches(march))
            .Select(move => (Asked: move, Move: Paid(view, move)))
            .Select(one => (one.Asked, one.Move, Score: Score(view, one.Move) + Towards(view, one.Move)))
            // a card for the fight that adds nothing to the throw stays in the hand, whatever else there is to do
            .Where(one => one.Move is not OtherMove { About: BattleUse } || one.Score > ThrowScore)
            .ToList();
        var marches = scored
            .Where(one => one.Score > 0)
            .Select(one => one.Move is MarchMove march ? (march.From, one.Score) : default((HexCoord From, double Score)?))
            .OfType<(HexCoord From, double Score)>()
            .GroupBy(march => march.From)
            .Select(from => (From: from.Key, Score: from.Max(march => march.Score)))
            .ToList();
        return
        [
            .. scored.Select(one => (one.Asked, one.Move,
                one.Score + Chained(game, one.Move, one.Score, marches))),
        ];
    }

    // one action moves up to three groups. The first is worth what the others can add; those that follow take no
    // action, so they go before anything that does and would end the march
    private static double Chained(
        GameState game, BotMove move, double score, IReadOnlyList<(HexCoord From, double Score)> marches)
    {
        if (move is not MarchMove march || score <= 0)
        {
            return 0;
        }

        return game.IsMoving || game.MarchesFreely
            ? FreeFirst
            : ChainShare * marches.Where(other => other.From != march.From)
                .Select(other => other.Score)
                .OrderDescending()
                .Take(GameState.GroupsPerMove - 1)
                .Sum();
    }

    public void Made(GameState game, PlayerColor color, BotMove move)
    {
        NewTurn(game);
        var signature = Signature(color, move);
        _made[signature] = _made.GetValueOrDefault(signature) + 1;
    }

    private static (PlayerColor, int, int, GameStage) TurnOf(GameState game) =>
        (game.CurrentPlayer, game.Age, game.Round, game.Stage);

    private void NewTurn(GameState game)
    {
        var turn = TurnOf(game);
        if (turn != _turn)
        {
            _turn = turn;
            _made.Clear();
        }
    }

    private bool Spent(PlayerColor color, BotMove move) => _made.GetValueOrDefault(Signature(color, move)) >= Often;

    private static string Signature(PlayerColor color, BotMove move) =>
        move is OtherMove other ? $"{color} {other.Kind} {other.About}" : $"{color} {move}";

    private static double Ordinary(View view, BotMove move, Price? price) =>
        PerPoint * (Gained(view, move) + view.Defence(move) + Spared(view, move)
                    - (PaymentOf(move) is { } payment
                        ? view.Outlay(payment) + view.Reserved(move, payment)
                        : view.Outlay(price) + view.Reserved(move, price)));

    // points beyond the score scale: what has to be done, or is worth more than any ordinary move
    private static double Score(View view, BotMove move) => move switch
    {
        EndTurnMove => 0,
        // the free advance of the status phase has to be taken
        FreeAdvanceMove free => 20 + view.Worth(free.Advance),
        WonderMove => 40,
        EndMarchMove => 0.05,
        // cards, abilities and answers have scores of their own, set with what they cost in mind
        OtherMove other => Answering(view, other),
        _ => Ordinary(view, move, Cost(view, move)),
    };
}
