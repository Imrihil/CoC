using System.Text;

namespace CoC.Game;

/// <summary>
/// The court bot, begun as a copy of the thinking one, whose code it does not share: it takes stock of the position
/// (see <see cref="Read"/>), and is to set its aims by it. As yet it plays as the thinking one does:
///
/// It does not score moves; it scores tables: every move it may make it makes on a copy of the game,
/// with the hidden fields shuffled and of the others' cards only the backs, and weighs what it then has
/// (<see cref="Value"/>). On its own turn it looks for the best way to spend all the actions at once, by a beam search
/// over its moves; what the dice, the deck or the fog decides is tried several times and averaged, and planned no
/// further. What the table asks in between is answered the same way, a move at a time. The search counts the tables it
/// weighs rather than the time it takes, so that it plays alike on a quick machine and a slow one; a clock only cuts
/// it short where the machine is very slow, and it then still has a whole turn planned. It never ends its turn with an
/// action in hand while there is something the action can bring.
/// </summary>
public sealed partial class CourtBrain : IAppraisingBrain
{
    // the weights of the features and the number of tables weighed to plan a turn
    internal static int StandardBudget = 5000;

    // the longest a plan is looked for, on a machine that does not get through the budget in it
    internal static int StandardPatience = 5000;

    // as often as one move is made in a turn before it is left be: what can be done over and over must not hold it
    private const int Often = 3;

    private readonly Dictionary<string, int> _made = [];
    private (PlayerColor Color, int Age, int Round, GameStage Stage) _turn;

    // the rest of the turn as planned: each move with the table it was planned for
    private readonly Queue<(BotMove Move, ulong Before)> _plan = [];

    // the table last thought about, and what was then found the best thing to do: the planned move, or else every
    // move in the order of what it brings at once, worked out when first asked for
    private ulong? _thought;
    private BotMove? _planned;
    private List<BotMove>? _ordered;

    internal Weights Held { get; init; } = Weights.Standard;

    internal int Budget { get; init; } = StandardBudget;

    internal int Patience { get; init; } = StandardPatience;

    public IEnumerable<BotMove> Order(
        GameState game, PlayerColor color, IReadOnlyList<BotMove> moves, Random random)
    {
        // what was not thought out ahead is thought out now
        foreach (var _ in Think(game, color, moves, random))
        {
        }

        return Tried(game, color, moves, random);
    }

    // the planned move, and only if the rules refuse it, or none was planned, the others
    private IEnumerable<BotMove> Tried(
        GameState game, PlayerColor color, IReadOnlyList<BotMove> moves, Random random)
    {
        if (_planned is { } planned)
        {
            yield return planned;
        }

        _ordered ??= Arranged(game, color, _planned, moves, new Random(random.Next()));
        foreach (var move in _ordered)
        {
            if (!ReferenceEquals(move, _planned))
            {
                yield return move;
            }
        }
    }

    public IEnumerable<bool> Think(
        GameState game, PlayerColor color, IReadOnlyList<BotMove> moves, Random random)
    {
        NewTurn(game);
        var table = Print(game, color);
        if (_thought == table)
        {
            yield break;
        }

        _thought = null;
        var dice = new Random(random.Next());
        (_planned, _ordered) = (null, null);
        if (Plannable(game, color, moves))
        {
            // the plan goes on while the table is as the plan left it to be
            if (_plan.Count == 0 || _plan.Peek().Before != table || Spent(_plan.Peek().Move))
            {
                _plan.Clear();
                foreach (var step in Plan(game, color, dice))
                {
                    yield return step;
                }
            }

            _planned = _plan.Count > 0 ? _plan.Peek().Move : null;
        }
        else
        {
            _plan.Clear();
        }

        if (_planned is null)
        {
            _ordered = Arranged(game, color, null, moves, dice);
        }

        _thought = table;
    }

    public IReadOnlyList<(BotMove Move, double? Value)> Appraise(
        GameState game, PlayerColor color, IReadOnlyList<BotMove> moves)
    {
        // shown on the page after every change, so what chance decides is tried fewer times
        var ranked = Ranked(game, color, moves, new Random(1), tries: 2).ToDictionary(
            one => one.Move, one => one.Gain, (IEqualityComparer<BotMove>)ReferenceEqualityComparer.Instance);
        return
        [
            .. moves.Select(move =>
                (move, ranked.TryGetValue(move, out var gain) ? gain : (double?)null)),
        ];
    }

