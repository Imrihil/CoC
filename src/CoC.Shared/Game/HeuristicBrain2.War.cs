namespace CoC.Game;

// Armies: what an attack is likely to bring and to cost, what a city left behind stands to lose, and influence. Units
// lost count as the goods and the actions it takes to raise them again, and a point taken from a rival counts beside the
// one gained.
public sealed partial class HeuristicBrain2
{
    // of an action spent recruiting, the part that falls to each unit
    private const double RecruitShare = 0.35;

    // how much the units a rival loses matter beside one's own
    private const double TheirLosses = 0.3;

    // a city left open matters less where an action is left to fill it again
    private const double Reinforced = 0.3;

    // what a city grown brings beyond its points, lost with it, for each of its size
    private const double Grown = 0.2;

    private static double Marching(View view, MarchMove move)
    {
        var game = view.Game;
        var force = BattleOdds.Force.Of(move.Group);
        var from = game[move.From];

        // what the field left behind stands to lose without those who go
        var bared = from.IsLand && force.Count > 0
            ? view.Risk(move.From, view.Guard(move.From, move.Group, leaving: true))
              - view.Risk(move.From, view.Guard(move.From))
            : 0;
        if (bared > 0 && view.CanRefill(move.From))
        {
            bared *= Reinforced;
        }

        if (game.IsAttack(move.To))
        {
            return view.Assault(move.To, force) - bared;
        }

        if (force.Count == 0 && move.Group.GetValueOrDefault(UnitType.Settler) > 0)
        {
            return Settling(view, move);
        }

        double points = -bared;
        if (force.Count > 0 && game[move.To].IsLand)
        {
            points += view.Risk(move.To, view.Guard(move.To)) - view.Risk(move.To, view.Guard(move.To, move.Group));
            points += view.Prospect(move.To, force) - view.Prospect(move.From, force);
        }

        // a step into the unknown is worth something to an army too
        points += view.Discovery(move.To) * 0.4;
        return points > 0.03 ? points : -0.2;
    }

    // settlers on their own: towards a better place, into the unknown, and away from one another, as two that walk
    // together see the same tiles and want the same ground
    private static double Settling(View view, MarchMove move)
    {
        var settlers = move.Group.GetValueOrDefault(UnitType.Settler);
        var others = view.OtherSettlers(move.From, settlers);
        var gain = view.Reach(move.To, others) - view.Reach(move.From, others);
        var risk = view.Danger(move.To) ? 0.5 : 0;
        var apart = others.Count == 0 ? int.MaxValue : others.Min(other => other.Apart(move.To));
        // turning over a new tile beats walking to ground already seen, unless a building waits for one more city
        var (walk, find) = view.Pressed ? (1.5, 0.5) : (1.0, 1.0);
        var points = gain - risk * 6 > 0.4 ? walk * (0.15 + Math.Min(gain, 3) * 0.1) : 0;
        points += find * view.Discovery(move.To);
        points += 0.04 * Math.Max(0, view.Unexplored(move.To) - view.Unexplored(move.From));
        points -= risk + (apart == 0 ? 0.3 : apart == 1 ? 0.15 : 0) + 0.2 * (settlers - 1);
        return points > 0.05 ? points : -0.2;
    }

    private static double Influencing(View view, InfluenceMove move)
    {
        var game = view.Game;
        var bonus = game.Uses(view.Color, Advance.Conversion) ? 1 : 0;
        var spare = game.Amount(view.Color, Resource.CultureToken) - game.ReachCost(move.From, move.Target);
        var boost = game.CanBoost(move.From, move.Target) ? Math.Max(0, spare) : 0;

        // the die alone, or made up to a five with culture tokens
        double chance = 0, tokens = 0;
        for (var face = 1; face <= 6; face++)
        {
            var missing = GameState.InfluenceSuccess - face - bonus;
            if (missing <= boost)
            {
                chance += 1.0 / 6;
                tokens += Math.Max(0, missing) / 6.0;
            }
        }

        var target = game[move.Target];
        var gain = move.Unit is var (owner, type)
            // a unit won over is one more for the bot and one fewer for them
            ? view.UnitWorth(type) * (1 + TheirLosses * view.Weight(owner))
            : 1 + (move.Element != CityElement.Settlement && target.CityElements.TryGetValue(move.Element, out var held)
                ? view.Weight(held)
                : 0);
        return chance * gain + (bonus > 0 ? chance * view.ValueOfOne(Resource.CultureToken) : 0)
               - tokens * view.ValueOfOne(Resource.CultureToken);
    }

