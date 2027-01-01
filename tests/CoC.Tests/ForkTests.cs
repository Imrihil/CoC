using System.Collections;
using System.Reflection;
using CoC.Game;

namespace CoC.Tests;

/// <summary>
/// The quick copy of a game that a bot looks ahead on: it reads as the game it was made from, plays as a game loaded
/// from a save does, and shares nothing that could change.
/// </summary>
public sealed class ForkTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("coc-fork").FullName;
    private readonly CardStore _cards;

    public ForkTests()
    {
        var at = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(at.FullName, "src", "CoC.Web", "Decks")))
        {
            at = at.Parent!;
        }

        _cards = new CardStore(Path.Combine(at.FullName, "src", "CoC.Web", "Decks"), _folder,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<CardStore>.Instance);
    }

    public void Dispose()
    {
        _cards.Dispose();
        Directory.Delete(_folder, true);
    }

    private static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    [Theory]
    [InlineData("midgame.json")]
    // every property of a turn filled in, whether or not a game could stand like that
    [InlineData("every-field.json")]
    public void A_fork_reads_as_the_game_and_shares_nothing_that_changes(string name)
    {
        var game = GameSave.TryDeserialize(Fixture(name))!;

        var fork = game.Fork(null, new Random(1));

        Assert.Equal(GameSave.Serialize(game), GameSave.Serialize(fork));
        NothingShared(game, fork);
    }

    [Fact]
    public void Along_a_game_every_move_on_a_fork_does_what_it_does_on_a_loaded_copy()
    {
        var tried = 0;
        foreach (var seed in new[] { 3, 11 })
        {
            var game = Table(seed);
            var brains = game.Players.ToDictionary(p => p, _ => (IBotBrain)new HeuristicBrain2());
            var dice = new Random(seed * 13);
            for (var step = 0; step < 500 && game.Stage != GameStage.Over && game.BotDue is { } due; step++)
            {
                if (step % 23 == 0)
                {
                    var view = game.BotView(due, new Random(step))!;
                    var saved = GameSave.Serialize(view);
                    Assert.Equal(saved, GameSave.Serialize(view.Twin(new Random(1))));
                    var moves = BotMoves.For(view, due, new Random(step)).ToList();
                    for (var at = 0; at < moves.Count; at += Math.Max(1, moves.Count / 25))
                    {
                        var fork = view.Twin(new Random(at));
                        var loaded = GameState.BotView(saved, view, due, new Random(at))!;
                        // the view of a view shuffles the fog again; what lies there is to be the same
                        foreach (var hex in loaded.Hexes.Where(hex => hex.IsHidden))
                        {
                            hex.Terrain = view[hex.Coord].Terrain;
                        }

                        loaded.IboDice = loaded.TileDraw = loaded.Lots = new Random(at);
                        var onFork = fork.ByTheApp(() => moves[at].Run(fork, new Random(at * 7)));
                        var onLoaded = loaded.ByTheApp(() => moves[at].Run(loaded, new Random(at * 7)));
                        Assert.True(onFork == onLoaded, $"{moves[at]} at {step}");
                        Assert.Equal(GameSave.Serialize(loaded), GameSave.Serialize(fork));
                        tried++;
                    }

                    Assert.Equal(saved, GameSave.Serialize(view));
                }

                Assert.NotNull(Bot.Step(game, brains[due], dice));
            }
        }

        Assert.True(tried > 200, $"only {tried} moves tried");
    }

    [Fact]
    public void A_sight_tells_nothing_of_what_the_color_may_not_know()
    {
        var game = GameState.Standard();
        game.TileDraw = new Random(1);
        Assert.True(game.SetBot(PlayerColor.Blue, BotKind.New));
        Assert.True(game.SetBot(PlayerColor.Red, BotKind.New));
        game.AcceptMap();

        var seen = game.Sight(PlayerColor.Blue, new Random(5));
        var again = game.Sight(PlayerColor.Blue, new Random(5));

        Assert.Equal(GameSave.Serialize(seen), GameSave.Serialize(again));
        Assert.Equal(
            game.Hexes.Where(h => !h.IsHidden).Select(h => (h.Coord, h.Terrain)),
            seen.Hexes.Where(h => !h.IsHidden).Select(h => (h.Coord, h.Terrain)));
        Assert.Equal(
            game.Hexes.Where(h => h.IsHidden).Select(h => h.Terrain).Order(),
            seen.Hexes.Where(h => h.IsHidden).Select(h => h.Terrain).Order());
    }

    [Fact]
    public void A_sight_gives_the_others_as_many_cards_as_they_still_hold()
    {
        var game = Table(3);
        var brains = game.Players.ToDictionary(p => p, _ => (IBotBrain)new HeuristicBrain2());
        var dice = new Random(3);
        var withPlayed = 0;
        for (var step = 0; step < 500 && game.Stage != GameStage.Over && game.BotDue is { } due; step++)
        {
            var other = game.Players.First(p => p != due);
            var held = game.InHand(other, game.Cards!.Hand(other)).Count;
            if (held < game.Cards.Hand(other).Count)
            {
                var sight = game.Sight(due, new Random(step));
                Assert.Equal(held, sight.InHand(other, sight.Cards!.Hand(other)).Count);
                withPlayed++;
            }

            Assert.NotNull(Bot.Step(game, brains[due], dice));
        }

        Assert.True(withPlayed > 0, "no card was ever played");
    }

    private GameState Table(int seed)
    {
        var game = GameState.Standard();
        var lots = new Random(seed);
        game.TileDraw = lots;
        game.Lots = lots;
        game.IboDice = lots;
        foreach (var color in game.Seating.Where(c => game.StartFields(c).Count > 0))
        {
            game.SetBot(color, BotKind.New);
        }

        game.SetCivilizationMode(CivilizationMode.Random);
        game.Cards = _cards.For($"fork{seed}", lots);
        Assert.True(game.AcceptMap(lots));
        return game;
    }

    // every list, set, dictionary and object with a setter reachable from the one, none of it reachable from the other
    private static void NothingShared(GameState game, GameState fork)
    {
        var originals = Changeable(game);
        var copies = Changeable(fork);
        Assert.True(originals.Count > 100, $"only {originals.Count} things walked");
        var shared = copies.Keys.Where(originals.ContainsKey).Select(one => copies[one]).Distinct().ToList();
        Assert.True(shared.Count == 0, "shared: " + string.Join(", ", shared));
    }

    private static Dictionary<object, string> Changeable(GameState game)
    {
        var found = new Dictionary<object, string>(ReferenceEqualityComparer.Instance);
        var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
        Walk(game, "game");
        return found;

        void Walk(object? value, string path)
        {
            if (value is null or string or Delegate or LogText or Random or Scenario or Civilization or Card
                or LogEntry || value.GetType().IsPrimitive || value.GetType().IsEnum || !seen.Add(value))
            {
                return;
            }

            var type = value.GetType();
            if (value is IEnumerable items)
            {
                if (value is Array { Length: > 0 } || value is ICollection { Count: >= 0 })
                {
                    found.TryAdd(value, path);
                }

                var at = 0;
                foreach (var item in items)
                {
                    Walk(item, $"{path}[{at++}]");
                }

                return;
            }

            if (type.Namespace?.StartsWith("System") == true && !type.IsGenericType)
            {
                return;
            }

            if (type.Namespace == "CoC.Game" && type.GetMethod("<Clone>$") is null)
            {
                found.TryAdd(value, path);
            }

            for (var walked = type; walked is not null && walked != typeof(object); walked = walked.BaseType)
            {
                foreach (var field in walked.GetFields(
                             BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
                             | BindingFlags.DeclaredOnly))
                {
                    // the division of the map into regions is worked out anew, never written into
                    if (field.Name is "_division" or "Changed" or "_botPlay" or "_cards" or "<Cards>k__BackingField")
                    {
                        continue;
                    }

                    Walk(field.GetValue(value), $"{path}.{field.Name}");
                }
            }
        }
    }
}
