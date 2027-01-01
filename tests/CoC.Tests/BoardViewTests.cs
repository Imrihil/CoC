using CoC.Components.Board;
using CoC.Game;

namespace CoC.Tests;

public class BoardViewTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void A_turned_board_keeps_neighbours_together_and_every_field_on_it(int turns)
    {
        const int columns = 5, rows = 4;
        var view = new BoardView(columns, rows, turns);
        var (width, height) = view.Size;
        var half = HexGeometry.HexWidth / 2;
        var (reachX, reachY) = view.Flat ? (HexGeometry.Radius, half) : (half, HexGeometry.Radius);
        var all = Enumerable.Range(0, columns).SelectMany(c => Enumerable.Range(0, rows).Select(r => new HexCoord(c, r)))
            .ToList();

        foreach (var coord in all)
        {
            var (x, y) = view.Center(coord);
            Assert.InRange(x, reachX, width - reachX);
            Assert.InRange(y, reachY, height - reachY);

            foreach (var (otherX, otherY) in coord.Neighbours().Where(all.Contains).Select(view.Center))
            {
                Assert.Equal(HexGeometry.HexWidth, Math.Sqrt(Math.Pow(otherX - x, 2) + Math.Pow(otherY - y, 2)), 6);
            }
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Every_side_of_a_field_has_the_edge_that_faces_its_neighbour(int turns)
    {
        var view = new BoardView(5, 5, turns);
        var first = view.Flat ? 0 : -90;

        // an odd row and an even one are not shifted the same way
        foreach (var coord in new[] { new HexCoord(2, 2), new HexCoord(2, 1) })
        {
            var (x, y) = view.Center(coord);
            foreach (var side in Enum.GetValues<HexSide>())
            {
                var (otherX, otherY) = view.Center(coord.Neighbour(side));
                var middle = Math.PI / 180 * (first + 30 + 60 * view.Edge(side));
                Assert.Equal(Math.Cos(middle), (otherX - x) / HexGeometry.HexWidth, 6);
                Assert.Equal(Math.Sin(middle), (otherY - y) / HexGeometry.HexWidth, 6);
            }
        }
    }

    [Fact]
    public void A_quarter_turn_goes_clockwise()
    {
        var view = new BoardView(5, 5, 1);

        // the top left of the grid comes to the top right, and the top right to the bottom
        var (left, top) = view.Center(new HexCoord(0, 0));
        var (_, below) = view.Center(new HexCoord(4, 0));
        var (across, _) = view.Center(new HexCoord(0, 4));

        Assert.True(across < left);
        Assert.True(below > top);
    }
}
