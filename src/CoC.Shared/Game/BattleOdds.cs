using System.Collections.Concurrent;

namespace CoC.Game;

/// <summary>
/// How a fight to the end is likely to go, worked out over every throw of the dice: the abilities of the units and the
/// fortress of the first round, each side giving up its cheapest units first. Cards, leaders' powers and what a
/// civilization adds are left out. It knows nothing but the two armies.
/// </summary>
public static class BattleOdds
{
    /// <summary>An army as far as the dice care. At sea the ships go as <see cref="Plain"/>: they have no abilities.</summary>
    public readonly record struct Force(int Infantry, int Cavalry, int Elephants, int Leader, int Plain = 0)
    {
        public int Count => Infantry + Cavalry + Elephants + Leader + Plain;

        public static Force Of(IEnumerable<KeyValuePair<UnitType, int>> units)
        {
            var force = new Force();
            foreach (var (type, count) in units)
            {
                force = type switch
                {
                    UnitType.Infantry => force with { Infantry = force.Infantry + count },
                    UnitType.Cavalry => force with { Cavalry = force.Cavalry + count },
                    UnitType.Elephant => force with { Elephants = force.Elephants + count },
                    UnitType.Leader => force with { Leader = force.Leader + count },
                    UnitType.Ship => force with { Plain = force.Plain + count },
                    _ => force,
                };
            }

            return force;
        }

        // so many of the units fall, those that cost least first
        internal Force Without(int losses)
        {
            var plain = Math.Min(losses, Plain);
            var infantry = Math.Min(losses -= plain, Infantry);
            var cavalry = Math.Min(losses -= infantry, Cavalry);
            var elephants = Math.Min(losses -= cavalry, Elephants);
            var leader = Math.Min(losses - elephants, Leader);
            return new Force(Infantry - infantry, Cavalry - cavalry, Elephants - elephants, Leader - leader,
                Plain - plain);
        }
    }

    /// <summary>
    /// The chance that the attacker is left holding the field, and what each side is likely to have left.
    /// </summary>
    public sealed record Outcome(double Win, IReadOnlyList<(Force Left, double Chance)> Attackers,
        IReadOnlyList<(Force Left, double Chance)> Defenders)
    {
        /// <summary>What the losses of a side are worth on average, unit by unit.</summary>
        public static double Lost(
            Force before, IReadOnlyList<(Force Left, double Chance)> after, Func<UnitType, double> worth) =>
            after.Sum(one => one.Chance
                             * ((before.Infantry - one.Left.Infantry) * worth(UnitType.Infantry)
                                + (before.Cavalry - one.Left.Cavalry) * worth(UnitType.Cavalry)
                                + (before.Elephants - one.Left.Elephants) * worth(UnitType.Elephant)
                                + (before.Leader - one.Left.Leader) * worth(UnitType.Leader)
                                + (before.Plain - one.Left.Plain) * worth(UnitType.Ship)));

        public static double LeaderFalls(Force before, IReadOnlyList<(Force Left, double Chance)> after) =>
            before.Leader == 0 ? 0 : after.Where(one => one.Left.Leader == 0).Sum(one => one.Chance);
    }

    /// <summary>
    /// What a side has in the round about to be thrown beside its plain dice: more to the value or less, dice, blocked
    /// hits, units whose symbols wake nothing, and the chance that a push takes one more of the enemy after the losses.
    /// </summary>
    public readonly record struct Edge(int Value = 0, int Dice = 0, int Cancels = 0, bool Mute = false, double Push = 0);

