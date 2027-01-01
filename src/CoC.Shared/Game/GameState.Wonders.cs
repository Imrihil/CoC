namespace CoC.Game;

/// <summary>
/// What the wonders do in a game and are worth at its end. The great wall and the gardens' hold on attackers are with
/// battles and movement, and the great statue's action is among the abilities.
/// </summary>
public sealed partial class GameState
{
    public const int WonderValue = 4;
    public const int PyramidValue = 5;

    // the wonders of a city go to its new owner, who built them is remembered
    private static void HandWonders(Hex hex, PlayerColor owner)
    {
        for (var i = 0; i < hex.MutableWonders.Count; i++)
        {
            var wonder = hex.MutableWonders[i];
            hex.MutableWonders[i] = wonder with { Color = owner, Builder = wonder.Builder ?? wonder.Color };
        }
    }

    // the great gardens hold their city against whoever comes to take it, when barbarians have it too
    private bool GardensGrow(HexCoord city) => this[city].Wonders.Any(placed => placed.Type == Wonder.Gardens);

    private bool HoldsWonder(HexCoord city, Wonder wonder) =>
        this[city].Wonders.Any(placed => placed.Type == wonder && placed.Color == Turn.Current);

    // ----- raising a wonder: a happy city activated, the card out of the hand and its price paid -----

    public const int RoyalMasonry = 2;

    /// <summary>The wonder cards the current player can raise: those in hand, and those shared on the table.</summary>
    public IReadOnlyList<Card> WonderCards() =>
        [.. HandOf(Turn.Current).Where(card => card is { Kind: CardKind.Wonder, Raises: not null }), .. SharedWonders];

    /// <summary>
    /// The advances the color still lacks for wonders it could raise, with those wonders: each asks for an advance of
    /// its own and for engineering. The cards on the table count for everybody; those in the color's hand only where
    /// <paramref name="inHand"/>, so that a hand which is not shown gives nothing away.
    /// </summary>
    public ILookup<Advance, Wonder> LackedForWonders(PlayerColor color, bool inHand) =>
        (inHand ? HandOf(color) : []).Concat(SharedWonders)
        .Where(card => card.Kind == CardKind.Wonder)
        .Select(card => card.Raises)
        .OfType<Wonder>()
        .SelectMany(wonder => new[] { wonder.Requirement(), Advances.WonderBuilding },
            (wonder, advance) => (Wonder: wonder, Advance: advance))
        .Where(need => !HasAdvance(color, need.Advance))
        .ToLookup(need => need.Advance, need => need.Wonder);

    /// <summary>The advance the current player lacks for the wonder, its own before the one all of them ask for.</summary>
    public Advance? MissingForWonder(Wonder wonder) =>
        !Uses(Turn.Current, wonder.Requirement()) && Turn.Architect?.Player != Turn.Current ? wonder.Requirement()
        : !Uses(Turn.Current, Advances.WonderBuilding) ? Advances.WonderBuilding
        : null;

    /// <summary>Nebuchadnezzar and Qin raise wonders in their city for no action.</summary>
    public bool RaisesFree(HexCoord city) =>
        IsWith(city, Turn.Current, Leader.Nebuchadnezzar) || IsWith(city, Turn.Current, Leader.Qin);

    /// <summary>What the card asks in this city. Gold stands in for resources, and nothing for culture.</summary>
    public Price WonderPrice(HexCoord city, Card card)
    {
        var price = WonderPriceAlone(city, card);
        return Turn.Architect is { } architect && architect.Player == Turn.Current
            ? price.Without(Resource.CultureToken, architect.Tokens)
            : price;
    }

    // before what the great architect brings
    private Price WonderPriceAlone(HexCoord city, Card card)
    {
        var player = Turn.Current;
        // the builders' two favorite wonders come cheaper to them
        var spared = (card.Raises == Wonder.Gardens && IsWith(city, player, Leader.Nebuchadnezzar))
                     || (card.Raises == Wonder.Wall && IsWith(city, player, Leader.Qin))
            ? RoyalMasonry
            : 0;
        var price = (card.Cost ?? []).Aggregate(Price.Free, (sum, part) => sum + (part.Key.IsToken()
            ? Price.Of(Math.Max(0, part.Value - spared), part.Key)
            : Price.Of(part.Value, part.Key, Resource.Gold)));
        if (Has(player, CivPower.Architecture))
        {
            price = price.Also(Resource.MoodToken, [.. Goods, Resource.CultureToken]);
        }

        if (IsWith(city, player, Leader.Acamapichtli))
        {
            price = price.Twofold(Resource.Captive, [.. Goods, Resource.Ideas, Resource.Gold]);
        }

        // Xerxes takes two off any wonder of his city; the card does not say off what, so the payer says
        return IsWith(city, player, Leader.Xerxes) ? price.Less(RoyalMasonry) : price;
    }

