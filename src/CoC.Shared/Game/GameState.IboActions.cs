namespace CoC.Game;

/// <summary>What the actions of an IBO do: recruiting, attacking, building, founding, influence and wonders.</summary>
public sealed partial class GameState
{
    // ----- recruiting -----

    private bool HasMarket(PlayerColor color) =>
        Cities(color).Any(city => this[city].CityElements.ContainsKey(CityElement.Market));

    // as many units as the city is large with its mood, four at most
    private int IboRoom(HexCoord city)
    {
        var hex = this[city];
        var size = hex.Mood switch { Mood.Happy => hex.CitySize + 1, Mood.Angry => 1, _ => hex.CitySize };
        return Math.Min(size, ArmyLimit) - hex.ArmySize;
    }

    private bool CanRecruitIn(HexCoord city)
    {
        var color = Turn.Current;
        return (this[city].ArmySize == 0 || IboRoom(city) > 0)
               && new[] { UnitType.Infantry, UnitType.Cavalry, UnitType.Elephant }.Any(t => HasPieceLeft(color, t));
    }

    private bool RecruitIn(PlayerColor color, HexCoord city)
    {
        var hex = this[city];
        if (hex.CityOwner != color || (hex.ArmySize > 0 && IboRoom(city) <= 0))
        {
            return false;
        }

        var type = UnitType.Infantry;
        LogText why = new(LogCode.IboEmptyCityNote);
        if (hex.ArmySize > 0)
        {
            var face = CombatDie.Faces[IboDice.Next(0, CombatDie.Faces.Count)];
            type = face.Icon;
            why = new(LogCode.IboCombatDie, type);
            if (type is UnitType.Cavalry or UnitType.Elephant && !HasMarket(color))
            {
                type = UnitType.Infantry;
                why = LogText.Concat(why, new(LogCode.IboNoMarketNote));
            }
        }

        if (type == UnitType.Leader)
        {
            if (RecruitLeader(color, city, why))
            {
                return true;
            }

            type = UnitType.Infantry;
            why = LogText.Concat(why, new(LogCode.IboNoLeaderNote));
        }

        if (!HasPieceLeft(color, type))
        {
            type = UnitType.Infantry;
            why = LogText.Concat(why, new(LogCode.IboNoFigureNote));
        }

        if (!HasPieceLeft(color, type))
        {
            return false;
        }

        PutUnits(hex, color, type, 1);
        Tell(new(LogCode.IboRecruits, StoredCityName(city), type), why, by: color);
        return true;
    }

    private bool RecruitLeader(PlayerColor color, HexCoord city, LogText why)
    {
        if (LeadersOf(color).Count == 0)
        {
            return false;
        }

        // with the leader out already, an infantry joins them and they move here
        if (FindLeader(color) is { } at)
        {
            var left = IboLeftBehind(color);
            if (at == city || this[at].ArmySize >= ArmyLimit + 1 || !HasPieceLeft(color, left))
            {
                return false;
            }

            TakeUnits(this[at], color, UnitType.Leader, 1);
            PutUnits(this[at], color, left, 1);
            PutUnits(this[city], color, UnitType.Leader, 1);
            Tell(new(LogCode.IboLeaderMoves, StoredCityName(city), left),
                LogText.Concat(why, new(LogCode.IboLeaderOnMapNote)), by: color);
            return true;
        }

        if (!HasPieceLeft(color, UnitType.Leader) || DrawLeader(color, IboDice) is not { } leader)
        {
            return false;
        }

        PutUnits(this[city], color, UnitType.Leader, 1);
        var among = Variants.AlternativeHistory ? LogCode.IboLeaderDealtNote : LogCode.IboLeaderCivilizationNote;
        Tell(new(LogCode.Colon, StoredCityName(city), leader), LogText.Concat(why, new(among)), by: color);
        IboLeaderCame(color);
        return true;
    }

    // everybody's turn to recruit, as after losing a happy city
    private void RecruitAll(PlayerColor color)
    {
        foreach (var city in ReverseTrackOrder(color))
        {
            RecruitIn(color, city);
        }
    }

    // the port that builds: the first from the end of the city track on a sea without ships of the IBO, else the first
    private HexCoord? ShipCity()
    {
        var color = Turn.Current;
        if (!HasPieceLeft(color, UnitType.Ship))
        {
            return null;
        }

        var ports = ReverseTrackOrder(color).Where(city => PortSea(city) is not null).ToList();
        var fresh = ports.Where(city => !Waters(PortSea(city)!.Value)
            .Any(sea => this[sea].Units.ContainsKey((color, UnitType.Ship)))).ToList();
        return fresh.Concat(ports).Cast<HexCoord?>().FirstOrDefault();
    }

    private int ForeignShips(HexCoord sea, PlayerColor color) =>
        this[sea].Units.Where(u => u.Key.Type == UnitType.Ship && u.Key.Color != color
                                   && !(u.Key.Color == PlayerColor.Barbarians && AlliedWithPirates(color)))
            .Sum(u => u.Value);

    private bool BuildShip()
    {
        var color = Turn.Current;
        if (ShipCity() is not { } city || PortSea(city) is not { } sea)
        {
            return false;
        }

        var blockaded = Ibo(color).Blockaded;
        var waiting = blockaded.FirstOrDefault(b => b.City == city)?.Ships ?? 0;
        var enemies = ForeignShips(sea, color);
        blockaded.RemoveAll(b => b.City == city);
        if (enemies == 0)
        {
            PutUnits(this[sea], color, UnitType.Ship, 1 + waiting);
            var released = waiting > 0
                ? new LogText(LogCode.AndSailsOut, Some(1 + waiting, UnitType.Ship))
                : LogText.Nothing;
            Tell(new(LogCode.IboBuildsShip, StoredCityName(city), released), new(LogCode.IboShipNote));
            return true;
        }

        waiting++;
        if (waiting < enemies)
        {
            blockaded.Add(new IboBlockaded(city, waiting));
            Tell(new(LogCode.IboShipWaits, StoredCityName(city)), new(LogCode.IboBlockadeNote, enemies));
            return true;
        }

        PutUnits(this[sea], color, UnitType.Ship, waiting);
        Tell(new(LogCode.IboFleetSailsOut, StoredCityName(city), Some(waiting, UnitType.Ship)),
            new(LogCode.IboFleetSailsNote));
        Engage(sea, null, color);
        return true;
    }

