using System.Text;
using CoC.Game;
using Microsoft.AspNetCore.Components;

namespace CoC.Components.Board;

/// <summary>
/// What is drawn on the fields: ink, as on the old map around them, the forest in layers of pines, and the rim that
/// raises a tile of fields like a piece of cardboard. A board writes each drawing once and its fields only refer to it,
/// so a large map stays light. The drawings stay upright when the map is turned; what follows the shape of a field
/// turns with it.
/// </summary>
public static class Scenery
{
    /// <summary>How many drawings every terrain has, so neighbours are not all copies of each other.</summary>
    public const int Variants = 3;

    private const string Ink = "#40301c";

    // how wide the rim of a tile is, and how far along a radius or a side its inner line turns
    private const double RimWidth = 6.5;

    // from the middle of a field to the middle of a side
    private static readonly double Apothem = HexGeometry.Radius * Math.Sqrt(3) / 2;

    private static readonly double RimTurn = RimWidth / Apothem;

    private static readonly Terrain[] Terrains =
        [Terrain.Water, Terrain.Plain, Terrain.Forest, Terrain.Mountains, Terrain.Wasteland];

    // where things stand in each of the variants
    private static readonly (int X, int Y)[][] Tufts =
    [
        [(-24, -6), (22, -12), (-12, 26), (18, 22), (-2, -24), (26, 8)],
        [(-18, -18), (12, -24), (-28, 10), (2, 4), (24, 18), (-6, 30)],
        [(-26, -14), (-4, -10), (20, -20), (-16, 16), (10, 28), (28, -2)],
    ];

    // the trees of a forest in three rows, from the back one to the front one; Size is the height of the crown
    private static readonly (int X, int Y, int Size)[][][] Pines =
    [
        [
            [(-24, -10, 20), (-8, -16, 23), (10, -14, 21), (26, -8, 19), (-32, 10, 19), (30, 12, 20)],
            [(-18, 10, 23), (0, 4, 26), (17, 9, 22)],
            [(-26, 30, 20), (-7, 32, 24), (12, 34, 21), (27, 29, 18)],
        ],
        [
            [(-26, -8, 19), (-11, -17, 22), (6, -12, 24), (23, -12, 20), (-31, 14, 20), (31, 9, 18)],
            [(-14, 6, 25), (6, 11, 23), (22, 7, 20)],
            [(-24, 31, 19), (-8, 34, 22), (10, 31, 24), (26, 30, 19)],
        ],
        [
            [(-22, -14, 21), (-4, -13, 20), (14, -17, 23), (28, -5, 18), (-31, 7, 18), (29, 15, 20)],
            [(-20, 12, 22), (-2, 7, 25), (15, 5, 23)],
            [(-28, 29, 18), (-12, 33, 21), (6, 35, 22), (23, 31, 22)],
        ],
    ];

    private static readonly (string Light, string Shade)[] PineColors =
        [("#3f7340", "#2b5530"), ("#5b9a52", "#386b3a"), ("#72b063", "#417c42")];

    // the farther peaks first, so the nearer ones stand before them
    private static readonly (int X, int Y, int Width, int Height)[][] Peaks =
    [
        [(-13, 6, 34, 30), (14, 12, 36, 34), (-26, 22, 20, 15), (26, 26, 18, 13), (-2, 30, 28, 20)],
        [(10, 2, 32, 28), (-15, 12, 36, 34), (24, 20, 22, 17), (-28, 24, 16, 12), (2, 30, 28, 21)],
        [(-2, 4, 36, 34), (-22, 16, 26, 22), (20, 16, 30, 26), (-8, 32, 24, 17), (14, 32, 22, 15)],
    ];

    private static readonly (int X, int Y, int Width)[][] Dunes =
    [
        [(-6, -16, 23), (-32, 2, 26), (-4, 18, 27), (-26, 24, 18)],
        [(-20, -12, 24), (6, -2, 26), (-30, 14, 22), (0, 26, 24)],
        [(-10, -22, 22), (-32, -2, 24), (8, 8, 25), (-16, 22, 28)],
    ];

    private static readonly (int X, int Y)[] Twigs = [(22, -4), (-13, 8), (22, 30)];

    private static readonly MarkupString Pointed = Build(flat: false);
    private static readonly MarkupString Level = Build(flat: true);

    // one for every choice of edges, in both ways a field can lie
    private static readonly MarkupString[] PointedRims = [.. Enumerable.Range(0, 64).Select(e => Raise(e, flat: false))];
    private static readonly MarkupString[] LevelRims = [.. Enumerable.Range(0, 64).Select(e => Raise(e, flat: true))];

