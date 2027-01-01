using System.Diagnostics;
using CoC.Game;
using Microsoft.Extensions.Logging.Abstractions;

// Bot arena: whole games between two brains, no UI.
//
//   dotnet run --project tools/BotArena -- <brainA> <brainB> <pairs> <seed0> [players]
//
// Each pair plays the same seed twice with the brains swapped between the
// first two seated colors, so map and civilization luck cancel out. With
// more than two players the remaining colors play the quick brain.
// Brains are named by class: QuickBrain (the quick bot), ThinkingBrain (the
// thinking one) and CourtBrain (the court one).
//
// PARALLEL says how many games are played at once (1 where not set). A brain
// that stops thinking by the clock is weaker on a loaded machine, so compare
// such brains with few games at once.
//
// Output: one line per game, then the pair-difference mean with a 95%
// confidence interval, wins, points per game, and of each brain what its
// points are of, what it built, how long it thought, and how often it ended a
// turn with an action it could have spent.

if (args.Length >= 1 && args[0] == "tune")
{
    return Tuner.Run(args[1..]);
}

if (args.Length >= 1 && args[0] == "breed")
{
    return Breeder.Run(args[1..]);
}

if (args.Length < 4)
{
    Console.WriteLine("usage: BotArena <brainA> <brainB> <pairs> <seed0> [players]");
    Console.WriteLine("       BotArena tune <iterations> <file> (see README.md)");
    Console.WriteLine("brains: QuickBrain, ThinkingBrain, CourtBrain");
    return 1;
}

var (nameA, nameB) = (args[0], args[1]);
var pairs = int.Parse(args[2]);
var seed0 = int.Parse(args[3]);
var players = args.Length > 4 ? int.Parse(args[4]) : 2;
var parallel = int.TryParse(Environment.GetEnvironmentVariable("PARALLEL"), out var at) ? at : 1;

using var table = new Arena();
var results = new Arena.Result?[2 * pairs];
var watch = Stopwatch.StartNew();
Parallel.For(0, 2 * pairs, new ParallelOptions { MaxDegreeOfParallelism = parallel }, game =>
{
    var seed = seed0 + game / 2;
    var swapped = game % 2 == 1;
    try
    {
        var result = table.Play(seed, players, () => Arena.Brain(nameA), () => Arena.Brain(nameB), swapped);
        results[game] = result;
        Console.WriteLine(
            $"seed {seed} {(swapped ? "swapped" : "       ")} {result.Colors}: " +
            $"{nameA} {result.A.Points} - {result.B.Points} {nameB}");
    }
    catch (Exception error)
    {
        Console.WriteLine($"FAILED seed {seed} {(swapped ? "swapped" : "")}: {error}");
    }
});

var played = results.OfType<Arena.Result>().ToList();
var games = played.Count;
var pairDiffs = Enumerable.Range(0, pairs)
    .Where(pair => results[2 * pair] is not null && results[2 * pair + 1] is not null)
    .Select(pair => (results[2 * pair]!.Margin + results[2 * pair + 1]!.Margin) / 2)
    .ToList();
if (games == 0 || pairDiffs.Count == 0)
{
    return 1;
}

var wins = played.Sum(result => result.Margin > 0 ? 1 : result.Margin == 0 ? 0.5 : 0);
var mean = pairDiffs.Average();
var sd = pairDiffs.Count > 1
    ? Math.Sqrt(pairDiffs.Sum(d => (d - mean) * (d - mean)) / (pairDiffs.Count - 1)) : 0;
var se = sd / Math.Sqrt(pairDiffs.Count);
Console.WriteLine(
    $"pair diff mean {mean:+0.00;-0.00} sd {sd:F2} se {se:F2} " +
    $"95% CI [{mean - 2 * se:+0.00;-0.00}, {mean + 2 * se:+0.00;-0.00}] over {pairDiffs.Count} pairs");
var (pointsA, pointsB) = (played.Average(r => r.A.Points), played.Average(r => r.B.Points));
Console.WriteLine(
    $"== {nameA} vs {nameB}: {games} games, wins {wins}-{games - wins} " +
    $"({100 * wins / games:F0}%), points/game {pointsA:F2} vs {pointsB:F2} " +
    $"(diff {pointsA - pointsB:+0.00;-0.00}, total {pointsA + pointsB:F2}), {watch.Elapsed.TotalSeconds:F0}s");
