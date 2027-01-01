namespace CoC.Game;

/// <summary>A tile that has been turned over: one of the fields it lies on, and which tile of the box it is.</summary>
public sealed record LaidTile(HexCoord Field, int Tile);

/// <summary>A tile just turned over, until whoever explored has said how it is to lie.</summary>
public sealed partial class Laying
{
    /// <summary>The fields that have been turned over.</summary>
    public List<HexCoord> Fields { get; set; } = [];

    /// <summary>The ways the rules let the tile lie, each with the terrain of every one of those fields.</summary>
    public List<List<Terrain>> Ways { get; set; } = [];

    /// <summary>The way it lies now.</summary>
    public int At { get; set; }

    /// <summary>Where the explorers set out from and the field they went to; neither when nobody moved.</summary>
    public HexCoord? From { get; set; }

    public HexCoord? Entry { get; set; }

    /// <summary>Where they are now.</summary>
    public HexCoord? Stands { get; set; }

    /// <summary>Who went.</summary>
    public Dictionary<UnitType, int> Units { get; set; } = [];

    /// <summary>The sea the ships can sail on from, when it is ships that explore.</summary>
    public List<HexCoord> Sea { get; set; } = [];

    /// <summary>The ships found their way round the rim of the map.</summary>
    public bool Round { get; set; }

    /// <summary>Hannibal's elephants keep those going with them from being held by mountains.</summary>
    public bool Surefooted { get; set; }

    /// <summary>A city of nomads went with them, or alone.</summary>
    public bool City { get; set; }

    /// <summary>The pirate ships of an ally that sail with them.</summary>
    public int Pirates { get; set; }
}

/// <summary>
/// Exploring. A tile is face down until a unit gets to it; then one of the tiles of the box is drawn and laid on its
/// place as the rulebook has it: land units on land, sea by the sea or else by the rim, and ships where they can sail
/// on. Where that leaves more than one way, whoever explored chooses.
/// </summary>
public sealed partial class GameState
{
    // what the tiles are drawn with; a test puts its own in
    internal Random TileDraw { get; set; } = Random.Shared;

    /// <summary>The tile being laid, while its explorer has still to say how.</summary>
    public Laying? Laying => Chore is { Kind: ChoreKind.Lay } chore ? chore.Laying : null;

    /// <summary>Whether the field is under a tile nobody has turned over.</summary>
    public bool IsUnexplored(HexCoord field) =>
        Phase == GamePhase.Play && Contains(field) && this[field] is { IsField: true, IsHidden: true };

    // the fields of the tile the field is under
    private List<HexCoord> TileOf(HexCoord field)
    {
        var regions = FieldRegions;
        var region = regions[field];
        return
        [
            .. regions.Where(r => r.Value == region).Select(r => r.Key).OrderBy(at => at.Row).ThenBy(at => at.Column),
        ];
    }

    // turns over the tile the field is under and lays it in the first of the ways the rules allow
    private Laying Explore(
        HexCoord field, HexCoord? from = null, IReadOnlyDictionary<UnitType, int>? units = null, bool round = false)
    {
        var fields = TileOf(field).Where(at => this[at].IsHidden).ToList();
        var sailing = units is not null && units.ContainsKey(UnitType.Ship);
        var laying = new Laying
        {
            Fields = fields,
            From = from,
            Entry = from is null ? null : field,
            Units = units?.ToDictionary() ?? [],
            // asked before the tile is turned over, so that its own sea is not counted
            Sea = sailing && from is { } port ? OpenSea(port) : [],
            Round = round,
        };
        laying.Ways = Allowed(laying, WaysToLay(fields));
        // only a whole tile can be turned round; what is left of one lies as the rules like it first
        if (RegionTiles.Order(fields) is null)
        {
            laying.Ways = [laying.Ways[0]];
        }

        Lay(laying);
        return laying;
    }

    // every way the tile drawn for the fields could lie on them; terrain put on the map by hand stays as it is
    private List<List<Terrain>> WaysToLay(List<HexCoord> fields)
    {
        var blank = fields.Where(at => this[at].Terrain == Terrain.Unknown).ToList();
        if (blank.Count == 0)
        {
            return [[.. fields.Select(at => this[at].Terrain)]];
        }

        var tile = DrawTile(fields[0]);
        if (blank.Count == fields.Count && RegionTiles.Order(fields) is { } order)
        {
            var place = order.ToList();
            return
            [
                [.. fields.Select(at => tile[place.IndexOf(at)])],
                [.. fields.Select(at => tile[Tiling.TileSize - 1 - place.IndexOf(at)])],
            ];
        }

        // fields that are no tile get some of the drawn one's terrain, in whatever arrangement
        var some = tile.ToArray();
        TileDraw.Shuffle(some);
        return
        [
            .. Arrangements([.. some.Take(blank.Count)]).Select(terrain => fields
                .Select(at => blank.IndexOf(at) is var i && i >= 0 ? terrain[i] : this[at].Terrain)
                .ToList()),
        ];
    }

