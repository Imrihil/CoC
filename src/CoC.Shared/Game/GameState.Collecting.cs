namespace CoC.Game;

// what a city collects from the fields around it
public sealed partial class GameState
{
    /// <summary>How many fields two steps away the player can still collect from this turn.</summary>
    public int FarFields => FarFieldsOf(Turn.Current);

    internal int FarFieldsOf(PlayerColor player) =>
        !Uses(player, Advance.Husbandry) || (player == Turn.Current && Turn.Used.Contains(TurnPerk.Husbandry)) ? 0
        : Uses(player, Advance.Roads) ? 2
        : 1;

    internal static int Steps(HexCoord from, HexCoord to)
    {
        // in cube coordinates of the odd-r layout the distance is the largest difference
        static (int Q, int R) Axial(HexCoord c) => (c.Column - (c.Row - (c.Row & 1)) / 2, c.Row);
        var (a, b) = (Axial(from), Axial(to));
        var (q, r) = (a.Q - b.Q, a.R - b.R);
        return (Math.Abs(q) + Math.Abs(r) + Math.Abs(q + r)) / 2;
    }

    /// <summary>
    /// What the city can collect from the field: nothing from an unexplored one, a barren one, one with enemies or
    /// another city, a sea field by pirates, or one too far away. The tribute of the Aztecs takes from the cities of
    /// others too.
    /// </summary>
    public IReadOnlyList<Resource> Yields(HexCoord city, HexCoord field) => Yields(city, field, Turn.Current);

    // the same for the city of any color, whether or not it is its turn
    internal IReadOnlyList<Resource> Yields(HexCoord city, HexCoord field, PlayerColor player)
    {
        if (!Contains(field))
        {
            return [];
        }

        var hex = this[field];
        var steps = Steps(city, field);
        if (!hex.IsField || hex.IsHidden || hex.IsBarren || steps > 2)
        {
            return [];
        }

        if (field != city && hex.CityOwner is { } owner)
        {
            if (owner == player || !Has(player, CivPower.Tribute))
            {
                return [];
            }

            var tribute = Grows(city, field, player);
            return owner == PlayerColor.Barbarians && Has(player, CivPower.Captives)
                                                   && Amount(player, Resource.Captive) < CaptiveLimit
                                                   && BarbarianGuard(field) is not null
                ? [.. tribute, Resource.Captive]
                : tribute;
        }

        return hex.Units.Keys.Any(unit => unit.Color != player) || (steps == 2 && (!hex.IsLand || FarFieldsOf(player) == 0))
            ? []
            : Grows(city, field, player);
    }

    // what the terrain of the field gives the city
    private List<Resource> Grows(HexCoord city, HexCoord field, PlayerColor player) => this[field].Terrain switch
    {
        // the great gardens take anything from a plain
        Terrain.Plain when HoldsWonder(city, Wonder.Gardens) =>
            [Resource.Food, Resource.Wood, Resource.Ore, Resource.Gold, Resource.Ideas],
        Terrain.Plain => [Resource.Food],
        // what the field gives of itself is picked first
        Terrain.Mountains when Has(player, CivPower.Terracing) => [Resource.Ore, Resource.Food, Resource.Wood],
        Terrain.Mountains => [Resource.Ore],
        Terrain.Forest => [Resource.Wood],
        Terrain.Wasteland when Has(player, CivPower.FloodPlains) => [Resource.Food, Resource.Wood],
        Terrain.Wasteland => Uses(player, Advance.Irrigation) ? [Resource.Food] : [],
        Terrain.Water => IsBlockedByPirates(field) ? [] : SeaYields(city, player),
        _ => [],
    };

    private UnitType? BarbarianGuard(HexCoord field) =>
        this[field].Units.Keys.Where(u => u.Color == PlayerColor.Barbarians && u.Type.IsMilitary())
            .Select(u => (UnitType?)u.Type)
            .FirstOrDefault();

    // two steps away for husbandry to pay for; what the tribute takes from another city is not counted
    private bool IsFar(HexCoord city, HexCoord field) =>
        Steps(city, field) == 2 && !(field != city && this[field].HasSettlement);

    // the rice paddies: a food more for up to two plains with settlers of the player outside a city
    private int RiceBonus(HexCoord city, IReadOnlyList<Harvest> picks) =>
        Math.Min(2, picks.Count(p => IsPaddy(city, p.Field)));

