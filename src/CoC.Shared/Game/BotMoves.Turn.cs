namespace CoC.Game;

// what can be done in one's turn: the six actions, the moves on the side and ending it
public static partial class BotMoves
{
    private static readonly UnitType[] Units = Enum.GetValues<UnitType>();

    private static void Turn(GameState game, PlayerColor color, List<BotMove> moves, Random random)
    {
        if (game.CanEndTurn)
        {
            moves.Add(new EndTurnMove());
        }

        var hand = Hand(game, color);
        Advances(game, color, hand, moves);
        Founding(game, color, moves);
        Cheering(game, color, moves);
        Cities(game, color, hand, moves, random);
        Marching(game, color, moves);
        Influences(game, hand, moves);
        Cards(game, color, hand, moves);
        Abilities(game, color, hand, moves);
        Deeds(game, moves);
        Offers(game, moves);
    }

    private static void Advances(GameState game, PlayerColor color, IReadOnlyList<Card> hand, List<BotMove> moves)
    {
        var teaching = hand.Where(GameState.TakesAdvance).ToList();
        foreach (var advance in Enum.GetValues<Advance>())
        {
            foreach (var study in game.Studies(advance))
            {
                if (game.CheckBuyAdvance(advance, study) != TurnRefusal.None
                    || game.PriceOf(advance, study).Suggest(r => game.Amount(color, r)) is not { } payment)
                {
                    continue;
                }

                moves.Add(new AdvanceMove(advance, study));
                if (game.CanEducate(advance, payment))
                {
                    moves.AddRange(game.EducationPrices(advance, payment)
                        .Select(token => new AdvanceMove(advance, study, token)));
                }
            }

            foreach (var card in teaching)
            {
                if (game.CheckBuyAdvance(advance, Study.Usual, card) == TurnRefusal.None
                    && game.CardAdvancePrice(card, advance).Suggest(r => game.Amount(color, r)) is not null)
                {
                    moves.Add(new AdvanceMove(advance, Study.Usual, Card: card));
                }
            }
        }
    }

    private static void Founding(GameState game, PlayerColor color, List<BotMove> moves)
    {
        foreach (var hex in game.Hexes.Where(h => h.Units.ContainsKey((color, UnitType.Settler))))
        {
            foreach (var keep in new[] { false, true })
            {
                if (game.CheckFoundCity(hex.Coord, keep) == TurnRefusal.None)
                {
                    moves.Add(new FoundMove(hex.Coord, keep));
                }
            }
        }
    }

    // one city by one level or more, and all of them by one at once
    private static void Cheering(GameState game, PlayerColor color, List<BotMove> moves)
    {
        var cities = game.Cities(color).Where(city => game.MoodSteps(city) > 0).ToList();
        var wanted = new List<Dictionary<HexCoord, int>>();
        foreach (var city in cities)
        {
            for (var level = 1; level <= game.MoodSteps(city); level++)
            {
                wanted.Add(new() { [city] = level });
            }
        }

        if (cities.Count > 1)
        {
            wanted.Add(cities.ToDictionary(city => city, _ => 1));
        }

        var voting = game.Has(Ability.Voting) && game.CheckUse(Ability.Voting) == TurnRefusal.None;
        foreach (var levels in wanted)
        {
            foreach (var votes in voting ? [false, true] : new[] { false })
            {
                if (game.HappinessPrice(levels, votes).Suggest(r => game.Amount(color, r)) is not null)
                {
                    moves.Add(new HappinessMove(levels, votes));
                }
            }
        }
    }

    // ----- activating a city -----

    private static void Cities(
        GameState game, PlayerColor color, IReadOnlyList<Card> hand, List<BotMove> moves, Random random)
    {
        var free = game.Has(Ability.FreeEconomy) && game.CheckUse(Ability.FreeEconomy) == TurnRefusal.None;
        foreach (var city in game.Cities(color))
        {
            Collecting(game, city, hand, free, moves, random);
            Building(game, color, city, hand, moves);
            Recruiting(game, color, city, moves, random);
        }
    }

