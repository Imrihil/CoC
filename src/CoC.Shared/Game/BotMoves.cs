namespace CoC.Game;

/// <summary>
/// The moves a bot has at the moment: the answers to what the table waits for, or else what can be done in its turn
/// or its step of the status phase. They are offered generously; the rules have the last word when one is run. Only
/// what a player at the table may see is looked at.
/// </summary>
public static partial class BotMoves
{
    // what is collected, given or paid in when nothing says which
    private static readonly Resource[] Goods =
        [Resource.Food, Resource.Wood, Resource.Ore, Resource.Gold, Resource.Ideas];

    private static readonly Resource[] Tokens = [Resource.MoodToken, Resource.CultureToken];

    public static List<BotMove> For(GameState game, PlayerColor color, Random random)
    {
        var moves = new List<BotMove>();
        if (game.Phase != GamePhase.Play || game.Stage == GameStage.Over)
        {
            return moves;
        }

        // the sea routes are worked out once for all the moves looked at
        using var routes = game.KeepRoutes();
        if (game.IboAsk is not null)
        {
            moves.Add(Other(Choice.Offer, (g, _) => g.AnswerIboCard(color), "keep"));
            moves.Add(Other(Choice.Offer, (g, _) => g.AnswerIboCard(null), "pass"));
            return moves;
        }

        var waiting = game.Waiting.ToList();
        if (waiting.FirstOrDefault(wait => wait.Kind <= PendingKind.Event) is { } holding)
        {
            Holding(game, color, holding.Kind, moves, random);
            return moves;
        }

        foreach (var wait in waiting.Where(wait => wait.Player == color))
        {
            Owed(game, color, wait.Kind, moves);
        }

        if (color != game.CurrentPlayer)
        {
            return moves;
        }

        if (game.Stage == GameStage.Summary)
        {
            Summary(game, color, moves);
        }
        else
        {
            Turn(game, color, moves, random);
        }

        return moves;
    }

    private static OtherMove Other(Choice kind, Func<GameState, Random, bool> act, object? about = null) =>
        new(kind, act, about);

    // the bot's own cards: nobody else's are ever looked at
    private static IReadOnlyList<Card> Hand(GameState game, PlayerColor color) =>
        game.Cards is { } source ? game.InHand(color, source.Hand(color)) : [];

    // ----- what stops everything else -----

    private static void Holding(
        GameState game, PlayerColor color, PendingKind kind, List<BotMove> moves, Random random)
    {
        switch (kind)
        {
            case PendingKind.Roll:
                moves.Add(Other(Choice.Roll, (g, _) => g.ResolveInfluence(true), "pay"));
                moves.Add(Other(Choice.Roll, (g, _) => g.ResolveInfluence(false), "let"));
                moves.Add(Other(Choice.Roll, (g, dice) => g.RerollInfluence(dice), "again"));
                break;
            case PendingKind.Battle:
                Battle(game, color, moves);
                break;
            case PendingKind.Aftermath:
                Aftermath(game, moves);
                break;
            case PendingKind.CrowdedCity:
                foreach (var step in game.ErrandSteps(Errand.Deploy))
                {
                    moves.Add(Other(Choice.Deed, (g, _) => g.RunErrand(Errand.Deploy, step), step));
                }

                break;
            case PendingKind.Trade:
                Trade(game, moves);
                break;
            case PendingKind.Raid:
                Raid(game, moves);
                break;
            case PendingKind.Chore:
                Chore(game, moves);
                break;
            case PendingKind.Barter:
                Barter(game, color, moves, random);
                break;
            case PendingKind.Event:
                Event(game, color, moves);
                break;
        }
    }

    private static void Aftermath(GameState game, List<BotMove> moves)
    {
        foreach (var city in game.AftermathCities())
        {
            moves.Add(Other(Choice.Aftermath, (g, _) => g.SettleAftermath(city), city));
        }

        moves.Add(Other(Choice.Aftermath, (g, _) => g.SkipAftermath(), "skip"));
        foreach (var type in Enum.GetValues<UnitType>().Where(game.CanDrop))
        {
            moves.Add(Other(Choice.Casualty, (g, _) => g.DropCargo(type), type));
        }

        foreach (var token in Tokens)
        {
            moves.Add(Other(Choice.Aftermath, (g, _) => g.TakePirateToken(token), token));
        }
    }

