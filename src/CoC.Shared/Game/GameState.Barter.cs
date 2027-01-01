namespace CoC.Game;

/// <summary>
/// What the player whose turn it is puts before another: what would go each way. The cards given are named, as the giver
/// sees them; those asked for go by their kind only, as nobody sees another's hand.
/// </summary>
public sealed record BarterOffer(PlayerColor Partner)
{
    public Dictionary<Resource, int> Give { get; init; } = [];
    public Dictionary<Resource, int> Ask { get; init; } = [];
    public List<string> GiveCards { get; init; } = [];
    public Dictionary<CardKind, int> AskCards { get; init; } = [];

    /// <summary>Whether the cards given lie open for the other to see before agreeing.</summary>
    public bool Shown { get; init; }

    public int Given(Resource resource) => Give.GetValueOrDefault(resource);
    public int Asked(Resource resource) => Ask.GetValueOrDefault(resource);
    public int Asked(CardKind kind) => AskCards.GetValueOrDefault(kind);
}

/// <summary>Why an offer cannot be made, or agreed to.</summary>
public enum BarterProblem
{
    None,
    NotNow,
    Nothing,
    Short,
    NoRoom,
    NoCard,

    /// <summary>The cards picked are not what was asked for.</summary>
    Pick,
}

// The exchange between players: on their turn, as a free action, as often as they like. Whatever both agree on changes
// hands at once; promises for later are between the players
public sealed partial class GameState
{
    public static IReadOnlyList<Resource> BarterGoods { get; } =
    [
        Resource.Food, Resource.Wood, Resource.Ore, Resource.Ideas, Resource.Gold, Resource.MoodToken,
        Resource.CultureToken,
    ];

    public static IReadOnlyList<CardKind> BarterKinds { get; } = [CardKind.Action, CardKind.Objective, CardKind.Wonder];

    /// <summary>The offer that waits for its answer.</summary>
    public BarterOffer? Barter => Turn.Barter;

    /// <summary>Who an offer can be made to; an IBO neither gives nor takes.</summary>
    public IReadOnlyList<PlayerColor> BarterPartners => [.. Humans.Where(color => color != Turn.Current)];

    /// <summary>Why no offer can be made now.</summary>
    public TurnRefusal CheckBarter() =>
        CheckAct(extra: true) is var refusal and not TurnRefusal.None ? refusal
        : BarterPartners.Count == 0 ? TurnRefusal.NotNow
        : TurnRefusal.None;

    /// <summary>The cards of a hand that can change it: those not lying in front of their holder.</summary>
    public IReadOnlyList<Card> BarterCards(PlayerColor color) => CardsOf(color);

    /// <summary>How many cards of each kind the offer gives. The other may know that much of cards offered face down,
    /// as their backs tell it.</summary>
    public IReadOnlyList<(CardKind Kind, int Count)> CardsOffered(BarterOffer offer)
    {
        var hand = BarterCards(Turn.Current);
        return
        [
            .. BarterKinds
                .Select(kind => (kind, hand.Count(card => card.Kind == kind && offer.GiveCards.Contains(card.Id))))
                .Where(offered => offered.Item2 > 0),
        ];
    }

    // whether what a player has, less what they let go and with what they get, fits where it is kept
    private bool Fits(PlayerColor player, Resource resource, int gets, int gives) =>
        gets <= gives || Amount(player, resource) - gives + gets <= (Limit(player, resource) ?? int.MaxValue);

    /// <summary>Whether one more of it can be put into what is given.</summary>
    public bool CanGiveMore(BarterOffer offer, Resource resource)
    {
        var more = offer.Given(resource) + 1;
        return more <= Amount(Turn.Current, resource)
               && Fits(offer.Partner, resource, gets: more, gives: offer.Asked(resource));
    }

    /// <summary>Whether one more of it can be asked for.</summary>
    public bool CanAskMore(BarterOffer offer, Resource resource)
    {
        var more = offer.Asked(resource) + 1;
        return more <= Amount(offer.Partner, resource)
               && Fits(Turn.Current, resource, gets: more, gives: offer.Given(resource));
    }

