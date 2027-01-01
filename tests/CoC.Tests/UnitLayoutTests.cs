using CoC.Components.Board;

namespace CoC.Tests;

public class UnitLayoutTests
{
    // the size of a military patch, and of a settler's arch, as drawn on an edge and in the middle
    private const double EdgeWidth = 10.3, EdgeHeight = 12.9, MiddleWidth = 13.9, MiddleHeight = 17.3;

    private static void NothingCovered(List<(double X, double Y)> spots, double width, double height, string what) =>
        Assert.All(spots.SelectMany((a, i) => spots.Skip(i + 1).Select(b => (a, b))), pair =>
            Assert.True(Math.Abs(pair.a.X - pair.b.X) >= width || Math.Abs(pair.a.Y - pair.b.Y) >= height,
                $"{what}: {pair.a} covers {pair.b}"));

    // whether a field has a flat side at the top, as on a map turned sideways
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Units_on_the_edges_never_cover_each_other(bool flat)
    {
        for (var army = 0; army <= UnitLayout.ArmySpots; army++)
        {
            for (var settlers = 0; settlers <= UnitLayout.SettlerSpots; settlers++)
            {
                var spots = UnitLayout.Right(army, flat).Concat(UnitLayout.Left(settlers, flat)).ToList();

                Assert.Equal(army + settlers, spots.Count);
                NothingCovered(spots, EdgeWidth, EdgeHeight, $"{army} military, {settlers} settlers");
            }
        }
    }

    [Fact]
    public void Units_in_the_middle_never_cover_each_other()
    {
        for (var count = 0; count <= UnitLayout.MiddleSpots; count++)
        {
            var spots = UnitLayout.Middle(count).ToList();

            Assert.Equal(count, spots.Count);
            NothingCovered(spots, MiddleWidth, MiddleHeight, $"{count} in the middle");
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Units_on_the_edges_stay_inside_their_field(bool flat)
    {
        var edge = HexGeometry.HexWidth / 2;

        Assert.All(UnitLayout.Right(UnitLayout.ArmySpots, flat), spot =>
        {
            // the corner of a piece that is furthest out, measured towards the flat sides of the hexagon
            var (x, y) = (Math.Abs(spot.X) + EdgeWidth / 2, Math.Abs(spot.Y) + EdgeHeight / 2);
            var (across, along) = flat ? (y, x) : (x, y);
            Assert.True(across <= edge && across / 2 + along * Math.Sqrt(3) / 2 <= edge, $"{spot} sticks out");
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Settlers_in_the_middle_leave_room_for_their_escort(bool flat)
    {
        for (var army = 1; army <= UnitLayout.ArmySpots; army++)
        {
            for (var settlers = 1; settlers <= UnitLayout.EscortedSpots; settlers++)
            {
                Assert.All(UnitLayout.Middle(settlers), m => Assert.All(UnitLayout.Right(army, flat), a =>
                    Assert.True(Math.Abs(m.X - a.X) >= 12.2 || Math.Abs(m.Y - a.Y) >= 15.2,
                        $"{army} military, {settlers} settlers: {a} covers {m}")));
            }
        }
    }
}
