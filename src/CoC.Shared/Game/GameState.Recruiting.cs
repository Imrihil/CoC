namespace CoC.Game;

// what units cost and raising them in a city
public sealed partial class GameState
{
    /// <summary>What a unit costs to recruit.</summary>
    public static Price UnitPrice(UnitType type) => type switch
    {
        UnitType.Settler or UnitType.Elephant => Price.Resources(food: 2),
        UnitType.Infantry => Price.Resources(food: 1, ore: 1),
        UnitType.Cavalry => Price.Resources(food: 1, wood: 1),
        UnitType.Ship => Price.Resources(wood: 2),
        _ => Price.Of(1, Resource.CultureToken) + Price.Of(1, Resource.MoodToken),
    };

    /// <summary>
    /// What a unit costs the current player in the city. With the war beasts of Carthage culture may go for the food
    /// of an elephant, and without a market at least one of each has to be gold or culture.
    /// </summary>
    public Price UnitPrice(HexCoord city, UnitType type)
    {
        if (type != UnitType.Elephant || !Has(Turn.Current, CivPower.Warbeasts))
        {
            return UnitPrice(type);
        }

        return this[city].CityElements.ContainsKey(CityElement.Market)
            ? UnitPrice(type).Also(Resource.CultureToken, Resource.Food)
            : Price.Of(1, Resource.Gold, Resource.CultureToken)
              + Price.Of(1, Resource.Food, Resource.Gold, Resource.CultureToken);
    }

    /// <summary>What the whole order costs the current player.</summary>
    public Price RecruitPrice(HexCoord city, RecruitOrder order)
    {
        var price = Price.Free;
        foreach (var (type, count) in order.Units)
        {
            // one of them can be had for a mood token, where the order asks for that
            var drafted = (type == UnitType.Infantry && order.InfantryForMood)
                          || (type == UnitType.Ship && order.ShipForMood);
            var forMood = drafted || (type == UnitType.Settler && order.SettlerForMood);
            for (var i = 0; i < count; i++)
            {
                price += forMood && i == 0 ? MoodPrice(drafted) : UnitPrice(city, type);
            }
        }

        // the shogunate: an action card drafted in place of a unit
        if (order.Card)
        {
            price += MoodPrice(drafted: true);
        }

        return Tokenised(price);
    }

    // what goes for a unit had for mood: civil liberties make the draft dearer by a token
    private Price MoodPrice(bool drafted)
    {
        var player = Turn.Current;
        var price = Price.Of(drafted && Uses(player, Advance.CivilLiberties) ? 2 : 1, Resource.MoodToken);
        if (drafted && Has(player, CivPower.Spartans))
        {
            price = price.Also(Resource.CultureToken, Resource.MoodToken);
        }

        if (drafted && Has(player, CivPower.Mercenaries))
        {
            price = price.Also(Resource.Gold, Resource.MoodToken);
        }

        return price;
    }

    // cavalry and elephants ask for a market, which some civilizations do without; Rome only in its provinces
    private const int ProvinceDistance = 3;

