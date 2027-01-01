namespace CoC.Game;

/// <summary>
/// What an event card brings: barbarians that settle and march, and pirates. The card stays on the table; whoever
/// drew it says here which of these it calls for, and then what the rules leave to them.
/// </summary>
public sealed partial class GameState
{
    // barbarians settle, march and grow within this many fields of land of the cities of whoever drew the card
    private const int BarbarianReach = 2;

    private const int PiratesPerRaid = 2;

    // no barbarians this near to Sulla set out unless his player lets them
    private const int SullaReach = 2;

    public Raid? Raid => Turn.Raid;

    /// <summary>A battle, a raid or an event is waiting for somebody: nothing else can be done.</summary>
    public bool IsBusy => Unfinished is not null;

    /// <summary>The player whose tribal allies may keep armies at home while the barbarians of an event march.</summary>
    public PlayerColor? BarbarianAlly =>
        Turn.Raid is { Step: RaidStep.March, Hired: false }
            ? Players.Where(player => Has(player, CivPower.TribalAllies)).Select(player => (PlayerColor?)player)
                .FirstOrDefault()
            : null;

    /// <summary>The armies that can still be kept from marching, for a food each.</summary>
    public IReadOnlyList<HexCoord> HoldableArmies() =>
        BarbarianAlly is { } ally && CanPay(ally, Price.Resources(food: 1))
            ? MarchingArmies()
            : [];

    public bool HoldArmy(HexCoord field)
    {
        if (IsFighting || !HoldableArmies().Contains(field) || BarbarianAlly is not { } ally)
        {
            return false;
        }

        Keep(() =>
        {
            var stock = StockOf(ally);
            Pay(ally, Price.Resources(food: 1));
            Turn.Raid!.Fields.Remove(field);
            Write(ally, null, new(LogCode.ArmyStays, PlaceTag(field)), Changes(ally, stock));
            MoveOnRaid();
        });
        return true;
    }

    public bool CanStartRaid =>
        Phase == GamePhase.Play && Turn.EventDue is not null && Turn.Attempt is null && !IsBusy;

    /// <summary>
    /// Whether the table may carry out what a sign calls for: the one in the corner of the card on the table, once, and
    /// any of them where no card is known to lie there. Nothing by hand for an IBO.
    /// </summary>
    public bool CanRaid(EventSign sign) =>
        CanStartRaid && !IsIbo(Turn.EventDue!.Value)
        && (DrawnEvent is { } card ? card.Icon == sign && !SignSeenTo(card) : !AwaitsEventChoice);

    public bool BarbariansArrive() => CanRaid(EventSign.Barbarians) && StartRaid(new(LogCode.RaidArrival),
        player => new Raid { Player = player, Step = RaidStep.Settle });

    /// <summary>With no army of theirs near enough to march, the barbarians only settle.</summary>
    public bool BarbariansMove() => CanRaid(EventSign.March) && StartRaid(new(LogCode.RaidMarch), MarchRaid);

    // the armies within reach of the player's cities march; with none, the barbarians only settle
    private Raid MarchRaid(PlayerColor player)
    {
        var near = LandDistances(Cities(player));
        List<HexCoord> armies =
        [
            .. _hexes.Where(h => BarbarianArmy(h) > 0 && near.GetValueOrDefault(h.Coord, int.MaxValue) <= BarbarianReach)
                .Select(h => h.Coord),
        ];
        return armies.Count > 0
            ? new Raid { Player = player, Step = RaidStep.March, Fields = armies }
            : new Raid { Player = player, Step = RaidStep.Settle, SettleOnly = true };
    }

    public bool PiratesArrive() => CanRaid(EventSign.Pirates) && StartRaid(new(LogCode.PirateArrival),
        player => new Raid { Player = player, Step = RaidStep.Recall, Count = PiratesPerRaid });

    // ----- the barren land of a card's corner -----

    public bool LandTurnsBarren() => CanRaid(EventSign.Barren) && StartRaid(new(LogCode.BarrenLand),
        player => new Raid { Player = player, Step = RaidStep.Barren });

    /// <summary>Empty explored land that is no wasteland, next to a city of whoever drew the card.</summary>
    public IReadOnlyList<HexCoord> BarrenSites() =>
        Turn.Raid is { Step: RaidStep.Barren } raid ? BarrenSitesFor(raid.Player) : [];

