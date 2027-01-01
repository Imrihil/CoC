namespace CoC.Game;

// What a table is worth to a color, in victory points: the points on it, and what the color holds that may still
// become points, each thing counted by a weight of its own. There is a weight for the start of a game and one for
// its end, with every turn between them a blend of the two, and what only pays off later fades out in the last
// turns. The weights are set by play: see tools/BotArena, modes "breed" and "tune".
public sealed partial class CourtBrain
{
    /// <summary>The things a table is weighed by; the order is that of the weights.</summary>
    internal enum Feature
    {
        // what one collecting brings
        Harvest1, Harvest2, HarvestRest, FoodFields, Kinds,
        // the cities
        Cities, MoreCities, Sizes, CapitalSize, Happy, Angry, CapitalHappy, Room,
        // the store: the first few of a thing, and what is beyond them
        Food, MoreFood, Wood, Ore, MoreMaterials, Gold, MoreGold, Ideas, MoreIdeas, Mood, MoreMood, Culture,
        MoreCulture,
        // the advances
        Advances, AdvanceWorth, Groups, GroupsTwo, Government, Buildable,
        // the buildings, beside their points
        Academy, Port, Temple, Market, Obelisk, Observatory, Fortress,
        // the units
        Settlers, SettlerSpot, Army, ArmyNear, Ships, Leader,
        // the map
        Explored, Frontier,
        // the cards
        ActionCards, WonderCards, WonderNear, Wonders, ObjectiveCards, ObjectiveMet, ObjectiveNear,
        // a wonder raised, or within reach by the end of the next turn
        WonderInReach,
        // the others and what may happen
        Chooser, Prey, Rivals, RivalCities, BarbarianRoom, ExposedSettlers, Shortfall,
        // the share held of the advances that open the way to a held goal
        ObjectiveOpen,
        // the trade routes that bring goods every turn
        Routes,
        // how much of what the nearest wonder of a held card asks is already there
        WonderProgress,
    }

    internal static readonly int Features = Enum.GetValues<Feature>().Length;

    /// <summary>The features that do not fade at the end of a game: they are points, or cost them, at once.</summary>
    private static bool Lasts(Feature feature) =>
        feature is Feature.ObjectiveMet or Feature.ObjectiveNear or Feature.ObjectiveOpen
            or Feature.Rivals or Feature.RivalCities
            or Feature.Shortfall or Feature.ExposedSettlers or Feature.Prey
            // this counts the turns left for itself
            or Feature.WonderInReach;

    // ----- the weighing -----

    /// <summary>The turns a color still has after the one under way.</summary>
    internal static int TurnsLeft(GameState game) =>
        Math.Max(0, (game.LastAge - game.Age) * 3 + 3 - game.Round);

    /// <summary>What the table is worth to the color with these weights.</summary>
    internal static double Value(GameState game, PlayerColor color, Weights weights)
    {
        // nothing changes while a table is weighed: the sea routes are worked out once
        using var routes = game.KeepRoutes();
        Span<double> parts = stackalloc double[Features];
        Weigh(game, color, parts);
        var left = TurnsLeft(game);
        var early = Math.Min(1, left / 17.0);
        var fade = Math.Min(1, left / 4.0);
        double value = (double)game.Points(color);
        for (var at = 0; at < parts.Length; at++)
        {
            if (parts[at] != 0)
            {
                var weight = weights.Early[at] * early + weights.Late[at] * (1 - early);
                value += weight * parts[at] * (Lasts((Feature)at) ? 1 : fade);
            }
        }

        return value;
    }

    /// <summary>Fills in what of each feature the table has for the color.</summary>
    internal static void Weigh(GameState game, PlayerColor color, Span<double> parts)
    {
        parts.Clear();
        var table = new Table(game, color);
        Cities(table, parts);
        Store(table, parts);
        Learned(table, parts);
        Units(table, parts);
        if (game.Uses(color, Advance.TradeRoutes))
        {
            parts[(int)Feature.Routes] = game.Routes(color).All;
        }

        Explored(table, parts);
        Hand(table, parts);
        Others(table, parts);
        Plans(table, parts);
    }

