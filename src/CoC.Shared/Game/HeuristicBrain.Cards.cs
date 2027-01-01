namespace CoC.Game;

// What a card, the taxes or the power of a leader is worth: the points of what it brings, less what it costs. One that
// brings nothing is worth nothing or less, and so is not used just because it may be.
public sealed partial class HeuristicBrain
{
    // what is drawn unseen: an action card with two uses, an objective with points still to earn
    private const double UnseenCard = 0.2;
    private const double UnseenGoal = 0.4;

    // a region turned over
    private const double Find = 0.3;

    // the advance, the pair of them or the building that a card to be pointed out brings, said before it is
    private const double CardAdvance = 0.7;
    private const double CardPair = 0.4;
    private const double CardBuilding = 0.5;

    // what a bot holds, as far as it is worth keeping: asked for the cards it would give away
    internal static double Keeping(GameState game, PlayerColor color, Card card) => new View(game, color).Held(card);

    // a captive is good for a sacrifice or half a building besides
    private const double CaptiveKept = 0.04;

    // a card played on one's turn: what it does, less its price and what it might still have done
    private static double Playing(View view, CardUse use) =>
        Brought(view, use) - view.Outlay(view.Game.CardPrice(use.Card, view.Color)) - view.Held(use.Card);

    private static double Brought(View view, CardUse use)
    {
        var (game, card) = (view.Game, use.Card);
        return card.Effect switch
        {
            // an action more, unless the card takes one itself
            CardEffect.Leadership => card.AsAction && !game.CardIsExtra(card) ? 0 : PerAction,
            CardEffect.GoodIdeas => view.Ideas(2),
            CardEffect.AcademyIdeas => view.Ideas(game.Academies(view.Color)),
            CardEffect.NewGoals => UnseenGoal * view.Fade,
            // everybody gets one, so it is worth no more than the difference in who makes use of it
            CardEffect.Oracle => UnseenGoal * view.Fade * 0.75,
            // the bot makes nothing of what it sees, and plans no attack it would want a pact out of the way for
            CardEffect.Spies or CardEffect.Diplomacy => 0,
            CardEffect.Negotiations => view.Spared(use.On),
            CardEffect.Assassination => PerAction * (use.On is { } rival
                ? view.Weight(rival)
                : game.Targets(card).Select(view.Weight).DefaultIfEmpty(0).Max()),
            CardEffect.Mercenaries => view.Hirelings,
            CardEffect.Militia => (use.City is { } city ? [city] : game.CardCities(card))
                .Select(view.Militia).DefaultIfEmpty(0).Max(),
            CardEffect.Explorers => view.Exploring(use),
            CardEffect.HeroicGeneral => view.Triumph(use),
            CardEffect.FreeAdvance or CardEffect.Inspiration or CardEffect.TeachUs or CardEffect.TechExchange =>
                CardAdvance,
            CardEffect.IdeaSynergy or CardEffect.TechSynergy => CardPair,
            CardEffect.CityDevelopment => CardBuilding,
            CardEffect.BigHarvest or CardEffect.SeasonalHarvest => view.Gain([Resource.Food, Resource.Wood]),
            _ when GameState.IsGreat(card) => view.Great(card),
            _ => 0,
        };
    }

    private sealed partial class View
    {
        // a goal the bot cannot count actions for: one that takes a battle or a place on the map
        private const double OffMap = 0.15;

        /// <summary>The chance of a goal under which its card is far enough off to be let go.</summary>
        public const double FarGoal = 0.2;

        /// <summary>
        /// How likely an objective card is to come to its points, by the nearer of its two goals: certain when
        /// met, and much less for every few actions it still takes.
        /// </summary>
        public double Likely(Card card)
        {
            var left = Turns * 3 + Math.Max(0, Game.ActionLimit - Game.Turn.Actions);
            return new[] { card.Goal, card.BottomGoal }
                .OfType<ObjectiveGoal>()
                .Select(goal => Game.Meets(Color, goal) ? 1
                    : ActionsFor(Game, Color, goal) is not { } actions ? left > 0 ? OffMap : 0
                    : actions(Aims.Now) is var need && need <= left ? Math.Pow(1 + need / Horizon, -2)
                    : 0)
                .DefaultIfEmpty(OffMap)
                .Max();
        }

        /// <summary>
        /// What a card in the hand is worth, in points: an objective for the points it may come to, any other
        /// for what either of its halves may bring, which is nothing once the game is about over.
        /// </summary>
        public double Held(Card? card) =>
            card?.Kind == CardKind.Objective ? GoalPoints * Likely(card) : 0.2 * Fade;

        /// <summary>The points of that many ideas, as far as there is room for them.</summary>
        public double Ideas(int count) => Gain(Enumerable.Repeat(Resource.Ideas, count)) * Later;

