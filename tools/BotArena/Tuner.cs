using System.Diagnostics;
using System.Globalization;
using CoC.Game;

// The weights of the master bot set by play (simultaneous perturbation): each round all of them are nudged up or
// down at random, the two sets of weights play each other, and every weight moves a little the way of the set that
// came out ahead. The weights are kept in a file after every round, to go on from.
//
//   dotnet run --project tools/BotArena -- tune <rounds> <file> [budget] [pairs] [seed0]
static class Tuner
{
    // how far a weight is nudged, in parts of its own size
    private const double Nudge = 0.25;

    // how far it moves for a point of margin, and at most in one round
    private const double Rate = 0.0012;
    private const double Most = 0.06;

    public static int Run(string[] args)
    {
        if (args.Length < 2)
        {
            Console.WriteLine("usage: BotArena tune <rounds> <file> [budget] [pairs] [seed0]");
            return 1;
        }

        var rounds = int.Parse(args[0]);
        var file = args[1];
        var budget = args.Length > 2 ? int.Parse(args[2]) : 1000;
        var pairs = args.Length > 3 ? int.Parse(args[3]) : 16;
        var seed = args.Length > 4 ? int.Parse(args[4]) : 100000;
        var parallel = int.TryParse(Environment.GetEnvironmentVariable("PARALLEL"), out var at) ? at : 8;

        // the size of each weight, by which it is nudged and moved; the last is what an action in hand is worth
        var scale = Flat(HeuristicBrain5.Weights.Standard)
            .Select(weight => Math.Max(Math.Abs(weight), 0.15)).ToArray();
        var (weights, done) = File.Exists(file) ? Read(file) : (Flat(HeuristicBrain5.Weights.Standard), 0);

        using var table = new Arena();
        var random = new Random(seed + done);
        var recent = new Queue<double>();
        var watch = Stopwatch.StartNew();
        for (var round = done; round < done + rounds; round++)
        {
            var sides = weights.Select(_ => random.Next(2) == 0 ? -1.0 : 1.0).ToArray();
            var up = Of([.. weights.Select((w, i) => w + Nudge * scale[i] * sides[i])]);
            var down = Of([.. weights.Select((w, i) => w - Nudge * scale[i] * sides[i])]);
            var margins = new double?[2 * pairs];
            var from = seed + round * pairs;
            Parallel.For(0, 2 * pairs, new ParallelOptions { MaxDegreeOfParallelism = parallel }, game =>
            {
                try
                {
                    var result = table.Play(from + game / 2, 2,
                        () => new HeuristicBrain5 { Held = up, Budget = budget },
                        () => new HeuristicBrain5 { Held = down, Budget = budget },
                        game % 2 == 1);
                    margins[game] = result.Margin;
                }
                catch (Exception error)
                {
                    Console.WriteLine($"seed {from + game / 2} FAILED: {error.Message}");
                }
            });

            var margin = margins.OfType<double>().DefaultIfEmpty(0).Average();
            var pace = Rate / Math.Pow(1 + round / 100.0, 0.5);
            for (var i = 0; i < weights.Length; i++)
            {
                var step = Math.Clamp(pace * margin / Nudge * sides[i], -Most, Most);
                weights[i] += step * scale[i];
            }

            Write(file, weights, round + 1);
            recent.Enqueue(Math.Abs(margin));
            if (recent.Count > 20)
            {
                recent.Dequeue();
            }

            if ((round + 1) % 10 == 0)
            {
                Console.WriteLine(
                    $"round {round + 1}: mean |margin| {recent.Average():F2}, " +
                    $"{watch.Elapsed.TotalMinutes:F1} min");
            }
        }

        return 0;
    }

    private static double[] Flat(HeuristicBrain5.Weights weights) =>
        [.. weights.Early, .. weights.Late, weights.ActionLeft];

    public static HeuristicBrain5.Weights Of(double[] flat)
    {
        var features = HeuristicBrain5.Features;
        return new(flat[..features], flat[features..(2 * features)], flat[2 * features]);
    }

    public static (double[] Weights, int Rounds) Read(string file)
    {
        var lines = File.ReadAllLines(file);
        var weights = Flat(HeuristicBrain5.Weights.Standard);
        var features = HeuristicBrain5.Features;
        var rounds = int.Parse(lines[0].Split(' ')[1]);
        foreach (var line in lines.Skip(1))
        {
            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts[0] == "ActionLeft")
            {
                weights[2 * features] = double.Parse(parts[1], CultureInfo.InvariantCulture);
            }
            else if (Enum.TryParse<HeuristicBrain5.Feature>(parts[0], out var feature))
            {
                weights[(int)feature] = double.Parse(parts[1], CultureInfo.InvariantCulture);
                weights[features + (int)feature] = double.Parse(parts[2], CultureInfo.InvariantCulture);
            }
        }

        return (weights, rounds);
    }

    private static void Write(string file, double[] weights, int rounds)
    {
        var features = HeuristicBrain5.Features;
        var lines = new List<string> { $"rounds {rounds}" };
        lines.AddRange(Enum.GetValues<HeuristicBrain5.Feature>().Select(feature => string.Create(
            CultureInfo.InvariantCulture,
            $"{feature} {weights[(int)feature]:F3} {weights[features + (int)feature]:F3}")));
        lines.Add(string.Create(CultureInfo.InvariantCulture, $"ActionLeft {weights[2 * features]:F3}"));
        File.WriteAllLines(file, lines);
    }
}
