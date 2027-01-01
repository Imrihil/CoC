namespace CoC.Game;

// The military side of the stock taken: how soon an equal force can reach each city, what it takes to be rid of the
// armies that threaten one, and which city of another is the best to take. Armies are counted as walking over land, a
// field to a move action; ships, roads and the terrain that stops a march are left out.
public sealed partial class CourtBrain
{
    /// <param name="Defenders">The military units in the city, a fortress counted as one.</param>
    /// <param name="Enemy">Who can bring an equal force soonest; null where nobody has one that can walk there.</param>
    /// <param name="Actions">
    /// The move actions that takes, one more for tactics still to be bought; for the barbarians, who move by event
    /// cards only, the fields.
    /// </param>
    public sealed record Peril(HexCoord City, int Defenders, PlayerColor? Enemy, int Army, int Actions);

    /// <param name="Field">An army outside a city, within two fields of one of the color's.</param>
    /// <param name="Actions">What beating it with one unit more takes; null where the color cannot get to that.</param>
    public sealed record Removal(HexCoord Field, PlayerColor Enemy, int Army, int? Actions);

    /// <param name="Recruits">The units still to be recruited for one more than holds the city.</param>
    /// <param name="Actions">Recruiting, collecting for it, tactics where missing, and the moves.</param>
    /// <param name="Win">The chance the attack takes the city.</param>
    /// <param name="Loss">The goods the units likely to fall are worth.</param>
    /// <param name="Gold">The gold the city pays.</param>
    /// <param name="Points">The pieces of the city that come over, each a point.</param>
    public sealed record Conquest(
        HexCoord City, PlayerColor Owner, int Size, int Recruits, int Actions, double Win, double Loss, int Gold,
        int Points);

    // the fields to walk to each field from the start, over land and over ground not yet turned over
    private static Dictionary<HexCoord, int> Ways(GameState game, HexCoord start)
    {
        var ways = new Dictionary<HexCoord, int> { [start] = 0 };
        var front = new Queue<HexCoord>([start]);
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

    // the armies on land of everyone but the color
    private static IEnumerable<(Hex Hex, PlayerColor Color, int Army)> Armies(GameState game, PlayerColor color) =>
        from hex in game.Hexes
        where hex.IsLand
        from owner in hex.Units.Keys.Select(unit => unit.Color).Distinct()
        let army = Soldiers(hex, owner)
        where owner != color && army > 0
        select (hex, owner, army);

    // a move more for an army that has yet to learn to march
    private static int Untaught(GameState game, PlayerColor color) =>
        color == PlayerColor.Barbarians || game.IsIbo(color) || game.Uses(color, Advance.Tactics) ? 0 : 1;

    private static List<Peril> Perils(Table table)
    {
        var (game, color) = (table.Game, table.Color);
        var enemies = Armies(game, color).ToList();
        return
        [
            .. table.Cities.Select(city =>
            {
                var ways = Ways(game, city.Coord);
                var defenders = Soldiers(city, color) + Walls(game, color, city.Coord);
                var soonest = enemies
                    .Where(one => one.Army >= Math.Max(1, defenders) && ways.ContainsKey(one.Hex.Coord))
                    .Select(one => (one.Color, one.Army, Actions: ways[one.Hex.Coord] + Untaught(game, one.Color)))
                    .OrderBy(one => one.Actions).ThenByDescending(one => one.Army)
                    .FirstOrDefault();
                return soonest.Army == 0
                    ? new Peril(city.Coord, defenders, null, 0, 0)
                    : new Peril(city.Coord, defenders, soonest.Color, soonest.Army, soonest.Actions);
            }).OrderBy(peril => peril.Enemy is null).ThenBy(peril => peril.Actions),
        ];
    }

    // the fewest actions that bring an army of so many to the field: one that stands, or one recruited in a city
    private static (int Actions, int Recruits, BattleOdds.Force Force)? Bring(
        Table table, Economy economy, Dictionary<HexCoord, int> ways, int needed)
    {
        var (game, color) = (table.Game, table.Color);
        if (Studying(table, economy, Missing(game, color, Advance.Tactics)) is not { } tactics)
        {
            return null;
        }

        (int Actions, int Recruits, BattleOdds.Force Force)? best = null;
        foreach (var hex in table.Mine.Where(unit => unit.Type.IsMilitary()).Select(unit => unit.Hex)
                     .Concat(table.Cities).Distinct())
        {
            if (!ways.TryGetValue(hex.Coord, out var way) || !hex.IsLand)
            {
                continue;
            }

            var standing = Soldiers(hex, color);
            var recruits = Math.Max(0, needed - standing);
            if (recruits > 0 && (hex.CityOwner != color || Raising(table, economy, UnitType.Infantry, recruits) is null))
            {
                continue;
            }

            var actions = tactics + way + (Raising(table, economy, UnitType.Infantry, recruits) ?? 0);
            if (best is { } found && found.Actions <= actions)
            {
                continue;
            }

            var force = BattleOdds.Force.Of(hex.Units
                .Where(unit => unit.Key.Color == color && unit.Key.Type.IsMilitary())
                .Select(unit => KeyValuePair.Create(unit.Key.Type, unit.Value)));
            best = (actions, recruits, force with { Infantry = force.Infantry + recruits });
        }

        return best;
    }

    private static List<Removal> Removals(Table table, Economy economy, List<Peril> perils)
    {
        var (game, color) = (table.Game, table.Color);
        return
        [
            .. Armies(game, color)
                .Where(one => one.Hex.CityOwner is null
                              && table.Cities.Any(city => city.Coord.Apart(one.Hex.Coord) <= 2))
                .Select(one => new Removal(one.Hex.Coord, one.Color, one.Army,
                    Bring(table, economy, Ways(game, one.Hex.Coord),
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
            if (Bring(table, economy, Ways(game, city.Coord), needed) is not { } brought)
            {
                continue;
            }

            var odds = BattleOdds.Of(brought.Force, defenders, walls);
            var points = city.CityElements.Count(one => one.Key != CityElement.Obelisk && one.Value == owner);
            var found = new Conquest(
                city.Coord, owner, city.CitySize, brought.Recruits, brought.Actions, odds.Win,
                BattleOdds.Outcome.Lost(brought.Force, odds.Attackers, _ => 2), GameState.CityGold(owner, city),
                points);
            if (best is null || Worth(found) > Worth(best))
            {
                best = found;
            }
        }

        return best;

        static double Worth(Conquest one) => one.Win * one.Points / Math.Max(1, one.Actions);
    }
}