    /// <summary>
    /// How the fight is likely to go when the round about to be thrown is not a plain one; those after it are.
    /// </summary>
    public static Outcome Round(Force attacker, Force defender, Edge attacks, Edge defends)
    {
        if (attacker.Count == 0 || (defender.Count == 0 && defends.Dice <= 0))
        {
            return new Outcome(attacker.Count > 0 ? 1 : 0, [(attacker, 1)], [(defender, 1)]);
        }

        var next = new Dictionary<(int, int), double>();
        void Fall(int lost, int felled, double chance)
        {
            if (chance > 0)
            {
                var key = (Math.Min(lost, attacker.Count), Math.Min(felled, defender.Count));
                next[key] = next.GetValueOrDefault(key) + chance;
            }
        }

        var theirs = Thrown(defender, defends);
        foreach (var a in Thrown(attacker, attacks))
        {
            foreach (var d in theirs)
            {
                var lost = Math.Clamp(d.Hits - a.Cancels, 0, attacker.Count);
                var felled = Math.Clamp(a.Hits - d.Cancels, 0, defender.Count);
                // both count what fell before either pushes
                var more = felled >= lost ? attacks.Push : 0;
                var back = lost >= felled ? defends.Push : 0;
                var chance = a.Chance * d.Chance;
                Fall(lost, felled, chance * (1 - more) * (1 - back));
                Fall(lost, felled + 1, chance * more * (1 - back));
                Fall(lost + 1, felled, chance * (1 - more) * back);
                Fall(lost + 1, felled + 1, chance * more * back);
            }
        }

        return Mix(
        [
            .. next.Select(one =>
                (Of(attacker.Without(one.Key.Item1), defender.Without(one.Key.Item2)), one.Value)),
        ]);
    }

    /// <summary>One of several ways a fight can go, each with its chance.</summary>
    public static Outcome Mix(IReadOnlyList<(Outcome Outcome, double Chance)> ways)
    {
        double win = 0;
        var attackers = new Dictionary<Force, double>();
        var defenders = new Dictionary<Force, double>();
        foreach (var (outcome, share) in ways)
        {
            win += share * outcome.Win;
            foreach (var (left, p) in outcome.Attackers)
            {
                attackers[left] = attackers.GetValueOrDefault(left) + share * p;
            }

            foreach (var (left, p) in outcome.Defenders)
            {
                defenders[left] = defenders.GetValueOrDefault(left) + share * p;
            }
        }

        return new Outcome(win,
            [.. attackers.Select(one => (one.Key, one.Value))],
            [.. defenders.Select(one => (one.Key, one.Value))]);
    }

    // the hits and the cancels of a throw with what the side has beside the dice
    private static (int Hits, int Cancels, double Chance)[] Thrown(Force force, Edge edge) =>
    [
        .. Dice(force, Math.Max(-force.Count, edge.Dice), edge.Mute)
            .Select(one => (Math.Max(0, one.Value + edge.Value) / 5, one.Cancels + edge.Cancels, one.Chance)),
    ];

    private readonly record struct Fight(Force Attacker, Force Defender, bool Fortress);

    private static readonly ConcurrentDictionary<Fight, Outcome> Fights = new();

    // what the dice of a throw come to and cancel, with how likely each pair is
    private static readonly ConcurrentDictionary<(Force, int, bool), (int Value, int Cancels, double Chance)[]> Rolls =
        new();

    // the hits and the cancels of a plain throw
    private static readonly ConcurrentDictionary<(Force, int), (int Hits, int Cancels, double Chance)[]> Throws = new();

    public static Outcome Of(Force attacker, Force defender, bool fortress = false)
    {
        var fight = new Fight(attacker, defender, fortress);
        return Fights.TryGetValue(fight, out var known) ? known : Fights[fight] = Work(fight);
    }

