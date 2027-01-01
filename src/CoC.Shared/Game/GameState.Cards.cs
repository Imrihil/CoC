namespace CoC.Game;

/// <summary>A card played from a player's hand, by its id.</summary>
public sealed record PlayedCard(PlayerColor Player, string Id);

/// <summary>
/// Playing the action cards whose effects the app knows. What was drawn is kept outside the game, in the card files;
/// the game remembers what was played of it, so that taking a move back gives the card back as well.
/// </summary>
public sealed partial class GameState
{
    public const int SynergyIdeas = 2;
    public const int MoraleValue = 2;

    /// <summary>Whether the current player has beaten an army this turn.</summary>
    public bool WonBattle => Turn.Victory;

    /// <summary>
    /// What of the cards drawn is still in the hand: all but those played and those of objectives met, one for every
    /// time.
    /// </summary>
    public IReadOnlyList<Card> InHand(PlayerColor color, IReadOnlyList<Card> drawn)
    {
        // what new goals has drawn is not in the hand until it is chosen
        drawn = [.. drawn.Where(card => !Turn.Offered.Contains(card.Id) && !IsAside(color, card.Id))];
        var played = Turn.Played.Where(p => p.Player == color).Select(p => p.Id)
            .Concat(Turn.Achieved.Where(done => done.Player == color).Select(done => done.Id))
            .ToList();
        List<Card> hand = [];
        foreach (var card in drawn)
        {
            if (!played.Remove(card.Id))
            {
                hand.Add(card);
            }
        }

        return hand;
    }

    // what the color holds now; nothing where there are no cards to hold
    private IReadOnlyList<Card> HandOf(PlayerColor color) =>
        Cards is { } source ? InHand(color, source.Hand(color)) : [];

    /// <summary>Whether the current player still has the card; without cards to hold nothing says they do not.</summary>
    public bool InCurrentHand(Card card) => Cards is null || HandOf(Turn.Current).Any(held => held.Id == card.Id);

    /// <summary>
    /// Where the cards come from. Without it the history only says what is to be drawn, and the players do the rest.
    /// </summary>
    public ICardSource? Cards { get; set; }

    /// <summary>
    /// A kind of card the current player still has to throw away, as after Augustus draws; null with nothing owed, or
    /// none of the kind left to give.
    /// </summary>
    public CardKind? MustDiscard => Turn.Discards.Cast<CardKind?>().FirstOrDefault(kind => Owes(kind!.Value));

    /// <summary>Whether the current player has a card of this kind to throw away.</summary>
    public bool Owes(CardKind kind) =>
        Turn.Discards.Contains(kind) && Cards is not null
        && HandOf(Turn.Current).Any(card => card.Kind == kind && !LiesInFront(Turn.Current, card.Id));

    /// <summary>Throws away the card owed.</summary>
    public bool DiscardOwed(Card card)
    {
        if (!Owes(card.Kind) || LiesInFront(Turn.Current, card.Id)
            || HandOf(Turn.Current).All(held => held.Id != card.Id))
        {
            return false;
        }

        var player = Turn.Current;
        Keep(() =>
        {
            Turn.Played.Add(new PlayedCard(player, card.Id));
            Turn.Discards.Remove(card.Kind);
            Write(player, null, new(LogCode.Discards, CardText(card.Id, card.Title)), [], extra: true);
        });
        return true;
    }

    // a card has been drawn since the change under way began, so there is no way back past it
    private bool _drew;

    // a card of the kind out of the deck for the player; false with nothing left to draw
    private bool Deal(ICardSource source, PlayerColor player, CardKind kind)
    {
        var dealt = kind == CardKind.Wonder && Variants.SharedWonders
            ? TakesFromTheTable(source, player) || LayShared(source, player) is not null
            : (kind == CardKind.Wonder && (DealFavorite(source, player) || OfferOpenWonder(player)))
              || (kind == CardKind.Objective && TakeForetold(player))
              || (kind == CardKind.Action && OfferDiscarded(player))
              || source.Draw(player, kind, Held(source.Hand)) is not null;
        if (!dealt)
        {
            return false;
        }

        // a battle draws outside the changes that are remembered, so the way back is shut here as well
        Seal();
        _drew = true;
        return true;
    }

