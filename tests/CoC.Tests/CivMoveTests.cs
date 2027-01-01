using CoC.Game;

namespace CoC.Tests;

public class CivMoveTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;

    private static readonly HexCoord BlueCity = new(1, 2);
    private static readonly HexCoord East = new(2, 2);
    private static readonly HexCoord FarEast = new(3, 2);
    private static readonly HexCoord RedCity = new(8, 2);

    // blue has the civilization, both a city and tactics, and everything else is what is asked for
    private static GameState Table(
        Civilization civilization, Terrain east = Terrain.Plain, Civilization? red = null)
    {
        var game = new GameState(10, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, hex.Coord == East ? east : Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        Assert.True(game.SetCivilization(Blue, civilization));
        if (red is { } other)
        {
            Assert.True(game.SetCivilization(Red, other));
        }

        Assert.True(game.AcceptMap());
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        Assert.True(game.ToggleAdvance(Blue, Advance.Tactics));
        return game;
    }

    private static void Put(GameState game, HexCoord field, UnitType type, PlayerColor color = Blue)
    {
        Assert.True(game.AddUnit(field, color, type), $"{type} of {color} was refused");
    }

    // the leader in that place on the board, on the field
    private static Dictionary<UnitType, int> Group(params UnitType[] units) =>
        units.GroupBy(u => u).ToDictionary(g => g.Key, g => g.Count());

    [Fact]
    public void Flood_plains_let_a_city_be_founded_on_a_wasteland()
    {
        var game = Table(Civilization.Egypt, Terrain.Wasteland);
        Put(game, East, UnitType.Settler);
        Assert.Equal(TurnRefusal.BadSite, game.CheckFoundCity(East));

        Learn(game, Advance.Irrigation);

        Assert.True(game.FoundCity(East));
    }

    [Fact]
    public void The_settler_that_founds_takes_its_weariness_with_it()
    {
        var game = Table(Civilization.Rome);
        Put(game, East, UnitType.Settler);
        Put(game, East, UnitType.Settler);
        game.Turn.Tired.Add(new UnitsAt(East, UnitType.Settler, 1));

        Assert.True(game.FoundCity(East));

        Assert.Empty(game.Turn.Tired);
    }

    [Fact]
    public void Raiders_hold_back_a_settler_without_an_escort()
    {
        var game = Table(Civilization.Rome, red: Civilization.Huns);
        Put(game, FarEast, UnitType.Settler);
        Put(game, new HexCoord(5, 2), UnitType.Infantry, Red);
        Assert.Equal(TurnRefusal.None, game.CheckFoundCity(FarEast));

        Assert.True(game.ToggleAdvance(Red, Advance.Tactics));
        Assert.Equal(TurnRefusal.Harried, game.CheckFoundCity(FarEast));

        Put(game, FarEast, UnitType.Infantry);
        Assert.Equal(TurnRefusal.None, game.CheckFoundCity(FarEast));
    }

    [Fact]
    public void Stelae_give_a_token_for_a_new_city()
    {
        var game = Table(Civilization.Maya);
        Learn(game, Advance.Arts);
        Put(game, FarEast, UnitType.Settler);

        Assert.True(game.FoundCity(FarEast));

        Assert.Contains(game.Gifts, gift => gift.Player == Blue);
    }

    [Fact]
    public void Dido_founds_a_city_without_an_action()
    {
        var game = Table(Civilization.Carthage);
        Put(game, FarEast, UnitType.Settler);
        Lead(game, FarEast, 1);

        Assert.True(game.FoundCity(FarEast));

        Assert.Equal(0, game.ActionsTaken);
    }

    [Fact]
    public void Boudica_keeps_the_settler_for_a_food()
    {
        var game = Table(Civilization.Celts);
        Put(game, FarEast, UnitType.Settler);
        Lead(game, FarEast, 0);
        Set(game, Resource.Food, 1);

        Assert.True(game.FoundCity(FarEast, keepSettler: true));

        Assert.Equal(1, game[FarEast].Units[(Blue, UnitType.Settler)]);
        Assert.Equal(0, game.Amount(Blue, Resource.Food));
    }

    [Fact]
    public void Founding_with_Boudica_asks_about_the_settler_before_it_is_done()
    {
        var game = Table(Civilization.Celts);
        Put(game, FarEast, UnitType.Settler);
        Lead(game, FarEast, 0);
        Set(game, Resource.Food, 1);
        var flow = new ActionFlow(game);
        flow.Choose(TurnAction.FoundCity);
        Assert.True(flow.Click(FarEast));

        Assert.True(flow.FoundCity());
        Assert.True(flow.AsksToKeepSettler);
        Assert.False(game[FarEast].HasSettlement);

        // pressed again, the button takes its question back
        Assert.True(flow.FoundCity());
        Assert.False(flow.AsksToKeepSettler);
        Assert.False(flow.AnswerSettler(keep: true));

        Assert.True(flow.FoundCity());
        Assert.True(flow.AnswerSettler(keep: false));

        Assert.True(game[FarEast].HasSettlement);
        Assert.False(game[FarEast].Units.ContainsKey((Blue, UnitType.Settler)));
        Assert.Equal(1, game.Amount(Blue, Resource.Food));
    }

    [Fact]
    public void Terracing_takes_a_settler_over_mountains()
    {
        var game = Table(Civilization.Maya, Terrain.Mountains);
        Learn(game, Advance.Irrigation);
        Put(game, BlueCity, UnitType.Settler);
        var settlers = game[BlueCity].Units[(Blue, UnitType.Settler)];

        Assert.True(game.Move(BlueCity, East, Group(UnitType.Settler)));
        Assert.True(game.EndMove());

        Assert.True(game.Move(East, FarEast, Group(UnitType.Settler)));
        Assert.Equal(settlers - 1, game[BlueCity].Units.GetValueOrDefault((Blue, UnitType.Settler)));
    }


    [Fact]
    public void Shipcraft_turns_infantry_into_a_ship_and_back()
    {
        var game = Table(Civilization.Vikings, Terrain.Water);
        Learn(game, Advance.Fishing);
        Put(game, BlueCity, UnitType.Infantry);
        var infantry = game[BlueCity].Units[(Blue, UnitType.Infantry)];

        Assert.True(game.Move(BlueCity, East, Group(UnitType.Infantry), into: UnitType.Ship));
        Assert.Equal(1, game[East].Units[(Blue, UnitType.Ship)]);
        Assert.True(game.EndMove());

        Assert.True(game.Move(East, BlueCity, Group(UnitType.Ship), into: UnitType.Settler));
        Assert.False(game[East].Units.ContainsKey((Blue, UnitType.Ship)));
        Assert.Equal(infantry - 1, game[BlueCity].Units.GetValueOrDefault((Blue, UnitType.Infantry)));
    }

    [Fact]
    public void Imperial_roads_join_cities_four_fields_apart()
    {
        var game = Table(Civilization.Rome);
        var far = new HexCoord(5, 2);
        Put(game, far, UnitType.Settler);
        Assert.True(game.FoundCity(far));
        Learn(game, Advance.Roads);
        Set(game, Resource.Food, 2);
        Set(game, Resource.Ore, 2);
        Put(game, BlueCity, UnitType.Infantry);

        Assert.True(game.Move(BlueCity, far, Group(UnitType.Infantry), roads: true));

        Assert.Equal(1, game[far].Units[(Blue, UnitType.Infantry)]);
    }

    [Fact]
    public void Akbar_is_worth_gold_in_a_city_of_his_own()
    {
        var game = Table(Civilization.India);
        Lead(game, East, 0);
        Set(game, Resource.Gold, 0);
        Assert.Equal(Resource.Gold, Assert.Single(game.MoveBonuses(sailing: false, leading: true)).Resource);

        Assert.True(game.Move(East, BlueCity, Group(UnitType.Leader)));

        Assert.Equal(1, game.Amount(Blue, Resource.Gold));
    }
}