    /// <summary>Why the wonder of the card cannot be raised in the city.</summary>
    public TurnRefusal CheckWonder(HexCoord city, Card card, Activation? how = null)
    {
        if (Turn.Plague is not null && !Uses(Turn.Current, Advance.Sanitation))
        {
            return TurnRefusal.Plague;
        }

        if (card.Raises is not { } wonder || WonderCards().All(held => held.Id != card.Id))
        {
            return TurnRefusal.NoCard;
        }

        // the fee of Darius or of Ahuitzotl raises a wonder for no action
        var royal = how is { Royal: true };
        if (royal && RoyalFee(city, CityTask.Build) is null)
        {
            return TurnRefusal.NotNow;
        }

        if (CheckActivate(city, free: royal || RaisesFree(city)) is var activate && activate != TurnRefusal.None)
        {
            return activate;
        }

        if (CheckWay(city, how) is var way && way != TurnRefusal.None)
        {
            return way;
        }

        var hex = this[city];
        if (FindWonder(wonder) is not null || Turn.GoneWonders.Contains(wonder))
        {
            return TurnRefusal.WonderBuilt;
        }

        if ((wonder == Wonder.Gardens && AnyIbo(Leader.Nebuchadnezzar))
            || (wonder == Wonder.Wall && AnyIbo(Leader.Qin)))
        {
            return TurnRefusal.ReservedForIbo;
        }

        if (MissingForWonder(wonder) is not null)
        {
            return TurnRefusal.NeedsAdvance;
        }

        if (WorkingMood(city) != Mood.Happy)
        {
            return TurnRefusal.NotHappy;
        }

        if (CheckCityGrowth(hex) != CityRefusal.None)
        {
            return TurnRefusal.CityTooBig;
        }

        if (wonder == Wonder.Lighthouse && !hex.CityElements.ContainsKey(CityElement.Port))
        {
            return TurnRefusal.LighthouseNeedsPort;
        }

        if (!CanPay(Turn.Current, WonderPrice(city, card)))
        {
            return TurnRefusal.CannotAfford;
        }

        return royal
            ? CheckRoyal(city, CityTask.Build, WonderPrice(city, card).Suggest(r => Amount(Turn.Current, r))!)
            : TurnRefusal.None;
    }

    // whether the card can be played at all: in one city or another
    private TurnRefusal CheckWonderSomewhere(Card card)
    {
        var refusals = Cities(Turn.Current).Select(city => CheckWonder(city, card)).ToList();
        return refusals.Count == 0 ? TurnRefusal.NotYourCity
            : refusals.Contains(TurnRefusal.None) ? TurnRefusal.None
            : refusals[0];
    }

    /// <summary>Raises the wonder of the card in the city; the card leaves the hand.</summary>
    public bool BuildWonder(
        HexCoord city, Card card, IReadOnlyDictionary<Resource, int> payment, Activation? how = null)
    {
        var player = Turn.Current;
        // the ballcourts help with collecting and recruiting only
        how = how is null ? null : how with { Enlarged = false };
        if (CheckWonder(city, card, how) != TurnRefusal.None
            || CheckPayment(player, WonderPrice(city, card), payment) != TurnRefusal.None
            || (how is { Royal: true } && CheckRoyal(city, CityTask.Build, payment) != TurnRefusal.None))
        {
            return false;
        }

        var wonder = card.Raises!.Value;
        var fee = how is { Royal: true } ? RoyalFee(city, CityTask.Build) : null;
        var free = fee is not null || RaisesFree(city);
        LogText raises = new(LogCode.RaisesWonder, wonder);
        raises = free ? new(LogCode.Colon, LeaderTag(player), raises) : raises;
        // the architect's card goes once any of its culture has been put into a wonder
        var architect = Turn.Architect is { } lying && lying.Player == player
                        && WonderPriceAlone(city, card).Asking(Resource.CultureToken) > 0
            ? lying
            : null;
        ActInCity(city, raises, () =>
        {
            Pay(player, payment);
            if (fee is not null)
            {
                PayRoyal(fee);
            }

            // a shared one leaves the hand it was drawn to the table through
            var lying = Turn.SharedWonders.FirstOrDefault(one => one.Card == card.Id);
            Turn.Played.Add(new PlayedCard(lying?.Holder ?? player, card.Id));
            if (lying is not null)
            {
                Turn.SharedWonders.Remove(lying);
            }

            if (architect is not null)
            {
                Turn.Played.Add(new PlayedCard(player, architect.Card));
                Turn.Architect = null;
            }

            var hex = this[city];
            hex.MutableWonders.Add(new PlacedWonder(wonder, player));
            Turn.Raised.Add(new AgeMark(player, Turn.Age));
            // in the last five rounds of the long game a wonder may be what ends it
            if (Variants.Length == GameLength.Wonder && IsClosingRound(Turn.Age, Turn.Round))
            {
                Turn.Ending = true;
            }

            hex.Version++;
            Honour(city, player);
            return wonder == Wonder.Statue ? Drawn(player, wonder, CardKind.Objective) : null;
        }, how: how, free: free);
        return true;
    }