    // ----- attacking -----

    /// <summary>How far an IBO attacks over land: one field, and one more for each advance of warfare.</summary>
    public int LandRange(PlayerColor color) => 1 + AdvanceCount(color, AdvanceGroup.Warfare);

    private static bool Soldier(UnitType type) => type.IsMilitary() && type != UnitType.Leader;

    // no way leads through an enemy army or city
    private bool Barred(Hex hex, PlayerColor color) =>
        (hex.CityOwner is { } owner && owner != color)
        || hex.Units.Keys.Any(u => u.Color != color && u.Type.IsMilitary());

    // how far an army can get from the field: by explored land, and by water where the IBO has a ship
    private Dictionary<HexCoord, int> IboReach(PlayerColor color, HexCoord from)
    {
        var seas = _hexes.Where(h => h.Units.ContainsKey((color, UnitType.Ship)))
            .SelectMany(h => Waters(h.Coord)).ToHashSet();
        var range = LandRange(color);
        // shipwrights cross one field of an empty sea on the way
        var craft = IboHas(color, CivPower.Shipcraft);
        var far = new Dictionary<HexCoord, int> { [from] = 0 };
        var open = new Queue<(HexCoord At, int Gone, bool Crossed)>([(from, 0, false)]);
        var seen = new HashSet<(HexCoord, bool)> { (from, false) };
        while (open.TryDequeue(out var step))
        {
            var (at, gone, crossed) = step;
            if (gone >= range || (at != from && Barred(this[at], color)))
            {
                continue;
            }

            foreach (var next in at.Neighbours().Where(Contains))
            {
                if (this[next] is not { IsHidden: false } hex)
                {
                    continue;
                }

                var empty = craft && !crossed && !hex.IsLand && !seas.Contains(next)
                            && hex.Units.Keys.All(u => u.Type != UnitType.Ship);
                if ((hex.IsLand || seas.Contains(next) || empty) && seen.Add((next, crossed || empty)))
                {
                    far.TryAdd(next, gone + 1);
                    open.Enqueue((next, gone + 1, crossed || empty));
                }
            }
        }

        return far;
    }

    // settlers with no army and no city by them, near enough to an army or city of the IBO
    private List<HexCoord> LoneSettlers(PlayerColor color)
    {
        var near = _hexes.Where(h => h.CityOwner == color || h.Units.Keys.Any(u => u.Color == color
                                                                                  && u.Type.IsMilitary()))
            .SelectMany(h => IboReach(color, h.Coord).Keys)
            .ToHashSet();
        return
        [
            .. _hexes.Where(h => near.Contains(h.Coord) && h.IsLand && !h.HasSettlement
                                 && h.Units.Keys.Any(u => IsHuman(u.Color) && u.Type == UnitType.Settler)
                                 && h.Units.Keys.All(u => !u.Type.IsMilitary()))
                .Select(h => h.Coord),
        ];
    }

    private bool RemoveSettlers()
    {
        var fields = LoneSettlers(Turn.Current);
        foreach (var field in fields)
        {
            var hex = this[field];
            foreach (var key in hex.Units.Keys.Where(u => IsHuman(u.Color) && u.Type == UnitType.Settler).ToList())
            {
                var count = hex.Units[key];
                TakeUnits(hex, key.Color, key.Type, count);
                Tell(new(LogCode.LosesAt, key.Color, Some(count, UnitType.Settler), PlaceTag(field)),
                    new(LogCode.IboRemovesSettlersNote));
            }
        }

        return fields.Count > 0;
    }

    // the cities an IBO can attack from: the happy ones with an army
    private IEnumerable<HexCoord> Musters(PlayerColor color) =>
        Cities(color).Where(c => this[c].Mood == Mood.Happy && this[c].ArmySize > 0);

    // whether negotiations, or a pact the IBO cannot pay to break, keep it off the field
    private bool Spared(Hex target, PlayerColor color) =>
        Truced(target, color)
        || (PactPartner(target, color) is not null && Amount(color, Resource.CultureToken) < PactPrice);

    // the enemies the army of a city reaches, with its units, those it would meet there, and whether it is held
    // back from them
    private IEnumerable<(HexCoord To, int Own, int Defence, int Far, bool Held)> Strikes(PlayerColor color, HexCoord city)
    {
        var own = this[city].Units.Where(u => u.Key.Color == color && Soldier(u.Key.Type)).Sum(u => u.Value);
        foreach (var (field, far) in IboReach(color, city))
        {
            var hex = this[field];
            // the tribal allies leave the barbarians alone
            if (field == city || !hex.IsLand || !Barred(hex, color)
                || (IboHas(color, CivPower.TribalAllies) && hex.CityOwner is null or PlayerColor.Barbarians
                    && hex.Units.Keys.All(u => u.Color == color || u.Color == PlayerColor.Barbarians)))
            {
                continue;
            }

            var defence = hex.Units.Where(u => u.Key.Color != color && Soldier(u.Key.Type)).Sum(u => u.Value)
                          + (hex.CityOwner is { } owner && owner != color
                             && hex.CityElements.ContainsKey(CityElement.Fortress)
                              ? 1
                              : 0);
            yield return (field, own, defence, far, Spared(hex, color));
        }
    }

