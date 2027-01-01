namespace CoC.Game;

/// <summary>
/// Which region each field of the map belongs to. In the box a map is made of tiles of four fields, and some
/// abilities count them. A standard table, wherever it lies on the board, is divided as the rulebook draws it; on
/// any other map the starting tiles come first, then whole tiles wherever they fit, and what is left in small groups.
/// </summary>
internal static class Tiling
{
    public const int TileSize = 4;

    // the three ways a tile can lie, in axial coordinates from its topmost, then leftmost field
    private static readonly (int Q, int R)[][] Shapes =
    [
        [(0, 0), (-1, 1), (0, 1), (-1, 2)],
        [(0, 0), (1, 0), (0, 1), (1, 1)],
        [(0, 0), (1, 0), (-1, 1), (0, 1)],
    ];

    public static IReadOnlyDictionary<HexCoord, int> Divide(IEnumerable<Hex> hexes)
    {
        var fields = hexes.Where(hex => hex.IsField).ToList();
        return Standard(fields) ?? Cut(fields);
    }

    /// <summary>The fields that hang together, a group for each such patch, none larger than a tile.</summary>
    public static IEnumerable<IReadOnlySet<HexCoord>> Groups(IEnumerable<HexCoord> fields)
    {
        var all = fields.OrderBy(at => at.Row).ThenBy(at => at.Column).ToList();
        var left = all.ToHashSet();
        foreach (var first in all)
        {
            if (!left.Remove(first))
            {
                continue;
            }

            var group = new HashSet<HexCoord> { first };
            var front = new Queue<HexCoord>([first]);
            while (group.Count < TileSize && front.TryDequeue(out var at))
            {
                foreach (var next in at.Neighbours())
                {
                    if (group.Count < TileSize && left.Remove(next))
                    {
                        group.Add(next);
                        front.Enqueue(next);
                    }
                }
            }

            yield return group;
        }
    }

    // the map of a standard table, which may have been moved on the board
    private static Dictionary<HexCoord, int>? Standard(List<Hex> fields)
    {
        if (fields.Count == 0)
        {
            return null;
        }

        var here = fields.Select(hex => Axial(hex.Coord)).ToHashSet();
        var corner = here.OrderBy(at => at.R).ThenBy(at => at.Q).First();
        var layouts = Enum.GetValues<Scenario>()
            .Select(scenario => Scenarios.For(scenario).Fields.Select(field => (field.Coord, field.Region)).ToList())
            .Concat(Enumerable.Range(GameState.MinPlayers, GameState.MaxPlayers - GameState.MinPlayers + 1)
                .Select(players => StandardMap.For(players).Fields.Select(field => (field.Coord, field.Region)).ToList()));
        foreach (var layout in layouts.Where(layout => layout.Count == fields.Count))
        {
            var tiles = layout.Select(field => (At: Axial(field.Coord), field.Region)).ToList();
            var first = tiles.OrderBy(field => field.At.R).ThenBy(field => field.At.Q).First().At;
            var (q, r) = (corner.Q - first.Q, corner.R - first.R);
            if (tiles.All(field => here.Contains((field.At.Q + q, field.At.R + r))))
            {
                return tiles.ToDictionary(field => Offset(field.At.Q + q, field.At.R + r), field => field.Region);
            }
        }

        return null;
    }

    private static Dictionary<HexCoord, int> Cut(List<Hex> fields)
    {
        var regions = new Dictionary<HexCoord, int>();
        var free = fields.Select(hex => hex.Coord).ToHashSet();
        var count = 0;

        void Take(IEnumerable<HexCoord> tile)
        {
            count++;
            foreach (var at in tile.ToList())
            {
                regions[at] = count;
                free.Remove(at);
            }
        }

        foreach (var tile in Groups(fields.Where(hex => hex.IsStartTile).Select(hex => hex.Coord)).ToList())
        {
            Take(tile);
        }

        foreach (var first in free.OrderBy(at => at.Row).ThenBy(at => at.Column).ToList())
        {
            if (!free.Contains(first))
            {
                continue;
            }

            var (q, r) = Axial(first);
            var whole = Shapes.Select(shape => shape.Select(step => Offset(q + step.Q, r + step.R)).ToList())
                .FirstOrDefault(tile => tile.All(free.Contains));
            if (whole is not null)
            {
                Take(whole);
            }
        }

        foreach (var group in Groups(free).ToList())
        {
            Take(group);
        }

        return regions;
    }

    private static (int Q, int R) Axial(HexCoord at) => (at.Column - (at.Row - (at.Row & 1)) / 2, at.Row);

    private static HexCoord Offset(int q, int r) => new(q + (r - (r & 1)) / 2, r);
}