    private IReadOnlyList<HexCoord> BarrenSitesFor(PlayerColor player)
    {
        var mine = Cities(player).ToHashSet();
        return
        [
            .. _hexes
                .Where(h => h is { IsLand: true, IsHidden: false, IsBarren: false, Terrain: not Terrain.Wasteland }
                            && h.CityElements.Count == 0 && h.Wonders.Count == 0 && h.Units.Count == 0
                            && h.Coord.Neighbours().Any(mine.Contains))
                .Select(h => h.Coord),
        ];
    }

    public bool LayWaste(HexCoord site)
    {
        if (!BarrenSites().Contains(site))
        {
            return false;
        }

        var raid = Turn.Raid!;
        Keep(() =>
        {
            var hex = this[site];
            hex.IsBarren = true;
            hex.Version++;
            Write(raid.Player, null, new(LogCode.BarrenAt, PlaceTag(site)), []);
            Turn.Raid = null;
        });
        return true;
    }

    private bool StartRaid(LogText what, Func<PlayerColor, Raid> raid)
    {
        if (!CanStartRaid)
        {
            return false;
        }

        var player = Turn.EventDue!.Value;
        Keep(() =>
        {
            EndMoving();
            Write(player, null, what, []);
            Turn.Raided = true;
            Turn.Raid = raid(player);
            MoveOnRaid();
        });
        return true;
    }

    // ----- settling and growing -----

    /// <summary>
    /// Empty explored land, no wasteland, two fields from a city of whoever drew the card and no nearer to another
    /// of them; next to one only where there is no such field. Never next to a city of another player.
    /// </summary>
    public IReadOnlyList<HexCoord> BarbarianSites() =>
        Turn.Raid is { Step: RaidStep.Settle } raid ? SitesFor(raid.Player) : [];

    private IReadOnlyList<HexCoord> SitesFor(PlayerColor player)
    {
        if (!HasPieceLeft(PlayerColor.Barbarians, CityElement.Settlement))
        {
            return [];
        }

        var near = LandDistances(Cities(player));
        var others = Players.Where(p => p != player).SelectMany(Cities).ToHashSet();
        var free = _hexes
            .Where(h => h is { IsLand: true, IsHidden: false, IsBarren: false, Terrain: not Terrain.Wasteland }
                        && h.CityElements.Count == 0 && h.Wonders.Count == 0 && h.Units.Count == 0
                        && !h.Coord.Neighbours().Any(others.Contains))
            .Select(h => h.Coord)
            .ToList();
        var far = free.Where(c => near.GetValueOrDefault(c) == BarbarianReach).ToList();
        return far.Count > 0 ? far : [.. free.Where(c => near.GetValueOrDefault(c) == 1)];
    }

    public bool BarbariansSettle(HexCoord site)
    {
        if (!BarbarianSites().Contains(site))
        {
            return false;
        }

        var raid = Turn.Raid!;
        Keep(() =>
        {
            Settle(raid, site);
            MoveOnRaid();
        });
        return true;
    }

    private void Settle(Raid raid, HexCoord site)
    {
        var hex = this[site];
        hex.Found(PlayerColor.Barbarians, 0);
        if (HasPieceLeft(PlayerColor.Barbarians, UnitType.Infantry))
        {
            PutUnits(hex, PlayerColor.Barbarians, UnitType.Infantry, 1);
        }

        NumberCities();
        Write(PlayerColor.Barbarians, null, new(LogCode.BarbariansSettle), []);
        // settling alone brings no more than the settlement, against an IBO too
        if (!raid.SettleOnly && IsIbo(raid.Player))
        {
            IboReinforces(raid.Player);
        }

        Turn.Raid = raid.SettleOnly || IsIbo(raid.Player)
            ? null
            : Reinforcements(raid.Player, Cities(PlayerColor.Barbarians), 1);
    }

    private static Raid Reinforcements(PlayerColor player, IReadOnlyList<HexCoord> cities, int count) =>
        new() { Player = player, Step = RaidStep.Reinforce, Fields = [.. cities], Count = count };

