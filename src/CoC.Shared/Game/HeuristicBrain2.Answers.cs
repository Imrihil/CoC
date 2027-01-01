namespace CoC.Game;

// the answers to what the table asks, and the moves beside the actions
public sealed partial class HeuristicBrain2
{
    private static double Answering(View view, OtherMove move) => move.Kind switch
    {
        Choice.Roll => Rolling(view, move.About),
        Choice.Battle => Fighting(view, (BattlePress)move.About!),
        Choice.Casualty => Losing((UnitType)move.About!),
        Choice.Aftermath => move.About switch
        {
            HexCoord => 3,
            "skip" => 1,
            Resource.CultureToken => 3,
            _ => 2,
        },
        Choice.Trade => Routes(view, (TradeChoice)move.About!),
        Choice.Raid => Raiding(view, move.About!),
        // besides its answers a new tile takes its harbour from the map
        Choice.Chore => move.About is ChoreAnswer answer ? Chosen(view, answer) : 1,
        Choice.Barter => Exchanging(view, move.About!),
        Choice.Event => move.About switch
        {
            "draw" => 10,
            "sign" or "barren" or "arrive" or "march" or "pirates" => 8,
            "keep" => 7,
            "resolve" => 6,
            _ => 1,
        },
        Choice.Owed => move.About switch
        {
            Advance advance => 2 + view.Worth(advance),
            // the weakest card goes first
            Card card => card.Kind switch
            {
                CardKind.Action => -1,
                CardKind.Objective => -2 - view.Held(card),
                _ => -3,
            },
            "skip" => 0,
            _ => 1,
        },
        Choice.Summary => move.About switch
        {
            Card card => Summarised(view, card),
            GovernmentChange change => Governing(view, change),
            "leave" => 0,
            "continue" => 1,
            "skip" => 0.5,
            PlayerColor first => first == view.Color ? 2 : 1,
            HexCoord => -5,
            _ => -2,
        },
        // a card for the fight or for the turn is worth what it does
        Choice.Card => move.About switch
        {
            CardUse use => PerPoint * Playing(view, use),
            BattleUse use => Fought(view, use),
            _ => 0,
        },
        Choice.Ability => Using(view, move),
        Choice.Deed => move.About switch
        {
            "box" => Never,
            // a recruit sent out of a crowded city
            ErrandStep => 3,
            _ => PerPoint * Exercising(view, move.About!),
        },
        Choice.Offer => Offered(view, move.About!),
        _ => 0,
    };

    // ----- a culture roll short of success -----

    // paying up, throwing again or letting go, by what the attempt would win against the culture it takes:
    // a building is a point and what its owner loses, a unit won over is one more here and one fewer there
    private static double Rolling(View view, object? about)
    {
        if (view.Game.PendingRoll is not { } attempt)
        {
            return about switch { "pay" => 5, "again" => 3, _ => 1 };
        }

        var target = view.Game[attempt.Target];
        var gain = attempt.Unit is { } type
            ? view.UnitWorth(type) * (1 + TheirLosses * view.Weight(attempt.Owner))
            : 1 + (attempt.Element != CityElement.Settlement
                   && target.CityElements.TryGetValue(attempt.Element, out var held)
                ? view.Weight(held)
                : 0);
        double Paid(int roll) => gain - view.Outlay(
            Price.Of(Math.Max(0, GameState.InfluenceSuccess - roll), Resource.CultureToken));

        return about switch
        {
            "pay" => PerPoint * Paid(attempt.Roll),
            // the second throw, and paying up after it where that still pays
            "again" => PerPoint * Enumerable.Range(1, 6)
                .Select(face => face + (view.Game.Uses(view.Color, Advance.Conversion) ? 1 : 0))
                .Select(roll => roll >= GameState.InfluenceSuccess ? gain : Math.Max(0, Paid(roll)))
                .Average(),
            _ => 0,
        };
    }

    // ----- the status phase -----

    // a goal card taken for its price, or the one kept of those drawn: what it may come to, less what it costs
    private static double Summarised(View view, Card card)
    {
        foreach (var offer in view.Game.PaidOffers())
        {
            if (offer.Card.Id == card.Id)
            {
                return PerPoint * (GameState.ObjectivePoints - view.Outlay(Price.Of(2, offer.Cost)));
            }
        }

        return 3 + PerPoint * view.Held(card);
    }

    // another form of government: what its advances are worth against the ones given up, and only where the
    // new form is plainly better, since the old one is known and the new one has to be played into
    private static double Governing(View view, GovernmentChange change)
    {
        if (view.Game.Government(view.Color) is not { } now)
        {
            return -2;
        }

        var gained = change.Others.Prepend(change.To.Top()).Sum(view.Worth);
        var given = now.All().Where(advance => view.Game.HasAdvance(view.Color, advance)).Sum(view.Worth);
        return 0.7 + gained - given;
    }