    // the best army in a happy city and the best target it reaches: the greatest advantage, then the nearest
    private (HexCoord From, HexCoord To, int Advantage)? AttackPlan()
    {
        var color = Turn.Current;
        List<(HexCoord From, HexCoord To, int Advantage, int Far)> plans = [];
        foreach (var city in Musters(color))
        {
            plans.AddRange(Strikes(color, city).Where(s => !s.Held && s.Own >= s.Defence)
                .Select(s => (city, s.To, s.Own - s.Defence, s.Far)));
        }

        if (plans.Count == 0)
        {
            return null;
        }

        var best = plans.Max(p => p.Advantage);
        var nearest = plans.Where(p => p.Advantage == best).Min(p => p.Far);
        var tied = plans.Where(p => p.Advantage == best && p.Far == nearest).ToList();
        var pick = tied.Count == 1 ? tied[0] : Lot(tied);
        return (pick.From, pick.To, pick.Advantage);
    }

    private bool Attack()
    {
        var color = Turn.Current;
        if (AttackPlan() is not { } plan)
        {
            // settlers removed and nothing else to attack: the card is a building after all
            if (NavalPlan() is null)
            {
                Tell(new(LogCode.IboNoLandTarget), new(LogCode.IboNoLandTargetNote));
                Then(StepsFor(IboAction.Construct));
                return true;
            }

            return false;
        }

        var (from, to, advantage) = plan;
        if (PactPartner(this[to], color) is { } partner)
        {
            PayThePact(color, partner);
        }

        var source = StoredCityName(from);
        foreach (var (type, count) in this[from].Units.Where(u => u.Key.Color == color && u.Key.Type.IsMilitary())
                     .Select(u => (u.Key.Type, u.Value)).ToList())
        {
            MoveUnits(this[from], this[to], color, type, count);
        }

        Tell(new(LogCode.IboAttacks, source, PlaceTag(to)),
            new(LogCode.IboAttackNote, LandRange(color), advantage));
        Engage(to, from, color);
        IboReinforceAttack(to);
        return true;
    }

    // how many more units a side has than the other, the leaders not counted; a fortress counts one in round one
    private int UnitAdvantage(Battle battle, bool attacker)
    {
        int Count(bool side) => Fighters(battle, side).Where(u => u.Key != UnitType.Leader).Sum(u => u.Value);
        return Count(attacker) - Count(!attacker) - (attacker && FortressStands(battle) ? 1 : 0);
    }

    /// <summary>Whether an IBO puts the cards down for a side of the battle under way.</summary>
    public bool IboPlaysFor(bool attacker) =>
        Turn.Battle is { } battle && IboCardPlayer(battle, attacker) is not null;

    /// <summary>Whether it is to turn a card up in the round about to be thrown.</summary>
    public bool IboWillPlayCard(bool attacker) =>
        Turn.Battle is { Stage: BattleStage.Throw, CardsUp: false } battle && IboCardDue(battle, attacker) is not null;

    // in a round with no advantage, or with a leader in it, the IBO turns up the top card of its pile
    private (PlayerColor Holder, Card Card)? IboCardDue(Battle battle, bool attacker)
    {
        var led = Fighters(battle, true).ContainsKey(UnitType.Leader)
                  || Fighters(battle, false).ContainsKey(UnitType.Leader);
        return IboCardPlayer(battle, attacker) is not { } color || battle.Side(attacker).CardPlayed is not null
               || CardsDenied(battle, attacker) || (UnitAdvantage(battle, attacker) > 0 && !led)
               || Pile(color).FirstOrDefault() is not { } card
            ? null
            : (color, card);
    }

    private void IboPlaysCards(Battle battle)
    {
        foreach (var attacker in new[] { true, false })
        {
            if (IboCardDue(battle, attacker) is not { } due)
            {
                continue;
            }

            var (color, card) = due;
            battle.Side(attacker).CardTurned = true;
            var fits = card.Battle is { } effect && effect switch
            {
                BattleCard.Flanking => attacker,
                BattleCard.WedgeFormation => attacker && !battle.Naval,
                BattleCard.TacticalRetreat => !attacker && !battle.Naval && Fighters(battle, false).Count > 0,
                _ => CheckTactic(battle, effect, attacker) == TurnRefusal.None,
            };
            if (fits)
            {
                PlayOnSide(card, attacker, color, null);
                if (card.Battle == BattleCard.TacticalRetreat)
                {
                    TakeOffTheBoard(battle);
                }
            }
            else
            {
                IboWastes(battle, attacker, color, card);
            }
        }
    }

    private void TakeOffTheBoard(Battle battle)
    {
        var side = battle.Defender;
        var army = Fighters(battle, false).ToList();
        side.Withdrawn = [.. army.SelectMany(unit => Enumerable.Repeat(unit.Key, unit.Value))];
        foreach (var (type, count) in army)
        {
            TakeUnits(this[battle.Field], side.Color, type, count);
        }

        Tell(new(LogCode.IboRetreats), new(LogCode.IboRetreatsNote), by: side.Color);
    }

    // one unit a city with room, in the order of recruiting
    private void ComeBack(PlayerColor color, List<UnitType> army)
    {
        var waiting = new Queue<UnitType>(army);
        while (waiting.Count > 0)
        {
            var cities = ReverseTrackOrder(color).Where(city => IboRoom(city) > 0).Take(waiting.Count).ToList();
            if (cities.Count == 0)
            {
                return;
            }

            foreach (var city in cities)
            {
                var type = waiting.Dequeue();
                PutUnits(this[city], color, type, 1);
                Tell(new(LogCode.IboReturns, StoredCityName(city), type), new(LogCode.IboReturnsNote), by: color);
            }
        }
    }

    // who loses a unit of the side without being asked: the IBO, and the barbarians it fights
    private bool LosesByLot(Battle battle, bool attacker)
    {
        var color = battle.Side(attacker).Color;
        return IsIbo(color) || (color == PlayerColor.Barbarians && IsIbo(battle.Side(!attacker).Color));
    }

