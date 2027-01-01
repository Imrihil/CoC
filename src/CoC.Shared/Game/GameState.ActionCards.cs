namespace CoC.Game;

/// <summary>A player who is not to be fought by another, for as long as that other one's turn goes.</summary>
public sealed record Truce(PlayerColor From, PlayerColor Against);

/// <summary>The upper parts of the action cards beyond the ones every table meets first.</summary>
public sealed partial class GameState
{
    /// <summary>What great harvests collect on top of the city's size.</summary>
    public const int HarvestMore = 2;

    private const int GoodIdeasWorth = 2;

    // a player is near enough to learn from within this many fields
    private const int Reach = 2;

    /// <summary>Whether the card is played by taking an advance.</summary>
    public static bool TakesAdvance(Card card) => card.Effect
        is CardEffect.IdeaSynergy or CardEffect.FreeAdvance or CardEffect.Inspiration or CardEffect.TeachUs
        or CardEffect.TechSynergy or CardEffect.TechExchange || IsGreat(card);

    /// <summary>Whether the card is one of the great people.</summary>
    public static bool IsGreat(Card card) => card.Effect is >= CardEffect.GreatExplorer and <= CardEffect.GreatAthlete;

    // the field a great person teaches; the politician teaches any government
    private static bool Teaches(CardEffect effect, AdvanceGroup group) => effect switch
    {
        CardEffect.GreatExplorer => group == AdvanceGroup.Seafaring,
        CardEffect.GreatArtist or CardEffect.GreatAthlete => group == AdvanceGroup.Culture,
        CardEffect.GreatProphet => group == AdvanceGroup.Spirituality,
        CardEffect.GreatPhilosopher => group == AdvanceGroup.Education,
        CardEffect.GreatScientist => group == AdvanceGroup.Science,
        CardEffect.GreatPolitician => group.IsGovernment(),
        CardEffect.GreatCommander => group == AdvanceGroup.Warfare,
        CardEffect.GreatMerchant => group == AdvanceGroup.Economy,
        CardEffect.GreatEngineer => group == AdvanceGroup.Construction,
        _ => false,
    };

    /// <summary>Whether there is still an advance the great person could teach; without one only the rest is done.</summary>
    public bool HasGreatAdvance(Card card) =>
        card.Effect is { } effect && IsGreat(card) && Enum.GetValues<Advance>().Any(advance =>
            Teaches(effect, advance.Group()) && CheckNewAdvance(Turn.Current, advance) == TurnRefusal.None);

    /// <summary>Whether the card is played by collecting.</summary>
    public static bool Harvests(Card card) => card.Effect is CardEffect.BigHarvest or CardEffect.SeasonalHarvest;

    /// <summary>
    /// What the advance costs when the card takes it: the card's own price, and the advance's on top with a card that
    /// only spares it the cube.
    /// </summary>
    public Price CardAdvancePrice(Card card, Advance advance) =>
        card.Effect switch
        {
            CardEffect.IdeaSynergy or CardEffect.TechSynergy => PriceOf(advance) + CardPrice(card),
            // the exchange of technology asks no food of either side
            CardEffect.TechExchange => Price.Free,
            _ => CardPrice(card),
        };

    /// <summary>The advances a card that copies them has to choose from.</summary>
    public IReadOnlyList<Advance> CopiesFor(Card card)
    {
        // who is near enough takes a walk over the whole map: asked once, not for every advance
        var teachers = Teachers(card).ToList();
        return
        [
            .. Enum.GetValues<Advance>().Where(advance =>
                teachers.Any(other => HasAdvance(other, advance))
                && CheckNewAdvance(Turn.Current, advance) == TurnRefusal.None),
        ];
    }

    // whether anyone the card may copy has the advance; the map is walked only for those who have it
    private bool Taught(Card card, Advance advance) => card.Effect == CardEffect.TeachUs
        ? Turn.Plundered.Any(other => HasAdvance(other, advance))
        : Rivals().Any(other => HasAdvance(other, advance) && Near(other));

    /// <summary>
    /// The cards of the hand whose moment this is: a city has just been taken, and nothing has been moved or done
    /// since.
    /// </summary>
    public IReadOnlyList<Card> ConquestCards(IEnumerable<Card> hand) => !Turn.FreshConquest || IsIboTurn ? [] :
    [
        .. hand.Where(card => (card.Effect == CardEffect.GoodIdeas
                              || (card.Effect == CardEffect.TeachUs && CopiesFor(card).Count > 0))
                             && !WasAnswered(card.Effect.Value)),
    ];