    private static IEnumerable<List<Terrain>> Arrangements(List<Terrain> terrain)
    {
        if (terrain.Count <= 1)
        {
            yield return terrain;
            yield break;
        }

        for (var i = 0; i < terrain.Count; i++)
        {
            List<Terrain> rest = [.. terrain];
            rest.RemoveAt(i);
            foreach (var tail in Arrangements(rest))
            {
                yield return [terrain[i], .. tail];
            }
        }
    }

    // one of the tiles still in the box, noted as laid; the box is filled again once it runs out
    private IReadOnlyList<Terrain> DrawTile(HexCoord at)
    {
        var all = Enumerable.Range(0, RegionTiles.Box.Count).ToList();
        var left = all.Except(Turn.Laid.Select(laid => laid.Tile)).ToList();
        if (left.Count == 0)
        {
            Turn.Laid.Clear();
            left = all;
        }

        var tile = left[TileDraw.Next(left.Count)];
        Turn.Laid.Add(new LaidTile(at, tile));
        return RegionTiles.Box[tile];
    }

    // the ways the rules leave, going by what the rulebook puts first
    private List<List<Terrain>> Allowed(Laying laying, List<List<Terrain>> ways)
    {
        var fields = laying.Fields;
        IEnumerable<HexCoord> Seas(List<Terrain> way) => fields.Where((_, i) => way[i] == Terrain.Water);

        if (laying.Sea.Count > 0)
        {
            // ships: whatever lets them sail on to the new tile; only without that do the rules for any tile hold
            var reached = ways.Where(way => Harbours(laying, way).Count > 0).ToList();
            if (reached.Count > 0)
            {
                return Different(reached);
            }
        }
        else if (laying.Entry is { } entry)
        {
            // land units are not to find themselves at sea
            ways = Best(ways, way => way[fields.IndexOf(entry)] != Terrain.Water);
        }

        // the sea is to meet the sea, and failing that the rim of the map
        var joined = ways.Where(way => Seas(way).Any(sea => sea.Neighbours().Any(next =>
            !fields.Contains(next) && Contains(next) && this[next] is { IsHidden: false, Terrain: Terrain.Water })));
        return Different(joined.ToList() is { Count: > 0 } met
            ? met
            : Best(ways, way => Seas(way).Any(sea =>
                sea.Neighbours().Any(next => !Contains(next) || !this[next].IsField))));
    }

    private static List<List<Terrain>> Best(List<List<Terrain>> ways, Func<List<Terrain>, bool> good) =>
        ways.Where(good).ToList() is { Count: > 0 } best ? best : ways;

    private static List<List<Terrain>> Different(List<List<Terrain>> ways) =>
        [.. ways.DistinctBy(way => string.Join(',', way))];

    // the sea a ship on the field can sail on from: what its routes reach and no enemy holds
    private List<HexCoord> OpenSea(HexCoord from) =>
        [.. SeaRoutes(from).Keys.Where(at => at == from || !EnemyAt(this[at], Turn.Current))];

    // the sea fields of the tile the exploring ships can get to, with it lying that way
    private List<HexCoord> Harbours(Laying laying, List<Terrain> way)
    {
        var seas = laying.Fields.Where((_, i) => way[i] == Terrain.Water).ToList();
        var rim = laying.Round ? Rim() : [];
        var reached = seas.Where(sea => sea.Neighbours().Any(laying.Sea.Contains) || rim.Contains(sea)).ToList();
        for (var i = 0; i < reached.Count; i++)
        {
            reached.AddRange(reached[i].Neighbours().Where(next => seas.Contains(next) && !reached.Contains(next))
                .ToList());
        }

        return reached;
    }

    // where the explorers can end up with the tile lying as it does: land units on the field they went to, ships on
    // the sea they can reach, and back where they came from when there is no such place
    private List<HexCoord> Places(Laying laying)
    {
        if (laying.From is not { } from || laying.Entry is not { } entry)
        {
            return [];
        }

        if (!laying.Units.ContainsKey(UnitType.Ship))
        {
            return [this[entry].IsLand ? entry : from];
        }

        var harbours = Harbours(laying, laying.Ways[laying.At]);
        return harbours.Count > 0 ? [.. harbours.OrderBy(at => at != entry)] : [from];
    }

    // whether there is anything the explorer has to say
    private bool IsOpen(Laying laying) => laying.Ways.Count > 1 || Places(laying).Count > 1;

    // the fields of the tile get the terrain of the way it lies
    private void Lay(Laying laying)
    {
        for (var i = 0; i < laying.Fields.Count; i++)
        {
            var hex = this[laying.Fields[i]];
            hex.Terrain = laying.Ways[laying.At][i];
            hex.IsHidden = false;
            hex.Version++;
        }
    }