    private sealed partial class View
    {
        private readonly Dictionary<(HexCoord, BattleOdds.Force, bool), double> _perils = [];
        private List<(PlayerColor Color, HexCoord At, BattleOdds.Force Army)>? _hosts;

        // the armies of others that can march: a player needs tactics for it
        private List<(PlayerColor Color, HexCoord At, BattleOdds.Force Army)> Hosts => _hosts ??=
        [
            .. from hex in Game.Hexes
               where hex.IsLand
               from units in hex.Units.Where(u => u.Key.Color != Color && u.Key.Type.IsMilitary())
                   .GroupBy(u => u.Key.Color)
               where units.Key == PlayerColor.Barbarians || Game.IsIbo(units.Key)
                     || Game.HasAdvance(units.Key, Advance.Tactics)
               select (units.Key, hex.Coord,
                   BattleOdds.Force.Of(units.Select(u => KeyValuePair.Create(u.Key.Type, u.Value)))),
        ];

        /// <summary>The army of the color on the field, with units come to it or gone from it.</summary>
        public BattleOdds.Force Guard(
            HexCoord field, IReadOnlyDictionary<UnitType, int>? moving = null, bool leaving = false)
        {
            var units = Game[field].Units.Where(u => u.Key.Color == Color && u.Key.Type.IsMilitary())
                .ToDictionary(u => u.Key.Type, u => u.Value);
            foreach (var (type, count) in moving ?? new Dictionary<UnitType, int>())
            {
                if (type.IsMilitary())
                {
                    units[type] = Math.Max(0, units.GetValueOrDefault(type) + (leaving ? -count : count));
                }
            }

            return BattleOdds.Force.Of(units);
        }

        public bool Walled(HexCoord field) =>
            Game[field].CityElements.ContainsKey(CityElement.Fortress) && Game[field].CityOwner == Color;

        /// <summary>The chance that the field is taken before the bot moves again, with that army on it.</summary>
        public double Peril(HexCoord field, BattleOdds.Force guard, bool fortress = false)
        {
            if (_perils.TryGetValue((field, guard, fortress), out var known))
            {
                return known;
            }

            double worst = 0;
            foreach (var (color, at, army) in Hosts)
            {
                // the further off, the less likely it is to come
                var comes = at.Apart(field) switch { 1 => 0.45, 2 => 0.25, 3 => 0.08, _ => 0 };
                if (color == PlayerColor.Barbarians)
                {
                    comes *= 0.3;
                }

                if (comes > worst)
                {
                    worst = Math.Max(worst, comes * BattleOdds.Of(army, guard, fortress).Win);
                }
            }

            return _perils[(field, guard, fortress)] = worst;
        }

        // the points that go with the fall of a city of one's own, or with settlers on a field
        private double Stake(HexCoord field)
        {
            var hex = Game[field];
            if (hex.CityOwner != Color)
            {
                return hex.Units.GetValueOrDefault((Color, UnitType.Settler)) * 0.8;
            }

            var pieces = hex.CityElements.Count(e => e.Value == Color && e.Key != CityElement.Obelisk)
                         + 2 * hex.Wonders.Count;
            // who takes them has them, which counts as much as that rival matters
            var rival = Hosts.Where(host => host.Color != PlayerColor.Barbarians)
                .Select(host => Weight(host.Color)).DefaultIfEmpty(0).Max();
            return pieces * (1 + rival) + Grown * hex.CitySize * Fade;
        }