    /// <summary>The units a city of the barbarians can be given: more than infantry only next to some.</summary>
    public IReadOnlyList<UnitType> BarbarianRecruits(HexCoord city)
    {
        var hex = this[city];
        if (hex.CityOwner is not { } owner || owner != PlayerColor.Barbarians
            || hex.ArmySize >= ArmyLimit)
        {
            return [];
        }

        UnitType[] offered = hex.Units.ContainsKey((PlayerColor.Barbarians, UnitType.Infantry))
            ? [UnitType.Infantry, UnitType.Cavalry, UnitType.Elephant]
            : [UnitType.Infantry];
        return [.. offered.Where(type => HasPieceLeft(PlayerColor.Barbarians, type))];
    }

    public bool Reinforce(HexCoord city, UnitType type)
    {
        if (Turn.Raid is not { Step: RaidStep.Reinforce } raid || IsFighting || !raid.Fields.Contains(city)
            || !BarbarianRecruits(city).Contains(type))
        {
            return false;
        }

        Keep(() =>
        {
            Grow(raid, city, type);
            MoveOnRaid();
        });
        return true;
    }

    private void Grow(Raid raid, HexCoord city, UnitType type)
    {
        PutUnits(this[city], PlayerColor.Barbarians, type, 1);
        Write(PlayerColor.Barbarians, null, new(LogCode.BarbariansGrow, type), []);
        raid.Fields.Remove(city);
        raid.Count--;
    }

    // ----- marching -----

    /// <summary>The barbarian armies that can march now.</summary>
    public IReadOnlyList<HexCoord> MarchingArmies() =>
        Turn.Raid is { Step: RaidStep.March } raid && !IsFighting
            ? [.. raid.Fields.Where(from => MarchTargets(from).Count > 0)]
            : [];

    /// <summary>The fields one step nearer, by land, to the nearest city of whoever drew the card.</summary>
    public IReadOnlyList<HexCoord> MarchTargets(HexCoord from) =>
        Turn.Raid is { Step: RaidStep.March } raid && !IsFighting && SullaDue is null && raid.Fields.Contains(from)
            ? raid.Hired
                ? CanPayHire(raid.Player) ? HiredTargets(raid, from) : []
                : Targets(raid, from, LandDistances(Cities(raid.Player)))
            : [];

    // where an army can go: hired or steered it takes any field next door, else a step towards the drawer's cities
    private List<HexCoord> Targets(Raid raid, HexCoord from, Dictionary<HexCoord, int> near) =>
        raid.Hired || raid.Steered ? HiredTargets(raid, from) : Marches(raid, from, near);

    // ----- Sulla -----

    private PlayerColor? SullaPlayer =>
        Players.Cast<PlayerColor?>().FirstOrDefault(player => LeaderOnMap(player!.Value) == Leader.Sulla);

    // the armies ready to march that stand near him
    private List<HexCoord> HeldBySulla(Raid raid)
    {
        if (SullaPlayer is not { } player || FindLeader(player) is not { } sulla)
        {
            return [];
        }

        var near = LandDistances(Cities(raid.Player));
        return
        [
            .. raid.Fields.Where(from => Steps(sulla, from) <= SullaReach
                                         && Targets(raid, from, near).Count > 0),
        ];
    }

    /// <summary>Whose Sulla holds the march until his player says whether the armies near him may go.</summary>
    public PlayerColor? SullaDue =>
        Turn.Raid is { Step: RaidStep.March, SullaAsked: false } raid && !IsFighting && HeldBySulla(raid).Count > 0
            ? SullaPlayer
            : null;

    public bool AnswerSulla(bool letThemGo)
    {
        if (SullaDue is not { } player)
        {
            return false;
        }

        var raid = Turn.Raid!;
        Keep(() =>
        {
            if (!letThemGo)
            {
                var held = HeldBySulla(raid);
                raid.Fields.RemoveAll(held.Contains);
            }

            raid.SullaAsked = true;
            Write(player, null, new(letThemGo ? LogCode.SullaLets : LogCode.SullaHolds), []);
            MoveOnRaid();
        });
        return true;
    }

    private List<HexCoord> Marches(Raid raid, HexCoord from, Dictionary<HexCoord, int> near)
    {
        if (!near.TryGetValue(from, out var far) || far == 0)
        {
            return [];
        }

        var army = BarbarianArmy(this[from]);
        return
        [
            .. from.Neighbours().Where(to =>
                near.TryGetValue(to, out var there) && there == far - 1
                && BarbarianArmy(this[to]) + army <= ArmyLimit
                // an army there that has yet to march goes first, or the two would go on as one
                && !(raid.Fields.Contains(to) && Marches(raid, to, near).Count > 0)),
        ];
    }

