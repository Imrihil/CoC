namespace CoC.Game;

/// <summary>
/// The tables for two to eight players, turned a quarter for hexes with a corner at the top: a starting tile of four
/// fields for each player, and between them the fields still to be explored. Two, three and four are as the rulebook
/// lays them out; five to eight, which the rulebook has no table for, are discs with the starting fields on the
/// points of a regular star, as evenly as the hex grid allows: six is exact under a turn of sixty degrees (and has
/// no field in the very middle, as no such disc of whole tiles can), eight is symmetric both ways across, and seven
/// is symmetric across the middle, with four empty fields between neighbouring starts all the way round; five keeps
/// the same four empty fields and gives up the mirror for starts at a more even distance from the middle. Five,
/// seven and eight have two joined tiles of open sea in the middle, face up from the start and not counted among
/// the tiles a player has to explore, and the sea nowhere adjoins a starting tile, so it joins no two capitals;
/// five and eight are the tighter tables, with four land tiles a player, and eight has three empty fields between
/// neighbouring starts. Each map is as small as its layout.
/// </summary>
internal static class StandardMap
{
    // F, M, W: forest, mountains and wasteland of a starting tile; P: its plain, where a player starts;
    // S and T: the two tiles of open sea in the middle of the larger tables, four fields each;
    // a small letter, then a digit where the letters run out: a field to explore, its terrain drawn when somebody
    // gets there, the same mark for the four fields of one tile; a dot: no field
    private static readonly string[] Two =
    [
        "..a.b.c.",
        ".aabbcc.",
        ".MadbecF",
        "WPddeePW",
        ".FfdgehM",
        ".ffgghh.",
        "..f.g.h.",
    ];

    private static readonly string[] Three =
    [
        ".....aa...",
        ".....aa...",
        "...bbcFW..",
        "..bbccPM..",
        "..Mddceef.",
        ".WPddeeff.",
        ".gFhhijjf.",
        "gghhiijj..",
        ".g.kkiPFll",
        "...kkMWll.",
    ];

    private static readonly string[] Four =
    [
        "...a.b...",
        "F.aabb.F.",
        "WPcadbePW",
        "MccddeeM.",
        ".fcgdhei.",
        "ffgghhii.",
        ".fjgkhli.",
        "MjjkkllM.",
        "WPjmknlPW",
        "F.mmnn.F.",
        "...m.n...",
    ];

    private static readonly string[] Five =
    [
        "....aa.....",
        "...aaFW....",
        ".WMbccPM...",
        "FPbbccddee.",
        ".ffbSggddee",
        "hffSSggiiM.",
        "hhjjSTTiiPW",
        "hjjkkTTllF.",
        ".FPkkmnnll.",
        ".WMommnn...",
        "...oomPM...",
        "...o.FW....",
    ];

    private static readonly string[] Six =
    [
        "...aa.FWbb...",
        "..aaccPMbb...",
        "..WMccddee...",
        ".FPffgddeeF..",
        "..hffggiijPW.",
        "khhllgiijjMm.",
        "kkhnll.oojpmm",
        "kMnnqqrooppm.",
        ".WPnqqrrssp..",
        ".FttuurssPF..",
        "...ttuuvvMW..",
        "..wwMPvvxx...",
        "...wwWF.xx...",
    ];

    private static readonly string[] Seven =
    [
        "....FW...WF...",
        "....PMaaMP....",
        "....bbcaadd...",
        "..ebbccffddg..",
        "..eehhcffiigg.",
        "FPehhSSTTiigPF",
        ".WMjjSSkTTllMW",
        "..mjjnkkooll..",
        "..mmpnnkqoorr.",
        "..mppnsqqtrr..",
        "..FPpussqttPF.",
        "..WMuusvvtMW..",
        ".....uMPvv....",
        "......WF......",
    ];

    private static readonly string[] Eight =
    [
        ".....aab.....",
        "...FaabbF....",
        "...WPccbPW...",
        "ddeMccffMghh.",
        "ddeeiijffgghh",
        "FPeiijjkkgPF.",
        ".WMllSjTkkMW.",
        "..llSSTTmm...",
        ".WMnnSoTmmMW.",
        "FPpnnooqqrPF.",
        "ssppttoqqrruu",
        "sspMttvvMruu.",
        "...WPwvvPW...",
        "...FwwxxF....",
        ".....wxx.....",
    ];

    /// <summary>The starting fields of a layout go to the colors playing in this order.</summary>
    public static readonly PlayerColor[] SeatOrder =
    [
        PlayerColor.Blue, PlayerColor.Red, PlayerColor.Yellow, PlayerColor.Purple,
        PlayerColor.Green, PlayerColor.Orange, PlayerColor.Pink, PlayerColor.Cyan,
    ];

    private static readonly Layout[] Layouts =
        [Read(Two), Read(Three), Read(Four), Read(Five), Read(Six), Read(Seven), Read(Eight)];

    /// <summary>
    /// One field of a layout; a seat is the field a player starts on. The fields of one tile have the same region,
    /// which starting tiles get after the others.
    /// </summary>
    public readonly record struct Field(HexCoord Coord, Terrain Terrain, bool IsStartTile, bool IsSeat, int Region);

    public sealed record Layout(int Width, int Height, IReadOnlyList<Field> Fields)
    {
        /// <summary>The fields players start on, row by row.</summary>
        public IEnumerable<HexCoord> Seats => Fields.Where(at => at.IsSeat).Select(at => at.Coord);
    }

    /// <summary>The layout for that many players, two to eight.</summary>
    public static Layout For(int players) => Layouts[players - 2];

    private static Layout Read(string[] rows)
    {
        List<Field> fields =
        [
            .. from row in Enumerable.Range(0, rows.Length)
            from column in Enumerable.Range(0, rows[row].Length)
            let mark = rows[row][column]
            where mark != '.'
            let start = mark is 'F' or 'M' or 'W' or 'P'
            select new Field(
                new HexCoord(column, row),
                mark switch
                {
                    'F' => Terrain.Forest,
                    'M' => Terrain.Mountains,
                    'W' => Terrain.Wasteland,
                    'P' => Terrain.Plain,
                    'S' or 'T' => Terrain.Water,
                    _ => Terrain.Unknown,
                },
                start,
                mark == 'P',
                // the sea tiles and the starting ones are numbered after the fields to explore, below
                mark switch
                {
                    'S' => -1,
                    'T' => -2,
                    _ => start ? 0 : char.IsDigit(mark) ? mark - '0' + 27 : mark - 'a' + 1,
                }),
        ];

        // each tile of sea is a region of its own, though the two of them may touch
        var tiles = fields.Max(field => field.Region);
        foreach (var sea in new[] { -1, -2 })
        {
            if (fields.Any(field => field.Region == sea))
            {
                tiles++;
                for (var i = 0; i < fields.Count; i++)
                {
                    if (fields[i].Region == sea)
                    {
                        fields[i] = fields[i] with { Region = tiles };
                    }
                }
            }
        }

        // the starting tiles lie apart, so each is a group of its own
        foreach (var tile in Tiling.Groups(fields.Where(field => field.IsStartTile).Select(field => field.Coord)))
        {
            tiles++;
            for (var i = 0; i < fields.Count; i++)
            {
                if (tile.Contains(fields[i].Coord))
                {
                    fields[i] = fields[i] with { Region = tiles };
                }
            }
        }

        return new Layout(rows.Max(row => row.Length), rows.Length, fields);
    }
}