    // leaders are the last to fall
    private UnitType LotToFall(Dictionary<UnitType, int> fighters)
    {
        List<UnitType> units =
        [
            .. fighters.Where(u => u.Key != UnitType.Leader).SelectMany(u => Enumerable.Repeat(u.Key, u.Value)),
        ];
        return units.Count > 0 ? Lot<UnitType>(units) : UnitType.Leader;
    }

    // ----- the sea -----

    private Dictionary<HexCoord, int> SailingReach(PlayerColor color, HexCoord from, int range)
    {
        var far = new Dictionary<HexCoord, int> { [from] = 0 };
        var open = new Queue<HexCoord>([from]);
        while (open.TryDequeue(out var at))
        {
            if (far[at] >= range || (at != from && ForeignShips(at, color) > 0))
            {
                continue;
            }

            foreach (var next in at.Neighbours().Where(Contains))
            {
                if (this[next] is { Terrain: Terrain.Water, IsHidden: false } && far.TryAdd(next, far[at] + 1))
                {
                    open.Enqueue(next);
                }
            }
        }

        return far;
    }

    // where the fleets of a color can sail to, each from its field
    private Dictionary<HexCoord, Dictionary<HexCoord, int>> FleetReach(PlayerColor color)
    {
        var range = 1 + AdvanceCount(color, AdvanceGroup.Seafaring)
                    + (IboHas(color, CivPower.Longships) ? 1 : 0);
        return _hexes.Where(h => h.Units.ContainsKey((color, UnitType.Ship)))
            .ToDictionary(h => h.Coord, h => SailingReach(color, h.Coord, range));
    }

    // the enemy fleets within reach, with the fleets that get there, the ships on both sides, and whether the IBO
    // is held back from them
    private IEnumerable<(HexCoord To, List<HexCoord> From, int Own, int Foe, bool Held)> SeaStrikes(PlayerColor color)
    {
        var reach = FleetReach(color);
        foreach (var hex in _hexes.Where(h => h.Terrain == Terrain.Water && ForeignShips(h.Coord, color) > 0))
        {
            var from = reach.Keys.Where(f => reach[f].ContainsKey(hex.Coord)).ToList();
            if (from.Count > 0)
            {
                yield return (hex.Coord, from, from.Sum(f => Hulls(this[f], color)), ForeignShips(hex.Coord, color),
                    Spared(hex, color));
            }
        }
    }

    // the enemy fleet that all ships within reach together at least match, with the greatest advantage
    private (HexCoord To, List<HexCoord> From)? NavalPlan()
    {
        var plans = SeaStrikes(Turn.Current).Where(s => !s.Held && s.Own >= s.Foe)
            .OrderByDescending(s => s.Own - s.Foe).ToList();
        return plans.Count == 0 ? null : (plans[0].To, plans[0].From);
    }

    private bool SailAndFight()
    {
        var color = Turn.Current;
        if (NavalPlan() is not { } plan)
        {
            return false;
        }

        if (PactPartner(this[plan.To], color) is { } partner)
        {
            PayThePact(color, partner);
        }

        var from = plan.From.OrderByDescending(f => this[f].Units[(color, UnitType.Ship)]).First();
        foreach (var field in plan.From)
        {
            var count = this[field].Units[(color, UnitType.Ship)];
            // the pirates serving there sail along
            var pirates = AlliedWithPirates(color) ? PirateShips(this[field]) : 0;
            MoveUnits(this[field], this[plan.To], color, UnitType.Ship, count);
            if (pirates > 0)
            {
                MoveUnits(this[field], this[plan.To], PlayerColor.Barbarians, UnitType.Ship, pirates);
            }
        }

        Tell(new(LogCode.IboFleetAttacks, PlaceTag(plan.To)), new(LogCode.IboFleetAttacksNote));
        Engage(plan.To, from, color);
        return true;
    }

    // ----- what a battle won, and lost, means -----

    // an army field or a village is razed and left; a larger city is moved into
    private void IboConquer(Battle battle)
    {
        var color = battle.Attacker.Color;
        var field = battle.Field;
        var hex = this[field];
        if (hex.CityOwner is not { } owner || owner == color)
        {
            MarchHome(battle);
            return;
        }

        var stock = StockOf(color);
        var name = StoredCityName(field);
        var mood = hex.Mood;
        var influenced = hex.CityElements.Values.Contains(color);
        var temple = hex.CityElements.ContainsKey(CityElement.Temple);
        var gold = CityGold(owner, hex);
        LogText told;
        // Rugila keeps the villages of the barbarians too
        var razes = hex.CitySize <= 1
                    && !(owner == PlayerColor.Barbarians && IboLeader(color) == Leader.Rugila);
        if (razes || !TakeCity(color, field, owner))
        {
            Perish(hex.Wonders);
            hex.Raze();
            told = new(LogCode.IboRazes, name, owner);
            MarchHome(battle);
        }
        else
        {
            told = new(LogCode.IboTakes, name, owner);
        }

        hex.Version++;
        Gain(color, Resource.CultureToken, gold);
        Tell(told, new(LogCode.IboConquerNote), stock, color);
        if (IsIbo(owner))
        {
            LoseCity(owner, field, mood);
        }
        else if (owner != PlayerColor.Barbarians)
        {
            Turn.Aftermath.Add(new Aftermath(AftermathKind.Refugee, owner));
        }

        CivAfterCapture(field, color, owner, mood, influenced, temple);
        if (IboLeader(color) == Leader.Caesar && this[field].CityOwner == color)
        {
            this[field].Mood = this[field].Mood == Mood.Angry ? Mood.None : Mood.Happy;
            this[field].Version++;
            Tell(new(LogCode.IboCaesar, StoredCityName(field)), new(LogCode.LeaderText, Leader.Caesar), by: color);
            RecruitIn(color, field);
        }
    }