    // against an IBO, which lays its wonders on the table, a player's builder takes theirs into the hand instead
    private bool TakesFromTheTable(ICardSource source, PlayerColor player)
    {
        if (_ibos.Count == 0 || !IsHuman(player) || FavoriteWonderCard(source, player) is not { } favorite)
        {
            return false;
        }

        if (Turn.SharedWonders.FirstOrDefault(one => one.Card == favorite.Id) is not { } lying)
        {
            return DealFavorite(source, player);
        }

        if (lying.Holder != player && !source.Pass(lying.Holder, player, favorite.Id))
        {
            return false;
        }

        Turn.SharedWonders.Remove(lying);
        return true;
    }

    // Nebuchadnezzar takes the gardens and Qin the wall when there is one to be had, out of another hand if need
    // be, and who held it draws another wonder instead
    private bool DealFavorite(ICardSource source, PlayerColor player)
    {
        if (FavoriteWonderCard(source, player) is not { } favorite
            || source.Hand(player).Any(card => card.Id == favorite.Id && card.Id != Turn.OpenWonder?.Card))
        {
            return false;
        }

        // on the table it is simply taken up, and another wonder is laid out instead
        if (Turn.OpenWonder is { } open && open.Card == favorite.Id)
        {
            if (open.Holder != player && !source.Pass(open.Holder, player, favorite.Id))
            {
                return false;
            }

            Turn.OpenWonder = null;
            LayWonder(player, new(LogCode.Emissaries));
            return true;
        }

        var holders = Players.Where(color => color != player
                                             && source.Hand(color).Any(card => card.Id == favorite.Id)).ToList();
        if (holders is not [var holder, ..])
        {
            return source.Take(player, favorite.Id);
        }

        if (!source.Pass(holder, player, favorite.Id))
        {
            return false;
        }

        source.Draw(holder, CardKind.Wonder, Held(source.Hand));
        return true;
    }

    // the card of the wonder the player's leader builds, while it is still to be had
    private Card? FavoriteWonderCard(ICardSource source, PlayerColor player)
    {
        Wonder? wanted = LeaderOnMap(player) switch
        {
            Leader.Nebuchadnezzar => Wonder.Gardens,
            Leader.Qin => Wonder.Wall,
            _ => null,
        };
        return wanted is { } wonder && FindWonder(wonder) is null && !Turn.GoneWonders.Contains(wonder)
            ? source.Deck.FirstOrDefault(card => card.Raises == wonder)
            : null;
    }

    // what the history says where the rules give cards: with a deck they are drawn at once, without one it is left to
    // the players
    private LogText Drawn(PlayerColor player, object why, params CardKind[] kinds)
    {
        // an IBO takes action cards, face down, and no other
        if (IsIbo(player))
        {
            kinds = [.. kinds.Where(kind => kind != CardKind.Objective)];
        }

        if (Cards is not { } source)
        {
            return new(LogCode.AskDraw, why,
                LogText.List(LogCode.Ands, kinds.Select(kind => new LogText(LogCode.TheCard, kind))));
        }

        var said = kinds.Select(kind =>
        {
            // a wonder dealt with shared wonders may go to the hand as well as to the table
            var lying = Turn.SharedWonders.Count;
            return !Deal(source, player, kind) ? new LogText(LogCode.NothingToDraw, kind)
                : Turn.SharedWonders.Count > lying
                    ? new LogText(LogCode.WonderLands,
                        CardText(Turn.SharedWonders[^1].Card, NameOfCard(Turn.SharedWonders[^1].Card)))
                : kind == CardKind.Wonder && AwaitsOpenWonder(player) ? new LogText(LogCode.WonderToChoose)
                : kind == CardKind.Action && AwaitsDiscarded(player) ? new LogText(LogCode.ActionToChoose)
                : new LogText(LogCode.Draws, kind);
        });
        return new(LogCode.Colon, why, LogText.List(LogCode.Commas, said.ToList()));
    }

    // the event just turned over, until the line of the history that names it is written
    private Card? _revealed;

    /// <summary>
    /// The cards a line of the history means by a name, for the history to show what they say: an event card the line
    /// names, or the card it says it was about, as one played in a battle. No card for any other name.
    /// </summary>
    public IReadOnlyList<Card> CardsNamed(int line, string name)
    {
        if (line < 0 || line >= Log.Count || Cards is not { } source)
        {
            return [];
        }

        var entry = Log[line];
        var meant = entry.Says.CardIds().Append(entry.Card).OfType<string>().ToHashSet();
        return
        [
            .. source.Deck.Where(card => meant.Contains(card.Id)
                && (card.Kind == CardKind.Event
                    ? card.Name == name
                    : card.Id == entry.Card && (card.BottomName ?? card.Name) == name)),
        ];
    }

