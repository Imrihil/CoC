namespace CoC.Game;

/// <summary>
/// How an advance is come by: the usual way, taught for a token by a leader in their city, of a group not yet begun
/// by Gupta for no action, or with aqueducts for no action instead of for nothing.
/// </summary>
public enum Study
{
    Usual,
    Patron,
    NewField,
    Aqueducts,

    /// <summary>The second advance of a technology synergy: paid for, for no action and no cube.</summary>
    Second,
}

/// <summary>The actions of a turn that no city carries out: an advance, happiness, founding a city.</summary>
public sealed partial class GameState
{
    /// <summary>What an advance costs: two food, for which ideas and gold may stand in.</summary>
    public static Price AdvancePrice { get; } = ForAdvance(2);

    // ideas are good for nothing else, so a payment is offered in them before the food
    private static Price ForAdvance(int count) =>
        Price.Of(count, Resource.Food, Resource.Ideas, Resource.Gold).SpendingFirst(Resource.Ideas);

    /// <summary>The advance that lets the current player have this one for nothing, when one does.</summary>
    public Advance? FreeBy(Advance advance)
    {
        Advance? giver = advance switch
        {
            Advance.Engineering or Advance.Roads => Advance.Math,
            Advance.Navigation or Advance.Cartography => Advance.Astronomy,
            _ when advance.Group() == AdvanceGroup.Science && !Turn.Used.Contains(TurnPerk.Priesthood) =>
                Advance.Priesthood,
            _ => null,
        };
        return giver is { } by && Uses(Turn.Current, by) ? giver : null;
    }

    /// <summary>Whether the next advance takes no action, as after Go-Toba's academy.</summary>
    public bool FreeDevelopment => Turn.FreeDevelopment;

    /// <summary>The leader who teaches the advance for a token, when they are in their city.</summary>
    public Leader? Patron(Advance advance)
    {
        Leader? teacher = advance.Group() switch
        {
            AdvanceGroup.Agriculture => Leader.WuZetian,
            AdvanceGroup.Warfare => Leader.SunTzu,
            AdvanceGroup.Education => Leader.Pericles,
            AdvanceGroup.Construction => Leader.Hiram,
            _ => null,
        };
        return teacher is { } leader && SeatOf(leader) is not null ? leader : null;
    }

    /// <summary>The ways the current player could come by the advance, the usual one first.</summary>
    public IReadOnlyList<Study> Studies(Advance advance)
    {
        var player = Turn.Current;
        List<Study> ways = [Study.Usual];
        if (Patron(advance) is not null)
        {
            ways.Add(Study.Patron);
        }

        if (SeatOf(Leader.Gupta) is not null && AdvanceCount(player, advance.Group()) == 0)
        {
            ways.Add(Study.NewField);
        }

        if (advance == Advance.Sanitation && Has(player, CivPower.Aqueducts))
        {
            ways.Add(Study.Aqueducts);
        }

        // ahead of the others, as the one that costs no action
        if (Turn.SecondStudy == advance.Group())
        {
            ways.Insert(0, Study.Second);
        }

        return ways;
    }

    /// <summary>The group a synergy of technologies still has to give its second advance of, while it can.</summary>
    public AdvanceGroup? OwedStudy =>
        Turn.SecondStudy is { } owed
        && Enum.GetValues<Advance>().Any(advance =>
            advance.Group() == owed && CheckBuyAdvance(advance, Study.Second) == TurnRefusal.None)
            ? owed
            : null;

    /// <summary>What the advance costs the current player.</summary>
    public Price PriceOf(Advance advance, Study study = Study.Usual)
    {
        var player = Turn.Current;
        // a leader teaches for one token, of either kind
        if (study == Study.Patron)
        {
            return Tokenised(Price.Of(1, Resource.MoodToken, Resource.CultureToken));
        }

        if (study == Study.NewField)
        {
            return Tokenised(PriceOf(advance) + Price.Of(1, Resource.CultureToken));
        }

        if (FreeBy(advance) is not null || (advance == Advance.Navigation && Has(player, CivPower.Shipcraft))
            // aqueducts: sanitation for nothing, or else for no action
            || (study == Study.Usual && advance == Advance.Sanitation && Has(player, CivPower.Aqueducts)))
        {
            return Price.Free;
        }

        // the ballcourts take one off a spirituality advance once a turn
        var price = advance.Group() == AdvanceGroup.Spirituality && Has(player, CivPower.Ballcourts)
                                                                 && !Turn.Used.Contains(TurnPerk.Ballcourts)
            ? ForAdvance(1)
            : AdvancePrice;

        // peace and poetry: once a turn a mood token goes for two food
        return Has(player, CivPower.Poetry) && !Turn.Used.Contains(TurnPerk.Poetry)
            ? price.OnceForTwo(Resource.MoodToken, Resource.Food)
            : price;
    }