    private void MarchHome(Battle battle)
    {
        if (battle.From is not { } home)
        {
            return;
        }

        var color = battle.Attacker.Color;
        foreach (var (type, count) in this[battle.Field].Units.Where(u => u.Key.Color == color && u.Key.Type.IsMilitary())
                     .Select(u => (u.Key.Type, u.Value)).ToList())
        {
            MoveUnits(this[battle.Field], this[home], color, type, count);
        }
    }

    // the settlement off the scale, or failing that out of the supply, and the buildings from the supply or the scale
    private bool TakeCity(PlayerColor color, HexCoord field, PlayerColor owner)
    {
        var hex = this[field];
        var scale = Ibo(color).Scale;
        var slot = scale.FindIndex(p => p?.Element == CityElement.Settlement);
        int rank;
        if (slot >= 0)
        {
            rank = RankOfToken(scale[slot]!.Token);
            TakeFromScale(color, slot);
        }
        else if (HasPieceLeft(color, CityElement.Settlement))
        {
            // the sixth city gets the culture token, the next ones none
            rank = Cities(color).Count == CultureRank ? CultureRank : NoRank;
            if (rank == CultureRank)
            {
                Gain(color, Resource.CultureToken);
            }
        }
        else
        {
            return false;
        }

        hex.MutableCityElements[CityElement.Settlement] = color;
        foreach (var element in hex.CityElements
                     .Where(e => e.Value == owner && e.Key is not (CityElement.Settlement or CityElement.Obelisk))
                     .Select(e => e.Key).ToList())
        {
            var spare = scale.FindLastIndex(p => p?.Element == element);
            if (HasPieceLeft(color, element))
            {
                hex.MutableCityElements[element] = color;
            }
            else if (spare >= 0)
            {
                TakeFromScale(color, spare);
                hex.MutableCityElements[element] = color;
            }
            else
            {
                hex.MutableCityElements.Remove(element);
            }
        }

        HandWonders(hex, color);
        hex.Mood = owner == PlayerColor.Barbarians && IboLeader(color) == Leader.Rugila ? Mood.Happy
            : IboHas(color, CivPower.Provinces) ? Mood.None
            : Mood.Angry;
        NameTakenVillage(hex);
        SetRank(color, field, rank);
        return true;
    }

    // a city of an IBO lost: its settlement goes back on the scale while few cities are left, and the settler moves on
    private void LoseCity(PlayerColor color, HexCoord field, Mood mood)
    {
        var rank = IboRank(color, field);
        var ibo = Ibo(color);
        ibo.Cities.RemoveAll(c => c.Field == field);
        ibo.Blockaded.RemoveAll(b => b.City == field);
        if (Cities(color).Count < CultureRank)
        {
            ibo.Scale[ScaleSlots - 1] = new ScalePiece(CityElement.Settlement, TokenOfRank(rank));
            Tell(new(LogCode.IboSettlementBack), new(LogCode.IboSettlementBackNote), by: color);
        }

        KeepSettler(color);
        // Nabopolassar answers a calm city lost as well, and a happy one twice
        var avenges = IboLeader(color) == Leader.Nabopolassar;
        var times = mood == Mood.Happy ? avenges ? 2 : 1 : mood == Mood.None && avenges ? 1 : 0;
        for (var i = 0; i < times; i++)
        {
            Tell(new(LogCode.IboCityLossRecruit),
                avenges ? new(LogCode.LeaderText, Leader.Nabopolassar) : new LogText(LogCode.IboCityLossNote),
                by: color);
            RecruitAll(color);
        }
    }

    // the one settler of an IBO stays on the map, in its smallest city that is not angry
    private void KeepSettler(PlayerColor color)
    {
        if (_hexes.Any(h => h.Units.ContainsKey((color, UnitType.Settler))) || SettlerHome(color) is not { } city)
        {
            return;
        }

        PutUnits(this[city], color, UnitType.Settler, 1);
    }

    private HexCoord? SettlerHome(PlayerColor color)
    {
        var cities = TrackOrder(color).OrderBy(c => this[c].Mood == Mood.Angry).ThenBy(c => this[c].CitySize).ToList();
        return cities.Count > 0 ? cities[0] : null;
    }

    private HexCoord? SettlerAt(PlayerColor color) =>
        _hexes.Where(h => h.Units.ContainsKey((color, UnitType.Settler))).Select(h => (HexCoord?)h.Coord)
            .FirstOrDefault();

    private bool MoveSettlerTo(HexCoord city)
    {
        var color = Turn.Current;
        if (SettlerAt(color) is not { } at || at == city)
        {
            return false;
        }

        MoveUnits(this[at], this[city], color, UnitType.Settler, 1);
        Tell(new(LogCode.IboSettlerMoves, StoredCityName(city)), new(LogCode.IboSettlerMovesNote));
        return true;
    }

    // to the smallest city that is not angry; with city-states to the largest that can still grow
    private bool MoveSettler()
    {
        var color = Turn.Current;
        var home = IboHas(color, CivPower.Polis)
            ? TrackOrder(color).Where(c => this[c].SlotsTaken < CitySlots).OrderByDescending(c => this[c].CitySize)
                .Cast<HexCoord?>().FirstOrDefault()
            : SettlerHome(color);
        return home is { } city && MoveSettlerTo(city);
    }

    // ----- building -----

    private void TakeFromScale(PlayerColor color, int slot)
    {
        var ibo = Ibo(color);
        ibo.Scale[slot] = null;
        var shifted = new ScalePiece?[ScaleSlots];
        var last = -1;
        for (var i = 0; i < ScaleSlots; i++)
        {
            if (ibo.Scale[i] is { } piece)
            {
                // one slot to the left, gaps kept, with nothing running into what went before
                last = Math.Max(i - 1, last + 1);
                shifted[last] = piece;
            }
        }

        ibo.Scale = [.. shifted];
    }

    private bool CanStand(HexCoord city, CityElement element) =>
        !this[city].CityElements.ContainsKey(element) && this[city].SlotsTaken < CitySlots
        && (element != CityElement.Port || SeasNextTo(city).Count > 0);

