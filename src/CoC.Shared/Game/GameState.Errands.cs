namespace CoC.Game;

/// <summary>What asks for a field to be pointed out, and where from there it goes.</summary>
public enum Errand
{
    Hegemony,
    Push,
    Landing,
    Fleet,
    Sprawl,
    Deploy,
    Gallop,
}

/// <summary>One thing an errand can do: from a field to a field, with a kind of unit where there is a choice.</summary>
public sealed record ErrandStep(HexCoord From, HexCoord To, UnitType? Unit = null);

/// <summary>The moves only some civilizations have, each pointed out on the map.</summary>
public sealed partial class GameState
{
    private const int SprawlGroups = 3;

    /// <summary>The errands that have somewhere to go now.</summary>
    public IReadOnlyList<Errand> Errands => [.. Enum.GetValues<Errand>().Where(e => ErrandSteps(e).Count > 0)];

    /// <summary>Everything the errand can do now; nothing when it cannot be run.</summary>
    public IReadOnlyList<ErrandStep> ErrandSteps(Errand errand)
    {
        if (Phase != GamePhase.Play || Turn.Stage != GameStage.Turns || Turn.Attempt is not null || IsBusy)
        {
            return [];
        }

        return errand switch
        {
            Errand.Hegemony => HegemonySteps(),
            Errand.Push => PushSteps(),
            Errand.Landing => LandingSteps(),
            Errand.Fleet => FleetSteps(),
            Errand.Sprawl => SprawlSteps(),
            Errand.Deploy => DeploySteps(),
            _ => GallopSteps(),
        };
    }

    /// <summary>
    /// Runs the step. Hegemony takes who goes ashore from the ship; with nothing said all that can do.
    /// </summary>
    public bool RunErrand(Errand errand, ErrandStep step, IReadOnlyDictionary<UnitType, int>? ashore = null)
    {
        if (!ErrandSteps(errand).Contains(step)
            || (errand == Errand.Hegemony && ashore is not null && !CanGoAshore(step, ashore)))
        {
            return false;
        }

        switch (errand)
        {
            case Errand.Hegemony:
                Colonise(step, ashore ?? MostAshore(step));
                break;
            case Errand.Push:
                Shove(step);
                break;
            case Errand.Landing:
                Land(step);
                break;
            case Errand.Fleet:
                SailFleet(step);
                break;
            case Errand.Sprawl:
                Spread(step);
                break;
            case Errand.Deploy:
                SendOut(step);
                break;
            default:
                Charge(step);
                break;
        }

        return true;
    }

    // ----- shared -----

    private bool IsOpenLand(HexCoord field) =>
        Contains(field) && this[field] is { IsField: true, IsLand: true, IsHidden: false };

    // whether that many more units of the kind can come to stand on the field without a fight
    private bool HasRoom(HexCoord field, PlayerColor owner, UnitType type, int count = 1)
    {
        var hex = this[field];
        if (EnemyAt(hex, owner))
        {
            return false;
        }

        if (type == UnitType.Settler)
        {
            return hex.Units.GetValueOrDefault((owner, type)) + count <= SettlerLimit;
        }

        var leader = type == UnitType.Leader || hex.Units.ContainsKey((owner, UnitType.Leader));
        return !type.IsMilitary() || Army(hex, owner) + count <= ArmyCap(owner, leader);
    }

    // units of the current player put on a field by something other than a move: the ground holds them as usual
    private void Arrive(HexCoord field, UnitType type, int count)
    {
        var (hex, player) = (this[field], Turn.Current);
        PutUnits(hex, player, type, count);
        if (hex.Terrain == Terrain.Mountains && Tires(type))
        {
            Turn.Tired.Add(new UnitsAt(field, type, count));
        }

        if (hex.Terrain == Terrain.Forest)
        {
            Turn.Wooded.Add(new UnitsAt(field, type, count));
        }

        if (hex.Terrain == Terrain.Plain)
        {
            Turn.OnPlains.Add(new UnitsAt(field, type, count));
        }
    }

    private IEnumerable<Hex> FieldsWith(UnitType type) =>
        _hexes.Where(h => h.Units.ContainsKey((Turn.Current, type)));