    /// <summary>
    /// How many units the current player would hand over for the advance as things stand, as the board writes it: none
    /// for the free advance of the summary, and with a card that takes advances what the card asks.
    /// </summary>
    public int AdvanceUnits(Advance advance, Card? card = null) =>
        InFreeAdvance ? 0
        : card is not null ? CardAdvancePrice(card, advance).Total
        : PriceOf(advance).Total;

    /// <summary>
    /// Whether free education can give a mood token after this purchase: one paid for with an idea or a gold, once a
    /// turn, and with something left to give for it.
    /// </summary>
    public bool CanEducate(Advance advance, IReadOnlyDictionary<Resource, int> payment) =>
        Uses(Turn.Current, Advance.FreeEducation) && !Turn.Used.Contains(TurnPerk.FreeEducation)
        && payment.GetValueOrDefault(Resource.Ideas) + payment.GetValueOrDefault(Resource.Gold) > 0
        && EducationPrices(advance, payment).Count > 0;

    /// <summary>What the player may give free education for the token: an idea, or a gold in its place.</summary>
    public IReadOnlyList<Resource> EducationPrices(Advance advance, IReadOnlyDictionary<Resource, int> payment)
    {
        List<Resource> prices = [];
        if (IdeasAfter(advance, payment) > 0)
        {
            prices.Add(Resource.Ideas);
        }

        if (Amount(Turn.Current, Resource.Gold) - payment.GetValueOrDefault(Resource.Gold) > 0)
        {
            prices.Add(Resource.Gold);
        }

        return prices;
    }

    private int IdeasAfter(Advance advance, IReadOnlyDictionary<Resource, int> payment) =>
        Amount(Turn.Current, Resource.Ideas) - payment.GetValueOrDefault(Resource.Ideas)
        + IdeasWith(Turn.Current, advance);

    public TurnRefusal CheckBuyAdvance(Advance advance, Study study = Study.Usual, Card? card = null)
    {
        if (card is not null)
        {
            return study != Study.Usual ? TurnRefusal.NotNow : CheckCardAdvance(card, advance);
        }

        if (!Studies(advance).Contains(study))
        {
            return TurnRefusal.NeedsAdvance;
        }

        var act = study switch
        {
            Study.Patron => CheckPatron(Patron(advance)!.Value),
            Study.NewField => CheckActivate(SeatOf(Leader.Gupta)!.Value, free: true),
            Study.Aqueducts or Study.Second => CheckAct(extra: true),
            _ => CheckAct(extra: Turn.FreeDevelopment),
        };
        if (act != TurnRefusal.None)
        {
            return act;
        }

        var check = CheckNewAdvance(Turn.Current, advance);
        return check != TurnRefusal.None ? check
            : CanPay(Turn.Current, PriceOf(advance, study)) ? TurnRefusal.None
            : TurnRefusal.CannotAfford;
    }

    /// <summary>Whether the advance can be had in any way; what is in the way of the usual one otherwise.</summary>
    public TurnRefusal CheckAnyStudy(Advance advance) =>
        Studies(advance).Any(way => CheckBuyAdvance(advance, way) == TurnRefusal.None)
            ? TurnRefusal.None
            : CheckBuyAdvance(advance);