    /// <summary>The slot of its Scale an IBO builds from next, as things stand; null while nothing of it has a place.</summary>
    public int? IboNextBuild(PlayerColor color) => IsIbo(color) ? BuildPlan(color)?.Slot : null;

    // the left-most piece of the scale that can be put somewhere: a settlement founds a city
    private (int Slot, HexCoord City)? BuildPlan(PlayerColor? of = null)
    {
        var color = of ?? Turn.Current;
        var at = SettlerAt(color) ?? SettlerHome(color);
        var scale = Ibo(color).Scale;
        for (var slot = 0; slot < scale.Count; slot++)
        {
            if (scale[slot] is not { } piece || at is not { } city)
            {
                continue;
            }

            if (piece.Element == CityElement.Settlement ? CanFound(color) : CanStand(city, piece.Element))
            {
                return (slot, city);
            }
        }

        return null;
    }

    private bool Construct(HexCoord? only = null)
    {
        var color = Turn.Current;
        (int Slot, HexCoord City)? planned = only is not { } named ? BuildPlan()
            : BuildingFor(color, named) is var found and >= 0 ? (found, named)
            : null;
        if (planned is not { } plan)
        {
            if (only is not null)
            {
                return false;
            }

            var next = TrackOrder(color).Where(c => c != SettlerAt(color)).OrderBy(c => this[c].CitySize).ToList();
            if (next.Count > 0)
            {
                MoveSettlerTo(next[0]);
            }

            Tell(new(LogCode.IboNothingToBuild), new(LogCode.IboNothingToBuildNote));
            Then(StepsFor(IboAction.Influence));
            return true;
        }

        var (slot, city) = plan;
        var piece = Ibo(color).Scale[slot]!;
        if (piece.Element == CityElement.Settlement)
        {
            Then(new IboStep(IboStepKind.Found));
            return false;
        }

        TakeFromScale(color, slot);
        if (piece.Exhausted)
        {
            LayBarren(city, piece.Element);
            return true;
        }

        var hex = this[city];
        if (piece.Element == CityElement.Port)
        {
            hex.PortSide = SideTowards(city, SeasNextTo(city)[0]);
        }

        hex.MutableCityElements[piece.Element] = color;
        hex.Version++;
        var stock = StockOf(color);
        List<IboStep> follow = [];
        var effect = LogText.Nothing;
        // Go-Toba's academies work as observatories too, and the other way round
        var twin = IboLeader(color) == Leader.GoToba
                   && piece.Element is CityElement.Academy or CityElement.Observatory;
        if (piece.Element == CityElement.Temple)
        {
            Gain(color, Resource.CultureToken);
            effect = new(LogCode.IboTempleNote);
        }

        if (Cards is not null && (piece.Element == CityElement.Observatory || twin))
        {
            effect = LogText.Concat(effect, LogText.Verbatim(" "),
                Drawn(color, CityElement.Observatory, CardKind.Action));
        }

        if (piece.Element == CityElement.Academy || twin)
        {
            follow.Add(new IboStep(IboStepKind.Advance));
            effect = LogText.Concat(effect, new(LogCode.IboAcademyNote));
        }

        var (before, after) = IboAfterConstruct(city, founded: false);
        follow.AddRange(before);
        follow.Add(new IboStep(IboStepKind.MoveSettler));
        follow.AddRange(after);
        Tell(new(LogCode.IboBuilds, StoredCityName(city), piece.Element),
            LogText.Concat(new(LogCode.IboBuildsNote), effect), stock);
        Then([.. follow]);
        return true;
    }

    private void LayBarren(HexCoord city, CityElement element)
    {
        var sites = city.Neighbours()
            .Where(c => Contains(c) && this[c] is { IsLand: true, IsHidden: false, IsBarren: false, IsEmpty: true })
            .ToList();
        if (sites.Count > 0)
        {
            var hex = this[Lot<HexCoord>(sites)];
            hex.IsBarren = true;
            hex.Version++;
        }

        Tell(new(LogCode.IboBarrenBack, element), new(LogCode.IboBarrenBackNote));
    }

    // ----- founding -----

    private static int Preference(Terrain terrain) => terrain switch
    {
        Terrain.Plain => 0,
        Terrain.Forest => 1,
        Terrain.Mountains => 2,
        _ => 3,
    };

    private bool OpenToSettle(HexCoord at) =>
        this[at] is { IsLand: true, IsHidden: false, IsBarren: false, CityElements.Count: 0 } hex
        && hex.Units.Count == 0 && hex.Wonders.Count == 0 && Preference(hex.Terrain) < 3 && !HeldByRaiders(at);

    // covered tiles next to a sector with a city of the IBO, over land or over a sea it has a ship on
    private List<HexCoord> Frontier(PlayerColor? of = null)
    {
        var color = of ?? Turn.Current;
        var regions = FieldRegions;
        var held = Cities(color).Select(c => regions[c]).ToHashSet();
        var seas = _hexes.Where(h => h.Units.ContainsKey((color, UnitType.Ship)))
            .SelectMany(h => Waters(h.Coord)).ToHashSet();
        var craft = IboHas(color, CivPower.Shipcraft);
        return
        [
            .. _hexes.Where(h => IsUnexplored(h.Coord) && h.Coord.Neighbours().Any(n =>
                    Contains(n) && regions.TryGetValue(n, out var region) && held.Contains(region)
                    && this[n] is { IsHidden: false } near
                    && (near.IsLand || seas.Contains(n)
                                    || (craft && near.Units.Keys.All(u => u.Type != UnitType.Ship)))))
                .Select(h => h.Coord),
        ];
    }

