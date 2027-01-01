namespace CoC.Game;

/// <summary>
/// Moving units: up to three groups in one action, each from one field to another. Land units go one field, also on
/// to a ship or off it; ships go anywhere along connected sea, with what they carry. Going under a tile nobody has
/// seen explores it, and an army or ships that get to an enemy fight. Roads take land units from or to an own city
/// two fields and past the terrain, and navigation takes ships round the map to the next sea. A small city of nomads
/// moves like a unit of the group.
/// </summary>
public sealed partial class GameState
{
    public const int GroupsPerMove = 3;

    /// <summary>What one group pays to go by road.</summary>
    public static Price RoadsPrice { get; } = Price.Resources(food: 1, ore: 1);

    /// <summary>Whether the current player could pay for a group to go by road.</summary>
    public bool CanUseRoads => Uses(Turn.Current, Advance.Roads) && CanPay(Turn.Current, RoadsPrice);

    /// <summary>Groups still to be moved: in the action under way, or in one that can be begun.</summary>
    public int GroupsLeft =>
        Phase != GamePhase.Play || Turn.Stage != GameStage.Turns || Turn.Attempt is not null || IsBusy ? 0
        : Turn.Moves > 0 ? GroupsPerMove - Turn.Moves
        : Turn.Actions < ActionLimit || Turn.FreeMarch ? GroupsPerMove
        : 0;

    /// <summary>Whether a move action is under way, with some of its groups moved.</summary>
    public bool IsMoving => Turn.Moves > 0;

    private static int CountAt(List<UnitsAt> units, HexCoord field, UnitType type) =>
        units.Where(u => u.Field == field && u.Type == type).Sum(u => u.Count);

    /// <summary>How many of the player's units of the type on the field can be moved now.</summary>
    public int Movable(HexCoord from, UnitType type)
    {
        var count = this[from].Units.GetValueOrDefault((Turn.Current, type));
        // long ships may move again after a battle
        var tired = type == UnitType.Ship && Has(Turn.Current, CivPower.Longships)
            ? 0
            : CountAt(Turn.Tired, from, type);
        return Math.Max(0, count - tired - CountAt(Turn.Moved, from, type));
    }

    // what ships leave with: what is aboard is carried, not moved, so neither having boarded in this action nor
    // having withdrawn back aboard holds the ship from taking it along
    private int Free(HexCoord from, UnitType type, bool sailing)
    {
        if (!sailing || type == UnitType.Ship || this[from].IsLand)
        {
            return Movable(from, type);
        }

        return this[from].Units.GetValueOrDefault((Turn.Current, type));
    }

    /// <summary>
    /// How many of the type can be picked on the field: where ships are free to sail, all that is aboard can go with
    /// them.
    /// </summary>
    public int Pickable(HexCoord from, UnitType type) => Free(from, type, Movable(from, UnitType.Ship) > 0);

    // how many of those that can move are not held back by what the list says they did
    private int Unhindered(HexCoord from, HexCoord to, UnitType type, List<UnitsAt> held) =>
        Math.Max(0, Math.Min(Free(from, type, !this[from].IsLand && !this[to].IsLand),
            this[from].Units.GetValueOrDefault((Turn.Current, type)) - CountAt(held, from, type)));

    /// <summary>
    /// How many of the player's units of the type can be moved from the one field into a battle on the other: not
    /// those that went into a forest, and on a city with the great gardens not those that crossed a plain.
    /// </summary>
    public int ReadyToAttack(HexCoord from, HexCoord to, UnitType type)
    {
        var ready = Unhindered(from, to, type, Turn.Wooded);
        return GardensGrow(to)
            ? Math.Min(ready, Unhindered(from, to, type, Turn.OnPlains))
            : ready;
    }

    // takes that many off the record of what units on the field did
    private static void Drop(List<UnitsAt> units, HexCoord field, UnitType type, int count)
    {
        for (var i = units.Count - 1; i >= 0 && count > 0; i--)
        {
            if (units[i].Field != field || units[i].Type != type)
            {
                continue;
            }

            var taken = Math.Min(count, units[i].Count);
            count -= taken;
            if (units[i].Count == taken)
            {
                units.RemoveAt(i);
            }
            else
            {
                units[i] = units[i] with { Count = units[i].Count - taken };
            }
        }
    }

