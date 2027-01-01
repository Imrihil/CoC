namespace CoC.Game;

// moves the table does not offer it: marches in groups nobody listed, recruits mixed three ways, and a collecting
// that takes first what is worth most to have more of. The classic bot is left with the moves it always had.
public sealed partial class HeuristicBrain2
{
    private static List<BotMove> Extra(View view, IReadOnlyList<BotMove> moves)
    {
        var game = view.Game;
        if (game.CurrentPlayer != view.Color || game.Stage != GameStage.Turns || game.GroupsLeft == 0
            && !moves.Any(move => move is CollectMove or RecruitMove))
        {
            return [];
        }

        var extra = new List<BotMove>();
        var seen = new HashSet<string>(moves.Select(SignatureOf));
        void Add(BotMove move)
        {
            if (seen.Add(SignatureOf(move)))
            {
                extra.Add(move);
            }
        }

        Marches(view, Add);
        Recruits(view, moves, Add);
        Collects(view, moves, Add);
        return extra;
    }

    private static string SignatureOf(BotMove move) => move switch
    {
        MarchMove march => $"march {march.From} {march.To} {march.Roads} {march.Into} {march.City} {march.Pirates} "
                           + string.Join(',', march.Group.OrderBy(u => u.Key).Select(u => $"{u.Key}{u.Value}")),
        RecruitMove recruit => $"recruit {recruit.City} {recruit.How} "
                               + string.Join(',', recruit.Order.Units.OrderBy(u => u.Key)
                                   .Select(u => $"{u.Key}{u.Value}")),
        CollectMove collect => $"collect {collect.City} {collect.FreeEconomy} {collect.Smelt} {collect.How} "
                               + $"{collect.Card?.Id} " + string.Join(';', collect.Picks),
        _ => move.ToString()!,
    };

    // ----- marches in other groups -----

    private static void Marches(View view, Action<BotMove> add)
    {
        var game = view.Game;
        if (game.GroupsLeft == 0)
        {
            return;
        }

        var roads = game.CanUseRoads;
        foreach (var from in game.Hexes.Where(h => h.Units.Keys.Any(u => u.Color == view.Color))
                     .Select(h => h.Coord))
        {
            var near = from.Neighbours().Where(game.Contains).ToList();
            var far = near.SelectMany(at => at.Neighbours()).Where(game.Contains).Distinct()
                .Except(near).Except([from]).ToList();
            var pirates = game.MovablePirates(from);
            foreach (var group in Groups(view, from))
            {
                var sailing = group.GetValueOrDefault(UnitType.Ship) > 0;
                var targets = sailing
                    ? game.Hexes.Where(h => h.Terrain == Terrain.Water || h.IsHidden).Select(h => h.Coord)
                        .Union(near).Where(to => to != from)
                    : roads ? near.Concat(far) : near;
                foreach (var to in targets)
                {
                    Try(from, to, group);
                    if (pirates > 0)
                    {
                        Try(from, to, group, pirates: pirates);
                    }
                }

                if (roads && !sailing)
                {
                    foreach (var to in far.Concat(near))
                    {
                        Try(from, to, group, roads: true);
                    }
                }
            }
        }

        void Try(HexCoord from, HexCoord to, Dictionary<UnitType, int> group, bool roads = false, int pirates = 0)
        {
            if (game.CheckMove(from, to, group, roads, null, false, pirates) == TurnRefusal.None)
            {
                add(new MarchMove(from, to, group, roads, Pirates: pirates));
            }
        }
    }

