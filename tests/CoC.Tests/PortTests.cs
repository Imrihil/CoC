using CoC.Game;

namespace CoC.Tests;

public class PortTests
{
    private const PlayerColor Blue = PlayerColor.Blue;

    private static readonly HexCoord City = new(1, 2);
    private static readonly HexCoord Inland = new(5, 2);
    private static readonly HexCoord West = new(0, 2);
    private static readonly HexCoord East = new(2, 2);

    // two cities of one player, the first between two seas and the second away from any
    private static GameState Table()
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, hex.Coord == West || hex.Coord == East ? Terrain.Water : Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(City, Blue));
        Assert.True(game.ToggleStartField(Inland, Blue));
        Assert.True(game.ToggleStartField(new(7, 2), PlayerColor.Red));
        Assert.True(game.AcceptMap());
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        Assert.True(game.ToggleAdvance(Blue, Advance.Fishing));
        return game;
    }

    [Fact]
    public void A_port_stands_only_in_a_city_by_the_sea()
    {
        var game = Table();

        Assert.Equal(CityRefusal.NoSea, game.CheckToggleCityElement(Inland, CityElement.Port, Blue));
        Assert.False(game.ToggleCityElement(Inland, CityElement.Port, Blue));
        Assert.Contains(CityRefusal.NoSea, game.BuildingRefusals(Inland, CityElement.Port, Blue));
        Assert.True(game.ToggleCityElement(City, CityElement.Port, Blue));
    }

    [Fact]
    public void A_port_leads_to_one_sea_and_can_be_turned_to_another()
    {
        var game = Table();
        Assert.Null(game.PortSea(City));
        Assert.True(game.ToggleCityElement(City, CityElement.Port, Blue));
        Assert.Equal(West, game.PortSea(City));

        Assert.True(game.SetPortSea(City, East));
        Assert.False(game.SetPortSea(City, Inland));

        Assert.Equal(East, game.PortSea(City));
        var loaded = GameSave.TryDeserialize(GameSave.Serialize(game))!;
        Assert.Equal(East, loaded.PortSea(City));

        // taking it over changes its color, not where it stands
        Assert.True(game.ToggleCityElement(City, CityElement.Port, PlayerColor.Red));
        Assert.Equal(East, game.PortSea(City));
    }

    [Fact]
    public void Ships_are_put_on_the_sea_the_port_was_built_on()
    {
        var game = Table();
        var flow = new ActionFlow(game);
        // food is there from the start
        Assert.True(game.ChangeAmount(Blue, Resource.Ore, 1));
        Assert.True(game.ChangeAmount(Blue, Resource.Wood, 1));

        flow.Choose(TurnAction.ActivateCity);
        flow.Click(City);
        flow.ChooseTask(CityTask.Build);
        flow.ChooseElement(CityElement.Port);
        Assert.Equal(West, flow.PortChoice);
        flow.Click(East);
        Assert.Contains(flow.Marks(), m => m.Field == East && m.Kind == MarkKind.Chosen);

        Assert.True(flow.Build());
        Assert.Equal(East, game.PortSea(City));

        Assert.True(game.ChangeAmount(Blue, Resource.Wood, 2));
        var order = new RecruitOrder(new Dictionary<UnitType, int> { [UnitType.Ship] = 1 });
        Assert.True(game.Recruit(City, order, game.RecruitPrice(City, order).Suggest(r => game.Amount(Blue, r))!));
        Assert.True(game[East].Units.ContainsKey((Blue, UnitType.Ship)));
    }
}