    // the event card is drawn the moment the track is empty, and gold in its corner is taken with it; without a
    // deck it is left to the players
    private LogText DrawEvent(PlayerColor player)
    {
        NewEvent(player);
        // with events by choice the drawer says first how much of the card they will take
        return Variants.Events == EventRule.Choice && Cards is not null
            ? new LogText(LogCode.EventDecide)
            : RevealEvent(player);
    }

    private void NewEvent(PlayerColor player)
    {
        Turn.Raided = false;
        Turn.EventGold = 0;
        Turn.SignOnly = null;
        // the plague is over when whoever drew it draws again
        if (Turn.Plague == player)
        {
            Turn.Plague = null;
        }
    }

    private LogText RevealEvent(PlayerColor player) =>
        OfferDiscardedEvent(player) ? new(LogCode.EventToChoose) : TakeEvent(player);

    /// <summary>The event card on the table, as far as the game is told of it.</summary>
    public Card? DrawnEvent => Cards?.OnTable;

    /// <summary>Whether a card can be drawn by hand for the event that is due: never for an IBO, which reads its own.</summary>
    public bool CanDrawEvent =>
        Turn.EventDue is { } player && !IsIbo(player) && Cards is not null && Chore is null && DrawnEvent is null;

    /// <summary>Whether nothing but the sign in the corner of the card counts.</summary>
    public bool SignOnly => Variants.Events == EventRule.SignOnly || Turn.SignOnly == true;

    /// <summary>With events by choice: whether the drawer of the one due has yet to choose.</summary>
    public bool AwaitsEventChoice =>
        Variants.Events == EventRule.Choice && Turn.EventDue is not null && Turn.SignOnly is null;

    // the card out of the deck, or a given one off the discards, on to the table
    private LogText TakeEvent(PlayerColor player, Card? given = null)
    {
        if (Cards is not { } source
            || (given ?? source.Draw(player, CardKind.Event, Held(source.Hand))) is not { } card)
        {
            return new(LogCode.EventByHand);
        }

        Seal();
        _drew = true;
        _revealed = card;
        if (card.Icon != EventSign.Gold)
        {
            return new(LogCode.Event, CardText(card.Id, card.Name));
        }

        var had = Amount(player, Resource.Gold);
        Gain(player, Resource.Gold, 2);
        Turn.EventGold = Amount(player, Resource.Gold) - had;
        return new(LogCode.EventWithGold, CardText(card.Id, card.Name));
    }

    /// <summary>
    /// Draws the card of an event that is due and has none on the table: with events by choice once its drawer has
    /// said whether the sign alone is to count, or after a game saved before events were drawn by themselves.
    /// </summary>
    public bool DrawEventCard(bool signOnly = false)
    {
        if (!CanDrawEvent || Turn.EventDue is not { } player)
        {
            return false;
        }

        Act(() =>
        {
            var stock = StockOf(player);
            NewEvent(player);
            var said = RevealEvent(player);
            if (Variants.Events == EventRule.Choice)
            {
                Turn.SignOnly = signOnly;
                said = signOnly ? LogText.Concat(said, new(LogCode.SignOnlyToo)) : said;
            }

            Write(player, null, said, Changes(player, stock));
        });

        return true;
    }

    /// <summary>What it takes the player to keep the event card: one culture for whoever drew it, two for another.</summary>
    public int KeepCost(PlayerColor player) => player == (Turn.EventDue ?? Turn.Current) ? 1 : 2;

    private Price KeepPrice(PlayerColor player) =>
        Tokenised(Price.Of(KeepCost(player), Resource.CultureToken), player);

    public bool CanKeepEvent(PlayerColor player) =>
        Turn.EventDue is not null && !SignOnly && CanPay(player, KeepPrice(player));

    /// <summary>Culture paid to keep the event card as an action card; there is no way back from it.</summary>
    public bool PayToKeep(PlayerColor player, Card card)
    {
        if (IsIbo(player) || !card.Keepable || !CanKeepEvent(player) || !SignSeenTo(card))
        {
            return false;
        }

        Act(() =>
        {
            var stock = StockOf(player);
            Pay(player, KeepPrice(player));
            Write(player, null, new(LogCode.Keeps, CardText(card.Id, card.Name)), Changes(player, stock));
            Keeping(player, card);
            Seal();
        });

        return true;
    }