    /// <summary>Whether collecting from the field brings the food of the rice paddies on top.</summary>
    public bool IsPaddy(HexCoord city, HexCoord field) =>
        Has(Turn.Current, CivPower.RicePaddies) && field != city
        && this[field] is { Terrain: Terrain.Plain, HasSettlement: false } hex
        && hex.Units.ContainsKey((Turn.Current, UnitType.Settler));

    private List<Resource> SeaYields(HexCoord city, PlayerColor player)
    {
        List<Resource> yields = Uses(player, Advance.Fishing) ? [Resource.Food] : [];
        if (this[city].CityElements.ContainsKey(CityElement.Port))
        {
            // gold is picked first, being worth the most
            yields.Insert(0, Resource.Gold);
            yields.Add(Resource.MoodToken);
        }

        return yields;
    }

    /// <summary>What the fields around the city give between them, in the order of the supply.</summary>
    public IReadOnlyList<Resource> Gatherable(HexCoord city) =>
        [.. Sources(city).SelectMany(field => Yields(city, field)).Distinct().Order()];

    /// <summary>The fields the city can collect something from.</summary>
    public IReadOnlyList<HexCoord> Sources(HexCoord city) =>
        [.. _hexes.Where(hex => Yields(city, hex.Coord).Count > 0).Select(hex => hex.Coord)];

    public TurnRefusal CheckCollect(
        HexCoord city, IReadOnlyList<Harvest> picks, bool freeEconomy = false, Activation? how = null,
        bool smelt = false, Card? card = null)
    {
        if (card is not null)
        {
            if (!Harvests(card))
            {
                return TurnRefusal.NotNow;
            }

            if (CheckPlayNow(card) is var play && play != TurnRefusal.None)
            {
                return play;
            }
        }

        var royal = how is { Royal: true };
        if (CheckActivate(city, freeEconomy, royal) is var activate && activate != TurnRefusal.None)
        {
            return activate;
        }

        if (CheckWay(city, how) is var way && way != TurnRefusal.None)
        {
            return way;
        }

        if (royal && CheckRoyal(city, CityTask.Collect, new Dictionary<Resource, int>()) is var fee
            && fee != TurnRefusal.None)
        {
            return fee;
        }

        // the fees of free economy, the ballcourts and a leader are all of mood: there has to be enough for them all
        var fees = (freeEconomy ? Fee(Ability.FreeEconomy) : Price.Free)
                   + (how is { Enlarged: true } ? TokenPrice(Resource.MoodToken, 1) : Price.Free)
                   + (royal ? RoyalFee(city, CityTask.Collect)! : Price.Free);
        if (!CanPay(Turn.Current, fees))
        {
            return TurnRefusal.CannotAfford;
        }

        // the collecting of free economy is the only one of its turn
        if (!freeEconomy && Turn.Used.Contains(TurnPerk.FreeEconomy))
        {
            return TurnRefusal.OnlyCollect;
        }

        if (picks.Count == 0)
        {
            return TurnRefusal.NothingChosen;
        }

        var seasonal = card?.Effect == CardEffect.SeasonalHarvest;
        if (picks.Count > HarvestLimit(city, how, card)
            || picks.Count(p => !this[p.Field].IsLand) > 1
            || picks.Where(p => IsFar(city, p.Field)).Select(p => p.Field).Distinct().Count() > FarFields
            || picks.Count(p => p.Resource == Resource.Captive) > CaptiveLimit - Amount(Turn.Current, Resource.Captive))
        {
            return TurnRefusal.TooMany;
        }

        if (picks.GroupBy(p => p.Field).Any(field => field.Count() > 1
                && (!seasonal || !this[field.Key].IsLand || field.Any(p => p.Resource == Resource.Captive)))
            || picks.Any(p => !Yields(city, p.Field).Contains(p.Resource)))
        {
            return TurnRefusal.WrongField;
        }

        return Fits(picks, smelt) ? TurnRefusal.None : TurnRefusal.OverLimit;
    }

    /// <summary>What the picks come to in the supply: with metallurgy one ore of them as gold, if so asked.</summary>
    public IReadOnlyDictionary<Resource, int> Taken(IReadOnlyList<Harvest> picks, bool smelt)
    {
        var taken = picks.GroupBy(p => p.Resource).ToDictionary(group => group.Key, group => group.Count());
        if (smelt && CanSmelt(picks))
        {
            taken[Resource.Ore]--;
            taken[Resource.Gold] = taken.GetValueOrDefault(Resource.Gold) + 1;
        }

        return taken;
    }