    // the ways a civilization or a leader has of activating the city, the plain one first
    private static List<Activation?> Ways(GameState game, HexCoord city, CityTask task)
    {
        List<Activation?> ways = [null];
        if (game.Has(game.CurrentPlayer, CivPower.Ballcourts) && task != CityTask.Build)
        {
            ways.Add(new Activation(Enlarged: true));
        }

        if (game.RoyalFee(city, task) is not null)
        {
            ways.Add(new Activation(Royal: true));
        }

        ways.AddRange(game.PolisChoices(city).Select(other => new Activation(StandIn: other)));
        return ways;
    }

    private static void Collecting(
        GameState game, HexCoord city, IReadOnlyList<Card> hand, bool free, List<BotMove> moves,
        Random random)
    {
        var seen = new HashSet<string>();
        Resource[] all = [.. Goods, Resource.MoodToken, Resource.Captive];
        var cards = hand.Where(GameState.Harvests).Cast<Card?>().Prepend(null).ToList();
        foreach (var how in Ways(game, city, CityTask.Collect))
        {
            foreach (var economy in free ? [false, true] : new[] { false })
            {
                foreach (var card in cards)
                {
                    // every resource first in turn, and once in any order
                    var orders = all.Select(first => all.OrderBy(r => r == first ? 0 : 1).ToList())
                        .Append([.. all.OrderBy(_ => random.Next())]);
                    foreach (var order in orders)
                    {
                        var picks = Picks(game, city, order, economy, how, card);
                        if (picks.Count == 0
                            || !seen.Add(string.Join(';', picks.Select(p => $"{p.Field}{p.Resource}"))
                                         + economy + how + card?.Id))
                        {
                            continue;
                        }

                        moves.Add(new CollectMove(city, picks, economy, false, how, card));
                        if (game.CanSmelt(picks))
                        {
                            moves.Add(new CollectMove(city, picks, economy, true, how, card));
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    /// What the city can collect, taking each resource of the list from as many fields as it can before the next one.
    /// </summary>
    public static List<Harvest> Picks(
        GameState game, HexCoord city, IReadOnlyList<Resource> preference, bool freeEconomy = false,
        Activation? how = null, Card? card = null)
    {
        var picks = new List<Harvest>();
        var limit = game.HarvestLimit(city, how, card);
        var sources = game.Sources(city);
        foreach (var resource in preference)
        {
            foreach (var field in sources)
            {
                if (picks.Count >= limit || picks.Any(p => p.Field == field)
                                         || !game.Yields(city, field).Contains(resource))
                {
                    continue;
                }

                picks.Add(new Harvest(field, resource));
                if (game.CheckCollect(city, picks, freeEconomy, how, false, card) != TurnRefusal.None)
                {
                    picks.RemoveAt(picks.Count - 1);
                }
            }
        }

        return picks;
    }

    private static void Building(
        GameState game, PlayerColor color, HexCoord city, IReadOnlyList<Card> hand, List<BotMove> moves)
    {
        var cards = hand.Where(c => c.Effect == CardEffect.CityDevelopment).Cast<Card?>().Prepend(null).ToList();
        foreach (var how in Ways(game, city, CityTask.Build))
        {
            foreach (var card in cards)
            {
                foreach (var element in Enum.GetValues<CityElement>().Where(e => e != CityElement.Settlement))
                {
                    if (game.CheckBuild(city, element, how, card) != TurnRefusal.None
                        || game.BuildPrice(city, element, card).Suggest(r => game.Amount(color, r)) is null)
                    {
                        continue;
                    }

                    if (element == CityElement.Temple)
                    {
                        moves.AddRange(Tokens.Select(token => new BuildMove(city, element, token, null, how, card)));
                    }
                    else if (element == CityElement.Port)
                    {
                        moves.AddRange(game.SeasNextTo(city)
                            .Select(sea => new BuildMove(city, element, Sea: sea, How: how, Card: card)));
                    }
                    else
                    {
                        moves.Add(new BuildMove(city, element, How: how, Card: card));
                    }
                }
            }

            foreach (var wonder in game.WonderCards())
            {
                if (game.CheckWonder(city, wonder, how) == TurnRefusal.None
                    && game.WonderPrice(city, wonder).Suggest(r => game.Amount(color, r)) is not null)
                {
                    moves.Add(new WonderMove(city, wonder, how));
                }
            }
        }
    }

    // ----- recruiting -----

    private static void Recruiting(
        GameState game, PlayerColor color, HexCoord city, List<BotMove> moves, Random random)
    {
        foreach (var how in Ways(game, city, CityTask.Recruit).Where(way => way is not { Royal: true }))
        {
            var room = game.Capacity(city, how);
            foreach (var units in Orders(room, random))
            {
                foreach (var order in Paid(game, color, city, units))
                {
                    if (game.CheckRecruit(city, order, how) == TurnRefusal.None
                        && game.RecruitPrice(city, order).Suggest(r => game.Amount(color, r)) is not null)
                    {
                        moves.AddRange(Tokens.Take(game.NationalismPays(order) ? 2 : 1)
                            .Select(token => new RecruitMove(city, order, how, token)));
                    }
                }
            }
        }
    }

    // one kind of unit as often as the city takes, two kinds together, and a few mixed at random
    private static IEnumerable<Dictionary<UnitType, int>> Orders(int room, Random random)
    {
        foreach (var type in Units)
        {
            for (var count = 1; count <= room; count++)
            {
                yield return new() { [type] = count };
            }
        }

        if (room < 2)
        {
            yield break;
        }

        foreach (var first in Units)
        {
            foreach (var second in Units.Where(t => t > first))
            {
                yield return new() { [first] = 1, [second] = 1 };
                if (room > 2)
                {
                    yield return new() { [first] = 1, [second] = room - 1 };
                }
            }
        }

        for (var i = 0; i < 3; i++)
        {
            var mixed = new Dictionary<UnitType, int>();
            for (var unit = 0; unit < room; unit++)
            {
                var type = Units[random.Next(Units.Length)];
                mixed[type] = mixed.GetValueOrDefault(type) + 1;
            }

            yield return mixed;
        }
    }

    // the order paid for by resources or with mood, with the leader named and figures brought where the box is out
    private static IEnumerable<RecruitOrder> Paid(
        GameState game, PlayerColor color, HexCoord city, Dictionary<UnitType, int> units)
    {
        var plain = new RecruitOrder(units);
        var brought = new List<(UnitType Type, HexCoord From)>();
        foreach (var type in units.Keys)
        {
            var lacking = game.Short(plain, type);
            brought.AddRange(game.Spares(city, type)
                .SelectMany(spare => Enumerable.Repeat((type, spare.Field), spare.Count))
                .Take(lacking));
        }

        if (brought.Count > 0)
        {
            plain = plain with { Brought = brought };
        }

        List<RecruitOrder> orders = [plain];
        if (units.ContainsKey(UnitType.Settler) && game.Uses(color, Advance.Sanitation))
        {
            orders.Add(plain with { SettlerForMood = true });
        }

        if (units.ContainsKey(UnitType.Infantry) && game.Uses(color, Advance.Draft))
        {
            orders.Add(plain with { InfantryForMood = true });
        }

        if (units.ContainsKey(UnitType.Ship) && game.Has(color, CivPower.Mercenaries))
        {
            orders.Add(plain with { ShipForMood = true });
        }

        if (game.Has(color, CivPower.Shogunate))
        {
            orders.Add(plain with { Card = true });
        }

        return units.ContainsKey(UnitType.Leader) && game.PicksLeader(color)
            ? orders.SelectMany(order => game.LeadersLeft(color).Select(place => order with { Leader = place }))
            : orders;
    }

    // ----- moving -----

    private static void Marching(GameState game, PlayerColor color, List<BotMove> moves)
    {
        if (game.IsMoving)
        {
            moves.Add(new EndMarchMove());
        }

        if (game.GroupsLeft == 0)
        {
            return;
        }

        var roads = game.CanUseRoads;
        var fields = game.Hexes.Where(h => h.IsField).ToList();
        foreach (var from in game.Hexes.Where(h => h.Units.Keys.Any(u => u.Color == color)).Select(h => h.Coord))
        {
            var near = from.Neighbours().Where(game.Contains).ToList();
            var far = near.SelectMany(at => at.Neighbours()).Where(game.Contains).Distinct()
                .Except(near).Except([from]).ToList();
            var pirates = game.MovablePirates(from);
            foreach (var group in Groups(game, from))
            {
                var sailing = group.GetValueOrDefault(UnitType.Ship) > 0;
                // ships go as far as the sea does; on land it is a step, two by road
                var targets = sailing
                    ? fields.Where(h => h.Terrain == Terrain.Water || h.IsHidden).Select(h => h.Coord)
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

                if (!sailing)
                {
                    foreach (var to in near)
                    {
                        Try(from, to, group, into: UnitType.Ship);
                    }
                }

                if (game.CanMoveCity(from))
                {
                    foreach (var to in near)
                    {
                        Try(from, to, group, city: true);
                    }
                }
            }
        }

        void Try(
            HexCoord from, HexCoord to, IReadOnlyDictionary<UnitType, int> group, bool roads = false,
            UnitType? into = null, bool city = false, int pirates = 0)
        {
            if (game.CheckMove(from, to, group, roads, into, city, pirates) == TurnRefusal.None)
            {
                moves.Add(new MarchMove(from, to, group, roads, into, city, pirates));
            }
        }
    }

    // everything that can leave, the army, the army but one, the settlers, one of each kind, and the fleet
    private static List<Dictionary<UnitType, int>> Groups(GameState game, HexCoord from)
    {
        var all = Units.Select(type => (type, count: game.Pickable(from, type)))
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
        Add(all);
        Add(army);
        Add(army.Select((u, i) => i == 0 ? new(u.Key, u.Value - 1) : u));
        Add(all.Where(u => u.Key == UnitType.Settler));
        Add(all.Where(u => u.Key == UnitType.Ship));
        foreach (var (type, _) in all)
        {
            Add([new(type, 1)]);
        }

        return groups;
    }

    // ----- cultural influence -----

    private static void Influences(
        GameState game, IReadOnlyList<Card> hand, List<BotMove> moves)
    {
        var arts = game.Has(Ability.Arts) && game.CheckUse(Ability.Arts) == TurnRefusal.None;
        var delight = hand.Any(c => c.Effect == CardEffect.CulturalDelight);
        foreach (var from in game.InfluenceSources())
        {
            foreach (var by in arts ? [false, true] : new[] { false })
            {
                foreach (var target in game.InfluenceTargets(from, by))
                {
                    var cards = delight && game.CanChooseDelight(target) ? [false, true] : new[] { false };
                    foreach (var element in game.InfluenceableBuildings(target))
                    {
                        foreach (var card in cards)
                        {
                            if (game.CheckInfluence(from, target, element, by) == TurnRefusal.None)
                            {
                                moves.Add(new InfluenceMove(from, target, element, Arts: by, Card: card));
                            }
                        }
                    }

                    foreach (var (owner, type) in game.InfluenceableUnits(target))
                    {
                        if (game.CheckWinOver(from, target, owner, type, by) == TurnRefusal.None)
                        {
                            moves.Add(new InfluenceMove(from, target, Unit: (owner, type), Arts: by));
                        }
                    }
                }
            }
        }
    }

    // ----- cards played on one's turn -----

    private static void Cards(GameState game, PlayerColor color, IReadOnlyList<Card> hand, List<BotMove> moves)
    {
        void Add(Func<GameState, bool> act, CardUse use) =>
            moves.Add(Other(Choice.Card, (g, _) => act(g), use));

        foreach (var card in hand.Where(game.HasTurnPart))
        {
            if (game.CheckPlayFromHand(color, card) != TurnRefusal.None)
            {
                continue;
            }

            if (game.NeedsAnnouncing(card))
            {
                Add(g => g.Announce(card), new(card, Announced: true));
                continue;
            }

            switch (game.NeedOf(card))
            {
                case CardNeed.Nothing:
                    Add(g => g.PlayOutright(card), new(card));
                    break;

                case CardNeed.Player:
                    foreach (var other in game.Targets(card))
                    {
                        Add(g => g.PlayOnPlayer(card, other), new(card, On: other));
                    }

                    break;

                case CardNeed.City:
                    foreach (var city in game.CardCities(card))
                    {
                        Add(g => g.PlayInCity(card, city), new(card, city));
                        foreach (var again in game.CardCities(card, city).Where(_ =>
                                     card.Effect == CardEffect.HeroicGeneral))
                        {
                            Add(g => g.PlayInCity(card, city, again), new(card, city, again));
                        }
                    }

                    if (card.Effect == CardEffect.Explorers && game.CanExploreNearby)
                    {
                        Add(g => g.PlayExplorers(card, null), new(card));
                    }

                    break;
            }
        }
    }

    // ----- what advances and wonders let do besides the actions -----

    private static void Abilities(
        GameState game, PlayerColor color, IReadOnlyList<Card> hand, List<BotMove> moves)
    {
        void Add(Func<GameState, bool> act, object about) =>
            moves.Add(Other(Choice.Ability, (g, _) => act(g), about));

        foreach (var ability in Enum.GetValues<Ability>().Where(game.Has))
        {
            if (game.CheckUse(ability) != TurnRefusal.None)
            {
                continue;
            }

            switch (ability)
            {
                case Ability.Taxes:
                    var take = TaxTake(game, color);
                    if (take.Count > 0)
                    {
                        Add(g => g.Tax(take), ability);
                    }

                    break;

                case Ability.Sports:
                    foreach (var city in game.CheerableCities())
                    {
                        for (var levels = 1; levels <= GameState.SportsLevels; levels++)
                        {
                            var up = levels;
                            Add(g => g.Sport(city, up), new SportsDay(city, up));
                        }
                    }

                    break;

                case Ability.Theatre:
                    foreach (var token in Tokens)
                    {
                        Add(g => g.UseAbility(Ability.Theatre, token), new TokenSwap(token));
                    }

                    break;

                case Ability.Bartering or Ability.Statue:
                    foreach (var card in hand.Where(c => GameState.Takes(ability, c.Kind)).Cast<Card?>()
                                 .DefaultIfEmpty(null))
                    {
                        foreach (var gain in new[] { Resource.Gold, Resource.CultureToken })
                        {
                            // the statue gives an action, whatever is asked for with it: what matters is the card
                            Add(g => g.UseAbility(ability, gain, card),
                                ability == Ability.Bartering ? new Bartered(card, gain) : new StatueGift(card));
                        }
                    }

                    break;

                // taken along with another action
                case Ability.Voting or Ability.Arts or Ability.FreeEconomy:
                    break;

                default:
                    Add(g => g.UseAbility(ability), ability);
                    break;
            }
        }
    }

    // as much as the taxes yield, the ones there is least of first and gold before the others as short
    internal static Dictionary<Resource, int> TaxTake(GameState game, PlayerColor color)
    {
        var take = new Dictionary<Resource, int>();
        for (var i = 0; i < game.TaxYield; i++)
        {
            foreach (var resource in game.TaxResources
                         .OrderBy(r => game.Amount(color, r) + take.GetValueOrDefault(r))
                         .ThenByDescending(r => r == Resource.Gold))
            {
                take[resource] = take.GetValueOrDefault(resource) + 1;
                if (game.CheckTaxes(take) == TurnRefusal.None)
                {
                    break;
                }

                if (--take[resource] == 0)
                {
                    take.Remove(resource);
                }
            }
        }

        return take;
    }

    // ----- leaders and civilizations -----

    private static void Deeds(GameState game, List<BotMove> moves)
    {
        void Add(Func<GameState, bool> act, object about) =>
            moves.Add(Other(Choice.Deed, (g, _) => act(g), about));

        foreach (var deed in game.Deeds.Where(d => game.CheckDeed(d) == TurnRefusal.None))
        {
            Add(g => g.Perform(deed), deed);
        }

        if (game.DecreeCity is { } seat)
        {
            for (var levels = 1; levels <= game.MoodSteps(seat); levels++)
            {
                var up = levels;
                if (game.CheckDecree(up) == TurnRefusal.None)
                {
                    Add(g => g.Decree(up), new Decreed(up));
                }
            }
        }

        if (game.OffersGathering && game.CheckGather() == TurnRefusal.None)
        {
            foreach (var token in Tokens)
            {
                Add(g => g.Gather(token), new Gathered(token));
            }
        }

        foreach (var element in game.OfferedReversions.Where(e => game.CheckRevert(e) == TurnRefusal.None))
        {
            Add(g => g.Revert(element), new Reverted(element));
        }

        foreach (var removed in game.RebuildRemovals)
        {
            foreach (var added in game.RebuildAdditions(removed))
            {
                Add(g => g.Rebuild(removed, added), new Rebuilt(removed, added));
            }
        }

        foreach (var errand in game.Errands)
        {
            foreach (var step in game.ErrandSteps(errand))
            {
                Add(g => g.RunErrand(errand, step), new ErrandRun(errand, step));
            }
        }

        foreach (var field in game.BoxerFields)
        {
            Add(g => g.Exchange([new Exchange(field, 1, 0)]), "box");
            Add(g => g.Exchange([new Exchange(field, 0, 1)]), "box");
        }
    }

    // what may be taken up or let be
    private static void Offers(GameState game, List<BotMove> moves)
    {
        void Add(Func<GameState, Random, bool> act, object about) =>
            moves.Add(Other(Choice.Offer, act, about));

        // a person says themselves what they take or lose
        if (game.Gifts is [var gift, ..] && (game.IsBot(gift.Player) || game.IsIbo(gift.Player)))
        {
            for (var i = 0; i < gift.Options.Count; i++)
            {
                var option = i;
                Add((g, _) => g.TakeGift(option), "gift");
            }
        }

        foreach (var resource in game.GoldSources())
        {
            Add((g, _) => g.SwapForGold(resource), resource);
        }

        if (game.GoldSources().Count > 0)
        {
            Add((g, _) =>
            {
                g.EndGoldSwaps();
                return true;
            }, "goldend");
        }

        if (game.Spying is not null)
        {
            foreach (var theirs in game.SpiedCards())
            {
                foreach (var mine in game.CardsToGive(theirs))
                {
                    Add((g, _) => g.SwapSpied(theirs.Id, mine.Id), "spy");
                }
            }

            Add((g, _) =>
            {
                g.EndSpying();
                return true;
            }, "spyend");
        }

        if (game.Delighted is not null)
        {
            foreach (var type in game.DelightChoices().Cast<UnitType?>().Append(null))
            {
                Add((g, _) => g.LeaveInVillage(type), "village");
            }
        }

        foreach (var advance in game.LibraryChoices())
        {
            Add((g, _) => g.Borrow(advance), advance);
        }

        foreach (var sea in game.Hexes.Where(h => h.Terrain == Terrain.Water).Select(h => h.Coord))
        {
            if (game.CheckBoard(sea) == TurnRefusal.None)
            {
                Add((g, _) => g.BoardPirates(sea), "board");
            }
        }
    }
}
