using System.Diagnostics;
using System.Globalization;
using CoC.Game;

// The weights of the court bot set by play, a group of them at a time (cross entropy method): each generation tries
// so many multipliers for the groups, all on the same games against the thinking bot, and the next one is drawn
// around the best of them. What is sought is points, with the margin over the other bot counting half as much. The
// weights of the middle of the last generation are kept in a file, in the form the tuner writes them.
//
//   dotnet run --project tools/BotArena -- breed <generations> <file> [budget] [tries] [pairs] [seed0]
static class Breeder
{
    private static readonly (string Name, CourtBrain.Feature[] Features)[] Groups =
    [
        ("cities", [CourtBrain.Feature.Cities, CourtBrain.Feature.MoreCities]),
        ("size", [CourtBrain.Feature.Sizes, CourtBrain.Feature.CapitalSize, CourtBrain.Feature.Room]),
        ("harvest",
        [
            CourtBrain.Feature.Harvest1, CourtBrain.Feature.Harvest2, CourtBrain.Feature.HarvestRest,
            CourtBrain.Feature.FoodFields, CourtBrain.Feature.Kinds,
        ]),
        ("mood", [CourtBrain.Feature.Happy, CourtBrain.Feature.Angry, CourtBrain.Feature.CapitalHappy]),
        ("goods",
        [
            CourtBrain.Feature.Food, CourtBrain.Feature.MoreFood, CourtBrain.Feature.Wood, CourtBrain.Feature.Ore,
            CourtBrain.Feature.MoreMaterials, CourtBrain.Feature.Gold, CourtBrain.Feature.MoreGold,
            CourtBrain.Feature.Ideas, CourtBrain.Feature.MoreIdeas,
        ]),
        ("tokens",
        [
            CourtBrain.Feature.Mood, CourtBrain.Feature.MoreMood, CourtBrain.Feature.Culture,
            CourtBrain.Feature.MoreCulture,
        ]),
        ("advances",
        [
            CourtBrain.Feature.Advances, CourtBrain.Feature.AdvanceWorth, CourtBrain.Feature.Groups,
            CourtBrain.Feature.GroupsTwo, CourtBrain.Feature.Government, CourtBrain.Feature.Buildable,
        ]),
        ("buildings",
        [
            CourtBrain.Feature.Academy, CourtBrain.Feature.Port, CourtBrain.Feature.Temple, CourtBrain.Feature.Market,
            CourtBrain.Feature.Obelisk, CourtBrain.Feature.Observatory, CourtBrain.Feature.Fortress,
        ]),
        ("settlers",
        [
            CourtBrain.Feature.Settlers, CourtBrain.Feature.SettlerSpot, CourtBrain.Feature.Explored,
            CourtBrain.Feature.Frontier,
        ]),
        ("army",
        [
            CourtBrain.Feature.Army, CourtBrain.Feature.ArmyNear, CourtBrain.Feature.Ships,
            CourtBrain.Feature.Leader, CourtBrain.Feature.Prey,
        ]),
        ("rivals", [CourtBrain.Feature.Rivals, CourtBrain.Feature.RivalCities]),
        ("danger",
        [
            CourtBrain.Feature.Shortfall, CourtBrain.Feature.ExposedSettlers, CourtBrain.Feature.BarbarianRoom,
        ]),
        ("cards", [CourtBrain.Feature.ActionCards]),
        ("wonders",
        [
            CourtBrain.Feature.WonderCards, CourtBrain.Feature.WonderNear, CourtBrain.Feature.Wonders,
            CourtBrain.Feature.WonderInReach,
        ]),
        ("goal cards", [CourtBrain.Feature.ObjectiveCards]),
        ("goals met", [CourtBrain.Feature.ObjectiveMet]),
        ("goals near", [CourtBrain.Feature.ObjectiveNear, CourtBrain.Feature.ObjectiveOpen]),
        ("routes", [CourtBrain.Feature.Routes]),
        ("wonder way", [CourtBrain.Feature.WonderProgress]),
        ("chooser", [CourtBrain.Feature.Chooser]),
    ];

    // one multiplier for each group, as a power of e, and one for what an action in hand is worth
    private static int Length => Groups.Length + 1;

