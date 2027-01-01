namespace CoC.Game;

/// <summary>
/// Trade routes at the start of a turn, waiting for the player to say what they bring and whose markets are paid: all
/// the routes there are, or only those through no market. Of those, so many are with barbarians.
/// </summary>
public sealed record TradeOffer(
    int All, int Free, List<PlayerColor> Paid, int AllBarbarian = 0, int FreeBarbarian = 0);

/// <summary>The way of a trade route, from the unit carrying it to the city it reaches.</summary>
public sealed record TradeRoute(HexCoord From, HexCoord To);

/// <summary>What the routes are to bring, so many of them each resource, and whose markets are paid for.</summary>
public sealed record TradeChoice(IReadOnlyDictionary<Resource, int> Goods, IReadOnlyList<PlayerColor> Paid)
{
    public int Routes => Goods.Values.Sum();

    public int Of(Resource good) => Goods.GetValueOrDefault(good);
}

/// <summary>What stands against a choice of trade.</summary>
public enum TradeProblem
{
    None,
    TooManyRoutes,
    NoRoom,
    PaidTooMany,
    Unpaid,
    FoodOnly,
    NoInfluence,
}

/// <summary>
/// Trade routes: at the start of their turn a player gets a food for every settler or ship that reaches an enemy city
/// two fields away, one city to a unit and one unit to a city. Pirates block the routes and the collecting at sea.
/// Some civilizations trade with more units, farther, or for other things.
/// </summary>
public sealed partial class GameState
{
    public const int TradeRouteLimit = 4;
    public const int TradeReach = 2;

    // the routes the alphabet lets bring culture or ideas
    private const int AlphabetRoutes = 2;

    // how far the cedars and dyes of Phoenicia travel, to cities on the coast
    private const int CedarsReach = 3;

    public TradeOffer? TradeOffer => Turn.Trade;

    private bool HasPirates(HexCoord coord) => PirateShips(this[coord]) > 0 && !Tamed(this[coord]);

    /// <summary>A sea field with pirates on it or next to it on the water.</summary>
    private bool IsBlockedByPirates(HexCoord coord) =>
        this[coord].Terrain == Terrain.Water
        && (HasPirates(coord)
            || coord.Neighbours().Any(next => Contains(next) && this[next].Terrain == Terrain.Water && HasPirates(next)));

    // the fields a route from here gets to, over explored fields and clear of pirates
    private HashSet<HexCoord> RouteFields(HexCoord from, int far = TradeReach)
    {
        var reached = new HashSet<HexCoord>();
        if (IsBlockedByPirates(from))
        {
            return reached;
        }

        List<HexCoord> front = [from];
        reached.Add(from);
        for (var step = 0; step < far; step++)
        {
            front =
            [
                .. front.SelectMany(at => at.Neighbours())
                    .Where(next => Contains(next) && this[next] is { IsField: true, IsHidden: false }
                                   && !IsBlockedByPirates(next) && reached.Add(next)),
            ];
        }

        return reached;
    }

    private PlayerColor OwnerOf(HexCoord city) => this[city].CityElements[CityElement.Settlement];