    // ----- great arena: mood and culture tokens are spent for one another -----

    private Price Tokenised(Price price) => Tokenised(price, Turn.Current);

    private Price Tokenised(Price price, PlayerColor player) =>
        HasWonder(player, Wonder.Arena) ? price.WithTokensAlike() : price;

    /// <summary>Whether the player has any of what is asked for, or with the arena of the other token.</summary>
    public bool CanSpend(PlayerColor player, Resource resource) => Spendable(player, resource) > 0;

    // what the player can give where this is asked for: with the arena either token does for the other
    private int Spendable(PlayerColor player, Resource resource) =>
        Amount(player, resource)
        + (resource.IsToken() && HasWonder(player, Wonder.Arena)
            ? Amount(player, resource == Resource.MoodToken ? Resource.CultureToken : Resource.MoodToken)
            : 0);

    // pays with what is asked for, and with the arena makes up the rest in the other token
    private void Spend(PlayerColor player, Resource resource, int count = 1) =>
        Pay(player, Tokenised(Price.Of(count, resource), player));

    // what the player can spend where culture is asked for
    private int CultureToSpend => TokenPrice(Resource.CultureToken, 1).Accepted.Sum(r => Amount(Turn.Current, r));

    // culture first, and with the arena mood for the rest
    private void PayCulture(int amount)
    {
        if (amount > 0)
        {
            Pay(Turn.Current, TokenPrice(Resource.CultureToken, amount));
        }
    }

    // ----- victory points -----

    /// <summary>
    /// A wonder is worth four points. Held by another than who built it, they get two each; the great pyramid is worth
    /// five and stays with its builder whoever holds it.
    /// </summary>
    private int WonderPoints(PlayerColor player) => WonderWorths(player).Sum(wonder => wonder.Points);

    /// <summary>What each wonder on the map is worth to the player, those worth nothing left out.</summary>
    public IReadOnlyList<(Wonder Wonder, int Points)> WonderWorths(PlayerColor player) =>
    [
        .. _hexes.SelectMany(hex => hex.Wonders)
            .Select(wonder => (Wonder: wonder.Type, Points: Worth(wonder, player)))
            .Where(wonder => wonder.Points > 0),
    ];

    private static int Worth(PlacedWonder wonder, PlayerColor player)
    {
        var builder = wonder.Builder ?? wonder.Color;
        if (wonder.Type == Wonder.Pyramid)
        {
            return builder == player ? PyramidValue : 0;
        }

        return builder == wonder.Color
            ? wonder.Color == player ? WonderValue : 0
            : (wonder.Color == player ? WonderValue / 2 : 0) + (builder == player ? WonderValue / 2 : 0);
    }

    // a wonder that falls leaves the game with its card
    private void Perish(IEnumerable<PlacedWonder> wonders) =>
        Turn.GoneWonders.AddRange(wonders.Select(wonder => wonder.Type));

    // the great pyramids brought down by an event still decide a tie for who built them
    private void RememberPyramid(IEnumerable<PlacedWonder> wonders)
    {
        if (wonders.FirstOrDefault(wonder => wonder.Type == Wonder.Pyramid) is { } pyramid)
        {
            Turn.FallenPyramid = pyramid.Builder ?? pyramid.Color;
        }
    }

    // ----- great lighthouse: a free ship for activating its city, and the say on who starts an age -----

    private PlayerColor? LighthouseKeeper =>
        _hexes.SelectMany(h => h.Wonders)
            .FirstOrDefault(w => w.Type == Wonder.Lighthouse && w.Color != PlayerColor.Barbarians)?.Color;