    // the sectors with no city, the nearest first
    private List<HexCoord> EmptySectors(PlayerColor? of = null)
    {
        var color = of ?? Turn.Current;
        var mine = Cities(color);
        var regions = FieldRegions;
        var taken = _hexes.Where(h => h.HasSettlement).Select(h => regions[h.Coord]).ToHashSet();
        return
        [
            .. _hexes.Where(h => h.IsField && !taken.Contains(regions[h.Coord])
                                           && (IsUnexplored(h.Coord) || OpenToSettle(h.Coord)))
                .Select(h => h.Coord)
                .OrderBy(at => mine.Count == 0 ? 0 : mine.Min(city => Steps(city, at)))
                .ThenBy(at => IsUnexplored(at) ? 3 : Liking(this[at].Terrain)),
        ];
    }

    private bool CanFound(PlayerColor? of = null)
    {
        var color = of ?? Turn.Current;
        return Cities(color).Count is > 0 and < 5 && HasPieceOnScale(color)
               && (Frontier(color).Count > 0 || EmptySectors(color).Count > 0);
    }

    private bool HasPieceOnScale(PlayerColor color) =>
        Ibo(color).Scale.Any(p => p?.Element == CityElement.Settlement);

    // turns the tile over and lays it any way the rules allow; the fields it lies on are returned
    private List<HexCoord> Discover(HexCoord field)
    {
        var laying = Explore(field);
        laying.At = IboDice.Next(0, laying.Ways.Count);
        Lay(laying);
        return laying.Fields;
    }

    private HexCoord? PickSite()
    {
        // a sector next to its own first: turned over, settled by the best terrain
        var frontier = Frontier();
        if (frontier.Count > 0)
        {
            var found = Discover(Lot<HexCoord>(frontier)).Where(OpenToSettle)
                .OrderBy(at => Liking(this[at].Terrain)).ToList();
            Tell(new(LogCode.IboDiscovers), new(LogCode.IboDiscoversNearNote));
            if (found.Count > 0)
            {
                return found[0];
            }
        }

        foreach (var candidate in EmptySectors())
        {
            if (!IsUnexplored(candidate))
            {
                return candidate;
            }

            var found = Discover(candidate).Where(OpenToSettle).OrderBy(at => Liking(this[at].Terrain)).ToList();
            Tell(new(LogCode.IboDiscovers), new(LogCode.IboDiscoversHiddenNote));
            if (found.Count > 0)
            {
                return found[0];
            }
        }

        return null;
    }

    private bool FoundCity()
    {
        var color = Turn.Current;
        var ibo = Ibo(color);
        var slot = ibo.Scale.FindIndex(p => p?.Element == CityElement.Settlement);
        if (slot < 0 || PickSite() is not { } site)
        {
            Tell(new(LogCode.IboNoRoomForCity), new(LogCode.IboNoRoomNote));
            return true;
        }

        var rank = RankOfToken(ibo.Scale[slot]!.Token);
        TakeFromScale(color, slot);
        var hex = this[site];
        hex.Found(color, 0);
        NumberCities();
        SetRank(color, site, rank);
        if (HasPieceLeft(color, UnitType.Infantry))
        {
            PutUnits(hex, color, UnitType.Infantry, 1);
        }

        Tell(new(LogCode.FoundsCity, StoredCityName(site)), new(LogCode.IboFoundNote));
        Then([.. IboAfterFound(site)]);
        return true;
    }

    // ----- influence -----

    // the cheapest building of a player to reach, and its own buildings held by others; units when the faith of the
    // Persians is all there is to try, and only the named city acting when one is named
    private (HexCoord From, HexCoord To, CityElement Element, int Cost, PlayerColor? Owner, UnitType? Unit)?
        InfluencePlan(HexCoord? only = null)
    {
        var color = Turn.Current;
        if (Turn.Influenced)
        {
            return null;
        }

        var clean = Cities(color).Where(c => !IsInfluenced(this[c])).ToList();
        List<HexCoord> sources = only is { } named ? [named]
            : clean.Count > 0 ? clean
            : [.. TrackOrder(color).Take(1)];
        if (only is null)
        {
            sources.AddRange(_hexes.Where(h => IsHellenized(h.Coord)).Select(h => h.Coord));
        }

        var culture = IboCulture(color);
        List<(HexCoord From, HexCoord To, CityElement Element, int Cost, int Far, PlayerColor? Owner, UnitType? Unit)>
            plans = [];
        foreach (var from in sources)
        {
            foreach (var hex in _hexes)
            {
                var to = hex.Coord;
                // a city under influence acts on itself only
                if ((IsOwnCity(from) && IsInfluenced(this[from]) && to != from) || IsGuarded(to)
                    || Distance(from, to) is not { } far || ReachOf(from, to) is not { } reach
                    || far - reach > culture)
                {
                    continue;
                }

                var cost = Math.Max(0, far - reach);
                if (hex.CityOwner == PlayerColor.Barbarians && IboHas(color, CivPower.Druids))
                {
                    // the druids leave a token by a village of the barbarians
                    if (Turn.Druids.All(d => d.Field != to))
                    {
                        plans.Add((from, to, CityElement.Settlement, cost, far, null, null));
                    }
                }
                else if (hex.CityOwner is { } owner && (owner == color || IsHuman(owner)))
                {
                    plans.AddRange(InfluenceableBuildings(to)
                        .Where(e => hex.CityElements[e] is var holder && holder != color && IsHuman(holder)
                                    && HasPieceLeft(color, e))
                        .Select(e => (from, to, e, cost, far, (PlayerColor?)null, (UnitType?)null)));
                }

                plans.AddRange(InfluenceableUnits(to)
                    .Where(u => IsHuman(u.Owner))
                    .Select(u => (from, to, CityElement.Settlement, cost, far, (PlayerColor?)u.Owner,
                        (UnitType?)u.Type)));
            }
        }

        // buildings first: units are what is left to try
        if (plans.Any(p => p.Unit is null))
        {
            plans.RemoveAll(p => p.Unit is not null);
        }

        if (plans.Count == 0)
        {
            return null;
        }

        var cheapest = plans.Min(p => p.Cost);
        var nearest = plans.Where(p => p.Cost == cheapest).Min(p => p.Far);
        var tied = plans.Where(p => p.Cost == cheapest && p.Far == nearest).ToList();
        var pick = Lot(tied);
        return (pick.From, pick.To, pick.Element, pick.Cost, pick.Owner, pick.Unit);
    }

