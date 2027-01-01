namespace CoC.Game;

// Armies: what an attack is likely to bring and to cost, what a city left behind stands to lose, and influence. Units
// lost count as the goods and the actions it takes to raise them again, and a point taken from a rival counts beside the
// one gained.
public sealed partial class HeuristicBrain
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
