namespace CoC.Game;

/// <summary>
/// Whether an action can be taken to any end at all, whatever is picked for it: the button of one that cannot is
/// dead. The time for it - actions left, no battle or choice waiting - is part of every check asked here.
/// </summary>
public sealed partial class GameState
{
    /// <summary>The march of the great commander, which takes no action, is still to be made.</summary>
    public bool MarchesFreely => Turn.FreeMarch;

    /// <summary>Whether there is time for the action, whatever it would come to.</summary>
    public bool HasTimeFor(TurnAction action) =>
        Stage == GameStage.Turns && !Awaits(PendingKind.Roll) && !IsBusy && !Awaits(PendingKind.Trade) && !Awaits(PendingKind.Barter)
        // the groups left in a move under way can be moved even after the last action, and so can the march of the
        // great commander be made
        && (ActionsTaken < ActionLimit
            || (action == TurnAction.Move && (IsMoving || MarchesFreely))
            // Siyaj K'ak' and Go-Toba open an action of their own, and so do Gupta, the aqueducts and the leaders
            // whose city works for a fee
            || (action == TurnAction.Influence && FreeInfluence is not null)
            || (action == TurnAction.Advance
                && (FreeDevelopment || SeatOf(Leader.Gupta) is not null
                    || (Has(CurrentPlayer, CivPower.Aqueducts) && !HasAdvance(CurrentPlayer, Advance.Sanitation))))
            || (action == TurnAction.ActivateCity && Cities(CurrentPlayer).Any(HasRoyalFee))
            // and Nebuchadnezzar and Qin raise wonders without one
            || (action == TurnAction.ActivateCity && WonderCards().Count > 0 && Cities(CurrentPlayer).Any(RaisesFree))
            // Dido founds without an action
            || (action == TurnAction.FoundCity && CanFoundSomewhere()));

    /// <summary>Whether the city can do some of its work for a leader's fee instead of an action.</summary>
    public bool HasRoyalFee(HexCoord city) =>
        RoyalFee(city, CityTask.Build) is not null || RoyalFee(city, CityTask.Collect) is not null;

    /// <summary>The current player's cities whose mood can still get better.</summary>
    public IReadOnlyList<HexCoord> CheerableCities() =>
        [.. Cities(Turn.Current).Where(city => MoodSteps(city) > 0)];

    /// <summary>Whether any advance can be had now, in any of the ways open to the player.</summary>
    public bool CanResearchSomething() =>
        Enum.GetValues<Advance>().Any(advance => CheckAnyStudy(advance) == TurnRefusal.None);

    /// <summary>Whether a settler somewhere can found a city.</summary>
    public bool CanFoundSomewhere() => _hexes.Any(hex => CheckFoundCity(hex.Coord) == TurnRefusal.None);

    /// <summary>Whether some city's mood can be raised and paid for; with voting, on top of the actions.</summary>
    public bool CanCheerSomething(bool voting = false) =>
        CheerableCities().Any(city =>
            CheckHappiness(new Dictionary<HexCoord, int> { [city] = 1 }, voting) == TurnRefusal.None);

    /// <summary>
    /// Whether there is anything within reach to try influence on, with the culture to stretch the reach counted in;
    /// with arts, on top of the actions.
    /// </summary>
    public bool CanInfluenceSomething(bool arts = false) =>
        _hexes.Any(from => IsInfluenceSource(from.Coord)
                           && _hexes.Any(to => IsInfluenceTarget(from.Coord, to.Coord, arts)));

    /// <summary>Whether some city can collect, build, recruit or raise a wonder.</summary>
    public bool CanWorkSomewhere() =>
        Cities(Turn.Current).Any(city =>
            Enum.GetValues<CityTask>().Any(task => CheckTask(city, task) == TurnRefusal.None));

    // what stands in the way of the whole task comes first, then what could be put right soonest
    private static readonly TurnRefusal[] Telling =
    [
        TurnRefusal.NoActionsLeft, TurnRefusal.RollPending, TurnRefusal.BattlePending, TurnRefusal.RaidPending,
        TurnRefusal.TradePending, TurnRefusal.OfferPending, TurnRefusal.CityCrowded, TurnRefusal.NotYourCity, TurnRefusal.CityTired,
        TurnRefusal.OnlyCollect, TurnRefusal.Plague, TurnRefusal.AngryCity, TurnRefusal.CityTooBig,
        TurnRefusal.CannotAfford, TurnRefusal.OverLimit, TurnRefusal.ArmyFull, TurnRefusal.SettlersFull,
        TurnRefusal.NoPieceLeft,
    ];