    // what is read off the map once and asked for by several features
    private sealed class Table
    {
        public Table(GameState game, PlayerColor color)
        {
            (Game, Color) = (game, color);
            foreach (var hex in game.Hexes)
            {
                if (hex.CityOwner is { } owner)
                {
                    (owner == color ? Cities : TheirCities).Add(hex);
                }

                foreach (var (unit, count) in hex.Units)
                {
                    (unit.Color == color ? Mine : Theirs).Add((hex, unit.Color, unit.Type, count));
                }
            }

            Capital = Cities
                .OrderByDescending(city => city.CitySize).ThenBy(city => city.CityNumber)
                .FirstOrDefault();
        }

        public GameState Game { get; }

        public PlayerColor Color { get; }

        public List<Hex> Cities { get; } = [];

        public List<Hex> TheirCities { get; } = [];

        public List<(Hex Hex, PlayerColor Color, UnitType Type, int Count)> Mine { get; } = [];

        public List<(Hex Hex, PlayerColor Color, UnitType Type, int Count)> Theirs { get; } = [];

        public Hex? Capital { get; }
    }

    private static void Add(Span<double> parts, Feature feature, double amount) => parts[(int)feature] += amount;

    private static void Cities(Table table, Span<double> parts)
    {
        var (game, color) = (table.Game, table.Color);
        List<int> harvests = [];
        HashSet<HexCoord> food = [];
        var kinds = 0;
        foreach (var city in table.Cities)
        {
            harvests.Add(Harvest(game, color, city.Coord));
            foreach (var next in city.Coord.Neighbours())
            {
                if (!game.Contains(next) || game[next] is var hex && !Gives(game, color, city.Coord, hex))
                {
                    continue;
                }

                var yields = game[next].Terrain switch
                {
                    Terrain.Forest => 2,
                    Terrain.Mountains => 4,
                    _ => 1,
                };
                kinds |= yields;
                if (yields == 1)
                {
                    food.Add(next);
                }
            }

            var mood = city.Mood;
            if (mood == Mood.Happy)
            {
                Add(parts, Feature.Happy, city.CitySize);
            }
            else if (mood == Mood.Angry)
            {
                Add(parts, Feature.Angry, city.CitySize);
            }

            foreach (var (element, owner) in city.CityElements)
            {
                Feature? building = owner != color ? null : element switch
                {
                    CityElement.Academy => Feature.Academy,
                    CityElement.Port => Feature.Port,
                    CityElement.Temple => Feature.Temple,
                    CityElement.Market => Feature.Market,
                    CityElement.Obelisk => Feature.Obelisk,
                    CityElement.Observatory => Feature.Observatory,
                    CityElement.Fortress => Feature.Fortress,
                    _ => null,
                };
                if (building is { } feature)
                {
                    Add(parts, feature, 1);
                }
            }
        }

        harvests.Sort();
        harvests.Reverse();
        Add(parts, Feature.Harvest1, harvests.Count > 0 ? harvests[0] : 0);
        Add(parts, Feature.Harvest2, harvests.Count > 1 ? harvests[1] : 0);
        Add(parts, Feature.HarvestRest, Math.Min(6, harvests.Skip(2).Sum()));
        Add(parts, Feature.FoodFields, Math.Min(4, food.Count));
        Add(parts, Feature.Kinds, int.PopCount(kinds));
        var count = table.Cities.Count;
        Add(parts, Feature.Cities, Math.Min(3, count));
        Add(parts, Feature.MoreCities, Math.Clamp(count - 3, 0, 4));
        Add(parts, Feature.Sizes, table.Cities.Sum(city => city.CitySize - 1));
        if (table.Capital is { } capital)
        {
            Add(parts, Feature.CapitalSize, capital.CitySize);
            // the two biggest cities are the ones to keep happy
            var second = table.Cities.Where(city => city != capital).Select(city => city.CitySize).DefaultIfEmpty(0).Max();
            Add(parts, Feature.CapitalHappy, (capital.Mood == Mood.Happy ? 1 : 0)
                                             + (table.Cities.Any(city => city != capital && city.CitySize == second
                                                                         && city.Mood == Mood.Happy) ? 0.6 : 0));
            var room = 0;
            foreach (var next in capital.Coord.Neighbours())
            {
                if (game.Contains(next) && Gives(game, color, capital.Coord, game[next]))
                {
                    room++;
                }
            }

            Add(parts, Feature.Room, Math.Min(FieldsLeft, room));
        }
    }

