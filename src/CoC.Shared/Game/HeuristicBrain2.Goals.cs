namespace CoC.Game;

// What is worth points, weighed by the actions it still takes. Actions are what there is least of in a game, and a
// wonder or the goal of a card gives more for each than anything else, the more so as some give actions or goods back.
// Goods count as the actions it takes to collect them. A move is worth the actions it saves on the way to such a thing,
// and costs those it adds, as by paying out what would have to be collected again.
public sealed partial class HeuristicBrain2
{
    // what a point is worth beside the scores of the other moves, set by games against the bot without goals
    private const double PointScore = 14;

    private const double GoalPoints = 2;

    // the four or five points of a wonder, and something for what it does afterwards
    private const double WonderPoints = 5.5;

    // what lies further off than this many actions is thought of the less, the further it lies
    private const double Horizon = 3;

    // an advance is an action and what is paid for it
    private const double PerAdvance = 1.2;

    // a culture token comes slower than goods do
    private const double PerCulture = 0.7;

    // a city is a settler to raise, to walk and to settle with
    private const double PerCity = 2.5;

    /// <summary>What the bot has, as far as goals count it: as it is, or as a move would leave it.</summary>
    private sealed class Holdings
    {
        public int[] Goods { get; private set; } = new int[Enum.GetValues<Resource>().Length];
        public HashSet<Advance> Advances { get; private set; } = [];

        /// <summary>How many of the color's cities have each building.</summary>
        public int[] Buildings { get; private set; } = new int[Enum.GetValues<CityElement>().Length];

        public Dictionary<HexCoord, (int Size, bool Happy)> Cities { get; private set; } = [];
        public int[] Units { get; private set; } = new int[Enum.GetValues<UnitType>().Length];

        public int this[Resource resource] => Goods[(int)resource];
        public int this[CityElement element] => Buildings[(int)element];
        public int this[UnitType type] => Units[(int)type];

        public int Military => this[UnitType.Infantry] + this[UnitType.Cavalry] + this[UnitType.Elephant]
                               + this[UnitType.Leader];

        // what a collecting brings, from the city that brings the most
        public int Capacity => Math.Max(2, Cities.Values.Select(c => c.Size + (c.Happy ? 1 : 0)).DefaultIfEmpty(0).Max());

        public Holdings Copy() => new()
        {
            Goods = [.. Goods],
            Advances = [.. Advances],
            Buildings = [.. Buildings],
            Cities = new(Cities),
            Units = [.. Units],
        };

        public static Holdings Of(GameState game, PlayerColor color)
        {
            var mine = new Holdings();
            foreach (var resource in Enum.GetValues<Resource>())
            {
                mine.Goods[(int)resource] = game.Amount(color, resource);
            }

            mine.Advances.UnionWith(Enum.GetValues<Advance>().Where(advance => game.HasAdvance(color, advance)));
            foreach (var city in game.Cities(color))
            {
                var hex = game[city];
                mine.Cities[city] = (hex.CitySize, hex.Mood == Mood.Happy);
                foreach (var element in hex.CityElements.Keys)
                {
                    mine.Buildings[(int)element]++;
                }
            }

            foreach (var (unit, count) in game.Hexes.SelectMany(hex => hex.Units).Where(u => u.Key.Color == color))
            {
                mine.Units[(int)unit.Type] += count;
            }

            return mine;
        }
    }

    /// <summary>Something worth points, and the actions it still takes with such holdings.</summary>
    private sealed record Goal(double Points, Func<Holdings, double> Actions);

    /// <summary>The goals the bot can work towards, the city a wonder of its would go to among what they know.</summary>
    private sealed record Aims(Holdings Now, IReadOnlyList<Goal> Goals);

    private static Aims AimsOf(GameState game, PlayerColor color)
    {
        var now = Holdings.Of(game, color);
        List<Goal> goals = [];
        // of the cards only the bot's own, and of the two halves of each the nearer one
        var hand = game.InHand(color, game.Cards?.Hand(color) ?? []);
        foreach (var card in hand.Where(card => card.Kind == CardKind.Objective))
        {
            var nearest = new[] { card.Goal, card.BottomGoal }
                .OfType<ObjectiveGoal>()
                .Select(goal => ActionsFor(game, color, goal))
                .OfType<Func<Holdings, double>>()
                .OrderBy(actions => actions(now))
                .FirstOrDefault();
            if (nearest is not null)
            {
                goals.Add(new Goal(GoalPoints, nearest));
            }
        }

        var site = WonderSite(game, color, now);
        if (WonderGoal(game, color, now, site) is { } wonder)
        {
            goals.Add(wonder);
        }

        return new(now, goals);
    }