    /// <summary>
    /// Buys the advance. With a card that gives ideas the event track keeps its cube, and the ideas come after.
    /// </summary>
    public bool BuyAdvance(Advance advance, IReadOnlyDictionary<Resource, int> payment, Resource? educate = null,
        Study study = Study.Usual, Card? card = null)
    {
        var player = Turn.Current;
        var price = card is null ? PriceOf(advance, study) : CardAdvancePrice(card, advance);
        if (CheckBuyAdvance(advance, study, card) != TurnRefusal.None
            || CheckPayment(player, price, payment) != TurnRefusal.None
            || (educate is { } token && !(CanEducate(advance, payment) && EducationPrices(advance, payment).Contains(token))))
        {
            return false;
        }

        var text = StudyLine(advance, educate, study, card);
        LogText? Take() => Develop(advance, price, payment, educate, study, card);

        var die = Subterfuge(card);
        if (die == true)
        {
            // a synergy goes with an advance, which is still to be had; any other card is the advance itself
            if (card!.Effect is CardEffect.IdeaSynergy or CardEffect.TechSynergy)
            {
                CallOff(card);
            }
            else
            {
                PlayAs(card, new(LogCode.CardFoiled, CardText(card.Id, card.Name)), () =>
                {
                    Pay(player, payment);
                    Turn.FoiledCards.Add(card.Id);
                });
                Seal();
            }

            return true;
        }

        var granted = card is null && study == Study.Usual && Turn.FreeDevelopment;
        if (card is not null)
        {
            Act(text, Take, free: CardIsExtra(card), within: CardIsExtra(card));
        }
        else if (granted || study is Study.NewField or Study.Aqueducts or Study.Second)
        {
            ActFree(granted ? new(LogCode.Colon, LeaderTag(player), text) : text, () =>
            {
                if (granted)
                {
                    Turn.FreeDevelopment = false;
                }

                if (Take() is { } follow)
                {
                    Write(player, null, follow, []);
                }
            });
        }
        else
        {
            Act(text, Take);
        }

        if (die is not null)
        {
            Seal();
        }

        return true;
    }

    // what the history says of an advance taken: what paid for it or taught it, and what came with it
    private LogText StudyLine(Advance advance, Resource? educate, Study study, Card? card)
    {
        LogText text = new(LogCode.Advances, advance);
        text = educate is null ? text : new(LogCode.Plus, text, Advance.FreeEducation);
        text = card is null
            ? text
            : new(LogCode.Dots, new LogText(LogCode.CardTag, CardText(card.Id, card.Name)), text);
        object? teacher = study switch
        {
            Study.Usual => null,
            Study.Aqueducts => new LogText(LogCode.Aqueducts),
            Study.Second => new LogText(LogCode.TechSynergy),
            _ => LeaderTag(Turn.Current),
        };
        return teacher is null ? text : new(LogCode.Colon, teacher, text);
    }

    // the advance is paid for and taken, with all that follows; what is to be told after its line is returned
    private LogText? Develop(
        Advance advance, Price price, IReadOnlyDictionary<Resource, int> payment, Resource? educate, Study study,
        Card? card)
    {
        var player = Turn.Current;
        // a card that asks no food for the advance leaves what would have spared it for another
        var spared = study is Study.Usual or Study.Aqueducts or Study.NewField
                     && card?.Effect is null or CardEffect.IdeaSynergy or CardEffect.TechSynergy
            ? FreeBy(advance)
            : null;

        if (Has(player, CivPower.Ballcourts) && advance.Group() == AdvanceGroup.Spirituality
            && study != Study.Patron && card?.Effect is null or CardEffect.IdeaSynergy or CardEffect.TechSynergy
            && price.Total > 0)
        {
            Mark(TurnPerk.Ballcourts);
        }

        // only the payment the token once given makes enough uses the poetry up
        if (Has(player, CivPower.Poetry) && price.Discounted(payment))
        {
            Mark(TurnPerk.Poetry);
        }

        // the city of Gupta is activated by his teaching
        if (study == Study.NewField && SeatOf(Leader.Gupta) is { } seat)
        {
            Activate(seat);
        }

        Pay(player, payment);
        if (spared == Advance.Priesthood)
        {
            Turn.Used.Add(TurnPerk.Priesthood);
        }

        if (card is not null)
        {
            UseShogunate(card);
            Turn.Played.Add(new PlayedCard(player, card.Id));
            CountAsAnswer(card);
        }

        var follow = GainAdvance(player, advance, cube: card is null && study != Study.Second);
        if (card?.Effect == CardEffect.TechExchange)
        {
            OpenSwap(player, Teachers(card), advance);
        }

        if (card is not null && IsGreat(card))
        {
            GreatFollows(card, player);
        }

        if (card?.Effect == CardEffect.IdeaSynergy)
        {
            Gain(player, Resource.Ideas, SynergyIdeas);
            ShedIdeas(player);
        }

        if (study == Study.Second)
        {
            Turn.SecondStudy = null;
        }
        else if (card?.Effect == CardEffect.TechSynergy)
        {
            Turn.SecondStudy = advance.Group();
        }

        if (educate is { } given)
        {
            Turn.Used.Add(TurnPerk.FreeEducation);
            Pay(player, given);
            Gain(player, Resource.MoodToken);
        }

        return follow;
    }

