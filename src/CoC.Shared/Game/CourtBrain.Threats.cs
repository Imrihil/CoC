namespace CoC.Game;

// The military side of the stock taken: how soon an equal force can reach each city, what it takes to be rid of the
// armies that threaten one, and which city of another is the best to take. Armies go over land, a field to a move
// action, and over the sea in ships; roads and the terrain that stops a march are left out.
public sealed partial class CourtBrain
{
    /// <param name="Defenders">The military units in the city, a fortress counted as one.</param>
    /// <param name="Enemy">Who can bring an equal force soonest; null where nobody has one that can get there.</param>
    /// <param name="Army">The units that get there: of an army that sails, as many as the ships hold.</param>
    /// <param name="Actions">
    /// The move actions that takes, one more for tactics still to be bought; for the barbarians, who move by event
    /// cards only, the fields.
    /// </param>
    /// <param name="Sea">Whether that soonest way is over the sea.</param>
    public sealed record Peril(HexCoord City, int Defenders, PlayerColor? Enemy, int Army, int Actions, bool Sea);

    /// <param name="Field">An army outside a city, within two fields of one of the color's.</param>
    /// <param name="Actions">What beating it with one unit more takes; null where the color cannot get to that.</param>
    public sealed record Removal(HexCoord Field, PlayerColor Enemy, int Army, int? Actions);

    /// <param name="Recruits">The units still to be recruited for one more than holds the city.</param>
    /// <param name="Actions">Recruiting, collecting for it, tactics where missing, and the moves.</param>
    /// <param name="Win">The chance the attack takes the city.</param>
    /// <param name="Loss">The goods the units likely to fall are worth.</param>
    /// <param name="Gold">The gold the city pays.</param>
    /// <param name="Points">The pieces of the city that come over, each a point.</param>
    /// <param name="Sea">Whether the army has to sail.</param>
    public sealed record Conquest(
        HexCoord City, PlayerColor Owner, int Size, int Recruits, int Actions, double Win, double Loss, int Gold,
        int Points, bool Sea);

    // the fields to walk to each field from the start, over land and over ground not yet turned over
    private static Dictionary<HexCoord, int> Ways(GameState game, HexCoord start) => Ways(game, [start]);

    // and from the nearest of several
    private static Dictionary<HexCoord, int> Ways(GameState game, IReadOnlyCollection<HexCoord> starts)
    {
        var ways = starts.ToDictionary(start => start, _ => 0);
        var front = new Queue<HexCoord>(starts);
        while (front.TryDequeue(out var at))
        {
            foreach (var next in at.Neighbours())
            {
                if (game.Contains(next) && !ways.ContainsKey(next) && (game[next].IsFaceDown || game[next].IsLand))
                {
                    ways[next] = ways[at] + 1;
                    front.Enqueue(next);
                }
            }
        }

        return ways;
    }

    // the armies of everyone but the color, ashore or aboard
    private static IEnumerable<(Hex Hex, PlayerColor Color, int Army)> Armies(GameState game, PlayerColor color) =>
        from hex in game.Hexes
        from owner in hex.Units.Keys.Select(unit => unit.Color).Distinct()
        let army = Soldiers(hex, owner)
        where owner != color && army > 0
        select (hex, owner, army);

    // a move more for an army that has yet to learn to march
    private static int Untaught(GameState game, PlayerColor color) =>
        color == PlayerColor.Barbarians || game.IsIbo(color) || game.Uses(color, Advance.Tactics) ? 0 : 1;

    // the explored seas of the map, each as its fields; with navigation those that reach the rim are sailed as one
    private static List<HashSet<HexCoord>> Seas(GameState game, bool round)
    {
        List<HashSet<HexCoord>> seas = [];
        HashSet<HexCoord> seen = [], rim = [];
        foreach (var hex in game.Hexes)
        {
            if (hex.Terrain != Terrain.Water || hex.IsFaceDown || !seen.Add(hex.Coord))
            {
                continue;
            }

            var sea = new HashSet<HexCoord> { hex.Coord };
            var front = new Queue<HexCoord>([hex.Coord]);
            var edge = false;
            while (front.TryDequeue(out var at))
            {
                foreach (var next in at.Neighbours())
                {
                    if (!game.Contains(next) || !game[next].IsField)
                    {
                        edge = true;
                    }
                    else if (game[next] is { Terrain: Terrain.Water, IsFaceDown: false } && seen.Add(next))
                    {
                        sea.Add(next);
                        front.Enqueue(next);
                    }
                }
            }

            if (round && edge)
            {
                rim.UnionWith(sea);
            }
            else
            {
                seas.Add(sea);
            }
        }

        if (rim.Count > 0)
        {
            seas.Add(rim);
        }

        return seas;
    }