    /// <summary>Whether barbarians marching to the field would meet a player's units or city.</summary>
    public bool IsBarbarianTarget(HexCoord to) => Contains(to) && EnemyAt(this[to], PlayerColor.Barbarians);

    /// <summary>
    /// An army marches; where it meets a player's units or city, there is a battle at once. A hired one is paid for,
    /// with what is said or else with the first thing there is.
    /// </summary>
    public bool March(HexCoord from, HexCoord to, Resource? pay = null)
    {
        if (!MarchTargets(from).Contains(to)
            || (Turn.Raid is { Hired: true } hired && pay is { } said
                                                   && (!HireGoods.Contains(said) || Spendable(hired.Player, said) == 0)))
        {
            return false;
        }

        var raid = Turn.Raid!;
        Keep(() =>
        {
            var army = this[from].Units
                .Where(u => u.Key.Color == PlayerColor.Barbarians && u.Key.Type.IsMilitary())
                .Select(u => (u.Key.Type,
                    Count: u.Value - raid.Arrived.Where(a => a.Field == from && a.Type == u.Key.Type).Sum(a => a.Count)))
                .Where(u => u.Count > 0)
                .ToList();
            raid.Arrived.RemoveAll(unit => unit.Field == from);
            // sent freely, an army can come to one yet to march, which then goes without it
            if ((raid.Hired || raid.Steered) && raid.Fields.Contains(to))
            {
                raid.Arrived.AddRange(army.Select(unit => new Marched(to, unit.Type, unit.Count)));
            }

            var attack = EnemyAt(this[to], PlayerColor.Barbarians);
            foreach (var (type, count) in army)
            {
                MoveUnits(this[from], this[to], PlayerColor.Barbarians, type, count);
            }

            raid.Fields.Remove(from);
            var stock = StockOf(raid.Player);
            if (raid.Hired)
            {
                var with = pay ?? HireGoods.First(resource => Spendable(raid.Player, resource) > 0);
                Spend(raid.Player, with);
                if (this[from].CityOwner == PlayerColor.Barbarians && !raid.Left.Contains(from))
                {
                    raid.Left.Add(from);
                }
            }

            LogText said = new(LogCode.BarbariansMarch,
                LogText.List(LogCode.Commas, army.Select(a => Some(a.Count, a.Type))));
            Write(raid.Hired ? raid.Player : PlayerColor.Barbarians, null,
                raid.Hired ? new(LogCode.Mercenaries, said) : said,
                raid.Hired ? Changes(raid.Player, stock) : []);
            if (attack)
            {
                Engage(to, null, PlayerColor.Barbarians, from);
            }

            MoveOnRaid();
        });
        return true;
    }

    // what the barbarians take becomes theirs by its settlement only: the buildings keep their colors
    private void Overrun(HexCoord field)
    {
        var hex = this[field];
        if (hex.CityOwner is not { } owner || owner == PlayerColor.Barbarians)
        {
            return;
        }

        var name = StoredCityName(field);
        var mood = hex.Mood;
        LogText told;
        if (!HasPieceLeft(PlayerColor.Barbarians, CityElement.Settlement))
        {
            Perish(hex.Wonders);
            hex.Raze();
            told = new(LogCode.BarbariansDestroy, name, owner);
        }
        else
        {
            hex.MutableCityElements[CityElement.Settlement] = PlayerColor.Barbarians;
            // its wonders are set aside until a player takes the city: nobody has their power
            HandWonders(hex, PlayerColor.Barbarians);
            hex.Mood = Mood.Angry;
            told = new(LogCode.BarbariansTake, name, owner);
        }

        hex.Version++;
        Write(PlayerColor.Barbarians, null, told, []);
        if (IsIbo(owner))
        {
            LoseCity(owner, field, mood);
            return;
        }

        Turn.Aftermath.Add(new Aftermath(AftermathKind.Refugee, owner));
        Avenge(owner);
    }

    // ----- pirates -----

    public IReadOnlyList<HexCoord> PirateFields() =>
        [.. _hexes.Where(h => HasPirates(h.Coord)).Select(h => h.Coord)];