    // two cards of one name are not played at one happening: whether every one of the turn has had its card
    private bool WasAnswered(CardEffect effect) =>
        Turn.Answered.Count(one => one == effect) >= effect switch
        {
            // a save from before the counting has the marks alone
            CardEffect.HeroicGeneral => Math.Max(Turn.Wins, Turn.Victory ? 1 : 0),
            CardEffect.GoodIdeas => Math.Max(Turn.Wins + Turn.Walkovers, Turn.Victory || Turn.TookCity ? 1 : 0),
            CardEffect.TeachUs => Turn.Plundered.Count,
            _ => int.MaxValue,
        };

    private void CountAsAnswer(Card card)
    {
        if (card.Effect is CardEffect.HeroicGeneral or CardEffect.GoodIdeas or CardEffect.TeachUs)
        {
            Turn.Answered.Add(card.Effect.Value);
        }
    }

    // whose advances the card may copy
    private IEnumerable<PlayerColor> Teachers(Card card) => card.Effect switch
    {
        CardEffect.Inspiration or CardEffect.TechExchange => Rivals().Where(Near),
        CardEffect.TeachUs => Turn.Plundered.Distinct(),
        _ => [],
    };

    /// <summary>The other players, barbarians never among them.</summary>
    public IReadOnlyList<PlayerColor> Rivals() => [.. TurnOrder.Where(color => color != Turn.Current)];

    // units or cities of both close enough to each other
    private bool Near(PlayerColor other)
    {
        IEnumerable<HexCoord> Standing(PlayerColor color) => _hexes
            .Where(hex => hex.Units.Keys.Any(u => u.Color == color)
                          || hex.CityOwner == color)
            .Select(hex => hex.Coord);

        var theirs = Standing(other).ToList();
        return Standing(Turn.Current).Any(mine => theirs.Any(at => Steps(mine, at) <= Reach));
    }

    private TurnRefusal CheckCardAdvance(Card card, Advance advance)
    {
        if (!TakesAdvance(card))
        {
            return TurnRefusal.NotNow;
        }

        if (CheckPlayNow(card) is var play && play != TurnRefusal.None)
        {
            return play;
        }

        if (CheckNewAdvance(Turn.Current, advance) is var had && had != TurnRefusal.None)
        {
            return had;
        }

        if (card.Effect is CardEffect.Inspiration or CardEffect.TeachUs or CardEffect.TechExchange
            && !Taught(card, advance))
        {
            return TurnRefusal.NothingToCopy;
        }

        if (IsGreat(card) && !Teaches(card.Effect!.Value, advance.Group()))
        {
            return TurnRefusal.OtherField;
        }

        return !CanPay(Turn.Current, CardAdvancePrice(card, advance)) ? TurnRefusal.CannotAfford
            : card.Effect == CardEffect.TechSynergy && !SecondWithin(card, advance) ? TurnRefusal.NoSecondStudy
            : TurnRefusal.None;
    }

    // whether the stock reaches for both the advances a synergy of technologies has to give
    private bool SecondWithin(Card card, Advance first) =>
        Enum.GetValues<Advance>().Any(second => second != first && second.Group() == first.Group()
            && !HasAdvance(Turn.Current, second)
            && CanPay(Turn.Current, CardAdvancePrice(card, first) + PriceOf(second)));

