using CoC.Game;

namespace CoC.Tests;

public class SpendingTests
{
    private const PlayerColor Blue = PlayerColor.Blue;

    private static readonly HexCoord City = new(1, 2);

    private static (GameState Game, ActionFlow Flow) Table()
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(City, Blue));
        Assert.True(game.ToggleStartField(new(7, 2), PlayerColor.Red));
        Assert.True(TestTable.AcceptWithInfantry(game));
        foreach (var resource in new[] { Resource.Food, Resource.Wood, Resource.Ore })
        {
            game.ChangeAmount(Blue, resource, 2 - game.Amount(Blue, resource));
        }

        return (game, new ActionFlow(game));
    }

    [Fact]
    public void Nothing_is_spent_while_nothing_is_put_together()
    {
        var (_, flow) = Table();

        Assert.Empty(flow.Spending());
    }

    [Fact]
    public void What_is_recruited_is_shown_as_spent()
    {
        var (game, flow) = Table();
        flow.Click(City);
        flow.ChooseTask(CityTask.Recruit);

        flow.Count(UnitType.Settler, 1);

        var price = game.RecruitPrice(City, flow.Order());
        Assert.Equal(price.Total, flow.Spending().Values.Sum());
        Assert.Equal(flow.PaymentFor(price)[Resource.Food], flow.Spending()[Resource.Food]);
    }

    [Fact]
    public void The_advance_picked_is_shown_as_spent_the_way_it_is_paid()
    {
        var (_, flow) = Table();

        flow.PickAdvance(Advance.Storage);

        Assert.Equal(2, flow.Spending().Values.Sum());
    }

    [Fact]
    public void Roads_are_shown_as_spent_while_the_move_takes_them()
    {
        var (game, flow) = Table();
        Assert.True(game.ToggleAdvance(Blue, Advance.Roads));
        flow.Choose(TurnAction.Move);

        flow.ToggleRoads();

        Assert.Equal((1, 1), (flow.Spending()[Resource.Food], flow.Spending()[Resource.Ore]));
    }
}