    // units that leave the field take nothing of their record with them
    private void Forget(HexCoord field, UnitType type, int count)
    {
        Drop(Turn.Moved, field, type, count);
        Drop(Turn.Tired, field, type, count);
        Drop(Turn.Wooded, field, type, count);
        Drop(Turn.OnPlains, field, type, count);
    }

    // the routes found from each field, kept while the board is only read; each thread has its own, as all the pages
    // open on a game read the same state at once
    [ThreadStatic] private static RouteMemo? _routes;

    private sealed class RouteMemo(GameState game)
    {
        public GameState Game { get; } = game;
        public Dictionary<HexCoord, Dictionary<HexCoord, HexCoord>> Sails { get; } = [];
        public Dictionary<HexCoord, Dictionary<HexCoord, HexCoord>> Rounds { get; } = [];
    }

    /// <summary>
    /// Until disposed, the routes over the sea are worked out once for each field. Nothing may change meanwhile.
    /// </summary>
    internal RouteScope KeepRoutes()
    {
        if (_routes?.Game == this)
        {
            return new RouteScope(false);
        }

        _routes = new RouteMemo(this);
        return new RouteScope(true);
    }

    internal readonly struct RouteScope(bool opened) : IDisposable
    {
        public void Dispose()
        {
            if (opened)
            {
                _routes = null;
            }
        }
    }

    // the water fields a ship gets to, each with the one it came from; enemy ships are reached but not passed
    private Dictionary<HexCoord, HexCoord> SeaRoutes(HexCoord from) =>
        _routes is not { } kept || kept.Game != this ? Sail(from)
        : kept.Sails.TryGetValue(from, out var known) ? known
        : kept.Sails[from] = Sail(from);

    private Dictionary<HexCoord, HexCoord> RoundTrips(HexCoord from) =>
        _routes is not { } kept || kept.Game != this ? GoRound(from)
        : kept.Rounds.TryGetValue(from, out var known) ? known
        : kept.Rounds[from] = GoRound(from);

    private Dictionary<HexCoord, HexCoord> Sail(HexCoord from)
    {
        var came = new Dictionary<HexCoord, HexCoord> { [from] = from };
        var open = new Queue<HexCoord>([from]);
        while (open.TryDequeue(out var at))
        {
            foreach (var next in at.Neighbours().Where(Contains))
            {
                var hex = this[next];
                if (came.ContainsKey(next) || hex.Terrain != Terrain.Water || hex.IsHidden)
                {
                    continue;
                }

                came[next] = at;
                if (!EnemyAt(hex, Turn.Current))
                {
                    open.Enqueue(next);
                }
            }
        }

        return came;
    }

    private static int Cargo(Hex hex, PlayerColor player) =>
        hex.Units.Where(u => u.Key.Color == player && u.Key.Type != UnitType.Ship).Sum(u => u.Value);

    // the fields at the rim of the map, clockwise round its middle
    private List<HexCoord> Rim()
    {
        // from outside the grid in over every place without a field, to the fields the outside touches
        var (rim, seen) = (new HashSet<HexCoord>(), new HashSet<HexCoord>());
        var open = new Queue<HexCoord>(
            from column in Enumerable.Range(-1, Width + 2)
            from row in Enumerable.Range(-1, Height + 2)
            let coord = new HexCoord(column, row)
            where !Contains(coord)
            select coord);
        seen.UnionWith(open);
        while (open.TryDequeue(out var outside))
        {
            foreach (var next in outside.Neighbours().Where(Contains))
            {
                if (this[next].IsField)
                {
                    rim.Add(next);
                }
                else if (seen.Add(next))
                {
                    open.Enqueue(next);
                }
            }
        }

        var fields = _hexes.Where(h => h.IsField).Select(h => h.Coord.Middle()).ToList();
        var (x, y) = (fields.Average(f => f.X), fields.Average(f => f.Y));
        return [.. rim.OrderBy(c => Math.Atan2(c.Middle().Y - y, c.Middle().X - x))];
    }

