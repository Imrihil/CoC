using CoC.Game;
using Microsoft.Extensions.Logging.Abstractions;

namespace CoC.Tests;

/// <summary>
/// The computer player: its place at the table, and whole games played by bots that choose at random. Every question
/// the table asks has to have an answer among the moves offered, nothing may be thrown, and the table has to stay
/// within its limits and survive a save.
/// </summary>
public sealed partial class BotTests : IDisposable
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;
    private const int MostMoves = 20000;

    private static readonly HexCoord BlueCity = new(1, 2);
    private static readonly HexCoord East = new(2, 2);
    private static readonly HexCoord RedCity = new(7, 2);

    private readonly string _folder = Directory.CreateTempSubdirectory("coc-bot").FullName;
    private readonly CardStore _cards;

    // the table as the last game played left it
    private GameState? _last;

    public BotTests()
    {
        var at = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(at.FullName, "src", "CoC.Web", "Decks")))
        {
            at = at.Parent!;
        }

        _cards = new CardStore(Path.Combine(at.FullName, "src", "CoC.Web", "Decks"), _folder,
            NullLogger<CardStore>.Instance);
    }

    public void Dispose()
    {
        _cards.Dispose();
        Directory.Delete(_folder, true);
    }

    // ----- the place at the table -----

    [Fact]
    public void A_color_is_a_bot_or_an_ibo_and_not_both()
    {
        var game = GameState.Standard();

        Assert.True(game.SetIbo(Red, true));
        Assert.True(game.SetBot(Red, true));
        Assert.True(game.IsBot(Red));
        Assert.False(game.IsIbo(Red));
        Assert.True(game.SetIbo(Red, true));
        Assert.False(game.IsBot(Red));
        Assert.False(game.SetBot(PlayerColor.Barbarians, true));
    }

    [Fact]
    public void A_save_keeps_who_is_a_bot()
    {
        var game = GameState.Standard();
        Assert.True(game.SetBot(Red, true));

        var loaded = GameSave.TryDeserialize(GameSave.Serialize(game))!;
        loaded.Cards = game.Cards;

        Assert.Equal([Red], loaded.Bots);
    }

    // ----- a battle both sides have something to say in -----

    private sealed class Hands : ICardSource
    {
        public IReadOnlyList<Card> Hand(PlayerColor color) =>
            color == Red ? [new("A-1", CardKind.Action, "Karta") { Battle = BattleCard.HighMorale }] : [];

        public Card? Draw(PlayerColor color, CardKind kind, IReadOnlyCollection<string> held) => null;

        public bool Discard(PlayerColor color, string id) => true;
    }

    // two of Blue's infantry attack two of Red's, who holds a card for battle
    private static GameState Skirmish(params PlayerColor[] bots)
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        foreach (var color in bots)
        {
            Assert.True(game.SetBot(color, true));
        }

        Assert.True(AcceptWithInfantry(game));
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        Assert.True(game.ToggleAdvance(Blue, Advance.Tactics));
        Assert.True(game.ToggleAdvance(Red, Advance.Tactics));
        for (var i = 0; i < 2; i++)
        {
            Assert.True(game.AddUnit(BlueCity, Blue, UnitType.Infantry));
            Assert.True(game.AddUnit(East, Red, UnitType.Infantry));
        }

        game.Cards = new Hands();
        Assert.True(game.Move(BlueCity, East, new Dictionary<UnitType, int> { [UnitType.Infantry] = 2 }));
        return game;
    }

    [Fact]
    public void A_defending_bot_answers_before_the_attacker_throws()
    {
        var game = Skirmish(Blue, Red);
        Assert.True(game.AwaitsDefender);

        Assert.Equal(Red, game.BotDue);
        var moves = BotMoves.For(game, Red, new Random(1));
        Assert.DoesNotContain(moves, m => m is OtherMove { About: BattlePress { What: "throw" } });
        Assert.True(moves.Single(m => m is OtherMove { About: BattlePress { What: "ready" } })
            .Run(game, new Random(1)));

        Assert.Equal(Blue, game.BotDue);
        Assert.NotNull(Bot.Step(game, new Anything(), new Random(1)));
    }

    // the panel of the battle is closed for as long as a bot is due, so the bot has to let go of the table
    [Theory]
    [InlineData(BotKind.Classic)]
    [InlineData(BotKind.New)]
    [InlineData(BotKind.Planning)]
    [InlineData(BotKind.Strategic)]
    public void An_attacking_bot_leaves_the_table_to_a_defender_who_is_a_player(BotKind kind)
    {
        var game = Skirmish(Blue);
        var brain = BotBrains.Create(kind);
        var random = new Random(1);
        for (var press = 0; press < 10 && game.BotDue is not null; press++)
        {
            Assert.NotNull(Bot.Step(game, brain, random));
        }

        Assert.Null(game.BotDue);
        Assert.True(game.AwaitsDefender);
        Assert.Equal(Red, game.Mover);
        Assert.Null(game.Turn.Battle!.Attacker.Last);
        Assert.Null(Bot.Step(game, brain, random));

        // the word is kept in the save
        var loaded = GameSave.TryDeserialize(GameSave.Serialize(game))!;
        loaded.Cards = game.Cards;
        Assert.Null(loaded.BotDue);

        Assert.True(game.SayReady());
        Assert.Equal(Blue, game.BotDue);
        for (var press = 0; press < 10 && game.Turn.Battle is { Stage: BattleStage.Throw }; press++)
        {
            Assert.NotNull(Bot.Step(game, brain, random));
        }

        Assert.NotEqual(BattleStage.Throw, game.Turn.Battle?.Stage);
    }

    // ----- whole games -----

    // a kind of move first, then one of that kind, so that the rare ones get their turn too
    private sealed class Anything : IBotBrain
    {
        public IEnumerable<BotMove> Order(
            GameState game, PlayerColor color, IReadOnlyList<BotMove> moves, Random random)
        {
            var kinds = moves.GroupBy(Kind)
                .Select(group => group.OrderBy(_ => random.Next()).ToList())
                .ToList();
            while (kinds.Count > 0)
            {
                var at = random.Next(kinds.Count);
                yield return kinds[at][^1];
                kinds[at].RemoveAt(kinds[at].Count - 1);
                if (kinds[at].Count == 0)
                {
                    kinds.RemoveAt(at);
                }
            }
        }

        public static string Kind(BotMove move) =>
            move is OtherMove other ? other.Kind.ToString() : move.GetType().Name;
    }

    // ends a turn only now and then while there is anything else to do, and goes for the enemy when it can
    private sealed class Warlike : IBotBrain
    {
        private readonly Anything _any = new();

        public IEnumerable<BotMove> Order(
            GameState game, PlayerColor color, IReadOnlyList<BotMove> moves, Random random)
        {
            var attacks = moves.Where(m => m is MarchMove march && game.IsAttack(march.To)).ToList();
            if (attacks.Count > 0 && random.Next(3) == 0)
            {
                yield return attacks[random.Next(attacks.Count)];
            }

            var rest = random.Next(12) == 0 ? moves : moves.Where(m => m is not EndTurnMove).ToList();
            foreach (var move in _any.Order(game, color, rest, random))
            {
                yield return move;
            }

            foreach (var move in moves.Where(m => m is EndTurnMove))
            {
                yield return move;
            }
        }
    }

    // much to spend, much to do it with and wonders in hand, so that the rare moves get made
    private static void Enrich(GameState game, Random dice)
    {
        foreach (var color in game.Players)
        {
            foreach (var advance in Enum.GetValues<Advance>().OrderBy(_ => dice.Next()).Take(14))
            {
                if (!game.HasAdvance(color, advance))
                {
                    game.ToggleAdvance(color, advance);
                }
            }

            game.DrawByHand(color, CardKind.Wonder);
            game.DrawByHand(color, CardKind.Action);
            game.DrawByHand(color, CardKind.Action);
            Fill(game, color);
        }
    }

    private static void Fill(GameState game, PlayerColor color)
    {
        foreach (var resource in Enum.GetValues<Resource>().Where(r => r != Resource.Captive))
        {
            var room = (game.Limit(color, resource) ?? GameState.ResourceLimit) - game.Amount(color, resource);
            if (room > 0)
            {
                game.ChangeAmount(color, resource, room);
            }
        }
    }

    private GameState Table(int players, Variants variants, Random dice, string name)
    {
        var game = new GameState(2, 2);
        Assert.True(game.UseStandardMap(players));
        foreach (var color in game.Seating.Where(c => game.StartFields(c).Count > 0).ToList())
        {
            Assert.True(game.SetBot(color, true));
        }

        Assert.True(game.SetCivilizationMode(CivilizationMode.Random));
        game.SetVariants(variants);
        Attach(game, dice, name);
        Assert.True(game.AcceptMap(dice));
        return game;
    }

    private void Attach(GameState game, Random dice, string name)
    {
        game.Cards = _cards.For(name, dice);
        game.IboDice = dice;
        game.TileDraw = dice;
        game.Lots = dice;
    }

    // plays on until the game is over, and tells how often each kind of move was made
    private Dictionary<string, int> Play(
        int seed, int players, Variants? variants = null, bool rich = false,
        Func<PlayerColor, IBotBrain>? brains = null, Action<GameState>? watch = null)
    {
        var dice = new Random(seed);
        var name = $"game{seed}";
        var game = Table(players, variants ?? new Variants(), dice, name);
        IBotBrain plain = rich ? new Warlike() : new Anything();
        if (rich)
        {
            Enrich(game, dice);
        }

        var done = new Dictionary<string, int>();
        var refused = 0;
        for (var at = 0; at < MostMoves && game.Stage != GameStage.Over; at++)
        {
            Assert.True(game.BotDue is not null, $"nobody is due: {Describe(game)}");
            watch?.Invoke(game);
            var brain = brains?.Invoke(game.BotDue!.Value) ?? plain;
            BotMove? move;
            try
            {
                var before = at % 500 == 250 ? GameSave.Serialize(game) : null;
                move = Bot.Step(game, brain, dice, _ =>
                {
                    // now and then a refused move is checked for having left the table as it was
                    if (before is not null && refused++ % 20 == 0)
                    {
                        Assert.Equal(before, GameSave.Serialize(game));
                    }
                });
            }
            catch (Exception error)
            {
                throw new InvalidOperationException($"seed {seed}, move {at}: {Describe(game)}", error);
            }

            Assert.True(move is not null, $"seed {seed}, move {at}, stuck: {Describe(game)}");
            done[Anything.Kind(move)] = done.GetValueOrDefault(Anything.Kind(move)) + 1;
            if (rich && move is EndTurnMove)
            {
                Fill(game, game.CurrentPlayer);
            }

            Check(game, $"seed {seed}, move {at}, after {move}: {Describe(game)}");
            // now and then as after a restart
            if (at % 211 == 210)
            {
                var saved = GameSave.Serialize(game);
                game = GameSave.TryDeserialize(saved)!;
                Assert.NotNull(game);
                Assert.Equal(saved, GameSave.Serialize(game));
                Attach(game, dice, name);
            }
        }

        Assert.True(game.Stage == GameStage.Over, $"seed {seed} did not end: {Describe(game)}");
        _last = game;
        return done;
    }

    private static string Describe(GameState game) =>
        $"age {game.Turn.Age}.{game.Turn.Round} {game.Stage} {game.Turn.Step} {game.CurrentPlayer}, waits "
        + $"[{string.Join(", ", game.Waiting)}], due {game.BotDue}, raid {game.Raid?.Step}, chore {game.Chore?.Kind}, "
        + $"battle {game.Battle?.Stage}; " + string.Join(" | ", game.Log.TakeLast(6).Select(line => line.Text));

    // what has to hold between any two moves
    private static void Check(GameState game, string where)
    {
        foreach (var color in game.Players)
        {
            foreach (var resource in Enum.GetValues<Resource>())
            {
                var amount = game.Amount(color, resource);
                Assert.True(amount >= 0 && amount <= (game.Limit(color, resource) ?? int.MaxValue),
                    $"{color} has {amount} {resource}; {where}");
            }

            foreach (var type in Enum.GetValues<UnitType>())
            {
                var count = game.Hexes.Sum(h => h.Units.GetValueOrDefault((color, type)));
                Assert.True(count <= Box.Count(color, type), $"{color} has {count} of {type}; {where}");
            }

            foreach (var element in Enum.GetValues<CityElement>())
            {
                var count = game.Hexes.Count(h => h.CityElements.TryGetValue(element, out var owner) && owner == color);
                Assert.True(count <= Box.Count(color, element), $"{color} has {count} of {element}; {where}");
            }

            foreach (var hex in game.Hexes)
            {
                Assert.True(hex.Units.GetValueOrDefault((color, UnitType.Settler)) <= GameState.SettlerLimit,
                    $"{color} has too many settlers on {hex.Coord}; {where}");
                var army = hex.Units.Where(u => u.Key.Color == color && u.Key.Type.IsMilitary()).Sum(u => u.Value);
                var cap = game.ArmyCap(color, hex.Units.ContainsKey((color, UnitType.Leader)));
                // recruits over the limit are sent out, two armies meet in a battle, and ships carry their own
                Assert.True(army <= cap || game.CrowdedCity is not null || game.Battle is not null
                            || game.Aftermath is not null || game.Turn.Deploying.Count > 0 || !hex.IsLand,
                    $"{color} has an army of {army} on {hex.Coord}; {where}");
            }
        }
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 3)]
    [InlineData(3, 4)]
    [InlineData(4, 2)]
    public void A_game_between_random_bots_goes_to_the_end(int seed, int players) => Play(seed, players);

    [Theory]
    [InlineData(19, 3)]
    [InlineData(20, 4)]
    [InlineData(28, 3)]
    public void A_rich_and_warlike_game_between_random_bots_goes_to_the_end(int seed, int players)
    {
        var done = Play(seed, players, rich: true);

        Assert.Contains("Battle", done.Keys);
    }
}