    // an action like any other, in the leader's city while it is happy
    private TurnRefusal CheckPatron(Leader leader) =>
        CheckAct() is var act && act != TurnRefusal.None ? act
        : this[SeatOf(leader)!.Value].Mood != Mood.Happy ? TurnRefusal.NotHappy
        : TurnRefusal.None;

    // what keeps an advance from being gained in a game, its price aside; a government is changed between ages only
    private TurnRefusal CheckNewAdvance(PlayerColor player, Advance advance) =>
        HasAdvance(player, advance) ? TurnRefusal.AlreadyOwned
        : GivenUpFor(player, advance).Count > 0 ? TurnRefusal.GovernmentChange
        : CheckToggleAdvance(player, advance) != AdvanceRefusal.None ? TurnRefusal.AdvanceClosed
        : TurnRefusal.None;

    // philosophy: an idea with it, and one with every science advance taken while it is there
    private int IdeasWith(PlayerColor player, Advance advance) =>
        advance == Advance.Philosophy
        || (advance.Group() == AdvanceGroup.Science && Uses(player, Advance.Philosophy))
            ? 1
            : 0;

    // the cards taken up with the advance, one of each kind
    private static CardKind[] DrawnWith(Advance advance) => advance switch
    {
        Advance.Writing => [CardKind.Action, CardKind.Objective],
        Advance.Engineering or Advance.Monuments => [CardKind.Wonder],
        _ => [],
    };

    // the advance with what comes with it, and a cube off the event track; the last one brings an event. What is to
    // be drawn from the decks on the table is returned to be written in the log.
    private LogText? GainAdvance(PlayerColor player, Advance advance, bool cube = true)
    {
        _advances.Add((player, advance));
        MoveToken(player, advance, 1);
        Gain(player, Resource.Ideas, IdeasWith(player, advance));
        ShedIdeas(player);

        List<LogText> notes = [];
        if (DrawnWith(advance) is { Length: > 0 } cards)
        {
            notes.Add(Drawn(player, advance, cards));
        }

        // after anarchy the cubes of a government come off its card first
        if (advance.Group().IsGovernment() && Turn.Anarchy.TryGetValue(player, out var card)
            && Turn.Trophies.Any(t => t.Player == player && t.Id == card && t.Points >= 1))
        {
            cube = false;
            AddTrophy(player, card, -1);
        }

        var left = EventCubesLeft(player) - (cube ? 1 : 0);
        if (left > 0)
        {
            Turn.Cubes[player] = left;
        }
        else
        {
            Turn.Cubes[player] = EventCubes;
            Turn.EventDue = player;
            Turn.Passed.Clear();
            if (Has(player, CivPower.Astrology))
            {
                Offer(player, new(LogCode.AstrologyBeforeEvent), new ResourceChange(Resource.Ideas, 1),
                    new ResourceChange(Resource.CultureToken, 1));
            }

            notes.Add(DrawEvent(player));
        }

        return notes.Count == 0 ? null : LogText.List(LogCode.Semicolons, notes);
    }

    // dogma leaves no more than two ideas, and at once
    private void ShedIdeas(PlayerColor player)
    {
        if (Limit(player, Resource.Ideas) is { } most && Amount(player, Resource.Ideas) > most)
        {
            _stock[(player, Resource.Ideas)] = most;
        }
    }

    /// <summary>The advances of theocracy that a new temple offers for nothing with dogma.</summary>
    public IReadOnlyList<Advance> DogmaChoices() =>
        [.. AdvanceGroup.Theocracy.All().Where(a => CheckDogmaAdvance(a) == TurnRefusal.None)];

    /// <summary>Why a new temple does not give this advance with dogma.</summary>
    public TurnRefusal CheckDogmaAdvance(Advance advance) =>
        Turn.Dogma == 0 || Phase != GamePhase.Play || Turn.Stage != GameStage.Turns ? TurnRefusal.NotNow
        : advance.Group() != AdvanceGroup.Theocracy ? TurnRefusal.NotDogma
        : CheckNewAdvance(Turn.Current, advance);

