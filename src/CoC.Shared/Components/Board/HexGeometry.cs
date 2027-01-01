using CoC.Game;

namespace CoC.Components.Board;

/// <summary>Pointy-top hexagons laid out in "odd-r" rows.</summary>
public static class HexGeometry
{
    public const double Radius = 48;
    public const double Padding = 6;

    public static readonly double HexWidth = Math.Sqrt(3) * Radius;

    public const double RowStep = 1.5 * Radius;

    /// <summary>Corners around the center (0, 0), the first one at the top.</summary>
    public static readonly string Corners = Hexagon(-90);

    /// <summary>The same for a hexagon turned a quarter, with a flat side at the top.</summary>
    public static readonly string FlatCorners = Hexagon(0);

    /// <summary>A corner of <see cref="Corners"/>, or of <see cref="FlatCorners"/>, around the center.</summary>
    public static (double X, double Y) Corner(int index, bool flat)
    {
        var angle = Math.PI / 180 * (60 * index + (flat ? 0 : -90));
        return (Radius * Math.Cos(angle), Radius * Math.Sin(angle));
    }

    private static string Hexagon(double firstDegrees) => string.Join(' ', Enumerable.Range(0, 6).Select(i =>
    {
        var angle = Math.PI / 180 * (60 * i + firstDegrees);
        return $"{Art.N(Radius * Math.Cos(angle))},{Art.N(Radius * Math.Sin(angle))}";
    }));

    public static (double X, double Y) Center(HexCoord coord) => (
        Padding + HexWidth * (coord.Column + 0.5 * (coord.Row % 2) + 0.5),
        Padding + Radius + RowStep * coord.Row);

    public static (double Width, double Height) BoardSize(int columns, int rows) => (
        HexWidth * (columns + (rows > 1 ? 0.5 : 0)) + 2 * Padding,
        RowStep * (rows - 1) + 2 * Radius + 2 * Padding);
}