    public TurnRefusal CheckRecruit(HexCoord city, RecruitOrder order, Activation? how = null)
    {
        // no leader lets a city recruit on the side
        if (how is { Royal: true })
        {
            return TurnRefusal.NotNow;
        }

        if (CheckActivate(city) is var activate && activate != TurnRefusal.None)
        {
            return activate;
        }

        if (CheckWay(city, how) is var way && way != TurnRefusal.None)
        {
            return way;
        }

        var player = Turn.Current;
        var hex = this[city];
        var units = order.Units.Where(u => u.Value > 0).ToDictionary();
        var total = units.Values.Sum() + (order.Card ? 1 : 0);
        if (total == 0 || order.Units.Values.Any(v => v < 0))
        {
            return TurnRefusal.NothingChosen;
        }

        if (total > Capacity(city, how) || units.GetValueOrDefault(UnitType.Leader) > 1)
        {
            return TurnRefusal.TooMany;
        }

        if ((order.SettlerForMood && !Uses(player, Advance.Sanitation))
            || (order.InfantryForMood && !Uses(player, Advance.Draft))
            || (order.ShipForMood && !(Uses(player, Advance.Draft) && Has(player, CivPower.Mercenaries)))
            || (order.Card && !(Uses(player, Advance.Draft) && Has(player, CivPower.Shogunate))))
        {
            return TurnRefusal.NeedsAdvance;
        }

        if (order.Card && (order.InfantryForMood || Turn.Used.Contains(TurnPerk.Shogunate)))
        {
            return TurnRefusal.AlreadyUsed;
        }

        if (!hex.CityElements.ContainsKey(CityElement.Market)
            && ((units.ContainsKey(UnitType.Cavalry) && !RidesFrom(player, city))
                || (units.ContainsKey(UnitType.Elephant) && !RearsElephants(player, city))))
        {
            return TurnRefusal.NeedsMarket;
        }

        if (units.ContainsKey(UnitType.Ship))
        {
            if (!hex.CityElements.ContainsKey(CityElement.Port))
            {
                return TurnRefusal.NeedsPort;
            }

            if (PortSea(city) is not { } sea)
            {
                return TurnRefusal.NoSea;
            }

            // new ships that meet enemy ships fight at once, which is an attack like any other
            if (EnemyAt(this[sea], player) && CheckToll(sea) is var toll && toll != TurnRefusal.None)
            {
                return toll;
            }
        }

        if (units.ContainsKey(UnitType.Leader) && HasNoLeaderLeft(player))
        {
            return TurnRefusal.NoLeaderLeft;
        }

        // the old leader leaves the map for a new one
        var replaced = units.ContainsKey(UnitType.Leader) ? FindLeader(player) : null;
        // what the box has no figure for is brought from the map; the new leader takes over from the old one
        if (units.Any(u => u.Key == UnitType.Leader
                ? BoxLacks(player, u.Key, u.Value - (replaced is not null ? 1 : 0))
                : Short(order, u.Key) > Spares(city, u.Key).Sum(spare => spare.Count)))
        {
            return TurnRefusal.NoPieceLeft;
        }

        var army = hex.ArmySize - (replaced == city ? 1 : 0)
                   + units.Where(u => u.Key.IsMilitary()).Sum(u => u.Value);
        // who a leader drawn by lot turns out to be is not known yet: only one picked, or one already there, can be
        // Xerxes or Vercingetorix
        var coming = units.ContainsKey(UnitType.Leader) ? Picked(player, order) : null;
        var leader = !units.ContainsKey(UnitType.Leader) && hex.Units.ContainsKey((player, UnitType.Leader));
        // what Vercingetorix sends out around his city does not have to fit in it
        var over = army - (coming == Leader.Xerxes ? XerxesArmyLimit : ArmyCap(player, leader));
        var spread = coming == Leader.Vercingetorix
                     || (!units.ContainsKey(UnitType.Leader) && IsWith(city, player, Leader.Vercingetorix));
        if (over > 0 && !(spread && over <= RoomAround(city)))
        {
            return TurnRefusal.ArmyFull;
        }

        if (hex.Units.GetValueOrDefault((player, UnitType.Settler)) + units.GetValueOrDefault(UnitType.Settler)
            > SettlerLimit)
        {
            return TurnRefusal.SettlersFull;
        }

        return !CanPay(player, RecruitPrice(city, order)) ? TurnRefusal.CannotAfford
            // last, so that whatever else stands in the way is told first
            : units.ContainsKey(UnitType.Leader) && PicksLeader(player) && Picked(player, order) is null
                ? TurnRefusal.PickLeader
            : !BroughtFits(city, order) ? TurnRefusal.PickPiece
            : TurnRefusal.None;
    }

    /// <summary>Whether the player says which leader they recruit, rather than have one drawn.</summary>
    public bool PicksLeader(PlayerColor player) => !Variants.RandomLeaders && LeadersOf(player).Count > 0;