    private List<(UnitType Type, int Count)> CargoOf(HexCoord field) =>
    [
        .. this[field].Units.Where(u => u.Key.Color == Turn.Current && u.Key.Type != UnitType.Ship)
            .OrderBy(u => u.Key.Type)
            .Select(u => (u.Key.Type, u.Value)),
    ];

    // ----- Hegemony: a ship turns into a city on the land next to it -----

    private List<ErrandStep> HegemonySteps() =>
        !Has(Turn.Current, CivPower.Hegemony) || !HasPieceLeft(Turn.Current, CityElement.Settlement)
            ? []
            :
            [
                .. from sea in FieldsWith(UnitType.Ship)
                // a ship Dido is aboard founds on the side
                where !sea.IsLand && CheckAct(extra: FoundsFreely(sea.Coord)) == TurnRefusal.None
                from site in sea.Coord.Neighbours()
                where IsOpenLand(site) && this[site] is { IsBarren: false, Terrain: not Terrain.Wasteland } land
                      && land.CityElements.Count == 0 && land.Wonders.Count == 0 && !EnemyAt(land, Turn.Current)
                select new ErrandStep(sea.Coord, site),
            ];

    /// <summary>The units aboard the ships of the field, of which some may go ashore.</summary>
    public IReadOnlyList<(UnitType Type, int Count)> Aboard(HexCoord sea) => CargoOf(sea);

    /// <summary>Whether so many of each kind can leave the ship for the city: it carried no more, and there is room.</summary>
    public bool FitsAshore(ErrandStep step, IReadOnlyDictionary<UnitType, int> ashore)
    {
        var player = Turn.Current;
        var cargo = CargoOf(step.From).ToDictionary(c => c.Type, c => c.Count);
        var land = this[step.To];
        var army = ashore.Where(u => u.Key.IsMilitary()).Sum(u => u.Value);
        var leader = ashore.GetValueOrDefault(UnitType.Leader) > 0 || land.Units.ContainsKey((player, UnitType.Leader));
        return ashore.All(u => u.Value >= 0 && u.Value <= cargo.GetValueOrDefault(u.Key))
               && ashore.Values.Sum() <= ShipRoom(player)
               && land.Units.GetValueOrDefault((player, UnitType.Settler))
               + ashore.GetValueOrDefault(UnitType.Settler) <= SettlerLimit
               && (army == 0 || Army(land, player) + army <= ArmyCap(player, leader));
    }

    /// <summary>As many as can go ashore, of each kind: what happens when nobody chooses.</summary>
    public IReadOnlyDictionary<UnitType, int> MostAshore(ErrandStep step)
    {
        var ashore = new Dictionary<UnitType, int>();
        foreach (var (type, count) in CargoOf(step.From))
        {
            for (var going = count; going > 0; going--)
            {
                ashore[type] = going;
                if (FitsAshore(step, ashore))
                {
                    break;
                }

                ashore.Remove(type);
            }
        }

        return ashore;
    }

    /// <summary>
    /// How many have to go ashore: those left without a ship when this one is gone, as far as the city takes them.
    /// </summary>
    public int LeastAshore(ErrandStep step)
    {
        var player = Turn.Current;
        var homeless = Cargo(this[step.From], player) - (RoomOnShips(step.From, player) - ShipRoom(player));
        return Math.Clamp(homeless, 0, MostAshore(step).Values.Sum());
    }

    /// <summary>Whether that is a way to empty the ship.</summary>
    public bool CanGoAshore(ErrandStep step, IReadOnlyDictionary<UnitType, int> ashore) =>
        FitsAshore(step, ashore) && ashore.Values.Sum() >= LeastAshore(step);

    /// <summary>Whether there is more than one way, so that the player has to say.</summary>
    public bool AsksWhoGoesAshore(ErrandStep step)
    {
        IEnumerable<Dictionary<UnitType, int>> ways = [[]];
        foreach (var (type, count) in CargoOf(step.From))
        {
            ways = ways.SelectMany(way => Enumerable.Range(0, count + 1)
                .Select(going => new Dictionary<UnitType, int>(way) { [type] = going }));
        }

        return ways.Where(way => CanGoAshore(step, way)).Skip(1).Any();
    }