    // the explored water connected to the field, whoever is on it
    private HashSet<HexCoord> Waters(HexCoord from)
    {
        var waters = new HashSet<HexCoord> { from };
        var open = new Queue<HexCoord>([from]);
        while (open.TryDequeue(out var at))
        {
            foreach (var next in at.Neighbours().Where(Contains))
            {
                if (this[next] is { Terrain: Terrain.Water, IsHidden: false } && waters.Add(next))
                {
                    open.Enqueue(next);
                }
            }
        }

        return waters;
    }

    // with navigation: along the rim either way, from where the ship can get to it, to the first other sea, and on
    // over that one; each field with the one it was come to from. Unexplored fields are not sailed past.
    private Dictionary<HexCoord, HexCoord> GoRound(HexCoord from)
    {
        var rim = Rim();
        var here = Waters(from);
        var came = new Dictionary<HexCoord, HexCoord>();
        // a ship that gets to an enemy has to stop there, so none goes round from that field
        foreach (var start in SeaRoutes(from).Keys
                     .Where(c => rim.Contains(c) && (c == from || !EnemyAt(this[c], Turn.Current))))
        {
            foreach (var step in new[] { 1, -1 })
            {
                for (var i = 1; i < rim.Count; i++)
                {
                    var at = rim[(rim.IndexOf(start) + i * step + rim.Count) % rim.Count];
                    var hex = this[at];
                    if (hex.IsHidden)
                    {
                        // an unexplored field on the rim can be sailed into, not past
                        came.TryAdd(at, start);
                        break;
                    }

                    if (hex.Terrain != Terrain.Water || here.Contains(at))
                    {
                        continue;
                    }

                    came.TryAdd(at, start);
                    if (!EnemyAt(hex, Turn.Current))
                    {
                        foreach (var (field, previous) in SeaRoutes(at))
                        {
                            if (field != at)
                            {
                                came.TryAdd(field, previous);
                            }
                        }
                    }

                    break;
                }
            }
        }

        return came;
    }

    // whether the field is out of reach of the sails but not of navigation
    private bool GoesRound(HexCoord from, HexCoord to) =>
        !SeaRoutes(from).ContainsKey(to) && Uses(Turn.Current, Advance.Navigation) && RoundTrips(from).ContainsKey(to);

    // whether the unexplored field lies next to sea that ships on the field can sail to
    private bool NextToSea(HexCoord from, HexCoord to) => to.Neighbours().Any(OpenSea(from).Contains);

    // whether ships on the field can be sent under the tile: by the sea next to it, or round the rim of the map
    private bool SailsInto(HexCoord from, HexCoord to) =>
        NextToSea(from, to) || (Uses(Turn.Current, Advance.Navigation) && RoundTrips(from).ContainsKey(to));

    /// <summary>Whether the city on the field can go along with a group of a move, as only nomads' cities can.</summary>
    public bool CanMoveCity(HexCoord field) =>
        Has(Turn.Current, CivPower.Nomads) && this[field] is { CitySize: 1, Wonders.Count: 0 } hex
        && IsOwnCity(field) && hex.Mood != Mood.Angry
        // what let Bleda's city work as a happy one lets it work but once
        && (UseOf(field) is null || hex.Mood == Mood.Happy || !IsWith(field, Turn.Current, Leader.Bleda))
        && !Turn.Camped.Contains(field) && !Turn.Shifted.Contains(field);

    // the city goes with what it did this turn, and the move counts as its activation
    private void Carry(HexCoord from, HexCoord to)
    {
        var (left, reached) = (this[from], this[to]);
        reached.MutableCityElements[CityElement.Settlement] = Turn.Current;
        (reached.Mood, reached.CityNumber, reached.CityFounder) = (left.Mood, left.CityNumber, left.CityFounder);
        left.MutableCityElements.Remove(CityElement.Settlement);
        (left.Mood, left.CityNumber, left.CityFounder) = (Mood.None, 0, null);
        (left.Version, reached.Version) = (left.Version + 1, reached.Version + 1);
        if (UseOf(from) is { } use)
        {
            Turn.Cities.Remove(use);
            Turn.Cities.Add(use with { City = to });
        }

        Activate(to);
        Turn.Shifted.Add(to);
    }