    // a card of each kind to every player: when the game starts and in the summary of an age
    private void DealToAll(LogText why)
    {
        if (Cards is null)
        {
            return;
        }

        foreach (var player in TurnOrder)
        {
            Write(player, null, Drawn(player, why, CardKind.Action, CardKind.Objective), []);
        }
    }

    /// <summary>
    /// A card drawn by hand is written in the history; like a throw of the dice, it cannot be taken back.
    /// </summary>
    public bool NoteDraw(PlayerColor player, CardKind kind)
    {
        // before the note, so that those told of it see there is no way back
        Seal();
        // an event card taken by hand is written down as an action card
        return Note(player, new(LogCode.DrawsByHand, kind == CardKind.Event ? CardKind.Action : kind));
    }

    /// <summary>Draws a card for the color outside the moments the rules give one, from the administration.</summary>
    public bool DrawByHand(PlayerColor player, CardKind kind)
    {
        if (Cards is not { } source
            || (kind == CardKind.Wonder && Variants.SharedWonders
                ? LayShared(source, player)
                : source.Draw(player, kind, Held(source.Hand))) is null)
        {
            return false;
        }

        NoteDraw(player, kind);
        return true;
    }

    /// <summary>Takes a card off the hand by hand, as played or thrown away, and writes that down.</summary>
    public bool DiscardByHand(PlayerColor player, Card card)
    {
        // a wonder on the table is in no hand but that of whoever's draw laid it there
        var lying = Turn.SharedWonders.FirstOrDefault(one => one.Card == card.Id);
        if (Cards?.Discard(lying?.Holder ?? player, card.Id) != true)
        {
            return false;
        }

        if (lying is not null)
        {
            Turn.SharedWonders.Remove(lying);
        }

        // the hands are kept outside the game, and there is no way back for them
        Seal();
        Note(player, new(LogCode.Discards, CardText(card.Id, card.Title)));
        return true;
    }

    // ----- on one's own turn -----

    /// <summary>
    /// Whether playing the card takes none of the three actions: one that does not say "as an action", or any with
    /// the shogunate.
    /// </summary>
    public bool CardIsExtra(Card card) =>
        !card.AsAction
        || Turn.Inspired
        || (Has(Turn.Current, CivPower.Shogunate) && !Turn.Used.Contains(TurnPerk.ShogunateCard));

    /// <summary>What playing the card costs, its effect aside.</summary>
    public Price CardPrice(Card card, PlayerColor? player = null) => Tokenised((card.Cost ?? []).Aggregate(
        Price.Free, (price, part) => price + Price.Of(part.Value, part.Key)), player ?? Turn.Current);

    /// <summary>Why the current player cannot play the card now.</summary>
    // what a card is checked by when it is about to take effect: the rival has had their say by then
    private TurnRefusal CheckPlayNow(Card card) =>
        NeedsAnnouncing(card) ? TurnRefusal.Unannounced : CheckPlayCard(card);

    public TurnRefusal CheckPlayCard(Card card)
    {
        if (card.Kind == CardKind.Wonder)
        {
            return CheckWonderSomewhere(card);
        }

        // the architect works from where he lies
        if (card.Effect is not { } effect || effect == CardEffect.GreatArchitect)
        {
            return TurnRefusal.NotNow;
        }

        if (IsFoiled(card))
        {
            return TurnRefusal.CardFoiled;
        }

        var extra = CardIsExtra(card);
        if (CheckAct(extra) is var act && act != TurnRefusal.None)
        {
            return act;
        }

        if (!CanPay(Turn.Current, CardPrice(card)))
        {
            return TurnRefusal.CannotAfford;
        }

        var cities = Cities(Turn.Current);
        return effect switch
        {
            CardEffect.HeroicGeneral when !Turn.Victory => TurnRefusal.NoVictory,
            CardEffect.HeroicGeneral when WasAnswered(effect) => TurnRefusal.AlreadyAnswered,
            CardEffect.HeroicGeneral when cities.All(city => MoodSteps(city) == 0) => TurnRefusal.AllHappy,
            CardEffect.AcademyIdeas when Academies(Turn.Current) == 0 => TurnRefusal.NoAcademy,
            CardEffect.Militia when cities.Count == 0 => TurnRefusal.NotYourCity,
            CardEffect.Militia when !HasPieceLeft(Turn.Current, UnitType.Infantry) => TurnRefusal.NoPieceLeft,
            CardEffect.Militia when MilitiaCities().Count == 0 => TurnRefusal.ArmyFull,
            CardEffect.CityDevelopment when cities.All(city => CheckActivate(city, free: extra) != TurnRefusal.None) =>
                cities.Count == 0 ? TurnRefusal.NotYourCity : CheckActivate(cities[0], free: extra),
            _ => CheckCardEffect(card, cities),
        };
    }