    // the units that can each carry a route, with what they reach, and whether Hiram or Pygmalion is with them
    private List<(HexCoord At, HashSet<HexCoord> Reach, bool Hiram, bool Pygmalion, bool Ship)> Traders(
        PlayerColor player)
    {
        var found = new List<(HexCoord, HashSet<HexCoord>, bool, bool, bool)>();
        var cedars = Has(player, CivPower.Cedars);
        foreach (var hex in _hexes)
        {
            var at = hex.Coord;
            var settlers = hex.Units.GetValueOrDefault((player, UnitType.Settler));
            var ships = hex.Units.GetValueOrDefault((player, UnitType.Ship)) + Followers(hex, player);
            // India's elephants carry goods too, unless they stand in an angry city
            var elephants = Has(player, CivPower.IndianElephants) && hex.CityOwner == player && hex.Mood != Mood.Angry
                ? hex.Units.GetValueOrDefault((player, UnitType.Elephant))
                : 0;
            // the Huns' raiders let no settler trade that has no escort
            if (settlers > 0 && !hex.HasSettlement && !hex.Units.ContainsKey((player, UnitType.Leader))
                && IsHarried(at, player))
            {
                settlers = 0;
            }

            var port = cedars && hex.CityElements.TryGetValue(CityElement.Port, out var owner) && owner == player
                       && hex.CityOwner == player;
            if (settlers + ships + elephants == 0 && !port)
            {
                continue;
            }

            var reach = RouteFields(at);
            var coast = cedars && (ships > 0 || port)
                ? RouteFields(at, CedarsReach).Where(c => SeasNextTo(c).Count > 0).ToHashSet()
                : [];
            var hiram = IsWith(at, player, Leader.Hiram);
            var pygmalion = IsWith(at, player, Leader.Pygmalion);

            for (var i = 0; i < settlers + elephants; i++)
            {
                found.Add((at, reach, hiram && i < settlers, pygmalion && i < settlers, false));
            }

            if (ships > 0)
            {
                HashSet<HexCoord> sailed = [.. reach, .. coast];
                for (var i = 0; i < ships; i++)
                {
                    found.Add((at, sailed, hiram, pygmalion, true));
                }
            }

            if (port)
            {
                found.Add((at, coast, false, false, false));
            }
        }

        return found;
    }

    // as many routes as the units and these cities make, at most the limit
    private static int Matching(List<HashSet<HexCoord>> units, HashSet<HexCoord> cities, int limit)
    {
        var taken = new Dictionary<HexCoord, int>();

        bool Place(int unit, HashSet<HexCoord> seen)
        {
            foreach (var city in units[unit].Where(cities.Contains))
            {
                if (seen.Add(city) && (!taken.TryGetValue(city, out var other) || Place(other, seen)))
                {
                    taken[city] = unit;
                    return true;
                }
            }

            return false;
        }

        var count = Enumerable.Range(0, units.Count).Count(unit => Place(unit, []));
        return Math.Min(count, limit);
    }

    // the cities a route of the player can go to
    private List<HexCoord> TradeCities(PlayerColor player)
    {
        var tribal = Has(player, CivPower.TribalTrade);
        return
        [
            .. _hexes
                .Where(h => h.Mood != Mood.Angry
                            && h.CityOwner is { } owner
                            && owner != player && (owner != PlayerColor.Barbarians || tribal))
                .Select(h => h.Coord),
        ];
    }

    /// <summary>How many cities a route of the player from the field could go to.</summary>
    public int TradeCitiesWithin(PlayerColor player, HexCoord from)
    {
        var reach = RouteFields(from);
        return TradeCities(player).Count(reach.Contains);
    }

    // how many of the routes ships could carry
    private int ShipRoutes(PlayerColor player) =>
        Matching([.. Traders(player).Where(t => t.Ship).Select(t => t.Reach)], [.. TradeCities(player)],
            TradeRouteLimit);