    // the leader the order names, when the player picks and that one is still to be had
    private Leader? Picked(PlayerColor player, RecruitOrder order) =>
        PicksLeader(player) && order.Leader is { } place && LeadersLeft(player).Contains(place)
            ? LeadersOf(player)[place].Leader
            : null;

    /// <summary>How many of the units of the type in the order have no figure left in the box.</summary>
    public int Short(RecruitOrder order, UnitType type)
    {
        var count = order.Units.GetValueOrDefault(type);
        return !LimitedPieces || type == UnitType.Leader || count <= 0
            ? 0
            : Math.Clamp(count + OnMap(Turn.Current, type) - Box.Count(Turn.Current, type), 0, count);
    }

    /// <summary>The fields a figure of the type can be brought to the city from, and how many from each.</summary>
    public IReadOnlyList<(HexCoord Field, int Count)> Spares(HexCoord city, UnitType type)
    {
        var home = type == UnitType.Ship ? PortSea(city) : city;
        return
        [
            .. _hexes.Where(h => h.Coord != home && h.Units.ContainsKey((Turn.Current, type)))
                .Select(h => (h.Coord, Count: Spare(h, type)))
                .Where(spare => spare.Count > 0),
        ];
    }

    // a ship leaves only where those aboard still have room on the ships that stay
    private int Spare(Hex hex, UnitType type)
    {
        var player = Turn.Current;
        var count = hex.Units.GetValueOrDefault((player, type));
        if (type != UnitType.Ship)
        {
            return count;
        }

        var aboard = hex.Units.Where(u => u.Key.Color == player && u.Key.Type != UnitType.Ship).Sum(u => u.Value);
        return Math.Max(0, count - (aboard + ShipRoom(player) - 1) / ShipRoom(player));
    }

    // exactly as many are brought as the box is short of, each from where there is one to spare
    private bool BroughtFits(HexCoord city, RecruitOrder order) =>
        Enum.GetValues<UnitType>().All(type =>
        {
            var from = (order.Brought ?? []).Where(b => b.Type == type).GroupBy(b => b.From).ToList();
            var lacking = Short(order, type);
            if (lacking == 0 || from.Sum(field => field.Count()) != lacking)
            {
                return lacking == 0 && from.Count == 0;
            }

            var spares = Spares(city, type).ToDictionary(s => s.Field, s => s.Count);
            return from.All(field => field.Count() <= spares.GetValueOrDefault(field.Key));
        });

    // the figures taken off the map for the recruiting, and with them what was noted of their turn
    private void Bring(IReadOnlyList<(UnitType Type, HexCoord From)> brought)
    {
        foreach (var (type, from) in brought)
        {
            TakeUnits(this[from], Turn.Current, type, 1);
            Forget(Turn.Moved, from, type);
            Forget(Turn.Tired, from, type);
            Forget(Turn.Wooded, from, type);
            Forget(Turn.OnPlains, from, type);
        }
    }

    // no more of the units of a field are noted than stand there
    private void Forget(List<UnitsAt> notes, HexCoord field, UnitType type)
    {
        var over = notes.Where(n => n.Field == field && n.Type == type).Sum(n => n.Count)
                   - this[field].Units.GetValueOrDefault((Turn.Current, type));
        for (var i = notes.Count - 1; i >= 0 && over > 0; i--)
        {
            if (notes[i].Field != field || notes[i].Type != type)
            {
                continue;
            }

            var gone = Math.Min(over, notes[i].Count);
            over -= gone;
            if (gone == notes[i].Count)
            {
                notes.RemoveAt(i);
            }
            else
            {
                notes[i] = notes[i] with { Count = notes[i].Count - gone };
            }
        }
    }

    public bool NationalismPays(RecruitOrder order) =>
        Uses(Turn.Current, Advance.Nationalism) && order.Units.Any(u => u.Value > 0 && u.Key != UnitType.Settler);