        /// <summary>The points the bot stands to lose on the field with that army there.</summary>
        public double Risk(HexCoord field, BattleOdds.Force guard) =>
            Stake(field) is > 0 and var stake ? stake * Peril(field, guard, Walled(field)) : 0;

        /// <summary>
        /// The points the bot stands to lose on the field before it moves again, counted the way the table
        /// will actually run: who still has a turn before the bot's next one and how many actions of it an
        /// army would have to spend marching, over the ground that lies between, and barbarians only as far
        /// as an event card can move them. The planning bot ends its turn on this; the new bot's own move
        /// scores keep the plainer <see cref="Risk"/>.
        /// </summary>
        public double RiskAhead(HexCoord field, BattleOdds.Force guard) =>
            Stake(field) is > 0 and var stake ? stake * PerilAhead(field, guard, Walled(field)) : 0;

        private double PerilAhead(HexCoord field, BattleOdds.Force guard, bool fortress)
        {
            var order = Game.TurnOrder.ToList();
            var mine = order.IndexOf(Color);
            var safe = 1.0;
            foreach (var (color, at, army) in Hosts)
            {
                var win = BattleOdds.Of(army, guard, fortress).Win;
                // an army that would most likely lose is seldom sent at all
                var intent = win < 0.15 ? 0.4 : win < 0.35 ? 0.75 : 1;
                double comes;
                if (color == PlayerColor.Barbarians)
                {
                    // barbarians march only when an event card moves them, one field towards the drawer's
                    // cities, and only from within two fields of one
                    var cost = MarchCost(color, at, field);
                    comes = cost <= 1 ? 0.18 : cost <= 2 ? 0.10 : 0;
                }
                else
                {
                    // in the last round of the game a rival who has already had their turn gets no other
                    if (Game.Age >= Game.LastAge && Game.Round >= 3
                        && order.IndexOf(color) is var theirs && theirs >= 0 && theirs < mine)
                    {
                        continue;
                    }

                    // a rival in the middle of their turn has what is left of it; every other rival has a
                    // whole turn before the bot moves again, whenever in the order it falls
                    var actions = color == Game.CurrentPlayer && color != Color
                        ? Math.Max(0, Game.ActionLimit - Game.ActionsTaken)
                        : Game.ActionLimit;
                    var needed = (int)Math.Ceiling(MarchCost(color, at, field) - 0.001);
                    comes = needed > actions ? 0 : needed switch { <= 1 => 0.45, 2 => 0.25, _ => 0.08 };
                }

                safe *= 1 - comes * win * intent;
            }

            return 1 - safe;
        }

        // what marching from one field to another costs an army of the color, in move actions: the ground
        // between counted as it lies, water not crossed on foot, forest and mountains tiring, the unknown
        // slow, and a road through a city of their own quicker
        private double MarchCost(PlayerColor color, HexCoord from, HexCoord to)
        {
            if (from == to)
            {
                return 0;
            }

            var roads = Game.HasAdvance(color, Advance.Roads);
            var best = new Dictionary<HexCoord, double> { [from] = 0 };
            var queue = new PriorityQueue<HexCoord, double>();
            queue.Enqueue(from, 0);
            while (queue.TryDequeue(out var at, out var cost))
            {
                if (at == to)
                {
                    return cost;
                }

                if (cost > best.GetValueOrDefault(at, double.MaxValue) || cost >= 3.5)
                {
                    continue;
                }

                foreach (var next in at.Neighbours().Where(Game.Contains))
                {
                    var hex = Game[next];
                    var step = next == to ? 1
                        : hex.IsFaceDown ? 1.5
                        : !hex.IsLand ? double.MaxValue
                        : hex.CityOwner is { } owner && owner != color ? double.MaxValue
                        : roads && hex.CityOwner == color ? 0.6
                        : hex.Terrain is Terrain.Forest or Terrain.Mountains ? 1.4
                        : 1;
                    if (step < double.MaxValue && cost + step < best.GetValueOrDefault(next, double.MaxValue))
                    {
                        best[next] = cost + step;
                        queue.Enqueue(next, cost + step);
                    }
                }
            }

            return double.MaxValue;
        }