    /// <summary>
    /// Why the city can do nothing of that kind now, or <see cref="TurnRefusal.None"/> when there is something: no
    /// building or wonder to raise, no unit to recruit, no field to collect from into what can still be kept.
    /// </summary>
    /// <param name="freeEconomy">For the collecting taken on top of the three actions.</param>
    /// <param name="card">The card being played with the task.</param>
    public TurnRefusal CheckTask(HexCoord city, CityTask task, bool freeEconomy = false, Card? card = null)
    {
        var refusals = new List<TurnRefusal>();
        foreach (var refusal in TaskChoices(city, task, freeEconomy, card))
        {
            // a figure that has to be brought from the map is still something to do
            if (refusal is TurnRefusal.None or TurnRefusal.PickPiece or TurnRefusal.PickLeader)
            {
                return TurnRefusal.None;
            }

            refusals.Add(refusal);
        }

        // a building refused for the size of its city only says that it cannot be put up there
        if (task == CityTask.Build && CheckCityGrowth(this[city]) != CityRefusal.None)
        {
            refusals.Add(TurnRefusal.CityTooBig);
        }

        return Telling.FirstOrDefault(refusals.Contains) is var told && told != TurnRefusal.None ? told
            : refusals.Count > 0 ? refusals[0]
            : TurnRefusal.NothingThere;
    }

    // every smallest choice the task comes to, each with what stands in its way
    private IEnumerable<TurnRefusal> TaskChoices(HexCoord city, CityTask task, bool freeEconomy, Card? card) => task switch
    {
        CityTask.Collect => Ways(city, task).SelectMany(how => Sources(city).SelectMany(field => Yields(city, field)
            .Select(resource => CheckCollect(city, [new Harvest(field, resource)], freeEconomy, how, card: card)))),
        CityTask.Build => Ways(city, task).SelectMany(how =>
            Enum.GetValues<CityElement>().Where(element => element != CityElement.Settlement)
                .Select(element => CheckBuild(city, element, how, card))
                // a card that builds raises no wonder
                .Concat(card is null ? WonderCards().Select(wonder => CheckWonder(city, wonder, how)) : [])),
        _ => SmallestOrders().Select(order => CheckRecruit(city, order)),
    };

    // one unit of each kind, had the usual way or for mood, and a card drafted in place of one
    private static IEnumerable<RecruitOrder> SmallestOrders()
    {
        foreach (var type in Enum.GetValues<UnitType>())
        {
            var one = new Dictionary<UnitType, int> { [type] = 1 };
            yield return new RecruitOrder(one);
            if (type is UnitType.Settler or UnitType.Infantry or UnitType.Ship)
            {
                yield return new RecruitOrder(one, SettlerForMood: type == UnitType.Settler,
                    InfantryForMood: type == UnitType.Infantry, ShipForMood: type == UnitType.Ship);
            }
        }

        yield return new RecruitOrder(new Dictionary<UnitType, int>(), Card: true);
    }

    private Activation?[] Ways(HexCoord city, CityTask task) =>
        RoyalFee(city, task) is null ? [null] : [null, new Activation(Royal: true)];

    /// <summary>Whether the player has nothing to move only because their armies wait for tactics.</summary>
    public bool ArmiesNeedTactics =>
        !Uses(Turn.Current, Advance.Tactics)
        && _hexes.SelectMany(hex => hex.Units.Keys).Where(unit => unit.Color == Turn.Current).ToList()
            is { Count: > 0 } units
        && units.All(unit => unit.Type.IsMilitary());

    /// <summary>
    /// Whether anything of the player's can be moved anywhere now: one unit, or all that stand together, by foot,
    /// by sail, by road or refitted.
    /// </summary>
    public bool CanMoveSomething()
    {
        if (GroupsLeft == 0)
        {
            return false;
        }

        var player = Turn.Current;
        var roads = CanUseRoads;
        using var routes = KeepRoutes();
        foreach (var from in _hexes)
        {
            var movable = Enum.GetValues<UnitType>()
                .Where(type => !type.IsMilitary() || Uses(player, Advance.Tactics))
                .Select(type => (Type: type, Count: Movable(from.Coord, type)))
                .Where(unit => unit.Count > 0)
                .ToList();
            // a city of nomads goes anywhere on foot, alone or with others
            if (CanMoveCity(from.Coord)
                && from.Coord.Neighbours().Any(to => Contains(to)
                    && CheckMove(from.Coord, to, new Dictionary<UnitType, int>(), city: true) == TurnRefusal.None))
            {
                return true;
            }

            if (movable.Count == 0)
            {
                continue;
            }

            List<Dictionary<UnitType, int>> groups =
            [
                .. movable.Select(unit => new Dictionary<UnitType, int> { [unit.Type] = 1 }),
                movable.ToDictionary(unit => unit.Type, unit => unit.Count),
            ];
            // a ship may take its load only whole, and the land units only without it
            groups.Add(movable.Where(unit => unit.Type != UnitType.Ship).ToDictionary(u => u.Type, u => u.Count));
            foreach (var to in _hexes.Where(hex => hex.IsField && hex.Coord != from.Coord))
            {
                if (groups.Any(group => group.Count > 0
                                        && (CheckMove(from.Coord, to.Coord, group) == TurnRefusal.None
                                            || (roads && CheckMove(from.Coord, to.Coord, group, roads: true)
                                                == TurnRefusal.None)
                                            || CheckMove(from.Coord, to.Coord, group, into: UnitType.Ship)
                                            == TurnRefusal.None)))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