    public bool TakeDogmaAdvance(Advance advance)
    {
        if (!DogmaChoices().Contains(advance))
        {
            return false;
        }

        var player = Turn.Current;
        Keep(() =>
        {
            var stock = StockOf(player);
            Turn.Dogma--;
            var follow = GainAdvance(player, advance);
            Write(player, null, new(LogCode.Colon, Advance.Dogma, advance), Changes(player, stock),
                extra: true);
            if (follow is not null)
            {
                Write(player, null, follow, []);
            }
        });
        return true;
    }

    /// <summary>Lets the advance a temple offers go.</summary>
    public bool SkipDogma()
    {
        if (DogmaChoices().Count == 0)
        {
            return false;
        }

        Keep(() => Turn.Dogma--);
        return true;
    }

    private bool IsOwnCity(HexCoord coord) =>
        Contains(coord) && this[coord].CityOwner == Turn.Current;

    /// <summary>How many levels the mood of the city on the field can still go up.</summary>
    public int MoodSteps(HexCoord coord) => this[coord].Mood switch
    {
        Mood.Angry => 2,
        Mood.None => 1,
        _ => 0,
    };

    /// <summary>
    /// What raising the moods costs: for every level as many mood tokens as the city is big. With rituals any
    /// resource does instead.
    /// </summary>
    public Price HappinessPrice(IReadOnlyDictionary<HexCoord, int> levels, bool voting = false)
    {
        // Hammurabi's city gets straight to happy for one culture token
        bool Decreed(KeyValuePair<HexCoord, int> level) =>
            level.Value > 0 && level.Value == MoodSteps(level.Key)
            && IsWith(level.Key, Turn.Current, Leader.Hammurabi);

        var count = levels.Where(l => !Decreed(l)).Sum(l => Math.Max(0, l.Value) * this[l.Key].CitySize);
        var decreed = levels.Count(Decreed);
        var price = Uses(Turn.Current, Advance.Rituals)
            ? Price.Of(count, Resource.MoodToken, Resource.Food, Resource.Wood, Resource.Ore, Resource.Ideas,
                Resource.Gold)
            : Price.Of(count, Resource.MoodToken);

        price += Price.Of(decreed, Resource.CultureToken);

        // the fee first: only a token pays it, while resources may stand in for the rest
        return Tokenised(voting ? Fee(Ability.Voting) + price : price);
    }

    /// <summary>With voting the action is taken on top of the three, for a mood token more.</summary>
    public TurnRefusal CheckHappiness(IReadOnlyDictionary<HexCoord, int> levels, bool voting = false)
    {
        if ((voting ? CheckTerms(Ability.Voting) : CheckAct()) is var act && act != TurnRefusal.None)
        {
            return act;
        }

        var raised = levels.Where(l => l.Value > 0).ToList();
        if (raised.Count == 0)
        {
            return TurnRefusal.NothingChosen;
        }

        if (raised.Any(l => !IsOwnCity(l.Key)))
        {
            return TurnRefusal.NotYourCity;
        }

        return raised.Any(l => l.Value > MoodSteps(l.Key)) ? TurnRefusal.TooMany
            : CanPay(Turn.Current, HappinessPrice(levels, voting)) ? TurnRefusal.None
            : TurnRefusal.CannotAfford;
    }

    // one level up, or two where there are two to go
    private void Cheer(HexCoord city, int levels)
    {
        var hex = this[city];
        hex.Mood = hex.Mood == Mood.Angry && levels == 1 ? Mood.None : Mood.Happy;
        hex.Version++;
    }

    public bool IncreaseHappiness(
        IReadOnlyDictionary<HexCoord, int> levels, IReadOnlyDictionary<Resource, int> payment, bool voting = false)
    {
        var player = Turn.Current;
        if (CheckHappiness(levels, voting) != TurnRefusal.None
            || CheckPayment(player, HappinessPrice(levels, voting), payment) != TurnRefusal.None)
        {
            return false;
        }

        var raised = levels.Where(l => l.Value > 0).OrderBy(l => this[l.Key].CityNumber).ToList();
        var names = string.Join(", ", raised.Select(l => StoredCityName(l.Key)));
        Act(new(LogCode.Happiness, names), () =>
        {
            Pay(player, payment);
            foreach (var (coord, steps) in raised)
            {
                Cheer(coord, steps);
            }

            return null;
        }, voting ? Ability.Voting : null);
        return true;
    }