    // moves the explorers, already on the map, to another place
    private void Station(Laying laying, HexCoord to)
    {
        if (laying.Stands is { } at && at != to)
        {
            var player = Turn.Current;
            foreach (var (type, count) in laying.Units)
            {
                MoveUnits(this[at], this[to], player, type, count);

                // what the record says they did goes with them
                var moved = Math.Min(count, CountAt(Turn.Moved, at, type));
                if (moved > 0)
                {
                    Drop(Turn.Moved, at, type, moved);
                    Turn.Moved.Add(new UnitsAt(to, type, moved));
                }
            }

            // an ally's pirates stay with the ships they sail with
            if (laying.Pirates > 0)
            {
                Drop(Turn.Corsairs, at, UnitType.Ship, laying.Pirates);
                Tow(at, to, laying.Pirates);
            }
        }

        laying.Stands = to;
    }

    // what the ground does to explorers once their tile lies for good
    private void Ground(Laying laying)
    {
        if (laying.Stands is not { } at || at == laying.From)
        {
            return;
        }

        var (hex, player) = (this[at], Turn.Current);
        foreach (var (type, count) in laying.Units)
        {
            if (hex.Terrain == Terrain.Mountains && Tires(type, laying.Surefooted))
            {
                Drop(Turn.Moved, at, type, count);
                Turn.Tired.Add(new UnitsAt(at, type, count));
            }

            if (hex.Terrain == Terrain.Forest)
            {
                var rest = count - CountAt(Turn.Wooded, at, type);
                if (rest > 0)
                {
                    Turn.Wooded.Add(new UnitsAt(at, type, rest));
                }
            }

            if (hex.Terrain == Terrain.Plain)
            {
                var rest = count - CountAt(Turn.OnPlains, at, type);
                if (rest > 0)
                {
                    Turn.OnPlains.Add(new UnitsAt(at, type, rest));
                }
            }
        }

        if (laying.City)
        {
            var stock = StockOf(player);
            Camp(at);
            Note(player, LogText.Nothing, stock);
        }
    }

    private void LayOptions(Chore chore, Choices choices)
    {
        if (chore.Laying is not { } laying)
        {
            return;
        }

        if (laying.Ways.Count > 1)
        {
            choices.Add(Tr("Obróć kafel", "Turn the tile"), () =>
            {
                laying.At = (laying.At + 1) % laying.Ways.Count;
                Lay(laying);
                if (Places(laying) is [var first, ..])
                {
                    Station(laying, first);
                }
            });
        }

        var places = Places(laying);
        if (places.Count > 1)
        {
            choices.Add(Tr("Przestaw statek na inne pole morza", "Move the ship to another sea space"), () =>
                Station(laying, places[(places.IndexOf(laying.Stands!.Value) + 1) % places.Count]));
        }

        choices.Confirm(Tr("Zatwierdź ułożenie", "Confirm layout"), () =>
        {
            Turn.Chores.Remove(chore);
            Ground(laying);
        });
    }

    /// <summary>Puts the exploring ships on the sea field of the new tile pointed out on the map.</summary>
    public bool PointOutHarbour(HexCoord field)
    {
        if (Laying is not { } laying || field == laying.Stands || !Places(laying).Contains(field))
        {
            return false;
        }

        Keep(() => Station(laying, field));
        return true;
    }

    /// <summary>Takes the fog off the tile the field is under, drawing and laying it if nobody has yet.</summary>
    public bool Reveal(HexCoord coord)
    {
        if (!IsUnexplored(coord))
        {
            return false;
        }

        Explore(coord);
        Notify();
        return true;
    }

    /// <summary>For a tile turned over by mistake; one with something on it stays in sight.</summary>
    public bool CanHide(HexCoord coord) =>
        Phase == GamePhase.Play && this[coord] is { IsField: true, IsHidden: false }
        && TileOf(coord).All(at => this[at].IsEmpty);

    public bool Hide(HexCoord coord)
    {
        if (!CanHide(coord))
        {
            return false;
        }

        var fields = TileOf(coord);
        // a tile drawn from the box goes back into it, to be drawn anew by whoever gets there next; terrain put on
        // the map by hand stays
        var drawn = Turn.Laid.RemoveAll(laid => fields.Contains(laid.Field)) > 0;
        foreach (var at in fields)
        {
            Cover(at);
            if (drawn && !this[at].IsStartTile)
            {
                this[at].Terrain = Terrain.Unknown;
            }
        }

        Notify();
        return true;
    }

    // for a save, which says field by field what is in sight
    internal void Uncover(HexCoord coord)
    {
        var hex = this[coord];
        if (hex.IsHidden)
        {
            hex.IsHidden = false;
            hex.Version++;
        }
    }

    internal void Cover(HexCoord coord)
    {
        var hex = this[coord];
        if (hex is { IsField: true, IsHidden: false, IsEmpty: true })
        {
            hex.IsHidden = true;
            hex.Version++;
        }
    }
}