    /// <summary>Takes a pirate ship off the map, when there are not enough left to place.</summary>
    public bool RecallPirates(HexCoord sea)
    {
        if (Turn.Raid is not { Step: RaidStep.Recall } || !Contains(sea) || !HasPirates(sea))
        {
            return false;
        }

        Keep(() =>
        {
            TakeUnits(this[sea], PlayerColor.Barbarians, UnitType.Ship, 1);
            MoveOnRaid();
        });
        return true;
    }

    /// <summary>
    /// Where the next pirate ship may go: explored sea without a player's ship, the first one next to a city of
    /// whoever drew the card where that can be.
    /// </summary>
    public IReadOnlyList<HexCoord> PirateSeas() =>
        Turn.Raid is { Step: RaidStep.Sail } raid ? SeasFor(raid) : [];

    private IReadOnlyList<HexCoord> SeasFor(Raid raid)
    {
        var free = _hexes
            .Where(h => h is { Terrain: Terrain.Water, IsHidden: false }
                        && h.Units.Keys.All(u => u.Color == PlayerColor.Barbarians))
            .Select(h => h.Coord)
            .ToList();
        if (raid.Count < PiratesPerRaid)
        {
            return free;
        }

        var cities = Cities(raid.Player);
        var close = free.Where(sea => sea.Neighbours().Any(cities.Contains)).ToList();
        return close.Count > 0 ? close : free;
    }

    public bool PlacePirates(HexCoord sea)
    {
        if (!PirateSeas().Contains(sea))
        {
            return false;
        }

        var raid = Turn.Raid!;
        Keep(() =>
        {
            PutUnits(this[sea], PlayerColor.Barbarians, UnitType.Ship, 1);
            raid.Count--;
            Write(PlayerColor.Barbarians, null, new(LogCode.PirateSails), []);
            MoveOnRaid();
        });
        return true;
    }

    // ----- what the pirates take -----

    /// <summary>Who has to give the pirates something now.</summary>
    public PlayerColor? TributeDue =>
        Turn.Raid is { Step: RaidStep.Tribute, Payers: [var first, ..] } ? first : null;

    /// <summary>What can be given: one resource, mood token or culture token.</summary>
    public IReadOnlyList<Resource> TributeGoods() =>
        TributeDue is { } player ? GoodsOf(player) : [];

    /// <summary>With nothing to give, a city next to pirates loses mood instead.</summary>
    public IReadOnlyList<HexCoord> TributeCities() =>
        TributeDue is { } player && GoodsOf(player).Count == 0 ? CalmableCities(player) : [];

    private List<Resource> GoodsOf(PlayerColor player) =>
        [.. Enum.GetValues<Resource>().Where(resource => resource != Resource.Captive && Amount(player, resource) > 0)];

    private List<HexCoord> CitiesByPirates(PlayerColor player) =>
    [
        .. Cities(player).Where(city => city.Neighbours().Any(next => Contains(next) && HasPirates(next))),
    ];

    private List<HexCoord> CalmableCities(PlayerColor player) =>
        [.. CitiesByPirates(player).Where(city => this[city].Mood != Mood.Angry)];

    public bool PayTribute(Resource resource)
    {
        if (!TributeGoods().Contains(resource))
        {
            return false;
        }

        var player = TributeDue!.Value;
        Keep(() =>
        {
            var stock = StockOf(player);
            _stock[(player, resource)] = Amount(player, resource) - 1;
            Write(player, null, new(LogCode.PaysTribute), Changes(player, stock));
            Turn.Raid!.Payers.RemoveAt(0);
            MoveOnRaid();
        });
        return true;
    }

    public bool PayTributeInMood(HexCoord city)
    {
        if (!TributeCities().Contains(city))
        {
            return false;
        }

        var player = TributeDue!.Value;
        Keep(() =>
        {
            var hex = this[city];
            hex.Mood = hex.Mood == Mood.Happy ? Mood.None : Mood.Angry;
            hex.Version++;
            Write(player, null, new(LogCode.PiratesAnger, StoredCityName(city)), []);
            Turn.Raid!.Payers.RemoveAt(0);
            MoveOnRaid();
        });
        return true;
    }

    // ----- going on -----