    // whether there is somewhere to keep all that is taken from the fields; what comes on top of them, such as the
    // food of the canals, is not asked about and is lost when there is no room
    private bool Fits(IReadOnlyList<Harvest> picks, bool smelt) =>
        Taken(picks, smelt).All(t => t.Value == 0
                                     || Amount(Turn.Current, t.Key) + t.Value
                                     <= (Limit(Turn.Current, t.Key) ?? int.MaxValue));

    /// <summary>Whether the picks can all be kept, with the help of metallurgy or without.</summary>
    public bool HasRoomFor(IReadOnlyList<Harvest> picks) => Fits(picks, smelt: false) || Fits(picks, smelt: true);

    /// <summary>Whether metallurgy can turn one of the ores being collected into gold: two or more are needed.</summary>
    public bool CanSmelt(IReadOnlyList<Harvest> picks) =>
        Uses(Turn.Current, Advance.Metallurgy) && picks.Count(p => p.Resource == Resource.Ore) >= 2;

    /// <summary>How many fields the city can collect from, with what the card being played adds.</summary>
    public int HarvestLimit(HexCoord city, Activation? how, Card? card) =>
        Capacity(city, how) + (card?.Effect == CardEffect.BigHarvest ? HarvestMore : 0);

    /// <summary>Why smelting cannot be chosen or let be: only one of the ore and the gold has room.</summary>
    public TurnRefusal CheckSmeltChoice(IReadOnlyList<Harvest> picks) =>
        Smelts(picks, keepOre: true) ? TurnRefusal.OreWontFit
        : Smelts(picks, keepOre: false) ? TurnRefusal.None
        : TurnRefusal.GoldWontFit;

    /// <summary>
    /// Whether one of the ores of the picks comes as gold: where the gold can be kept, unless the ore is asked for and
    /// can be kept too.
    /// </summary>
    public bool Smelts(IReadOnlyList<Harvest> picks, bool keepOre) =>
        CanSmelt(picks) && Fits(picks, smelt: true) && !(keepOre && Fits(picks, smelt: false));

    public bool Collect(HexCoord city, IReadOnlyList<Harvest> picks, bool freeEconomy = false, bool smelt = false,
        Activation? how = null, Card? card = null)
    {
        if (CheckCollect(city, picks, freeEconomy, how, smelt, card) != TurnRefusal.None
            || (smelt && !CanSmelt(picks)))
        {
            return false;
        }

        var die = Subterfuge(card);
        if (die == true)
        {
            CallOff(card!);
            return true;
        }

        var player = Turn.Current;
        var far = picks.Any(p => IsFar(city, p.Field));
        LogText collects = new(LogCode.Collects);
        if (card is not null)
        {
            collects = new(LogCode.Dots, new LogText(LogCode.CardTag, CardText(card.Id, card.Name)), collects);
        }

        ActInCity(city, collects, () =>
        {
            if (card is not null)
            {
                Turn.Played.Add(new PlayedCard(player, card.Id));
            }

            if (freeEconomy)
            {
                PayFee(Ability.FreeEconomy);
                Mark(TurnPerk.FreeEconomy);
            }

            if (how is { Royal: true })
            {
                PayRoyal(RoyalFee(city, CityTask.Collect)!);
            }

            Mark(TurnPerk.Collected);
            var bonuses = CollectBonuses(city, picks);
            var smelted = smelt;
            foreach (var pick in picks)
            {
                // a captive is taken out of the barbarians of the field instead of what it gives
                if (pick.Resource == Resource.Captive && BarbarianGuard(pick.Field) is { } guard)
                {
                    TakeUnits(this[pick.Field], PlayerColor.Barbarians, guard, 1);
                }

                var gold = smelted && pick.Resource == Resource.Ore;
                smelted &= !gold;
                Gain(player, gold ? Resource.Gold : pick.Resource);
            }

            foreach (var bonus in bonuses)
            {
                Gain(player, bonus.Resource!.Value, bonus.Amount);
                if (bonus.Once is { } perk)
                {
                    Mark(perk);
                }
            }

            if (far)
            {
                Turn.Used.Add(TurnPerk.Husbandry);
            }

            return null;
        }, freeEconomy ? Ability.FreeEconomy : null, how, how is { Royal: true });
        if (die is not null)
        {
            Seal();
        }

        return true;
    }
}