    // what giving up the token costs, a mood token a main city waits for costing its place there as well
    private static double TokenCost(View view, Resource? token) =>
        token is not { } given
            ? 0
            : view.Outlay(Price.Of(1, given))
              + (given == Resource.MoodToken
                 && view.Game.Amount(view.Color, given) <= view.TokensWanted
                  ? 0.3
                  : 0);

    // ----- battles -----

    private static double Fighting(View view, BattlePress press)
    {
        if (view.Game.Battle is not { } battle)
        {
            return 0;
        }

        var side = battle.Side(press.Attacker);
        return press.What switch
        {
            "throw" or "ready" => ThrowScore,
            "steel" => side.SteelWeapons ? Never : 6,
            "siege" => battle.NoFortressDie || battle.NoFortressCancel ? Never : 6,
            // culture for combat value, each point of it worth less than the one before: only where what it
            // brings is worth more than the tokens, and then as much of it as pays
            "immortals" => side.Immortals == 0
                ? ThrowScore + PerPoint * (0.22 * press.Amount / (1 + 0.25 * (press.Amount - 1))
                                           - view.Outlay(Price.Of(press.Amount, Resource.CultureToken)))
                : Never,
            "akbar" => side.Akbar ? Never : 6,
            "gotoba" => side.GoToba ? Never : 6,
            "breaksiege" => side.BreakSiege ? Never : 6,
            "trojan" => 6,
            // one hit more for a token: the cheaper token first, and no mood token a main city is waiting for
            "boost" => ThrowScore + PerPoint * (0.35 - TokenCost(view, press.Token)),
            "fireworks" or "ward" => 6,
            "decline" => ThrowScore,
            // an elephant's die stops a hit unless told otherwise, and it is left at that
            "elephant" => Never,
            "fight" => WorthFighting(view) ? 5 : 3,
            "withdraw" => 4,
            "dido" => 2,
            _ => 3,
        };
    }

    // whether going on is likely to bring more than it costs; only the attacker is ever asked
    private static bool WorthFighting(View view) => view.Game.Battle is { } battle
        && view.Assault(battle.Field, BattleOdds.Force.Of(view.Game.Fighters(true))) > 0;

    private static double Losing(UnitType type) => type switch
    {
        UnitType.Infantry => -1,
        UnitType.Cavalry or UnitType.Ship => -2,
        UnitType.Elephant => -3,
        UnitType.Settler => -6,
        _ => -10,
    };

    // ----- events -----

    private static double Raiding(View view, object about)
    {
        if (about is BarbarianStep step)
        {
            return view.Steering(step);
        }

        if (about is HexCoord field)
        {
            // as far from one's own cities as it can be, or where the most defenders are
            var cities = view.Game.Cities(view.Color);
            var away = cities.Count == 0 ? 0 : cities.Min(city => city.Apart(field));
            var guard = view.Game[field].CityOwner == view.Color ? view.Game[field].ArmySize : 0;
            return 3 + Math.Min(away, 4) * 0.5 + guard;
        }

        return about switch
        {
            // tribute comes from what there is most of
            // and no mood token while a main city waits for one
            Resource goods => 1 + view.Game.Amount(view.Color, goods) * 0.2
                              - (goods == Resource.MoodToken && view.Game.Amount(view.Color, goods) <= view.TokensWanted
                                  ? 2
                                  : 0),
            "go" => 1,
            "steer" => 2,
            _ => 1.5,
        };
    }

    // what an answer that gives nothing up scores beside those that do
    private const double Kept = 10;

    // what a card asks: what is given up for good is weighed against what is paid for it, what harms goes where
    // there is least to lose, what helps where there is most
    private static double Chosen(View view, ChoreAnswer answer)
    {
        if (answer.Forfeit is { } forfeit)
        {
            return Kept + PerPoint * (view.Paid(forfeit) - view.Loss(forfeit));
        }

        if (answer.Gets is { } token)
        {
            return view.Wants(token);
        }

        // below nothing for a worse mood, which myths would save for a token
        if (view.MoodAnswer(answer) is { } mood)
        {
            return 5 + mood;
        }

        if (answer.Fields.Count == 0)
        {
            // stopping, or another way out than giving something up, which may cost something of its own
            return answer.Kind switch
            {
                ChoreKind.RevolutionGovernment => Kept - 0.2 * PerPoint,
                // a card thrown away
                ChoreKind.Pandemic => Kept - 0.6 * PerPoint,
                ChoreKind.Quake or ChoreKind.Uprising or ChoreKind.Brutus => Kept,
                ChoreKind.Anger or ChoreKind.LowerMood or ChoreKind.CivilWar => 4.7,
                // stopping there, between the exchange that is wanted and the one that is not
                ChoreKind.Exchange => 1.5,
                _ => 1,
            };
        }

        double worth = 0;
        foreach (var field in answer.Fields.Where(view.Game.Contains))
        {
            var hex = view.Game[field];
            worth += hex.CityOwner == view.Color ? hex.CitySize * 1.0 : 0;
            worth += hex.Units.Where(u => u.Key.Color == view.Color).Sum(u => u.Value * 0.5);
        }

        return answer.Kind is ChoreKind.GiveFood or ChoreKind.Anger or ChoreKind.LowerMood or ChoreKind.LoseUnit
            or ChoreKind.Uprising or ChoreKind.CivilWar or ChoreKind.Fire or ChoreKind.Volcano or ChoreKind.Quake
            or ChoreKind.Pandemic
            ? 5 - worth
            : 1 + worth + answer.Fields.Where(view.Game.Contains).Sum(view.Spot) * 0.1;
    }

