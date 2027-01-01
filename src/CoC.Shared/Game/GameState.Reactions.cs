namespace CoC.Game;

/// <summary>
/// What a player may do about something another does, or about a card before it is drawn: the Japanese subterfuge,
/// the Maya calendar, Marqzen's mastery of storms and the great mausoleum.
/// </summary>
public sealed partial class GameState
{
    private const int SubterfugeReach = 2;

    private bool HoldsActionCard() =>
        Cards is null
        || HandOf(Turn.Current).Any(card => card is { Kind: CardKind.Action, AsAction: true });

    // ----- subterfuge: a rival near enough cancels an action card for one of their own -----

    private IReadOnlyList<Card> ActionCardsOf(PlayerColor player) =>
        [.. HandOf(player).Where(card => card.Kind == CardKind.Action)];

    private IReadOnlyList<Card> SpareActionCards(PlayerColor player) =>
        [.. ActionCardsOf(player).Where(card => !LiesInFront(player, card.Id))];

    // whether anything of the enemy's stands within reach of a city or an army of the player's
    private bool Watches(PlayerColor player, PlayerColor enemy)
    {
        var mine = _hexes.Where(hex =>
                hex.CityOwner == player
                || hex.Units.Keys.Any(unit => unit.Color == player && unit.Type.IsMilitary()))
            .Select(hex => hex.Coord)
            .ToList();
        var theirs = _hexes.Where(hex =>
                hex.CityOwner == enemy
                || hex.Units.Keys.Any(unit => unit.Color == enemy))
            .Select(hex => hex.Coord);
        return theirs.Any(field => mine.Any(near => Steps(field, near) <= SubterfugeReach));
    }

    private PlayerColor? Counterer() => Players
        .Where(player => player != Turn.Current && Has(player, CivPower.Subterfuge)
                                                && SpareActionCards(player).Count > 0 && Watches(player, Turn.Current))
        .Select(player => (PlayerColor?)player)
        .FirstOrDefault();

    /// <summary>Whether the card has to be announced before it is played, for a rival may cancel it.</summary>
    public bool NeedsAnnouncing(Card card) =>
        card is { Kind: CardKind.Action, Effect: not null } && !Turn.Cleared.Contains(card.Id)
                                                            && Counterer() is not null;

    public bool Announce(Card card)
    {
        if (!NeedsAnnouncing(card) || CheckPlayCard(card) != TurnRefusal.None || Counterer() is not { } rival)
        {
            return false;
        }

        var player = Turn.Current;
        Keep(() =>
        {
            Turn.Chores.Add(new Chore
            {
                Player = rival, Kind = ChoreKind.Counter, Card = card.Id, Source = CardText(card.Id, card.Name), Other = player,
            });
            Write(player, null, new(LogCode.Announces, CardText(card.Id, card.Name)), [], extra: true);
            _drew = true;
        });
        return true;
    }

    private void CounterOptions(Chore chore, Choices choices)
    {
        var player = chore.Other!.Value;
        if (ActionCardsOf(player).FirstOrDefault(card => card.Id == chore.Card) is { } played)
        {
            foreach (var own in SpareActionCards(chore.Player))
            {
                choices.AddNaming(Tr($"Anuluj, odrzucając *{own.Name}*", $"Cancel, discarding *{own.Name}*"),
                    () => Cancel(chore, played, own));
            }
        }

        choices.Add(Tr("Nie anuluj", "Do not cancel"), () =>
        {
            Turn.Cleared.Add(chore.Card);
            Turn.Chores.Remove(chore);
            Write(chore.Player, null, new(LogCode.NotCancelled, chore.Source), []);
        });
    }