    private static Outcome Work(Fight fight)
    {
        var (attacker, defender, fortress) = fight;
        if (attacker.Count == 0 || (defender.Count == 0 && !fortress))
        {
            return new Outcome(attacker.Count > 0 ? 1 : 0, [(attacker, 1)], [(defender, 1)]);
        }

        var attacks = Throw(attacker, 0);
        var defends = Throw(defender, fortress ? 1 : 0);
        var next = new Dictionary<(int, int), double>();
        foreach (var a in attacks)
        {
            foreach (var d in defends)
            {
                // the fortress blocks a hit as well as adding a die
                var lost = Math.Clamp(d.Hits - a.Cancels, 0, attacker.Count);
                var felled = Math.Clamp(a.Hits - d.Cancels - (fortress ? 1 : 0), 0, defender.Count);
                next[(lost, felled)] = next.GetValueOrDefault((lost, felled)) + a.Chance * d.Chance;
            }
        }

        // a round that changes nothing is thrown again, but for the first at a fortress, which is gone after it
        var same = fortress ? 0 : next.GetValueOrDefault((0, 0));
        if (!fortress)
        {
            next.Remove((0, 0));
        }

        double win = 0;
        var attackers = new Dictionary<Force, double>();
        var defenders = new Dictionary<Force, double>();
        foreach (var ((lost, felled), chance) in next)
        {
            var share = chance / (1 - same);
            var after = Of(attacker.Without(lost), defender.Without(felled));
            win += share * after.Win;
            foreach (var (left, p) in after.Attackers)
            {
                attackers[left] = attackers.GetValueOrDefault(left) + share * p;
            }

            foreach (var (left, p) in after.Defenders)
            {
                defenders[left] = defenders.GetValueOrDefault(left) + share * p;
            }
        }

        return new Outcome(win,
            [.. attackers.Select(one => (one.Key, one.Value))],
            [.. defenders.Select(one => (one.Key, one.Value))]);
    }

    private static (int Hits, int Cancels, double Chance)[] Throw(Force force, int extra) =>
        Throws.TryGetValue((force, extra), out var known) ? known : Throws[(force, extra)] =
        [
            .. Dice(force, extra, mute: false).GroupBy(one => (Hits: one.Value / 5, one.Cancels))
                .Select(same => (same.Key.Hits, same.Key.Cancels, same.Sum(one => one.Chance))),
        ];

    private static (int Value, int Cancels, double Chance)[] Dice(Force force, int extra, bool mute) =>
        Rolls.TryGetValue((force, extra, mute), out var known)
            ? known
            : Rolls[(force, extra, mute)] = Roll(force, extra, mute);

    // every set of faces the dice can show, each as often as it comes, with the abilities woken lowest die first
    private static (int Value, int Cancels, double Chance)[] Roll(Force force, int extra, bool mute)
    {
        var faces = CombatDie.Faces.OrderBy(face => face.Value).ToArray();
        var dice = force.Count + extra;
        var results = new Dictionary<(int, int), double>();
        var shown = new DieFace[dice];

        // the faces are taken in order, so each set comes once; its weight is the orders it can be thrown in
        void Pick(int at, int from, double ways, int run)
        {
            if (at == dice)
            {
                var (infantry, cavalry, elephants) =
                    mute ? (0, 0, 0) : (force.Infantry, force.Cavalry, force.Elephants);
                var value = 0;
                var cancels = 0;
                foreach (var face in shown)
                {
                    if (face.Icon == UnitType.Elephant && elephants > 0)
                    {
                        // the elephant blocks a hit at the cost of the die
                        elephants--;
                        cancels++;
                        continue;
                    }

                    value += face.Value;
                    if (face.Icon == UnitType.Infantry && infantry > 0)
                    {
                        infantry--;
                        value++;
                    }
                    else if (face.Icon == UnitType.Cavalry && cavalry > 0)
                    {
                        cavalry--;
                        value += 2;
                    }
                }

                var key = (value, cancels);
                results[key] = results.GetValueOrDefault(key) + ways / Math.Pow(faces.Length, dice);
                return;
            }

            for (var next = from; next < faces.Length; next++)
            {
                shown[at] = faces[next];
                var repeats = at > 0 && next == from ? run + 1 : 1;
                Pick(at + 1, next, ways * (at + 1) / repeats, repeats);
            }
        }

        Pick(0, 0, 1, 0);
        return [.. results.Select(one => (one.Key.Item1, one.Key.Item2, one.Value))];
    }
}