    /// <summary>
    /// The advance whose lack is one of the things that keep the unit from being recruited in the city: the one
    /// behind the building the unit asks for, while the city has no such building and nothing stands in for it.
    /// </summary>
    public Advance? MissingRecruitAdvance(HexCoord city, UnitType type)
    {
        var player = Turn.Current;
        CityElement? building = type switch
        {
            UnitType.Cavalry when !RidesFrom(player, city) => CityElement.Market,
            UnitType.Elephant when !RearsElephants(player, city) => CityElement.Market,
            UnitType.Ship => CityElement.Port,
            _ => null,
        };

        return building is { } needed && !this[city].CityElements.ContainsKey(needed)
                                      && needed.Requirement() is { } advance && !Uses(player, advance)
            ? advance
            : null;
    }

    private bool RidesFrom(PlayerColor player, HexCoord city) =>
        (Has(player, CivPower.MountedArchers) && this[city].CitySize == 1)
        || (Has(player, CivPower.Horsemanship) && this[city].CityElements.ContainsKey(CityElement.Fortress))
        || (Has(player, CivPower.Provinces) && Turn.Homes.TryGetValue(player, out var home)
            && Steps(home, city) >= ProvinceDistance);

    // the war beasts of Carthage anywhere, India in its forests, Persia next to the wastes
    private bool RearsElephants(PlayerColor player, HexCoord city) =>
        Has(player, CivPower.Warbeasts)
        || (Has(player, CivPower.IndianElephants) && this[city] is { Terrain: Terrain.Forest, IsBarren: false })
        || (Has(player, CivPower.Elephants) && city.Neighbours().Any(next =>
            Contains(next) && this[next] is { IsHidden: false } hex
            && (hex.IsBarren || hex.Terrain == Terrain.Wasteland)));

    private int OnMap(PlayerColor color, UnitType type) => _hexes.Sum(h => h.Units.GetValueOrDefault((color, type)));

    /// <summary>
    /// Recruits in the city. With medicine one of the resources just paid comes back, and with nationalism a new
    /// army or ship brings a token. A new leader is the one the order names, or with random leaders one drawn by lot.
    /// </summary>
    public bool Recruit(
        HexCoord city, RecruitOrder order, IReadOnlyDictionary<Resource, int> payment,
        Resource? medicine = null, Resource? nationalism = null, Random? draw = null, Activation? how = null)
    {
        var player = Turn.Current;
        if (CheckRecruit(city, order, how) != TurnRefusal.None
            || CheckPayment(player, RecruitPrice(city, order), payment) != TurnRefusal.None
            || !ExtrasFit(order, payment, medicine, nationalism, how))
        {
            return false;
        }

        var units = order.Units.Where(u => u.Value > 0).OrderBy(u => u.Key).ToList();
        List<object> recruits = [.. units.Select(u => Some(u.Value, u.Key))];
        var drawing = units.Any(u => u.Key == UnitType.Leader) && Variants.RandomLeaders
                                                                && LeadersOf(player).Count > 0;
        var picked = units.Any(u => u.Key == UnitType.Leader) && PicksLeader(player) ? order.Leader : null;
        var drafted = units.Any(u => (u.Key == UnitType.Infantry && order.InfantryForMood)
                                     || (u.Key == UnitType.Ship && order.ShipForMood));
        if (order.Card)
        {
            recruits.Add(new LogText(LogCode.ActionCard));
        }

        var names = LogText.List(LogCode.Commas, recruits);
        var brought = order.Brought ?? [];
        if (brought.Count > 0)
        {
            names = LogText.Concat(names, new(LogCode.BroughtFrom,
                LogText.List(LogCode.Commas, brought.Select(b => PlaceTag(b.From)))));
        }

        ActInCity(city, new(LogCode.Recruits, names), () =>
        {
            Pay(player, payment);
            Bring(brought);
            if (order.Card)
            {
                Mark(TurnPerk.Shogunate);
            }

            Turn.Recruits++;
            Turn.Drafts += (order.InfantryForMood && units.Any(u => u.Key == UnitType.Infantry) ? 1 : 0)
                           + (order.ShipForMood && units.Any(u => u.Key == UnitType.Ship) ? 1 : 0);
            Achieve(player, [ObjectiveGoal.Levy]);

            Muster(city, units);
            foreach (var gained in new[] { medicine, nationalism }.OfType<Resource>())
            {
                Gain(player, gained);
            }

            ReapRecruiting(city, drafted);
            TakeTheField(city, units);

            var drawn = drawing ? DrawLeader(player, draw ?? Random.Shared)
                : picked is { } place ? TakeLeader(player, place)
                : null;
            // Vercingetorix sends his recruits out around his city; asked after a new leader has been drawn
            if (IsWith(city, player, Leader.Vercingetorix))
            {
                Turn.Deploying.AddRange(units.Where(u => u.Key != UnitType.Ship)
                    .Select(u => new UnitsAt(city, u.Key, u.Value)));
            }

            LogText?[] notes =
            [
                drawn, order.Card ? Drawn(player, CivPower.Shogunate, CardKind.Action) : null,
            ];
            return notes.Any(n => n is not null) ? LogText.List(LogCode.Semicolons, notes.OfType<LogText>()) : null;
        }, how: how);

        // a drawn leader stays drawn
        if (drawing)
        {
            Seal();
        }

        return true;
    }