    public void Made(GameState game, PlayerColor color, BotMove move)
    {
        NewTurn(game);
        var signature = Signature(move);
        _made[signature] = _made.GetValueOrDefault(signature) + 1;
        _thought = null;
        if (_plan.Count > 0 && Signature(_plan.Peek().Move) == signature)
        {
            _plan.Dequeue();
        }
        else
        {
            _plan.Clear();
        }
    }

    private void NewTurn(GameState game)
    {
        var turn = (game.CurrentPlayer, game.Age, game.Round, game.Stage);
        if (turn != _turn)
        {
            _turn = turn;
            _made.Clear();
            _plan.Clear();
            _thought = null;
        }
    }

    // a move made as often as one is in a turn
    private bool Spent(BotMove move) =>
        move is not (EndTurnMove or EndMarchMove) && _made.GetValueOrDefault(Signature(move)) >= Often;

    // its own turn, with the ending of it its own to choose
    private static bool Plannable(GameState game, PlayerColor color, IReadOnlyList<BotMove> moves) =>
        color == game.CurrentPlayer
        && game.Stage == GameStage.Turns
        && moves.Any(move => move is EndTurnMove);

    // the order in which the moves are tried: the planned one, then by what each brings at once; the end of the turn
    // never goes before something an action in hand can bring
    private List<BotMove> Arranged(
        GameState game, PlayerColor color, BotMove? planned, IReadOnlyList<BotMove> moves, Random dice)
    {
        var ranked = Ranked(game, color, moves, dice);
        List<BotMove> ordered = planned is null ? [] : [planned];
        var signature = planned is null ? null : Signature(planned);
        ordered.AddRange(ranked
            .Where(one => !Spent(one.Move) && Signature(one.Move) != signature)
            .OrderByDescending(one => one.Gain)
            .Select(one => one.Move));

        // an objective offered for its price is taken: two points are worth more than what is paid and than the goal
        // held met, which the weighing keeps at nearly as much
        var offered = ordered.Where(move => move is OtherMove { Kind: Choice.Summary, About: Card }).ToList();
        ordered.RemoveAll(offered.Contains);
        ordered.InsertRange(0, offered);

        // an event is drawn as the rules have it, not played out by hand
        if (ordered.FirstOrDefault(move => move is OtherMove { Kind: Choice.Event, About: "draw" }) is { } draw)
        {
            ordered.Remove(draw);
            ordered.Insert(0, draw);
        }

        // names itself to start the next age, or goes last, by the player's rule
        if (ordered.Any(move => move is OtherMove { Kind: Choice.Summary, About: PlayerColor }))
        {
            var first = Starter(game, color);
            ordered = [.. ordered.OrderByDescending(move =>
                move is OtherMove { Kind: Choice.Summary, About: PlayerColor named } && named == first)];
        }

        var end = ordered.FindIndex(move => move is EndTurnMove);
        if (end >= 0 && game.CurrentPlayer == color && game.ActionsTaken < game.ActionLimit)
        {
            var work = ordered.Skip(end + 1).Where(move => Due(game, color, move)).ToList();
            // with nothing done yet, anything that takes an action goes before the end of the turn, what the rules of
            // play would leave be last
            if (game.ActionsTaken == 0)
            {
                work.AddRange(ordered.Skip(end + 1).Concat(moves.Where(move => !ordered.Contains(move))).ToList()
                    .Where(move => !work.Contains(move) && !Rash(game, color, move) && !Sours(game, color, move)
                                   && Takes(game, move)));
            }

            if (work.Count > 0)
            {
                ordered.RemoveAll(work.Contains);
                ordered.InsertRange(end, work);
            }
        }

        // the table waits for one of them: what would be left out is kept for last, and before what was made often
        // enough comes what could not be tried on the copy, which may still be what the table waits for
        var tried = ranked.Select(one => one.Move)
            .ToHashSet((IEqualityComparer<BotMove>)ReferenceEqualityComparer.Instance);
        ordered.AddRange(moves.Where(move => move != planned && !tried.Contains(move) && !Forbidden(game, color, move)));
        ordered.AddRange(ranked.Where(one => Spent(one.Move)).Select(one => one.Move));
        return ordered;
    }

    // an action that always brings something, unlike a march or an attempt at influence, which may only cost
    internal static bool Work(BotMove move) =>
        move is AdvanceMove or FoundMove or HappinessMove or CollectMove or BuildMove or WonderMove or RecruitMove;