    // what is in the way of a card with one of these effects, its action and price aside
    private TurnRefusal CheckCardEffect(Card card, IReadOnlyList<HexCoord> cities) => card.Effect switch
    {
        CardEffect.GoodIdeas when !Turn.Victory && !Turn.TookCity => TurnRefusal.NoConquest,
        CardEffect.TeachUs when Turn.Plundered.Count == 0 => TurnRefusal.NoConquest,
        CardEffect.GoodIdeas or CardEffect.TeachUs when WasAnswered(card.Effect.Value) => TurnRefusal.AlreadyAnswered,
        CardEffect.TeachUs or CardEffect.Inspiration or CardEffect.TechExchange when CopiesFor(card).Count == 0 =>
            TurnRefusal.NothingToCopy,
        CardEffect.Spies when Targets(card).Count == 0 => TurnRefusal.NoOneToChoose,
        CardEffect.NewGoals when Cards is null || OfferedGoals().Count > 0 || OwnGoals().Count == 0 =>
            TurnRefusal.NotNow,
        CardEffect.Mercenaries when IsBusy => TurnRefusal.NotNow,
        CardEffect.Mercenaries when HireableArmies().Count == 0 => TurnRefusal.NoUnits,
        CardEffect.Mercenaries when !CanPayHire(Turn.Current) => TurnRefusal.CannotAfford,
        CardEffect.Explorers when cities.Count == 0 => TurnRefusal.NotYourCity,
        // either half of the card is enough to play it
        CardEffect.Explorers when ExplorerCities().Count == 0 && !Unexplored(Turn.Current).Any() =>
            HasPieceLeft(Turn.Current, UnitType.Settler) ? TurnRefusal.SettlersFull : TurnRefusal.NoPieceLeft,
        // negotiations are for the start of a turn, before anything has been done
        CardEffect.Negotiations when Turn.Actions > 0 || Turn.Cities.Count > 0 || Turn.Moves > 0 =>
            TurnRefusal.NotAtStart,
        CardEffect.Negotiations when Rivals().Count == 0 => TurnRefusal.NoOneToChoose,
        CardEffect.Assassination when Targets(card).Count == 0 => TurnRefusal.NoOneToChoose,
        CardEffect.BigHarvest or CardEffect.SeasonalHarvest
            when cities.All(city => CheckActivate(city) != TurnRefusal.None
                                    && CheckActivate(city, freeEconomy: true) != TurnRefusal.None) =>
            cities.Count == 0 ? TurnRefusal.NotYourCity : CheckActivate(cities[0]),
        _ => TurnRefusal.None,
    };

    /// <summary>Whom a card aimed at a player can still be aimed at.</summary>
    public CardNeed NeedOf(Card card) => card.Effect switch
    {
        CardEffect.HeroicGeneral or CardEffect.Militia or CardEffect.Explorers => CardNeed.City,
        CardEffect.Negotiations or CardEffect.Assassination or CardEffect.Spies => CardNeed.Player,
        CardEffect.Leadership or CardEffect.GoodIdeas or CardEffect.NewGoals or CardEffect.Mercenaries
            or CardEffect.Diplomacy or CardEffect.Oracle or CardEffect.AcademyIdeas => CardNeed.Nothing,
        // a great person with nothing left to teach does the rest at once
        _ => IsGreat(card) && !HasGreatAdvance(card) ? CardNeed.Nothing : CardNeed.Pointing,
    };

    /// <summary>Carries out a card that asks for nothing.</summary>
    public bool PlayOutright(Card card) => card.Effect switch
    {
        CardEffect.Diplomacy or CardEffect.Oracle => PlayTabled(card),
        CardEffect.AcademyIdeas => PlayAcademyIdeas(card),
        _ => PlayAtOnce(card),
    };

    /// <summary>
    /// The cities a card that works in one can be played in; with the first city of a general named, those he can
    /// be sent to after it.
    /// </summary>
    public IReadOnlyList<HexCoord> CardCities(Card card, HexCoord? first = null) => card.Effect switch
    {
        CardEffect.HeroicGeneral =>
            [.. Cities(Turn.Current).Where(city => MoodSteps(city) >= (city == first ? 2 : 1))],
        CardEffect.Militia => MilitiaCities(),
        CardEffect.Explorers => ExplorerCities(),
        _ => [],
    };

    /// <summary>Plays such a card in the city; only a general goes to a second one.</summary>
    public bool PlayInCity(Card card, HexCoord city, HexCoord? again = null) => card.Effect switch
    {
        CardEffect.HeroicGeneral => PlayHeroicGeneral(card, city, again),
        CardEffect.Militia => PlayMilitia(card, city),
        CardEffect.Explorers => PlayExplorers(card, city),
        _ => false,
    };

    public IReadOnlyList<PlayerColor> Targets(Card card) => card.Effect switch
    {
        CardEffect.Assassination => [.. Rivals().Where(color => !Turn.Assassinated.Contains(color))],
        CardEffect.Negotiations => Rivals(),
        CardEffect.Spies => [.. Rivals().Where(color => IsIbo(color) || CardsOf(color).Count > 0)],
        _ => [],
    };

