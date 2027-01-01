using System.Diagnostics;
using System.Text;

namespace CoC.Game;

/// <summary>
/// The planning bot: at the start of its turn it plans all the actions of the turn at once, by a beam search over
/// sequences of moves on copies of the game, and then plays the plan out. A move whose outcome is left to chance
/// (a battle, a card drawn, a tile turned over, an influence roll) may end a plan, valued by what it is expected
/// to bring, but is never planned past: once it has been made in the real game, the rest of the turn is planned
/// again from where the table then stands. The same goes for anything else that leaves the table other than the
/// plan expected, as an answer of another player in a battle. Where a plan leaves the color is weighed by
/// <see cref="HeuristicBrain2.Position"/>, the safety of its cities against an attack counted in, so a plan that
/// gains a little and leaves a city open loses to one that gains the same and keeps it guarded. Answers to what
/// the table asks in between are the new bot's, as is everything outside its own turn.
/// </summary>
public sealed class HeuristicBrain3 : IAppraisingBrain
{
    // how many plans are kept at each step, and how many moves are tried from each: more at the first move of
    // the plan, where a plainer move may be the one that sets the next up, and fewer after it
    internal static int Width = 24;
    internal static int FirstBranch = 24;
    internal static int Branch = 12;

    // how many moves alike in kind are tried at the first move: one, so that the first moves are unlike
    internal static int FirstAlike = 1;

    // moves in a plan at most: three actions, the groups of a march and what is done on the side
    private const int MaxSteps = 14;

    // what an action still in hand after a move left to chance is taken to be worth, in points
    internal static double ActionLeft = 0.55;

    // of what the new bot scores a move left to chance, the part counted beside the position: its score
    // already looks ahead to what the move makes possible, which the position counts again
    internal static double ChanceShare = 0.7;

    // of what the new bot scores the moves of a whole plan, the part counted beside where the plan leaves
    // the color: the position alone does not yet see everything the scores look ahead to
    internal static double ScoreShare = 0.35;

    internal static int BudgetMs = 4000;

    // one brain's own time for thinking, where it is not to take the common one
    internal int? Patience { get; init; }

    // of a step towards the aim of the turn, the part counted beside where the plan leaves the color:
    // the position already counts what the step is worth, this counts that the steps of a turn and of
    // the turns after it pull the same way
    internal static double GoalBonus = 0.3;
    internal static int AimTurns = 99;

    // the aim the bot is working towards, and the turn it holds until: an aim is kept for a few turns,
    // so that collecting for a wonder one turn and raising it the next are one plan, not two
    private string? _aim;
    private int _aimUntil;
    private double _aimRoot;

    private readonly HeuristicBrain2 _inner = new();
    private readonly Queue<(BotMove Move, string Before)> _plan = [];

    // the table the plan was last seen to, and whether the plan then said what to do on it
    private string? _seen;
    private bool _follows;

    public IEnumerable<BotMove> Order(
        GameState game, PlayerColor color, IReadOnlyList<BotMove> moves, Random random)
    {
        // what was not thought out ahead is thought out now
        foreach (var _ in Think(game, color, moves, random))
        {
        }

        var inner = Working(game, _inner.Order(game, color, moves, random));
        return _follows ? [_plan.Peek().Move, .. inner] : inner;
    }

    public IEnumerable<bool> Think(
        GameState game, PlayerColor color, IReadOnlyList<BotMove> moves, Random random)
    {
        var table = Fingerprint(game, color);
        if (_seen == table)
        {
            yield break;
        }

        // the plan goes on while the table is as the plan left it to be, march groups and all
        var follows = _plan.Count > 0 && _plan.Peek().Before == table;
        if (!follows && Plannable(game, color, moves))
        {
            // something the plan did not foresee, or no plan yet: plan the rest of the turn from here
            _seen = null;
            _plan.Clear();
            foreach (var step in Plan(game, color, random))
            {
                yield return step;
            }

            follows = _plan.Count > 0;
        }

        (_seen, _follows) = (table, follows);
    }