    // what a city that moved gets from its new field, and whether the mountains keep it there
    private void Camp(HexCoord field)
    {
        var hex = this[field];
        if (hex.Terrain == Terrain.Mountains)
        {
            Turn.Camped.Add(field);
        }

        if (!hex.IsBarren && hex.Terrain is Terrain.Plain or Terrain.Forest or Terrain.Mountains)
        {
            Gain(Turn.Current, hex.Terrain switch
            {
                Terrain.Plain => Resource.Food,
                Terrain.Forest => Resource.Wood,
                _ => Resource.Ore,
            });
        }
    }

    // whether mountains stop units of the current player of the kind: not those led over them, or at home on terraces
    private bool Tires(UnitType type, bool surefooted = false) =>
        !surefooted && !(Has(Turn.Current, CivPower.Terracing) && type is UnitType.Settler or UnitType.Leader);

    private int Army(Hex hex, PlayerColor player) =>
        hex.Units.Where(u => u.Key.Color == player && u.Key.Type.IsMilitary()).Sum(u => u.Value);

    // whether the group would be too big an army on the field with what stands there
    private bool Crowds(Hex hex, IReadOnlyDictionary<UnitType, int> units)
    {
        var army = Army(hex, Turn.Current) + units.Where(u => u.Key.IsMilitary()).Sum(u => u.Value);
        var leader = units.ContainsKey(UnitType.Leader) || hex.Units.ContainsKey((Turn.Current, UnitType.Leader));
        return army > ArmyCap(Turn.Current, leader);
    }

    // the field a road of two passes; the great gardens are not to be attacked over a plain
    private HexCoord? RoadStep(HexCoord from, HexCoord to, IReadOnlyDictionary<UnitType, int> units) =>
        from.Neighbours()
            .Where(mid => Contains(mid) && mid != to && mid.Neighbours().Contains(to)
                          && this[mid] is { IsLand: true, IsHidden: false } hex
                          && !EnemyAt(hex, Turn.Current) && !Crowds(hex, units)
                          && !(GardensGrow(to) && hex.Terrain == Terrain.Plain
                               && EnemyAt(this[to], Turn.Current)))
            // a plain is the last resort: it stays on the record
            .OrderBy(mid => this[mid].Terrain == Terrain.Plain)
            .Select(mid => (HexCoord?)mid)
            .FirstOrDefault();

    public TurnRefusal CheckMove(
        HexCoord from, HexCoord to, IReadOnlyDictionary<UnitType, int> group, bool roads = false,
        UnitType? into = null, bool city = false, int pirates = 0)
    {
        // a refit lands what a ship carries, so only a plain sail takes all that is aboard
        var sailing = into is null && (group.GetValueOrDefault(UnitType.Ship) > 0 || pirates > 0);
        if (CheckGroup(from, group, city, sailing) is var unfit and not TurnRefusal.None)
        {
            return unfit;
        }

        if (from == to || !Contains(to) || !this[to].IsField)
        {
            return TurnRefusal.WrongField;
        }

        var player = Turn.Current;
        var units = group.Where(u => u.Value > 0).ToDictionary();
        var target = this[to];
        var ships = units.GetValueOrDefault(UnitType.Ship) + pirates;
        // nothing is known of what lies under a tile nobody has turned over
        var unexplored = target.IsHidden;
        // pirates go only where somebody of the player's goes with them, and into the unknown only behind a ship
        if (pirates < 0 || pirates > MovablePirates(from)
            || (pirates > 0 && (units.Count == 0 || into is not null || roads || city
                                || (unexplored && ships == pirates))))
        {
            return TurnRefusal.NoUnits;
        }

        // roads lead nowhere unknown, and nothing is refitted there
        if (unexplored && (roads || into is not null))
        {
            return TurnRefusal.WrongField;
        }

        if (city)
        {
            if (!CanMoveCity(from) || roads || into is not null || ships > 0)
            {
                return TurnRefusal.CityStays;
            }

            if (!unexplored && (target.CityElements.Count > 0 || target.Wonders.Count > 0 || !target.IsLand
                                || EnemyAt(target, player)))
            {
                return TurnRefusal.WrongField;
            }
        }

        if (into is { } refitted)
        {
            return roads ? TurnRefusal.NoRoads : CheckRefit(from, to, units, refitted);
        }

        var way = roads ? CheckRoad(from, to, units)
            : ships > 0 ? CheckSail(from, to, units, pirates)
            : CheckWalk(from, to, units);
        if (way != TurnRefusal.None)
        {
            return way;
        }

        if (target.Units.GetValueOrDefault((player, UnitType.Settler)) + units.GetValueOrDefault(UnitType.Settler)
            > SettlerLimit)
        {
            return TurnRefusal.SettlersFull;
        }

        // land units that explore are going on to land
        if ((unexplored ? ships == 0 : target.IsLand) && Crowds(target, units))
        {
            return TurnRefusal.ArmyFull;
        }

        return EnemyAt(target, player) ? CheckAttack(from, to, units, pirates) : TurnRefusal.None;
    }