    private void Colonise(ErrandStep step, IReadOnlyDictionary<UnitType, int> ashore)
    {
        var player = Turn.Current;
        var number = NextCityNumber(player);
        LogText text = new(LogCode.HegemonyCity, NameOf(player, number));
        var aside = FoundsFreely(step.From);
        LogText? Found()
        {
            var (sea, land) = (this[step.From], this[step.To]);
            TakeUnits(sea, player, UnitType.Ship, 1);
            land.Found(player, number);
            Founded(player, step.To);

            // those who leave that ship do not move on; the rest needs a ship
            foreach (var (type, count) in ashore.Where(u => u.Value > 0))
            {
                MoveUnits(sea, land, player, type, count);
                Turn.Tired.Add(new UnitsAt(step.To, type, count));
            }

            var room = RoomOnShips(step.From, player);
            foreach (var (type, count) in CargoOf(step.From))
            {
                var lost = Math.Min(count, Math.Max(0, Cargo(sea, player) - room));
                TakeUnits(sea, player, type, lost);
                if (type == UnitType.Leader && lost > 0)
                {
                    MournLeader(player);
                }
            }

            return null;
        }

        if (aside)
        {
            ActFree(text, () => Found());
        }
        else
        {
            Act(text, Found);
        }
    }

    // ----- Marqzen: an enemy unit next to him is pushed a field on -----

    private List<ErrandStep> PushSteps()
    {
        var player = Turn.Current;
        if (LeaderOnMap(player) != Leader.Marqzen || FindLeader(player) is not { } leader
            || Turn.Used.Contains(TurnPerk.Push) || CheckAct() != TurnRefusal.None)
        {
            return [];
        }

        var near = leader.Neighbours().ToHashSet();
        return
        [
            .. from at in near
            where IsOpenLand(at)
            from unit in this[at].Units.Keys
            where unit.Color != player && unit.Type != UnitType.Ship
            from to in at.Neighbours()
            where to != leader && !near.Contains(to) && IsOpenLand(to) && HasRoom(to, unit.Color, unit.Type)
            select new ErrandStep(at, to, unit.Type),
            // out of a city of an IBO too: the unit moves to another city of its own
            .. from at in near
            where Contains(at) && this[at].CityOwner is { } owner && IsIbo(owner)
            from unit in this[at].Units.Keys
            where unit.Color == this[at].CityOwner && unit.Type.IsMilitary()
            let shelter = IboShelter(unit.Color, at, unit.Type)
            where shelter is not null
            select new ErrandStep(at, shelter.Value, unit.Type),
        ];
    }

    private void Shove(ErrandStep step)
    {
        var type = step.Unit!.Value;
        var owner = this[step.From].Units.Keys.First(u => u.Color != Turn.Current && u.Type == type).Color;
        Act(new(LogCode.Marqzen, type, owner), () =>
        {
            Mark(TurnPerk.Push);
            MoveUnits(this[step.From], this[step.To], owner, type, 1);
            return null;
        });
    }

    // ----- Eric: from the ships of his field on to the land next to it -----

    private List<ErrandStep> LandingSteps()
    {
        var player = Turn.Current;
        if (LeaderOnMap(player) != Leader.Eric || FindLeader(player) is not { } sea || this[sea].IsLand
            || CheckAct(extra: true) != TurnRefusal.None)
        {
            return [];
        }

        var cargo = CargoOf(sea);
        var settlers = cargo.Where(c => c.Type == UnitType.Settler).Sum(c => c.Count);
        var army = cargo.Where(c => c.Type.IsMilitary()).Sum(c => c.Count);
        return
        [
            .. sea.Neighbours()
                .Where(to => IsOpenLand(to) && HasRoom(to, player, UnitType.Settler, settlers)
                             && HasRoom(to, player, UnitType.Leader, army))
                .Select(to => new ErrandStep(sea, to)),
        ];
    }

    private void Land(ErrandStep step) =>
        ActFree(new(LogCode.EricLands), () =>
        {
            foreach (var (type, count) in CargoOf(step.From))
            {
                Forget(step.From, type, count);
                TakeUnits(this[step.From], Turn.Current, type, count);
                Arrive(step.To, type, count);
            }
        });

    // ----- Hanno: his fleet sails once a turn on the side -----

