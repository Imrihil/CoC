using System.Diagnostics;

namespace CoC.Game;

// The looking ahead: copies of the game, the moves made on them, and the tables that come of it weighed.
public sealed partial class HeuristicBrain5
{
    // the plans kept at each step of the search, and of those how many may end in the same kind of move
    internal int Width { get; init; } = 14;

    internal int AlikeKept { get; init; } = 5;


    // moves in a plan at most: three actions, the groups of a march and what is done on the side
    private const int Depth = 14;

    // how often what is left to chance is tried
    internal int Samples { get; init; } = 4;


    // of the plans kept at a step, those from which what is left to chance is tried
    internal int Chancers { get; init; } = 3;

    // of the best plans those played a turn further, and how much what that turn brings counts
    internal int Rollouts { get; init; }

    internal double Foresight { get; init; } = 0.5;

    internal int Horizon { get; init; } = 1;

    // the answers the table may be waiting for before a move is seen through
    private const int Settling = 24;

    // the moves weighed for an answer given in the middle of a move
    private const int Answers = 14;

    // tables weighed for the plan under way
    private int _weighed;

    private double Weighed(GameState game, PlayerColor color)
    {
        _weighed++;
        return Value(game, color, Held);
    }

    // what a move that takes a step off a city's mood has to bring beyond what else there is
    internal double SpoilToll { get; init; } = 1.5;

    // a table reached by a plan: the toll is what the plan has to make up for, taken off what its tables are worth
    private sealed record Node(
        GameState Game, Node? Parent, BotMove? Move, ulong Before, double Rank, int Length, double Toll);

    // a plan seen to its end: the table it leaves where that is known, none where chance or a drawn card closes it
    private sealed record Ending(Node Node, BotMove? Last, double Value, int Length, GameState? Table);

    // the best plan found so far, and all of them where the best are to be looked at further
    private sealed class Found(bool keeping)
    {
        public Ending? Best { get; private set; }

        public List<Ending> All { get; } = [];

        // of two plans worth the same the shorter: a move that brings nothing is not made
        public void Take(Node node, BotMove? last, double value, GameState? table = null)
        {
            var ending = new Ending(node, last, value, node.Length + (last is null ? 0 : 1), table);
            if (keeping)
            {
                All.Add(ending);
            }

            if (Best is not { } best || value > best.Value + 1e-9
                || value > best.Value - 1e-9 && ending.Length < best.Length)
            {
                Best = ending;
            }
        }
    }

    // the color's own game to look ahead on: what it may know of it, with every color to be asked as a bot is
    private static GameState Look(GameState game, PlayerColor color, Random dice)
    {
        var sight = game.Sight(color, dice);
        sight.RestoreBots(sight.Players);
        return sight;
    }

    private IEnumerable<bool> Plan(GameState game, PlayerColor color, Random dice)
    {
        var watch = Stopwatch.StartNew();
        var root = Look(game, color, dice);
        var found = new Found(Rollouts > 0);
        var seen = new HashSet<ulong> { Print(root, color) };
        List<Node> layer = [new(root, null, null, Print(root, color), 0, 0, 0)];
        var samples = Enumerable.Range(0, Samples).Select(_ => dice.Next()).ToArray();
        _weighed = 0;
        var checkpoint = 0;
        for (var step = 0; step < Depth && layer.Count > 0; step++)
        {
            List<(Node Node, string Kind)> next = [];
            // past its budget, or its patience, the search goes on with the best plan alone to the end of the turn
            var width = _weighed >= Budget || watch.ElapsedMilliseconds > Patience ? 1 : Width;
            var at = 0;
            foreach (var node in layer.Take(width))
            {
                // what is left to chance is tried from the best plans only: it ends a plan, and costs the most to weigh
                foreach (var pause in Expand(node, color, dice, samples, seen, next, found, at++ < Chancers))
                {
                    // often enough that a page in the browser, many times slower, can draw in between
                    if (_weighed - checkpoint >= 8)
                    {
                        checkpoint = _weighed;
                        // what is done between the steps of thinking does not count against the time for it
                        watch.Stop();
                        yield return pause;
                        watch.Start();
                    }
                }

                if (width > 1 && (_weighed >= Budget || watch.ElapsedMilliseconds > Patience))
                {
                    break;
                }
            }

            var alike = new Dictionary<string, int>();
            layer =
            [
                .. next.OrderByDescending(one => one.Node.Rank)
                    .Where(one =>
                    {
                        var count = alike.GetValueOrDefault(one.Kind);
                        alike[one.Kind] = count + 1;
                        return count < AlikeKept;
                    })
                    .Take(Width)
                    .Select(one => one.Node),
            ];
        }

        if (found.Best is not { } chosen)
        {
            yield break;
        }

        // the best of them are played a turn further, and what that turn brings counts too
        if (Rollouts > 0 && found.All.Count > 1)
        {
            var tried = found.All.OrderByDescending(one => one.Value).Take(Rollouts).ToList();
            var gains = new Dictionary<Ending, double>(ReferenceEqualityComparer.Instance);
            foreach (var ending in tried)
            {
                if (watch.ElapsedMilliseconds > Patience)
                {
                    break;
                }

                if (ending.Table is { } table && Ahead(table, color, dice) is { } gain)
                {
                    gains[ending] = gain;
                }

                watch.Stop();
                yield return true;
                watch.Start();
            }

            if (gains.Count > 0)
            {
                // a plan closed by chance is taken to bring as much as the others do on the whole
                var mean = gains.Values.Average();
                chosen = tried.MaxBy(one => one.Value + Foresight * gains.GetValueOrDefault(one, mean))!;
            }
        }

        List<(BotMove, ulong)> plan = [];
        if (chosen.Last is { } last)
        {
            plan.Add((last, chosen.Node.Before));
        }

        for (var node = chosen.Node; node.Parent is { } parent; node = parent)
        {
            plan.Add((node.Move!, parent.Before));
        }

        plan.Reverse();
        foreach (var (move, before) in plan)
        {
            _plan.Enqueue((move, before));
        }
    }