    public IReadOnlyList<(BotMove Move, double? Value)> Appraise(
        GameState game, PlayerColor color, IReadOnlyList<BotMove> moves) =>
        _inner.Appraise(game, color, moves);

    public void Made(GameState game, PlayerColor color, BotMove move)
    {
        _seen = null;
        _inner.Made(game, color, move);
        if (_plan.Count > 0 && Signature(_plan.Peek().Move) == Signature(move))
        {
            _plan.Dequeue();
        }
    }

    // its own turn, with the ending of it its own to choose and an action still to plan with
    private static bool Plannable(GameState game, PlayerColor color, IReadOnlyList<BotMove> moves) =>
        color == game.CurrentPlayer
        && game.Stage != GameStage.Summary
        && game.ActionsTaken < game.ActionLimit
        && moves.Any(move => move is EndTurnMove);

    /// <summary>One plan being built: where it has got to, how it got there and what that is worth.</summary>
    private sealed record Node(
        GameState Game, List<(BotMove Move, string Before)> Path, double Value, bool Done, string Print,
        double Position, double Scores = 0);

    private IEnumerable<bool> Plan(GameState game, PlayerColor color, Random random)
    {
        var watch = Stopwatch.StartNew();
        var dice = new Random(random.Next());
        if (game.BotView(color, dice) is not { } root)
        {
            yield break;
        }

        ChooseAim(root, color);
        _aimRoot = AimProgress(root, color);
        var start = HeuristicBrain2.Position(root, color);
        List<Node> beam = [new(root, [], start, Done: false, Fingerprint(root, color), start)];
        Node? best = null;

        for (var step = 0; step < MaxSteps && beam.Any(node => !node.Done); step++)
        {
            List<Node> next = [];
            foreach (var node in beam)
            {
                if (node.Done)
                {
                    next.Add(node);
                    continue;
                }

                foreach (var pause in Expand(node, color, dice, next, step))
                {
                    // what is done between the steps of thinking does not count against the time for it
                    watch.Stop();
                    yield return pause;
                    watch.Start();
                }

                if (watch.ElapsedMilliseconds > (Patience ?? BudgetMs))
                {
                    break;
                }
            }

            // the best of each place the plans have reached, and the best plans overall
            beam =
            [
                .. next.GroupBy(node => node.Print)
                    .Select(group => group.MaxBy(node => node.Value)!)
                    .OrderByDescending(node => node.Value)
                    .Take(Width),
            ];
            best = beam.Where(node => node.Done).MaxBy(node => node.Value) ?? best;
            if (watch.ElapsedMilliseconds > (Patience ?? BudgetMs))
            {
                break;
            }
        }

        // a plan that was cut short still says where to begin, finished or not
        if (watch.ElapsedMilliseconds > (Patience ?? BudgetMs))
        {
            best = (best is null ? beam : beam.Append(best)).MaxBy(node => node.Value);
        }

        best ??= beam.MaxBy(node => node.Value);
        if (best is null || best.Path.Count == 0)
        {
            yield break;
        }

        foreach (var planned in best.Path)
        {
            _plan.Enqueue(planned);
        }
    }


    // the aim of the next few turns, chosen by what the table asks for most: cities while there are few,
    // income while the main city is small or unhappy, a wonder where one is in reach, an army where there
    // is hardly one, and otherwise the objectives in hand
    private void ChooseAim(GameState game, PlayerColor color)
    {
        var turn = game.Age * 3 + game.Round;
        if (_aim is not null && turn <= _aimUntil)
        {
            return;
        }

        var cities = game.Cities(color);
        var main = cities.Select(city => game[city]).OrderByDescending(hex => hex.CitySize).FirstOrDefault();
        var military = game.Hexes.SelectMany(hex => hex.Units)
            .Where(u => u.Key.Color == color && u.Key.Type.IsMilitary()).Sum(u => u.Value);
        var candidates = new List<(string Aim, double Urgency)>
        {
            ("cities", cities.Count < 3 ? 3.5 : cities.Count < 4 ? 1.5 : 0),
            ("income", main is not null && (main.CitySize < 3 || main.Mood != Mood.Happy)
                ? game.Age <= 2 ? 3 : 1.5
                : 0),
            ("wonder", cities.Count >= 3 && game.Age >= 3 ? 2.5 : 0),
            ("army", military < 4 && game.Age >= 2 ? 2 : military < 7 ? 1 : 0),
            ("objective", 2),
            ("advances", 1),
        };
        _aim = candidates.MaxBy(one => one.Urgency).Aim;
        // held for a few turns, or to the end of the age and the first turn of the next
        _aimUntil = AimTurns >= 90 ? game.Age * 3 + 4 : turn + AimTurns - 1;
    }

