namespace CoC.Game;

/// <summary>A line on something that lies in play, with the card it speaks of where there are cards to read.</summary>
public sealed record TabledLine(string Text, Card? Card);

/// <summary>
/// The event cards that stay around: the wonder the emissaries leave on the table, the great architect, the great
/// diplomat and the great oracle.
/// </summary>
public sealed partial class GameState
{
    public const int ArchitectTokens = 3;
    public const int PactPrice = 2;

    // drawn, but lying face up on the table or face down for somebody's next draw, so in no hand
    private bool IsAside(PlayerColor holder, string id) =>
        (Turn.OpenWonder is { } open && open.Holder == holder && open.Card == id)
        || Turn.SharedWonders.Any(card => card.Holder == holder && card.Card == id)
        || Turn.Foretold.Any(card => card.Holder == holder && card.Card == id);

    /// <summary>
    /// Whether the card lies in front of the player, as the architect's and the diplomat's do while they work: it
    /// cannot be handed over, thrown away or spent from the hand.
    /// </summary>
    public bool LiesInFront(PlayerColor player, string id) =>
        (Turn.Architect is { } architect && architect.Player == player && architect.Card == id)
        || (Turn.Pact is { } pact && pact.Player == player && pact.Card == id);

    private Card? CardOf(string id) => Cards?.Deck.FirstOrDefault(card => card.Id == id);

    public string NameOfCard(string id) => CardOf(id)?.Name ?? id;

    /// <summary>The event cards lying on the table for anybody while they wait: the eclipse and the Trojan horse.</summary>
    public IReadOnlyList<Card> SharedEvents =>
        [.. new[] { Turn.Eclipse, Turn.Trojan }.OfType<string>().Select(CardOf).OfType<Card>()];

    public Architect? Architect => Turn.Architect;

    /// <summary>What lies on the table or in front of a player and still has something to do.</summary>
    public IReadOnlyList<TabledLine> Tabled
    {
        get
        {
            List<TabledLine> lying = [];
            if (Turn.Eclipse is { } eclipse)
            {
                lying.Add(new(Tr("*Zaćmienie Słońca* czeka na bitwę dwóch armii",
                    "*Solar Eclipse* waits for a battle of two armies"), CardOf(eclipse)));
            }

            if (Turn.Trojan is { } horse)
            {
                lying.Add(new(Tr("*Koń Trojański* czeka na szturm miasta",
                    "*Trojan Horse* waits for an assault on a city"), CardOf(horse)));
            }

            if (Turn.OpenWonder is { } open)
            {
                lying.Add(new(Tr($"Cud do wzięcia zamiast dobierania: *{NameOfCard(open.Card)}*",
                    $"Wonder to take instead of drawing: *{NameOfCard(open.Card)}*"), CardOf(open.Card)));
            }

            foreach (var card in SharedWonders)
            {
                lying.Add(new(Tr($"Wspólny cud: *{card.Name}*", $"Shared wonder: *{card.Name}*"), card));
            }

            if (Turn.Architect is { } architect)
            {
                lying.Add(new(Tr(
                        $"{Called(architect.Player)} · *Wielki Architekt*: {architect.Tokens} × {{CultureToken}} "
                        + "na cud",
                        $"{Called(architect.Player)} · *Great Architect*: {architect.Tokens} × {{CultureToken}} "
                        + "for a wonder"),
                    CardOf(architect.Card)));
            }

            if (Turn.Pact is { } pact)
            {
                lying.Add(new(Tr(
                        $"*Wielki Dyplomata*: atak między ({Called(pact.Player)}) i ({Called(pact.With)}) "
                        + $"kosztuje {PactPrice} {{CultureToken}}",
                        $"*Great Diplomat*: an attack between ({Called(pact.Player)}) and ({Called(pact.With)}) "
                        + $"costs {PactPrice} {{CultureToken}}"),
                    CardOf(pact.Card)));
            }

            // the card waiting for them is face down, so the line speaks of the oracle's own
            var oracle = Cards?.Deck.FirstOrDefault(card => card.Effect == CardEffect.Oracle);
            foreach (var player in Turn.Foretold.Select(card => card.For).OfType<PlayerColor>().Distinct())
            {
                lying.Add(new(Tr($"*Wielka Wyrocznia*: karta celu czeka ({Called(player)})",
                    $"*Great Oracle*: an objective card waits ({Called(player)})"), oracle));
            }

            return lying;
        }
    }

