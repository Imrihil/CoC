using CoC.Game;

namespace CoC.Tests;

// the exchange between players, a free action of the one whose turn it is
public class BarterTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;

    private static GameState Table()
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(new HexCoord(1, 1), Blue));
        Assert.True(game.ToggleStartField(new HexCoord(6, 2), Red));
        Assert.True(TestTable.AcceptWithInfantry(game));
        game.Turn.Current = Blue;
        return game;
    }

    private static void Have(GameState game, PlayerColor color, Resource resource, int amount) =>
        Assert.True(game.ChangeAmount(color, resource, amount - game.Amount(color, resource)) || amount == game.Amount(color, resource));

    private static BarterOffer FoodForWood(int food, int wood) => new(Red)
    {
        Give = { [Resource.Food] = food },
        Ask = { [Resource.Wood] = wood },
    };

    [Fact]
    public void What_both_agree_on_changes_hands_at_once()
    {
        var game = Table();
        Have(game, Blue, Resource.Food, 2);
        Have(game, Red, Resource.Wood, 3);
        Have(game, Red, Resource.Food, 0);
        Have(game, Blue, Resource.Wood, 0);

        Assert.True(game.OfferBarter(FoodForWood(2, 1)));
        Assert.Equal(Red, game.AwaitedFor(PendingKind.Barter));
        Assert.True(game.AcceptBarter([]));

        Assert.Equal((0, 1), (game.Amount(Blue, Resource.Food), game.Amount(Blue, Resource.Wood)));
        Assert.Equal((2, 2), (game.Amount(Red, Resource.Food), game.Amount(Red, Resource.Wood)));
        Assert.Null(game.Barter);
        // the other has agreed: there is no way back
        Assert.False(game.CanUndo);
        Assert.Equal(0, game.ActionsTaken);
    }

    [Fact]
    public void An_offer_holds_the_turn_until_it_is_answered_or_taken_back()
    {
        var game = Table();
        Have(game, Blue, Resource.Food, 2);
        Have(game, Red, Resource.Food, 0);

        Assert.True(game.OfferBarter(new(Red) { Give = { [Resource.Food] = 1 } }));
        Assert.Equal(TurnRefusal.OfferPending, game.CheckBarter());
        Assert.False(game.HasTimeFor(TurnAction.Move));
        Assert.False(game.HasTimeFor(TurnAction.Advance));
        Assert.False(game.EndTurn());

        var lines = game.Log.Count;
        Assert.True(game.CancelBarter());
        Assert.Null(game.Barter);
        Assert.Equal(2, game.Amount(Blue, Resource.Food));
        Assert.Equal(lines, game.Log.Count);
        Assert.False(game.CancelBarter());

        // with nothing to take back, as where the steps were lost, it is taken off the table all the same
        Assert.True(game.OfferBarter(new(Red) { Give = { [Resource.Food] = 1 } }));
        var read = GameSave.TryDeserialize(GameSave.Serialize(game))!;
        Assert.False(read.CanUndo);
        Assert.True(read.CancelBarter());
        Assert.Null(read.Barter);
    }

    [Fact]
    public void Nobody_gives_what_they_lack_nor_takes_what_does_not_fit()
    {
        var game = Table();
        Have(game, Blue, Resource.Food, 1);
        Have(game, Red, Resource.Food, 2);
        Have(game, Red, Resource.Wood, 1);

        Assert.Equal(BarterProblem.Nothing, game.CheckOffer(new(Red)));
        Assert.Equal(BarterProblem.Short, game.CheckOffer(FoodForWood(2, 0)));
        Assert.Equal(BarterProblem.Short, game.CheckOffer(FoodForWood(0, 2)));
        // two is all the food Red can keep without the storage
        Assert.Equal(BarterProblem.NoRoom, game.CheckOffer(FoodForWood(1, 0)));
        Assert.False(game.CanGiveMore(new(Red), Resource.Food));
        Assert.Equal(BarterProblem.NotNow, game.CheckOffer(new(Blue) { Give = { [Resource.Food] = 1 } }));
    }

    [Fact]
    public void Cards_asked_for_by_kind_are_picked_by_their_holder()
    {
        var game = Table();
        var hands = new Hands();
        game.Cards = hands;
        Card mine = new("a1", CardKind.Action), goal = new("o1", CardKind.Objective), theirs = new("a2", CardKind.Action);
        hands.Held[Blue].Add(mine);
        hands.Held[Red].AddRange([goal, theirs]);

        BarterOffer offer = new(Red) { GiveCards = { mine.Id }, AskCards = { [CardKind.Objective] = 1 } };
        Assert.Equal(BarterProblem.NoCard,
            game.CheckOffer(new(Red) { AskCards = { [CardKind.Wonder] = 1 } }));
        Assert.True(game.OfferBarter(offer));

        Assert.Equal(BarterProblem.Pick, game.CheckAccept([]));
        Assert.Equal(BarterProblem.Pick, game.CheckAccept([theirs.Id]));
        Assert.False(game.AcceptBarter([mine.Id]));
        Assert.True(game.AcceptBarter([goal.Id]));

        Assert.Equal([goal], hands.Held[Blue]);
        Assert.Equal([theirs, mine], hands.Held[Red]);
    }

    [Fact]
    public void The_cards_offered_face_down_are_told_apart_by_their_backs()
    {
        var game = Table();
        var hands = new Hands();
        game.Cards = hands;
        Card action = new("a1", CardKind.Action), goal = new("o1", CardKind.Objective), kept = new("o2", CardKind.Objective);
        hands.Held[Blue].AddRange([goal, action, kept]);

        Assert.True(game.OfferBarter(new(Red) { GiveCards = { goal.Id, action.Id } }));

        Assert.Equal([(CardKind.Action, 1), (CardKind.Objective, 1)], game.CardsOffered(game.Barter!));
    }

    [Fact]
    public void The_offer_is_kept_with_the_game()
    {
        var game = Table();
        Have(game, Blue, Resource.Food, 2);
        Have(game, Red, Resource.Food, 0);
        Assert.True(game.OfferBarter(new(Red) { Give = { [Resource.Food] = 1 }, AskCards = { } }));

        var read = GameSave.TryDeserialize(GameSave.Serialize(game));

        Assert.NotNull(read?.Barter);
        Assert.Equal(1, read!.Barter!.Given(Resource.Food));
        Assert.Equal(Red, read.Barter.Partner);
    }

    // hands the test deals, which cards move between as they would with the files
    private sealed class Hands : ICardSource
    {
        public Dictionary<PlayerColor, List<Card>> Held { get; } = new() { [Blue] = [], [Red] = [] };

        public IReadOnlyList<Card> Hand(PlayerColor color) => Held.GetValueOrDefault(color) ?? [];

        public Card? Draw(PlayerColor color, CardKind kind, IReadOnlyCollection<string> held) => null;

        public bool Pass(PlayerColor from, PlayerColor to, string id)
        {
            var card = Held[from].First(c => c.Id == id);
            Held[from].Remove(card);
            Held[to].Add(card);
            return true;
        }
    }
}
