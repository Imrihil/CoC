namespace CoC.Game;

// The actions that the objectives and wonders in hand still ask for: the buildings, units, cities, moves and advances
// that are missing, and the collecting that pays for them. It is a low estimate that leaves out what may stand in the
// way; a goal that a battle gives is counted up to being able to fight it, and one that hangs on others is not counted.
public sealed partial class CourtBrain
{
    /// <param name="Name">The half of the objective card, or the wonder.</param>
    /// <param name="Goal">Null for a wonder.</param>
    /// <param name="Actions">Null where there is no telling, or no way to it as things stand.</param>
    /// <param name="Battle">The actions only bring the chance of it: a battle has yet to be won.</param>
    public sealed record Aim(string Name, ObjectiveGoal? Goal, int? Actions, bool Battle = false);

    private static List<Aim> Aims(Table table, Economy economy)
    {
        var (game, color) = (table.Game, table.Color);
        if (game.Cards is not { } deck)
        {
            return [];
        }

        var hand = game.InHand(color, deck.Hand(color)).ToList();
        var aims = new List<Aim>();
        foreach (var card in hand.Where(card => card.Kind == CardKind.Objective && !game.LiesInFront(color, card.Id)))
        {
            if (card.Goal is { } goal)
            {
                aims.Add(Toward(table, economy, card.Name, goal));
            }

            if (card.BottomGoal is { } other)
            {
                aims.Add(Toward(table, economy, card.BottomName ?? card.Name, other));
            }
        }

        foreach (var card in hand.Concat(game.SharedWonders))
        {
            if (card is { Kind: CardKind.Wonder, Raises: { } wonder }
                && game.Hexes.All(hex => hex.Wonders.All(standing => standing.Type != wonder)))
            {
                aims.Add(new Aim(card.Name, null, Wondrous(table, economy, card)));
            }
        }

        return [.. aims.OrderBy(aim => aim.Actions ?? int.MaxValue)];
    }

    private static int? Sum(params int?[] parts) => parts.Any(part => part is null) ? null : parts.Sum();

    // the actions that fill the store of a resource up to so much: nothing stands in for what a goal asks to have
    private static int? Stocked(Table table, Economy economy, Resource resource, int amount)
    {
        var short_ = amount - table.Game.Amount(table.Color, resource);
        var brought = economy.Best.GetValueOrDefault(resource);
        if (short_ <= 0)
        {
            return 0;
        }

        var storage = resource == Resource.Food && amount > 2
            ? Studying(table, economy, Missing(table.Game, table.Color, Advance.Storage))
            : 0;
        return brought == 0 ? null : Sum((short_ + brought - 1) / brought, storage);
    }

    private static int Owned(Table table, AdvanceGroup group) =>
        group.All().Count(advance => table.Game.HasAdvance(table.Color, advance));

    private static int Requiring(Table table, Advance? advance) =>
        advance is { } needed ? Missing(table.Game, table.Color, needed) : 0;

    // so many buildings of a kind more, with the advance that lets them be built
    private static int? Building(Table table, Economy economy, CityElement element, int count) =>
        count <= 0
            ? 0
            : Sum(count,
                Studying(table, economy, Requiring(table, element.Requirement())),
                Gathering(table, economy, (Resource.Food, count), (Resource.Wood, count), (Resource.Ore, count)));

    // cities more: a settler each where none walks yet, a move or two, and the founding
    private static int? Founding(Table table, Economy economy, int count)
    {
        if (count <= 0)
        {
            return 0;
        }

        var walking = table.Mine.Where(unit => unit.Type == UnitType.Settler).Sum(unit => unit.Count);
        return Sum(Raising(table, economy, UnitType.Settler, Math.Max(0, count - walking)), 2 * count);
    }