    /// <summary>
    /// The mood of a city one level better after a won battle, and for a mood token once more, in the same city or
    /// in another.
    /// </summary>
    public bool PlayHeroicGeneral(Card card, HexCoord city, HexCoord? again = null)
    {
        var player = Turn.Current;
        if (card.Effect != CardEffect.HeroicGeneral || CheckPlayNow(card) != TurnRefusal.None
            || !IsOwnCity(city) || MoodSteps(city) == 0)
        {
            return false;
        }

        if (again is { } more
            && (!IsOwnCity(more) || MoodSteps(more) < (more == city ? 2 : 1) || Spendable(player, Resource.MoodToken) < 1))
        {
            return false;
        }

        object where = again is { } second && second != city
            ? new LogText(LogCode.Ands, StoredCityName(city), StoredCityName(second))
            : StoredCityName(city);
        PlayOnTurn(card, new(LogCode.BetterMood, where), () =>
        {
            Improve(city);
            if (again is { } other)
            {
                Spend(player, Resource.MoodToken);
                Improve(other);
            }
        });
        return true;
    }

    /// <summary>The player's academies, each worth an idea with a card that counts them.</summary>
    public int Academies(PlayerColor player) =>
        Cities(player).Count(city => this[city].CityElements.ContainsKey(CityElement.Academy));

    /// <summary>An idea for every academy.</summary>
    public bool PlayAcademyIdeas(Card card)
    {
        if (card.Effect != CardEffect.AcademyIdeas || CheckPlayNow(card) != TurnRefusal.None)
        {
            return false;
        }

        var player = Turn.Current;
        var ideas = Academies(player);
        PlayOnTurn(card, new(LogCode.AcademyIdeas, ideas), () => Gain(player, Resource.Ideas, ideas));
        return true;
    }

    /// <summary>The current player's cities with room for the infantry a militia brings.</summary>
    public IReadOnlyList<HexCoord> MilitiaCities() =>
        [.. Cities(Turn.Current).Where(city => HasRoom(city, Turn.Current, UnitType.Infantry))];

    /// <summary>A free infantry in the city, which counts as no activation of it.</summary>
    public bool PlayMilitia(Card card, HexCoord city)
    {
        if (card.Effect != CardEffect.Militia || CheckPlayNow(card) != TurnRefusal.None
            || !MilitiaCities().Contains(city))
        {
            return false;
        }

        var player = Turn.Current;
        PlayOnTurn(card, new(LogCode.FreeInfantry, StoredCityName(city)),
            () => PutUnits(this[city], player, UnitType.Infantry, 1));
        return true;
    }

    private void Improve(HexCoord city)
    {
        var hex = this[city];
        hex.Mood = hex.Mood == Mood.Angry ? Mood.None : Mood.Happy;
        hex.Version++;
    }

    // a card that takes an action is played on the side only once a turn
    private void UseShogunate(Card card)
    {
        if (card.AsAction && CardIsExtra(card))
        {
            // what Alexander's city was activated for goes before the shogunate's once a turn
            if (Turn.Inspired)
            {
                Turn.Inspired = false;
            }
            else
            {
                Mark(TurnPerk.ShogunateCard);
            }
        }
    }

    // the card leaves the hand and does its work; a move under way goes on unless the card takes an action
    private void PlayOnTurn(Card card, LogText what, Action effect)
    {
        var player = Turn.Current;
        var die = Subterfuge(card);
        var price = CardPrice(card);
        var name = CardText(card.Id, card.Name);
        var text = die == true
            ? new LogText(LogCode.CardFoiled, name)
            : new LogText(LogCode.Colon, new LogText(LogCode.CardTag, name), what);
        PlayAs(card, text, () =>
        {
            if (price.Total > 0)
            {
                Pay(player, price);
            }

            // a card cancelled goes back to the hand with nothing done, and its price and action are gone
            if (die == true)
            {
                Turn.FoiledCards.Add(card.Id);
                return;
            }

            Turn.Played.Add(new PlayedCard(player, card.Id));
            CountAsAnswer(card);
            effect();
        });

        // a die has been thrown, so there is no taking it back
        if (die is not null)
        {
            Seal();
        }
    }