    // whether anything can be moved now, and whether those picked on the field are free to go
    private TurnRefusal CheckGroup(HexCoord from, IReadOnlyDictionary<UnitType, int> group, bool city, bool sailing)
    {
        if (Phase != GamePhase.Play || Turn.Stage != GameStage.Turns)
        {
            return TurnRefusal.NotNow;
        }

        if (Turn.Attempt is not null)
        {
            return TurnRefusal.RollPending;
        }

        if (IsFighting)
        {
            return TurnRefusal.BattlePending;
        }

        if (CrowdedCity is not null)
        {
            return TurnRefusal.CityCrowded;
        }

        if (TradePending)
        {
            return TurnRefusal.TradePending;
        }

        if (Turn.Barter is not null)
        {
            return TurnRefusal.OfferPending;
        }

        // an event card drawn is seen to before anything else
        if (Turn.Raid is not null || Turn.Chores.Count > 0 || Turn.EventDue is not null)
        {
            return TurnRefusal.RaidPending;
        }

        if (GroupsLeft == 0)
        {
            return TurnRefusal.NoActionsLeft;
        }

        var units = group.Where(u => u.Value > 0).ToList();
        if ((units.Count == 0 && !city) || group.Values.Any(v => v < 0) || units.Any(u => u.Value > Free(from, u.Key, sailing)))
        {
            return TurnRefusal.NoUnits;
        }

        return units.Any(u => u.Key.IsMilitary()) && !Uses(Turn.Current, Advance.Tactics)
            ? TurnRefusal.NeedsTactics
            : TurnRefusal.None;
    }

    // a road runs from or to a city of one's own, over land, and is paid for
    private TurnRefusal CheckRoad(HexCoord from, HexCoord to, IReadOnlyDictionary<UnitType, int> units)
    {
        var player = Turn.Current;
        if (!Uses(player, Advance.Roads))
        {
            return TurnRefusal.NeedsAdvance;
        }

        if (units.ContainsKey(UnitType.Ship) || !this[from].IsLand || !this[to].IsLand
            || !(IsOwnCity(from) || IsOwnCity(to)))
        {
            return TurnRefusal.NoRoads;
        }

        if (!from.Neighbours().Contains(to) && RoadStep(from, to, units) is null && Highway(from, to, units) is null)
        {
            return TurnRefusal.TooFar;
        }

        return CanPay(player, RoadsPrice) ? TurnRefusal.None : TurnRefusal.CannotAfford;
    }

