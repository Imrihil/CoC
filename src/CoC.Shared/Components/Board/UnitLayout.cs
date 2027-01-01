namespace CoC.Components.Board;

/// <summary>
/// Where the units stand on a field, one spot per unit, relative to the center: military units along the right
/// and lower-right edges, settlers along the left and lower-left ones, ships in the middle. Where there is no
/// city and no ship, the settlers, or the military units without them, stand in the middle instead. No two spots
/// used together touch. A field turned to lie on a flat side has its own edge spots, on the same sides.
/// </summary>
public static class UnitLayout
{
    // Down the right half of the field. The last five follow the right and lower-right edges; the three above
    // them are used only when a side is crowded (units carried by ships, or no limit of pieces).
    private static readonly (double X, double Y)[] Path =
    [
        (0, -36), (11.2, -30), (22.6, -23.4),
        (34, -14), (34, 0), (34, 14), (22.6, 23.4), (11.2, 30),
    ];

    // the same for a field with a flat side at the top, whose right is a corner between two slanting edges
    private static readonly (double X, double Y)[] FlatPath =
    [
        (1, -34), (12, -33.5), (23, -26),
        (30.5, -13), (38, 0), (30.5, 13), (23, 26), (12, 33.5),
    ];

    /// <summary>More units than this on a side (or ships in the middle) end in a "+N" spot.</summary>
    public const int ArmySpots = 8;

    /// <summary>One less than <see cref="ArmySpots"/>: the top spot belongs to one side only.</summary>
    public const int SettlerSpots = 7;

    public const int ShipSpots = 6;

    public const int MiddleSpots = 8;

    /// <summary>Settlers in the middle with an army at the edge; any more would reach it.</summary>
    public const int EscortedSpots = 4;

    /// <summary>For the units that get the middle; they are drawn larger, so spaced wider.</summary>
    public static IReadOnlyList<(double X, double Y)> Middle(int count)
    {
        count = Math.Clamp(count, 0, MiddleSpots);
        if (count <= 3)
        {
            return [.. Line(count, 0)];
        }

        var top = (count + 1) / 2;
        return [.. Line(top, -9.5), .. Line(count - top, 9.5)];

        static IEnumerable<(double X, double Y)> Line(int length, double y) =>
            Enumerable.Range(0, length).Select(i => (16 * (i - (length - 1) / 2.0), y));
    }

    public static IReadOnlyList<(double X, double Y)> Right(int count, bool flat = false)
    {
        var path = flat ? FlatPath : Path;
        count = Math.Clamp(count, 0, ArmySpots);

        // a few stand around the corner between the two edges, more spread from there
        var first = count switch { 1 or 2 => 5, 3 or 4 => 4, _ => path.Length - count };
        return path[first..(first + count)];
    }

    public static IReadOnlyList<(double X, double Y)> Left(int count, bool flat = false) =>
        [.. Right(Math.Min(count, SettlerSpots), flat).Select(spot => (-spot.X, spot.Y))];

    public static IReadOnlyList<(double X, double Y)> Center(int count)
    {
        const double column = 10.5;
        return Math.Min(count, ShipSpots) switch
        {
            0 => [],
            1 => [(0, 0)],
            2 => [(0, -6.2), (0, 6.2)],
            3 => [(-column, -6), (column, -6), (0, 6)],
            4 => [(-column, -6), (column, -6), (-column, 6), (column, 6)],
            5 => [(-column, -13), (column, -13), (-column, 0), (column, 0), (0, 13)],
            _ => [(-column, -13), (column, -13), (-column, 0), (column, 0), (-column, 13), (column, 13)],
        };
    }
}
