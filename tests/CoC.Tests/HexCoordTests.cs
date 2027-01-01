using CoC.Game;

namespace CoC.Tests;

public class HexCoordTests
{
    [Fact]
    public void The_straight_line_is_the_way_over_an_open_map()
    {
        var game = new GameState(7, 6);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        foreach (var from in game.Hexes)
        {
            foreach (var to in game.Hexes)
            {
                Assert.Equal(game.Distance(from.Coord, to.Coord), from.Coord.Apart(to.Coord));
            }
        }
    }
}