    // ships keep to the sea, and what goes and what stays both have to fit on theirs
    private TurnRefusal CheckSail(HexCoord from, HexCoord to, IReadOnlyDictionary<UnitType, int> units, int pirates)
    {
        var player = Turn.Current;
        var (source, target) = (this[from], this[to]);
        if (source.IsLand || (target.IsHidden
                ? !SailsInto(from, to)
                : target.IsLand || !(SeaRoutes(from).ContainsKey(to)
                                    || (Uses(player, Advance.Navigation) && RoundTrips(from).ContainsKey(to)))))
        {
            return TurnRefusal.TooFar;
        }

        var own = units.GetValueOrDefault(UnitType.Ship);
        var carried = units.Values.Sum() - own;
        var ships = own + pirates;
        var there = Hulls(target, player) + ships;
        var staying = Hulls(source, player) - ships;
        return Cargo(target, player) + carried > ShipRoom(player) * there
               || Cargo(source, player) - carried > ShipRoom(player) * staying
            ? TurnRefusal.NoRoomOnShips
            : TurnRefusal.None;
    }

    // on foot it is one field, and on to or off a ship, which has to have room
    private TurnRefusal CheckWalk(HexCoord from, HexCoord to, IReadOnlyDictionary<UnitType, int> units)
    {
        var player = Turn.Current;
        var target = this[to];
        if (!from.Neighbours().Contains(to) || (!target.IsHidden && !this[from].IsLand && !target.IsLand))
        {
            return TurnRefusal.TooFar;
        }

        return !target.IsHidden && !target.IsLand
               && Cargo(target, player) + units.Values.Sum() > ShipRoom(player) * Hulls(target, player)
            ? TurnRefusal.NoRoomOnShips
            : TurnRefusal.None;
    }

    // what it takes to go on to an enemy
    private TurnRefusal CheckAttack(HexCoord from, HexCoord to, IReadOnlyDictionary<UnitType, int> units, int pirates)
    {
        var player = Turn.Current;
        var target = this[to];
        if (CheckToll(to) is var toll && toll != TurnRefusal.None)
        {
            return toll;
        }

        // on to an enemy goes only what fights there, with whatever goes along
        if (!units.Keys.Any(type => target.IsLand ? type.IsMilitary() : type == UnitType.Ship)
            && (target.IsLand || pirates == 0))
        {
            return TurnRefusal.NeedsArmy;
        }

        // a road takes past the forest, but not past an earlier stay in one
        if (units.Any(u => u.Value > Unhindered(from, to, u.Key, Turn.Wooded)))
        {
            return TurnRefusal.Wooded;
        }

        return units.Any(u => u.Value > ReadyToAttack(from, to, u.Key))
            ? TurnRefusal.GardensShield
            : TurnRefusal.None;
    }