    // a city has room for a wonder while it is smaller than the number of cities; a happy and small one is best
    private static HexCoord? WonderSite(GameState game, PlayerColor color, Holdings now) =>
        now.Cities
            .Where(city => city.Value.Size < game.CitySizeLimit(color))
            .OrderByDescending(city => city.Value.Happy)
            .ThenBy(city => city.Value.Size)
            .Select(city => (HexCoord?)city.Key)
            .FirstOrDefault();

    // the nearest of the wonders whose cards the color can play; only for the one whose turn it is, as the cards of
    // another are not the bot's to look at
    private static Goal? WonderGoal(GameState game, PlayerColor color, Holdings now, HexCoord? site)
    {
        if (game.CurrentPlayer != color)
        {
            return null;
        }

        var raised = game.Hexes.SelectMany(hex => hex.Wonders).Select(wonder => wonder.Type)
            .Concat(game.Turn.GoneWonders).ToHashSet();
        return game.WonderCards()
            .Where(card => card is { Raises: { } wonder, Cost: not null } && !raised.Contains(wonder)
                           && (wonder != Wonder.Lighthouse || now[CityElement.Port] > 0))
            .Select(card => new Goal(WonderPoints, mine => Raising(card, mine, site)))
            .OrderBy(goal => goal.Actions(now))
            .FirstOrDefault();
    }

    private static double Raising(Card card, Holdings mine, HexCoord? site)
    {
        List<Advance> wanted = [card.Raises!.Value.Requirement(), Advances.WonderBuilding];
        if (card.Cost!.GetValueOrDefault(Resource.Food) > GameState.FoodWithoutStorage)
        {
            wanted.Add(Advance.Storage);
        }

        double goods = 0, culture = 0;
        foreach (var (resource, cost) in card.Cost!)
        {
            var missing = Math.Max(0, cost - mine[resource]);
            if (resource.IsToken())
            {
                culture += missing;
            }
            else
            {
                goods += missing;
            }
        }

        // the raising itself, then whatever is in the way of it; gold stands in for any of the goods
        return 1
               + PerAdvance * Missing(mine, [.. wanted])
               + Math.Max(0, goods - mine[Resource.Gold]) / mine.Capacity
               + PerCulture * culture
               + PerCity * Math.Max(0, 3 - mine.Cities.Count)
               + (site is { } city && mine.Cities.TryGetValue(city, out var it)
                   // filled up with other things it has no room left; and it has to be happy
                   ? (it.Size < Math.Min(mine.Cities.Count, GameState.CitySlots + 1) ? 0 : PerCity)
                     + (it.Happy ? 0 : 1)
                   : PerCity);
    }

    // how many of these are still to be taken, the opening advance of a group with any of it
    private static int Missing(Holdings mine, params Advance[] wanted) =>
        wanted.SelectMany(advance => new[] { advance.Group().Top(), advance })
            .Distinct()
            .Count(advance => !mine.Advances.Contains(advance));