        /// <summary>
        /// What the event track is worth as it stands: the nearer the last cube, the more an exposed table
        /// counts against, as the next advance draws the event before anything else can be readied. Of the
        /// event cards about three in ten march the barbarians, who move towards the drawer's cities, and a
        /// lone infantry in an angry city is the one a civil war takes. Culture in hand to keep the card
        /// counts a little for. The planning bot ends its turn on this, so it readies a defence before the
        /// advance that draws, rather than after it.
        /// </summary>
        public double EventExposure()
        {
            var urgency = Game.EventCubesLeft(Color) switch { <= 1 => 1, 2 => 0.3, _ => 0.1 };
            double barbarians = 0;
            foreach (var city in Game.Cities(Color))
            {
                foreach (var (color, at, army) in Hosts.Where(host => host.Color == PlayerColor.Barbarians))
                {
                    if (MarchCost(color, at, city) <= 2)
                    {
                        barbarians += Stake(city)
                                      * BattleOdds.Of(army, Guard(city), Walled(city)).Win;
                    }
                }
            }

            var lone = Game.Cities(Color).Count(city =>
                Game[city].Mood != Mood.Happy
                && Game[city].Units.GetValueOrDefault((Color, UnitType.Infantry)) == 1
                && Guard(city).Count == 1);
            var harm = 0.29 * barbarians + 0.2 * lone + 0.03 * Game.Cities(Color).Count;
            var keep = Game.Amount(Color, Resource.CultureToken) >= 1 ? 0.08 : 0;
            return urgency * (keep - harm);
        }

        /// <summary>
        /// What the mix of each army is worth beside the same number of infantry, by the dice themselves:
        /// cavalry and elephants wake symbols infantry cannot, so an army of kinds fights better than an
        /// army of one kind, and the planning bot recruits and gathers its armies with that counted in.
        /// </summary>
        public double Diversity()
        {
            double total = 0;
            foreach (var hex in Game.Hexes.Where(hex => hex.IsLand))
            {
                var army = BattleOdds.Force.Of(hex.Units
                    .Where(u => u.Key.Color == Color && u.Key.Type.IsMilitary())
                    .Select(u => KeyValuePair.Create(u.Key.Type, u.Value)));
                if (army.Count < 2 || army.Cavalry + army.Elephants == 0)
                {
                    continue;
                }

                var defenders = new BattleOdds.Force(Math.Max(1, army.Count - 1), 1, 0, 0);
                var plain = new BattleOdds.Force(army.Count - army.Leader, 0, 0, army.Leader);
                total += Math.Max(0,
                    BattleOdds.Of(army, defenders).Win - BattleOdds.Of(plain, defenders).Win) * 1.5 * Fade;
            }

            return total;
        }