    // the moves to the nearest field of a kind from where the color stands, and one attack among them where it is one
    private static int? Marching(Table table, Func<Hex, bool> sought)
    {
        var game = table.Game;
        var targets = game.Hexes.Where(sought).Select(hex => hex.Coord).ToList();
        var starts = table.Cities.Select(city => city.Coord)
            .Concat(table.Mine.Where(unit => unit.Type.IsMilitary()).Select(unit => unit.Hex.Coord)).Distinct();
        int? best = null;
        foreach (var start in starts)
        {
            var ways = Ways(game, start);
            foreach (var target in targets)
            {
                if (ways.TryGetValue(target, out var way) && (best is null || way < best))
                {
                    best = way;
                }
            }
        }

        return best;
    }

    // an army and the way to a fight: tactics, a unit or two to spare, and the march
    private static int? Fighting(Table table, Economy economy, Func<Hex, bool> sought, int units)
    {
        var have = table.Mine.Where(unit => unit.Type.IsMilitary()).Sum(unit => unit.Count);
        return Sum(
            Studying(table, economy, Missing(table.Game, table.Color, Advance.Tactics)),
            Raising(table, economy, UnitType.Infantry, Math.Max(0, units - have)),
            Marching(table, sought));
    }

    private static Aim Toward(Table table, Economy economy, string name, ObjectiveGoal goal)
    {
        var (game, color) = (table.Game, table.Color);
        // the goals a battle or a turn gives at once have nothing on the table to be looked at
        if ((goal < ObjectiveGoal.SeaLanding || goal == ObjectiveGoal.Despotic) && game.Meets(color, goal))
        {
            return new(name, goal, 0);
        }

        var battle = goal > ObjectiveGoal.Granary && goal is not (ObjectiveGoal.Despotic or ObjectiveGoal.Levy
            or ObjectiveGoal.NewFounder);
        return new(name, goal, Costs(table, economy, goal), battle);
    }