    private List<ErrandStep> FleetSteps()
    {
        var player = Turn.Current;
        if (LeaderOnMap(player) != Leader.Hanno || FindLeader(player) is not { } sea || this[sea].IsLand
            || Turn.Used.Contains(TurnPerk.Fleet) || CheckAct(extra: true) != TurnRefusal.None)
        {
            return [];
        }

        // all the ships of the field go, and none of them may have moved
        var ships = this[sea].Units.GetValueOrDefault((player, UnitType.Ship));
        if (ships == 0 || Movable(sea, UnitType.Ship) < ships || Turn.Voyaged.Contains(sea))
        {
            return [];
        }

        var carried = Cargo(this[sea], player);
        return
        [
            .. SeaRoutes(sea).Keys
                .Where(to => to != sea
                             && Cargo(this[to], player) + carried
                             <= RoomOnShips(to, player) + ShipRoom(player) * ships
                             && (!EnemyAt(this[to], player) || CheckToll(to) == TurnRefusal.None))
                .Select(to => new ErrandStep(sea, to)),
        ];
    }

    private void SailFleet(ErrandStep step)
    {
        var player = Turn.Current;
        var attack = EnemyAt(this[step.To], player);
        var partner = attack ? PactPartner(this[step.To], player) : null;
        ActFree(new(LogCode.HannoSails), () =>
        {
            Mark(TurnPerk.Fleet);
            var units = this[step.From].Units.Where(u => u.Key.Color == player)
                .Select(u => (u.Key.Type, Count: u.Value))
                .ToList();
            foreach (var (type, count) in units)
            {
                Forget(step.From, type, count);
                MoveUnits(this[step.From], this[step.To], player, type, count);
                Turn.Tired.Add(new UnitsAt(step.To, type, count));
            }

            if (attack)
            {
                PayToll(step.To, partner);
                Engage(step.To, step.From);
            }
        });
    }

    // ----- Sprawl: after settlers are recruited, those in cities may step out -----

    private bool AlreadySpread(HexCoord from, HexCoord to) => Turn.Sprawled.Any(s => s.From == from && s.To == to);

    private List<ErrandStep> SprawlSteps()
    {
        var player = Turn.Current;
        if (!Turn.Sprawling)
        {
            return [];
        }

        var room = ShipRoom(player);
        List<ErrandStep> steps =
        [
            .. from city in CityHexes(player)
            where city.Units.GetValueOrDefault((player, UnitType.Settler))
                  > CountAt(Turn.Strayed, city.Coord, UnitType.Settler)
            from to in city.Coord.Neighbours()
            where Contains(to) && this[to] is { IsField: true, IsHidden: false } hex
                  && (hex.IsLand
                      ? HasRoom(to, player, UnitType.Settler)
                      : !EnemyAt(hex, player) && Cargo(hex, player) < room * Hulls(hex, player))
                  // three groups, each from a field to a field
                  && (AlreadySpread(city.Coord, to) || Turn.Sprawled.Count < SprawlGroups)
            select new ErrandStep(city.Coord, to),
        ];
        if (!Uses(player, Advance.Roads))
        {
            return steps;
        }

        // by road, two fields from a city, as in any other move; a group pays once, however many go together
        var settler = new Dictionary<UnitType, int> { [UnitType.Settler] = 1 };
        var affords = CanPay(player, RoadsPrice);
        steps.AddRange(
            from city in CityHexes(player)
            where city.Units.GetValueOrDefault((player, UnitType.Settler))
                  > CountAt(Turn.Strayed, city.Coord, UnitType.Settler)
            from to in city.Coord.Neighbours().SelectMany(mid => mid.Neighbours()).Distinct()
            where to != city.Coord && !city.Coord.Neighbours().Contains(to) && IsOpenLand(to)
                  && HasRoom(to, player, UnitType.Settler)
                  && RoadStep(city.Coord, to, settler) is not null
                  && (AlreadySpread(city.Coord, to) || (affords && Turn.Sprawled.Count < SprawlGroups))
            select new ErrandStep(city.Coord, to));
        return steps;
    }