    // the moves of a table worth looking at: those offered, attacks with all that can be spared, without what the
    // player's rules tell it to leave be
    private List<BotMove> Moves(GameState game, PlayerColor color, Random dice)
    {
        var offered = BotMoves.For(game, color, dice);
        List<BotMove> moves = [.. offered, .. Strongest(game, color)];
        moves.RemoveAll(move => Forbidden(game, color, move) || Angers(game, color, move) || Spent(move));
        // where the rules of play leave nothing for the first action, what they leave be is looked at after all
        if (Untouched(game, color) && !moves.Any(Acts))
        {
            moves.AddRange(offered.Where(move =>
                Takes(game, move) && !Rash(game, color, move) && !moves.Contains(move)));
        }

        return Sorted(game, Reinforced(game, color, moves));
    }

    private IEnumerable<bool> Expand(
        Node node, PlayerColor color, Random dice, int[] samples, HashSet<ulong> seen,
        List<(Node Node, string Kind)> next, Found found, bool chances)
    {
        var game = node.Game;
        var moves = Moves(game, color, dice);
        var work = false;
        var acted = false;
        var untouched = Untouched(game, color);
        var ends = false;
        var actions = game.ActionLimit - game.ActionsTaken;
        foreach (var move in moves)
        {
            if (move is EndTurnMove)
            {
                ends = true;
                continue;
            }

            yield return true;
            var toll = node.Toll + (Spoils(game, color, move) ? SpoilToll : 0);
            // a move left to chance is worth what it brings on the whole; the rest of the turn is planned once the
            // dice have fallen, the actions still in hand counted at a plain rate
            if (LeftToChance(game, move))
            {
                acted |= untouched && Takes(game, move);
                if (chances && Expected(game, color, move, samples) is var (value, left))
                {
                    found.Take(node, move, value + Held.ActionLeft * left - toll);
                }

                continue;
            }

            var child = game.Twin(dice);
            if (!Runs(child, move, dice))
            {
                continue;
            }

            Settle(child, color, dice);
            work |= Due(game, color, move);
            acted |= untouched && child.ActionsTaken > game.ActionsTaken;
            var print = Print(child, color);
            if (!seen.Add(print))
            {
                continue;
            }

            var weighed = Weighed(child, color) - toll;
            if (Drew(game, child, color))
            {
                // what was drawn is not known: the plan goes no further
                found.Take(node, move, weighed + Held.ActionLeft * Math.Max(0, child.ActionLimit - child.ActionsTaken));
            }
            else if (child.CurrentPlayer != color || child.Stage != GameStage.Turns)
            {
                found.Take(node, move, weighed, child);
            }
            else
            {
                var rank = weighed + Held.ActionLeft * Math.Max(0, child.ActionLimit - child.ActionsTaken);
                next.Add((new(child, node, move, print, rank, node.Length + 1, toll), Kind(move)));
            }
        }

        // the turn is ended with actions left only when there is nothing to spend them on, and never before the first
        // of them while anything can take it
        if (ends && (!work || actions <= 0) && !acted)
        {
            found.Take(node, moves.First(move => move is EndTurnMove), Weighed(game, color) - node.Toll, game);
        }
    }