    private static readonly (Resource Resource, int First, Feature Low, Feature Beyond)[] Stored =
    [
        (Resource.Food, 2, Feature.Food, Feature.MoreFood),
        (Resource.Wood, 3, Feature.Wood, Feature.MoreMaterials),
        (Resource.Ore, 3, Feature.Ore, Feature.MoreMaterials),
        (Resource.Gold, 3, Feature.Gold, Feature.MoreGold),
        (Resource.Ideas, 4, Feature.Ideas, Feature.MoreIdeas),
        (Resource.MoodToken, 4, Feature.Mood, Feature.MoreMood),
        (Resource.CultureToken, 4, Feature.Culture, Feature.MoreCulture),
    ];

    private static void Store(Table table, Span<double> parts)
    {
        foreach (var (resource, first, low, beyond) in Stored)
        {
            var amount = table.Game.Amount(table.Color, resource);
            Add(parts, low, Math.Min(amount, first));
            Add(parts, beyond, Math.Max(0, amount - first));
        }
    }

    private static void Learned(Table table, Span<double> parts)
    {
        var (game, color) = (table.Game, table.Color);
        Span<int> groups = stackalloc int[32];
        foreach (var advance in EveryAdvance)
        {
            if (!game.HasAdvance(color, advance))
            {
                continue;
            }

            Add(parts, Feature.Advances, 1);
            Add(parts, Feature.AdvanceWorth, Worth(table, advance));
            groups[(int)advance.Group()]++;
            if (advance.Group().IsGovernment())
            {
                parts[(int)Feature.Government] = 1;
            }
        }

        foreach (var held in groups)
        {
            Add(parts, Feature.Groups, held > 0 ? 1 : 0);
            Add(parts, Feature.GroupsTwo, held > 1 ? 1 : 0);
        }

        foreach (var element in Buildings)
        {
            if (element.Requirement() is { } needed && game.HasAdvance(color, needed))
            {
                Add(parts, Feature.Buildable, 1);
            }
        }
    }

    private static readonly Advance[] EveryAdvance = Enum.GetValues<Advance>();

    private static readonly CityElement[] Buildings = Enum.GetValues<CityElement>();

    // what an advance does beside its half a point, in a rough measure of its own, from 0 to 3
    private static double Worth(Table table, Advance advance) => advance switch
    {
        Advance.Storage or Advance.PublicEducation or Advance.Math => 2,
        Advance.Writing or Advance.Philosophy => 2.5,
        Advance.Engineering => 2.5,
        Advance.Sanitation => 2,
        Advance.Irrigation => 1.5,
        Advance.Husbandry or Advance.Roads => 1,
        Advance.Fishing => table.Cities.Any(city => OnCoast(table.Game, city.Coord)) ? 2 : 0.5,
        Advance.Navigation or Advance.Warships or Advance.Cartography => 0.6,
        Advance.FreeEducation => 1,
        Advance.Tactics => 2,
        Advance.SiegeCraft or Advance.SteelWeapons => 1.2,
        Advance.Draft => 1,
        Advance.Myths => 1.2,
        Advance.Rituals => 1.5,
        Advance.Priesthood or Advance.StateReligion => 1.5,
        Advance.Bartering or Advance.TradeRoutes => 1.2,
        Advance.Taxes or Advance.Currency => 1.5,
        Advance.Arts or Advance.Sports => 1,
        Advance.Monuments or Advance.Theatre => 0.8,
        Advance.Astronomy or Advance.Medicine or Advance.Metallurgy => 1.2,
        Advance.FreeEconomy => 1.8,
        _ => 1,
    };

    private static bool OnCoast(GameState game, HexCoord city)
    {
        foreach (var next in city.Neighbours())
        {
            if (game.Contains(next) && game[next].Terrain == Terrain.Water && !game[next].IsFaceDown)
            {
                return true;
            }
        }

        return false;
    }