    private static void Trade(GameState game, List<BotMove> moves)
    {
        foreach (var choice in new[]
                 {
                     game.SuggestTrade(), game.SuggestTrade(pay: false),
                     new TradeChoice(new Dictionary<Resource, int>(), []),
                 })
        {
            moves.Add(Other(Choice.Trade, (g, _) => g.TakeTrade(choice), choice));
        }
    }

    private static void Raid(GameState game, List<BotMove> moves)
    {
        if (game.Raid is not { } raid)
        {
            return;
        }

        void Add(Func<GameState, bool> act, object about) =>
            moves.Add(Other(Choice.Raid, (g, _) => act(g), about));

        if (game.SullaDue is not null)
        {
            Add(g => g.AnswerSulla(true), "go");
            Add(g => g.AnswerSulla(false), "stay");
        }

        foreach (var site in game.BarrenSites())
        {
            Add(g => g.LayWaste(site), site);
        }

        foreach (var site in game.BarbarianSites())
        {
            Add(g => g.BarbariansSettle(site), site);
        }

        foreach (var city in raid.Fields.Distinct())
        {
            foreach (var type in game.BarbarianRecruits(city))
            {
                Add(g => g.Reinforce(city, type), city);
            }
        }

        foreach (var from in game.MarchingArmies())
        {
            foreach (var to in game.MarchTargets(from))
            {
                Add(g => g.March(from, to), new BarbarianStep(from, to));
                foreach (var goods in Goods.Concat(Tokens))
                {
                    Add(g => g.March(from, to, goods), new BarbarianStep(from, to));
                }
            }
        }

        foreach (var field in game.HoldableArmies())
        {
            Add(g => g.HoldArmy(field), field);
        }

        foreach (var player in game.CanSteerBarbarians)
        {
            Add(g => g.SteerBarbarians(player, Resource.Gold), "steer");
            Add(g => g.SteerBarbarians(player, Resource.CultureToken), "steer");
        }

        if (game.CanDeclineSteering)
        {
            Add(g => g.DeclineSteering(), "decline");
        }

        Add(g => g.EndHire(), "end");
        foreach (var sea in game.PirateFields())
        {
            Add(g => g.RecallPirates(sea), sea);
        }

        foreach (var sea in game.PirateSeas())
        {
            Add(g => g.PlacePirates(sea), sea);
        }

        foreach (var goods in game.TributeGoods())
        {
            Add(g => g.PayTribute(goods), goods);
        }

        foreach (var city in game.TributeCities())
        {
            Add(g => g.PayTributeInMood(city), city);
        }
    }

    // a question of a card: its answers go by their number, and a new tile takes its harbour from the map
    private static void Chore(GameState game, List<BotMove> moves)
    {
        var labels = game.ChoreOptions();
        var fields = game.ChoreFields();
        var seats = game.ChoreSeats();
        var forfeits = game.ChoreForfeits();
        var gains = game.ChoreGains();
        for (var i = 0; i < labels.Count; i++)
        {
            var at = i;
            moves.Add(Other(Choice.Chore, (g, _) => g.DoChore(at),
                new ChoreAnswer(game.Chore!.Kind, labels[i], fields[i], seats[i], forfeits[i], gains[i])));
        }

        if (game.Laying is not null)
        {
            foreach (var field in game.Hexes.Select(hex => hex.Coord))
            {
                moves.Add(Other(Choice.Chore, (g, _) => g.PointOutHarbour(field), field));
            }
        }
    }

    // an exchange offered to the bot: it hands over cards of the kinds asked for, or calls it off
    private static void Barter(GameState game, PlayerColor color, List<BotMove> moves, Random random)
    {
        if (game.Barter is not { } offer)
        {
            return;
        }

        var cards = new List<string>();
        // an objective least likely to be met goes first
        var hand = game.BarterCards(color)
            .OrderBy(card => card.Kind == CardKind.Objective ? HeuristicBrain.Keeping(game, color, card) : 0)
            .ThenBy(_ => random.Next())
            .ToList();
        foreach (var (kind, count) in offer.AskCards)
        {
            cards.AddRange(hand.Where(card => card.Kind == kind).Take(count).Select(card => card.Id));
        }

        moves.Add(Other(Choice.Barter, (g, _) => g.AcceptBarter(cards), offer));
        moves.Add(Other(Choice.Barter, (g, _) => g.CancelBarter(), "no"));
    }

