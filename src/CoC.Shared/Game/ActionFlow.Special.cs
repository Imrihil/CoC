namespace CoC.Game;

// errands from a field to a field, the Chinese boxers and the marches of raiders
public sealed partial class ActionFlow
{
    // ----- errands: from a field to a field -----

    public Errand? Errand { get; private set; }

    private HexCoord? _errandFrom;
    private UnitType? _errandUnit;

    /// <summary>The field the errand starts from: the one pointed out, or the only one there is.</summary>
    public HexCoord? ErrandFrom
    {
        get
        {
            if (Errand is not { } errand)
            {
                return null;
            }

            var starts = Game.ErrandSteps(errand).Select(s => s.From).Distinct().ToList();
            return _errandFrom is { } picked && starts.Contains(picked) ? picked
                : starts is [var only] ? only
                : null;
        }
    }

    /// <summary>The kinds of unit the errand can take from where it starts, when it asks for one.</summary>
    public IReadOnlyList<UnitType> ErrandUnits =>
        Errand is { } errand && ErrandFrom is { } from
            ? [.. Game.ErrandSteps(errand).Where(s => s.From == from).Select(s => s.Unit).OfType<UnitType>().Distinct()]
            : [];

    public UnitType? ErrandUnit =>
        ErrandUnits is { Count: > 0 } units
            ? _errandUnit is { } picked && units.Contains(picked) ? picked : units[0]
            : null;

    public void ChooseErrandUnit(UnitType type) => _errandUnit = type;

    private const Errand Hegemony = CoC.Game.Errand.Hegemony;
    private ErrandStep? _colony;
    private readonly Dictionary<UnitType, int> _ashore = [];

    /// <summary>The city Hegemony is about to found, while who goes ashore there is still to be said.</summary>
    public ErrandStep? Colony =>
        Errand == Hegemony && _colony is { } step && step.From == ErrandFrom
        && Game.ErrandSteps(Hegemony).Contains(step)
            ? step
            : null;

    public IReadOnlyDictionary<UnitType, int> Ashore => _ashore;

    public void SetAshore(UnitType type, int count) => _ashore[type] = count;

    public bool FoundColony()
    {
        if (Colony is not { } step || !Game.RunErrand(Hegemony, step, new Dictionary<UnitType, int>(_ashore)))
        {
            return false;
        }

        Ran(Hegemony);
        return true;
    }

    // the errand is done with once; it stays taken up while there is more for it to do
    private void Ran(Errand errand)
    {
        (_errandFrom, _colony) = (null, null);
        if (Game.ErrandSteps(errand).Count == 0)
        {
            Reset();
        }
    }

    /// <summary>Takes up an errand, or lets go of it when it was the one taken up already.</summary>
    public void ChooseErrand(Errand errand)
    {
        var again = Errand == errand;
        Reset();
        Errand = again ? null : errand;
    }

    private void ClickErrand(HexCoord coord)
    {
        var errand = Errand!.Value;
        var steps = Game.ErrandSteps(errand);
        if (ErrandFrom is { } from
            && steps.FirstOrDefault(s => s.From == from && s.To == coord && s.Unit == ErrandUnit) is { } step)
        {
            if (errand == Hegemony && Game.AsksWhoGoesAshore(step))
            {
                (_errandFrom, _colony) = (from, step);
                _ashore.Clear();
                foreach (var (type, count) in Game.MostAshore(step))
                {
                    _ashore[type] = count;
                }

                return;
            }

            Game.RunErrand(errand, step);
            Ran(errand);
        }
        else if (steps.Any(s => s.From == coord))
        {
            _errandFrom = coord;
        }
        else
        {
            Refuse(TurnRefusal.WrongField);
        }
    }

    private List<FieldMark> ErrandMarks()
    {
        var steps = Game.ErrandSteps(Errand!.Value);
        if (ErrandFrom is not { } from)
        {
            return [.. steps.Select(s => s.From).Distinct().Select(c => new FieldMark(c, MarkKind.Option))];
        }

        return
        [
            new FieldMark(from, MarkKind.Source),
            .. steps.Where(s => s.From == from && s.Unit == ErrandUnit).Select(s => s.To).Distinct()
                .Select(to => new FieldMark(to, to == Colony?.To ? MarkKind.Chosen
                    : Game.IsAttack(to) ? MarkKind.Attack
                    : MarkKind.Option)),
        ];
    }