    private bool EnemyAt(Hex hex, PlayerColor player) =>
        hex.Units.Keys.Any(unit => unit.Color != player
                                   && !(unit == (PlayerColor.Barbarians, UnitType.Ship) && AlliedWithPirates(player)))
        || (hex.CityOwner is { } owner && owner != player);

    public TurnRefusal CheckFoundCity(HexCoord coord, bool keepSettler = false)
    {
        if (CheckAct(extra: FoundsFreely(coord)) is var act && act != TurnRefusal.None)
        {
            return act;
        }

        var player = Turn.Current;
        var hex = this[coord];
        if (!hex.Units.ContainsKey((player, UnitType.Settler)))
        {
            return TurnRefusal.NoSettler;
        }

        if (hex.CityElements.Count > 0 || hex.Wonders.Count > 0)
        {
            return TurnRefusal.CityThere;
        }

        // the flood plains make a site of a wasteland, but nothing does of barren land
        if (!hex.IsLand || hex.IsBarren
            || (hex.Terrain == Terrain.Wasteland && !Has(player, CivPower.FloodPlains)))
        {
            return TurnRefusal.BadSite;
        }

        if (IsHarried(coord, player))
        {
            return TurnRefusal.Harried;
        }

        if (keepSettler && !(IsWith(coord, player, Leader.Boudica) && CanPay(player, BoudicaPrice)))
        {
            return TurnRefusal.CannotAfford;
        }

        return EnemyAt(hex, player) ? TurnRefusal.EnemyThere
            : HasPieceLeft(player, CityElement.Settlement) ? TurnRefusal.None
            : TurnRefusal.NoPieceLeft;
    }

    /// <summary>A settler of the player turns into a settlement; with Boudica there, food may save the settler.</summary>
    public bool FoundCity(HexCoord coord, bool keepSettler = false)
    {
        if (CheckFoundCity(coord, keepSettler) != TurnRefusal.None)
        {
            return false;
        }

        var player = Turn.Current;
        var number = NextCityNumber(player);
        var free = FoundsFreely(coord);
        LogText text = new(LogCode.FoundsCity, NameOf(player, number));

        void Found()
        {
            var hex = this[coord];
            if (keepSettler)
            {
                Pay(player, BoudicaPrice);
            }
            else
            {
                TakeUnits(hex, player, UnitType.Settler, 1);
                Forget(coord, UnitType.Settler, 1);
            }

            hex.Found(player, number);
            Founded(player, coord);
        }

        if (free)
        {
            // Dido founds without using an action
            ActFree(new(LogCode.Colon, LeaderTag(player), text), Found);
        }
        else
        {
            Act(text, () =>
            {
                Found();
                return null;
            });
        }

        return true;
    }

    private static Price BoudicaPrice { get; } = Price.Resources(food: 1);

    private bool FoundsFreely(HexCoord coord) => Contains(coord) && IsWith(coord, Turn.Current, Leader.Dido);

    // the Huns' raiders hold back settlers near their armies, unless somebody guards them
    private bool IsHarried(HexCoord coord, PlayerColor player) =>
        !this[coord].Units.Keys.Any(u => u.Color == player && u.Type.IsMilitary())
        && (IsHarriedByAnIbo(coord)
            || Players.Any(other => other != player && Has(other, CivPower.Raiders)
                                    && _hexes.Any(h => Steps(h.Coord, coord) <= 2
                                                       && h.Units.Keys.Any(u => u.Color == other
                                                                                && u.Type.IsMilitary()))));

    private static void TakeUnits(Hex hex, PlayerColor color, UnitType type, int count)
    {
        var left = hex.Units.GetValueOrDefault((color, type)) - count;
        if (left > 0)
        {
            hex.MutableUnits[(color, type)] = left;
        }
        else
        {
            hex.MutableUnits.Remove((color, type));
        }

        hex.Version++;
    }

    private static void MoveUnits(Hex from, Hex to, PlayerColor color, UnitType type, int count)
    {
        TakeUnits(from, color, type, count);
        PutUnits(to, color, type, count);
    }

    private static void PutUnits(Hex hex, PlayerColor color, UnitType type, int count)
    {
        if (count > 0)
        {
            hex.MutableUnits[(color, type)] = hex.Units.GetValueOrDefault((color, type)) + count;
            hex.Version++;
        }
    }
}