    // a sea a color can cross: its fields, the walk to its shore from each field, the moves from it to the target once
    // landed, the units the ships on it hold, and whether the first ship has yet to be recruited
    private sealed record Crossing(
        HashSet<HexCoord> Water, Dictionary<HexCoord, int> Shore, int Beyond, int Room, bool Build);

    // the ways of an army of a color to one field
    private sealed class Approach
    {
        private readonly Dictionary<HexCoord, int> _land;
        private readonly List<Crossing> _crossings = [];

        public Approach(GameState game, PlayerColor color, HexCoord target)
        {
            _land = Ways(game, target);
            if (color == PlayerColor.Barbarians)
            {
                return;
            }

            foreach (var sea in Seas(game, game.Uses(color, Advance.Navigation)))
            {
                var ships = sea.Sum(at => game[at].Units.GetValueOrDefault((color, UnitType.Ship)));
                var port = ships == 0 && game.Cities(color).Any(city =>
                    game[city].CityElements.ContainsKey(CityElement.Port) && city.Neighbours().Any(sea.Contains));
                if (ships == 0 && !port)
                {
                    continue;
                }

                var shore = sea.SelectMany(at => at.Neighbours())
                    .Where(at => game.Contains(at) && game[at] is { IsField: true } hex && (hex.IsFaceDown || hex.IsLand))
                    .Distinct().ToList();
                var beyond = shore.Where(_land.ContainsKey).Select(at => _land[at]).DefaultIfEmpty(int.MaxValue).Min();
                if (beyond == int.MaxValue)
                {
                    continue;
                }

                _crossings.Add(new(
                    sea, Ways(game, shore), beyond, Math.Max(1, ships) * game.ShipRoom(color), port));
            }
        }

        // from a field: the move actions, how many units come that way, whether over the sea and whether with a ship
        // still to be recruited. The way with room for the units asked about, and of those the shortest
        public (int Actions, int Room, bool Sea, bool Build)? From(HexCoord field, int units)
        {
            (int Actions, int Room, bool Sea, bool Build)? best =
                _land.TryGetValue(field, out var walk) ? (walk, int.MaxValue, false, false) : null;
            foreach (var crossing in _crossings)
            {
                // aboard already, sailing and landing take one action; from the shore they take two, as whoever has
                // just boarded does not land in the same one
                int actions;
                if (crossing.Water.Contains(field))
                {
                    actions = 1 + crossing.Beyond;
                }
                else if (crossing.Shore.TryGetValue(field, out var down))
                {
                    actions = down + 2 + crossing.Beyond + (crossing.Build ? 1 : 0);
                }
                else
                {
                    continue;
                }

                if (best is not { } held
                    || Math.Min(crossing.Room, units) > Math.Min(held.Room, units)
                    || Math.Min(crossing.Room, units) == Math.Min(held.Room, units) && actions < held.Actions)
                {
                    best = (actions, crossing.Room, true, crossing.Build);
                }
            }

            return best;
        }
    }

    private static List<Peril> Perils(Table table)
    {
        var (game, color) = (table.Game, table.Color);
        var enemies = Armies(game, color).ToList();
        return
        [
            .. table.Cities.Select(city =>
            {
                var defenders = Soldiers(city, color) + Walls(game, color, city.Coord);
                var ways = enemies.Select(one => one.Color).Distinct()
                    .ToDictionary(enemy => enemy, enemy => new Approach(game, enemy, city.Coord));
                var soonest = enemies
                    .Select(one => (one.Color, one.Army, Way: ways[one.Color].From(one.Hex.Coord, one.Army)))
                    .Where(one => one.Way is not null)
                    .Select(one => (one.Color, Army: Math.Min(one.Army, one.Way!.Value.Room),
                        Actions: one.Way!.Value.Actions + Untaught(game, one.Color), one.Way!.Value.Sea))
                    .Where(one => one.Army >= Math.Max(1, defenders))
                    .OrderBy(one => one.Actions).ThenByDescending(one => one.Army)
                    .FirstOrDefault();
                return soonest.Army == 0
                    ? new Peril(city.Coord, defenders, null, 0, 0, false)
                    : new Peril(city.Coord, defenders, soonest.Color, soonest.Army, soonest.Actions, soonest.Sea);
            }).OrderBy(peril => peril.Enemy is null).ThenBy(peril => peril.Actions),
        ];
    }