    // the actions it takes to meet the goal, for those the bot knows how to work towards
    private static Func<Holdings, double>? ActionsFor(GameState game, PlayerColor color, ObjectiveGoal goal)
    {
        var others = game.Players.Where(other => other != color && other != PlayerColor.Barbarians).ToList();

        Func<Holdings, double> Group(AdvanceGroup group) =>
            mine => PerAdvance * Missing(mine, [.. group.All()]);

        // more cities with the building than anybody else has
        Func<Holdings, double> Most(CityElement element)
        {
            var theirs = others.Select(other => game.Cities(other)
                .Count(city => game[city].CityElements.ContainsKey(element))).DefaultIfEmpty(0).Max();
            return mine =>
            {
                var wanted = Math.Max(0, theirs + 1 - mine[element]);
                var learning = wanted > 0 && element.Requirement() is { } needed
                    ? PerAdvance * Missing(mine, needed)
                    : 0;
                return PerAdvance * wanted + learning
                       + PerCity * Math.Max(0, theirs + 1 - mine.Cities.Count);
            };
        }

        Func<Holdings, double> Stock(Resource resource, int count) =>
            mine => (double)Math.Max(0, count - mine[resource]) / mine.Capacity
                    + (resource == Resource.Food && count > GameState.FoodWithoutStorage
                        ? PerAdvance * Missing(mine, Advance.Storage)
                        : 0);

        return goal switch
        {
            ObjectiveGoal.Merchant => Group(AdvanceGroup.Economy),
            ObjectiveGoal.CityArchitect => Group(AdvanceGroup.Construction),
            ObjectiveGoal.Enlightened => Group(AdvanceGroup.Education),
            ObjectiveGoal.Militarized => Group(AdvanceGroup.Warfare),
            ObjectiveGoal.Culture => Group(AdvanceGroup.Culture),
            ObjectiveGoal.Science => Group(AdvanceGroup.Science),
            ObjectiveGoal.Sailor => Group(AdvanceGroup.Seafaring),
            ObjectiveGoal.Government when !game.Achieved.Any(done => done.Player == color
                                                                     && done.Goal == ObjectiveGoal.Government) =>
                mine => new[] { AdvanceGroup.Democracy, AdvanceGroup.Autocracy, AdvanceGroup.Theocracy }
                    .Min(group => PerAdvance * Missing(mine, [.. group.All(), group.Requirement()!.Value])),
            ObjectiveGoal.Focused => mine =>
            {
                var theirs = others.Select(other => Enum.GetValues<AdvanceGroup>()
                    .Count(group => group.All().All(a => game.HasAdvance(other, a)))).DefaultIfEmpty(0).Max();
                return PerAdvance * Enum.GetValues<AdvanceGroup>()
                    .Select(group => Missing(mine, [.. group.All()]))
                    .Order()
                    .Take(theirs + 1)
                    .Sum();
            },
            ObjectiveGoal.Balanced => mine => PerAdvance * Math.Max(0,
                9 - Enum.GetValues<AdvanceGroup>().Count(group => group.All().Any(mine.Advances.Contains))),
            ObjectiveGoal.Developed => mine =>
            {
                var theirs = others.Select(other => Enum.GetValues<Advance>()
                    .Count(a => game.HasAdvance(other, a))).DefaultIfEmpty(0).Max();
                return PerAdvance * Math.Max(0, Math.Max(6, theirs + 1) - mine.Advances.Count);
            },
            ObjectiveGoal.Educated => Most(CityElement.Academy),
            ObjectiveGoal.CoastalCulture => Most(CityElement.Port),
            ObjectiveGoal.Religious => Most(CityElement.Temple),
            ObjectiveGoal.Fortified => Most(CityElement.Fortress),
            ObjectiveGoal.Scientists => Most(CityElement.Observatory),
            ObjectiveGoal.Commercial => Most(CityElement.Market),
            ObjectiveGoal.Diverse => mine => PerAdvance * Math.Max(0,
                4 - Enum.GetValues<CityElement>().Count(e => e != CityElement.Settlement && mine[e] > 0)),
            ObjectiveGoal.Citadel => mine =>
                PerAdvance * Math.Max(0, 5 - mine.Cities.Values.Select(c => c.Size).DefaultIfEmpty(0).Max())
                + PerCity * Math.Max(0, 5 - mine.Cities.Count),
            ObjectiveGoal.Civilisation => mine =>
                PerCity * Math.Max(0, 6 - mine.Cities.Count) - Math.Min(mine[UnitType.Settler], 6 - mine.Cities.Count),
            ObjectiveGoal.Happy => mine => 0.6 * Math.Max(0, 4 - mine.Cities.Values.Count(c => c.Happy))
                                           + PerCity * Math.Max(0, 4 - mine.Cities.Count),
            ObjectiveGoal.GreatFleet => mine => 0.8 * Math.Max(0, 4 - mine[UnitType.Ship]),
            ObjectiveGoal.GreatArmy => mine => 0.6 * Math.Max(0,
                others.Select(other => Soldiers(game, other)).DefaultIfEmpty(0).Max() + 4 - mine.Military),
            ObjectiveGoal.MilitaryMight => mine => 0.6 * Math.Max(0, 12 - mine.Military - mine[UnitType.Ship]),
            ObjectiveGoal.Ideas => Stock(Resource.Ideas, 5),
            ObjectiveGoal.Rich => Stock(Resource.Gold, 5),
            ObjectiveGoal.OreDeposits => Stock(Resource.Ore, 5),
            ObjectiveGoal.Timber => Stock(Resource.Wood, 5),
            ObjectiveGoal.Granary => Stock(Resource.Food, 5),
            ObjectiveGoal.WellSupplied => mine => Stock(Resource.Food, 3)(mine) + Stock(Resource.Ore, 3)(mine)
                                                  + Stock(Resource.Wood, 3)(mine),
            ObjectiveGoal.Legacy => Most(CityElement.Obelisk),
            // in three armies, which one more of the kind is most of the way to
            ObjectiveGoal.Ivory => mine => 0.8 * Math.Max(0, 3 - mine[UnitType.Elephant]),
            ObjectiveGoal.Horsemen => mine => 0.8 * Math.Max(0, 3 - mine[UnitType.Cavalry]),
            ObjectiveGoal.ArmyInReadiness => mine =>
                0.5 * Math.Max(0, 4 - Math.Min(mine.Cities.Count, mine.Military))
                + PerCity * Math.Max(0, 4 - mine.Cities.Count),
            ObjectiveGoal.TacticalVariety => mine => 0.7 * new[]
                {
                    UnitType.Ship, UnitType.Infantry, UnitType.Cavalry, UnitType.Elephant, UnitType.Leader,
                    UnitType.Settler,
                }
                .Count(type => mine[type] == 0),
            _ => null,
        };
    }