    private static void Units(Table table, Span<double> parts)
    {
        var (game, color) = (table.Game, table.Color);
        var (settlers, army, ships, near) = (0, 0, 0, 0);
        List<HexCoord> settling = [];
        foreach (var (hex, _, type, count) in table.Mine)
        {
            switch (type)
            {
                case UnitType.Settler:
                    settlers += count;
                    if (settling.Count < 2)
                    {
                        settling.Add(hex.Coord);
                    }

                    break;
                case UnitType.Ship:
                    ships += count;
                    break;
                default:
                    army += count;
                    if (type == UnitType.Leader)
                    {
                        parts[(int)Feature.Leader] = 1;
                    }

                    if (table.TheirCities.Any(city => city.Coord.Apart(hex.Coord) <= 2)
                        || table.Theirs.Any(their => their.Type.IsMilitary() && their.Hex.Coord.Apart(hex.Coord) <= 2))
                    {
                        near += count;
                    }

                    break;
            }
        }

        Add(parts, Feature.Settlers, Math.Min(2, settlers));
        Add(parts, Feature.SettlerSpot, Spots(table, settling));
        Add(parts, Feature.Army, Math.Min(8, army));
        Add(parts, Feature.ArmyNear, Math.Min(4, near));
        Add(parts, Feature.Ships, Math.Min(3, ships));
        foreach (var (hex, _, type, count) in table.Mine)
        {
            if (type == UnitType.Settler && hex.CityOwner != color
                && table.Theirs.Any(their => their.Type.IsMilitary() && their.Hex.Coord.Apart(hex.Coord) <= 1))
            {
                Add(parts, Feature.ExposedSettlers, count);
            }
        }
    }

    // the places the settlers could found, each counted once: the better one first, then what it leaves the other
    private static double Spots(Table table, List<HexCoord> settlers)
    {
        if (settlers.Count == 0)
        {
            return 0;
        }

        var first = Spot(table, settlers[0], null);
        if (settlers.Count == 1)
        {
            return first.Value;
        }

        var second = Spot(table, settlers[1], null);
        var (best, other) = second.Value > first.Value ? (second, settlers[0]) : (first, settlers[1]);
        return best.Value + Spot(table, other, best.Site).Value;
    }

    // how good the best place for a city is that a settler on the field could soon reach, from 0 to 1, and where it is.
    // A city already counted on for another settler takes the fields beside it
    private static (double Value, HexCoord? Site) Spot(Table table, HexCoord from, HexCoord? taken)
    {
        var (game, color) = (table.Game, table.Color);
        double best = 0;
        HexCoord? site = null;
        for (var apart = 0; apart <= 3; apart++)
        foreach (var coord in Ring(from, apart))
        {
            if (!game.Contains(coord) || game[coord] is var hex && (!hex.IsLand || hex.IsFaceDown || hex.IsBarren
                    || hex.CityElements.Count > 0 || hex.Terrain == Terrain.Wasteland)
                // a site the rules of play leave be is none to walk to
                || taken is { } other && coord.Apart(other) <= 1
                || Crowds(game, color, coord) || Barren(game, color, coord, taken))
            {
                continue;
            }

            var fields = 0.0;
            foreach (var next in Ring(coord, 1))
            {
                if (!game.Contains(next))
                {
                    continue;
                }

                var field = game[next];
                if (field.IsFaceDown)
                {
                    fields += 0.4;
                }
                else if (Gives(game, color, coord, field)
                         && !table.Cities.Any(city => city.Coord.Apart(next) <= 1)
                         && !(taken is { } planned && planned.Apart(next) <= 1))
                {
                    fields += field.Terrain == Terrain.Plain ? 1.2 : 1;
                }
            }

            var value = Math.Min(1, fields / 4) / (1 + 0.6 * apart);
            if (value > best)
            {
                (best, site) = (value, coord);
            }
        }

        return (best, site);
    }

    private static void Explored(Table table, Span<double> parts)
    {
        var game = table.Game;
        HashSet<HexCoord> seen = [];
        foreach (var city in table.Cities)
        {
            for (var apart = 0; apart <= 2; apart++)
            {
                foreach (var coord in Ring(city.Coord, apart))
                {
                    if (game.Contains(coord) && game[coord] is { IsFaceDown: false, IsLand: true, IsStartTile: false })
                    {
                        seen.Add(coord);
                    }
                }
            }
        }

        Add(parts, Feature.Explored, Math.Min(12, seen.Count) / 4.0);
        if (game.Hexes.Any(hex => hex.IsFaceDown))
        {
            var frontier = 0;
            foreach (var (hex, _, type, count) in table.Mine)
            {
                if (type == UnitType.Settler && hex.CityOwner != table.Color
                    && hex.Coord.Neighbours().Any(next => game.Contains(next) && game[next].IsFaceDown))
                {
                    frontier += count;
                }
            }

            Add(parts, Feature.Frontier, Math.Min(2, frontier));
        }
    }