    /// <summary>Everything the fields of a board refer to; flat fields have a side at the top.</summary>
    public static MarkupString Definitions(bool flat) => flat ? Level : Pointed;

    /// <summary>
    /// The rim of a field along the edges where its tile ends, a bit for each as <see cref="BoardView.Edge"/> counts
    /// them. It runs on into the rim of the next field of the same tile.
    /// </summary>
    public static MarkupString Rim(int edges, bool flat) => (flat ? LevelRims : PointedRims)[edges];

    /// <summary>The name of the drawing of a field.</summary>
    public static string Drawing(Terrain terrain, HexCoord coord) => Name(terrain, Variant(coord));

    // scattered over the map, but always the same on the same field
    private static int Variant(HexCoord coord)
    {
        var mixed = unchecked((uint)(coord.Column * 374761393 + coord.Row * 668265263));
        mixed = unchecked((mixed ^ (mixed >> 13)) * 1274126177);
        return (int)((mixed ^ (mixed >> 16)) % Variants);
    }

    private static string Name(Terrain terrain, int variant) => $"scene-{terrain.ToString().ToLowerInvariant()}-{variant}";

    private static MarkupString Build(bool flat)
    {
        var markup = new StringBuilder();
        foreach (var terrain in Terrains)
        {
            for (var variant = 0; variant < Variants; variant++)
            {
                markup.Append($"<g id=\"{Name(terrain, variant)}\">");
                switch (terrain)
                {
                    case Terrain.Water:
                        Water(markup, variant, flat);
                        break;
                    case Terrain.Plain:
                        Plain(markup, variant);
                        break;
                    case Terrain.Forest:
                        Forest(markup, variant);
                        break;
                    case Terrain.Mountains:
                        Mountains(markup, variant);
                        break;
                    default:
                        Wasteland(markup, variant);
                        break;
                }

                markup.Append("</g>");
            }
        }

        return new MarkupString(markup.ToString());
    }

    private static (double X, double Y) Point(int i, bool flat)
    {
        var angle = Math.PI / 180 * (60 * i + (flat ? 0 : -90));
        return (HexGeometry.Radius * Math.Cos(angle), HexGeometry.Radius * Math.Sin(angle));
    }

    private static string At((double X, double Y) point) => $"{Art.N(point.X)},{Art.N(point.Y)}";

    // whether a point lies in the field, at least that far from its sides
    private static bool Inside(double x, double y, bool flat, double margin) => Enumerable.Range(0, 3).All(i =>
    {
        var across = Math.PI / 180 * (60 * i + (flat ? 30 : 0));
        return Math.Abs(x * Math.Cos(across) + y * Math.Sin(across)) <= Apothem - margin;
    });

    // Lit from the upper left: each side of the rim is as light or as dark as it faces that way. Where the tile goes on
    // into the next field, the rim turns along the side shared with it, so that the two meet without a gap.
    private static MarkupString Raise(int edges, bool flat)
    {
        bool Ends(int i) => (edges & (1 << ((i + 6) % 6))) != 0;

        // where the inner line starts or ends: in from a corner, towards the middle or along the side of the next field
        (double X, double Y) Inner(int corner, bool ends, int beyond)
        {
            var (x, y) = Point(corner, flat);
            var (toX, toY) = ends ? (0d, 0d) : Point(beyond, flat);
            return (x + (toX - x) * RimTurn, y + (toY - y) * RimTurn);
        }

        var markup = new StringBuilder();
        for (var i = 0; i < 6; i++)
        {
            if (!Ends(i))
            {
                continue;
            }

            var from = Point(i, flat);
            var to = Point(i + 1, flat);
            var facing = 60 * i + (flat ? 0 : -90) + 30;
            var lit = Math.Cos(Math.PI / 180 * (facing + 120));
            var (color, opacity) = lit > .1 ? ("#fff", .55 * Math.Pow(lit, 1.2))
                : lit < -.1 ? ("#000", -.36 * lit)
                : ("#000", .08);
            markup.Append($"<polygon points=\"{At(from)} {At(to)} {At(Inner(i + 1, Ends(i + 1), i + 2))} "
                + $"{At(Inner(i, Ends(i - 1), i + 5))}\" fill=\"{color}\" opacity=\"{Art.N(opacity)}\"/>");
            markup.Append($"<path class=\"tile-edge\" d=\"M{At(from)}L{At(to)}\"/>");
        }

        return new MarkupString(markup.ToString());
    }

    private static void Stroke(StringBuilder markup, string path, string color, double width, double opacity = 1) =>
        markup.Append($"<path d=\"{path}\" fill=\"none\" stroke=\"{color}\" stroke-width=\"{Art.N(width)}\" "
            + $"stroke-linecap=\"round\" stroke-linejoin=\"round\" opacity=\"{Art.N(opacity)}\"/>");