    // the card is gone with what it cost and the action it took, and so is the one that stopped it
    private void Cancel(Chore chore, Card played, Card own)
    {
        var player = chore.Other!.Value;
        Turn.Chores.Remove(chore);
        var price = CardPrice(played, player);
        if (price.Total > 0 && price.Suggest(r => Amount(player, r)) is { } payment)
        {
            Pay(player, payment);
        }

        if (CardIsExtra(played))
        {
            UseShogunate(played);
        }
        else
        {
            Turn.Actions++;
        }

        Turn.Played.Add(new PlayedCard(player, played.Id));
        Turn.Played.Add(new PlayedCard(chore.Player, own.Id));
        Write(chore.Player, null, new(LogCode.Subterfuge, CardText(played.Id, played.Name), player), []);
    }

    // ----- the calendar: a look at the event card to come -----

    private bool LookAhead()
    {
        var player = Turn.Current;

        // with the cards on the players' own table there is nothing to show: the one looked at goes under, paid for
        if (Cards is null)
        {
            Aside(new(LogCode.CalendarBury), () => PayCulture(1));
            return true;
        }

        if (Cards.Peek(CardKind.Event, Held(Cards.Hand)) is not { } card)
        {
            return false;
        }

        Keep(() =>
        {
            Turn.Chores.Add(new Chore { Player = player, Kind = ChoreKind.Peek, Card = card.Id, Source = new(LogCode.OfCalendar) });
            Write(player, null, new(LogCode.CalendarPeek), [], extra: true);
            _drew = true;
        });
        return true;
    }

    private void PeekOptions(Chore chore, Action<string, Action> choose)
    {
        if (CultureToSpend > 0)
        {
            choose(Tr("Na spód (1 {CultureToken})", "To the bottom (1 {CultureToken})"), () =>
            {
                var stock = StockOf(chore.Player);
                PayCulture(1);
                Cards?.Bury(CardKind.Event, chore.Card);
                Turn.Chores.Remove(chore);
                Write(chore.Player, null, new(LogCode.CalendarBack), Changes(chore.Player, stock));
                _drew = true;
            });
        }

        choose(Tr("Zostaw na wierzchu", "Leave it on top"), () => Turn.Chores.Remove(chore));
    }

    // ----- Marqzen: what an event took from his city can be taken back -----

    // the city as it stands before the event is carried out
    private void BeforeTheStorm()
    {
        Turn.Storm = null;
        foreach (var player in Players)
        {
            if (LeaderOnMap(player) != Leader.Marqzen || FindLeader(player) is not { } at
                || this[at].CityOwner != player)
            {
                continue;
            }

            Turn.Storm = new Storm(player, at, this[at].Mood,
            [
                .. this[at].Units.Where(u => u.Key.Color == player && u.Key.Type != UnitType.Leader)
                    .Select(u => new UnitsAt(at, u.Key.Type, u.Value)),
            ]);
        }
    }

    private bool Darkened(Storm storm) =>
        this[storm.City].CityOwner == storm.Player
                                       && RankOf(this[storm.City].Mood) < RankOf(storm.Mood);

    private List<UnitsAt> LostIn(Storm storm) =>
    [
        .. storm.Units
            .Select(unit => unit with
            {
                Count = unit.Count - this[storm.City].Units.GetValueOrDefault((storm.Player, unit.Type)),
            })
            .Where(unit => unit.Count > 0),
    ];

    // once everybody has chosen, he is asked
    private void AfterTheStorm()
    {
        if (Turn.Storm is not { } storm || Turn.Chores.Count > 0)
        {
            return;
        }

        if (FindLeader(storm.Player) is null || (!Darkened(storm) && LostIn(storm).Count == 0))
        {
            Turn.Storm = null;
            return;
        }

        Turn.Chores.Add(new Chore { Player = storm.Player, Kind = ChoreKind.Restore, Source = new(LogCode.Just, LeaderTag(storm.Player)) });
    }