    // the event card drawn: drawn by hand, its sign seen to, kept, carried out or put away
    private static void Event(GameState game, PlayerColor color, List<BotMove> moves)
    {
        if (game.CanDrawEvent)
        {
            moves.Add(Other(Choice.Event, (g, _) => g.DrawEventCard(), "draw"));
            if (game.AwaitsEventChoice)
            {
                moves.Add(Other(Choice.Event, (g, _) => g.DrawEventCard(signOnly: true), "sign"));
            }
        }

        if (game.CanStartRaid)
        {
            moves.Add(Other(Choice.Event, (g, _) => g.LandTurnsBarren(), "barren"));
            moves.Add(Other(Choice.Event, (g, _) => g.BarbariansArrive(), "arrive"));
            moves.Add(Other(Choice.Event, (g, _) => g.BarbariansMove(), "march"));
            moves.Add(Other(Choice.Event, (g, _) => g.PiratesArrive(), "pirates"));
        }

        var drawn = game.DrawnEvent;
        if (drawn is not null)
        {
            if (game.CanKeep(color, drawn))
            {
                moves.Add(Other(Choice.Event, (g, _) => g.KeepDrawnEvent(color, drawn), "keep"));
            }

            moves.Add(Other(Choice.Event, (g, _) => g.FinishEvent(drawn), "resolve"));
        }

        if (game.CanSkipEvent(drawn))
        {
            moves.Add(Other(Choice.Event, (g, _) =>
            {
                g.SkipEvent(drawn);
                return true;
            }, "skip"));
        }

        if (color == game.CurrentPlayer)
        {
            Deeds(game, moves);
        }
    }

    // ----- what only holds up the end of the turn -----

    private static void Owed(GameState game, PlayerColor color, PendingKind kind, List<BotMove> moves)
    {
        switch (kind)
        {
            case PendingKind.Dogma:
                foreach (var advance in game.DogmaChoices())
                {
                    moves.Add(Other(Choice.Owed, (g, _) => g.TakeDogmaAdvance(advance), advance));
                }

                moves.Add(Other(Choice.Owed, (g, _) => g.SkipDogma(), "skip"));
                break;
            case PendingKind.Lighthouse:
                foreach (var sea in game.LighthouseSeas())
                {
                    moves.Add(Other(Choice.Owed, (g, _) => g.PlaceLighthouseShip(sea), sea));
                }

                moves.Add(Other(Choice.Owed, (g, _) => g.SkipLighthouse(), "skip"));
                break;
            case PendingKind.Discard:
                foreach (var card in Hand(game, color))
                {
                    moves.Add(Other(Choice.Owed, (g, _) => g.DiscardOwed(card), card));
                }

                break;
            case PendingKind.Swap:
                foreach (var advance in game.SwapChoices(color))
                {
                    moves.Add(Other(Choice.Owed, (g, _) => g.TakeSwap(color, advance), advance));
                }

                break;
            case PendingKind.Goal:
                foreach (var taken in game.OfferedGoals().Select(card => card.Id).Append(null))
                {
                    foreach (var given in game.OwnGoals().Select(card => card.Id).Append(null))
                    {
                        moves.Add(Other(Choice.Owed, (g, _) => g.ChooseGoal(taken, given), taken));
                    }
                }

                break;
            case PendingKind.Study:
                foreach (var advance in Enum.GetValues<Advance>())
                {
                    if (game.CheckBuyAdvance(advance, Study.Second) == TurnRefusal.None)
                    {
                        moves.Add(new AdvanceMove(advance, Study.Second));
                    }
                }

                break;
        }
    }

    // ----- the status phase -----