    // the fewest actions that bring an army of so many to the field: one that stands, or one recruited in a city
    private static (int Actions, int Recruits, BattleOdds.Force Force, bool Sea)? Bring(
        Table table, Economy economy, HexCoord target, int needed)
    {
        var (game, color) = (table.Game, table.Color);
        if (Studying(table, economy, Missing(game, color, Advance.Tactics)) is not { } tactics)
        {
            return null;
        }

        var approach = new Approach(game, color, target);
        (int Actions, int Recruits, BattleOdds.Force Force, bool Sea)? best = null;
        foreach (var hex in table.Mine.Where(unit => unit.Type.IsMilitary()).Select(unit => unit.Hex)
                     .Concat(table.Cities).Distinct())
        {
            if (approach.From(hex.Coord, needed) is not { } way || way.Room < needed)
            {
                continue;
            }

            var standing = Soldiers(hex, color);
            var recruits = Math.Max(0, needed - standing);
            if (recruits > 0 && (hex.CityOwner != color || Raising(table, economy, UnitType.Infantry, recruits) is null))
            {
                continue;
            }

            // the ship's own recruiting is counted with the way already: only what collecting for it takes is added
            var ship = way.Build ? Raising(table, economy, UnitType.Ship, 1) : 0;
            if (ship is null)
            {
                continue;
            }

            var actions = tactics + way.Actions + (Raising(table, economy, UnitType.Infantry, recruits) ?? 0)
                          + Math.Max(0, ship.Value - 1);
            if (best is { } found && found.Actions <= actions)
            {
                continue;
            }

            var force = BattleOdds.Force.Of(hex.Units
                .Where(unit => unit.Key.Color == color && unit.Key.Type.IsMilitary())
                .Select(unit => KeyValuePair.Create(unit.Key.Type, unit.Value)));
            best = (actions, recruits, force with { Infantry = force.Infantry + recruits }, way.Sea);
        }

        return best;
    }

    private static List<Removal> Removals(Table table, Economy economy)
    {
        var (game, color) = (table.Game, table.Color);
        return
        [
            .. Armies(game, color)
                .Where(one => one.Hex.IsLand && one.Hex.CityOwner is null
                              && table.Cities.Any(city => city.Coord.Apart(one.Hex.Coord) <= 2))
                .Select(one => new Removal(one.Hex.Coord, one.Color, one.Army,
                    Bring(table, economy, one.Hex.Coord,
                        Math.Min(game.ArmyCap(color, false), one.Army + 1))?.Actions))
                .OrderBy(removal => removal.Actions ?? int.MaxValue),
        ];
    }

    // the city of another that gives the most pieces for each action it takes
    private static Conquest? Target(Table table, Economy economy)
    {
        var (game, color) = (table.Game, table.Color);
        Conquest? best = null;
        foreach (var city in table.TheirCities)
        {
            var owner = city.CityOwner!.Value;
            var walls = city.CityElements.ContainsKey(CityElement.Fortress);
            var defenders = BattleOdds.Force.Of(city.Units
                .Where(unit => unit.Key.Color == owner && unit.Key.Type.IsMilitary())
                .Select(unit => KeyValuePair.Create(unit.Key.Type, unit.Value)));
            var needed = Math.Min(game.ArmyCap(color, false), defenders.Count + (walls ? 1 : 0) + 1);
            if (Bring(table, economy, city.Coord, needed) is not { } brought)
            {
                continue;
            }

            var odds = BattleOdds.Of(brought.Force, defenders, walls);
            var points = city.CityElements.Count(one => one.Key != CityElement.Obelisk && one.Value == owner);
            var found = new Conquest(
                city.Coord, owner, city.CitySize, brought.Recruits, brought.Actions, odds.Win,
                BattleOdds.Outcome.Lost(brought.Force, odds.Attackers, _ => 2), GameState.CityGold(owner, city),
                points, brought.Sea);
            if (best is null || Worth(found) > Worth(best))
            {
                best = found;
            }
        }

        return best;

        static double Worth(Conquest one) => one.Win * one.Points / Math.Max(1, one.Actions);
    }
}