    private static int? Costs(Table table, Economy economy, ObjectiveGoal goal)
    {
        var (game, color) = (table.Game, table.Color);
        var others = game.Players.Where(other => other != color && other != PlayerColor.Barbarians).ToList();

        int Theirs(Func<PlayerColor, int> count) => others.Select(count).DefaultIfEmpty(0).Max();
        int CitiesWith(PlayerColor owner, CityElement element) => game.Hexes.Count(
            hex => hex.CityOwner == owner && hex.CityElements.ContainsKey(element));
        int OnMap(UnitType type) => table.Mine.Where(unit => unit.Type == type).Sum(unit => unit.Count);
        int Advanced(PlayerColor owner) =>
            Enum.GetValues<Advance>().Count(advance => game.HasAdvance(owner, advance));
        int? Learning(AdvanceGroup group) => Studying(table, economy, CoC.Game.Advances.PerGroup - Owned(table, group));
        int? Ahead(CityElement element) => Building(table, economy, element,
            Theirs(other => CitiesWith(other, element)) + 1 - CitiesWith(color, element));
        int? Armed(UnitType type, int armies)
        {
            var standing = table.Mine.Count(unit => unit.Type == type);
            var more = Math.Max(0, armies - standing);
            return Sum(Raising(table, economy, type, more), more);
        }

        bool Enemy(Hex hex) => hex.CityOwner is { } owner && owner != color && owner != PlayerColor.Barbarians;
        bool Army(Hex hex) => hex.IsLand && hex.Units.Keys.Any(
            unit => unit.Color != color && unit.Color != PlayerColor.Barbarians && unit.Type.IsMilitary());

        switch (goal)
        {
            case ObjectiveGoal.WellSupplied:
                return Sum(Stocked(table, economy, Resource.Food, 3), Stocked(table, economy, Resource.Wood, 3),
                    Stocked(table, economy, Resource.Ore, 3));
            case ObjectiveGoal.Ideas:
                return Stocked(table, economy, Resource.Ideas, 5);
            case ObjectiveGoal.Rich:
                return Stocked(table, economy, Resource.Gold, 5);
            case ObjectiveGoal.OreDeposits:
                return Stocked(table, economy, Resource.Ore, 5);
            case ObjectiveGoal.Timber:
                return Stocked(table, economy, Resource.Wood, 5);
            case ObjectiveGoal.Granary:
                return Stocked(table, economy, Resource.Food, 5);
            case ObjectiveGoal.Merchant:
                return Learning(AdvanceGroup.Economy);
            case ObjectiveGoal.CityArchitect:
                return Learning(AdvanceGroup.Construction);
            case ObjectiveGoal.Enlightened:
                return Learning(AdvanceGroup.Education);
            case ObjectiveGoal.Militarized:
                return Learning(AdvanceGroup.Warfare);
            case ObjectiveGoal.Culture:
                return Learning(AdvanceGroup.Culture);
            case ObjectiveGoal.Science:
                return Learning(AdvanceGroup.Science);
            case ObjectiveGoal.Sailor:
                return Learning(AdvanceGroup.Seafaring);
            case ObjectiveGoal.Government:
                return new[] { AdvanceGroup.Democracy, AdvanceGroup.Autocracy, AdvanceGroup.Theocracy }
                    .Select(group => Studying(table, economy,
                        Requiring(table, group.Requirement()) + CoC.Game.Advances.PerGroup - Owned(table, group)))
                    .Min();
            case ObjectiveGoal.Balanced:
                return Studying(table, economy,
                    Math.Max(0, 9 - Enum.GetValues<AdvanceGroup>().Count(group => Owned(table, group) > 0)));
            case ObjectiveGoal.Developed:
                return Studying(table, economy, Math.Max(6, Theirs(Advanced) + 1) - Advanced(color));
            case ObjectiveGoal.Focused:
                var whole = Enum.GetValues<AdvanceGroup>()
                    .Count(group => Owned(table, group) == CoC.Game.Advances.PerGroup);
                var wanted = Theirs(other => Enum.GetValues<AdvanceGroup>()
                    .Count(group => group.All().All(advance => game.HasAdvance(other, advance)))) + 1 - whole;
                return Studying(table, economy, Enum.GetValues<AdvanceGroup>()
                    .Select(group => CoC.Game.Advances.PerGroup - Owned(table, group))
                    .Where(left => left > 0).Order().Take(Math.Max(0, wanted)).Sum());
            case ObjectiveGoal.Educated:
                return Ahead(CityElement.Academy);
            case ObjectiveGoal.CoastalCulture:
                return Ahead(CityElement.Port);
            case ObjectiveGoal.Religious:
                return Ahead(CityElement.Temple);
            case ObjectiveGoal.Fortified:
                return Ahead(CityElement.Fortress);
            case ObjectiveGoal.Scientists:
                return Ahead(CityElement.Observatory);
            case ObjectiveGoal.Commercial:
                return Ahead(CityElement.Market);
            case ObjectiveGoal.Legacy:
                // an obelisk counts for whose it is, wherever it stands
                int Obelisks(PlayerColor owner) => game.Hexes.Count(
                    hex => hex.CityElements.TryGetValue(CityElement.Obelisk, out var whose) && whose == owner);
                return Building(table, economy, CityElement.Obelisk, Theirs(Obelisks) + 1 - Obelisks(color));
            case ObjectiveGoal.Diverse:
                var kinds = table.Cities
                    .SelectMany(city => city.CityElements
                        .Where(one => one.Key != CityElement.Settlement && one.Value == color)
                        .Select(one => one.Key))
                    .ToHashSet();
                var lacked = Enum.GetValues<CityElement>()
                    .Where(element => element != CityElement.Settlement && !kinds.Contains(element))
                    .OrderBy(element => Requiring(table, element.Requirement()))
                    .Take(Math.Max(0, 4 - kinds.Count)).ToList();
                return Sum([.. lacked.Select(element => Building(table, economy, element, 1))]);
            case ObjectiveGoal.Citadel:
                var built = table.Cities.Select(city => city.SlotsTaken).DefaultIfEmpty(0).Max();
                return Sum(Math.Max(0, 4 - built), Gathering(table, economy, (Resource.Food, 4 - built),
                    (Resource.Wood, 4 - built), (Resource.Ore, 4 - built)));
            case ObjectiveGoal.Civilisation:
                return Founding(table, economy, 6 - table.Cities.Count);
            case ObjectiveGoal.Dominion:
                var alone = table.Cities.Count(city => !city.Coord.Neighbours()
                    .Any(next => game.Contains(next) && game[next].HasSettlement));
                return Founding(table, economy, 4 - alone);
            case ObjectiveGoal.Colony:
            case ObjectiveGoal.NewFounder:
                if (!game.Turn.Homes.TryGetValue(color, out var home)
                    || Marching(table, hex => hex.IsLand && !hex.HasSettlement && GameState.Steps(home, hex.Coord) >= 5)
                        is not { } far)
                {
                    return null;
                }

                return Sum(Founding(table, economy, 1), Math.Max(0, far - 2));
            case ObjectiveGoal.Happy:
                // a city founded is happy; one action raises as many of the others as the mood tokens pay for, a token
                // for each piece of size a step
                var settled = Math.Max(0, 4 - table.Cities.Count);
                var raised = Math.Max(0, 4 - settled - table.Cities.Count(city => city.Mood == Mood.Happy));
                var price = table.Cities.Where(city => city.Mood != Mood.Happy)
                    .Select(city => city.CitySize * (city.Mood == Mood.Angry ? 2 : 1)).Order()
                    .Take(raised).Sum();
                return price > game.Amount(color, Resource.MoodToken)
                    ? null
                    : Sum(raised > 0 ? 1 : 0, Founding(table, economy, settled));
            case ObjectiveGoal.Despotic:
                // each use of a city after the first in a turn angers it by a step: three uses for a happy one, as a
                // founded one is, two for a neutral one
                var lacking = Math.Max(0, 4 - table.Cities.Count);
                var uses = table.Cities
                    .Select(city => city.Mood switch { Mood.Angry => 0, Mood.Happy => 3, _ => 2 })
                    .Order().Take(4).Sum();
                return Sum(Founding(table, economy, lacking), uses + 3 * lacking);
            case ObjectiveGoal.ArmyInReadiness:
                var guarded = table.Cities.Count(city => Soldiers(city, color) > 0);
                return Sum(Raising(table, economy, UnitType.Infantry, 4 - guarded),
                    Founding(table, economy, 4 - table.Cities.Count));
            case ObjectiveGoal.MilitaryMight:
                return Raising(table, economy, UnitType.Infantry, 12 - OwnArmy(table) - OnMap(UnitType.Ship));
            case ObjectiveGoal.GreatArmy:
                return Raising(table, economy, UnitType.Infantry, TheirArmy(table) + 4 - OwnArmy(table));
            case ObjectiveGoal.GreatFleet:
                var theirShips = Theirs(other => game.Hexes.Sum(
                    hex => hex.Units.GetValueOrDefault((other, UnitType.Ship))));
                var ships = Math.Min(4, theirShips + 2) - OnMap(UnitType.Ship);
                var port = table.Cities.Any(city => city.CityElements.ContainsKey(CityElement.Port))
                    ? 0
                    : Building(table, economy, CityElement.Port, 1);
                return ships <= 0 ? 0 : Sum(Raising(table, economy, UnitType.Ship, ships), port);
            case ObjectiveGoal.Horsemen:
                return Armed(UnitType.Cavalry, 3);
            case ObjectiveGoal.Ivory:
                return Armed(UnitType.Elephant, 3);
            case ObjectiveGoal.TacticalVariety:
                return Sum([.. Enum.GetValues<UnitType>().Where(type => OnMap(type) == 0)
                    .Select(type => Raising(table, economy, type, 1))]);
            case ObjectiveGoal.Outposts:
                var away = table.Mine.Where(unit => unit.Type.IsMilitary() && unit.Hex.IsLand
                        && table.Cities.All(city => GameState.Steps(unit.Hex.Coord, city.Coord) >= 2))
                    .Select(unit => unit.Hex.Coord).Distinct().Count();
                return Sum(Raising(table, economy, UnitType.Infantry, 3 - OwnArmy(table)),
                    2 * Math.Max(0, 3 - away));
            case ObjectiveGoal.Threat:
                return Fighting(table, economy,
                    hex => hex.IsLand && hex.Coord.Neighbours().Any(next => game.Contains(next) && Enemy(game[next])), 4);
            case ObjectiveGoal.Migration:
                var settlers = OnMap(UnitType.Settler);
                return Sum(Raising(table, economy, UnitType.Settler, 3 - settlers), 4);
            case ObjectiveGoal.Trader:
                return Sum(Studying(table, economy, Missing(game, color, Advance.TradeRoutes)),
                    2 * Math.Max(0, 3 - (game.Uses(color, Advance.TradeRoutes) ? game.Routes(color).All : 0)));
            case ObjectiveGoal.Consulates:
                var influenced = game.Hexes.Count(hex => hex.CityOwner is { } owner && owner != color
                    && hex.CityElements.Any(one => one.Key != CityElement.Settlement && one.Value == color));
                return 2 * Math.Max(0, 2 - influenced);
            case ObjectiveGoal.LongLived:
                return game.CivilizationOf(color) is { } civilization
                    ? Sum(Studying(table, economy,
                        civilization.Advances().Count(advance => !game.Has(color, advance.Power))), 1)
                    : null;
            case ObjectiveGoal.Levy:
                return Sum(Studying(table, economy, Missing(game, color, Advance.Draft)),
                    Raising(table, economy, UnitType.Infantry, 2), 1);
            case ObjectiveGoal.Conqueror:
                return Fighting(table, economy,
                    hex => Enemy(hex) && hex.Units.Keys.Any(unit => unit.Type.IsMilitary()), 3);
            case ObjectiveGoal.Assimilator:
                return Fighting(table, economy, hex => hex.CityOwner == PlayerColor.Barbarians, 3);
            case ObjectiveGoal.Legend:
                return Fighting(table, economy,
                    hex => Enemy(hex) && (hex.SlotsTaken >= 4 || hex.Wonders.Count > 0), 3);
            case ObjectiveGoal.SeaLanding:
                return Sum(Fighting(table, economy, Enemy, 2), OnMap(UnitType.Ship) > 0
                    ? 0
                    : Raising(table, economy, UnitType.Ship, 1));
            case ObjectiveGoal.Trample:
                var riders = OnMap(UnitType.Cavalry) + OnMap(UnitType.Elephant) > 0
                    ? 0
                    : Raising(table, economy, UnitType.Cavalry, 1);
                return Sum(Fighting(table, economy, Army, 2), riders);
            case ObjectiveGoal.Marauder:
            case ObjectiveGoal.AgainstTheOdds:
            case ObjectiveGoal.Bold:
                return Fighting(table, economy, Army, 2);
            case ObjectiveGoal.Aggressor:
                return Fighting(table, economy, Army, 3);
            case ObjectiveGoal.Warmonger:
            case ObjectiveGoal.Warlord:
            case ObjectiveGoal.Regicide:
            case ObjectiveGoal.Commander:
                return Fighting(table, economy, Army, 4);
            case ObjectiveGoal.GreatBattle:
                return Fighting(table, economy, Army, 4);
            // revolt needs another to attack, and of the sea's blockades, pirates and wonders others raise there is
            // no telling
            default:
                return null;
        }
    }

    // the actions a wonder asks: its advances, a happy city, what is short of its price, and the building itself
    private static int? Wondrous(Table table, Economy economy, Card card)
    {
        var (game, color) = (table.Game, table.Color);
        if (card.Raises is not { } wonder || card.Cost is not { } cost)
        {
            return null;
        }

        var advances = Missing(game, color, wonder.Requirement()) + Missing(game, color, Advances.WonderBuilding);
        var mood = table.Cities.Count == 0
            ? (int?)null
            : table.Cities.Any(city => city.Mood == Mood.Happy) ? 0 : 1;
        var goods = new List<(Resource, int)>();
        foreach (var (resource, amount) in cost)
        {
            // culture and mood are not collected: without them the wonder waits
            if (resource is Resource.CultureToken or Resource.MoodToken)
            {
                if (game.Amount(color, resource) < amount)
                {
                    return null;
                }
            }
            else
            {
                goods.Add((resource, amount));
            }
        }

        return Sum(1, mood, Studying(table, economy, advances), Gathering(table, economy, [.. goods]));
    }
}