    // ----- the Chinese boxers: field by field, then all at once -----

    private readonly Dictionary<HexCoord, Exchange> _exchanges = [];

    public bool Boxing { get; private set; }

    /// <summary>The field whose settlers and infantry are being counted out.</summary>
    public HexCoord? BoxerField { get; private set; }

    public IReadOnlyList<Exchange> Exchanges => [.. _exchanges.Values];

    public Exchange ExchangeAt(HexCoord field) => _exchanges.GetValueOrDefault(field) ?? new Exchange(field, 0, 0);

    public void SetExchange(Exchange exchange)
    {
        if (exchange is { Settlers: 0, Infantry: 0 })
        {
            _exchanges.Remove(exchange.Field);
        }
        else
        {
            _exchanges[exchange.Field] = exchange;
        }
    }

    public void ChooseBoxers()
    {
        var again = Boxing;
        Reset();
        Boxing = !again;
        BoxerField = Boxing && Game.BoxerFields is [var only] ? only : null;
    }

    public bool Box()
    {
        if (!Game.Exchange(Exchanges))
        {
            return false;
        }

        Reset();
        return true;
    }

    // ----- raids of barbarians and pirates -----

    private HexCoord? _marching;

    /// <summary>The unit a city of the barbarians gets where there is a choice.</summary>
    public UnitType BarbarianType { get; private set; } = UnitType.Infantry;

    public void ChooseBarbarianType(UnitType type) => BarbarianType = type;

    /// <summary>The barbarian army that is to march: the only one that can goes without being picked.</summary>
    public HexCoord? Marching
    {
        get
        {
            var armies = Game.MarchingArmies();
            return _marching is { } picked && armies.Contains(picked) ? picked
                : armies is [var only] ? only
                : null;
        }
    }

    // what a hired army is paid with: what was chosen while there is any of it
    private Resource? Paying() =>
        Game.Raid is { Hired: true } raid && Game.CanSpend(raid.Player, HirePay) ? HirePay : null;

    // while a raid waits, the map is only for pointing out what it asks for
    private void ClickRaid(HexCoord coord)
    {
        switch (Game.Raid!.Step)
        {
            case RaidStep.Barren:
                Game.LayWaste(coord);
                break;
            case RaidStep.Settle:
                Game.BarbariansSettle(coord);
                break;
            case RaidStep.Reinforce:
                if (Game.BarbarianRecruits(coord) is { Count: > 0 } offered)
                {
                    Game.Reinforce(coord, offered.Contains(BarbarianType) ? BarbarianType : offered[0]);
                }

                break;
            case RaidStep.March:
                if (Game.MarchingArmies().Contains(coord))
                {
                    _marching = coord;
                }
                else if (Marching is { } from && Game.March(from, coord, Paying()))
                {
                    _marching = null;
                }

                break;
            case RaidStep.Recall:
                Game.RecallPirates(coord);
                break;
            case RaidStep.Sail:
                Game.PlacePirates(coord);
                break;
            case RaidStep.Tribute:
                Game.PayTributeInMood(coord);
                break;
        }
    }

    private List<FieldMark> RaidMarks()
    {
        if (Marching is { } from)
        {
            return
            [
                new FieldMark(from, MarkKind.Source),
                .. Game.MarchTargets(from)
                    .Select(to => new FieldMark(to, Game.IsBarbarianTarget(to) ? MarkKind.Attack : MarkKind.Option)),
            ];
        }

        IEnumerable<HexCoord> open = Game.Raid!.Step switch
        {
            RaidStep.Barren => Game.BarrenSites(),
            RaidStep.Settle => Game.BarbarianSites(),
            RaidStep.Reinforce => Game.Raid.Fields,
            RaidStep.March => Game.MarchingArmies(),
            RaidStep.Recall => Game.PirateFields(),
            RaidStep.Sail => Game.PirateSeas(),
            _ => Game.TributeCities(),
        };
        return [.. open.Select(coord => new FieldMark(coord, MarkKind.Option))];
    }
}
