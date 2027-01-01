using CoC.Game;

namespace CoC.Tests;

public class RoadTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;

    private static readonly HexCoord BlueCity = new(1, 2);
    private static readonly HexCoord RedCity = new(7, 2);
    private static readonly HexCoord Forest = new(2, 2);
    private static readonly HexCoord Beyond = new(3, 2);

    private static readonly Dictionary<UnitType, int> Settler = new() { [UnitType.Settler] = 1 };
    private static readonly Dictionary<UnitType, int> Ship = new() { [UnitType.Ship] = 1 };

    private static GameState Table(params HexCoord[] seas)
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, seas.Contains(hex.Coord) ? Terrain.Water : Terrain.Plain);
        }

        game.Paint(Forest, Terrain.Forest);
        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        Assert.True(game.AcceptMap());
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        return game;
    }

    private static void Learn(GameState game, params Advance[] advances)
    {
        foreach (var advance in advances)
        {
            if (!game.HasAdvance(Blue, advance))
            {
                Assert.True(game.ToggleAdvance(Blue, advance), $"{advance} was refused");
            }
        }
    }

    [Fact]
    public void A_road_takes_a_group_two_fields_from_a_city_and_past_a_forest()
    {
        var game = Table();
        Assert.Equal(TurnRefusal.TooFar, game.CheckMove(BlueCity, Beyond, Settler));
        Assert.Equal(TurnRefusal.NeedsAdvance, game.CheckMove(BlueCity, Beyond, Settler, roads: true));
        Learn(game, Advance.Mining, Advance.Roads);
        Assert.True(game.ChangeAmount(Blue, Resource.Ore, 1));
        var food = game.Amount(Blue, Resource.Food);

        Assert.True(game.Move(BlueCity, Beyond, Settler, roads: true));

        Assert.Equal(1, game[Beyond].Units[(Blue, UnitType.Settler)]);
        Assert.Equal((food - 1, 0), (game.Amount(Blue, Resource.Food), game.Amount(Blue, Resource.Ore)));
        Assert.Contains(game.Log, e => e.Text.EndsWith("(Drogi)"));
    }

    [Fact]
    public void A_road_starts_or_ends_in_a_city_of_ones_own()
    {
        var game = Table();
        Learn(game, Advance.Mining, Advance.Roads);
        Assert.True(game.ChangeAmount(Blue, Resource.Ore, 1));
        Assert.True(game.AddUnit(Beyond, Blue, UnitType.Settler));

        Assert.Equal(TurnRefusal.NoRoads, game.CheckMove(Beyond, new HexCoord(5, 2), Settler, roads: true));
        Assert.Equal(TurnRefusal.None, game.CheckMove(Beyond, BlueCity, Settler, roads: true));
    }

    [Fact]
    public void Navigation_takes_a_ship_round_the_map_and_cartography_pays_for_it()
    {
        // two seas on the top edge with land between them
        var (here, there) = (new HexCoord(1, 0), new HexCoord(6, 0));
        var game = Table(here, there);
        Assert.True(game.AddUnit(here, Blue, UnitType.Ship));
        Assert.Equal(TurnRefusal.TooFar, game.CheckMove(here, there, Ship));
        Learn(game, Advance.Fishing, Advance.Navigation, Advance.Warships, Advance.Cartography);
        var (ideas, culture) = (game.Amount(Blue, Resource.Ideas), game.Amount(Blue, Resource.CultureToken));
        // said before the move, and given by it
        Assert.Equal([Resource.Ideas, Resource.CultureToken],
            game.MoveBonuses(sailing: true, leading: false).Select(b => b.Resource!.Value));

        Assert.True(game.Move(here, there, Ship));

        Assert.Equal((ideas + 1, culture + 1),
            (game.Amount(Blue, Resource.Ideas), game.Amount(Blue, Resource.CultureToken)));
        Assert.Empty(game.MoveBonuses(sailing: true, leading: false));
    }
}