        /// <summary>The points of one more infantry in the city.</summary>
        public double Militia(HexCoord city) =>
            UnitWorth(UnitType.Infantry) + Risk(city, Guard(city))
            - Risk(city, Guard(city, new Dictionary<UnitType, int> { [UnitType.Infantry] = 1 }));

        // the settler explorers bring, where there is a city for it, and the region turned over
        public double Exploring(CardUse use) =>
            (use.City is null && !(use.Announced && Game.ExplorerCities().Count > 0) ? 0
                : SettlersWanted > 0 ? UnitWorth(UnitType.Settler) + 0.2 * Fade
                : 0.05)
            + (Game.CanExploreNearby ? Find * Fade : 0);

        private double Cheer(HexCoord city, Mood from) =>
            MoodGain(city, from, from == Mood.Angry ? Mood.None : Mood.Happy);

        /// <summary>A general's cheering: one level, and for a mood token one more, there or elsewhere.</summary>
        public double Triumph(CardUse use)
        {
            if (use.City is not { } city)
            {
                return _cities.Select(one => Cheer(one, Game[one].Mood)).DefaultIfEmpty(0).Max();
            }

            var mood = Game[city].Mood;
            var points = Cheer(city, mood);
            if (use.Again is not { } again)
            {
                return points;
            }

            var from = again != city ? Game[again].Mood : mood == Mood.Angry ? Mood.None : Mood.Happy;
            return points + Cheer(again, from) - Outlay(Price.Of(1, Resource.MoodToken));
        }

        /// <summary>The points kept safe by no battle with the rival, or with the most threatening one.</summary>
        public double Spared(PlayerColor? rival) =>
            Game.Players.Where(other => other != Color && (rival is null || other == rival))
                .Select(other => _cities
                    .Where(city => Game.Hexes.Any(hex => hex.Coord.Apart(city) <= 2
                        && hex.Units.Keys.Any(unit => unit.Color == other && unit.Type.IsMilitary())))
                    .Sum(city => Risk(city, Guard(city))))
                .DefaultIfEmpty(0)
                .Max();

        // hired barbarians are of use next to somebody to set them on
        public double Hirelings =>
            Game.HireableArmies().Any(from => from.Neighbours().Any(next => Game.Contains(next)
                && (Game[next].CityOwner is { } owner && owner != Color && owner != PlayerColor.Barbarians
                    || Game[next].Units.Keys.Any(unit => unit.Color != Color
                                                         && unit.Color != PlayerColor.Barbarians))))
                ? 0.4
                : 0;

        /// <summary>What a great person does besides teaching.</summary>
        public double Great(Card card) => (Game.HasGreatAdvance(card) ? CardAdvance : 0) + card.Effect switch
        {
            CardEffect.GreatExplorer => Find * Fade,
            CardEffect.GreatArtist => _cities.Select(city => MoodGain(city, Game[city].Mood, Mood.Happy))
                .DefaultIfEmpty(0).Max(),
            CardEffect.GreatProphet => CardBuilding * Fade,
            CardEffect.GreatPhilosopher => Ideas(2),
            CardEffect.GreatScientist => Ideas(1) + UnseenCard * Fade,
            CardEffect.GreatPolitician => 2 * UnseenCard * Fade,
            CardEffect.GreatCommander => 0.2,
            CardEffect.GreatMerchant => Game.Uses(Color, Advance.TradeRoutes) ? 0.2 : 0,
            // a building for nothing, with its point
            CardEffect.GreatEngineer => 1,
            CardEffect.GreatAthlete => 0.1,
            _ => 0,
        };
    }

    // ----- the taxes -----

    private static double Taxing(View view, OtherMove move)
    {
        var fee = view.Game.Fee(Ability.Taxes);
        var take = BotMoves.TaxTake(view.Game, view.Color)
            .SelectMany(part => Enumerable.Repeat(part.Key, part.Value));
        return view.Gain(take) * (view.Turns == 0 ? 0.1 : Later) - view.Outlay(fee) - view.Reserved(move, fee);
    }

    // ----- leaders and civilizations -----

    private static double Exercising(View view, object about) => about switch
    {
        Deed deed => view.Press(deed),
        Decreed decree => view.Decree(decree.Levels),
        Gathered gathered => view.Gain(Enumerable.Repeat(gathered.Token, view.Game.CyrusReach)) * Later,
        Reverted reverted => view.Revert(reverted.Element),
        Rebuilt rebuilt => view.Rebuild(rebuilt),
        ErrandRun run => Sending(view, run),
        _ => 0,
    };

    private sealed partial class View
    {
        private double Culture => Outlay(Price.Of(1, Resource.CultureToken));