    private double AimBonus(GameState game, PlayerColor color) =>
        GoalBonus * Math.Clamp(AimProgress(game, color) - _aimRoot, -1, 2);

    // how far the aim has got, in steps of its own kind
    private double AimProgress(GameState game, PlayerColor color)
    {
        var cities = game.Cities(color);
        return _aim switch
        {
            "cities" => cities.Count * 2 + cities.Sum(city => game[city].CitySize) / 2.0,
            "income" => cities.Select(city => game[city].CitySize).DefaultIfEmpty(0).Max()
                        + cities.Count(city => game[city].Mood == Mood.Happy),
            "wonder" => game.Hexes.SelectMany(hex => hex.Wonders).Count(wonder => wonder.Color == color) * 3
                        + Math.Min(12, Enum.GetValues<Resource>()
                            .Where(resource => !resource.IsToken())
                            .Sum(resource => game.Amount(color, resource))) / 6.0
                        + Math.Min(5, game.Amount(color, Resource.CultureToken)) / 2.0,
            "army" => game.Hexes.SelectMany(hex => hex.Units)
                .Where(u => u.Key.Color == color && (u.Key.Type.IsMilitary() || u.Key.Type == UnitType.Ship))
                .Sum(u => u.Value),
            "advances" => Enum.GetValues<Advance>().Count(advance => game.HasAdvance(color, advance)),
            _ => game.Turn.Achieved.Count(done => done.Player == color) * 2
                 + HeuristicBrain2.PositionParts(game, color)[8],
        };
    }

    private IEnumerable<bool> Expand(Node node, PlayerColor color, Random dice, List<Node> next, int step)
    {
        var game = node.Game;
        var moves = BotMoves.For(game, color, dice);
        var weighed = _inner.Weighed(game, color, moves);
        var values = weighed.ToDictionary(one => one.Move, one => (double?)one.Points,
            (IEqualityComparer<BotMove>)ReferenceEqualityComparer.Instance);
        var ordered = weighed.OrderByDescending(one => one.Points)
            .Select(one => one.Move).ToList();
        var saved = GameSave.Serialize(game, history: false);

        Node? passing = null;
        var work = false;
        foreach (var move in Chosen(ordered, step == 0 ? FirstBranch : Branch, step == 0 ? FirstAlike : 2))
        {
            yield return true;
            var score = Math.Min(values.GetValueOrDefault(move) ?? 0, 2);
            var path = new List<(BotMove, string)>(node.Path) { (move, node.Print) };
            var left = Math.Max(0, game.ActionLimit - game.ActionsTaken - 1);

            if (move is EndTurnMove)
            {
                passing = node with { Path = path, Value = node.Position + ScoreShare * node.Scores + AimBonus(node.Game, color), Done = true };
                continue;
            }

            // a move left to chance is valued by what it is expected to bring, and the actions after it by a plain
            // rate: the rest of the turn is planned again once the dice have fallen
            Node Chanced() => node with
            {
                Path = path,
                Value = node.Position + ScoreShare * node.Scores + ChanceShare * score + ActionLeft * left
                        + AimBonus(node.Game, color),
                Done = true,
            };

            if (LeftToChance(game, color, move))
            {
                next.Add(Chanced());
                work |= Work(move);
                continue;
            }

            if (GameState.BotView(saved, game, color, dice) is not { } child || !Runs(child, move, dice))
            {
                continue;
            }

            if (child.Waiting.Any())
            {
                // the move asked something of the table that was not foreseen: like a move left to chance
                next.Add(Chanced());
                work |= Work(move);
                continue;
            }

            work |= Work(move);
            var done = child.ActionsTaken >= child.ActionLimit && !child.IsMoving;
            var position = HeuristicBrain2.Position(child, color);
            next.Add(new Node(child, path,
                position + ScoreShare * (node.Scores + score) + AimBonus(child, color)
                + (done ? 0 : ActionLeft * Math.Max(0, child.ActionLimit - child.ActionsTaken)),
                done, Fingerprint(child, color), position, node.Scores + score));
        }

        // the turn is ended with actions left only when there is nothing to spend them on
        if (passing is not null && (!work || game.ActionsTaken >= game.ActionLimit))
        {
            next.Add(passing);
        }
    }