    /// <summary>A card aimed at another player: negotiations, an assassination or spies.</summary>
    public bool PlayOnPlayer(Card card, PlayerColor other)
    {
        if (card.Effect is not (CardEffect.Negotiations or CardEffect.Assassination or CardEffect.Spies)
            || CheckPlayNow(card) != TurnRefusal.None || !Targets(card).Contains(other))
        {
            return false;
        }

        var player = Turn.Current;
        if (card.Effect == CardEffect.Spies)
        {
            PlayOnTurn(card, new(LogCode.LooksAtHand, other), () =>
            {
                if (IsIbo(other) && Cards is { } source)
                {
                    for (var i = 0; i < (Turn.Age + 1) / 2; i++)
                    {
                        source.Draw(other, CardKind.Objective, Held(source.Hand));
                    }
                }

                Turn.Spying = other;
            });
            // what has been seen stays seen
            Seal();
            return true;
        }

        var negotiating = card.Effect == CardEffect.Negotiations;
        LogText said = new(negotiating ? LogCode.TruceWith : LogCode.OneActionLess, other);
        PlayOnTurn(card, said, () =>
        {
            if (negotiating)
            {
                // this turn for the one who asks, the next one for who was asked
                Turn.Truces.Add(new Truce(player, other));
                Turn.Truces.Add(new Truce(other, player));
            }
            else
            {
                Turn.Assassinated.Add(other);
            }
        });
        return true;
    }

    /// <summary>
    /// Cards that ask for nothing to be pointed out: an extra action, two ideas after a conquest, two objectives to
    /// choose from, barbarians to hire.
    /// </summary>
    public bool PlayAtOnce(Card card)
    {
        if (card.Effect is not (CardEffect.Leadership or CardEffect.GoodIdeas or CardEffect.NewGoals
                or CardEffect.Mercenaries)
                && !(IsGreat(card) && !HasGreatAdvance(card))
            || CheckPlayNow(card) != TurnRefusal.None)
        {
            return false;
        }

        var player = Turn.Current;
        if (IsGreat(card))
        {
            PlayOnTurn(card, new(LogCode.NoAdvance), () => GreatFollows(card, player));
        }
        else if (card.Effect == CardEffect.NewGoals)
        {
            PlayOnTurn(card, new(LogCode.TwoGoals), () => DrawGoals(Cards!, player));
            Seal();
        }
        else if (card.Effect == CardEffect.Mercenaries)
        {
            var armies = HireableArmies();
            PlayOnTurn(card, new(LogCode.HireBarbarians), () => Turn.Raid = new Raid
            {
                Player = player, Step = RaidStep.March, Hired = true, Fields = [.. armies],
            });
        }
        else if (card.Effect == CardEffect.Leadership)
        {
            PlayOnTurn(card, new(LogCode.ExtraAction), () => Turn.ExtraActions++);
        }
        else
        {
            PlayOnTurn(card, new(LogCode.Ideas, GoodIdeasWorth), () => Gain(player, Resource.Ideas, GoodIdeasWorth));
        }

        return true;
    }

    /// <summary>The current player's cities with room for the settler explorers bring.</summary>
    public IReadOnlyList<HexCoord> ExplorerCities() =>
    [
        .. Cities(Turn.Current)
            .Where(city => HasPieceLeft(Turn.Current, UnitType.Settler)
                           && HasRoom(city, Turn.Current, UnitType.Settler)),
    ];

    /// <summary>Whether there is a region by the current player's cities left to discover.</summary>
    public bool CanExploreNearby => Unexplored(Turn.Current).Any();

    /// <summary>
    /// A free settler in the city, and then a region to discover where there is one; with no city named, only the
    /// discovery.
    /// </summary>
    public bool PlayExplorers(Card card, HexCoord? city)
    {
        if (card.Effect != CardEffect.Explorers || CheckPlayNow(card) != TurnRefusal.None
            || (city is { } named ? !ExplorerCities().Contains(named) : !CanExploreNearby))
        {
            return false;
        }

        var player = Turn.Current;
        var what = city is { } settled
            ? new LogText(LogCode.FreeSettler, StoredCityName(settled))
            : new LogText(LogCode.Explores);
        PlayOnTurn(card, what, () =>
        {
            if (city is { } at)
            {
                PutUnits(this[at], player, UnitType.Settler, 1);
            }

            if (CanExploreNearby)
            {
                Ask(card, player, ChoreKind.Expedition);
            }
        });
        return true;
    }

    // whether a battle with anyone on the field is ruled out by negotiations
    private bool Truced(Hex target, PlayerColor player) => Turn.Truces.Any(truce =>
        truce.From == player
        && (target.Units.Keys.Any(unit => unit.Color == truce.Against)
            || target.CityOwner == truce.Against));
}