    // ----- trade -----

    private static double Routes(View view, TradeChoice choice) =>
        PerPoint * view.Gain(choice.Goods.SelectMany(good => Enumerable.Repeat(good.Key, good.Value)))
        - choice.Paid.Count * 0.5;

    // a bot gives little away: it agrees only to what brings it twice what it costs
    private static double Exchanging(View view, object about)
    {
        if (about is not BarterOffer offer)
        {
            return 0;
        }

        static double Value(IReadOnlyDictionary<Resource, int> goods) =>
            goods.Sum(good => good.Value * good.Key switch
            {
                Resource.Gold => 1.5,
                Resource.Ideas => 1.2,
                Resource.MoodToken or Resource.CultureToken => 0.8,
                _ => 1.0,
            });

        var gets = Value(offer.Give) + 2.5 * offer.GiveCards.Count;
        var gives = Value(offer.Ask) + 3.0 * offer.AskCards.Values.Sum();
        return gives > 0 && gets >= 2 * gives && !GivesAway(view, offer) ? 5 : -5;
    }

    // whether the bartering would cost an objective worth keeping, the least promising ones being given
    private static bool GivesAway(View view, BarterOffer offer) =>
        offer.AskCards.TryGetValue(CardKind.Objective, out var count)
        && view.Game.BarterCards(view.Color)
            .Where(card => card.Kind == CardKind.Objective)
            .Select(view.Likely)
            .Order()
            .Take(count)
            .Any(likely => likely >= View.FarGoal);

    // ----- abilities and offers -----

    private static double Using(View view, OtherMove move) => move.About switch
    {
        // a mood token for a main city that wants one, or one there is no use for given for culture
        TokenSwap swap => swap.Given == Resource.CultureToken
            ? view.Wants(Resource.MoodToken) > view.Wants(Resource.CultureToken) ? 3 : -1
            : view.Game.Amount(view.Color, Resource.MoodToken) > view.TokensWanted + 1
              && view.Game.Amount(view.Color, Resource.CultureToken) < 2 ? 1.5 : -1,
        SportsDay day => PerPoint * (view.MoodGain(day.City, view.Game[day.City].Mood,
                                        day.Levels == 1 && view.Game[day.City].Mood == Mood.Angry
                                            ? Mood.None
                                            : Mood.Happy)
                                    - view.Outlay(Price.Of(day.Levels, Resource.CultureToken))),
        // what is got for the card, against what the card may still bring
        Bartered barter => PerPoint * (view.ValueOfOne(barter.Gain) - view.Held(barter.Card)),
        Ability.Taxes => PerPoint * Taxing(view, move),
        // an action more than the three, for what it costs
        Ability.AbsolutePower => PerPoint * (PerAction - view.Outlay(view.Game.Fee(Ability.AbsolutePower))),
        // and for the objective given up, never one met or nearly so
        StatueGift gift => PerPoint * (PerAction - view.Held(gift.Card)),
        // worth as much as there is room for of the mood
        Ability.CivilLiberties => PerPoint * view.Gain(
            Enumerable.Repeat(Resource.MoodToken, GameState.CivilLibertiesMood)),
        // an angry city let work is of no use with no action left to work it with
        Ability.ForcedLabor => view.Game.ActionsTaken < view.Game.ActionLimit ? 2 : -1,
        _ => 2,
    };

    private static double Offered(View view, object about) => about switch
    {
        "keep" or "gift" => 3,
        "pass" => 0,
        // gold serves for any resource, so only what there is plenty of is given for it
        Resource resource => view.Game.Amount(view.Color, resource) >= 5 ? 2 : -1,
        "goldend" => 0.1,
        "spy" => -1,
        "spyend" => 1,
        "village" => 1,
        Advance advance => view.Worth(advance),
        "board" => 4,
        _ => 0,
    };
}