    // whether what comes on top of the recruiting is to be had, with tokens that are still free to go
    private bool ExtrasFit(
        RecruitOrder order, IReadOnlyDictionary<Resource, int> payment, Resource? medicine, Resource? nationalism,
        Activation? how)
    {
        var player = Turn.Current;
        // the token of the ballcourts is not to be spent twice
        var taken = payment.GetValueOrDefault(Resource.MoodToken)
                    + (HasWonder(player, Wonder.Arena) ? payment.GetValueOrDefault(Resource.CultureToken) : 0);
        if (how is { Enlarged: true } && taken >= Spendable(player, Resource.MoodToken))
        {
            return false;
        }

        if (medicine is { } back
            && (!Uses(player, Advance.Medicine) || back.IsToken() || payment.GetValueOrDefault(back) < 1))
        {
            return false;
        }

        return nationalism is not { } token || (token.IsToken() && NationalismPays(order));
    }

    // the recruits come to the city, the ships to its harbour; a new leader takes the place of the one before
    private void Muster(HexCoord city, List<KeyValuePair<UnitType, int>> units)
    {
        var player = Turn.Current;
        foreach (var (type, count) in units)
        {
            if (type == UnitType.Leader && FindLeader(player) is { } old)
            {
                TakeUnits(this[old], player, UnitType.Leader, 1);
                MournLeader(player);
            }

            var to = type == UnitType.Ship ? PortSea(city)!.Value : city;
            PutUnits(this[to], player, type, count);
        }
    }

    // what recruiting in this city brings besides the units
    private void ReapRecruiting(HexCoord city, bool drafted)
    {
        var player = Turn.Current;
        foreach (var bonus in Reaped(city, drafted, LeaderIn(city, player)))
        {
            Gain(player, bonus.Resource!.Value, bonus.Amount);
        }
    }

    // what recruits do as soon as they are there: ships may meet an enemy, riders and settlers may move on
    private void TakeTheField(HexCoord city, List<KeyValuePair<UnitType, int>> units)
    {
        var player = Turn.Current;
        if (units.Any(u => u.Key == UnitType.Ship) && PortSea(city) is { } sea)
        {
            if (EnemyAt(this[sea], player))
            {
                PayToll(sea, PactPartner(this[sea], player));
                Engage(sea, null);
            }
            else
            {
                OfferBoarding(sea, null, 0);
            }
        }

        if (Has(player, CivPower.MountedArchers))
        {
            Turn.Galloping.AddRange(units.Where(u => u.Key == UnitType.Cavalry && u.Value > 0)
                .Select(u => new UnitsAt(city, u.Key, u.Value)));
        }

        // settlers may spread out from the cities
        if (Has(player, CivPower.Sprawl) && units.Any(u => u.Key == UnitType.Settler))
        {
            Turn.Sprawling = true;
        }
    }

    private static LogText Some(int count, UnitType type) =>
        new(LogCode.Units, count, type);
}