    // an action that always brings something, unlike a march or an attempt at influence, which may only cost
    private static bool Work(BotMove move) =>
        move is AdvanceMove or FoundMove or HappinessMove or CollectMove or BuildMove or WonderMove or RecruitMove;

    // the same for the order without a plan: what brings something goes before ending the turn, however little
    // the new bot thinks of it
    private static IEnumerable<BotMove> Working(GameState game, IEnumerable<BotMove> ordered)
    {
        var list = ordered.ToList();
        var end = list.FindIndex(move => move is EndTurnMove);
        if (end < 0 || game.ActionsTaken >= game.ActionLimit)
        {
            return list;
        }

        var after = list.Skip(end + 1).ToList();
        return [.. list.Take(end), .. after.Where(Work), list[end], .. after.Where(move => !Work(move))];
    }

    // a move tried on a view: one the rules refuse, or one that cannot be carried out on the view at all,
    // is simply not a step of any plan
    private static bool Runs(GameState view, BotMove move, Random dice)
    {
        try
        {
            return view.ByTheApp(() => move.Run(view, dice));
        }
        catch (Exception)
        {
            return false;
        }
    }

    // the moves tried from a plan: the best of them, but not nine ways of doing the same thing, and the best
    // of each kind among them, so that a march is not crowded out by collectings
    private static List<BotMove> Chosen(List<BotMove> ordered, int branch, int alikeMost)
    {
        List<BotMove> chosen = [];
        var alike = new Dictionary<string, int>();
        foreach (var move in ordered)
        {
            if (chosen.Count >= branch)
            {
                break;
            }

            var kind = Coarse(move);
            if (alike.GetValueOrDefault(kind) < alikeMost)
            {
                alike[kind] = alike.GetValueOrDefault(kind) + 1;
                chosen.Add(move);
            }
        }

        foreach (var move in ordered)
        {
            if (chosen.Count >= branch + 4)
            {
                break;
            }

            if (!chosen.Any(one => one.GetType() == move.GetType()))
            {
                chosen.Add(move);
            }
        }

        if (ordered.FirstOrDefault(move => move is EndTurnMove) is { } end && !chosen.Contains(end))
        {
            chosen.Add(end);
        }

        return chosen;
    }

    private static string Coarse(BotMove move) => move switch
    {
        AdvanceMove advance => $"advance {advance.Advance}",
        BuildMove build => $"build {build.City} {build.Element}",
        CollectMove collect => $"collect {collect.City}",
        RecruitMove recruit => $"recruit {recruit.City}",
        MarchMove march => $"march {march.From}",
        HappinessMove => "happiness",
        FoundMove found => $"found {found.Field}",
        WonderMove wonder => $"wonder {wonder.City}",
        InfluenceMove influence => $"influence {influence.Target}",
        OtherMove other => $"other {other.Kind} {other.About}",
        _ => move.GetType().Name,
    };

    // a move whose outcome the dice, the deck or the fog decides: a battle begun, a tile turned over,
    // an influence roll. Cards played are let through and judged by whether the table then waits for something.
    private static bool LeftToChance(GameState game, PlayerColor color, BotMove move) => move switch
    {
        InfluenceMove => true,
        MarchMove march => march.Pirates > 0 || game[march.To] is var hex
            && (hex.IsFaceDown
                || hex.CityOwner is { } owner && owner != color
                || hex.Units.Any(unit => unit.Key.Color != color)),
        _ => false,
    };