        public double Press(Deed deed) => deed switch
        {
            Deed.CaptiveForMood => ValueOfOne(Resource.MoodToken) - CaptiveKept,
            Deed.CaptiveForCulture => ValueOfOne(Resource.CultureToken) - CaptiveKept,
            // another card for one that brings barbarians or pirates
            Deed.Sacrifice => Game.DrawnEvent?.Icon is EventSign.Barbarians or EventSign.Pirates ? 1 : 0,
            // only a look, which the bot makes nothing of
            Deed.Calendar => 0,
            // culture to be matched by whoever attacks her
            Deed.Offering => Game.SeatOf(Leader.Cleopatra) is { } seat ? 0.5 * Risk(seat, Guard(seat)) - Culture : 0,
            Deed.Spawn => 0.1 * Fade,
            // two drawn and one of each thrown away: better cards, not more of them
            Deed.DrawCards => (UnseenCard + UnseenGoal) * Fade - Culture,
            Deed.Proconsul => Game.Turn.Conquest is { } taken
                ? Militia(taken) - Outlay(Price.Of(1, Resource.Gold))
                : 0,
            // a claim is a point at the end of the game
            Deed.Claim => 1 - Culture,
            // the next action card takes no action, which is of use with such a card in the hand
            Deed.Inspire => Game.Cards is { } cards && Game.InHand(Color, cards.Hand(Color))
                .Any(card => card.Kind == CardKind.Action && card.AsAction)
                ? PerAction - Culture
                : 0,
            _ => 0,
        };

        public double Decree(int levels)
        {
            if (Game.SeatOf(Leader.Caesar) is not { } city)
            {
                return 0;
            }

            var from = Game[city].Mood;
            var to = levels == 1 && from == Mood.Angry ? Mood.None : Mood.Happy;
            return MoodGain(city, from, to)
                   - Outlay(Game.HappinessPrice(new Dictionary<HexCoord, int> { [city] = levels }));
        }

        // a piece won back is a point here and one fewer there
        public double Revert(CityElement element) =>
            Game.SeatOf(Leader.Suiko) is { } city && Game[city].CityElements.TryGetValue(element, out var owner)
                ? 1 + Weight(owner) + Use(city, element) - Culture
                : 0;

        public double Rebuild(Rebuilt rebuilt) =>
            Game.Rebuildable is { } city
                ? Use(city, rebuilt.Added) - Use(city, rebuilt.Removed)
                  + (rebuilt.Added == CityElement.Academy ? Ideas(2) : 0)
                : 0;
    }

    // the moves only some have: those that move units are worth what a march there would be
    private static double Sending(View view, ErrandRun run)
    {
        var (from, to) = (run.Step.From, run.Step.To);
        var game = view.Game;
        switch (run.Errand)
        {
            case Errand.Hegemony:
                return Founding(view, new FoundMove(to)) - view.UnitWorth(UnitType.Ship);

            // an enemy army pushed away from the cities
            case Errand.Push:
                int Near(HexCoord field) =>
                    game.Cities(view.Color).Select(city => city.Apart(field)).DefaultIfEmpty(int.MaxValue).Min();
                return run.Step.Unit is { } pushed && pushed.IsMilitary() && Near(from) <= 2 && Near(to) > Near(from)
                    ? 0.3
                    : 0;

            default:
                var group = run.Step.Unit is { } unit ? new Dictionary<UnitType, int> { [unit] = 1 }
                    : run.Errand == Errand.Sprawl ? new Dictionary<UnitType, int> { [UnitType.Settler] = 1 }
                    : game[from].Units
                        .Where(u => u.Key.Color == view.Color
                                    && (run.Errand == Errand.Fleet || u.Key.Type != UnitType.Ship))
                        .ToDictionary(u => u.Key.Type, u => u.Value);
                if (group.Count == 0)
                {
                    return 0;
                }

                // a settler sent two fields off goes by road, which is paid for
                var roads = run.Errand == Errand.Sprawl && from.Apart(to) > 1;
                return Marching(view, new MarchMove(from, to, group))
                       - (roads ? view.Outlay(GameState.RoadsPrice) : 0);
        }
    }

    // ----- cards in battle -----

    // a card for the fight: put down before the dice where it adds more than it might later
    private static double Fought(View view, BattleUse use)
    {
        var gain = view.Tactic(use) - view.Held(use.Card);
        return gain * PerPoint > Least ? ThrowScore + PerPoint * gain : PerPoint * gain;
    }

    private sealed partial class View
    {
        // a die shows enough for the card with this chance
        private static readonly double Lucky =
            (double)CombatDie.Faces.Count(face => face.Value >= GameState.LuckyValue) / CombatDie.Faces.Count;