    // what turns more would bring from the table: the others let theirs pass, and of the color's moves the one that
    // leaves the best table at once is made each time; null where no turn of its comes round within the age
    private double? Ahead(GameState table, PlayerColor color, Random dice)
    {
        var game = table.Twin(dice);
        double? gain = null;
        for (var turn = 0; turn < Horizon && Round(game, color, dice); turn++)
        {
            var start = Weighed(game, color);
            (game, var now) = Greedy(game, color, start, dice);
            gain = (gain ?? 0) + now - start;
        }

        return gain;
    }

    // the turns of the others, with nothing done in them, until it is the color's again
    private bool Round(GameState game, PlayerColor color, Random dice)
    {
        for (var passed = 0; passed < 8; passed++)
        {
            if (game.Stage != GameStage.Turns || passed > 0 && game.CurrentPlayer == color)
            {
                break;
            }

            if (!Runs(game, new EndTurnMove(), dice))
            {
                return false;
            }

            Settle(game, color, dice);
        }

        return game.Stage == GameStage.Turns && game.CurrentPlayer == color;
    }

    // a turn played move by move, each the best at once: the table it ends with and what that is worth
    private (GameState Game, double Value) Greedy(GameState game, PlayerColor color, double now, Random dice)
    {
        for (var made = 0; made < 6 && game.CurrentPlayer == color && game.ActionsTaken < game.ActionLimit; made++)
        {
            GameState? best = null;
            var value = double.NegativeInfinity;
            foreach (var move in Moves(game, color, dice))
            {
                if (move is EndTurnMove or EndMarchMove || LeftToChance(game, move))
                {
                    continue;
                }

                var child = game.Twin(dice);
                if (!Runs(child, move, dice))
                {
                    continue;
                }

                Settle(child, color, dice);
                var weighed = Weighed(child, color) - (Spoils(game, color, move) ? SpoilToll : 0);
                if (weighed > value)
                {
                    (best, value) = (child, weighed);
                }
            }

            if (best is null)
            {
                break;
            }

            (game, now) = (best, value);
        }

        return (game, now);
    }

    // a move whose outcome the dice or the fog decide: a battle begun, a tile turned over, an influence roll
    private static bool LeftToChance(GameState game, BotMove move) => move switch
    {
        InfluenceMove => true,
        MarchMove march => march.Pirates > 0 || game[march.To] is var hex
            && (hex.IsFaceDown
                || hex.CityOwner is { } owner && owner != game.CurrentPlayer
                || hex.Units.Keys.Any(unit => unit.Color != game.CurrentPlayer)),
        _ => false,
    };

    private static bool Drew(GameState before, GameState after, PlayerColor color) =>
        after.Cards is { } cards && before.Cards is { } held
        && cards.Hand(color).Any(card => card.Id.StartsWith(GameState.Unseen, StringComparison.Ordinal)
                                         && held.Hand(color).All(one => one.Id != card.Id));

    // what the move brings on the whole, tried with several throws and several ways the fog may lie, and the
    // actions then left; null where the rules refuse it
    private (double Value, double Left)? Expected(GameState game, PlayerColor color, BotMove move, int[] samples)
    {
        double value = 0, left = 0;
        var tried = 0;
        foreach (var sample in samples)
        {
            var dice = new Random(sample);
            var trial = game.Twin(dice);
            trial.Reshuffle(dice);
            if (!Runs(trial, move, dice))
            {
                if (tried == 0)
                {
                    return null;
                }

                continue;
            }

            Settle(trial, color, dice);
            value += Weighed(trial, color);
            left += trial.CurrentPlayer == color && trial.Stage == GameStage.Turns
                ? Math.Max(0, trial.ActionLimit - trial.ActionsTaken)
                : 0;
            tried++;
        }

        return tried == 0 ? null : (value / tried, left / tried);
    }

    // answers what the table asks after a move, each color as it weighs best, until the turn goes on or passes
    private void Settle(GameState game, PlayerColor color, Random dice)
    {
        HashSet<string>? given = null;
        for (var at = 0; at < Settling; at++)
        {
            // what does not stop everything else is left to the search itself; the status phase is not looked into
            var holding = game.Waiting.Where(wait => wait.Kind <= PendingKind.Event).Select(wait => wait.Kind).ToList();
            if (holding.Count == 0 || game.BotDue is not { } due)
            {
                return;
            }

            // an event not yet drawn is let go: what it would be nobody knows
            if (game.DrawnEvent is null && holding.All(kind => kind == PendingKind.Event))
            {
                game.ForgetEvent();
                continue;
            }

            var moves = BotMoves.For(game, due, dice)
                .Where(move => move is not EndTurnMove && (given is null || !given.Contains(Signature(move)))
                               && !Remade(game, move))
                .ToList();
            // a tile being laid is left as it lies: which way up is best is found out where it is asked for real
            if (game.Laying is not null && moves.LastOrDefault(move => move is OtherMove { About: ChoreAnswer }) is { } laid
                && Runs(game, laid, dice))
            {
                continue;
            }

            var best = moves.Count == 1 ? moves[0] : null;
            if (best is null)
            {
                var value = double.NegativeInfinity;
                foreach (var move in moves.Take(Answers))
                {
                    var trial = game.Twin(dice);
                    if (!Runs(trial, move, dice))
                    {
                        continue;
                    }

                    var weighed = Weighed(trial, due);
                    if (weighed > value)
                    {
                        (best, value) = (move, weighed);
                    }
                }
            }

            if (best is null || !Runs(game, best, dice))
            {
                return;
            }

            // the same answer given over and over would not let the table go on
            (given ??= []).Add(Signature(best));
        }
    }

