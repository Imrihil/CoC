using CoC.Game;
using Microsoft.Extensions.Logging.Abstractions;

namespace CoC.Tests;

/// <summary>The master bot: it spends its turns, and goes by the player's rules.</summary>
public sealed class BotMasterTests : IDisposable
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;
    private static readonly HexCoord Home = new(2, 2);
    private static readonly HexCoord Away = new(8, 2);

    private readonly string _folder = Directory.CreateTempSubdirectory("coc-master").FullName;
    private readonly CardStore _cards;

    public BotMasterTests()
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

    // all plain and explored, with Blue's happy city of size one at Home and Red's far off
    private static GameState Start(Func<HexCoord, Terrain>? terrain = null)
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, terrain?.Invoke(hex.Coord) ?? Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(Home, Blue));
        Assert.True(game.ToggleStartField(Away, Red));
        Assert.True(game.SetBot(Blue, BotKind.Master));
        Assert.True(game.AcceptMap());
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        return game;
    }

    private static void City(GameState game, HexCoord field, PlayerColor color) =>
        Assert.True(game.ToggleCityElement(field, CityElement.Settlement, color));

    // Blue's turn played from where the table stands
    private static List<BotMove> Play(GameState game, HeuristicBrain5? brain = null)
    {
        brain ??= new HeuristicBrain5();
        var random = new Random(3);
        List<BotMove> made = [];
        for (var i = 0; i < 40 && game.CurrentPlayer == Blue && game.Stage == GameStage.Turns; i++)
        {
            made.Add(Bot.Step(game, brain, random) ?? throw new InvalidOperationException("stuck"));
        }

        return made;
    }

    // ----- the turn is not passed -----

    // on a slow machine the thinking runs out before many plans are looked at
    [Theory]
    [InlineData(1, 5000)]
    [InlineData(5000, -1)]
    public void A_search_cut_short_does_not_pass_the_turn(int budget, int patience)
    {
        var game = Start();
        City(game, new HexCoord(4, 2), Blue);
        var brain = new HeuristicBrain5 { Budget = budget, Patience = patience };
        var random = new Random(3);

        var first = Bot.Step(game, brain, random);
        var second = Bot.Step(game, brain, random);

        Assert.IsNotType<EndTurnMove>(first);
        Assert.IsNotType<EndTurnMove>(second);
        Assert.Equal(Blue, game.CurrentPlayer);
    }

    [Theory]
    [InlineData(1, 7)]
    [InlineData(1, 8)]
    [InlineData(400, 9)]
    public void Along_a_whole_game_no_turn_ends_with_an_action_that_could_bring_something(int budget, int seed)
    {
        var game = GameState.Standard();
        var dice = new Random(seed);
        game.TileDraw = dice;
        game.Lots = dice;
        game.IboDice = dice;
        foreach (var color in game.Seating.Where(c => game.StartFields(c).Count > 0))
        {
            game.SetBot(color, BotKind.Master);
        }

        game.SetCivilizationMode(CivilizationMode.Random);
        game.Cards = _cards.For($"master{seed}-{budget}", dice);
        Assert.True(game.AcceptMap(dice));
        var brains = game.Players.ToDictionary(color => color, _ => new HeuristicBrain5 { Budget = budget });

        var turns = 0;
        for (var at = 0; at < 3000 && game.Stage != GameStage.Over; at++)
        {
            var due = game.BotDue ?? throw new InvalidOperationException($"nobody due at {at}");
            var before = game.Stage == GameStage.Turns && game.CurrentPlayer == due
                                                        && game.ActionsTaken < game.ActionLimit
                ? game.Sight(due, new Random(at))
                : null;
            var made = Bot.Step(game, brains[due], dice) ?? throw new InvalidOperationException($"stuck at {at}");
            if (made is EndTurnMove)
            {
                turns++;
                if (before is not null)
                {
                    var left = BotMoves.For(before, due, new Random(at))
                        .Where(move => HeuristicBrain5.Due(before, due, move))
                        .FirstOrDefault(move => move.Run(before.Twin(new Random(at)), new Random(at)));
                    Assert.True(left is null, $"age {game.Age}: ended with {left} still to be made");
                    // and a turn is never let pass whole while anything can take an action
                    var any = before.ActionsTaken > 0
                        ? null
                        : BotMoves.For(before, due, new Random(at))
                            .Where(move => HeuristicBrain5.Takes(before, move) && !HeuristicBrain5.Rash(before, due, move))
                            .FirstOrDefault(move => move.Run(before.Twin(new Random(at)), new Random(at)));
                    Assert.True(any is null, $"age {game.Age}: a turn let pass with {any} to be made");
                }
            }
        }

        Assert.Equal(GameStage.Over, game.Stage);
        Assert.True(turns >= 36, $"only {turns} turns");
    }

    [Fact]
    public void With_nothing_but_a_march_to_make_the_turn_is_not_let_pass()
    {
        // Blue has lost the city and has nothing to pay with: a lone unit may still be moved
        var game = Start();
        game[Home].Raze();
        while (game.RemoveUnit(Home, Blue, UnitType.Settler))
        {
        }

        Learn(game, Blue, Advance.Tactics);
        foreach (var resource in Enum.GetValues<Resource>())
        {
            Set(game, resource, 0);
        }

        Put(game, Home, Blue, UnitType.Infantry);

        var made = Play(game);

        Assert.IsType<MarchMove>(made[0]);
    }

    [Fact]
    public void A_threatened_city_is_not_razed_for_a_gold()
    {
        var game = Start();
        var town = new HexCoord(2, 0);
        City(game, town, Blue);
        Put(game, new HexCoord(3, 0), PlayerColor.Barbarians, UnitType.Infantry, 2);
        for (var turn = 0; turn < 6; turn++)
        {
            Assert.True(game.EndTurn());
        }

        for (var step = 0; step < 10 && game.RazableCities().Count == 0; step++)
        {
            if (!game.SkipSummaryStep())
            {
                Assert.Contains(Enum.GetValues<Advance>(), game.TakeFreeAdvance);
            }
        }

        Assert.Contains(town, game.RazableCities());
        var brain = new HeuristicBrain5();

        var first = brain.Order(game, Blue, BotMoves.For(game, Blue, new Random(1)), new Random(1)).First();

        Assert.False(first is OtherMove { About: HexCoord }, $"razed: {first}");
    }

    // ----- plans past the turn -----

    private sealed class Held(Card card) : ICardSource
    {
        public IReadOnlyList<Card> Hand(PlayerColor color) => color == Blue ? [card] : [];

        public Card? Draw(PlayerColor color, CardKind kind, IReadOnlyCollection<string> held) => null;
    }

    [Fact]
    public void A_wonder_that_can_be_raised_in_two_turns_is_worth_something_already()
    {
        var game = Start();
        City(game, new HexCoord(4, 2), Blue);
        var needed = Wonder.Arena.Requirement();
        game.Cards = new Held(new Card("W1", CardKind.Wonder, "Arena")
        {
            Raises = Wonder.Arena,
            Cost = new() { [Resource.Ore] = 5, [Resource.Wood] = 4, [Resource.CultureToken] = 5 },
        });
        foreach (var advance in new[] { Advances.WonderBuilding, needed })
        {
            foreach (var one in new[] { advance.Group().Top(), advance })
            {
                if (!game.HasAdvance(Blue, one))
                {
                    Learn(game, one);
                }
            }
        }

        Set(game, Resource.Ore, 5);
        Set(game, Resource.Wood, 4);
        double Reach(int culture)
        {
            Set(game, Resource.CultureToken, culture);
            var parts = new double[HeuristicBrain5.Features];
            HeuristicBrain5.Weigh(game, Blue, parts);
            return parts[(int)HeuristicBrain5.Feature.WonderInReach];
        }

        // all paid for but the culture, which nothing collects
        Assert.Equal(0, Reach(4));
        Assert.True(Reach(5) > 0);
    }

    // ----- the player's rules -----

    [Fact]
    public void A_threatened_city_is_given_one_defender_more_than_come()
    {
        var game = Start();
        Learn(game, Red, Advance.Tactics);
        var army = new HexCoord(4, 2);
        Put(game, army, Red, UnitType.Infantry, 2);
        Put(game, Home, Blue, UnitType.Infantry);
        Set(game, Resource.Food, 2);
        Set(game, Resource.Ore, 5);
        Set(game, Resource.Wood, 5);

        Play(game);

        Assert.Equal(3, game[Home].Units.GetValueOrDefault((Blue, UnitType.Infantry)));
    }

    [Fact]
    public void An_attack_with_no_one_more_than_it_faces_is_not_looked_at()
    {
        var game = Start();
        Learn(game, Advance.Tactics);
        var field = Away.Neighbours().First(game.Contains);
        Put(game, field, Blue, UnitType.Infantry, 1);
        Put(game, Away, Red, UnitType.Infantry);

        var appraisal = new HeuristicBrain5().Appraise(game, Blue, BotMoves.For(game, Blue, new Random(1)));

        Assert.All(appraisal.Where(one => one.Move is MarchMove march && march.To == Away),
            one => Assert.Null(one.Value));
    }

    [Fact]
    public void A_second_settler_is_not_led_to_a_field_with_one_early_on()
    {
        var game = Start();
        var field = Home.Neighbours().First(game.Contains);
        Put(game, field, Blue, UnitType.Settler);
        Put(game, Home, Blue, UnitType.Settler);

        var joining = BotMoves.For(game, Blue, new Random(1)).OfType<MarchMove>()
            .First(march => march.To == field && march.Group.ContainsKey(UnitType.Settler));

        Assert.True(HeuristicBrain5.Forbidden(game, Blue, joining));
    }

    [Fact]
    public void A_smaller_city_is_not_worked_twice_while_there_is_something_else_to_do()
    {
        var game = Start();
        var smaller = new HexCoord(4, 2);
        City(game, smaller, Blue);
        Learn(game, CityElement.Academy.Requirement()!.Value);
        Assert.True(game.ToggleCityElement(Home, CityElement.Academy, Blue));
        Set(game, Resource.Food, 0);
        var random = new Random(1);
        CollectMove From(HexCoord city) => BotMoves.For(game, Blue, random).OfType<CollectMove>()
            .First(move => move.City == city);
        Assert.True(From(smaller).Run(game, random));

        var again = From(smaller);

        Assert.True(HeuristicBrain5.Spoils(game, Blue, again));
        Assert.False(HeuristicBrain5.Due(game, Blue, again));
        Assert.True(HeuristicBrain5.Due(game, Blue, From(Home)));
    }

    [Fact]
    public void The_bot_says_what_its_moves_are_worth_and_changes_nothing()
    {
        var game = Start();
        Set(game, Resource.Food, 0);
        var saved = GameSave.Serialize(game);

        var appraisal = new HeuristicBrain5().Appraise(game, Blue, BotMoves.For(game, Blue, new Random(1)));

        Assert.Contains(appraisal, one => one.Move is CollectMove && one.Value > 0);
        Assert.Equal(saved, GameSave.Serialize(game));
    }

    [Fact]
    public void A_search_counted_in_tables_comes_to_the_same_move_every_time()
    {
        var game = Start();
        City(game, new HexCoord(4, 2), Blue);
        var moves = BotMoves.For(game, Blue, new Random(7));

        var once = new HeuristicBrain5().Order(game, Blue, moves, new Random(7)).First();
        var again = new HeuristicBrain5().Order(game, Blue, moves, new Random(7)).First();

        Assert.Equal(HeuristicBrain5.Signature(once), HeuristicBrain5.Signature(again));
    }
}