    // whether both have what they are to give and room for what they are to get
    private BarterProblem CheckGoods(BarterOffer offer)
    {
        foreach (var resource in BarterGoods)
        {
            var (given, asked) = (offer.Given(resource), offer.Asked(resource));
            if (given < 0 || asked < 0 || given > Amount(Turn.Current, resource)
                || asked > Amount(offer.Partner, resource))
            {
                return BarterProblem.Short;
            }

            if (!Fits(Turn.Current, resource, asked, given) || !Fits(offer.Partner, resource, given, asked))
            {
                return BarterProblem.NoRoom;
            }
        }

        var mine = BarterCards(Turn.Current).Select(card => card.Id).ToList();
        var theirs = BarterCards(offer.Partner);
        return offer.GiveCards.Any(id => !mine.Remove(id))
               || offer.AskCards.Any(a => a.Value < 0 || a.Value > theirs.Count(card => card.Kind == a.Key))
            ? BarterProblem.NoCard
            : BarterProblem.None;
    }

    /// <summary>Why the offer cannot be put before the other.</summary>
    public BarterProblem CheckOffer(BarterOffer offer) =>
        CheckBarter() != TurnRefusal.None || !BarterPartners.Contains(offer.Partner) ? BarterProblem.NotNow
        : offer.Give.Keys.Concat(offer.Ask.Keys).Any(resource => !BarterGoods.Contains(resource))
          || offer.AskCards.Keys.Any(kind => !BarterKinds.Contains(kind)) ? BarterProblem.NotNow
        : offer.Give.Values.Sum() + offer.Ask.Values.Sum() + offer.GiveCards.Count + offer.AskCards.Values.Sum() == 0
            ? BarterProblem.Nothing
        : CheckGoods(offer);

    public bool OfferBarter(BarterOffer offer)
    {
        if (CheckOffer(offer) != BarterProblem.None)
        {
            return false;
        }

        Keep(() =>
        {
            EndMoving();
            // copied, so that what is still being set up in a panel is not what lies on the table
            Turn.Barter = offer with
            {
                Give = offer.Give.Where(g => g.Value > 0).ToDictionary(),
                Ask = offer.Ask.Where(a => a.Value > 0).ToDictionary(),
                GiveCards = [.. offer.GiveCards],
                AskCards = offer.AskCards.Where(a => a.Value > 0).ToDictionary(),
            };
        });
        return true;
    }

    /// <summary>
    /// Calls the offer off, whichever side says so. It goes without a trace; where there is no step left to take back,
    /// it is just taken off the table.
    /// </summary>
    public bool CancelBarter()
    {
        if (Turn.Barter is null)
        {
            return false;
        }

        if (!Undo())
        {
            Apply(() => Turn.Barter = null);
        }

        return true;
    }

    /// <summary>Why the other cannot agree, handing over these cards of theirs.</summary>
    public BarterProblem CheckAccept(IReadOnlyCollection<string> cards)
    {
        if (Turn.Barter is not { } offer)
        {
            return BarterProblem.NotNow;
        }

        if (CheckGoods(offer) is var problem and not BarterProblem.None)
        {
            return problem;
        }

        var theirs = BarterCards(offer.Partner);
        var picked = cards.Distinct().Select(id => theirs.FirstOrDefault(card => card.Id == id)).ToList();
        return picked.Count != cards.Count || picked.Any(card => card is null)
               || BarterKinds.Any(kind => picked.Count(card => card!.Kind == kind) != offer.Asked(kind))
            ? BarterProblem.Pick
            : BarterProblem.None;
    }

    /// <summary>The other agrees, and everything changes hands.</summary>
    public bool AcceptBarter(IReadOnlyCollection<string> cards)
    {
        if (Turn.Barter is not { } offer || CheckAccept(cards) != BarterProblem.None)
        {
            return false;
        }

        var (giver, partner) = (Turn.Current, offer.Partner);
        var theirs = cards.ToList();
        Keep(() =>
        {
            var (before, across) = (StockOf(giver), StockOf(partner));
            foreach (var resource in BarterGoods)
            {
                var shift = offer.Asked(resource) - offer.Given(resource);
                if (shift != 0)
                {
                    _stock[(giver, resource)] = Amount(giver, resource) + shift;
                    _stock[(partner, resource)] = Amount(partner, resource) - shift;
                }
            }

            if (Cards is { } source)
            {
                foreach (var id in offer.GiveCards)
                {
                    source.Pass(giver, partner, id);
                }

                foreach (var id in theirs)
                {
                    source.Pass(partner, giver, id);
                }
            }

            Turn.Barter = null;
            // how many cards went, and not which
            Write(giver, null, new(LogCode.Barter, partner, offer.GiveCards.Count, theirs.Count),
                Changes(giver, before), extra: true);
            Write(partner, null, new(LogCode.BarterAcross, giver, theirs.Count, offer.GiveCards.Count),
                Changes(partner, across), extra: true);
        });
        // the other has agreed, and may have seen what they were given: there is no way back by the player's own hand
        Seal();
        return true;
    }
}
