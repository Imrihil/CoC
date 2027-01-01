namespace CoC.Game;

/// <summary>What civilizations and leaders change about moving: two steps at once, ships for units, offerings to pay.</summary>
public sealed partial class GameState
{
    /// <summary>The culture to be matched before the current player may attack the city.</summary>
    public int CityGuard(HexCoord field) =>
        Contains(field) && this[field].CityOwner is { } owner
                        && owner != Turn.Current && LeaderOnMap(owner) == Leader.Cleopatra
            ? Turn.Offerings.Count(city => city == field)
            : 0;

    // what rules out starting a battle on the field: a truce, or a price the current player cannot pay
    private TurnRefusal CheckToll(HexCoord to)
    {
        var (target, player) = (this[to], Turn.Current);
        if (Truced(target, player))
        {
            return TurnRefusal.Truce;
        }

        // Cleopatra's offerings are to be matched before her city can be attacked, and the diplomat's partner paid
        var pact = PactPartner(target, player) is null ? 0 : PactPrice;
        return CityGuard(to) + pact > Spendable(player, Resource.CultureToken)
            ? TurnRefusal.CannotAfford
            : TurnRefusal.None;
    }

    // pays what an attack on the field costs and tells whether offerings were among it; who the pact is with is
    // asked before anything of the attacker's gets there
    private bool PayToll(HexCoord to, PlayerColor? partner)
    {
        var player = Turn.Current;
        var guard = CityGuard(to);
        if (guard > 0)
        {
            Spend(player, Resource.CultureToken, guard);
            Turn.Offerings.RemoveAll(c => c == to);
        }

        if (partner is { } paid)
        {
            PayThePact(player, paid);
        }

        return guard > 0;
    }

    // shipcraft: a move to the next field that turns ships into settlers or infantry, or the other way round
    private TurnRefusal CheckRefit(HexCoord from, HexCoord to, IReadOnlyDictionary<UnitType, int> units, UnitType into)
    {
        var player = Turn.Current;
        if (!Has(player, CivPower.Shipcraft))
        {
            return TurnRefusal.NeedsAdvance;
        }

        var (source, target) = (this[from], this[to]);
        if (!from.Neighbours().Contains(to))
        {
            return TurnRefusal.TooFar;
        }

        var ships = units.GetValueOrDefault(UnitType.Ship);
        var others = units.Where(u => u.Key != UnitType.Ship).Sum(u => u.Value);
        if (into == UnitType.Ship)
        {
            return ships > 0 || units.Keys.Any(type => type is not (UnitType.Settler or UnitType.Infantry))
                    ? TurnRefusal.NoUnits
                : !source.IsLand || target.IsLand ? TurnRefusal.WrongField
                : EnemyAt(target, player) ? TurnRefusal.EnemyThere
                : BoxLacks(player, UnitType.Ship, others) ? TurnRefusal.NoPieceLeft
                : TurnRefusal.None;
        }

        if (into is not (UnitType.Settler or UnitType.Infantry) || source.IsLand || !target.IsLand)
        {
            return TurnRefusal.WrongField;
        }

        if (ships == 0)
        {
            return TurnRefusal.NoUnits;
        }

        if (EnemyAt(target, player))
        {
            return TurnRefusal.EnemyThere;
        }

        if (into == UnitType.Infantry && !Uses(player, Advance.Tactics))
        {
            return TurnRefusal.NeedsTactics;
        }

        // what stays at sea has to fit on the ships that stay
        var staying = Hulls(source, player) - ships;
        if (Cargo(source, player) - others > ShipRoom(player) * staying)
        {
            return TurnRefusal.NoRoomOnShips;
        }

        var made = new Dictionary<UnitType, int>(units.Where(u => u.Key != UnitType.Ship));
        made[into] = made.GetValueOrDefault(into) + ships;
        return target.Units.GetValueOrDefault((player, UnitType.Settler)) + made.GetValueOrDefault(UnitType.Settler)
               > SettlerLimit ? TurnRefusal.SettlersFull
            : Crowds(target, made) ? TurnRefusal.ArmyFull
            : BoxLacks(player, into, ships) ? TurnRefusal.NoPieceLeft
            : TurnRefusal.None;
    }

    // Rome's roads take a group up to four fields, from one of its cities to another
    private List<HexCoord>? Highway(HexCoord from, HexCoord to, IReadOnlyDictionary<UnitType, int> units)
    {
        const int reach = 4;
        if (!Has(Turn.Current, CivPower.ImperialRoads) || !IsOwnCity(from) || !IsOwnCity(to))
        {
            return null;
        }

        var came = new Dictionary<HexCoord, List<HexCoord>> { [from] = [] };
        var open = new Queue<HexCoord>([from]);
        while (open.TryDequeue(out var at))
        {
            var way = came[at];
            foreach (var next in at.Neighbours().Where(Contains))
            {
                if (next == to)
                {
                    return way.Count < reach ? way : null;
                }

                if (way.Count + 1 < reach && this[next] is { IsLand: true, IsHidden: false } hex
                    && !EnemyAt(hex, Turn.Current) && !Crowds(hex, units) && came.TryAdd(next, [.. way, next]))
                {
                    open.Enqueue(next);
                }
            }
        }

        return null;
    }
}