    // passes over what there is nothing to choose about, and ends the raid when nothing is left of it
    private void MoveOnRaid()
    {
        while (Turn.Raid is { } raid && !IsFighting)
        {
            if (Phase != GamePhase.Play || !Players.Contains(raid.Player))
            {
                Turn.Raid = null;
                return;
            }

            var waits = raid.Step switch
            {
                RaidStep.Barren => AwaitsBarren(raid),
                RaidStep.Settle => AwaitsSettlement(raid),
                RaidStep.March => raid.Hired ? AwaitsHired(raid) : AwaitsMarch(raid),
                RaidStep.Reinforce => AwaitsReinforcement(raid),
                RaidStep.Recall => AwaitsRecall(raid),
                RaidStep.Sail => AwaitsSailing(raid),
                RaidStep.Tribute => AwaitsTribute(raid),
                _ => Over(),
            };
            if (waits)
            {
                return;
            }
        }
    }

    // Each step below either waits for a player, and says so, or moves the raid on.

    private bool Over()
    {
        Turn.Raid = null;
        return false;
    }

    private bool AwaitsBarren(Raid raid)
    {
        if (BarrenSitesFor(raid.Player).Count > 0)
        {
            return true;
        }

        Write(raid.Player, null, new(LogCode.NoBarrenSite), []);
        return Over();
    }

    private bool AwaitsSettlement(Raid raid)
    {
        var sites = SitesFor(raid.Player);
        // with one field to take there is nothing to choose
        if (sites.Count == 1)
        {
            Settle(raid, sites[0]);
            return false;
        }

        if (sites.Count > 1)
        {
            return true;
        }

        Write(PlayerColor.Barbarians, null, new(LogCode.NoSettlementSite), []);
        Turn.Raid = raid.SettleOnly ? null : Reinforcements(raid.Player, Cities(PlayerColor.Barbarians), 1);
        return false;
    }

    private bool AwaitsHired(Raid raid)
    {
        if (CanPayHire(raid.Player) && raid.Fields.Any(from => HiredTargets(raid, from).Count > 0))
        {
            return true;
        }

        Dismiss(raid);
        return false;
    }

    // with nowhere left to march, the cities within reach of the player's get what they would have been given
    private bool AwaitsMarch(Raid raid)
    {
        var near = LandDistances(Cities(raid.Player));
        if (raid.Fields.Any(from => Targets(raid, from, near).Count > 0)
            || (MaySteer(raid) && raid.Fields.Any(from => HiredTargets(raid, from).Count > 0)))
        {
            return true;
        }

        List<HexCoord> close =
        [
            .. Cities(PlayerColor.Barbarians)
                .Where(c => near.GetValueOrDefault(c, int.MaxValue) <= BarbarianReach),
        ];
        Turn.Raid = Reinforcements(raid.Player, close, close.Count);
        // against an IBO every one of them gets an infantry, with nothing to choose
        if (IsIbo(raid.Player))
        {
            foreach (var city in close.Where(c => BarbarianRecruits(c).Contains(UnitType.Infantry)))
            {
                Grow(Turn.Raid, city, UnitType.Infantry);
            }

            Turn.Raid = null;
        }

        return false;
    }

    // after the barbarians have settled against an IBO: a unit where it is nearest the players and farthest from it
    private void IboReinforces(PlayerColor color)
    {
        var mine = Cities(color);
        var theirs = Humans.SelectMany(Cities).ToList();
        var city = Cities(PlayerColor.Barbarians).Where(c => BarbarianRecruits(c).Count > 0)
            .OrderBy(c => theirs.Count == 0 ? 0 : theirs.Min(t => Steps(c, t)))
            .ThenByDescending(c => mine.Count == 0 ? 0 : mine.Min(m => Steps(c, m)))
            .Cast<HexCoord?>()
            .FirstOrDefault();
        if (city is not { } at)
        {
            return;
        }

        var offered = BarbarianRecruits(at);
        var face = CombatDie.Faces[IboDice.Next(0, CombatDie.Faces.Count)].Icon;
        var type = offered.Contains(face) ? face : offered[0];
        PutUnits(this[at], PlayerColor.Barbarians, type, 1);
        Write(PlayerColor.Barbarians, null, new(LogCode.BarbariansGrow, type), [],
            note: new(LogCode.IboBarbariansGrowNote));
    }

