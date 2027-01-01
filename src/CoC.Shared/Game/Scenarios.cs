namespace CoC.Game;

/// <summary>The historical tables that wait behind the triangle with the larger standard ones.</summary>
public enum Scenario
{
    Mediterranean,
    Asia,
    Mesopotamia,
    America,
}

/// <summary>
/// What one player of a scenario starts with besides the settlement and the settler everybody has: the advances
/// their civilization board points to, the third building of the capital (the fortress is the second), and the
/// army. Every player of a scenario has as many of each: six advances with the two everybody starts with, three
/// buildings, four units of army and a settler, about where a quiet game stands at the opening of the third age,
/// but with no second city yet, so where to go from there is still the player's to choose.
/// </summary>
public sealed record ScenarioStart(
    Civilization Civilization,
    IReadOnlyList<Advance> Advances,
    CityElement Building,
    int Infantry,
    int Cavalry,
    int Elephants,
    int Ships);

/// <summary>
/// The scenario tables as data: the terrain of every field, the region (tile) it belongs to and who starts
/// where, as what. A scenario map is known from the start and its terrain is given, rivers and all, so nothing
/// is drawn when somebody gets there. To change a scenario after trying it, lay it out, save the game while the
/// map is still being drawn and read the fields, the starting fields and the civilizations back out of the
/// save into the rows and seats below; the regions can be cut anew the same way they were first made, starting
/// tiles first, then whole tiles, then what is left in small groups.
/// </summary>
internal static class Scenarios
{
    // P plain, F forest, M mountains, W wasteland, S water, a dot no field; in the regions the same mark is
    // one tile, numbered in the order the marks are written here
    private const string RegionMarks = "0123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";

    public sealed record Table(
        string[] Rows,
        string[] Regions,
        (int Column, int Row, ScenarioStart Start)[] Seats)
    {
        public int Width => Rows.Max(row => row.Length);

        public int Height => Rows.Length;

        public IEnumerable<(HexCoord Coord, Terrain Terrain, int Region, bool IsStartTile)> Fields
        {
            get
            {
                var startRegions = Seats
                    .Select(seat => Regions[seat.Row][seat.Column])
                    .ToHashSet();
                for (var row = 0; row < Height; row++)
                {
                    for (var column = 0; column < Rows[row].Length; column++)
                    {
                        var mark = Rows[row][column];
                        if (mark == '.')
                        {
                            continue;
                        }

                        yield return (
                            new HexCoord(column, row),
                            mark switch
                            {
                                'P' => Terrain.Plain,
                                'F' => Terrain.Forest,
                                'M' => Terrain.Mountains,
                                'W' => Terrain.Wasteland,
                                _ => Terrain.Water,
                            },
                            RegionMarks.IndexOf(Regions[row][column]) + 1,
                            startRegions.Contains(Regions[row][column]));
                    }
                }
            }
        }
    }

    public static Table For(Scenario scenario) => scenario switch
    {
        Scenario.Mediterranean => Mediterranean,
        Scenario.Asia => Asia,
        Scenario.Mesopotamia => Mesopotamia,
        _ => America,
    };

    private static ScenarioStart Start(
        Civilization civilization, CityElement building, int infantry, int cavalry, int elephants, int ships,
        params Advance[] advances) =>
        new(civilization, advances, building, infantry, cavalry, elephants, ships);


    private static readonly Table Mediterranean = new(
        [
            "...WFFF.FFF...FF....",
            "..MPPMMFMPPPFFPFPSS.",
            "..FWFSFPWMMSSPPPSSWS",
            ".PPSSSSFPPSSMFSSPMP.",
            "..PPSPSSPSSFPPMMFPFP",
            ".SSSSSSSSSFPSWSSPSW.",
            "..SMSSSSPSSSSSSSSP..",
            "..PFPFPSSSSSSSPPM...",
            "...FFMPPWWPWWPWWWM..",
            "...WWWM....WWP..P...",
        ],
        [
            "...0066.778...99....",
            "..0066b7788cdd99eef.",
            "..gghhbb118ccddieeff",
            ".gghhkb11llc22ii33f.",
            "..mnnkkoollpp22i33qq",
            ".mmnnkroossppttuuqq.",
            "..mw55rrxssyytt4uu..",
            "..ww55rxxAAyyB44C...",
            "...wEEFFxAAGGBB4CC..",
            "...EEFF....GGB..C...",
        ],
        [
            (3, 1, Start(Civilization.Celts, CityElement.Market, 3, 1, 0, 0, Advance.Tactics, Advance.Draft, Advance.Myths, Advance.Bartering)),
            (8, 3, Start(Civilization.Rome, CityElement.Market, 3, 1, 0, 0, Advance.Engineering, Advance.Roads, Advance.Bartering, Advance.Fishing)),
            (13, 4, Start(Civilization.Greece, CityElement.Academy, 4, 0, 0, 0, Advance.Writing, Advance.PublicEducation, Advance.Tactics, Advance.Draft)),
            (16, 3, Start(Civilization.Phoenicians, CityElement.Port, 2, 1, 0, 1, Advance.Fishing, Advance.Writing, Advance.Bartering, Advance.TradeRoutes)),
            (15, 7, Start(Civilization.Egypt, CityElement.Port, 2, 2, 0, 0, Advance.Irrigation, Advance.Engineering, Advance.Myths, Advance.Fishing)),
            (4, 7, Start(Civilization.Carthage, CityElement.Market, 2, 1, 1, 0, Advance.Husbandry, Advance.Fishing, Advance.Navigation, Advance.Bartering)),
        ]);