    // what keeping a card does at once
    private void Keeping(PlayerColor player, Card card)
    {
        switch (card.Effect)
        {
            case CardEffect.GreatArchitect:
                Turn.Architect = new Architect(player, card.Id, ArchitectTokens);
                break;

            case CardEffect.Diplomacy:
                Turn.Chores.Add(new Chore
                    { Player = player, Kind = ChoreKind.Pact, Card = card.Id, Source = CardText(card.Id, card.Name) });
                break;
        }
    }

    /// <summary>The great diplomat put away, or the oracle consulted.</summary>
    public bool PlayTabled(Card card)
    {
        if (card.Effect is not (CardEffect.Diplomacy or CardEffect.Oracle) || CheckPlayNow(card) != TurnRefusal.None)
        {
            return false;
        }

        var player = Turn.Current;
        if (card.Effect == CardEffect.Diplomacy)
        {
            PlayOnTurn(card, new(LogCode.PutsAway), () =>
            {
                if (Turn.Pact?.Card == card.Id)
                {
                    Turn.Pact = null;
                }
            });
        }
        else
        {
            PlayOnTurn(card, new(LogCode.GoalsForAll), () => Foresee(player, card));
            Seal();
        }

        return true;
    }

    // ----- the great diplomat -----

    // the other one of the pact, when the field holds anything of theirs for the attacker to fight
    private PlayerColor? PactPartner(Hex target, PlayerColor attacker)
    {
        if (Turn.Pact is not { } pact || (pact.Player != attacker && pact.With != attacker))
        {
            return null;
        }

        var other = pact.Player == attacker ? pact.With : pact.Player;
        return target.Units.Keys.Any(unit => unit.Color == other)
               || target.CityOwner == other
            ? other
            : null;
    }

    // the attack is paid to the other side, and the card is gone
    private void PayThePact(PlayerColor attacker, PlayerColor other)
    {
        if (Turn.Pact is not { } pact)
        {
            return;
        }

        var stock = StockOf(other);
        Spend(attacker, Resource.CultureToken, PactPrice);
        // an IBO too: the solo rules have the attacker pay it
        Gain(other, Resource.CultureToken, PactPrice);

        Turn.Played.Add(new PlayedCard(pact.Player, pact.Card));
        Turn.Pact = null;
        Write(other, null, new(LogCode.PactPaid, attacker), Changes(other, stock));
    }

    // ----- the emissaries' wonder -----

    // drawn face up: it stays out of the hand it was drawn into until somebody takes it
    private void LayWonder(PlayerColor player, LogText name)
    {
        var card = Cards is not { } source ? null
            : Variants.SharedWonders ? LayShared(source, player)
            : Turn.OpenWonder is null ? source.Draw(player, CardKind.Wonder, Held(source.Hand))
            : null;
        if (card is null)
        {
            Write(player, null, new(LogCode.PutWonderOnTable, name), []);
            return;
        }

        if (!Variants.SharedWonders)
        {
            Turn.OpenWonder = new OpenWonder(player, card.Id);
        }

        Seal();
        _drew = true;
        Write(player, null, new(LogCode.WonderOnTable, name, CardText(card.Id, card.Name)), []);
    }

    // ----- shared wonders -----

    /// <summary>With shared wonders: the cards on the table that anybody may raise the wonder of.</summary>
    public IReadOnlyList<Card> SharedWonders =>
        Cards is not { } source || Turn.SharedWonders.Count == 0
            ? []
            :
            [
                // out of the hand of whoever's draw brought it, so one thrown away from there is gone from the table
                .. Turn.SharedWonders
                    .Select(lying => source.Hand(lying.Holder).FirstOrDefault(card => card.Id == lying.Card))
                    .OfType<Card>()
                    .Where(card => card.Raises is { } wonder && FindWonder(wonder) is null
                                                             && !Turn.GoneWonders.Contains(wonder)),
            ];