    private void Spread(ErrandStep step) =>
        Aside(new(LogCode.SprawlSettler), () =>
        {
            Forget(step.From, UnitType.Settler, 1);
            TakeUnits(this[step.From], Turn.Current, UnitType.Settler, 1);
            if (step.From.Neighbours().Contains(step.To))
            {
                Arrive(step.To, UnitType.Settler, 1);
            }
            else
            {
                // by road: paid for by the group, and the ground does not hold anybody
                if (!AlreadySpread(step.From, step.To))
                {
                    Pay(Turn.Current, RoadsPrice);
                }

                PutUnits(this[step.To], Turn.Current, UnitType.Settler, 1);
            }

            Turn.Strayed.Add(new UnitsAt(step.To, UnitType.Settler, 1));
            if (!AlreadySpread(step.From, step.To))
            {
                Turn.Sprawled.Add(new Trek(step.From, step.To));
            }
        });

    // ----- Mounted archers: each of the new cavalry may move once, and nothing else -----

    private List<ErrandStep> GallopSteps()
    {
        var player = Turn.Current;
        return
        [
            .. from levy in Turn.Galloping
            where levy.Count > 0 && this[levy.Field].Units.GetValueOrDefault((player, levy.Type)) > 0
            from to in levy.Field.Neighbours()
            where IsOpenLand(to) && (HasRoom(to, player, levy.Type) || CanCharge(to))
            select new ErrandStep(levy.Field, to, levy.Type),
        ];
    }

    // on to an enemy, as far as a move could
    private bool CanCharge(HexCoord to)
    {
        var (hex, player) = (this[to], Turn.Current);
        return EnemyAt(hex, player) && Uses(player, Advance.Tactics) && CheckToll(to) == TurnRefusal.None;
    }

    private void Charge(ErrandStep step)
    {
        var (player, type) = (Turn.Current, step.Unit!.Value);
        var attack = EnemyAt(this[step.To], player);
        var partner = attack ? PactPartner(this[step.To], player) : null;
        Aside(new(LogCode.HorseArchers, type), () =>
        {
            var levy = Turn.Galloping.First(u => u.Field == step.From && u.Type == type);
            Turn.Galloping.Remove(levy);
            if (levy.Count > 1)
            {
                Turn.Galloping.Add(levy with { Count = levy.Count - 1 });
            }

            Forget(step.From, type, 1);
            TakeUnits(this[step.From], player, type, 1);
            if (!attack)
            {
                Arrive(step.To, type, 1);
                // unless the mountain holds it already
                if (this[step.To].Terrain != Terrain.Mountains || !Tires(type))
                {
                    Turn.Moved.Add(new UnitsAt(step.To, type, 1));
                }
                return;
            }

            PayToll(step.To, partner);
            PutUnits(this[step.To], player, type, 1);
            Engage(step.To, step.From);
        });
    }

    // ----- Vercingetorix: what was recruited in his city is sent out around it -----

    /// <summary>A city its recruits have taken over the army limit: the excess has to be sent out first.</summary>
    public HexCoord? CrowdedCity => Turn.Deploying
        .Select(levy => levy.Field)
        .Where(city => Army(this[city], Turn.Current)
                       > ArmyCap(Turn.Current, this[city].Units.ContainsKey((Turn.Current, UnitType.Leader))))
        .Select(city => (HexCoord?)city)
        .FirstOrDefault();

    // how many more army units the open fields around the city can take
    private int RoomAround(HexCoord city) =>
        city.Neighbours()
            .Where(field => IsOpenLand(field) && !EnemyAt(this[field], Turn.Current))
            .Sum(field => Math.Max(0, ArmyCap(Turn.Current,
                this[field].Units.ContainsKey((Turn.Current, UnitType.Leader))) - Army(this[field], Turn.Current)));

    private List<ErrandStep> DeploySteps()
    {
        var player = Turn.Current;
        return
        [
            .. from levy in Turn.Deploying
            where levy.Count > 0 && this[levy.Field].Units.GetValueOrDefault((player, levy.Type)) > 0
            from to in levy.Field.Neighbours()
            where IsOpenLand(to) && HasRoom(to, player, levy.Type)
            select new ErrandStep(levy.Field, to, levy.Type),
        ];
    }

    private void SendOut(ErrandStep step)
    {
        var type = step.Unit!.Value;
        Aside(new(LogCode.Vercingetorix, type), () =>
        {
            MoveUnits(this[step.From], this[step.To], Turn.Current, type, 1);
            Drop(Turn.Deploying, step.From, type, 1);
        });
    }

}