    private bool AwaitsReinforcement(Raid raid)
    {
        raid.Fields.RemoveAll(city => !Contains(city) || BarbarianRecruits(city).Count == 0);
        if (raid.Count <= 0 || raid.Fields.Count == 0)
        {
            return Over();
        }

        // where every city gets one and there is nothing to choose, it just arrives
        var plain = raid.Fields.FindIndex(city => BarbarianRecruits(city).Count == 1);
        if (plain < 0 || raid.Fields.Count > raid.Count)
        {
            return true;
        }

        Grow(raid, raid.Fields[plain], BarbarianRecruits(raid.Fields[plain])[0]);
        return false;
    }

    // pirate ships have to be taken off the sea first, when there are not enough left in the box
    private bool AwaitsRecall(Raid raid)
    {
        var left = LimitedPieces
            ? Box.Count(PlayerColor.Barbarians, UnitType.Ship)
              - _hexes.Sum(h => h.Units.GetValueOrDefault((PlayerColor.Barbarians, UnitType.Ship)))
            : raid.Count;
        // pirates that serve an ally are not to be called back
        if (left < raid.Count && PirateFields().Count > 0)
        {
            if (!IsIbo(raid.Player))
            {
                return true;
            }

            // those nearest to its cities go first
            var mine = Cities(raid.Player);
            var nearest = PirateFields().OrderBy(sea => mine.Count == 0 ? 0 : mine.Min(city => Steps(city, sea))).First();
            TakeUnits(this[nearest], PlayerColor.Barbarians, UnitType.Ship, 1);
            return false;
        }

        raid.Step = RaidStep.Sail;
        return false;
    }

    private bool AwaitsSailing(Raid raid)
    {
        if (raid.Count > 0 && SeasFor(raid).Count > 0 && HasPieceLeft(PlayerColor.Barbarians, UnitType.Ship))
        {
            if (!IsIbo(raid.Player) || raid.Count >= PiratesPerRaid)
            {
                return true;
            }

            // the second one the IBO puts by a city of the players, as far from its own as can be
            var mine = Cities(raid.Player);
            var theirs = Humans.SelectMany(Cities).ToHashSet();
            var seas = SeasFor(raid);
            var close = seas.Where(sea => sea.Neighbours().Any(theirs.Contains)).ToList();
            var at = (close.Count > 0 ? close : [.. seas])
                .OrderByDescending(sea => mine.Count == 0 ? 0 : mine.Min(city => Steps(city, sea)))
                .First();
            PutUnits(this[at], PlayerColor.Barbarians, UnitType.Ship, 1);
            raid.Count--;
            Write(PlayerColor.Barbarians, null, new(LogCode.PirateSails), []);
            return false;
        }

        raid.Step = RaidStep.Tribute;
        // as with all a card asks of everybody: from whoever drew it on round the table
        raid.Payers = [.. Clockwise(raid.Player).Where(player => CitiesByPirates(player).Count > 0)];
        return false;
    }

    private bool AwaitsTribute(Raid raid)
    {
        if (raid.Payers.Count == 0)
        {
            return Over();
        }

        var payer = raid.Payers[0];
        if (IsIbo(payer))
        {
            var stock = StockOf(payer);
            if (Amount(payer, Resource.CultureToken) > 0)
            {
                Pay(payer, Price.Of(1, Resource.CultureToken));
            }

            Write(payer, null, new(LogCode.GivesCulture), Changes(payer, stock),
                note: new(LogCode.IboPiratesPayNote));
            raid.Payers.RemoveAt(0);
            return false;
        }

        if (GoodsOf(payer).Count > 0 || CalmableCities(payer).Count > 0)
        {
            return true;
        }

        Write(payer, null, new(LogCode.NothingToTake), []);
        raid.Payers.RemoveAt(0);
        return false;
    }

    // ----- the lie of the land -----

    private static int BarbarianArmy(Hex hex) =>
        hex.Units.Where(u => u.Key.Color == PlayerColor.Barbarians && u.Key.Type.IsMilitary()).Sum(u => u.Value);

    // how many fields of explored land every field that can be walked to is from the nearest of these
    private Dictionary<HexCoord, int> LandDistances(IReadOnlyList<HexCoord> from)
    {
        var far = from.ToDictionary(coord => coord, _ => 0);
        var open = new Queue<HexCoord>(from);
        while (open.TryDequeue(out var at))
        {
            foreach (var next in at.Neighbours().Where(Contains))
            {
                if (this[next] is { IsLand: true, IsHidden: false } && far.TryAdd(next, far[at] + 1))
                {
                    open.Enqueue(next);
                }
            }
        }

        return far;
    }
}