    private void RestoreOptions(Chore chore, Action<string, Action> choose)
    {
        if (Turn.Storm is not { } storm)
        {
            return;
        }

        var (darkened, lost) = (Darkened(storm), LostIn(storm));
        void Restore(string what, bool mood, bool units) => choose(what, () =>
        {
            var hex = this[storm.City];
            if (mood)
            {
                hex.Mood = storm.Mood;
                hex.Version++;
            }

            foreach (var unit in units ? lost : [])
            {
                for (var i = 0; i < unit.Count && HasPieceLeft(storm.Player, unit.Type)
                                && HasRoom(storm.City, storm.Player, unit.Type); i++)
                {
                    PutUnits(hex, storm.Player, unit.Type, 1);
                }
            }

            Turn.Storm = null;
            Turn.Chores.Remove(chore);
            var done = mood && units ? LogCode.RestoreBoth : mood ? LogCode.RestoreMood : LogCode.RestoreUnits;
            Write(storm.Player, null, new(LogCode.Colon, TitleOf(chore), new LogText(done)), []);
        });

        if (darkened && lost.Count > 0)
        {
            Restore(Tr("Przywróć nastrój i jednostki", "Restore mood and units"), true, true);
        }

        if (darkened)
        {
            Restore(Tr("Przywróć nastrój", "Restore mood"), true, false);
        }

        if (lost.Count > 0)
        {
            Restore(Tr("Przywróć jednostki", "Restore units"), false, true);
        }

        choose(Tr("Nie cofaj", "Undo nothing"), () =>
        {
            Turn.Storm = null;
            Turn.Chores.Remove(chore);
        });
    }

    // ----- Jimmu: a card used in a battle he has lived through may be bought back -----

    private void OfferRecovery(Battle battle)
    {
        // where no card was revealed nothing was fought
        if (!battle.WasFought())
        {
            return;
        }

        foreach (var side in new[] { battle.Attacker, battle.Defender })
        {
            if (side is not { Led: true, Used.Count: > 0 } || LeaderOnMap(side.Color) != Leader.Jimmu
                || Spendable(side.Color, Resource.CultureToken) < 1)
            {
                continue;
            }

            Turn.Chores.Add(new Chore
            {
                Player = side.Color, Kind = ChoreKind.Recover, Card = string.Join(',', side.Used),
                Source = new(LogCode.Just, LeaderTag(side.Color)),
            });
        }
    }

    private void RecoverOptions(Chore chore, Choices choices)
    {
        if (Cards is not { } source || Spendable(chore.Player, Resource.CultureToken) < 1)
        {
            return;
        }

        var used = chore.Card.Split(',');
        foreach (var card in source.Hand(chore.Player).Where(card => used.Contains(card.Id)))
        {
            choices.AddNaming(Tr($"Odzyskaj *{card.Name}*", $"Take back *{card.Name}*"), () =>
            {
                var at = Turn.Played.FindLastIndex(p => p.Player == chore.Player && p.Id == card.Id);
                if (at < 0)
                {
                    return;
                }

                var stock = StockOf(chore.Player);
                Spend(chore.Player, Resource.CultureToken);
                Turn.Played.RemoveAt(at);
                Turn.Chores.Remove(chore);
                Write(chore.Player, null,
                    new(LogCode.Recovers, TitleOf(chore), CardText(card.Id, card.Name)),
                    Changes(chore.Player, stock));
            });
        }

        choices.Add(Tr("Nie odzyskuj", "Do not take back"), () => Turn.Chores.Remove(chore));
    }

    // ----- the great mausoleum: cards off the top of the discards, and its owner's go under -----

    /// <summary>Whether what the current event leaves behind goes under the discarded cards.</summary>
    public bool DiscardsUnder => HasWonder(Turn.EventDue ?? Turn.Current, Wonder.Mausoleum);

