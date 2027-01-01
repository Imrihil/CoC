using CoC.Game;

namespace CoC.Tests;

/// <summary>The emissaries' wonder, the great architect, the great diplomat and the great oracle.</summary>
public class TabledCardTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;

    private static readonly HexCoord BlueCity = new(1, 2);
    private static readonly HexCoord RedCity = new(7, 2);
    private static readonly HexCoord East = new(2, 2);

    private static readonly Card Architect = new("E55", CardKind.Action, "Wielki Architekt")
        { Effect = CardEffect.GreatArchitect, FromEvent = true, Keepable = true };

    private static readonly Card Diplomat = new("E57", CardKind.Action, "Wielki Dyplomata")
        { Effect = CardEffect.Diplomacy, AsAction = true, FromEvent = true, Keepable = true };

    private static readonly Card Oracle = new("E58", CardKind.Action, "Wielka Wyrocznia")
        { Effect = CardEffect.Oracle, AsAction = true, FromEvent = true, Keepable = true };

    private sealed class Deck : ICardSource
    {
        private readonly List<Card> _pile = [];

        public Dictionary<PlayerColor, List<Card>> Cards { get; } = new() { [Blue] = [], [Red] = [] };

        public List<Card> All { get; } = [];

        IReadOnlyList<Card> ICardSource.Deck => All;

        public void Stack(params Card[] cards)
        {
            _pile.AddRange(cards);
            All.AddRange(cards);
        }

        public IReadOnlyList<Card> Hand(PlayerColor color) => Cards[color];

        public Card? Draw(PlayerColor color, CardKind kind, IReadOnlyCollection<string> held)
        {
            var card = _pile.FirstOrDefault(c => c.Kind == kind);
            if (card is not null)
            {
                _pile.Remove(card);
                Cards[color].Add(card);
            }

            return card;
        }

        public bool Return(PlayerColor color, string id)
        {
            var card = Cards[color].First(c => c.Id == id);
            Cards[color].Remove(card);
            _pile.Add(card);
            return true;
        }

        public bool Pass(PlayerColor from, PlayerColor to, string id)
        {
            var card = Cards[from].First(c => c.Id == id);
            Cards[from].Remove(card);
            Cards[to].Add(card);
            return true;
        }
    }

    private static (GameState Game, Deck Deck) Table(bool ibo = false)
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        if (ibo)
        {
            Assert.True(game.SetIbo(Red, true));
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

    private static void Keep(GameState game, Deck deck, Card card)
    {
        game.Turn.EventDue = Blue;
        Set(game, Blue, Resource.CultureToken, 1);
        Assert.True(game.PayToKeep(Blue, card));
        deck.Cards[Blue].Add(card);
        game.Turn.EventDue = null;
    }

    private static void Pick(GameState game, string part)
    {
        var at = game.ChoreOptions().ToList().FindIndex(o => o.Contains(part, StringComparison.Ordinal));
        Assert.True(at >= 0, $"no option with {part}: {string.Join(", ", game.ChoreOptions())}");
        Assert.True(game.DoChore(at));
    }

    private static void Emissaries(GameState game)
    {
        game.Turn.EventDue = Blue;
        Assert.True(game.ResolveEvent(
            new Card("E40", CardKind.Event, "Spotkanie Emisariuszy") { Happens = EventEffect.Emissaries }));
        game.Turn.EventDue = null;
        Assert.True(game.DoChore(0));
    }

    private static Card Wonder(string id, string name) => new(id, CardKind.Wonder, name);

    [Fact]
    public void Events_waiting_for_a_battle_lie_on_the_table_as_cards()
    {
        var (game, deck) = Table();
        var eclipse = new Card("E41", CardKind.Event, "Zaćmienie Słońca") { Happens = EventEffect.Eclipse };
        var horse = new Card("E42", CardKind.Event, "Koń Trojański") { Happens = EventEffect.TrojanHorse };
        deck.All.AddRange([eclipse, horse]);
        Assert.Empty(game.SharedEvents);

        foreach (var card in new[] { eclipse, horse })
        {
            game.Turn.EventDue = Blue;
            Assert.True(game.ResolveEvent(card));
        }

        Assert.Equal([eclipse, horse], game.SharedEvents);
        Assert.Equal([eclipse, horse], game.Tabled.Select(line => line.Card!));
    }

    [Fact]
    public void The_emissaries_leave_a_wonder_for_whoever_draws_one_next()
    {
        var (game, deck) = Table();
        deck.Stack(Wonder("W1", "Arena"), Wonder("W2", "Ogrody"));

        Emissaries(game);

        Assert.Empty(game.InHand(Blue, deck.Hand(Blue)));
        Assert.Contains(game.Tabled, line => line.Text.Contains("Arena"));
        Assert.Contains("W1", game.Held(deck.Hand));

        Set(game, Blue, Resource.Ideas, 7);
        Assert.True(game.BuyAdvance(Advance.Engineering, new Dictionary<Resource, int> { [Resource.Ideas] = 2 }));
        Assert.Equal(ChoreKind.OpenWonder, game.Chore!.Kind);
        Pick(game, "Arena");

        Assert.Equal("W1", Assert.Single(game.InHand(Blue, deck.Hand(Blue))).Id);
        Assert.Null(game.Turn.OpenWonder);
        Assert.Null(game.Chore);
    }

    [Fact]
    public void The_one_on_the_table_may_be_left_for_one_from_the_deck()
    {
        var (game, deck) = Table();
        deck.Stack(Wonder("W1", "Arena"), Wonder("W2", "Ogrody"));
        Emissaries(game);
        Set(game, Blue, Resource.Ideas, 7);
        Assert.True(game.BuyAdvance(Advance.Engineering, new Dictionary<Resource, int> { [Resource.Ideas] = 2 }));

        Pick(game, "talii");

        Assert.Equal("W2", Assert.Single(game.InHand(Blue, deck.Hand(Blue))).Id);
        Assert.Equal("W1", game.Turn.OpenWonder!.Card);
        Assert.False(game.CanUndo);
    }

    [Fact]
    public void The_architect_brings_culture_and_does_without_the_advance_of_the_wonder()
    {
        var (game, deck) = Table();
        var gardens = new Card("W2", CardKind.Wonder, "Ogrody")
        {
            Raises = CoC.Game.Wonder.Gardens,
            Cost = new() { [Resource.Ore] = 2, [Resource.CultureToken] = 5 },
        };
        deck.Cards[Blue].Add(gardens);
        Assert.True(game.ToggleAdvance(Blue, Advance.Engineering));

        Assert.Equal(Advance.Irrigation, game.MissingForWonder(CoC.Game.Wonder.Gardens));
        Assert.Equal(7, game.WonderPrice(BlueCity, gardens).Total);

        Keep(game, deck, Architect);

        Assert.Null(game.MissingForWonder(CoC.Game.Wonder.Gardens));
        Assert.Equal(4, game.WonderPrice(BlueCity, gardens).Total);
        Assert.Equal(TurnRefusal.NotNow, game.CheckPlayCard(Architect));
        // it lies in front of Blue, so it is not what a card owed from the hand is taken from
        game.Turn.Discards.Add(CardKind.Action);
        Assert.True(game.LiesInFront(Blue, Architect.Id));
        Assert.False(game.Owes(CardKind.Action));
        game.Turn.Discards.Clear();
        game[BlueCity].Mood = Mood.Happy;
        Assert.True(game.ToggleCityElement(East, CityElement.Settlement, Blue));
        Assert.True(game.ToggleCityElement(RedCity with { Column = 5 }, CityElement.Settlement, Blue));
        Set(game, Blue, Resource.Ore, 2);
        Set(game, Blue, Resource.CultureToken, 2);

        Assert.True(game.BuildWonder(BlueCity, gardens,
            new Dictionary<Resource, int> { [Resource.Ore] = 2, [Resource.CultureToken] = 2 }));

        Assert.Null(game.Turn.Architect);
        Assert.Empty(game.InHand(Blue, deck.Hand(Blue)));
    }

    [Fact]
    public void The_diplomat_makes_whoever_attacks_pay_the_other()
    {
        var (game, deck) = Table();
        Keep(game, deck, Diplomat);
        Assert.Equal(ChoreKind.Pact, game.Chore!.Kind);
        Pick(game, Labels.Of(Red));
        Assert.Equal((Blue, Red), (game.Turn.Pact!.Player, game.Turn.Pact.With));

        Assert.True(game.ToggleAdvance(Blue, Advance.Tactics));
        Assert.True(game.AddUnit(East, Red, UnitType.Infantry));
        var group = new Dictionary<UnitType, int> { [UnitType.Infantry] = 1 };
        Set(game, Blue, Resource.CultureToken, 1);
        Assert.Equal(TurnRefusal.CannotAfford, game.CheckMove(BlueCity, East, group));
        Set(game, Blue, Resource.CultureToken, 3);
        Set(game, Red, Resource.CultureToken, 0);

        Assert.True(game.Move(BlueCity, East, group));

        Assert.Equal((1, 2), (game.Amount(Blue, Resource.CultureToken), game.Amount(Red, Resource.CultureToken)));
        Assert.Null(game.Turn.Pact);
        Assert.Empty(game.InHand(Blue, deck.Hand(Blue)));
    }

    [Fact]
    public void A_pact_with_an_IBO_is_paid_to_it()
    {
        var (game, deck) = Table(ibo: true);
        Keep(game, deck, Diplomat);
        Pick(game, Labels.Of(Red));
        Assert.True(game.ToggleAdvance(Blue, Advance.Tactics));
        Assert.True(game.AddUnit(East, Red, UnitType.Infantry));
        Set(game, Blue, Resource.CultureToken, 3);
        var theirs = game.Amount(Red, Resource.CultureToken);

        Assert.True(game.Move(BlueCity, East, new Dictionary<UnitType, int> { [UnitType.Infantry] = 1 }));

        Assert.Equal((1, theirs + 2), (game.Amount(Blue, Resource.CultureToken), game.Amount(Red, Resource.CultureToken)));
        Assert.Null(game.Turn.Pact);
    }

    [Fact]
    public void The_diplomat_can_be_sent_home_as_an_action()
    {
        var (game, deck) = Table();
        Keep(game, deck, Diplomat);
        Pick(game, Labels.Of(Red));

        Assert.True(game.PlayTabled(Diplomat));

        Assert.Null(game.Turn.Pact);
        Assert.Equal(1, game.Turn.Actions);
        Assert.Empty(game.InHand(Blue, deck.Hand(Blue)));
    }

    [Fact]
    public void The_oracle_deals_an_IBO_nothing()
    {
        var (game, deck) = Table(ibo: true);
        deck.Stack(
            new Card("O1", CardKind.Objective, "Pierwszy") { BottomName = "A" },
            new Card("O2", CardKind.Objective, "Drugi") { BottomName = "B" });
        deck.Cards[Blue].Add(Oracle);

        Assert.True(game.PlayTabled(Oracle));
        Pick(game, "Drugi");

        Assert.Null(game.Chore);
        Assert.Equal(["O2"], game.Turn.Foretold.Select(card => card.Card));
        Assert.Equal(["O2"], deck.Cards[Blue].Where(c => c.Kind == CardKind.Objective).Select(c => c.Id));
        Assert.Empty(deck.Cards[Red]);
    }

    [Fact]
    public void The_oracle_deals_the_objectives_everybody_draws_next()
    {
        var (game, deck) = Table();
        deck.Stack(
            new Card("O1", CardKind.Objective, "Pierwszy") { BottomName = "A" },
            new Card("O2", CardKind.Objective, "Drugi") { BottomName = "B" },
            new Card("O3", CardKind.Objective, "Trzeci") { BottomName = "C" },
            new Card("A1", CardKind.Action, "Akcja"));
        deck.Cards[Blue].Add(Oracle);

        Assert.True(game.PlayTabled(Oracle));

        Assert.Equal(ChoreKind.Foretell, game.Chore!.Kind);
        Assert.Equal(2, game.ChoreOptions().Count);
        Pick(game, "Drugi");
        Assert.Null(game.Chore);
        Assert.False(game.CanUndo);
        Assert.Empty(game.InHand(Blue, deck.Hand(Blue)));
        Assert.Empty(game.InHand(Red, deck.Hand(Red)));
        Assert.Equal(["O2"], deck.Cards[game.TurnOrder[0]].Where(c => c.Kind == CardKind.Objective).Select(c => c.Id));
        Assert.Equal(["O1", "O2"], game.Held(deck.Hand).Where(id => id.StartsWith('O')).Order());

        // the next draw of an objective takes the one that waits, not a new one
        Set(game, Blue, Resource.Ideas, 7);
        Assert.True(game.BuyAdvance(Advance.Writing, new Dictionary<Resource, int> { [Resource.Ideas] = 2 }));

        var blue = game.InHand(Blue, deck.Hand(Blue)).Where(c => c.Kind == CardKind.Objective).ToList();
        Assert.Single(blue);
        Assert.DoesNotContain(blue, c => c.Id == "O3");
        Assert.DoesNotContain(game.Turn.Foretold, card => card.For == Blue);
    }
}
