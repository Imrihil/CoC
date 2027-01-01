namespace CoC.Game;

// the exchange with another player while it is being set up or answered. Kept here, the panel it is put together in and
// the hand its cards are picked from show the same picks
public sealed partial class ActionFlow
{
    private BarterOffer? _draft;
    private PlayerColor _draftBy;

    // the picks made to answer an offer, which mean nothing for the next one
    private BarterOffer? _answering;
    private readonly List<string> _picks = [];

    /// <summary>The offer the player whose turn it is has been setting up, if any.</summary>
    public BarterOffer? BarterDraft
    {
        get
        {
            if (_draft is not null
                && (_draftBy != Game.CurrentPlayer || !Game.BarterPartners.Contains(_draft.Partner)))
            {
                _draft = null;
            }

            // a card that has left the hand meanwhile cannot be unpicked, so it goes by itself
            _draft?.GiveCards.RemoveAll(id => Game.BarterCards(_draftBy).All(card => card.Id != id));
            return _draft;
        }
    }

    /// <summary>The cards picked to answer the offer that waits.</summary>
    public IReadOnlyList<string> BarterPicks
    {
        get
        {
            if (!ReferenceEquals(_answering, Game.Barter))
            {
                _answering = Game.Barter;
                _picks.Clear();
            }

            return _picks;
        }
    }

    public void OpenBarter(PlayerColor partner)
    {
        // another partner: what was asked of the one before means nothing now, what is given stays
        _draft = BarterDraft is { } before
            ? new BarterOffer(partner) { Give = before.Give, GiveCards = before.GiveCards, Shown = before.Shown }
            : new BarterOffer(partner);
        _draftBy = Game.CurrentPlayer;
    }

    public void CloseBarter() => _draft = null;

    public void ShowBarterCards(bool shown)
    {
        if (BarterDraft is { } draft)
        {
            _draft = draft with { Shown = shown };
        }
    }

    public bool OfferBarter()
    {
        if (BarterDraft is not { } draft || !Game.OfferBarter(draft))
        {
            return false;
        }

        _draft = null;
        return true;
    }

    /// <summary>Whether cards of the color are being picked for an exchange: to be offered, or handed over.</summary>
    public bool PicksForBarter(PlayerColor color) =>
        Game.Barter is { } offer
            ? color == offer.Partner && offer.AskCards.Count > 0
            : color == Game.CurrentPlayer && BarterDraft is not null && Game.CheckBarter() == TurnRefusal.None;

    /// <summary>Whether the card has been picked for the exchange.</summary>
    public bool InBarter(string card) =>
        Game.Barter is not null ? BarterPicks.Contains(card) : BarterDraft?.GiveCards.Contains(card) == true;

    /// <summary>Whether a click on the card puts it into the exchange, or takes it out again.</summary>
    public bool CanPickForBarter(PlayerColor color, Card card)
    {
        if (!PicksForBarter(color) || Game.BarterCards(color).All(held => held.Id != card.Id))
        {
            return false;
        }

        if (InBarter(card.Id) || Game.Barter is not { } offer)
        {
            return true;
        }

        // no more of a kind than was asked for
        return Game.BarterCards(color).Count(held => held.Kind == card.Kind && BarterPicks.Contains(held.Id))
               < offer.Asked(card.Kind);
    }

    /// <summary>
    /// Puts the card into the exchange, or takes it out again. True when what a hand is opened for has been picked:
    /// one card for an offer, all that were asked for in answer to one.
    /// </summary>
    public bool PickForBarter(PlayerColor color, Card card)
    {
        if (!CanPickForBarter(color, card))
        {
            return false;
        }

        var picks = Game.Barter is null ? BarterDraft!.GiveCards : _picks;
        if (picks.Remove(card.Id))
        {
            return false;
        }

        picks.Add(card.Id);
        return Game.Barter is not { } offer || picks.Count == offer.AskCards.Values.Sum();
    }
}