    // a card played for what it does itself, as an action or on top of the three
    private void PlayAs(Card card, LogText text, Action change)
    {
        var player = Turn.Current;
        if (!CardIsExtra(card))
        {
            Act(text, () =>
            {
                change();
                return null;
            });
        }
        else
        {
            Keep(() =>
            {
                var stock = StockOf(player);
                UseShogunate(card);
                change();
                Write(player, null, text, Changes(player, stock), extra: true);
            });
        }
    }

    // ----- the subterfuge of an IBO -----

    // the die it throws for a card: whether it cancels it, or null where it does not watch
    private bool? Subterfuge(Card? card) =>
        card is not null && !OnlyLooking && IboFoils(Turn.Current, card) ? Die() >= 5 : null;

    private bool IsFoiled(Card card) => Turn.FoiledCards.Contains(card.Id);

    // A card that was to go with an action has been cancelled before anything happened: it stays in the hand, and the
    // action is there to be taken without it. The card waits for the next turn, or the die could be thrown until it
    // gave way
    private void CallOff(Card card)
    {
        Keep(() =>
        {
            Turn.FoiledCards.Add(card.Id);
            Write(Turn.Current, null, new(LogCode.CardFoiled, CardText(card.Id, card.Name)), [], extra: true);
        });
        Seal();
    }

    // ----- in battle -----

    /// <summary>
    /// Who may play cards for the barbarians in the battle under way: Viriatus's owner, with him within two fields,
    /// while the other side is somebody else. Nobody plays cards for pirates.
    /// </summary>
    public PlayerColor? BarbariansAdvocate =>
        Turn.Battle is not { Naval: false } battle ? null
        : new[] { true, false }.Where(side => battle.Side(side).Color == PlayerColor.Barbarians)
            .SelectMany(side => Players.Where(player =>
                player != battle.Side(!side).Color && LeaderOnMap(player) == Leader.Viriatus
                && FindLeader(player) is { } at && Steps(at, battle.Field) <= 2))
            .Select(player => (PlayerColor?)player)
            .FirstOrDefault();

    // whose card it is that the side plays: its own, or the advocate's for the barbarians
    private PlayerColor? CardHolder(Battle battle, bool attacker) =>
        battle.Side(attacker).Color != PlayerColor.Barbarians ? battle.Side(attacker).Color : BarbariansAdvocate;

    /// <summary>The side of the battle under way the color plays cards for, if for either.</summary>
    public bool? CardSide(PlayerColor color) =>
        Turn.Battle is not { } battle ? null
        : CardHolder(battle, true) == color ? true
        : CardHolder(battle, false) == color ? false
        : null;

    /// <summary>Who puts action cards down for a side of the battle under way, an IBO or a player, if anybody.</summary>
    public PlayerColor? CardPlayerOf(bool attacker) =>
        Turn.Battle is not { } battle ? null : IboCardPlayer(battle, attacker) ?? CardHolder(battle, attacker);

    /// <summary>Why a side's player cannot put any action card down for the round about to be thrown.</summary>
    public TurnRefusal CheckBattleHand(bool attacker) =>
        Turn.Battle is not { Stage: BattleStage.Throw, CardsUp: false } battle
            || CardHolder(battle, attacker) is not { } holder || IsIbo(holder) ? TurnRefusal.NotNow
        : !Uses(holder, Advance.Tactics) ? TurnRefusal.CardsNeedTactics
        : CardsDenied(battle, attacker) ? TurnRefusal.CardsBarred
        : battle.Side(attacker) is { CardPlayed: not null } or { Strategy: true } ? TurnRefusal.CardSpent
        : TurnRefusal.None;

    /// <summary>Why the side cannot play the card in the round about to be thrown.</summary>
    public TurnRefusal CheckPlayInBattle(Card card, bool attacker)
    {
        if (card.Battle is not { } effect)
        {
            return TurnRefusal.NotNow;
        }

        if (CheckBattleHand(attacker) is var closed && closed != TurnRefusal.None)
        {
            return closed;
        }

        var battle = Turn.Battle!;
        return effect switch
        {
            BattleCard.Flanking when !attacker => TurnRefusal.AttackerOnly,
            BattleCard.WedgeFormation when !attacker => TurnRefusal.AttackerOnly,
            BattleCard.WedgeFormation when battle.Naval => TurnRefusal.LandOnly,
            BattleCard.TacticalRetreat when attacker => TurnRefusal.DefenderOnly,
            BattleCard.TacticalRetreat when battle.Naval || Fighters(battle, false).Count == 0 => TurnRefusal.NeedsArmy,
            BattleCard.TacticalRetreat when RetreatFields().Count == 0 => TurnRefusal.NowhereToRetreat,
            _ => CheckTactic(battle, effect, attacker),
        };
    }