    public static int Run(string[] args)
    {
        if (args.Length < 2)
        {
            Console.WriteLine("usage: BotArena breed <generations> <file> [budget] [tries] [pairs] [seed0]");
            return 1;
        }

        var generations = int.Parse(args[0]);
        var file = args[1];
        var budget = args.Length > 2 ? int.Parse(args[2]) : 1200;
        var tries = args.Length > 3 ? int.Parse(args[3]) : 24;
        var pairs = args.Length > 4 ? int.Parse(args[4]) : 8;
        var seed = args.Length > 5 ? int.Parse(args[5]) : 300000;
        var parallel = int.TryParse(Environment.GetEnvironmentVariable("PARALLEL"), out var at) ? at : 8;

        var middle = new double[Length];
        var spread = Enumerable.Repeat(0.5, Length).ToArray();
        var random = new Random(seed);
        using var table = new Arena();
        var watch = Stopwatch.StartNew();
        for (var generation = 0; generation < generations; generation++)
        {
            // the middle itself is among the tries: how it does is how far the search has got
            var drawn = Enumerable.Range(0, tries)
                .Select(one => one == 0
                    ? (double[])middle.Clone()
                    : middle.Select((m, i) => m + spread[i] * Normal(random)).ToArray())
                .ToList();
            var points = new double[tries, 2 * pairs];
            var margins = new double[tries, 2 * pairs];
            var from = seed + generation * pairs;
            Parallel.For(0, tries * 2 * pairs, new ParallelOptions { MaxDegreeOfParallelism = parallel }, job =>
            {
                var (one, game) = (job / (2 * pairs), job % (2 * pairs));
                var weights = Made(drawn[one]);
                try
                {
                    var result = table.Play(from + game / 2, 2,
                        () => new CourtBrain { Held = weights, Budget = budget },
                        () => new ThinkingBrain { Budget = budget },
                        game % 2 == 1);
                    (points[one, game], margins[one, game]) = (result.A.Points, result.Margin);
                }
                catch (Exception error)
                {
                    Console.WriteLine($"seed {from + game / 2} FAILED: {error.Message}");
                }
            });

            var scored = Enumerable.Range(0, tries)
                .Select(one =>
                {
                    var games = Enumerable.Range(0, 2 * pairs).ToList();
                    var (got, lead) = (games.Average(g => points[one, g]), games.Average(g => margins[one, g]));
                    return (Try: drawn[one], Points: got, Margin: lead, Fitness: got + 0.5 * lead);
                })
                .ToList();
            var best = scored.OrderByDescending(s => s.Fitness).Take(Math.Max(2, tries / 4)).ToList();
            for (var i = 0; i < Length; i++)
            {
                var mean = best.Average(s => s.Try[i]);
                var deviation = Math.Sqrt(best.Average(s => (s.Try[i] - mean) * (s.Try[i] - mean)));
                // moved part of the way, and the spread never shut: the games are noisy
                middle[i] += 0.7 * (mean - middle[i]);
                spread[i] = Math.Max(0.12, 0.5 * spread[i] + 0.5 * deviation);
            }

            Tuner.Write(file, Tuner.Flat(Made(middle)), generation + 1);
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"gen {generation + 1}: middle {scored[0].Points:F2} pts {scored[0].Margin:+0.00;-0.00}, " +
                $"best {best[0].Points:F2} pts {best[0].Margin:+0.00;-0.00}, " +
                $"all {scored.Average(s => s.Points):F2} pts, {watch.Elapsed.TotalMinutes:F1} min"));
            Console.WriteLine("  " + string.Join(" ", Groups.Select((g, i) => string.Create(
                CultureInfo.InvariantCulture, $"{g.Name} {Math.Exp(middle[i]):F2}")))
                + string.Create(CultureInfo.InvariantCulture, $" action {Math.Exp(middle[^1]):F2}"));
        }

        return 0;
    }

    private static CourtBrain.Weights Made(double[] powers)
    {
        var standard = CourtBrain.Weights.Standard;
        var (early, late) = ((double[])standard.Early.Clone(), (double[])standard.Late.Clone());
        for (var group = 0; group < Groups.Length; group++)
        {
            foreach (var feature in Groups[group].Features)
            {
                early[(int)feature] *= Math.Exp(powers[group]);
                late[(int)feature] *= Math.Exp(powers[group]);
            }
        }

        return new(early, late, standard.ActionLeft * Math.Exp(powers[^1]));
    }

    private static double Normal(Random random) =>
        Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());
}
