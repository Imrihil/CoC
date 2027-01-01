using CoC.Game;

namespace CoC.Tests;

/// <summary>The Chinese spreading by road, the Huns' cavalry and cities, and the allies of the pirates.</summary>
public class CivExtraMoveTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;
    private const PlayerColor Grey = PlayerColor.Barbarians;

    private static readonly HexCoord BlueCity = new(1, 2);
    private static readonly HexCoord East = new(2, 2);
    private static readonly HexCoord FarEast = new(3, 2);
    private static readonly HexCoord RedCity = new(8, 2);
    private static readonly HexCoord Sea = new(0, 2);
    private static readonly HexCoord OpenSea = new(0, 3);

    private static GameState Table(Civilization civilization, params Advance[] advances)
    {
        var game = new GameState(10, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, hex.Coord == Sea || hex.Coord == OpenSea ? Terrain.Water : Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        Assert.True(game.SetCivilization(Blue, civilization));
        Assert.True(AcceptWithInfantry(game));
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        foreach (var advance in advances)
        {
            Assert.True(game.ToggleAdvance(Blue, advance), $"{advance} was refused");
        }

        return game;
    }

    private static void Put(GameState game, HexCoord field, UnitType type, PlayerColor color = Blue, int count = 1)
    {
        for (var i = 0; i < count; i++)
        {
            Assert.True(game.AddUnit(field, color, type), $"{type} of {color} was refused");
        }
    }

    private static int Units(GameState game, HexCoord field, UnitType type, PlayerColor color = Blue) =>
        game[field].Units.GetValueOrDefault((color, type));

    [Fact]
    public void Settlers_spreading_may_go_by_road()
    {
        var game = Table(Civilization.China, Advance.Husbandry, Advance.Roads);
        game.Turn.Sprawling = true;
        Set(game, Resource.Food, 1);
        Set(game, Resource.Ore, 1);

        Assert.True(game.RunErrand(Errand.Sprawl, new ErrandStep(BlueCity, FarEast)));

        Assert.Equal(1, Units(game, FarEast, UnitType.Settler));
        Assert.Equal((0, 0), (game.Amount(Blue, Resource.Food), game.Amount(Blue, Resource.Ore)));
    }

    [Fact]
    public void Settlers_spreading_together_by_road_pay_once()
    {
        var game = Table(Civilization.China, Advance.Husbandry, Advance.Roads);
        Put(game, BlueCity, UnitType.Settler);
        game.Turn.Sprawling = true;
        Set(game, Resource.Food, 1);
        Set(game, Resource.Ore, 1);

        Assert.True(game.RunErrand(Errand.Sprawl, new ErrandStep(BlueCity, FarEast)));
        Assert.True(game.RunErrand(Errand.Sprawl, new ErrandStep(BlueCity, FarEast)));

        Assert.Equal(2, Units(game, FarEast, UnitType.Settler));
    }

    [Fact]
    public void New_cavalry_of_the_Huns_moves_once_each()
    {
        var game = Table(Civilization.Huns, Advance.Husbandry, Advance.Tactics);
        Put(game, BlueCity, UnitType.Cavalry);
        game.Turn.Galloping.Add(new UnitsAt(BlueCity, UnitType.Cavalry, 1));

        Assert.True(game.RunErrand(Errand.Gallop, new ErrandStep(BlueCity, East, UnitType.Cavalry)));

        Assert.Equal(1, Units(game, East, UnitType.Cavalry));
        Assert.Equal(0, game.Turn.Actions);
        Assert.Empty(game.ErrandSteps(Errand.Gallop));
    }

    [Fact]
    public void The_new_cavalry_may_charge()
    {
        var game = Table(Civilization.Huns, Advance.Husbandry, Advance.Tactics);
        Put(game, BlueCity, UnitType.Cavalry);
        Put(game, East, UnitType.Infantry, Red);
        game.Turn.Galloping.Add(new UnitsAt(BlueCity, UnitType.Cavalry, 1));

        Assert.True(game.RunErrand(Errand.Gallop, new ErrandStep(BlueCity, East, UnitType.Cavalry)));

        Assert.Equal((East, (HexCoord?)BlueCity), (game.Battle!.Field, game.Battle.From));
    }

    [Fact]
    public void A_city_of_the_Huns_takes_along_who_stands_in_it()
    {
        var game = Table(Civilization.Huns, Advance.Storage, Advance.Tactics);
        var infantry = Units(game, BlueCity, UnitType.Infantry);
        Assert.True(infantry > 0);

        Assert.True(game.Move(BlueCity, East,
            new Dictionary<UnitType, int> { [UnitType.Infantry] = infantry }, city: true));

        Assert.True(game[East].HasSettlement);
        Assert.False(game[BlueCity].HasSettlement);
        Assert.Equal(infantry, Units(game, East, UnitType.Infantry));
        Assert.Equal(0, Units(game, BlueCity, UnitType.Infantry));
    }

    [Fact]
    public void Pirates_are_no_enemy_to_their_ally_and_carry_what_it_has()
    {
        var game = Table(Civilization.Carthage, Advance.Fishing, Advance.Navigation);
        Assert.True(game.Has(Blue, CivPower.PirateAllies));
        Put(game, Sea, UnitType.Ship, Grey);

        Assert.True(game.Move(BlueCity, Sea, new Dictionary<UnitType, int> { [UnitType.Settler] = 1 }));

        Assert.Null(game.Battle);
        Assert.Equal(1, Units(game, Sea, UnitType.Settler));
        Assert.Equal(1, Units(game, Sea, UnitType.Ship, Grey));
        // the pirates' ship is room for the ally, and for nobody else
        Assert.Equal(game.ShipRoom(Blue), game.RoomOnShips(Sea, Blue));
        Assert.Equal(0, game.RoomOnShips(Sea, Red));
    }

    [Fact]
    public void Attacked_beside_the_pirates_the_ally_has_them_fight_on_its_side()
    {
        var game = Table(Civilization.Carthage, Advance.Fishing, Advance.Navigation);
        Put(game, Sea, UnitType.Ship, Grey);
        Put(game, Sea, UnitType.Ship, Blue);
        Put(game, OpenSea, UnitType.Ship, Red);
        Assert.True(game.ToggleAdvance(Red, Advance.Tactics));
        Assert.True(game.EndTurn());

        Assert.True(game.Move(OpenSea, Sea, new Dictionary<UnitType, int> { [UnitType.Ship] = 1 }));

        Assert.Equal(Blue, game.Battle!.Defender.Color);
        Assert.Equal(2, game.Fighters(false)[UnitType.Ship]);
    }
}
