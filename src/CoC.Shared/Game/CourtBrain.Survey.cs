namespace CoC.Game;

// How the court bot reads the position of a color: figures it is to set its aims by. They are worked out from what lies
// open on the table and, only where the asker may see them, from the color's own cards. They are estimates: goods are
// counted in what a collecting brings as things stand, an action is one of the six of a turn, and a figure there is no
// telling of is null.
public sealed partial class CourtBrain
{
    /// <summary>The stock taken of one color.</summary>
    /// <param name="Aims">The objectives and wonders in hand; null where the asker may not see the cards.</param>
    public sealed record Survey(
        Tempo Tempo,
        Economy Economy,
        Standing Standing,
        IReadOnlyList<Peril> Perils,
        IReadOnlyList<Removal> Removals,
        Conquest? Conquest,
        IReadOnlyList<Aim>? Aims);

    /// <param name="TurnsLeft">The turns the color still has, the one under way included.</param>
    /// <param name="Free">The abilities that give an action on top of the three, paid for with a token.</param>
    /// <param name="Affordable">How many of them the tokens at hand pay for.</param>
    /// <param name="Routes">The trade routes, and with them the goods that come by themselves every turn.</param>
    /// <param name="FreeRoutes">Those of them that pass no market of another, which is paid for.</param>
    public sealed record Tempo(
        int TurnsLeft, IReadOnlyList<Ability> Free, int Affordable, int Routes, int FreeRoutes);

    /// <param name="Best">The most of each resource one collecting can bring.</param>
    /// <param name="Action">The most goods one collecting can bring.</param>
    /// <param name="Turn">The most a whole turn can, no city activated twice, taxes counted as one action.</param>
    public sealed record Economy(IReadOnlyDictionary<Resource, int> Best, int Action, int Turn);

    /// <param name="Sites">Places a city could well be founded, up to three steps from the color's cities and settlers.</param>
    /// <param name="Tokens">The mood and culture tokens put up for the say on who starts the next age.</param>
    public sealed record Standing(int Cities, int Happy, int Angry, int Sites, int Tokens, int RivalTokens);

    private static readonly Resource[] Collectable =
        [Resource.Food, Resource.Wood, Resource.Ore, Resource.Gold, Resource.Ideas];

    /// <summary>
    /// Takes stock of the color. Nothing is made or changed; with <paramref name="cards"/> the objectives and wonders
    /// in hand are looked at too.
    /// </summary>
    public static Survey Read(GameState game, PlayerColor color, bool cards)
    {
        var table = new Table(game, color);
        var economy = Harvests(table);
        var perils = Perils(table);
        return new(
            Pace(table),
            economy,
            Place(table),
            perils,
            Removals(table, economy, perils),
            Target(table, economy),
            cards ? Aims(table, economy) : null);
    }

    private static Tempo Pace(Table table)
    {
        var (game, color) = (table.Game, table.Color);
        List<Ability> free =
        [
            .. new[] { Ability.Voting, Ability.Arts, Ability.FreeEconomy }
                .Where(ability => game.Uses(color, GameState.AdvanceOf(ability)!.Value)),
        ];
        // voting and free economy ask for a mood token each, arts for a culture one
        var affordable = Math.Min(free.Count(ability => ability != Ability.Arts), game.Amount(color, Resource.MoodToken))
                         + (free.Contains(Ability.Arts) && game.Amount(color, Resource.CultureToken) > 0 ? 1 : 0);
        var routes = game.Uses(color, Advance.TradeRoutes) ? game.Routes(color) : null;
        // the turn of this round is still to be counted where the color has it under way or ahead
        var now = game.Stage == GameStage.Turns
                  && (color == game.CurrentPlayer || !Before(game, color, game.CurrentPlayer));
        return new(TurnsLeft(game) + (now ? 1 : 0), free, affordable, routes?.All ?? 0, routes?.Free ?? 0);
    }

    // what one collecting in the city can bring: of each kind at most, and in all
    private static (int[] Of, int All) Brings(GameState game, PlayerColor color, HexCoord city)
    {
        var (near, far, sea) = (new int[Collectable.Length], new int[Collectable.Length], new bool[Collectable.Length]);
        int nearAll = 0, farAll = 0;
        var seaAny = false;
        for (var apart = 0; apart <= 2; apart++)
        {
            foreach (var coord in Ring(city, apart))
            {
                if (!game.Contains(coord) || game.Yields(city, coord, color) is not { Count: > 0 } yields)
                {
                    continue;
                }

                var water = !game[coord].IsLand;
                for (var i = 0; i < Collectable.Length; i++)
                {
                    if (!yields.Contains(Collectable[i]))
                    {
                        continue;
                    }

                    // of the sea one field is worked, however many there are
                    if (water)
                    {
                        sea[i] = true;
                    }
                    else if (apart == 2)
                    {
                        far[i]++;
                    }
                    else
                    {
                        near[i]++;
                    }
                }

                if (water)
                {
                    seaAny = true;
                }
                else if (apart == 2)
                {
                    farAll++;
                }
                else
                {
                    nearAll++;
                }
            }
        }

        var limit = game.FarFieldsOf(color);
        var room = game.Capacity(city);
        int Sum(int close, bool water, int distant) =>
            Math.Min(room, close + (water ? 1 : 0) + Math.Min(limit, distant));
        return (
            [.. Enumerable.Range(0, Collectable.Length).Select(i => Sum(near[i], sea[i], far[i]))],
            Sum(nearAll, seaAny, farAll));
    }