    private static int Soldiers(GameState game, PlayerColor color) =>
        game.Hexes.SelectMany(hex => hex.Units)
            .Where(u => u.Key.Color == color && u.Key.Type.IsMilitary())
            .Sum(u => u.Value);

    /// <summary>What a move is worth on the way to the goals, beside what it does at once.</summary>
    private static double Towards(View view, BotMove move)
    {
        var aims = view.Aims;
        if (aims.Goals.Count == 0 || After(view, aims, move) is not { } then)
        {
            return 0;
        }

        double points = 0;
        foreach (var goal in aims.Goals)
        {
            var was = goal.Actions(aims.Now);
            var saved = was - goal.Actions(then);
            points += goal.Points * saved / Math.Max(1, was) * Math.Min(1, Horizon / Math.Max(1, was));
        }

        return PointScore * points;
    }

    // the holdings as the move would leave them; null for a move that changes nothing a goal counts
    private static Holdings? After(View view, Aims aims, BotMove move)
    {
        var game = view.Game;
        var price = Cost(view, move);
        if (price is null && move is not (FreeAdvanceMove or CollectMove or FoundMove))
        {
            return null;
        }

        var then = aims.Now.Copy();
        if (price?.Suggest(resource => then[resource]) is { } payment)
        {
            foreach (var (resource, count) in payment)
            {
                then.Goods[(int)resource] -= count;
            }
        }

        switch (move)
        {
            case AdvanceMove advance:
                Learn(then, advance.Advance);
                break;
            case FreeAdvanceMove free:
                Learn(then, free.Advance);
                break;
            case CollectMove collect:
                foreach (var pick in collect.Picks)
                {
                    if (then[pick.Resource] < (game.Limit(view.Color, pick.Resource) ?? int.MaxValue))
                    {
                        then.Goods[(int)pick.Resource]++;
                    }
                }

                break;
            case BuildMove build:
                then.Buildings[(int)build.Element]++;
                var built = then.Cities.GetValueOrDefault(build.City);
                then.Cities[build.City] = (built.Size + 1, built.Happy);
                if (build.Element == CityElement.Temple)
                {
                    then.Goods[(int)build.Token]++;
                }

                break;
            case HappinessMove happy:
                foreach (var (city, levels) in happy.Levels)
                {
                    var it = then.Cities.GetValueOrDefault(city);
                    var reached = levels >= (game[city].Mood == Mood.Angry ? 2 : 1);
                    then.Cities[city] = (it.Size, it.Happy || reached);
                }

                break;
            case RecruitMove recruit:
                foreach (var (type, count) in recruit.Order.Units)
                {
                    then.Units[(int)type] += count;
                }

                break;
            case FoundMove found:
                then.Cities[found.Field] = (1, false);
                then.Units[(int)UnitType.Settler]--;
                break;
        }

        return then;
    }

    private static void Learn(Holdings mine, Advance advance)
    {
        mine.Advances.Add(advance);
        if (advance.Token() is { } token)
        {
            mine.Goods[(int)token]++;
        }
    }

    // what the move pays out, for the moves that pay
    private static Price? Cost(View view, BotMove move)
    {
        var game = view.Game;
        return move switch
        {
            AdvanceMove { Card: { } card } advance => game.CardAdvancePrice(card, advance.Advance),
            AdvanceMove advance => game.PriceOf(advance.Advance, advance.Study),
            BuildMove build => game.BuildPrice(build.City, build.Element, build.Card),
            HappinessMove happy => game.HappinessPrice(happy.Levels, happy.Voting),
            RecruitMove recruit => game.RecruitPrice(recruit.City, recruit.Order),
            MarchMove { Roads: true } => GameState.RoadsPrice,
            InfluenceMove { Arts: true } reach => game.Fee(Ability.Arts)
                                                  + Price.Of(game.ReachCost(reach.From, reach.Target), Resource.CultureToken),
            InfluenceMove reach => Price.Of(game.ReachCost(reach.From, reach.Target), Resource.CultureToken),
            CollectMove { FreeEconomy: true } => game.Fee(Ability.FreeEconomy),
            OtherMove { Kind: Choice.Roll, About: "pay" } => Price.Of(1, Resource.CultureToken),
            OtherMove { About: CardUse use } => game.CardPrice(use.Card, view.Color),
            OtherMove { Kind: Choice.Ability, About: Ability ability } => game.Fee(ability),
            OtherMove { About: TokenSwap } => game.Fee(Ability.Theatre),
            OtherMove { About: SportsDay } => game.Fee(Ability.Sports),
            OtherMove { About: "keep" } => Price.Of(game.KeepCost(view.Color), Resource.CultureToken),
            _ => null,
        };
    }
}