    // every move as it is worth at once: what the table it leaves is worth beside the one there is
    private List<(BotMove Move, double Gain)> Ranked(
        GameState game, PlayerColor color, IReadOnlyList<BotMove> moves, Random dice, int? tries = null)
    {
        var sight = Look(game, color, dice);
        var now = Value(sight, color, Held);
        var samples = Enumerable.Range(0, tries ?? Samples).Select(_ => dice.Next()).ToArray();
        List<(BotMove, double)> ranked = [];
        foreach (var move in moves)
        {
            if (Forbidden(sight, color, move))
            {
                continue;
            }

            double gain;
            if (move is EndTurnMove)
            {
                gain = 0;
            }
            else if (LeftToChance(sight, move)
                     || move is OtherMove { Kind: Choice.Battle or Choice.Roll or Choice.Raid })
            {
                if (Expected(sight, color, move, samples) is not var (value, _))
                {
                    continue;
                }

                gain = value - now;
            }
            else
            {
                var child = sight.Twin(dice);
                if (!Runs(child, move, dice))
                {
                    continue;
                }

                Settle(child, color, dice);
                gain = Value(child, color, Held) - now;
            }

            // an exchange is only agreed to for a clear gain, and what angers the biggest city comes last
            if (move is OtherMove { Kind: Choice.Barter, About: not "no" })
            {
                gain -= 0.6;
            }

            if (Angers(sight, color, move))
            {
                gain -= 5;
            }

            if (Spoils(sight, color, move))
            {
                gain -= SpoilToll;
            }

            ranked.Add((move, gain));
        }

        // a move the rules forbid is still one the table may be waiting for
        if (ranked.Count == 0)
        {
            ranked.AddRange(moves.Select(move => (move, 0.0)));
        }

        return ranked;
    }

    // a move tried on a copy: one the rules refuse, or one that cannot be carried out on a copy at all, is simply not
    // a step of any plan
    private static bool Runs(GameState copy, BotMove move, Random dice)
    {
        try
        {
            return copy.ByTheApp(() => move.Run(copy, dice));
        }
        catch (Exception)
        {
            return false;
        }
    }

    // of the many ways of marching from one field to another a few are looked at: all that can go, one unit of a kind,
    // and a settler with one beside it; where chance decides, not the single units
    private static List<BotMove> Sorted(GameState game, List<BotMove> moves)
    {
        var most = new Dictionary<(HexCoord, HexCoord, bool), int>();
        foreach (var march in moves.OfType<MarchMove>())
        {
            var way = (march.From, march.To, march.City);
            most[way] = Math.Max(most.GetValueOrDefault(way), march.Group.Values.Sum());
        }

        var influenced = new HashSet<(HexCoord, CityElement?, (PlayerColor, UnitType)?)>();
        return
        [
            .. moves.Where(move => move switch
            {
                MarchMove march => march.Group.Values.Sum() is var count
                                   && (count == most[(march.From, march.To, march.City)]
                                       || count == 2 && march.Group.ContainsKey(UnitType.Settler)
                                       || count == 1 && !LeftToChance(game, march)),
                InfluenceMove influence =>
                    influenced.Add((influence.Target, influence.Element, influence.Unit)),
                _ => true,
            }),
        ];
    }

    // moves alike enough that a plan ending in one is not much unlike a plan ending in another
    private static string Kind(BotMove move) => move switch
    {
        AdvanceMove => "advance",
        BuildMove build => $"build {build.City}",
        CollectMove collect => $"collect {collect.City}",
        RecruitMove recruit => $"recruit {recruit.City}",
        MarchMove march => $"march {march.From} {march.To}",
        HappinessMove => "happiness",
        FoundMove => "found",
        WonderMove => "wonder",
        InfluenceMove => "influence",
        OtherMove other => $"other {other.Kind}",
        _ => move.GetType().Name,
    };
}