        /// <summary>
        /// The points a card laid in the battle is likely to add to the round about to be thrown, by what the table
        /// shows: a card of the enemy's that lies face down is not looked at.
        /// </summary>
        public double Tactic(BattleUse use)
        {
            if (Game.Battle is not { } battle)
            {
                return 0;
            }

            var mine = use.Attacker;
            var (own, foe) = (BattleOdds.Force.Of(Game.Fighters(mine)), BattleOdds.Force.Of(Game.Fighters(!mine)));
            BattleOdds.Edge Now(bool attacker)
            {
                var (value, cancels) = Game.BattleBonus(battle, attacker) ?? (0, 0);
                return new(value, Game.KnownDiceCount(attacker) - Game.Fighters(attacker).Values.Sum(), cancels);
            }

            var (ours, theirs) = (Now(mine), Now(!mine));
            BattleOdds.Outcome Throw(
                BattleOdds.Force attacking, BattleOdds.Force defending, BattleOdds.Edge our, BattleOdds.Edge their) =>
                mine
                    ? BattleOdds.Round(attacking, defending, our, their)
                    : BattleOdds.Round(defending, attacking, their, our);

            var color = battle.Side(mine).Color;
            var enemy = battle.Side(!mine).Color;
            // what the way the fight goes is worth: the field taken or held, and the units lost on both sides
            double Standing(BattleOdds.Outcome outcome)
            {
                var holds = mine ? outcome.Win : 1 - outcome.Win;
                // thrown for the barbarians, only their winning counts, against somebody else
                if (color != Color)
                {
                    return 0.5 * holds;
                }

                var (left, others) = mine
                    ? (outcome.Attackers, outcome.Defenders)
                    : (outcome.Defenders, outcome.Attackers);
                var weight = Weight(enemy);
                return holds * (mine ? Prize(battle.Field) : Stake(battle.Field))
                       - BattleOdds.Outcome.Lost(own, left, UnitWorth)
                       + TheirLosses * weight * BattleOdds.Outcome.Lost(foe, others, UnitWorth)
                       + 2 * BattleOdds.Outcome.LeaderFalls(foe, others)
                       - 2 * weight * BattleOdds.Outcome.LeaderFalls(own, left);
            }

            var plain = Throw(own, foe, ours, theirs);
            double Against(BattleOdds.Outcome outcome) => Standing(outcome) - Standing(plain);
            double With(BattleOdds.Edge our) => Against(Throw(own, foe, our, theirs));
            double Facing(BattleOdds.Edge their) => Against(Throw(own, foe, ours, their));
            double Perhaps(double chance, BattleOdds.Outcome outcome) =>
                Against(BattleOdds.Mix([(outcome, chance), (plain, 1 - chance)]));

            // the general of Cyrus gives up what the card says for the value
            if (use.Strategist)
            {
                return With(ours with { Value = ours.Value + GameState.StrategyValue });
            }

            return use.Card.Battle switch
            {
                BattleCard.HighMorale => With(ours with { Value = ours.Value + GameState.MoraleValue }),
                // and a card drawn should an enemy unit fall
                BattleCard.TacticalManeuver => With(ours with { Value = ours.Value + 1 }) + 0.5 * UnseenCard * Fade,
                BattleCard.WedgeFormation => With(ours with { Value = ours.Value + foe.Count }),
                BattleCard.Flanking or BattleCard.ForThePeople or BattleCard.PreparedDefense =>
                    With(ours with { Dice = ours.Dice + 1 }),
                BattleCard.ImprovedDefense => With(ours with { Cancels = ours.Cancels + 1 }),
                BattleCard.Siege => Against(Throw(own, foe,
                    ours with { Value = ours.Value + 1 }, theirs with { Mute = true })),
                BattleCard.BetterPosition => Facing(theirs with { Mute = true }),
                BattleCard.Provocation => Facing(theirs with { Value = theirs.Value - foe.Count }),
                BattleCard.Push => With(ours with { Push = Lucky }),
                BattleCard.Archers => Perhaps(Lucky, Throw(own, foe.Without(1), ours, theirs)),
                BattleCard.Peltasts => Perhaps(1 - Math.Pow(1 - Lucky, own.Count),
                    Throw(own, foe, ours with { Cancels = ours.Cancels + 1 }, theirs)),
                BattleCard.Sacrifice => Against(Throw(own.Without(1), foe.Without(1), ours, theirs)),
                // of use against a card the enemy has put down, which is then one's own
                BattleCard.Scouts => battle.Side(!mine).CardPlayed is null ? 0 : 0.5,
                // the army is saved and the field given up
                BattleCard.TacticalRetreat =>
                    (Game[battle.Field].CityOwner == Color ? 0 : Stake(battle.Field)) - Standing(plain),
                _ => 0,
            };
        }
    }
}