    private bool Influence(HexCoord? only = null)
    {
        var color = Turn.Current;
        SuikoTakesBack();
        if (InfluencePlan(only) is not { } plan)
        {
            Tell(new(LogCode.IboNothingToInfluence), new(LogCode.IboNothingToInfluenceNote));
            return true;
        }

        var (from, to, element, cost, owner, unit) = plan;
        var stock = StockOf(color);
        IboPay(color, cost);
        var roll = Die();
        LogText rolls = new(LogCode.Rolled, roll);
        if (roll < InfluenceSuccess && IboLeader(color) == Leader.Ashoka)
        {
            roll = Die();
            rolls = LogText.Concat(rolls, new(LogCode.IboRethrown, roll));
        }

        var missing = InfluenceSuccess - roll;
        var boosted = missing > 0 && CanBoost(from, to) && IboCulture(color) >= missing;
        if (boosted)
        {
            IboPay(color, missing);
        }

        var success = missing <= 0 || boosted;
        var held = owner ?? this[to].CityElements[element];
        object what = unit is { } aimed ? new LogText(LogCode.Sign, aimed) : element;
        Tell(new(success ? LogCode.IboInfluenceWon : LogCode.IboInfluenceLost,
                PlaceTag(from), PlaceTag(to), what, held),
            LogText.Concat(new(LogCode.IboReachCost, cost), rolls,
                boosted ? new(LogCode.IboBoosted, missing) : LogText.Nothing,
                new(LogCode.IboNeeded, InfluenceSuccess)),
            stock);
        if (!success)
        {
            return true;
        }

        Turn.Influenced = true;
        this[to].Version++;
        if (unit is { } type)
        {
            TakeUnits(this[to], held, type, 1);
            PutUnits(this[to], color, type, 1);
            if (this[to].Units.Keys.Any(u => u.Color != color))
            {
                Engage(to, null, color);
            }
        }
        else if (held == PlayerColor.Barbarians)
        {
            Turn.Druids.Add(new DruidToken(to, color));
        }
        else
        {
            this[to].MutableCityElements[element] = color;
        }

        if (IboHas(color, CivPower.Codex))
        {
            Tell(Drawn(color, new LogText(LogCode.CodexLaw), CardKind.Action),
                new(LogCode.PowerText, CivPower.Codex));
        }

        return true;
    }
    // ----- wonders -----

    private bool RevealWonder()
    {
        if (Cards is null)
        {
            return false;
        }

        var color = Turn.Current;
        var said = Drawn(color, new LogText(LogCode.ThirdAdvance), CardKind.Wonder);
        Tell(said, new(LogCode.IboWonderRevealNote));
        return true;
    }

    private bool RaiseWonder()
    {
        var color = Turn.Current;
        var ibo = Ibo(color);
        var buildings = ibo.Scale.Count(p => p is not null && p.Element != CityElement.Settlement);
        if (Cards is null)
        {
            return false;
        }

        var leader = IboLeader(color);
        Wonder? reserved = leader == Leader.Nebuchadnezzar ? Wonder.Gardens
            : leader == Leader.Qin ? Wonder.Wall
            : null;
        // what it takes: culture, buildings off the scale, and advances in agriculture or construction
        (int Culture, int Pieces, int Grown) Needs(Wonder wonder) =>
            wonder == reserved ? (3, 2, 2) : leader == Leader.Xerxes ? (3, 3, 3) : (5, 4, 3);
        bool Meets(Wonder wonder)
        {
            var (culture, pieces, grown) = Needs(wonder);
            return IboCulture(color) >= culture && buildings >= pieces
                   && (AdvanceCount(color, AdvanceGroup.Agriculture) >= grown
                       || AdvanceCount(color, AdvanceGroup.Construction) >= grown)
                   && (wonder == reserved || AdvanceCount(color, wonder.Requirement().Group()) > 0);
        }

        var open = Turn.SharedWonders
            .Select(one => (one, CardOf(one.Card)?.Raises))
            .Where(w => w.Raises is { } wonder && Meets(wonder))
            .SelectMany(w => TrackOrder(color)
                .Where(city => this[city] is { Mood: Mood.Happy, Wonders.Count: 0, SlotsTaken: < CitySlots }
                               && (w.Raises != Wonder.Lighthouse || SeasNextTo(city).Count > 0))
                .OrderByDescending(city => this[city].ArmySize)
                .Take(1)
                .Select(city => (w.one, Wonder: w.Raises!.Value, City: city)))
            .ToList();
        if (open.Count == 0)
        {
            return false;
        }

        var pick = Lot(open);
        var (card, raised, at) = pick;
        var stock = StockOf(color);
        var (paid, taken, _) = Needs(raised);
        IboPay(color, paid);
        for (var i = 0; i < taken; i++)
        {
            TakeFromScale(color, ibo.Scale.FindLastIndex(p => p is not null && p.Element != CityElement.Settlement));
        }

        this[at].MutableWonders.Add(new PlacedWonder(raised, color));
        this[at].Version++;
        Turn.Raised.Add(new AgeMark(color, Turn.Age));
        Turn.Played.Add(new PlayedCard(card.Holder, card.Card));
        Turn.SharedWonders.Remove(card);
        if (Variants.Length == GameLength.Wonder && IsClosingRound(Turn.Age, Turn.Round))
        {
            Turn.Ending = true;
        }

        Tell(new(LogCode.IboRaisesWonder, StoredCityName(at), raised),
            new(LogCode.IboRaisesWonderNote, paid, taken), stock);
        return true;
    }
}