    private static void Hand(Table table, Span<double> parts)
    {
        var (game, color) = (table.Game, table.Color);
        if (game.Cards is not { } cards)
        {
            return;
        }

        foreach (var card in game.InHand(color, cards.Hand(color)))
        {
            switch (card.Kind)
            {
                case CardKind.Action:
                    Add(parts, Feature.ActionCards, parts[(int)Feature.ActionCards] < 5 ? 1 : 0);
                    break;
                case CardKind.Wonder:
                    Add(parts, Feature.WonderCards, parts[(int)Feature.WonderCards] < 2 ? 1 : 0);
                    var near = (game.HasAdvance(color, Advances.WonderBuilding) ? 0.5 : 0)
                               + Math.Min(6, game.Amount(color, Resource.CultureToken)) / 12.0
                               + (table.Cities.Any(city => city.Mood == Mood.Happy && city.CitySize >= 2) ? 0.25 : 0);
                    parts[(int)Feature.WonderNear] = Math.Max(parts[(int)Feature.WonderNear], near);
                    break;
                case CardKind.Objective:
                    Add(parts, Feature.ObjectiveCards, 1);
                    var (met, close) = Objective(table, card);
                    if (met)
                    {
                        Add(parts, Feature.ObjectiveMet, parts[(int)Feature.ObjectiveMet] < 3 ? 1 : 0);
                    }
                    else
                    {
                        Add(parts, Feature.ObjectiveNear, close);
                        Add(parts, Feature.ObjectiveOpen,
                            Math.Max(Opened(table, card.Goal), Opened(table, card.BottomGoal)));
                    }

                    break;
            }
        }
    }

    // whether one of the two goals of the card is met as the table stands, and how near the nearer one is otherwise
    private static (bool Met, double Close) Objective(Table table, Card card)
    {
        double close = 0;
        foreach (var goal in new[] { card.Goal, card.BottomGoal })
        {
            if (goal is not { } asked)
            {
                continue;
            }

            if (table.Game.Meets(table.Color, asked))
            {
                return (true, 0);
            }

            close = Math.Max(close, Nearness(table, asked));
        }

        return (false, close);
    }

    // some goals show no way at all until a building or a unit stands, though the advance that lets it be made is
    // most of the way there; and a form of government asks for two advances before its own group can be begun
    private static double Opened(Table table, ObjectiveGoal? goal)
    {
        var (game, color) = (table.Game, table.Color);
        double Held(Advance advance) =>
            ((game.HasAdvance(color, advance.Group().Top()) ? 1 : 0) + (game.HasAdvance(color, advance) ? 1 : 0)) / 2.0;
        return goal switch
        {
            ObjectiveGoal.Government => new[] { AdvanceGroup.Democracy, AdvanceGroup.Autocracy, AdvanceGroup.Theocracy }
                .Max(group => Held(group.Requirement()!.Value)),
            ObjectiveGoal.Educated => Held(CityElement.Academy.Requirement()!.Value),
            ObjectiveGoal.CoastalCulture or ObjectiveGoal.GreatFleet => Held(CityElement.Port.Requirement()!.Value),
            ObjectiveGoal.Religious => Held(CityElement.Temple.Requirement()!.Value),
            ObjectiveGoal.Fortified => Held(CityElement.Fortress.Requirement()!.Value),
            ObjectiveGoal.Scientists => Held(CityElement.Observatory.Requirement()!.Value),
            ObjectiveGoal.Commercial or ObjectiveGoal.Ivory or ObjectiveGoal.Horsemen =>
                Held(CityElement.Market.Requirement()!.Value),
            _ => 0,
        };
    }