    /// <summary>
    /// The routes the player could use now: how many at most, how many without paying anybody for a market, and who
    /// would be paid for the most.
    /// </summary>
    public TradeOffer Routes(PlayerColor player)
    {
        var traders = Traders(player);
        List<HashSet<HexCoord>> units = [.. traders.Select(t => t.Reach)];
        var cities = TradeCities(player);
        var markets = cities.Where(HasMarket).ToList();
        var owners = markets.Select(OwnerOf).Distinct().ToList();

        // Hiram's unit carries a route over the limit
        var limit = TradeRouteLimit + (traders.Any(t => t.Hiram && t.Reach.Overlaps(cities)) ? 1 : 0);

        // those with barbarians bring food only, so they are counted apart and are the first over the limit
        (int All, int Barbarian) Count(List<PlayerColor> paid)
        {
            var open = cities.Where(c => !markets.Contains(c) || paid.Contains(OwnerOf(c))).ToList();
            var all = Matching(units, [.. open], limit);
            var rich = Matching(units, [.. open.Where(c => OwnerOf(c) != PlayerColor.Barbarians)], limit);
            return (all, all - rich);
        }

        // every choice of whom to pay, the cheapest first
        var choices = Enumerable.Range(0, 1 << owners.Count)
            .Select(bits => owners.Where((_, i) => (bits & (1 << i)) != 0).ToList())
            .OrderBy(paid => paid.Count)
            .Select(paid => (Paid: paid, Count: Count(paid)))
            .ToList();
        var most = choices.Max(c => c.Count.All);
        var best = choices.First(c => c.Count.All == most);
        return new TradeOffer(most, choices[0].Count.All, best.Paid, best.Count.Barbarian, choices[0].Count.Barbarian);
    }

    /// <summary>Routes wait for the player's choice, and nothing else is done before it.</summary>
    public bool TradePending => Turn.Trade is not null && Turn.Stage == GameStage.Turns && Phase == GamePhase.Play;

    /// <summary>What a route can bring at all, gold first.</summary>
    public static readonly IReadOnlyList<Resource> TradeGoods =
        [Resource.Gold, Resource.Food, Resource.MoodToken, Resource.CultureToken, Resource.Ideas];

    /// <summary>How much of the resource a route brings.</summary>
    public static int TradeWorth(Resource good) => good == Resource.Ideas ? 2 : 1;

    /// <summary>Whether routes of the current player can bring the resource at all, room for it or not.</summary>
    public bool TradeBrings(Resource good)
    {
        var player = Turn.Current;
        return good switch
        {
            Resource.Food => true,
            Resource.Gold => Uses(player, Advance.Currency),
            Resource.MoodToken => Has(player, CivPower.Prosperity),
            Resource.CultureToken => Has(player, CivPower.Alphabet) || Has(player, CivPower.Prosperity),
            Resource.Ideas => Has(player, CivPower.Alphabet),
            _ => false,
        };
    }

    /// <summary>The most routes that can bring the resource to the current player, as far as the stores go.</summary>
    public int TradeMost(Resource good)
    {
        if (!TradeBrings(good))
        {
            return 0;
        }

        var player = Turn.Current;
        var room = Limit(player, good) is { } limit ? Math.Max(0, limit - Amount(player, good)) : int.MaxValue;
        return good switch
        {
            Resource.CultureToken when Has(player, CivPower.Alphabet) => AlphabetRoutes,
            // a route brings two ideas, the second of which may find no room
            Resource.Ideas => Math.Min(AlphabetRoutes, room / 2 + room % 2),
            _ => room,
        };
    }

    /// <summary>The opponents a route of the current player can go to.</summary>
    public IReadOnlyList<PlayerColor> TradePartners => Partners(markets: false);

    /// <summary>Those of them with a market in reach, who get a gold when a route goes there.</summary>
    public IReadOnlyList<PlayerColor> TradeMarkets => Partners(markets: true);

    /// <summary>The fewest opponents to pay for so many routes.</summary>
    public int TradeToll(int routes) => CheapestPaid(routes)?.Count ?? 0;

    /// <summary>Whether one more route of the choice could bring the resource.</summary>
    public bool CanTradeMore(TradeChoice choice, Resource good) =>
        choice.Routes < Routes(Turn.Current).All && choice.Of(good) < TradeMost(good)
        && !(good is Resource.CultureToken or Resource.Ideas && Has(Turn.Current, CivPower.Alphabet)
             && choice.Of(Resource.CultureToken) + choice.Of(Resource.Ideas) >= AlphabetRoutes);