    private static readonly Table Asia = new(
        [
            "..................",
            "..SFFFWPWWF..SSSS.",
            "..SWFPWPPFFWWFFSFS",
            "..PPWPPPMWWFPSPMPS",
            "...MWWPPPMMPMFPWFS",
            "...PPPPMMFMPPP....",
            "....WFPFPPFPFFSS..",
            ".....MPFPPSSSSS...",
            "......WWFSS.SS....",
            "..................",
        ],
        [
            "..................",
            "..7889911aa..bb66.",
            "..77889911aaccbb66",
            "..700ddeffggcc44hh",
            "...00ddeeffggj44hh",
            "...kkllemm33jj....",
            "....kkllomm33jss..",
            ".....22ooqqrrss...",
            "......22oqq.rr....",
            "..................",
        ],
        [
            (3, 3, Start(Civilization.Persia, CityElement.Market, 2, 1, 1, 0, Advance.Husbandry, Advance.Tactics, Advance.Draft, Advance.Bartering)),
            (8, 2, Start(Civilization.Huns, CityElement.Market, 1, 3, 0, 0, Advance.Storage, Advance.Husbandry, Advance.Tactics, Advance.Bartering)),
            (6, 7, Start(Civilization.India, CityElement.Market, 2, 1, 1, 0, Advance.Husbandry, Advance.Bartering, Advance.TradeRoutes, Advance.Myths)),
            (11, 6, Start(Civilization.China, CityElement.Port, 3, 1, 0, 0, Advance.Irrigation, Advance.Husbandry, Advance.Storage, Advance.Fishing)),
            (14, 3, Start(Civilization.Japan, CityElement.Port, 2, 1, 0, 1, Advance.Storage, Advance.Husbandry, Advance.Tactics, Advance.Fishing)),
        ]);

    private static readonly Table Mesopotamia = new(
        [
            "........FF......",
            "...MPPMMPPMMM...",
            "...FPFPPPPSMMM..",
            "SMMPSSSWPFSPFM..",
            ".SPPSFPSFMPSWPF.",
            "SPPWWPPSPFWSSS..",
            ".SSPWPPPSPSSS...",
            "..MPPPWS........",
            "...WWWWS........",
        ],
        [
            "........00......",
            "...2233004455...",
            "...22733884455..",
            "99aa77b88ccdde..",
            ".99aa7bbfccddee.",
            "hhiijjbffkklle..",
            ".hhiijjmfkkll...",
            "..ooppmm........",
            "...ooppm........",
        ],
        [
            (4, 2, Start(Civilization.Phoenicians, CityElement.Port, 2, 1, 0, 1, Advance.Fishing, Advance.Writing, Advance.Bartering, Advance.TradeRoutes)),
            (8, 5, Start(Civilization.Babylonians, CityElement.Port, 3, 1, 0, 0, Advance.Engineering, Advance.Writing, Advance.Math, Advance.Fishing)),
            (11, 3, Start(Civilization.Persia, CityElement.Port, 2, 1, 1, 0, Advance.Husbandry, Advance.Tactics, Advance.Draft, Advance.Fishing)),
            (3, 6, Start(Civilization.Egypt, CityElement.Port, 2, 2, 0, 0, Advance.Irrigation, Advance.Engineering, Advance.Myths, Advance.Fishing)),
        ]);

    private static readonly Table America = new(
        [
            ".SS.F.SF..",
            ".SFPPFPF..",
            "SSFPPMMSS.",
            "SMPPSFFF..",
            "SMPPSFPS..",
            "MPMPFFP...",
            ".MPSSMM...",
            ".WFFSMF...",
        ],
        [
            ".00.1.22..",
            ".0011224..",
            "556617744.",
            "55668774..",
            "aabb88cc..",
            "aabb8cc...",
            ".eeffgg...",
            ".eeffgg...",
        ],
        [
            (6, 1, Start(Civilization.Vikings, CityElement.Port, 2, 1, 0, 1, Advance.Fishing, Advance.Warships, Advance.Myths, Advance.Rituals)),
            (2, 6, Start(Civilization.Aztecs, CityElement.Market, 4, 0, 0, 0, Advance.Tactics, Advance.Myths, Advance.Rituals, Advance.Bartering)),
            (6, 5, Start(Civilization.Maya, CityElement.Port, 3, 1, 0, 0, Advance.Irrigation, Advance.Arts, Advance.Sports, Advance.Fishing)),
        ]);
}