    /// <summary>
    /// The fields next to the battle that the whole defending army could retreat to: none with an enemy army or city,
    /// though settlers alone keep nobody out.
    /// </summary>
    public IReadOnlyList<HexCoord> RetreatFields()
    {
        if (Turn.Battle is not { Naval: false } battle)
        {
            return [];
        }

        var color = battle.Defender.Color;
        var units = this[battle.Field].Units.Where(u => u.Key.Color == color).ToList();
        var army = units.Where(u => u.Key.Type.IsMilitary()).Sum(u => u.Value);
        var settlers = units.Where(u => u.Key.Type == UnitType.Settler).Sum(u => u.Value);
        var leads = units.Any(u => u.Key.Type == UnitType.Leader);
        return
        [
            .. battle.Field.Neighbours().Where(to =>
                Contains(to) && this[to] is { IsLand: true, IsHidden: false } hex
                && hex.Units.Keys.All(u => u.Color == color || u.Type == UnitType.Settler)
                && (!hex.HasSettlement || hex.CityOwner == color)
                && hex.ArmySize + army <= ArmyCap(color, leads || hex.Units.ContainsKey((color, UnitType.Leader)))
                && hex.Units.GetValueOrDefault((color, UnitType.Settler)) + settlers <= SettlerLimit),
        ];
    }

    /// <summary>
    /// Plays the card for the side. It can be taken back until the dice are thrown; a retreat needs the field to go
    /// to.
    /// </summary>
    public bool PlayInBattle(Card card, bool attacker, HexCoord? retreat = null)
    {
        if (CheckPlayInBattle(card, attacker) != TurnRefusal.None
            || (card.Battle == BattleCard.TacticalRetreat && (retreat is not { } to || !RetreatFields().Contains(to))))
        {
            return false;
        }

        var holder = CardHolder(Turn.Battle!, attacker)!.Value;
        Keep(() => PlayOnSide(card, attacker, holder, retreat));
        return true;
    }

    // puts the card down for the side, with what it adds; asked by a player or turned up by an IBO
    private void PlayOnSide(Card card, bool attacker, PlayerColor holder, HexCoord? retreat)
    {
        var battle = Turn.Battle!;
        // the battle under way is the one in the turn, which is not the one in the snapshot just taken
        var side = battle.Side(attacker);
        (side.CardPlayed, side.CardId) = (card.Battle, card.Id);
        side.Used.Add(card.Id);
        Turn.Played.Add(new PlayedCard(holder, card.Id));
        var enemies = Fighters(battle, !attacker).Values.Sum();
        var what = card.Battle switch
        {
            BattleCard.HighMorale => new LogText(LogCode.PlusCv, MoraleValue),
            BattleCard.Flanking => new LogText(LogCode.ExtraDie),
            BattleCard.TacticalManeuver => new LogText(LogCode.PlusCv, 1),
            BattleCard.WedgeFormation => new LogText(LogCode.PlusCv, enemies),
            BattleCard.TacticalRetreat => new LogText(LogCode.Retreats),
            _ => Put(battle, card.Battle!.Value, attacker),
        };
        // face down until the dice: the history tells of it then
        side.CardLine = new(LogCode.InBattle, CardText(card.Id, card.BottomName ?? card.Name), what);
        switch (card.Battle)
        {
            case BattleCard.HighMorale:
                side.CardValue += MoraleValue;
                break;
            case BattleCard.TacticalManeuver:
                side.CardValue++;
                break;
            case BattleCard.Flanking:
                side.CardDice++;
                break;
            case BattleCard.WedgeFormation:
                side.CardValue += enemies;
                break;
            case BattleCard.TacticalRetreat:
                side.Retreat = retreat;
                break;
        }

        MoveOnRaid();
    }