    private static void Shape(StringBuilder markup, string path, string color) =>
        markup.Append($"<path d=\"{path}\" fill=\"{color}\"/>");

    // specks of ink, the same ones every time
    private static void Stipple(StringBuilder markup, int seed, int count)
    {
        var random = new Random(seed);
        for (var placed = 0; placed < count;)
        {
            var (x, y) = (random.Next(-36, 37), random.Next(-36, 37));
            if (x * x + y * y > 36 * 36)
            {
                continue;
            }

            markup.Append($"<circle cx=\"{x}\" cy=\"{y}\" r=\".7\" fill=\"{Ink}\" opacity=\".45\"/>");
            placed++;
        }
    }

    // small waves all over, light or dark by chance, and nothing that would frame a single field
    private static void Water(StringBuilder markup, int variant, bool flat)
    {
        var random = new Random(5 + variant);
        var (light, dark) = (new StringBuilder(), new StringBuilder());
        for (var row = -3; row <= 3; row++)
        {
            for (var column = -3; column <= 3; column++)
            {
                // every other row is half a step aside, and no wave stands quite where it should
                var x = 15 * column + (row % 2 == 0 ? 0 : 7.5) + random.Next(-3, 4);
                var y = 12 * row + random.Next(-2, 3);
                var path = random.Next(2) == 0 ? light : dark;
                if (Inside(x - 5, y, flat, 4) && Inside(x + 5, y, flat, 4))
                {
                    path.Append($"M{Art.N(x - 5)} {y}q2.5-3 5 0t5 0");
                }
            }
        }

        Stroke(markup, light.ToString(), "#fff", 1.3, .5);
        Stroke(markup, dark.ToString(), "#1d5780", 1.3, .5);
    }

    private static void Plain(StringBuilder markup, int variant)
    {
        Stipple(markup, 11 + variant, 14);
        Stroke(markup, string.Concat(Tufts[variant].Select(t =>
            $"M{t.X} {t.Y}l-3-6M{t.X} {t.Y}v-8M{t.X} {t.Y}l3-6M{t.X - 6} {t.Y}h12")), Ink, 1, .75);
    }

    // three rows of pines, each lighter than the one behind it and lit from the left
    private static void Forest(StringBuilder markup, int variant)
    {
        markup.Append("<g transform=\"scale(.88)\">");
        for (var row = 0; row < PineColors.Length; row++)
        {
            foreach (var (x, y, size) in Pines[variant][row])
            {
                var half = size * .45;
                Stroke(markup, $"M{x} {y}v{Art.N(size * .3)}", "#5a3418", 3);
                Shape(markup, $"M{x} {y - size}L{Art.N(x - half)} {y}H{x}Z", PineColors[row].Light);
                Shape(markup, $"M{x} {y - size}L{Art.N(x + half)} {y}H{x}Z", PineColors[row].Shade);
            }
        }

        markup.Append("</g>");
    }

    // peaks in outline, hatched on the side away from the light
    private static void Mountains(StringBuilder markup, int variant)
    {
        markup.Append("<g transform=\"scale(.9)\">");
        foreach (var (x, y, width, height) in Peaks[variant])
        {
            var sides = $"M{Art.N(x - width / 2.0)} {y}L{x} {y - height}L{Art.N(x + width / 2.0)} {y}";
            Shape(markup, sides + "Z", "#c3bbb1");
            Stroke(markup, sides, Ink, 1.2);
            Stroke(markup, string.Concat(Enumerable.Range(1, 4).Select(i =>
                $"M{Art.N(x + width * i * .085)} {Art.N(y - height * (1 - i * .19))}"
                + $"L{Art.N(x + width * i * .045)} {Art.N(y - height * (.62 - i * .14))}")), Ink, .9, .8);
        }

        markup.Append("</g>");
    }

    // dunes, grit and a dry twig
    private static void Wasteland(StringBuilder markup, int variant)
    {
        Stipple(markup, 23 + variant, 24);
        Stroke(markup, string.Concat(Dunes[variant].Select(d =>
            $"M{d.X} {d.Y}q{Art.N(d.Width / 2.0)}-11 {d.Width} 0")), Ink, 1.3, .85);
        Stroke(markup, string.Concat(Dunes[variant].Take(2).Select(d =>
            $"M{Art.N(d.X + d.Width * .2)} {d.Y}q{Art.N(d.Width * .33)}-5 {Art.N(d.Width * .65)} 0")), Ink, .7, .6);
        var (x, y) = Twigs[variant];
        Stroke(markup, $"M{x} {y}v-13M{x} {y - 6}l-5-5M{x} {y - 8}l5-6", Ink, 1.2, .85);
    }
}
