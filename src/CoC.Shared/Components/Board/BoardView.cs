using CoC.Game;

namespace CoC.Components.Board;

/// <summary>
/// The grid as it is shown: turned clockwise by quarters. A sideways turn lays the hexagons on a flat side. Only the
/// places of the fields turn; what stands on a field stays upright, on the same side of it.
/// </summary>
public readonly record struct BoardView(int Columns, int Rows, int Turns)
{
    /// <summary>Whether the fields have a flat side at the top, rather than a corner.</summary>
    public bool Flat => Turns % 2 == 1;

    public (double Width, double Height) Size
    {
        get
        {
            var (width, height) = HexGeometry.BoardSize(Columns, Rows);
            return Flat ? (height, width) : (width, height);
        }
    }

    /// <summary>Corners of a field around its center.</summary>
    public string Corners => Flat ? HexGeometry.FlatCorners : HexGeometry.Corners;

    /// <summary>
    /// Which edge of <see cref="Corners"/> faces a side of a field, edge 0 lying between the first two corners.
    /// </summary>
    public int Edge(HexSide side)
    {
        // where the side lies on the map as it is drawn, in degrees clockwise from the right
        var towards = side switch
        {
            HexSide.UpLeft => 240,
            HexSide.UpRight => 300,
            HexSide.Left => 180,
            HexSide.Right => 0,
            HexSide.DownLeft => 120,
            _ => 60,
        };
        var first = (Flat ? 0 : -90) + 30;
        return ((towards + 90 * Turns - first) % 360 + 360) % 360 / 60;
    }

    /// <summary>The two ends of the edge on a side of a field, around its center.</summary>
    public ((double X, double Y) From, (double X, double Y) To) EdgeEnds(HexSide side)
    {
        var edge = Edge(side);
        return (HexGeometry.Corner(edge, Flat), HexGeometry.Corner(edge + 1, Flat));
    }

    public (double X, double Y) Center(HexCoord coord)
    {
        var (x, y) = HexGeometry.Center(coord);
        var (width, height) = HexGeometry.BoardSize(Columns, Rows);
        return Turns switch
        {
            1 => (height - y, x),
            2 => (width - x, height - y),
            3 => (y, width - x),
            _ => (x, y),
        };
    }
}
