using CoC.Game;

namespace CoC.Tests;

/// <summary>How the heuristic bot looks after its cities: their mood, their growth and the barbarians next door.</summary>
public class BotCityTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;
    private const PlayerColor Barbarians = PlayerColor.Barbarians;
    private static readonly HexCoord BlueCity = new(2, 2);
    private static readonly HexCoord RedCity = new(8, 2);
    private static readonly HexCoord Second = new(0, 2);

    private static GameState Start()
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        Assert.True(game.AcceptMap());
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        // the starting city is happy, and there is something beside food to collect around it
        Assert.True(game.SetMood(BlueCity, Mood.None));
        var around = BlueCity.Neighbours().Where(game.Contains).ToList();
        game[around[0]].Terrain = Terrain.Forest;
        game[around[1]].Terrain = Terrain.Mountains;
        return game;
    }

    private static List<BotMove> Order(GameState game, params BotMove[] moves) =>
        [.. new HeuristicBrain().Order(game, Blue, moves, new Random(1))];

    private static IReadOnlyList<BotMove> Offered(GameState game) => BotMoves.For(game, Blue, new Random(1));

    private static CollectMove Collect(GameState game, HexCoord city) =>
        Offered(game).OfType<CollectMove>().First(move => move.City == city);

    private static RecruitMove Raise(GameState game, HexCoord city) =>
        Offered(game).OfType<RecruitMove>().First(move => move.City == city
            && move.Order.Units.Keys.All(type => type == UnitType.Infantry));

    private static void Give(GameState game, int count, params Resource[] resources)
    {
        foreach (var resource in resources)
        {
            game.ChangeAmount(Blue, resource, count);
        }
    }

    private static void Put(GameState game, HexCoord field, PlayerColor color, int infantry)
    {
        for (var i = 0; i < infantry; i++)
        {
            Assert.True(game.AddUnit(field, color, UnitType.Infantry));
        }
    }

    private static HexCoord NextTo(GameState game, HexCoord field) =>
        field.Neighbours().First(next => game.Contains(next) && next.Column == field.Column + 1);

    [Fact]
    public void Nothing_that_brings_nothing_is_done_while_the_turn_can_be_ended()
    {
        var game = Start();
        // a card is worth no less than the culture token got for it, but more than gold while gold is short
        BotMove nothing = new OtherMove(Choice.Ability, (_, _) => true, new Bartered(null, Resource.CultureToken));
        BotMove gold = new OtherMove(Choice.Ability, (_, _) => true, new Bartered(null, Resource.Gold));

        // however the dice fall
        for (var seed = 0; seed < 50; seed++)
        {
            var order = new HeuristicBrain()
                .Order(game, Blue, [nothing, gold, new EndTurnMove()], new Random(seed)).ToList();

            Assert.DoesNotContain(nothing, order);
            Assert.Equal(gold, order[0]);
        }

        Give(game, 4, Resource.Gold);
        Assert.DoesNotContain(gold, Order(game, gold, new EndTurnMove()));

        // where the table wants an answer, one is given all the same
        Assert.Contains(nothing, Order(game, nothing));
    }

    [Fact]
    public void A_city_is_not_worked_twice_in_a_turn_with_nobody_at_the_gates()
    {
        var game = Start();
        Assert.True(Collect(game, BlueCity).Run(game, new Random(1)));
        var again = Collect(game, BlueCity);

        Assert.DoesNotContain(again, Order(game, again));
    }

    [Fact]
    public void A_city_about_to_fall_may_be_worked_twice_to_raise_defenders()
    {
        var game = Start();
        Give(game, 2, Resource.Food, Resource.Ore);
        Assert.True(game.ToggleAdvance(Red, Advance.Tactics));
        Put(game, NextTo(game, BlueCity), Red, 1);
        Assert.True(Collect(game, BlueCity).Run(game, new Random(1)));
        var raise = Raise(game, BlueCity);

        Assert.Equal(raise, Order(game, raise, new EndTurnMove())[0]);
    }

    [Fact]
    public void Defenders_that_would_not_hold_a_city_are_no_reason_to_spoil_its_mood()
    {
        var game = Start();
        Give(game, 2, Resource.Food, Resource.Ore);
        Assert.True(game.ToggleAdvance(Red, Advance.Tactics));
        // one more infantry against three changes next to nothing
        Put(game, NextTo(game, BlueCity), Red, 3);
        Assert.True(Collect(game, BlueCity).Run(game, new Random(1)));
        var raise = Raise(game, BlueCity);

        Assert.DoesNotContain(raise, Order(game, raise));
    }

    [Fact]
    public void A_main_city_is_made_happy_before_it_gives_goods()
    {
        var game = Start();
        Give(game, 2, Resource.MoodToken);
        BotMove cheer = new HappinessMove(new Dictionary<HexCoord, int> { [BlueCity] = 1 });

        Assert.Equal(cheer, Order(game, Collect(game, BlueCity), cheer, new EndTurnMove())[0]);
    }

    [Fact]
    public void A_main_city_is_cheered_before_it_is_built_up()
    {
        var game = Start();
        Assert.True(game.ToggleCityElement(Second, CityElement.Settlement, Blue));
        Assert.True(game.ToggleAdvance(Blue, Advance.Writing));
        Give(game, 2, Resource.Food, Resource.Wood, Resource.Ore, Resource.MoodToken);
        BotMove cheer = new HappinessMove(new Dictionary<HexCoord, int> { [BlueCity] = 1 });
        BotMove build = new BuildMove(BlueCity, CityElement.Academy);

        Assert.Equal(cheer, Order(game, build, cheer, new EndTurnMove())[0]);

        Assert.True(cheer.Run(game, new Random(1)));
        Assert.Equal(build, Order(game, build, new EndTurnMove())[0]);
    }

    [Fact]
    public void A_barbarian_army_next_door_is_met_with_defenders()
    {
        var game = Start();
        Give(game, 2, Resource.Food, Resource.Ore);
        Put(game, NextTo(game, BlueCity), Barbarians, 1);
        var raise = Raise(game, BlueCity);

        Assert.Equal(raise, Order(game, Collect(game, BlueCity), raise, new EndTurnMove())[0]);
    }

    [Fact]
    public void A_barbarian_army_is_sent_where_a_city_holds()
    {
        var game = Start();
        var army = NextTo(game, BlueCity);
        var open = army.Neighbours().First(next => next != BlueCity && game.Contains(next));
        Assert.True(game.ToggleCityElement(open, CityElement.Settlement, Blue));
        Put(game, army, Barbarians, 1);
        Put(game, BlueCity, Blue, 2);
        BotMove held = new OtherMove(Choice.Raid, (_, _) => true, new BarbarianStep(army, BlueCity));
        BotMove lost = new OtherMove(Choice.Raid, (_, _) => true, new BarbarianStep(army, open));

        Assert.Equal(held, Order(game, lost, held)[0]);
    }

    [Fact]
    public void A_mood_a_card_takes_is_taken_from_a_city_that_matters_least()
    {
        var game = Start();
        var others = new[] { Second, new HexCoord(4, 0) };
        foreach (var city in others)
        {
            Assert.True(game.ToggleCityElement(city, CityElement.Settlement, Blue));
        }

        game[BlueCity].MutableCityElements[CityElement.Temple] = Blue;
        Assert.True(game.SetMood(BlueCity, Mood.Happy));
        game.Turn.Chores.Add(new Chore
        {
            Player = Blue, Kind = ChoreKind.LowerMood, Source = LogText.Verbatim("flood"), Left = 1,
        });
        var random = new Random(1);

        Assert.Contains(new HeuristicBrain().Order(game, Blue, Offered(game), random), move => move.Run(game, random));

        Assert.Equal(Mood.Happy, game[BlueCity].Mood);
    }
}