    public TradeProblem CheckTrade(TradeChoice choice)
    {
        var player = Turn.Current;
        var routes = choice.Routes;
        if (choice.Goods.Values.Any(count => count < 0) || routes > Routes(player).All)
        {
            return TradeProblem.TooManyRoutes;
        }

        if (choice.Goods.Any(good => good.Value > TradeMost(good.Key))
            || (Has(player, CivPower.Alphabet)
                && choice.Of(Resource.CultureToken) + choice.Of(Resource.Ideas) > AlphabetRoutes))
        {
            return TradeProblem.NoRoom;
        }

        if (choice.Paid.Count > routes)
        {
            return TradeProblem.PaidTooMany;
        }

        var plan = Plan(player, choice.Paid, routes);
        if (plan is null || plan.Count < routes)
        {
            return TradeProblem.Unpaid;
        }

        if (routes - choice.Of(Resource.Food) > plan.Count(route => OwnerOf(route.To) != PlayerColor.Barbarians))
        {
            return TradeProblem.FoodOnly;
        }

        return Has(player, CivPower.Prosperity)
               && choice.Of(Resource.CultureToken) > plan.Count(route => Cultured(route.To, player))
            ? TradeProblem.NoInfluence
            : TradeProblem.None;
    }

    /// <summary>The ways the routes of the choice take.</summary>
    public IReadOnlyList<TradeRoute> TradeRoutesOf(TradeChoice choice) =>
        Plan(Turn.Current, choice.Paid, choice.Routes) ?? [];

    /// <summary>
    /// The choice offered at first: every route that fits the stores, gold before food, with no more opponents paid than
    /// that takes. Without paying, only the routes through no market.
    /// </summary>
    public TradeChoice SuggestTrade(bool pay = true)
    {
        var player = Turn.Current;
        var routes = Routes(player);
        var most = pay ? routes.All : routes.Free;
        while (true)
        {
            var paid = CheapestPaid(most) ?? [];
            var plan = Plan(player, paid, most) ?? [];
            var goods = new Dictionary<Resource, int>();
            var left = plan.Count;
            // barbarians bring food and nothing else
            var foreign = plan.Count(route => OwnerOf(route.To) != PlayerColor.Barbarians);
            foreach (var good in TradeGoods)
            {
                var count = Math.Min(left, TradeMost(good));
                if (good != Resource.Food)
                {
                    count = Math.Min(count, foreign);
                }

                if (good == Resource.CultureToken && Has(player, CivPower.Prosperity))
                {
                    count = Math.Min(count, plan.Count(route => Cultured(route.To, player)));
                }

                if (good == Resource.Ideas)
                {
                    count = Math.Min(count, AlphabetRoutes - goods.GetValueOrDefault(Resource.CultureToken));
                }

                if (count <= 0)
                {
                    continue;
                }

                goods[good] = count;
                left -= count;
                foreign -= good == Resource.Food ? 0 : count;
            }

            var total = goods.Values.Sum();
            if (total == most || !pay)
            {
                return new TradeChoice(goods, paid);
            }

            // fewer fit than could go, and fewer may have to be paid for
            most = total;
        }
    }

    // a market somebody is paid at: neither the barbarians nor an IBO, who keeps no gold, have anything of it
    private bool HasMarket(HexCoord city) =>
        this[city].CityElements.ContainsKey(CityElement.Market)
        && OwnerOf(city) is var owner && owner != PlayerColor.Barbarians && !IsIbo(owner);

    private bool Cultured(HexCoord city, PlayerColor player) => this[city].CityElements.Values.Contains(player);

    private IReadOnlyList<PlayerColor> Partners(bool markets)
    {
        var traders = Traders(Turn.Current);
        return
        [
            .. TradeCities(Turn.Current)
                .Where(city => traders.Any(t => t.Reach.Contains(city)) && (!markets || HasMarket(city)))
                .Select(OwnerOf)
                .Where(owner => owner != PlayerColor.Barbarians && !IsIbo(owner))
                .Distinct()
                .Order(),
        ];
    }