    /// <summary>A move said shortly, the same for the same move however it was come by.</summary>
    internal static string Signature(BotMove move) => move switch
    {
        AdvanceMove m => $"advance {m.Advance} {m.Study} {m.Educate} {m.Card?.Id} {Said(m.Payment)}",
        FreeAdvanceMove m => $"free {m.Advance}",
        FoundMove m => $"found {m.Field} {m.KeepSettler}",
        HappinessMove m => $"happiness {Said(m.Levels)} {m.Voting} {Said(m.Payment)}",
        CollectMove m => $"collect {m.City} {string.Join(';', m.Picks)} {m.FreeEconomy} {m.Smelt} {m.How} {m.Card?.Id}",
        BuildMove m => $"build {m.City} {m.Element} {m.Token} {m.Sea} {m.How} {m.Card?.Id} {Said(m.Payment)}",
        WonderMove m => $"wonder {m.City} {m.Card.Id} {m.How} {Said(m.Payment)}",
        RecruitMove m => $"recruit {m.City} {Said(m.Order.Units)} {m.Order} {m.How} {m.Nationalism} {Said(m.Payment)}",
        MarchMove m => $"march {m.From} {m.To} {Said(m.Group)} {m.Roads} {m.Into} {m.City} {m.Pirates}",
        InfluenceMove m => $"influence {m.From} {m.Target} {m.Element} {m.Unit} {m.Arts} {m.Card}",
        OtherMove m => $"other {m.Kind} {About(m.About)}",
        _ => move.GetType().Name,
    };

    private static string Said<TKey, TValue>(IReadOnlyDictionary<TKey, TValue>? given)
        where TKey : notnull =>
        given is null ? "" : string.Join(',', given.Select(one => $"{one.Key}={one.Value}").Order());

    private static string About(object? about) => about switch
    {
        null => "",
        ChoreAnswer m => $"{m.Kind} {m.Label} {string.Join(';', m.Fields)} {m.Seat} {m.Forfeit} {m.Gets}",
        GovernmentChange m => $"{m.To} {string.Join(';', m.Others)}",
        Card m => m.Id,
        CardUse m => $"{m.Card.Id} {m.City} {m.Again} {m.On} {m.Announced}",
        string m => m,
        _ => about.ToString() ?? "",
    };

    // what of the table a choice depends on, said as a number; what lies under the fog is not said
    private static ulong Print(GameState game, PlayerColor color)
    {
        var print = new Mixed();
        print.Add(game.Age);
        print.Add(game.Round);
        print.Add((int)game.Stage);
        print.Add((int)game.CurrentPlayer);
        print.Add(game.ActionsTaken);
        print.Add(game.ActionLimit);
        print.Add(game.IsMoving ? 1 : 0);
        print.Add(game.GroupsLeft);
        foreach (var hex in game.Hexes)
        {
            if (hex.IsFaceDown)
            {
                print.Add(-1);
                continue;
            }

            print.Add((int)hex.Terrain * 8 + (int)hex.Mood * 2 + (hex.IsBarren ? 1 : 0));
            foreach (var (element, owner) in hex.CityElements)
            {
                print.Add(100 + (int)element * 16 + (int)owner);
            }

            foreach (var ((owner, type), count) in hex.Units)
            {
                print.Add(1000 + (int)owner * 512 + (int)type * 64 + count);
            }

            foreach (var wonder in hex.Wonders)
            {
                print.Add(wonder.GetHashCode());
            }
        }

        foreach (var player in game.Players)
        {
            foreach (var resource in Resources)
            {
                print.Add(game.Amount(player, resource));
            }

            foreach (var advance in EveryAdvance)
            {
                if (game.HasAdvance(player, advance))
                {
                    print.Add(2000 + (int)advance);
                }
            }
        }

        if (game.Cards is { } cards)
        {
            foreach (var card in cards.Hand(color))
            {
                print.Add(string.GetHashCode(card.Id, StringComparison.Ordinal));
            }
        }

        foreach (var wait in game.Waiting)
        {
            print.Add(3000 + (int)wait.Kind * 16 + (int)wait.Player);
        }

        foreach (var city in game.Cities(color))
        {
            print.Add(4000 + game.TimesActivated(city));
        }

        // what has been done this turn changes nothing on the map and still what may be done
        print.Add(game.Turn.Used.Count);
        print.Add(game.Turn.Moved.Count);
        print.Add(game.Turn.Fights.Count);
        print.Add(game.Turn.Achieved.Count);
        return print.Value;
    }

    private static readonly Resource[] Resources = Enum.GetValues<Resource>();

    // FNV-1a over numbers
    private struct Mixed
    {
        private ulong _value;

        public readonly ulong Value => _value;

        public void Add(int part) =>
            _value = ((_value == 0 ? 14695981039346656037UL : _value) ^ (uint)part) * 1099511628211UL;
    }
}