        /// <summary>
        /// What the armies threaten: the mirror of the safety counted against the bot, for the cities of
        /// rivals an army could march on before they can be readied. A rival who has to guard a city spends
        /// the actions and goods the threat asks of them, and a city that can be taken in one turn is worth
        /// pressing hardest; the stronger the bot's economy beside theirs, the more the pressure is worth,
        /// as it can be kept up. The planning bot ends its turn on this, so it builds and places armies
        /// where they press, not only where they defend.
        /// </summary>
        public double Pressure()
        {
            if (!Game.HasAdvance(Color, Advance.Tactics))
            {
                return 0;
            }

            var armies = Game.Hexes.Where(hex => hex.IsLand)
                .Select(hex => (hex.Coord, Army: BattleOdds.Force.Of(hex.Units
                    .Where(u => u.Key.Color == Color && u.Key.Type.IsMilitary())
                    .Select(u => KeyValuePair.Create(u.Key.Type, u.Value)))))
                .Where(one => one.Army.Count > 0)
                .ToList();
            if (armies.Count == 0)
            {
                return 0;
            }

            var mine = Game.Cities(Color).Sum(city => Game[city].CitySize);
            double total = 0;
            foreach (var hex in Game.Hexes.Where(hex =>
                         hex.CityOwner is { } owner && owner != Color
                         && (owner != PlayerColor.Barbarians || PosArmy > 0)))
            {
                var owner = hex.CityOwner!.Value;
                var guard = BattleOdds.Force.Of(hex.Units
                    .Where(u => u.Key.Color == owner && u.Key.Type.IsMilitary())
                    .Select(u => KeyValuePair.Create(u.Key.Type, u.Value)));
                var fortress = hex.CityElements.ContainsKey(CityElement.Fortress);
                // a barbarian city taken is a city founded for an action less, and its gold pays the army
                var stake = hex.CityElements.Count(e => e.Value == owner && e.Key != CityElement.Obelisk)
                            + 2 * hex.Wonders.Count
                            + (owner == PlayerColor.Barbarians ? 1.5 : 0);
                var theirs = Game.Cities(owner).Sum(city => Game[city].CitySize);
                var economy = Math.Clamp(0.6 + 0.2 * (mine - theirs), 0.4, 1.4);
                double best = 0;
                foreach (var (at, army) in armies)
                {
                    var needed = (int)Math.Ceiling(MarchCost(Color, at, hex.Coord) - 0.001);
                    if (needed > 3)
                    {
                        continue;
                    }

                    var comes = needed switch { <= 1 => 0.45, 2 => 0.25, _ => 0.08 };
                    var win = BattleOdds.Of(army, guard, fortress).Win;
                    // a city that can fall in one turn presses hardest of all
                    var demolish = needed <= 1 && win > 0.65 ? 1.5 : 1;
                    best = Math.Max(best, comes * win * stake
                                          * (owner == PlayerColor.Barbarians ? 0.7 : Weight(owner))
                                          * economy * demolish);
                }

                total += best;
            }

            // where two fight, a third profits: pressure counts for less with more players at the table
            return total * 0.5 * Fade * (Game.Players.Count <= 2 ? 1 : 0.35);
        }

        /// <summary>
        /// What a standing army and an early income are worth beside the units and cities themselves: a
        /// full garrison in a city on the border, with a fortress, deters what a lone unit invites; an
        /// army of a dozen is a goal met and a threat everywhere; and early on the main city grown and
        /// happy pays for everything after it, so it comes before a building in a new city. Recruiting
        /// in full, after collecting for it, is how the garrison and the army get there.
        /// </summary>
        public double ArmyAndIncome()
        {
            double total = 0;
            foreach (var city in Game.Cities(Color))
            {
                var border = Hosts.Any(host => host.At.Apart(city) <= 3)
                             || Game.Hexes.Any(hex => hex.CityOwner is { } owner && owner != Color
                                                      && hex.Coord.Apart(city) <= 2);
                if (!border)
                {
                    continue;
                }

                var garrison = Math.Min(4, Guard(city).Count);
                total += new[] { 0.25, 0.2, 0.15, 0.1 }.Take(garrison).Sum();
                if (garrison >= 2 && Walled(city))
                {
                    total += 0.2;
                }
            }

            var army = Game.Hexes.SelectMany(hex => hex.Units)
                .Where(u => u.Key.Color == Color && (u.Key.Type.IsMilitary() || u.Key.Type == UnitType.Ship))
                .Sum(u => u.Value);
            total += 0.05 * Math.Min(12, army);
            if (Game.Age <= 3 && Game.Cities(Color) is { Count: > 0 } cities)
            {
                var main = cities.Select(city => Game[city]).MaxBy(hex => hex.CitySize)!;
                total += (main.CitySize * 0.12 + (main.Mood == Mood.Happy ? 0.15 : 0)) * (4 - Game.Age) / 3.0;
            }

            return total * Fade;
        }

        /// <summary>What walls would save of the city.</summary>
        public double FortressSaves(HexCoord city) =>
            Stake(city) * (Peril(city, Guard(city)) - Peril(city, Guard(city), fortress: true));