    private static double Nearness(Table table, ObjectiveGoal goal)
    {
        var (game, color) = (table.Game, table.Color);
        double Group(AdvanceGroup group) =>
            group.All().Count(advance => game.HasAdvance(color, advance)) / (double)CoC.Game.Advances.PerGroup;
        double Units(UnitType type) => table.Mine.Where(unit => unit.Type == type).Sum(unit => unit.Count);
        double Stored(Resource resource) => game.Amount(color, resource) / 5.0;
        var near = goal switch
        {
            ObjectiveGoal.WellSupplied => (Math.Min(3, game.Amount(color, Resource.Food))
                                           + Math.Min(3, game.Amount(color, Resource.Ore))
                                           + Math.Min(3, game.Amount(color, Resource.Wood))) / 9.0,
            ObjectiveGoal.Merchant => Group(AdvanceGroup.Economy),
            ObjectiveGoal.CityArchitect => Group(AdvanceGroup.Construction),
            ObjectiveGoal.Enlightened => Group(AdvanceGroup.Education),
            ObjectiveGoal.Militarized => Group(AdvanceGroup.Warfare),
            ObjectiveGoal.Culture => Group(AdvanceGroup.Culture),
            ObjectiveGoal.Science => Group(AdvanceGroup.Science),
            ObjectiveGoal.Sailor => Group(AdvanceGroup.Seafaring),
            ObjectiveGoal.Civilisation => table.Cities.Count / 6.0,
            ObjectiveGoal.Dominion => table.Cities.Count / 5.0,
            ObjectiveGoal.Happy => table.Cities.Count(city => city.Mood == Mood.Happy) / 4.0,
            ObjectiveGoal.Developed => EveryAdvance.Count(advance => game.HasAdvance(color, advance)) / 8.0,
            ObjectiveGoal.Balanced => Enum.GetValues<AdvanceGroup>()
                .Count(group => group.All().Any(advance => game.HasAdvance(color, advance))) / 9.0,
            ObjectiveGoal.Educated => Ahead(table, CityElement.Academy),
            ObjectiveGoal.CoastalCulture => Ahead(table, CityElement.Port),
            ObjectiveGoal.Religious => Ahead(table, CityElement.Temple),
            ObjectiveGoal.Fortified => Ahead(table, CityElement.Fortress),
            ObjectiveGoal.Scientists => Ahead(table, CityElement.Observatory),
            ObjectiveGoal.Commercial => Ahead(table, CityElement.Market),
            ObjectiveGoal.Diverse => table.Cities
                .SelectMany(city => city.CityElements
                    .Where(one => one.Key != CityElement.Settlement && one.Value == color).Select(one => one.Key))
                .Distinct().Count() / 4.0,
            ObjectiveGoal.Citadel => table.Cities.Select(city => city.CitySize).DefaultIfEmpty(0).Max() / 5.0,
            ObjectiveGoal.ArmyInReadiness => table.Cities.Count(city => Soldiers(city, color) > 0) / 4.0,
            ObjectiveGoal.MilitaryMight => table.Mine.Where(unit => unit.Type != UnitType.Settler)
                .Sum(unit => unit.Count) / 12.0,
            ObjectiveGoal.Ivory => Units(UnitType.Elephant) / 3.0,
            ObjectiveGoal.Horsemen => Units(UnitType.Cavalry) / 3.0,
            ObjectiveGoal.GreatFleet => Units(UnitType.Ship) / 4.0,
            ObjectiveGoal.Ideas => Stored(Resource.Ideas),
            ObjectiveGoal.Rich => Stored(Resource.Gold),
            ObjectiveGoal.OreDeposits => Stored(Resource.Ore),
            ObjectiveGoal.Timber => Stored(Resource.Wood),
            ObjectiveGoal.Granary => Stored(Resource.Food),
            ObjectiveGoal.Government => new[] { AdvanceGroup.Democracy, AdvanceGroup.Autocracy, AdvanceGroup.Theocracy }
                .Max(Group),
            ObjectiveGoal.Colony => game.Turn.Homes.TryGetValue(color, out var home)
                ? table.Cities.Select(city => GameState.Steps(home, city.Coord)).DefaultIfEmpty(0).Max() / 5.0
                : 0,
            ObjectiveGoal.GreatArmy => Math.Clamp(1 - 0.25 * (TheirArmy(table) + 4 - OwnArmy(table)), 0, 1),
            ObjectiveGoal.Threat => table.Mine
                .Where(unit => unit.Type != UnitType.Settler && unit.Type != UnitType.Ship && unit.Hex.IsLand
                               && table.TheirCities.Any(city => city.CityOwner != PlayerColor.Barbarians
                                                                && city.Coord.Apart(unit.Hex.Coord) == 1))
                .Sum(unit => unit.Count) / 4.0,
            ObjectiveGoal.Consulates => table.TheirCities.Count(city => city.CityOwner != PlayerColor.Barbarians
                                        && city.CityElements.Any(one =>
                                            one.Value == color && one.Key != CityElement.Settlement)) / 2.0,
            _ => 0.3,
        };
        return Math.Min(1, near);
    }