    /// <summary>The sea fields the free ship of an activated lighthouse city can be put on.</summary>
    public IReadOnlyList<HexCoord> LighthouseSeas()
    {
        if (Turn.Lighthouse == 0 || Phase != GamePhase.Play || Turn.Stage != GameStage.Turns || IsBusy
            || !HasPieceLeft(Turn.Current, UnitType.Ship))
        {
            return [];
        }

        return
        [
            .. _hexes
                .Where(h => h is { Terrain: Terrain.Water, IsHidden: false }
                            && h.Units.Keys.All(unit => unit.Color == Turn.Current))
                .Select(h => h.Coord),
        ];
    }

    public bool PlaceLighthouseShip(HexCoord sea)
    {
        if (!LighthouseSeas().Contains(sea))
        {
            return false;
        }

        var player = Turn.Current;
        Keep(() =>
        {
            Turn.Lighthouse--;
            PutUnits(this[sea], player, UnitType.Ship, 1);
            Write(player, null, new(LogCode.LighthouseShip, Wonder.Lighthouse), [], extra: true);
        });
        return true;
    }

    public bool SkipLighthouse()
    {
        if (LighthouseSeas().Count == 0)
        {
            return false;
        }

        Keep(() => Turn.Lighthouse--);
        return true;
    }

    // ----- great library: one advance of another's board a turn, until it ends -----

    /// <summary>Whether the player can use what the advance gives: it is theirs, or borrowed from the library.</summary>
    public bool Uses(PlayerColor player, Advance advance) =>
        // an IBO has advances to show, not to use: what they do for it the solo rules say
        !IsIbo(player) && (HasAdvance(player, advance) || (Turn.Borrowed == advance && Turn.Current == player))
        // the Egyptians' god-king: what he has of theocracy gives him the autocracy in the same place
        || (!IsIbo(player) && advance.Group() == AdvanceGroup.Autocracy && HasAdvance(player, advance + Advances.PerGroup)
                                                      && Has(player, CivPower.ManGod));

    public Advance? Borrowed => Turn.Borrowed;

    /// <summary>What the current player could borrow now: any advance they lack that is not of a government. Routes that
    /// wait for a choice do not close the library: what is borrowed before they are settled counts for them.</summary>
    public IReadOnlyList<Advance> LibraryChoices() =>
        CheckAct(extra: true, atEvent: true) is not (TurnRefusal.None or TurnRefusal.TradePending) || !LibraryUnused
            ? []
            : [.. Enum.GetValues<Advance>().Where(a => !a.Group().IsGovernment() && !HasAdvance(Turn.Current, a))];

    private bool LibraryUnused => Turn.Borrowed is null && HasWonder(Turn.Current, Wonder.Library);

    // whether borrowing could still change what the routes bring: the currency, for gold, or the storage, for food that
    // would not fit; with either the routes are not to come in by themselves
    private bool LibraryMayHelpTrade(TradeOffer routes)
    {
        if (routes.All == 0 || !LibraryUnused)
        {
            return false;
        }

        var player = Turn.Current;
        var gold = !HasAdvance(player, Advance.Currency) && routes.All > routes.AllBarbarian
                   && (Limit(player, Resource.Gold) is not { } most || Amount(player, Resource.Gold) < most);
        var food = !HasAdvance(player, Advance.Storage)
                   && Limit(player, Resource.Food) is { } room && Amount(player, Resource.Food) + routes.All > room;
        return gold || food;
    }

    // the borrowed advance goes back, and with a borrowed storage what only it could hold
    private void GiveBack()
    {
        var borrowed = Turn.Borrowed;
        Turn.Borrowed = null;
        var player = Turn.Current;
        if (borrowed != Advance.Storage || Limit(player, Resource.Food) is not { } most
                                        || Amount(player, Resource.Food) <= most)
        {
            return;
        }

        var stock = StockOf(player);
        Pay(player, Resource.Food, Amount(player, Resource.Food) - most);
        Write(player, null, new(LogCode.LibraryOverflow, Wonder.Library), Changes(player, stock),
            extra: true);
    }

    public bool Borrow(Advance advance)
    {
        if (!LibraryChoices().Contains(advance))
        {
            return false;
        }

        var player = Turn.Current;
        Keep(() =>
        {
            Turn.Borrowed = advance;
            Write(player, null, new(LogCode.LibraryLends, Wonder.Library, advance), [], extra: true);
            // as if bought earlier in the game, so the routes pay as they would have at the start of the turn
            if (advance == Advance.TradeRoutes)
            {
                UseTradeRoutes();
            }
        });
        return true;
    }
}