    private static void Summary(GameState game, PlayerColor color, List<BotMove> moves)
    {
        foreach (var (card, _, cost) in game.PaidOffers())
        {
            moves.Add(Other(Choice.Summary, (g, _) => g.AnswerPaidGoal(card.Id, cost, true), card));
            moves.Add(Other(Choice.Summary, (g, _) => g.AnswerPaidGoal(card.Id, cost, false), "leave"));
        }

        foreach (var card in game.ObjectiveChoices())
        {
            moves.Add(Other(Choice.Summary, (g, _) => g.ChooseObjective(card.Id), card));
        }

        if (game.InFreeAdvance)
        {
            foreach (var advance in Enum.GetValues<Advance>())
            {
                if (game.CheckFreeAdvance(advance) == TurnRefusal.None)
                {
                    moves.Add(new FreeAdvanceMove(advance));
                }
            }
        }

        if (game.CanContinueSummary)
        {
            moves.Add(Other(Choice.Summary, (g, _) => g.ContinueSummary(), "continue"));
        }

        foreach (var city in game.RazableCities())
        {
            moves.Add(Other(Choice.Summary, (g, _) => g.Raze(city), city));
        }

        Governments(game, color, moves);
        foreach (var first in game.TurnOrder)
        {
            moves.Add(Other(Choice.Summary, (g, _) => g.ChooseFirstPlayer(first), first));
        }

        if (game.CanSkipSummaryStep)
        {
            moves.Add(Other(Choice.Summary, (g, _) => g.SkipSummaryStep(), "skip"));
        }

        if (game.EventDue == color)
        {
            Deeds(game, moves);
        }
    }

    // a new form of government, with its first advance and the next ones in their order, as many as there are now
    private static void Governments(GameState game, PlayerColor color, List<BotMove> moves)
    {
        if (game.Government(color) is not { } now)
        {
            return;
        }

        var more = game.AdvanceCount(color, now) - 1;
        foreach (var to in game.GovernmentChoices())
        {
            // every way the cubes can lie in the new form, not only the first advances of it
            var rest = to.All().Where(a => a != to.Top()).ToList();
            foreach (var others in Combinations(rest, more))
            {
                moves.Add(Other(Choice.Summary, (g, _) => g.ChangeGovernment(to, others),
                    new GovernmentChange(to, others)));
            }
        }

        static IEnumerable<List<Advance>> Combinations(List<Advance> from, int take)
        {
            if (take == 0)
            {
                yield return [];
                yield break;
            }

            for (var at = 0; at <= from.Count - take; at++)
            {
                foreach (var rest in Combinations(from.Skip(at + 1).ToList(), take - 1))
                {
                    yield return [from[at], .. rest];
                }
            }
        }
    }
}

/// <summary>
/// One of the answers to the question of a card: its kind, how it reads, its fields, its player, what it gives up
/// and the token it brings.
/// </summary>
public sealed record ChoreAnswer(
    ChoreKind Kind, string Label, IReadOnlyList<HexCoord> Fields, PlayerColor? Seat, Forfeit? Forfeit = null,
    Resource? Gets = null);

/// <summary>A form of government moved to, with the advances of it the cubes go to beside its first.</summary>
public sealed record GovernmentChange(AdvanceGroup To, IReadOnlyList<Advance> Others);

/// <summary>A barbarian army sent from one field to the next.</summary>
public sealed record BarbarianStep(HexCoord From, HexCoord To);

/// <summary>The theatre, giving a token of one kind for one of the other.</summary>
public sealed record TokenSwap(Resource Given);

/// <summary>Bartering: the card thrown away, none without a deck, and what is got for it.</summary>
public sealed record Bartered(Card? Card, Resource Gain);

/// <summary>A card played on the own turn: in a city, on a second one, on a player, or only said first.</summary>
public sealed record CardUse(
    Card Card, HexCoord? City = null, HexCoord? Again = null, PlayerColor? On = null, bool Announced = false);

/// <summary>The objective card given to the great statue, none without a deck.</summary>
public sealed record StatueGift(Card? Card);

/// <summary>Caesar's decree: that many levels of mood for his city.</summary>
public sealed record Decreed(int Levels);

/// <summary>Cyrus gathering tokens of the kind.</summary>
public sealed record Gathered(Resource Token);

/// <summary>Suiko winning a piece of her city back.</summary>
public sealed record Reverted(CityElement Element);

/// <summary>Wak Chanil putting one building up in place of another.</summary>
public sealed record Rebuilt(CityElement Removed, CityElement Added);

/// <summary>One step of a move only some have.</summary>
public sealed record ErrandRun(Errand Errand, ErrandStep Step);

/// <summary>A culture token for each level the mood of the city goes up.</summary>
public sealed record SportsDay(HexCoord City, int Levels);