    /// <summary>
    /// What of the table a plan depends on, said shortly: if the real table differs from what the plan expected
    /// at this step, something happened that the plan did not foresee. What lies under the fog is not said.
    /// </summary>
    private static string Fingerprint(GameState game, PlayerColor color)
    {
        var said = new StringBuilder();
        said.Append(game.Age).Append('/').Append(game.Round).Append('/').Append(game.Stage)
            .Append('/').Append(game.CurrentPlayer).Append('/').Append(game.ActionsTaken)
            .Append('/').Append(game.IsMoving ? 1 : 0);
        foreach (var wait in game.Waiting)
        {
            said.Append("|wait ").Append(wait.Kind).Append(' ').Append(wait.Player);
        }

        foreach (var player in game.Players.Append(PlayerColor.Barbarians))
        {
            said.Append('|').Append(player).Append(' ').Append(game.Points(player));
            foreach (var resource in Enum.GetValues<Resource>())
            {
                said.Append(' ').Append(game.Amount(player, resource));
            }

            foreach (var advance in Enum.GetValues<Advance>().Where(a => game.HasAdvance(player, a)))
            {
                said.Append(' ').Append(advance);
            }
        }

        foreach (var hex in game.Hexes)
        {
            said.Append('|').Append(hex.Coord.Column).Append(',').Append(hex.Coord.Row)
                .Append(' ').Append(hex.IsFaceDown ? "fog" : hex.Terrain.ToString())
                .Append(hex.IsBarren ? " barren" : "")
                .Append(' ').Append(hex.CityOwner).Append('/').Append(hex.CitySize).Append('/').Append(hex.Mood);
            foreach (var element in hex.CityElements.OrderBy(e => e.Key))
            {
                said.Append(' ').Append(element.Key).Append('=').Append(element.Value);
            }

            foreach (var wonder in hex.Wonders)
            {
                said.Append(" wonder ").Append(wonder.Type).Append('=').Append(wonder.Color);
            }

            foreach (var unit in hex.Units.OrderBy(u => u.Key.Color).ThenBy(u => u.Key.Type))
            {
                said.Append(' ').Append(unit.Key.Color).Append(' ').Append(unit.Key.Type)
                    .Append('x').Append(unit.Value);
            }
        }

        if (game.Cards is { } cards)
        {
            said.Append("|hand");
            foreach (var card in game.InHand(color, cards.Hand(color)).OrderBy(card => card.Id))
            {
                said.Append(' ').Append(card.Id);
            }
        }

        return said.ToString();
    }

    private static string Signature(BotMove move) => move switch
    {
        AdvanceMove advance => $"advance {advance.Advance} {advance.Study} {advance.Educate} {advance.Card?.Id}",
        BuildMove build => $"build {build.City} {build.Element} {build.Token} {build.Sea} {build.Card?.Id}",
        CollectMove collect => $"collect {collect.City} {collect.FreeEconomy} {collect.Smelt} "
                               + string.Join(",", collect.Picks.Select(pick => $"{pick.Field}:{pick.Resource}")),
        RecruitMove recruit => $"recruit {recruit.City} {string.Join(",", recruit.Order.Units)}",
        MarchMove march => $"march {march.From}->{march.To} {march.Roads} {march.Into} {march.City} "
                           + string.Join(",", march.Group.OrderBy(u => u.Key).Select(u => $"{u.Key}x{u.Value}")),
        HappinessMove happiness => "happiness " + string.Join(",",
            happiness.Levels.OrderBy(level => level.Key.Column).ThenBy(level => level.Key.Row)
                .Select(level => $"{level.Key}:{level.Value}")),
        FoundMove found => $"found {found.Field} {found.KeepSettler}",
        WonderMove wonder => $"wonder {wonder.City} {wonder.Card.Id}",
        InfluenceMove influence => $"influence {influence.From}->{influence.Target} {influence.Element} "
                                   + $"{influence.Unit} {influence.Arts} {influence.Card}",
        OtherMove other => $"other {other.Kind} {other.About}",
        _ => move.GetType().Name,
    };
}
