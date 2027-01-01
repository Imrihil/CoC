using CoC.Game;

namespace CoC.Tests;

/// <summary>How the heuristic bot spreads its settlers and when it builds its cities up.</summary>
public class BotSettlingTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;
    private static readonly HexCoord BlueCity = new(0, 2);
    private static readonly HexCoord RedCity = new(8, 2);
    private static readonly HexCoord Field = new(4, 2);
    private static readonly HexCoord Beside = Field.Neighbours().First(next => next.Column == 3);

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

        return game;
    }

    private static IEnumerable<BotMove> Order(GameState game, params BotMove[] moves) =>
        new HeuristicBrain().Order(game, Blue, moves, new Random(1));

    private static MarchMove Walk(HexCoord from, HexCoord to, int settlers = 1) =>
        new(from, to, new Dictionary<UnitType, int> { [UnitType.Settler] = settlers });

    private static void Put(GameState game, HexCoord field, PlayerColor color, UnitType type, int count = 1)
    {
        for (var i = 0; i < count; i++)
        {
            Assert.True(game.AddUnit(field, color, type));
        }
    }

    // what both need for an obelisk
    private static void Arts(GameState game)
    {
        foreach (var color in new[] { Blue, Red })
        {
            Assert.True(game.ToggleAdvance(color, CityElement.Obelisk.Requirement()!.Value));
        }
    }

    // two cities of Red next to the field, for a route from it to go to
    private static void Markets(GameState game)
    {
        foreach (var city in Field.Neighbours().Where(next => next != Beside).Take(2))
        {
            Assert.True(game.ToggleCityElement(city, CityElement.Settlement, Red));
        }
    }

    private static void PassTo(GameState game, int age)
    {
        var random = new Random(1);
        for (var i = 0; game.Age < age && i < 500; i++)
        {
            if (game.Stage == GameStage.Turns)
            {
                Assert.True(game.EndTurn());
            }
            else
            {
                Assert.Contains(BotMoves.For(game, game.CurrentPlayer, random), move => move.Run(game, random));
            }
        }

        Assert.Equal(age, game.Age);
    }

    [Fact]
    public void A_quake_takes_no_more_than_it_must_while_the_game_is_young()
    {
        var game = Start();
        foreach (var city in new[] { new HexCoord(2, 2), new HexCoord(4, 1) })
        {
            Assert.True(game.ToggleCityElement(city, CityElement.Settlement, Blue));
        }

        game.Turn.Chores.Add(new Chore
        {
            Player = Blue, Kind = ChoreKind.Quake, Source = LogText.Verbatim("quake"), Left = 3,
        });
        var brain = new HeuristicBrain();
        var random = new Random(1);
        for (var i = 0; game.Chore is not null && i < 5; i++)
        {
            var moves = BotMoves.For(game, Blue, random);
            Assert.Contains(brain.Order(game, Blue, moves, random), move => move.Run(game, random));
        }

        // one has to go, and no settlement is given away for two points this early
        Assert.Null(game.Chore);
        Assert.Equal(2, game.Cities(Blue).Count);
    }

    // late in the game a building of one's own is worth more taken away for two points than left standing
    [Theory]
    [InlineData(1)]
    [InlineData(6)]
    public void A_quake_does_not_pay_a_rival_for_a_building_under_their_influence(int age)
    {
        var game = Start();
        Arts(game);
        var other = new HexCoord(2, 2);
        var third = new HexCoord(4, 1);
        foreach (var city in new[] { other, third })
        {
            Assert.True(game.ToggleCityElement(city, CityElement.Settlement, Blue));
        }

        Assert.True(game.ToggleCityElement(BlueCity, CityElement.Obelisk, Red));
        Assert.True(game.ToggleCityElement(other, CityElement.Obelisk, Red));
        Assert.True(game.ToggleCityElement(third, CityElement.Obelisk, Blue));
        game.Turn.Age = age;
        game.Turn.Chores.Add(new Chore
        {
            Player = Blue, Kind = ChoreKind.Quake, Source = LogText.Verbatim("quake"), Left = 3,
        });
        var brain = new HeuristicBrain();
        var random = new Random(1);
        for (var i = 0; game.Chore is not null && i < 5; i++)
        {
            var moves = BotMoves.For(game, Blue, random);
            Assert.Contains(brain.Order(game, Blue, moves, random), move => move.Run(game, random));
        }

        Assert.Null(game.Chore);
        Assert.Equal(Red, game[BlueCity].CityElements[CityElement.Obelisk]);
        Assert.Equal(Red, game[other].CityElements[CityElement.Obelisk]);
    }

    // the city that erupts takes all its buildings with it, the rival's among them
    [Fact]
    public void A_volcano_takes_a_city_that_pays_no_rival()
    {
        var game = Start();
        Arts(game);
        var mine = new HexCoord(2, 2);
        Assert.True(game.ToggleCityElement(mine, CityElement.Settlement, Blue));
        Assert.True(game.ToggleCityElement(mine, CityElement.Obelisk, Blue));
        Assert.True(game.ToggleCityElement(BlueCity, CityElement.Obelisk, Red));
        game.Turn.Age = 6;
        game.Turn.Chores.Add(new Chore
        {
            Player = Blue, Kind = ChoreKind.Volcano, Source = LogText.Verbatim("volcano"), Left = 1,
        });
        var brain = new HeuristicBrain();
        var random = new Random(1);
        var moves = BotMoves.For(game, Blue, random);
        Assert.Contains(brain.Order(game, Blue, moves, random), move => move.Run(game, random));

        Assert.Equal([BlueCity], game.Cities(Blue));
    }

    [Fact]
    public void The_biggest_city_keeps_its_only_field_of_a_kind()
    {
        var game = Start();
        var around = BlueCity.Neighbours().Where(game.Contains).ToList();
        game[around[0]].Terrain = Terrain.Forest;
        BotMove crowds = new FoundMove(around[0], false);
        BotMove apart = new FoundMove(Field, false);
        Put(game, around[0], Blue, UnitType.Settler);
        Put(game, Field, Blue, UnitType.Settler);

        Assert.Equal(apart, Order(game, crowds, apart).First());
    }

    [Fact]
    public void A_settler_would_rather_turn_over_a_new_tile_than_walk_known_ground()
    {
        var game = Start();
        var hidden = Beside;
        var known = Field.Neighbours().First(next => next != Beside);
        game[hidden].IsHidden = true;
        Put(game, Field, Blue, UnitType.Settler);
        BotMove find = Walk(Field, hidden);
        BotMove walk = Walk(Field, known);

        Assert.Equal(find, Order(game, walk, find, new EndTurnMove()).First());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_new_tile_waits_only_while_a_building_that_is_paid_for_does(bool paid)
    {
        // the start of a game on the standard map: a settler at home, new tiles to one side of it
        var game = new GameState(2, 2);
        Assert.True(game.UseStandardMap(2));
        Assert.True(game.AcceptMap(new Random(1)));
        var color = game.CurrentPlayer;
        var city = game.Cities(color)[0];
        Put(game, city, color, UnitType.Settler);
        if (paid)
        {
            // an obelisk could go up, were there a second city to let this one grow
            Assert.True(game.ToggleAdvance(color, CityElement.Obelisk.Requirement()!.Value));
            foreach (var resource in new[] { Resource.Food, Resource.Wood, Resource.Ore })
            {
                game.ChangeAmount(color, resource, 1);
            }
        }

        BotMove[] moves = [.. city.Neighbours().Where(game.Contains).Select(to => Walk(city, to))];
        var first = (MarchMove)new HeuristicBrain().Order(game, color, moves, new Random(1)).First();

        Assert.Equal(!paid, game[first.To].IsFaceDown);
    }

    [Fact]
    public void Settlers_never_walk_together_at_the_start_of_the_game()
    {
        var game = Start();
        Put(game, Field, Blue, UnitType.Settler);
        Put(game, Beside, Blue, UnitType.Settler);
        Put(game, Field, Blue, UnitType.Infantry);
        Put(game, new HexCoord(6, 2), Red, UnitType.Infantry);
        Assert.True(game.ToggleAdvance(Blue, Advance.Bartering));
        Assert.True(game.ToggleAdvance(Blue, Advance.TradeRoutes));
        Markets(game);
        BotMove joins = Walk(Beside, Field);

        // neither the escort nor the goods are reason enough yet
        Assert.DoesNotContain(joins, Order(game, joins));

        Put(game, BlueCity, Blue, UnitType.Settler);
        var out_ = BlueCity.Neighbours().First(game.Contains);
        BotMove both = Walk(BlueCity, out_, 2);
        BotMove one = Walk(BlueCity, out_);

        var order = Order(game, both, one).ToList();

        Assert.DoesNotContain(both, order);
        Assert.Contains(one, order);
    }

    [Fact]
    public void Later_settlers_share_a_field_to_trade_or_under_an_escort()
    {
        var game = Start();
        PassTo(game, 3);
        Put(game, Field, Blue, UnitType.Settler);
        Put(game, Beside, Blue, UnitType.Settler);
        BotMove joins = Walk(Beside, Field);

        Assert.DoesNotContain(joins, Order(game, joins));

        Markets(game);
        Assert.True(game.ToggleAdvance(Blue, Advance.Bartering));
        Assert.True(game.ToggleAdvance(Blue, Advance.TradeRoutes));
        Assert.Contains(joins, Order(game, joins));

        Assert.True(game.ToggleAdvance(Blue, Advance.TradeRoutes));
        Put(game, Field, Blue, UnitType.Infantry);
        Put(game, new HexCoord(6, 2), Red, UnitType.Infantry);
        Assert.Contains(joins, Order(game, joins));
    }

    [Fact]
    public void A_city_is_built_up_before_one_more_is_founded()
    {
        var game = Start();
        var second = new HexCoord(2, 2);
        Assert.True(game.ToggleCityElement(second, CityElement.Settlement, Blue));
        Assert.True(game.ToggleAdvance(Blue, Advance.Writing));
        foreach (var resource in new[] { Resource.Food, Resource.Wood, Resource.Ore })
        {
            game.ChangeAmount(Blue, resource, 2);
        }

        Put(game, Field, Blue, UnitType.Settler);
        BotMove build = new BuildMove(BlueCity, CityElement.Academy);
        BotMove found = new FoundMove(Field, false);

        Assert.Equal(build, Order(game, found, build, new EndTurnMove()).First());
    }
}