    private static Economy Harvests(Table table)
    {
        var (game, color) = (table.Game, table.Color);
        var cities = table.Cities.Select(city => Brings(game, color, city.Coord)).ToList();
        var best = Enumerable.Range(0, Collectable.Length).ToDictionary(
            i => Collectable[i], i => cities.Select(city => city.Of[i]).DefaultIfEmpty(0).Max());
        var actions = cities.Select(city => city.All).ToList();
        if (game.Uses(color, Advance.Taxes) && game.Amount(color, Resource.MoodToken) > 0)
        {
            actions.Add(table.Cities.Count);
        }

        return new(
            best,
            cities.Select(city => city.All).DefaultIfEmpty(0).Max(),
            actions.OrderByDescending(brought => brought).Take(GameState.ActionsPerTurn).Sum());
    }

    // whether a city is worth founding on the field, by the rules the bot holds to
    private static bool Foundable(GameState game, PlayerColor color, HexCoord coord) =>
        game.Contains(coord)
        && game[coord] is { IsLand: true, IsFaceDown: false, IsBarren: false, CityElements.Count: 0 } hex
        && hex.Terrain != Terrain.Wasteland
        && !hex.Units.Keys.Any(unit => unit.Color != color)
        && !Crowds(game, color, coord)
        && !Barren(game, color, coord);

    private static Standing Place(Table table)
    {
        var (game, color) = (table.Game, table.Color);
        var from = table.Cities.Select(city => city.Coord)
            .Concat(table.Mine.Where(unit => unit.Type == UnitType.Settler).Select(unit => unit.Hex.Coord));
        var sites = from
            .SelectMany(start => Enumerable.Range(1, 3).SelectMany(apart => Ring(start, apart)))
            .Distinct()
            .Count(coord => Foundable(game, color, coord));
        var rival = game.Players.Where(other => other != color && other != PlayerColor.Barbarians)
            .Select(game.Bid).DefaultIfEmpty(0).Max();
        return new(
            table.Cities.Count,
            table.Cities.Count(city => city.Mood == Mood.Happy),
            table.Cities.Count(city => city.Mood == Mood.Angry),
            sites,
            game.Bid(color),
            rival);
    }

    // ----- the prices, in actions -----

    // the actions of collecting that bring what the stock is short of; gold stands in for all but culture and mood.
    // Null where no city brings what is missing
    private static int? Gathering(Table table, Economy economy, params (Resource Resource, int Amount)[] asked)
    {
        var (game, color) = (table.Game, table.Color);
        var gold = game.Amount(color, Resource.Gold);
        var actions = 0;
        foreach (var (resource, amount) in asked)
        {
            var short_ = amount - game.Amount(color, resource);
            if (resource != Resource.Gold)
            {
                var spared = Math.Clamp(short_, 0, gold);
                (short_, gold) = (short_ - spared, gold - spared);
            }

            if (short_ <= 0)
            {
                continue;
            }

            var brought = economy.Best.GetValueOrDefault(resource);
            if (brought == 0)
            {
                return null;
            }

            actions += (short_ + brought - 1) / brought;
        }

        return actions;
    }

    // what so many units of a kind take in goods, as a list to be gathered
    private static (Resource Resource, int Amount)[] Goods(UnitType type, int count) => type switch
    {
        UnitType.Settler or UnitType.Elephant => [(Resource.Food, 2 * count)],
        UnitType.Infantry => [(Resource.Food, count), (Resource.Ore, count)],
        UnitType.Cavalry => [(Resource.Food, count), (Resource.Wood, count)],
        UnitType.Ship => [(Resource.Wood, 2 * count)],
        _ => [(Resource.CultureToken, count), (Resource.MoodToken, count)],
    };

    // the actions that bring so many units more: the recruiting, and the collecting for them
    private static int? Raising(Table table, Economy economy, UnitType type, int count)
    {
        if (count <= 0)
        {
            return 0;
        }

        // a city raises as many at once as it may work fields
        var most = table.Cities.Select(city => table.Game.Capacity(city.Coord)).DefaultIfEmpty(0).Max();
        return most == 0 || Gathering(table, economy, Goods(type, count)) is not { } gathering
            ? null
            : (count + most - 1) / most + gathering;
    }

    // the actions that bring the advance, with the one before it where that is missing too: each is bought for two
    private static int? Studying(Table table, Economy economy, int advances)
    {
        if (advances <= 0)
        {
            return 0;
        }

        var (game, color) = (table.Game, table.Color);
        // ideas, gold and food all pay for one
        var short_ = 2 * advances - game.Amount(color, Resource.Ideas) - game.Amount(color, Resource.Gold)
                     - game.Amount(color, Resource.Food);
        if (short_ <= 0)
        {
            return advances;
        }

        var brought = Math.Max(economy.Best.GetValueOrDefault(Resource.Food), economy.Best.GetValueOrDefault(Resource.Ideas));
        return brought == 0 ? null : advances + (short_ + brought - 1) / brought;
    }
}