    /// <summary>
    /// Moves one group. The first group of an action takes one of the turn's actions; the next two belong to it, and
    /// are written in the same line of the log.
    /// </summary>
    public bool Move(HexCoord from, HexCoord to, IReadOnlyDictionary<UnitType, int> group, bool roads = false,
        UnitType? into = null, bool city = false, int pirates = 0)
    {
        if (CheckMove(from, to, group, roads, into, city, pirates) != TurnRefusal.None)
        {
            return false;
        }

        var player = Turn.Current;
        var units = group.Where(u => u.Value > 0).OrderBy(u => u.Key).ToList();
        var names = LogText.List(LogCode.Commas, units.Select(u => Some(u.Value, u.Key))
            .Prepend(city ? new LogText(LogCode.CityMoves, StoredCityName(from)) : null).OfType<LogText>());
        if (pirates > 0)
        {
            names = LogText.Concat(names, new(LogCode.AndPirates, new LogText(LogCode.PirateShips, pirates)));
        }

        Keep(() =>
        {
            var stock = StockOf(player);
            OpenGroup(player, names);

            var target = this[to];
            var attack = EnemyAt(target, player);
            var partner = attack ? PactPartner(target, player) : null;
            var passed = roads ? TakeRoad(from, to, group) : null;
            var note = roads ? new LogText(LogCode.By, Advance.Roads) : LogText.Nothing;

            var unexplored = target.IsHidden;
            var sailing = into is null && (pirates > 0 || units.Any(u => u.Key == UnitType.Ship));
            // how the ships got there is asked before the new tile is turned over
            var round = sailing && (unexplored ? !NextToSea(from, to) : GoesRound(from, to));
            if (round)
            {
                note = new(LogCode.By, Advance.Navigation);
            }

            if (sailing)
            {
                Chart(player, round);
            }

            // a new tile may leave no room where the explorers went: then they are back where they came from
            var laying = unexplored ? Explore(to, from, units.ToDictionary(), round) : null;
            var stands = laying is null ? to : Places(laying)[0];
            var leads = group.GetValueOrDefault(UnitType.Leader) > 0;
            var surefooted = leads && group.GetValueOrDefault(UnitType.Elephant) > 0
                             && IsWith(from, player, Leader.Hannibal);
            // the ground of a new tile takes hold once it lies for good
            Transfer(from, stands, units,
                new Crossing(into, attack, roads, passed, surefooted, laying is null, pirates > 0));
            Tow(from, stands, pirates);

            var carries = city && stands != from;
            if (carries)
            {
                Carry(from, stands);
                if (laying is null)
                {
                    Camp(stands);
                }
            }

            if (laying is not null)
            {
                note = LogText.Concat(note, new(LogCode.NewTile));
                (laying.Stands, laying.Surefooted, laying.City, laying.Pirates) = (stands, surefooted, carries, pirates);
                LayOrAsk(laying);
            }

            if (into is not null)
            {
                note = new(LogCode.Refitted, into.Value);
            }

            if (attack && PayToll(to, partner))
            {
                note = LogText.Concat(note, new(LogCode.TollPaid));
            }

            // Akbar is worth gold every time he comes to a city of his own
            if (leads && IsOwnCity(stands) && LeaderOnMap(player) == Leader.Akbar)
            {
                Gain(player, Resource.Gold);
            }

            Note(player, note, stock);
            Turn.Moves++;
            Turn.FreshConquest = false;
            var marching = Turn.Marching;
            if (Turn.Moves == GroupsPerMove)
            {
                EndMoving();
            }

            if (attack)
            {
                // beaten or withdrawing, a road's attackers go back one field only
                Engage(to, passed ?? from);
                if (marching && Turn.Battle is { } begun)
                {
                    begun.Commander = true;
                    Turn.Marching = false;
                }
            }
            else if (laying is null && units.Any(u => u.Key == UnitType.Ship))
            {
                OfferBoarding(stands, from, pirates);
            }
        });
        return true;
    }

    // the toll of the road is paid; the field it goes through is returned, where it goes through one
    private HexCoord? TakeRoad(HexCoord from, HexCoord to, IReadOnlyDictionary<UnitType, int> group)
    {
        Pay(Turn.Current, RoadsPrice);
        return from.Neighbours().Contains(to) ? null
            : RoadStep(from, to, group) ?? Highway(from, to, group)!.Last();
    }

    // how a group gets from one field to the next, for what the ground does to it
    private readonly record struct Crossing(
        UnitType? Into, bool Attack, bool Roads, HexCoord? Passed, bool Surefooted, bool Settled, bool Towed);