    // drawn to the table instead of into a hand, the favourite of Nebuchadnezzar or Qin if it is still to be had
    private Card? LayShared(ICardSource source, PlayerColor player)
    {
        var favorite = FavoriteWonderCard(source, player);
        var card = favorite is not null && source.Take(player, favorite.Id)
            ? favorite
            : source.Draw(player, CardKind.Wonder, Held(source.Hand));
        if (card is not null)
        {
            Turn.SharedWonders.Add(new OpenWonder(player, card.Id));
        }

        return card;
    }

    // told to draw a wonder, the player chooses between the one on the table and the deck
    private bool OfferOpenWonder(PlayerColor player)
    {
        if (Turn.OpenWonder is not { } open)
        {
            return false;
        }

        if (!AwaitsOpenWonder(player))
        {
            Turn.Chores.Add(new Chore
            {
                Player = player, Kind = ChoreKind.OpenWonder, Card = open.Card, Source = new(LogCode.OfEmissaries),
            });
        }

        return true;
    }

    private bool AwaitsOpenWonder(PlayerColor player) =>
        Turn.Chores.Any(chore => chore.Kind == ChoreKind.OpenWonder && chore.Player == player);

    private void TakeOpenWonder(Chore chore, bool fromTable)
    {
        var player = chore.Player;
        Turn.Chores.Remove(chore);
        if (Cards is not { } source)
        {
            return;
        }

        if (fromTable && Turn.OpenWonder is { } open)
        {
            if (open.Holder != player && !source.Pass(open.Holder, player, open.Card))
            {
                return;
            }

            Turn.OpenWonder = null;
            Write(player, null, new(LogCode.TakesTableWonder, CardText(open.Card, NameOfCard(open.Card))), []);
        }
        else if (source.Draw(player, CardKind.Wonder, Held(source.Hand)) is not null)
        {
            Write(player, null, new(LogCode.DrawsByHand, CardKind.Wonder), []);
        }

        Seal();
        _drew = true;
    }

    // ----- the great oracle -----

    // an objective for everybody, drawn at once and dealt one by one by whoever asked
    private void Foresee(PlayerColor player, Card oracle)
    {
        if (Cards is not { } source)
        {
            return;
        }

        foreach (var _ in TurnOrder)
        {
            if (source.Draw(player, CardKind.Objective, Held(source.Hand)) is not { } card)
            {
                break;
            }

            Turn.Foretold.Add(new Foretold(player, null, card.Id));
            _drew = true;
        }

        Deal(new Chore { Player = player, Card = oracle.Id, Source = CardText(oracle.Id, oracle.Name) });
    }

    private List<Foretold> Undealt(PlayerColor player) =>
        [.. Turn.Foretold.Where(card => card.Holder == player && card.For is null)];

    // whose card is chosen next; the last one goes by itself
    private void Deal(Chore from)
    {
        var player = from.Player;
        var left = Undealt(player);
        var waiting = TurnOrder.Where(other => !IsIbo(other) && Turn.Foretold.All(card => card.For != other)).ToList();
        if (waiting.Count == 0)
        {
            // nobody is left to have one, the card meant for an IBO among them: it goes back to the deck
            foreach (var spare in left)
            {
                if (Cards?.Return(spare.Holder, spare.Card) == true)
                {
                    Turn.Foretold.Remove(spare);
                }
            }

            return;
        }

        if (left.Count == 0)
        {
            return;
        }

        if (left.Count == 1 && waiting.Count == 1)
        {
            HandOver(left[0], waiting[0]);
            return;
        }

        Next(from, player, ChoreKind.Foretell, next => next.Other = waiting[0]);
    }

    private void HandOver(Foretold card, PlayerColor to)
    {
        if (Cards is not { } source || (card.Holder != to && !source.Pass(card.Holder, to, card.Card)))
        {
            return;
        }

        Turn.Foretold[Turn.Foretold.IndexOf(card)] = new Foretold(to, to, card.Card);
        Seal();
        _drew = true;
    }

    // the objective waiting for the player is what they draw
    private bool TakeForetold(PlayerColor player)
    {
        var at = Turn.Foretold.FindIndex(card => card.For == player);
        if (at < 0)
        {
            return false;
        }

        Turn.Foretold.RemoveAt(at);
        return true;
    }
}
