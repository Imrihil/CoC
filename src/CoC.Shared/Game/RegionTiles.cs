namespace CoC.Game;

/// <summary>
/// The sixteen tiles of four fields that come in the box to be explored. Each is written as it lies with its long
/// side across: the field on the left, the one above, the one below, the one on the right. Turned half round it reads
/// backwards.
/// </summary>
internal static class RegionTiles
{
    // S sea, P plain, F forest, M mountains, W wasteland
    public static IReadOnlyList<IReadOnlyList<Terrain>> Box { get; } =
    [
        .. new[]
        {
            "MSPS", "SFSF", "FPSS", "MFSM", "PMMS", "SSMM", "PPWS", "MMWF",
            "MPPF", "PFPP", "FSMP", "PSWP", "FSPW", "PFMM", "WPMS", "PFFS",
        }.Select(tile => (IReadOnlyList<Terrain>)[.. tile.Select(Read)]),
    ];

    private static Terrain Read(char mark) => mark switch
    {
        'S' => Terrain.Water,
        'P' => Terrain.Plain,
        'F' => Terrain.Forest,
        'M' => Terrain.Mountains,
        _ => Terrain.Wasteland,
    };

    /// <summary>
    /// The four fields of a tile in the order <see cref="Box"/> writes them in, going by how they lie on the map; null
    /// when they are not the shape of a tile. A tile also fits them the other way round.
    /// </summary>
    public static IReadOnlyList<HexCoord>? Order(IReadOnlyList<HexCoord> fields)
    {
        if (fields.Count != Tiling.TileSize)
        {
            return null;
        }

        var near = fields.ToDictionary(at => at, at => at.Neighbours().Count(fields.Contains));
        var ends = fields.Where(at => near[at] == 2).OrderBy(at => at.Row).ThenBy(at => at.Column).ToList();
        if (ends.Count != 2 || fields.Count(at => near[at] == 3) != 2)
        {
            return null;
        }

        var (x, y) = (fields.Average(at => at.Middle().X), fields.Average(at => at.Middle().Y));

        // how far round from the first end, clockwise as the map is drawn
        double Turn(HexCoord at)
        {
            var from = Math.Atan2(ends[0].Middle().Y - y, ends[0].Middle().X - x);
            var to = Math.Atan2(at.Middle().Y - y, at.Middle().X - x);
            return (to - from + 4 * Math.PI + 0.001) % (2 * Math.PI);
        }

        var round = fields.OrderBy(Turn).ToList();
        return [round[0], round[1], round[3], round[2]];
    }
}