        /// <summary>Whether an action is left after this march to raise a unit where it sets out from.</summary>
        public bool CanRefill(HexCoord city) =>
            Game[city].CityOwner == Color
            && Game.ActionLimit - Game.Turn.Actions - (Game.IsMoving ? 0 : 1) > 0
            && Game.TimesActivated(city) == 0
            && Game.HasPieceLeft(Color, UnitType.Infantry)
            && GameState.UnitPrice(UnitType.Infantry).Suggest(resource => Game.Amount(Color, resource)) is not null;

        /// <summary>The points it takes to raise such a unit again.</summary>
        public double UnitWorth(UnitType type)
        {
            var price = GameState.UnitPrice(type);
            var goods = price.Asked.Sum(part => part.Count * (part.Resource.IsToken() ? 0.4 : 1.0 / Capacity));
            return PerAction * (goods + RecruitShare);
        }

        // whoever holds the field against the bot: ships at sea, the army on land
        private (PlayerColor? Color, BattleOdds.Force Army) Defender(HexCoord field)
        {
            var hex = Game[field];
            var units = hex.Units
                .Where(u => u.Key.Color != Color && (hex.IsLand ? u.Key.Type.IsMilitary() : u.Key.Type == UnitType.Ship))
                .ToList();
            var color = units.Count > 0 ? units[0].Key.Color : hex.CityOwner;
            return (color, BattleOdds.Force.Of(units.Select(u => KeyValuePair.Create(u.Key.Type, u.Value))));
        }

        // the points of winning the field: the pieces of a city, what they lose by it, the gold, one city more
        private double Prize(HexCoord field)
        {
            var hex = Game[field];
            if (hex.CityOwner is not { } owner || owner == Color)
            {
                return 0;
            }

            var theirs = hex.CityElements.Count(e => e.Value == owner && e.Key != CityElement.Obelisk);
            var razed = !Game.HasPieceLeft(Color, CityElement.Settlement);
            var mine = razed
                ? 0
                : hex.CityElements.Count(e => e.Value == owner && e.Key != CityElement.Obelisk
                                              && Game.HasPieceLeft(Color, e.Key));
            var gold = owner == PlayerColor.Barbarians || hex.Mood == Mood.Angry ? 1
                : hex.CitySize + (hex.Mood == Mood.Happy ? 1 : 0);
            return mine + hex.Wonders.Count * 2 + Weight(owner) * (theirs + hex.Wonders.Count * 2)
                   + Gain(Enumerable.Repeat(Resource.Gold, gold)) * Later
                   + (razed ? 0 : (0.2 + 0.1 * hex.CitySize) * Fade);
        }

        /// <summary>The points an attack with that army is likely to bring, less what it is likely to cost.</summary>
        public double Assault(HexCoord field, BattleOdds.Force force)
        {
            var (color, army) = Defender(field);
            if (color is not { } defender || force.Count == 0)
            {
                return -0.5;
            }

            var hex = Game[field];
            var fortress = hex.IsLand && hex.CityOwner == defender
                           && hex.CityElements.ContainsKey(CityElement.Fortress);
            var odds = BattleOdds.Of(force, army, fortress);
            var weight = Weight(defender);
            return odds.Win * Prize(field)
                   - BattleOdds.Outcome.Lost(force, odds.Attackers, UnitWorth)
                   + TheirLosses * weight * BattleOdds.Outcome.Lost(army, odds.Defenders, UnitWorth)
                   // a leader slain is two points to who slew them
                   + 2 * BattleOdds.Outcome.LeaderFalls(army, odds.Defenders)
                   - 2 * weight * BattleOdds.Outcome.LeaderFalls(force, odds.Attackers);
        }

        /// <summary>What an army is worth where it stands for the cities it could go for from there.</summary>
        public double Prospect(HexCoord from, BattleOdds.Force force)
        {
            double best = 0;
            foreach (var city in _targets.Value)
            {
                var steps = city.Apart(from);
                // the walk and the attack are actions of their own
                if (steps <= 5 && Assault(city, force) is > 0 and var worth)
                {
                    best = Math.Max(best, worth / (steps + 1));
                }
            }

            return best;
        }
    }
}
