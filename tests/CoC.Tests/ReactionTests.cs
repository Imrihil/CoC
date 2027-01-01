using CoC.Game;

namespace CoC.Tests;

/// <summary>Alexander, the calendar, subterfuge, Marqzen and the great mausoleum.</summary>
public class ReactionTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;

    private static readonly HexCoord BlueCity = new(1, 2);
    private static readonly HexCoord RedCity = new(5, 2);

    private static readonly Card Leadership = new("A-lead", CardKind.Action, "Przywództwo")
        { Effect = CardEffect.Leadership, AsAction = true };

    private sealed class Deck : ICardSource
    {
        public Dictionary<PlayerColor, List<Card>> Cards { get; } = new() { [Blue] = [], [Red] = [] };

        public List<Card> Pile { get; } = [];

        public List<string> Buried { get; } = [];

        public Card? Discarded { get; set; }

        IReadOnlyList<Card> ICardSource.Deck =>
            [.. Pile, .. Cards.Values.SelectMany(c => c), .. new[] { Discarded }.OfType<Card>()];

        public IReadOnlyList<Card> Hand(PlayerColor color) => Cards[color];

        public Card? Draw(PlayerColor color, CardKind kind, IReadOnlyCollection<string> held)
        {
            var card = Pile.FirstOrDefault(c => c.Kind == kind);
            if (card is not null && kind != CardKind.Event)
            {
                Pile.Remove(card);
                Cards[color].Add(card);
            }

            return card;
        }

        public bool Pass(PlayerColor from, PlayerColor to, string id)
        {
            var card = Cards[from].First(c => c.Id == id);
            Cards[from].Remove(card);
            Cards[to].Add(card);
            return true;
        }

        public Card? Peek(CardKind kind, IReadOnlyCollection<string> held) => Pile.FirstOrDefault(c => c.Kind == kind);

        public bool Bury(CardKind kind, string id)
        {
            Buried.Add(id);
            return true;
        }

        public IReadOnlyList<Card> DiscardedEvents => Discarded is { } card ? [card] : [];

        public bool Reshow(string id) => Discarded?.Id == id;
    }

    private static (GameState Game, Deck Deck) Table(Civilization blue, Civilization? red = null)
    {
        var game = new GameState(8, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        Assert.True(game.SetCivilization(Blue, blue));
        if (red is { } other)
        {
            Assert.True(game.SetCivilization(Red, other));
        }

        Assert.True(AcceptWithInfantry(game));
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        var deck = new Deck();
        game.Cards = deck;
        return (game, deck);
    }

    private static void Lead(GameState game, Civilization civilization, Leader leader, HexCoord field)
    {
        var place = civilization.Leaders().ToList().FindIndex(l => l.Leader == leader);
        Assert.True(game.AddUnit(field, Blue, UnitType.Leader));
        game.Turn.Leaders[Blue] = [place];
    }

    private static void Mausoleum(GameState game)
    {
        game.Turn.Stage = GameStage.Turns;
        foreach (var advance in new[] { Advance.Engineering, Advance.Myths, Advance.Priesthood })
        {
            if (!game.HasAdvance(Blue, advance))
            {
                Assert.True(game.ToggleAdvance(Blue, advance));
            }
        }

        game[BlueCity].Mood = Mood.Happy;
        Assert.True(game.ToggleCityElement(new HexCoord(2, 1), CityElement.Settlement, Blue));
        var raised = game.CheckToggleWonder(BlueCity, Wonder.Mausoleum, Blue);
        Assert.True(game.ToggleWonder(BlueCity, Wonder.Mausoleum, Blue), raised.ToString());
    }

    private static void Pick(GameState game, string part)
    {
        var at = game.ChoreOptions().ToList().FindIndex(o => o.Contains(part, StringComparison.Ordinal));
        Assert.True(at >= 0, $"no option with {part}: {string.Join(", ", game.ChoreOptions())}");
        Assert.True(game.DoChore(at));
    }

    [Fact]
    public void Alexander_has_an_action_card_cost_no_action()
    {
        var (game, deck) = Table(Civilization.Greece);
        Lead(game, Civilization.Greece, Leader.Alexander, BlueCity);
        Set(game, Blue, Resource.CultureToken, 1);
        Assert.Equal(TurnRefusal.NoCard, game.CheckDeed(Deed.Inspire));
        deck.Cards[Blue].Add(Leadership);

        Assert.True(game.Perform(Deed.Inspire));

        Assert.True(game.CardIsExtra(Leadership));
        Assert.Equal((0, 0), (game.Turn.Actions, game.Amount(Blue, Resource.CultureToken)));
        Set(game, Blue, Resource.CultureToken, 1);
        Assert.True(game.PlayAtOnce(Leadership));
        Assert.Equal(0, game.Turn.Actions);
        Assert.False(game.Turn.Inspired);
    }

    [Fact]
    public void The_calendar_looks_and_may_put_the_event_under()
    {
        var (game, deck) = Table(Civilization.Maya);
        Assert.True(game.ToggleAdvance(Blue, Advance.Math));
        Assert.True(game.ToggleAdvance(Blue, Advance.Astronomy));
        deck.Pile.Add(new Card("E1", CardKind.Event, "Powódź"));
        Set(game, Blue, Resource.CultureToken, 1);

        Assert.True(game.Perform(Deed.Calendar));
        Assert.Equal((ChoreKind.Peek, "E1"), (game.Chore!.Kind, game.Chore.Card));
        Assert.False(game.CanUndo);
        Pick(game, "Na spód");

        Assert.Equal(["E1"], deck.Buried);
        Assert.Equal(0, game.Amount(Blue, Resource.CultureToken));
        Assert.Null(game.Chore);
    }

    [Fact]
    public void The_calendar_needs_no_culture_to_look()
    {
        var (game, deck) = Table(Civilization.Maya);
        Assert.True(game.ToggleAdvance(Blue, Advance.Math));
        Assert.True(game.ToggleAdvance(Blue, Advance.Astronomy));
        deck.Pile.Add(new Card("E1", CardKind.Event, "Powódź"));
        Set(game, Blue, Resource.CultureToken, 0);

        Assert.True(game.Perform(Deed.Calendar));

        Assert.Equal("Zostaw na wierzchu", Assert.Single(game.ChoreOptions()));
    }

    // paying for a card put under unseen is for cards that lie on the players' own table, not for an empty pile:
    // a bot's view of the game shows no events at all, and planning on it used to fail here
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void The_calendar_takes_nothing_where_there_is_no_event_to_look_at(int culture)
    {
        var (game, _) = Table(Civilization.Maya);
        Assert.True(game.ToggleAdvance(Blue, Advance.Math));
        Assert.True(game.ToggleAdvance(Blue, Advance.Astronomy));
        Set(game, Blue, Resource.CultureToken, culture);

        foreach (var table in new[] { game.BotView(Blue, new Random(1))!, game })
        {
            Assert.False(table.Perform(Deed.Calendar));
            Assert.Equal(culture, table.Amount(Blue, Resource.CultureToken));
            Assert.Null(table.Chore);
        }
    }

    [Theory]
    [InlineData("Anuluj", false)]
    [InlineData("Nie anuluj", true)]
    public void Japan_near_enough_may_cancel_an_action_card(string answer, bool played)
    {
        var (game, deck) = Table(Civilization.Rome, Civilization.Japan);
        Assert.True(game.ToggleAdvance(Red, Advance.Tactics));
        Assert.True(game.ToggleCityElement(new HexCoord(3, 2), CityElement.Settlement, Red));
        deck.Cards[Blue].Add(Leadership);
        deck.Cards[Red].Add(new Card("A-red", CardKind.Action, "Czerwona"));
        Set(game, Blue, Resource.CultureToken, 1);
        Assert.True(game.NeedsAnnouncing(Leadership));
        // the game itself holds the card back until the rival has had their say
        Assert.False(game.PlayAtOnce(Leadership));

        Assert.True(game.Announce(Leadership));
        Assert.Equal((Red, ChoreKind.Counter), (game.Chore!.Player, game.Chore.Kind));
        Pick(game, answer);

        if (played)
        {
            Assert.False(game.NeedsAnnouncing(Leadership));
            Assert.True(game.PlayAtOnce(Leadership));
            Assert.Single(game.InHand(Red, deck.Hand(Red)));
        }
        else
        {
            Assert.Empty(game.InHand(Blue, deck.Hand(Blue)));
            Assert.Empty(game.InHand(Red, deck.Hand(Red)));
            Assert.Equal((1, 0), (game.Turn.Actions, game.Turn.ExtraActions));
        }
    }

    [Fact]
    public void Nobody_far_away_has_a_say()
    {
        var (game, deck) = Table(Civilization.Rome, Civilization.Japan);
        Assert.True(game.ToggleAdvance(Red, Advance.Tactics));
        deck.Cards[Red].Add(new Card("A-red", CardKind.Action, "Czerwona"));

        Assert.False(game.NeedsAnnouncing(Leadership));
    }

    [Fact]
    public void Marqzen_takes_back_what_an_event_did_to_his_city()
    {
        var (game, _) = Table(Civilization.Aztecs);
        Lead(game, Civilization.Aztecs, Leader.Marqzen, BlueCity);
        game[BlueCity].Mood = Mood.Happy;

        game.Turn.EventDue = Blue;
        Assert.True(game.ResolveEvent(
            new Card("E-u", CardKind.Event, "Bunt") { Happens = EventEffect.Uprising }));
        while (game.Chore is { } chore && chore.Kind != ChoreKind.Restore)
        {
            Assert.True(game.DoChore(0));
        }

        if (game.Chore is null)
        {
            // the event left the city alone
            Assert.Equal(Mood.Happy, game[BlueCity].Mood);
            return;
        }

        Pick(game, "Przywróć");
        Assert.Equal(Mood.Happy, game[BlueCity].Mood);
        Assert.Null(game.Turn.Storm);
    }

    [Fact]
    public void Famine_in_Marqzens_city_can_be_undone()
    {
        var (game, _) = Table(Civilization.Aztecs);
        Lead(game, Civilization.Aztecs, Leader.Marqzen, BlueCity);
        game[BlueCity].Mood = Mood.Happy;
        Set(game, Blue, Resource.Food, 0);

        game.Turn.EventDue = Blue;
        Assert.True(game.ResolveEvent(
            new Card("E-f", CardKind.Event, "Głód") { Happens = EventEffect.Famine, Amount = 1 }));
        while (game.Chore is { } chore && chore.Kind != ChoreKind.Restore)
        {
            Assert.True(game.DoChore(0));
        }

        Assert.Equal(ChoreKind.Restore, game.Chore!.Kind);
        Pick(game, "Przywróć nastrój");

        Assert.Equal(Mood.Happy, game[BlueCity].Mood);
    }

    [Fact]
    public void The_mausoleum_takes_the_action_card_played_last()
    {
        var (game, deck) = Table(Civilization.Rome);
        Mausoleum(game);
        deck.Cards[Red].Add(new Card("A-old", CardKind.Action, "Zagrana"));
        game.Turn.Played.Add(new PlayedCard(Red, "A-old"));
        deck.Pile.Add(new Card("A-new", CardKind.Action, "Z talii"));

        Set(game, Blue, Resource.Ideas, 7);
        deck.Pile.Add(new Card("O1", CardKind.Objective, "Cel"));
        Assert.True(game.BuyAdvance(Advance.Writing, new Dictionary<Resource, int> { [Resource.Ideas] = 2 }));
        Assert.Equal(ChoreKind.Discards, game.Chore!.Kind);
        Pick(game, "odrzuconych");

        Assert.Contains(game.InHand(Blue, deck.Hand(Blue)), c => c.Id == "A-old");
        Assert.Empty(deck.Cards[Red]);
    }

    [Fact]
    public void The_mausoleum_answers_for_both_cards_of_a_double_draw()
    {
        var (game, deck) = Table(Civilization.Rome);
        Mausoleum(game);
        var politician = new Card("E-pol", CardKind.Action, "Polityk")
            { Effect = CardEffect.GreatPolitician, AsAction = true };
        deck.Cards[Blue].Add(politician);
        deck.Cards[Red].Add(new Card("A-old", CardKind.Action, "Zagrana"));
        game.Turn.Played.Add(new PlayedCard(Red, "A-old"));
        deck.Pile.Add(new Card("A-1", CardKind.Action, "Pierwsza z talii"));
        deck.Pile.Add(new Card("A-2", CardKind.Action, "Druga z talii"));
        // democracy asks for philosophy
        foreach (var advance in new[] { Advance.Writing, Advance.Philosophy })
        {
            Assert.True(game.HasAdvance(Blue, advance) || game.ToggleAdvance(Blue, advance));
        }

        var government = Enum.GetValues<Advance>()
            .First(a => game.CheckBuyAdvance(a, card: politician) == TurnRefusal.None);

        Assert.True(game.BuyAdvance(government, new Dictionary<Resource, int>(), card: politician));
        Pick(game, "odrzuconych");
        Pick(game, "Z talii");

        Assert.Null(game.Chore);
        Assert.Contains(deck.Cards[Blue], c => c.Id == "A-old");
        Assert.Contains(deck.Cards[Blue], c => c.Id == "A-1");
    }

    [Fact]
    public void The_mausoleum_may_bring_the_last_event_back()
    {
        var (game, deck) = Table(Civilization.Rome);
        Mausoleum(game);
        deck.Discarded = new Card("E-old", CardKind.Event, "Stare");
        deck.Pile.Add(new Card("E-new", CardKind.Event, "Nowe"));
        game.Turn.EventDue = Blue;

        Assert.True(game.DrawEventCard());
        Assert.Equal(ChoreKind.DiscardedEvent, game.Chore!.Kind);
        Assert.False(game.DrawEventCard());
        // the event is still to be had while the card is being chosen
        game.SkipEvent(null);
        Assert.Equal(Blue, game.EventDue);
        Pick(game, "Stare");

        Assert.Null(game.Chore);
        Assert.Contains(game.Log, e => e.Text.Contains("Wydarzenie: *Stare"));
    }

    [Theory]
    [InlineData("Odzyskaj", 0, 1)]
    [InlineData("Nie odzyskuj", 1, 0)]
    public void Jimmu_may_buy_back_a_card_of_a_battle_he_lived_through(string answer, int culture, int held)
    {
        var (game, deck) = Table(Civilization.Japan);
        var card = new Card("A-battle", CardKind.Action, "Klin") { Battle = BattleCard.HighMorale };
        deck.Cards[Blue].Add(card);
        if (!game.HasAdvance(Blue, Advance.Tactics))
        {
            Assert.True(game.ToggleAdvance(Blue, Advance.Tactics));
        }

        Lead(game, Civilization.Japan, Leader.Jimmu, BlueCity);
        var east = new HexCoord(2, 2);
        Assert.True(game.AddUnit(BlueCity, Blue, UnitType.Infantry));
        Assert.True(game.AddUnit(BlueCity, Blue, UnitType.Infantry));
        Assert.True(game.AddUnit(east, Red, UnitType.Infantry));
        Set(game, Blue, Resource.CultureToken, 1);
        Assert.True(game.Move(BlueCity, east,
            new Dictionary<UnitType, int> { [UnitType.Infantry] = 3, [UnitType.Leader] = 1 }));

        Assert.True(game.PlayInBattle(card, attacker: true));
        while (game.Battle is not null)
        {
            Assert.True(game.ThrowDice(new Sixes()));
            while (game.Battle is { Stage: BattleStage.Casualties })
            {
                Assert.True(game.Lose(game.CanLose(true, UnitType.Infantry), UnitType.Infantry));
            }
        }

        Assert.Equal((ChoreKind.Recover, Blue), (game.Chore!.Kind, game.Chore.Player));
        Pick(game, answer);

        Assert.Equal(culture, game.Amount(Blue, Resource.CultureToken));
        Assert.Equal(held, game.InHand(Blue, deck.Hand(Blue)).Count);
        Assert.Null(game.Chore);
    }

    [Fact]
    public void Level_on_points_the_one_with_more_for_cities_wins()
    {
        var (game, _) = Table(Civilization.Rome);
        Assert.True(game.ToggleCityElement(new HexCoord(2, 1), CityElement.Settlement, Blue));
        Assert.True(game.ToggleAdvance(Red, Advance.Engineering));
        Assert.True(game.ToggleAdvance(Red, Advance.Myths));
        var short_of = game.Points(Blue) - game.Points(Red);
        Assert.Equal(0, short_of);

        Assert.Equal([Blue], game.Winners);
        Assert.StartsWith("wygrywa Rzym", game.Verdict);
    }

    [Fact]
    public void The_great_pyramids_win_a_tie()
    {
        var (game, _) = Table(Civilization.Rome);
        game.Turn.Stage = GameStage.Turns;
        foreach (var advance in new[] { Advance.Engineering, Advance.Myths, Advance.Rituals })
        {
            Assert.True(game.ToggleAdvance(Red, advance));
        }

        game[RedCity].Mood = Mood.Happy;
        Assert.True(game.ToggleCityElement(new HexCoord(6, 1), CityElement.Settlement, Red));
        Assert.True(game.ToggleWonder(RedCity, Wonder.Pyramid, Red));
        foreach (var column in new[] { 0, 1, 2, 3 })
        {
            Assert.True(game.ToggleCityElement(new HexCoord(column, 0), CityElement.Settlement, Blue));
        }

        for (var more = Advance.Fishing; game.Points(Blue) < game.Points(Red); more++)
        {
            game.ToggleAdvance(Blue, more);
        }

        Assert.Equal(game.Points(Red), game.Points(Blue));
        Assert.Equal([Red], game.Winners);
    }

    [Fact]
    public void A_barren_sign_wastes_a_field_next_to_a_city()
    {
        var (game, _) = Table(Civilization.Rome);
        var card = new Card("E-b", CardKind.Event, "Susza") { Happens = EventEffect.Famine, Icon = EventSign.Barren };
        game.Turn.EventDue = Blue;
        Assert.False(game.CanResolveEvent(card));

        Assert.True(game.LandTurnsBarren());
        var site = game.BarrenSites()[0];
        Assert.True(game.LayWaste(site));

        Assert.True(game[site].IsBarren);
        Assert.Null(game.Raid);
        Assert.True(game.CanResolveEvent(card));
    }

    private sealed class Sixes : Random
    {
        public override int Next(int minValue, int maxValue) => 10;
    }
}