    /// <summary>
    /// Why Cyrus cannot set the card aside for two more on the combat value; he can even where the card itself
    /// would do nothing.
    /// </summary>
    public TurnRefusal CheckStrategist(Card card, bool attacker)
    {
        if (card.Battle is null || Turn.Battle is not { Stage: BattleStage.Throw, CardsUp: false } battle)
        {
            return TurnRefusal.NotNow;
        }

        var side = battle.Side(attacker);
        return side.Color == PlayerColor.Barbarians || LeaderOnMap(side.Color) != Leader.Cyrus
               || !IsWith(battle.Field, side.Color, Leader.Cyrus)
            ? TurnRefusal.NotNow
            : !Uses(side.Color, Advance.Tactics) ? TurnRefusal.CardsNeedTactics
            : CardsDenied(battle, attacker) ? TurnRefusal.CardsBarred
            : side.CardPlayed is not null || side.Strategy ? TurnRefusal.CardSpent
            : TurnRefusal.None;
    }

    public bool PlayStrategist(Card card, bool attacker)
    {
        if (CheckStrategist(card, attacker) != TurnRefusal.None)
        {
            return false;
        }

        var battle = Turn.Battle!;
        var color = battle.Side(attacker).Color;
        Keep(() =>
        {
            var side = battle.Side(attacker);
            (side.Strategy, side.CardId) = (true, card.Id);
            side.Used.Add(card.Id);
            Turn.Played.Add(new PlayedCard(color, card.Id));
            side.CardLine = new(LogCode.InBattle, CardText(card.Id, card.BottomName ?? card.Name),
                new LogText(LogCode.Strategist, StrategyValue));
        });
        return true;
    }

    // the cards of the round are turned face up, and only now does the history tell what they are
    private void TurnUpCards(Battle battle)
    {
        battle.CardsUp = true;
        foreach (var side in new[] { battle.Attacker, battle.Defender })
        {
            if (side.CardLine is { } line)
            {
                Write(side.Color, null, line, [], shows: side.CardId);
                side.CardLine = null;
            }
        }
    }

    /// <summary>
    /// The card a side has on the table for the round, as everybody may see it: the one it has played, or the one an
    /// IBO has turned up in vain. Null with none, and while it lies face down.
    /// </summary>
    public Card? CardShown(Battle battle, bool attacker) =>
        !FaceDown(battle) && (battle.Side(attacker).CardId ?? battle.Side(attacker).WastedId) is { } id
            ? CardOf(id)
            : null;

    /// <summary>
    /// Whose hand the card the side has on the table for the round can still go back to: a player's, until the dice.
    /// Null with no card there, or with an IBO's.
    /// </summary>
    public PlayerColor? TakesBack(bool attacker) =>
        Turn.Battle is { Stage: BattleStage.Throw, CardsUp: false } battle
        && battle.Side(attacker) is { CardId: { } id } side && (side.CardPlayed is not null || side.Strategy)
        && Turn.Played.LastOrDefault(one => one.Id == id) is { } put && !IsIbo(put.Player)
            ? put.Player
            : null;

    /// <summary>
    /// Takes the card of the round back into the hand, with everything it added. It is a step like any other, so it
    /// can be undone itself.
    /// </summary>
    public bool TakeBackCard(bool attacker)
    {
        if (TakesBack(attacker) is not { } holder)
        {
            return false;
        }

        Keep(() =>
        {
            var battle = Turn.Battle!;
            var side = battle.Side(attacker);
            var id = side.CardId!;
            // food paid to break a siege is only owed while there is one
            if (side.CardPlayed == BattleCard.Siege)
            {
                battle.Defender.BreakSiege = false;
            }

            side.Used.Remove(id);
            Turn.Played.Remove(new PlayedCard(holder, id));
            (side.CardPlayed, side.CardId, side.CardLine, side.Strategy, side.Retreat) =
                (null, null, null, false, null);
            (side.CardValue, side.CardCancels, side.CardDice) = (0, 0, 0);
        });
        return true;
    }

    // the defending army leaves the field to the attacker, who wins without a throw
    private void Retreat(Battle battle, HexCoord to)
    {
        var color = battle.Defender.Color;
        var (there, back) = (this[battle.Field], this[to]);
        foreach (var (type, count) in there.Units.Where(u => u.Key.Color == color)
                     .Select(u => (u.Key.Type, u.Value)).ToList())
        {
            MoveUnits(there, back, color, type, count);
        }

        // settlers met on the way are beaten without a fight
        foreach (var enemy in back.Units.Keys.Where(u => u.Color != color).Select(u => u.Color).Distinct().ToList())
        {
            LoseSettlers(to, enemy);
        }

        Finish(battle, attackerWon: true);
    }
}