    // what was played last by somebody who has no mausoleum
    private (PlayerColor Player, Card Card)? TopPlayed()
    {
        if (Cards is null)
        {
            return null;
        }

        for (var i = Turn.Played.Count - 1; i >= 0; i--)
        {
            var (player, id) = Turn.Played[i];
            if (!HasWonder(player, Wonder.Mausoleum)
                && Cards.Hand(player).FirstOrDefault(card => card.Id == id) is { Kind: CardKind.Action } card
                && !card.FromEvent)
            {
                return (player, card);
            }
        }

        return null;
    }

    private bool AwaitsDiscarded(PlayerColor player) =>
        Turn.Chores.Any(chore => chore.Kind == ChoreKind.Discards && chore.Player == player);

    private bool OfferDiscarded(PlayerColor player)
    {
        if (!HasWonder(player, Wonder.Mausoleum) || TopPlayed() is null)
        {
            return false;
        }

        // a choice for every card drawn, two of them for the great politician
        Turn.Chores.Add(new Chore { Player = player, Kind = ChoreKind.Discards, Source = new(LogCode.Just, Wonder.Mausoleum) });
        return true;
    }

    // the last discarded event that does not lie in front of anybody: kept for its points, waiting for a battle, or
    // the plague still running
    private Card? TopDiscardedEvent()
    {
        var lying = Turn.Trophies.Select(trophy => trophy.Id).Concat(Omens).ToHashSet();
        return Cards?.DiscardedEvents.FirstOrDefault(card =>
            !lying.Contains(card.Id) && !(card.Happens == EventEffect.Plague && Turn.Plague is not null));
    }

    private bool OfferDiscardedEvent(PlayerColor player)
    {
        if (!HasWonder(player, Wonder.Mausoleum) || TopDiscardedEvent() is not { } top)
        {
            return false;
        }

        Turn.Chores.Add(new Chore
        {
            Player = player, Kind = ChoreKind.DiscardedEvent, Card = top.Id, Source = new(LogCode.Just, Wonder.Mausoleum),
        });
        return true;
    }

    private void DiscardOptions(Chore chore, Choices choices)
    {
        if (Cards is not { } source)
        {
            choices.Add(Tr("Z talii", "From the deck"), () => Turn.Chores.Remove(chore));
            return;
        }

        var player = chore.Player;
        if (chore.Kind == ChoreKind.DiscardedEvent)
        {
            if (CardOf(chore.Card!) is { } shown)
            {
                choices.AddNaming(Tr($"Z odrzuconych: *{shown.Name}*", $"From the discards: *{shown.Name}*"), () =>
                {
                    Turn.Chores.Remove(chore);
                    if (source.Reshow(shown.Id))
                    {
                        var stock = StockOf(player);
                        var said = TakeEvent(player, shown);
                        Write(player, null, said, Changes(player, stock));
                    }

                    _drew = true;
                });
            }
        }
        else if (TopPlayed() is var (from, top))
        {
            // the action card on top by the time it is asked for
            choices.AddNaming(Tr($"Z odrzuconych: *{top.Name}*", $"From the discards: *{top.Name}*"), () =>
            {
                Turn.Chores.Remove(chore);
                if (source.Pass(from, player, top.Id))
                {
                    var at = Turn.Played.FindLastIndex(played => played.Player == from && played.Id == top.Id);
                    if (at >= 0)
                    {
                        Turn.Played.RemoveAt(at);
                    }

                    Write(player, null,
                        new(LogCode.TakesDiscarded, TitleOf(chore), CardText(top.Id, top.Name)), []);
                }

                _drew = true;
            });
        }

        choices.Add(Tr("Z talii", "From the deck"), () =>
        {
            Turn.Chores.Remove(chore);
            var stock = StockOf(player);
            if (chore.Kind == ChoreKind.DiscardedEvent)
            {
                Write(player, null, TakeEvent(player), Changes(player, stock));
            }
            else if (source.Draw(player, CardKind.Action, Held(source.Hand)) is not null)
            {
                Write(player, null, new(LogCode.DrawsByHand, CardKind.Action), []);
            }

            _drew = true;
        });
    }
}