    // the army with a settler, the settlers with an escort, every kind by itself, half the army, all but the ships
    private static List<Dictionary<UnitType, int>> Groups(View view, HexCoord from)
    {
        var game = view.Game;
        var all = Enum.GetValues<UnitType>()
            .Select(type => (type, count: game.Pickable(from, type)))
            .Where(u => u.count > 0)
            .ToDictionary(u => u.type, u => u.count);
        var groups = new List<Dictionary<UnitType, int>>();

        void Add(IEnumerable<KeyValuePair<UnitType, int>> units)
        {
            var group = units.Where(u => u.Value > 0).ToDictionary();
            if (group.Count > 0
                && !groups.Any(g => g.Count == group.Count && g.All(u => group.GetValueOrDefault(u.Key) == u.Value)))
            {
                groups.Add(group);
            }
        }

        var army = all.Where(u => u.Key.IsMilitary() || u.Key == UnitType.Leader).ToList();
        var settlers = all.GetValueOrDefault(UnitType.Settler);
        if (settlers > 0)
        {
            Add(army.Append(new(UnitType.Settler, 1)));
            Add(army.Append(new(UnitType.Settler, settlers)));
            if (all.GetValueOrDefault(UnitType.Infantry) > 0)
            {
                Add([new(UnitType.Settler, settlers), new(UnitType.Infantry, 1)]);
            }
        }

        Add(all.Where(u => u.Key != UnitType.Ship));
        Add(army.Select(u => new KeyValuePair<UnitType, int>(u.Key, (u.Value + 1) / 2)));
        foreach (var (type, count) in all.Where(u => u.Key.IsMilitary()))
        {
            Add([new(type, count)]);
        }

        return groups;
    }

    // ----- recruits mixed three ways -----

    private static void Recruits(View view, IReadOnlyList<BotMove> moves, Action<BotMove> add)
    {
        var game = view.Game;
        foreach (var city in moves.OfType<RecruitMove>().Select(move => (move.City, move.How)).Distinct())
        {
            var room = game.Capacity(city.City, city.How);
            if (room < 3)
            {
                continue;
            }

            UnitType[] kinds =
                [UnitType.Infantry, UnitType.Cavalry, UnitType.Elephant, UnitType.Settler, UnitType.Ship];
            foreach (var first in kinds)
            {
                foreach (var second in kinds.Where(t => t > first))
                {
                    foreach (var third in kinds.Where(t => t > second))
                    {
                        // one of each, and the rest of the room to the first of them
                        foreach (var units in new[]
                                 {
                                     new Dictionary<UnitType, int> { [first] = 1, [second] = 1, [third] = 1 },
                                     new Dictionary<UnitType, int>
                                         { [first] = room - 2, [second] = 1, [third] = 1 },
                                 })
                        {
                            var order = new RecruitOrder(units);
                            if (game.CheckRecruit(city.City, order, city.How) == TurnRefusal.None
                                && game.RecruitPrice(city.City, order)
                                    .Suggest(r => game.Amount(view.Color, r)) is not null)
                            {
                                add(new RecruitMove(city.City, order, city.How));
                            }
                        }
                    }
                }
            }
        }
    }

    // ----- collecting what is worth most first -----

    private static void Collects(View view, IReadOnlyList<BotMove> moves, Action<BotMove> add)
    {
        var game = view.Game;
        Resource[] all =
        [
            Resource.Food, Resource.Wood, Resource.Ore, Resource.Gold, Resource.Ideas,
            Resource.MoodToken, Resource.CultureToken, Resource.Captive,
        ];
        var byWorth = all.OrderByDescending(view.ValueOfOne).ToList();
        foreach (var collect in moves.OfType<CollectMove>()
                     .Select(move => (move.City, move.FreeEconomy, move.How, move.Card)).Distinct())
        {
            var picks = BotMoves.Picks(game, collect.City, byWorth, collect.FreeEconomy, collect.How, collect.Card);
            if (picks.Count == 0)
            {
                continue;
            }

            add(new CollectMove(collect.City, picks, collect.FreeEconomy, false, collect.How, collect.Card));
            if (game.CanSmelt(picks))
            {
                add(new CollectMove(collect.City, picks, collect.FreeEconomy, true, collect.How, collect.Card));
            }
        }
    }
}