    // the military units a color has on the map, and the most any other player has
    private static int OwnArmy(Table table) => table.Mine.Where(unit => unit.Type.IsMilitary()).Sum(unit => unit.Count);

    private static int TheirArmy(Table table) => table.Theirs
        .Where(unit => unit.Type.IsMilitary() && unit.Color != PlayerColor.Barbarians)
        .GroupBy(unit => unit.Color).Select(owned => owned.Sum(unit => unit.Count)).DefaultIfEmpty(0).Max();

    // how near one is to having more cities with such a building than any other player
    private static double Ahead(Table table, CityElement element)
    {
        var mine = table.Cities.Count(city =>
            city.CityElements.TryGetValue(element, out var owner) && owner == table.Color);
        var theirs = table.TheirCities.GroupBy(city => city.CityOwner)
            .Select(owned => owned.Count(city => city.CityElements.ContainsKey(element))).DefaultIfEmpty(0).Max();
        return Math.Clamp(1 - 0.4 * (theirs + 1 - mine), 0, 1);
    }

    private static void Others(Table table, Span<double> parts)
    {
        var (game, color) = (table.Game, table.Color);
        double best = 0, cities = 0;
        var rivals = 0;
        foreach (var other in game.Players)
        {
            if (other == color || other == PlayerColor.Barbarians)
            {
                continue;
            }

            rivals++;
            best = Math.Max(best, (double)game.Points(other));
        }

        foreach (var city in table.TheirCities)
        {
            if (city.CityOwner != PlayerColor.Barbarians)
            {
                cities += city.CitySize;
            }
        }

        // a wonder raised keeps giving what its card says, beside the points
        foreach (var hex in game.Hexes)
        {
            foreach (var wonder in hex.Wonders)
            {
                if (wonder.Color == color)
                {
                    Add(parts, Feature.Wonders, 1);
                }
            }
        }

        parts[(int)Feature.Rivals] = -best;
        parts[(int)Feature.RivalCities] = rivals == 0 ? 0 : -cities / rivals;
        parts[(int)Feature.BarbarianRoom] = BarbariansAtTheGate(table) ? -1 : 0;
        parts[(int)Feature.Shortfall] = -Shortfall(game, color);
        parts[(int)Feature.Chooser] = Say(game, color);
        parts[(int)Feature.Prey] = Prey(table);
    }

    // the best an army of the color could take from where it stands, weighed by the chance of taking it
    private static double Prey(Table table)
    {
        var (game, color) = (table.Game, table.Color);
        if (TurnsLeft(game) == 0)
        {
            return 0;
        }

        double best = 0;
        foreach (var from in table.Mine.Where(unit => unit.Type.IsMilitary()).Select(unit => unit.Hex).Distinct())
        {
            foreach (var next in from.Coord.Neighbours())
            {
                if (!game.Contains(next))
                {
                    continue;
                }

                var target = game[next];
                if (!target.IsLand)
                {
                    continue;
                }

                var city = target.CityOwner is { } owner && owner != color;
                if (!city && !target.Units.Keys.Any(unit => unit.Color != color && unit.Type.IsMilitary()))
                {
                    continue;
                }

                var attack = from.Units.Where(u => u.Key.Color == color && u.Key.Type.IsMilitary())
                    .Select(u => KeyValuePair.Create(u.Key.Type, u.Value));
                var defence = target.Units.Where(u => u.Key.Color != color && u.Key.Type.IsMilitary())
                    .Select(u => KeyValuePair.Create(u.Key.Type, u.Value));
                var fortress = city && target.CityElements.ContainsKey(CityElement.Fortress);
                var chance = BattleOdds.Of(BattleOdds.Force.Of(attack), BattleOdds.Force.Of(defence), fortress).Win;
                var worth = city ? target.CitySize + target.Wonders.Count * 2.0 : 0.5;
                best = Math.Max(best, chance * worth);
            }
        }

        return best;
    }
}