    // the group changes fields, each kind of it taking on what the ground does
    private void Transfer(HexCoord from, HexCoord stands, List<KeyValuePair<UnitType, int>> units, Crossing by)
    {
        var player = Turn.Current;
        var (source, reached) = (this[from], this[stands]);
        var sails = by.Into is null && !source.IsLand && (by.Towed || units.Any(u => u.Key == UnitType.Ship));
        foreach (var (type, count) in units)
        {
            // what is carried takes its record along, so that it holds back nobody who gets to the field later;
            // being carried is no move of its own, so only who boarded in this action still counts as moved
            var moved = count;
            if (sails && type != UnitType.Ship)
            {
                moved = Math.Min(count, CountAt(Turn.Moved, from, type));
                Drop(Turn.Moved, from, type, moved);
                if (Math.Min(count, CountAt(Turn.Tired, from, type)) is var weary and > 0)
                {
                    Drop(Turn.Tired, from, type, weary);
                    Turn.Tired.Add(new UnitsAt(stands, type, weary));
                }
            }

            // what a ship is refitted into, or the other way round
            var ends = by.Into is { } made && (made == UnitType.Ship || type == UnitType.Ship) ? made : type;

            // those held back go first, so that what stays behind is free to attack; an attack takes none
            var wooded = by.Attack ? 0 : Math.Min(count, CountAt(Turn.Wooded, from, type));
            var crossed = by.Attack ? 0 : Math.Min(count, CountAt(Turn.OnPlains, from, type));
            Drop(Turn.Wooded, from, type, wooded);
            Drop(Turn.OnPlains, from, type, crossed);

            TakeUnits(source, player, type, count);
            PutUnits(reached, player, ends, count);
            // who is held by the mountain is noted for the turn only: noted as moved as well, they would hold back
            // another unit on the field
            var climbed = by.Settled && reached.Terrain == Terrain.Mountains && !by.Roads && Tires(ends, by.Surefooted);
            if (moved > 0)
            {
                (climbed ? Turn.Tired : Turn.Moved).Add(new UnitsAt(stands, ends, moved));
            }

            var intoForest = by.Settled && reached.Terrain == Terrain.Forest && !by.Roads ? count : wooded;
            if (intoForest > 0)
            {
                Turn.Wooded.Add(new UnitsAt(stands, ends, intoForest));
            }

            // the great gardens' hold is not one a road takes past
            var ontoPlain = (by.Settled && reached.Terrain == Terrain.Plain)
                            || (by.Passed is { } way && this[way].Terrain == Terrain.Plain)
                ? count
                : crossed;
            if (ontoPlain > 0)
            {
                Turn.OnPlains.Add(new UnitsAt(stands, ends, ontoPlain));
            }
        }
    }

    // the tile just turned over is laid at once, unless how it lies is still to be chosen
    private void LayOrAsk(Laying laying)
    {
        if (IsOpen(laying))
        {
            Turn.Chores.Insert(0,
                new Chore { Player = Turn.Current, Kind = ChoreKind.Lay, Source = new(LogCode.OfExploration), Laying = laying });
        }
        else
        {
            Ground(laying);
        }
    }

    // where the move action under way is told; a save from before the line was remembered finds it by the action
    private int MoveLine(PlayerColor player) =>
        Turn.MoveEntry is { } at && at < Turn.Log.Count && Turn.Log[at].Player == player
            ? at
            : Turn.Log.FindLastIndex(e => e.Player == player && e.Number == Turn.Actions);

    // the first group of a move action takes one of the turn's actions and a line of the log, the next ones join it
    private void OpenGroup(PlayerColor player, LogText names)
    {
        if (Turn.Moves > 0)
        {
            Amend(MoveLine(player), new(LogCode.MovesNext, names));
            return;
        }

        CloseOffers();
        if (Turn.FreeMarch)
        {
            // the march has no action of its own: the line is written beside the card's
            Turn.FreeMarch = false;
            Turn.Marching = true;
            Write(player, null, new(LogCode.Moves, names), []);
        }
        else
        {
            Turn.Actions++;
            Write(player, Turn.Actions, new(LogCode.Moves, names), []);
        }

        Turn.MoveEntry = Turn.Log.Count - 1;
    }

    // what cartography gives for the ships of a move action: an idea, and culture where navigation was used
    private void Chart(PlayerColor player, bool round)
    {
        if (!Uses(player, Advance.Cartography))
        {
            return;
        }

        if (!Turn.Sailed)
        {
            Turn.Sailed = true;
            Gain(player, Resource.Ideas);
        }

        if (round && !Turn.Navigated)
        {
            Turn.Navigated = true;
            Gain(player, Resource.CultureToken);
        }
    }

    // adds to the line of the move action how the group went and what it cost or brought
    private void Note(PlayerColor player, LogText note, Dictionary<Resource, int> before) =>
        Amend(MoveLine(player), note, Changes(player, before));

    /// <summary>The move action under way ends with groups left to move.</summary>
    public bool EndMove()
    {
        if (!IsMoving || IsFighting)
        {
            return false;
        }

        Act(EndMoving);

        return true;
    }
}