    private List<PlayerColor>? CheapestPaid(int routes)
    {
        var owners = TradeMarkets;
        return Enumerable.Range(0, 1 << owners.Count)
            .Select(bits => owners.Where((_, i) => (bits & (1 << i)) != 0).ToList())
            .OrderBy(paid => paid.Count)
            .FirstOrDefault(paid => Plan(Turn.Current, paid, routes)?.Count >= routes);
    }

    // the ways of at most so many routes with these opponents paid, a market of each of them among the cities reached;
    // null when that cannot be. The cities most wanted come first and are the last to be left out
    private List<TradeRoute>? Plan(PlayerColor player, IReadOnlyList<PlayerColor> paid, int most)
    {
        if (most < paid.Count)
        {
            return null;
        }

        var traders = Traders(player);
        var cities = TradeCities(player);
        var open = cities
            .Where(c => !HasMarket(c) || paid.Contains(OwnerOf(c)))
            .OrderBy(c => OwnerOf(c) == PlayerColor.Barbarians)
            .ThenBy(c => !Cultured(c, player))
            .ToList();

        // a market of each opponent paid, in every way there is to pick them
        List<List<HexCoord>> picks = [[]];
        foreach (var owner in paid)
        {
            picks =
            [
                .. from pick in picks
                   from city in open.Where(c => HasMarket(c) && OwnerOf(c) == owner)
                   select (List<HexCoord>)[.. pick, city],
            ];
        }

        var limit = TradeRouteLimit + (traders.Any(t => t.Hiram && t.Reach.Overlaps(cities)) ? 1 : 0);
        List<TradeRoute>? best = null;
        var bestWorth = (0, 0, 0);
        foreach (var pick in picks)
        {
            var carried = new Dictionary<int, HexCoord>();

            // finds the city a unit, moving others to different cities where that frees one
            bool Place(HexCoord city, HashSet<int> seen)
            {
                for (var unit = 0; unit < traders.Count; unit++)
                {
                    if (traders[unit].Reach.Contains(city) && seen.Add(unit)
                        && (!carried.TryGetValue(unit, out var other) || Place(other, seen)))
                    {
                        carried[unit] = city;
                        return true;
                    }
                }

                return false;
            }

            if (!pick.All(city => Place(city, [])))
            {
                continue;
            }

            foreach (var city in open.Except(pick))
            {
                Place(city, []);
            }

            List<TradeRoute> found =
            [
                .. carried.OrderByDescending(c => pick.Contains(c.Value))
                    .ThenBy(c => open.IndexOf(c.Value))
                    .Take(Math.Min(most, limit))
                    .Select(c => new TradeRoute(traders[c.Key].At, c.Value)),
            ];
            var worth = (found.Count, found.Count(r => OwnerOf(r.To) != PlayerColor.Barbarians),
                found.Count(r => Cultured(r.To, player)));
            if (best is null || worth.CompareTo(bestWorth) > 0)
            {
                (best, bestWorth) = (found, worth);
            }
        }

        return best;
    }

    // what the routes bring, and a gold for every opponent paid for a market
    private void CollectTrade(TradeChoice choice)
    {
        var routes = choice.Routes;
        var player = Turn.Current;
        if (routes <= 0 || Plan(player, choice.Paid, routes) is not { } plan)
        {
            return;
        }

        var stock = StockOf(player);
        foreach (var (good, count) in choice.Goods.Where(g => g.Value > 0))
        {
            Gain(player, good, count * TradeWorth(good));
        }

        Write(player, null, new(LogCode.TradeRoutes, Advance.TradeRoutes, routes), Changes(player, stock),
            extra: true);
        foreach (var owner in choice.Paid)
        {
            var had = StockOf(owner);
            Gain(owner, Resource.Gold);
            Write(owner, null, new(LogCode.ForTradeRoute, CityElement.Market), Changes(owner, had));
        }

        if (Traders(player).Any(t => t.Pygmalion && plan.Any(r => t.Reach.Contains(r.To))))
        {
            Offer(player, new(LogCode.PygmalionRoute), new ResourceChange(Resource.Gold, 1),
                new ResourceChange(Resource.CultureToken, 1));
        }

        Maraud(player);
    }