Arena.Report(nameA, [.. played.Select(r => r.A)]);
Arena.Report(nameB, [.. played.Select(r => r.B)]);
return 0;

// where games are played: the decks of the repository and a folder for the hands, thrown away at the end
sealed class Arena : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("coc-arena").FullName;
    private readonly CardStore _cards;

    public Arena() => _cards = new CardStore(FindDecks(), _folder, NullLogger<CardStore>.Instance);

    public void Dispose()
    {
        _cards.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    // what one brain did in a game
    public sealed class Seat
    {
        public double Points { get; set; }
        public Dictionary<ScoreKind, double> Score { get; } = [];
        public int Cities { get; set; }
        public int Sizes { get; set; }
        public int Advances { get; set; }
        public int Turns { get; set; }

        // turns ended with an action in hand while an action would have brought something, turns with no action
        // taken at all, and turns ended with actions left only because what was left the player's rules forbid
        public int Passed { get; set; }
        public int Idle { get; set; }
        // of the idle turns, those in which something could have taken an action
        public int Skipped { get; set; }
        public int Held { get; set; }
        public int Moves { get; set; }

        // the moves made, by their kind, and the second activations of a city that took a step off its mood
        public Dictionary<string, int> Kinds { get; } = [];
        public Dictionary<ObjectiveGoal, int> Goals { get; } = [];
        // the goals on the objective cards left in hand
        public Dictionary<ObjectiveGoal, int> Missed { get; } = [];
        // what is left in the stores at the end
        public Dictionary<Resource, int> Left { get; } = [];
        // the wonders raised by the end
        public int Wonders { get; set; }
        // the cards still in hand at the end, by their kind
        public Dictionary<CardKind, int> Unused { get; } = [];
        public int Twice { get; set; }
        // the points the moves of each kind have changed: one's own, and those taken off the others
        public Dictionary<string, double> Gained { get; } = [];
        public Dictionary<string, double> Denied { get; } = [];
        public double Thought { get; set; }
        public double Longest { get; set; }
    }

    public sealed record Result(Seat A, Seat B, string Colors)
    {
        public double Margin => A.Points - B.Points;
    }

    // a brain by the name of its class; the court bot also with changes to try, in brackets:
    //   CourtBrain[Cities*1.5,ActionLeft=1.2,Budget=2000,file=weights.txt]
    // a feature times a factor or set to early/late, a setting of the search, or a file the tuner wrote
    public static IBotBrain Brain(string spec)
    {
        var bracket = spec.IndexOf('[');
        if (bracket >= 0)
        {
            return Variant.Of(spec[(bracket + 1)..].TrimEnd(']'));
        }

        return (IBotBrain)Activator.CreateInstance(
            typeof(GameState).Assembly.GetType($"CoC.Game.{spec}")
            ?? throw new ArgumentException($"no brain {spec}"))!;
    }

    public Result Play(int seed, int players, Func<IBotBrain> brainA, Func<IBotBrain> brainB, bool swapped)
    {
        var dice = new Random(seed);
        var game = new GameState(2, 2);
        if (!game.UseStandardMap(players))
        {
            throw new InvalidOperationException("standard map refused");
        }

        var seated = game.Seating.Where(c => game.StartFields(c).Count > 0).ToList();
        foreach (var color in seated)
        {
            game.SetBot(color, true);
        }

        game.SetCivilizationMode(CivilizationMode.Random);
        game.Cards = _cards.For($"arena{seed}-{(swapped ? "s" : "n")}-{Guid.NewGuid():N}", dice);
        game.IboDice = dice;
        game.TileDraw = dice;
        game.Lots = dice;
        if (!game.AcceptMap(dice))
        {
            throw new InvalidOperationException("map refused");
        }

        var colorA = seated[swapped ? 1 : 0];
        var colorB = seated[swapped ? 0 : 1];
        var brains = seated.ToDictionary(
            color => color,
            color => color == colorA ? brainA() : color == colorB ? brainB() : new QuickBrain());
        var seats = seated.ToDictionary(color => color, _ => new Seat());

        // TRACE=1 writes out every move and, at the start of each age, what each color has
        var trace = Environment.GetEnvironmentVariable("TRACE") is not null;
        var age = 0;
        // the last moves, to say what a game that goes on for ever is stuck at
        var lately = new Queue<string>();
        for (var move = 0; move < 20000 && game.Stage != GameStage.Over; move++)
        {
            if (trace && game.Age != age)
            {
                age = game.Age;
                foreach (var color in seated)
                {
                    Console.WriteLine(Summary(game, color, brains[color]));
                }
            }

            var due = game.BotDue ?? throw new InvalidOperationException($"nobody due at {move}");
            var seat = seats[due];
            var ends = game.Stage == GameStage.Turns && game.CurrentPlayer == due;
            var taken = game.ActionsTaken;
            // the table as it was, to be asked afterwards whether something could still have been done
            var before = ends && taken < game.ActionLimit ? game.Sight(due, new Random(move)) : null;
            var turn = $"{game.Age}.{game.Round}";
            var cities = game.Cities(due).ToDictionary(city => city, city => (Times: game.TimesActivated(city), game[city].Mood));
            var held = seated.ToDictionary(color => color, color => (double)game.Points(color));
            var watch = Stopwatch.StartNew();
            var made = Bot.Step(game, brains[due], dice) ?? throw new InvalidOperationException($"stuck at {move}");
            var thought = watch.Elapsed.TotalMilliseconds;
            if (trace)
            {
                Console.WriteLine($"  {due} {turn} a{taken} {CourtBrain.Signature(made)}");
            }

            lately.Enqueue($"{due} {game.Age}.{game.Round} {made}");
            if (lately.Count > 30)
            {
                lately.Dequeue();
            }

            seat.Moves++;
            var kind = made.GetType().Name.Replace("Move", "");
            if (made is OtherMove other)
            {
                kind = $"{other.Kind}";
            }

            var own = (double)game.Points(due) - held[due];
            var theirs = seated.Where(color => color != due).Sum(color => held[color] - (double)game.Points(color));
            seat.Gained[kind] = seat.Gained.GetValueOrDefault(kind) + own;
            seat.Denied[kind] = seat.Denied.GetValueOrDefault(kind) + theirs;
            seat.Kinds[kind] = seat.Kinds.GetValueOrDefault(kind) + 1;
            if (made is not EndTurnMove)
            {
                var soured = cities.Count(one => one.Value.Times > 0 && game.TimesActivated(one.Key) > one.Value.Times
                    && game[one.Key].Mood != one.Value.Mood);
                seat.Twice += soured;
                if (soured > 0 && trace)
                {
                    Console.WriteLine($"SOURED seed {seed} {due} {turn}: {CourtBrain.Signature(made)}");
                }
            }

            seat.Thought += thought;
            seat.Longest = Math.Max(seat.Longest, thought);
            if (made is not EndTurnMove)
            {
                continue;
            }

            seat.Turns++;
            seat.Idle += taken == 0 ? 1 : 0;
            // every turn a searching bot lets pass whole is written out with what it could have done
            if (taken == 0 && brains[due] is CourtBrain or ThinkingBrain)
            {
                var (said, could) = before is null ? ("no actions given", false) : Possible(before, due, move);
                seat.Skipped += could ? 1 : 0;
                Console.WriteLine($"IDLE seed {seed} {(swapped ? "swapped " : "")}{due} {turn}: {said}");
            }

            if (before is not null)
            {
                var work = BotMoves.For(before, due, new Random(move))
                    .Where(one => CourtBrain.Work(one) && one.Run(before.Twin(new Random(move)), new Random(move)))
                    .ToList();
                if (work.Any(one => CourtBrain.Due(before, due, one)))
                {
                    seat.Passed++;
                }
                else if (work.Count > 0)
                {
                    seat.Held++;
                }
            }
        }

        if (game.Stage != GameStage.Over)
        {
            throw new InvalidOperationException($"game did not end; the last moves:\n{string.Join('\n', lately)}");
        }

        foreach (var color in new[] { colorA, colorB })
        {
            var seat = seats[color];
            seat.Points = (double)game.Points(color);
            foreach (var (kind, points) in game.Score(color))
            {
                seat.Score[kind] = (double)points;
            }

            foreach (var done in game.Achieved.Where(done => done.Player == color))
            {
                seat.Goals[done.Goal] = seat.Goals.GetValueOrDefault(done.Goal) + 1;
            }

            seat.Wonders = game.Hexes.Sum(hex => hex.Wonders.Count(wonder => wonder.Color == color));
            foreach (var resource in Enum.GetValues<Resource>())
            {
                seat.Left[resource] = game.Amount(color, resource);
            }
            foreach (var card in game.InHand(color, game.Cards!.Hand(color)))
            {
                seat.Unused[card.Kind] = seat.Unused.GetValueOrDefault(card.Kind) + 1;
                foreach (var goal in new[] { card.Goal, card.BottomGoal })
                {
                    if (card.Kind == CardKind.Objective && goal is { } left)
                    {
                        seat.Missed[left] = seat.Missed.GetValueOrDefault(left) + 1;
                    }
                }
            }
            seat.Cities = game.Cities(color).Count;
            seat.Sizes = game.Cities(color).Sum(city => game[city].CitySize);
            seat.Advances = Enum.GetValues<Advance>().Count(advance => game.HasAdvance(color, advance));
        }

        return new(seats[colorA], seats[colorB], $"{colorA}/{colorB}");
    }

    private static string Summary(GameState game, PlayerColor color, IBotBrain brain) =>
        $"== age {game.Age} {color} {brain.GetType().Name}: points {game.Points(color)}, cities " +
        string.Join(" ", game.Cities(color).Select(city =>
            $"{city.Column},{city.Row}:{game[city].CitySize}{game[city].Mood.ToString()[0]}")) +
        ", units " + string.Join(" ", game.Hexes.SelectMany(hex => hex.Units.Where(u => u.Key.Color == color)
            .Select(u => $"{u.Key.Type}x{u.Value}@{hex.Coord.Column},{hex.Coord.Row}"))) +
        ", stock " + string.Join(" ", Enum.GetValues<Resource>().Where(r => game.Amount(color, r) > 0)
            .Select(r => $"{r} {game.Amount(color, r)}")) +
        $", advances {Enum.GetValues<Advance>().Count(advance => game.HasAdvance(color, advance))}";

    // the table of a turn let pass, and every move on it that would have taken an action
    private static (string Said, bool Could) Possible(GameState before, PlayerColor color, int move)
    {
        var could = false;
        var said = $"actions {before.ActionLimit - before.ActionsTaken}, stock " +
                   string.Join(" ", Enum.GetValues<Resource>().Where(r => before.Amount(color, r) > 0)
                       .Select(r => $"{r} {before.Amount(color, r)}")) +
                   ", cities " + string.Join(" ", before.Cities(color)
                       .Select(city => $"{before[city].CitySize}{before[city].Mood}")) +
                   ", units " + before.Hexes.Sum(hex => hex.Units
                       .Where(unit => unit.Key.Color == color).Sum(unit => unit.Value));
        var found = new SortedDictionary<string, int>();
        var others = 0;
        foreach (var one in BotMoves.For(before, color, new Random(move)))
        {
            var after = before.Twin(new Random(move));
            if (one is EndTurnMove || !one.Run(after, new Random(move)))
            {
                continue;
            }

            if (after.ActionsTaken <= before.ActionsTaken && !(after.IsMoving && !before.IsMoving))
            {
                others++;
                continue;
            }

            var rash = ThinkingBrain.Rash(before, color, one);
            could |= !rash;
            // a card or an ability is named, to be told from another
            var kind = (one is OtherMove ? ThinkingBrain.Signature(one) : one.GetType().Name.Replace("Move", ""))
                       + (rash ? " (attack without margin)"
                           : ThinkingBrain.Forbidden(before, color, one) ? " (forbidden)" : "");
            found[kind] = found.GetValueOrDefault(kind) + 1;
        }

        return (said + "; could take an action with: " +
                (found.Count == 0 ? "nothing" : string.Join(", ", found.Select(one => $"{one.Key} x{one.Value}"))) +
                $"; other moves {others}", could);
    }

    public static void Report(string name, List<Seat> seats)
    {
        var score = string.Join(", ", Enum.GetValues<ScoreKind>()
            .Select(kind => (Kind: kind, Mean: seats.Average(s => s.Score.GetValueOrDefault(kind))))
            .Where(one => one.Mean > 0)
            .Select(one => $"{one.Kind} {one.Mean:F1}"));
        var moves = seats.Sum(s => s.Moves);
        Console.WriteLine(
            $"{name}: {score}\n  cities {seats.Average(s => s.Cities):F1}, size {seats.Average(s => s.Sizes):F1}, " +
            $"advances {seats.Average(s => s.Advances):F1}; {1.0 * moves / seats.Count:F0} moves a game, " +
            $"{seats.Sum(s => s.Thought) / Math.Max(1, moves):F0} ms a move (longest {seats.Max(s => s.Longest):F0})\n  " +
            $"of {seats.Sum(s => s.Turns)} turns: ended with work left {seats.Sum(s => s.Passed)}, " +
            $"with only forbidden work left {seats.Sum(s => s.Held)}, with no action taken {seats.Sum(s => s.Idle)} (of those an action was possible in {seats.Sum(s => s.Skipped)})\n  " +
            $"a game: " + string.Join(", ", seats.SelectMany(s => s.Kinds.Keys).Distinct().Order()
                .Select(kind => $"{kind} {seats.Average(s => s.Kinds.GetValueOrDefault(kind)):F1}")) +
            $"; second activations that soured {seats.Average(s => s.Twice):F1}\n  " +
            $"points by move (taken off others): " + string.Join(", ", seats.SelectMany(s => s.Gained.Keys).Distinct()
                .Select(kind => (Kind: kind, Own: seats.Average(s => s.Gained.GetValueOrDefault(kind)),
                    Off: seats.Average(s => s.Denied.GetValueOrDefault(kind)),
                    Count: seats.Average(s => s.Kinds.GetValueOrDefault(kind))))
                .Where(one => Math.Abs(one.Own) >= 0.05 || Math.Abs(one.Off) >= 0.05)
                .OrderByDescending(one => one.Own)
                .Select(one => $"{one.Kind} {one.Own:F1} ({one.Off:F1})")) + "\n  " +
            $"held at the end: " + string.Join(", ", seats.SelectMany(s => s.Unused.Keys).Distinct().Order()
                .Select(kind => $"{kind} {seats.Average(s => s.Unused.GetValueOrDefault(kind)):F1}")) + "\n  " +
            $"stores at the end: " + string.Join(", ", Enum.GetValues<Resource>()
                .Select(resource => (Resource: resource, Mean: seats.Average(s => s.Left.GetValueOrDefault(resource))))
                .Where(one => one.Mean >= 0.05).Select(one => $"{one.Resource} {one.Mean:F1}")) + "\n  " +
            $"goals left in hand: " + string.Join(", ", seats.SelectMany(s => s.Missed.Keys).Distinct()
                .Select(goal => (Goal: goal, Count: seats.Sum(s => s.Missed.GetValueOrDefault(goal))))
                .OrderByDescending(one => one.Count).Select(one => $"{one.Goal} {one.Count}")) + "\n  " +
            $"goals in all: " + string.Join(", ", seats.SelectMany(s => s.Goals.Keys).Distinct()
                .Select(goal => (Goal: goal, Count: seats.Sum(s => s.Goals.GetValueOrDefault(goal))))
                .OrderByDescending(one => one.Count).Select(one => $"{one.Goal} {one.Count}")) +
            $"; wonders raised {seats.Sum(s => s.Wonders)}");
    }

    private static string FindDecks()
    {
        // Walk up from the binary (tools/BotArena/bin/...) and from the working
        // directory until src/CoC.Web/Decks shows up, so the arena runs both
        // from the repository root and from its own folder.
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
            {
                var candidate = Path.Combine(dir.FullName, "src", "CoC.Web", "Decks");
                if (Directory.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        throw new InvalidOperationException(
            "src/CoC.Web/Decks not found; run the arena from inside the repository");
    }
}