    // the routes that pay nobody, as suggested; what does not fit the stores is lost on the way, counted as food
    private void CollectUnasked()
    {
        var choice = SuggestTrade(pay: false);
        var goods = choice.Goods.ToDictionary();
        var lost = Routes(Turn.Current).Free - choice.Routes;
        if (lost > 0)
        {
            goods[Resource.Food] = goods.GetValueOrDefault(Resource.Food) + lost;
        }

        CollectTrade(choice with { Goods = goods });
    }

    // the Vikings' marauders: every opponent with a city next to a trading ship loses a resource of their choice
    private void Maraud(PlayerColor player)
    {
        if (!Has(player, CivPower.Marauders))
        {
            return;
        }

        var raided = _hexes
            .Where(h => h.Units.ContainsKey((player, UnitType.Ship)) && !IsBlockedByPirates(h.Coord))
            .SelectMany(h => h.Coord.Neighbours())
            .Where(c => Contains(c) && this[c].Mood != Mood.Angry && this[c].HasSettlement)
            .Select(OwnerOf)
            .Where(owner => owner != player && owner != PlayerColor.Barbarians)
            .Distinct()
            .ToList();
        foreach (var ibo in raided.Where(IsIbo).ToList())
        {
            MaraudedIbo(ibo);
            raided.Remove(ibo);
        }

        foreach (var owner in raided)
        {
            OfferLoss(owner, new(LogCode.MaraudersLose));
        }
    }

    // what comes with a turn as it begins
    private void BeginTurn()
    {
        // the actions events took when there were none left
        while (Turn.Owing.Remove(Turn.Current))
        {
            Turn.Lost.Add(Turn.Current);
        }

        if (IsIbo(Turn.Current))
        {
            MarketsByTheIbo(Turn.Current);
            return;
        }

        // the bankers of Persia, before the trade routes
        if (Has(Turn.Current, CivPower.Banking) && Amount(Turn.Current, Resource.Gold) > 0)
        {
            Offer(Turn.Current, new(LogCode.Banking), new ResourceChange(Resource.Gold, 1),
                new ResourceChange(Resource.CultureToken, 1));
        }

        if (!HasAdvance(Turn.Current, Advance.TradeRoutes))
        {
            return;
        }

        UseTradeRoutes();
    }

    // the routes of the current player come in at once where there is nothing to choose, else they are offered
    private void UseTradeRoutes()
    {
        // one offer at a time: the next is made when this one is answered
        if (Turn.Trade is not null)
        {
            Turn.TradesAgain++;
            return;
        }

        var routes = Routes(Turn.Current);
        if (routes.All > routes.Free
            || (routes.All > routes.AllBarbarian && TradeGoods.Count(good => TradeMost(good) > 0) > 1)
            || LibraryMayHelpTrade(routes))
        {
            Turn.Trade = routes;
        }
        else
        {
            CollectUnasked();
        }
    }

    // a choice not made by the end of the turn pays nobody
    private void SettleTrade()
    {
        if (Turn.Trade is not null)
        {
            Turn.Trade = null;
            for (var i = 0; i <= Turn.TradesAgain; i++)
            {
                CollectUnasked();
            }
        }

        Turn.TradesAgain = 0;
    }

    /// <summary>Uses the routes on offer as chosen.</summary>
    public bool TakeTrade(TradeChoice choice)
    {
        if (!TradePending || CheckTrade(choice) != TradeProblem.None)
        {
            return false;
        }

        Keep(() =>
        {
            Turn.Trade = null;
            CollectTrade(choice);
            if (Turn.TradesAgain > 0)
            {
                Turn.TradesAgain--;
                UseTradeRoutes();
            }
        });
        return true;
    }
}
