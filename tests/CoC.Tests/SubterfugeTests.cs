using CoC.Game;

namespace CoC.Tests;

// the subterfuge of a Japanese IBO throws a die for the action card a player plays near its cities
public class SubterfugeTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;

    private static readonly HexCoord BlueCity = new(1, 2);
    private static readonly HexCoord East = new(2, 2);
    private static readonly HexCoord RedCity = new(3, 2);
    private static readonly HexCoord Village = new(1, 4);

    private sealed class Die(int face) : Random
    {
        public override int Next(int minValue, int maxValue) => face;
    }

    private static Card Of(CardEffect effect, bool asAction = false, int culture = 0) =>
        new($"A-{effect}", CardKind.Action, "Karta")
        {
            Effect = effect,
            AsAction = asAction,
            Cost = culture == 0 ? null : new() { [Resource.CultureToken] = culture },
        };

    private static Dictionary<Resource, int> Paying(Resource resource, int amount) => new() { [resource] = amount };

    // Blue is a player, two fields from the city of the Japanese IBO; the die shows what it is asked to
    private static GameState Table(int face)
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        Assert.True(game.SetCivilization(Blue, Civilization.Rome));
        Assert.True(game.SetCivilization(Red, Civilization.Japan));
        Assert.True(game.SetIbo(Red, true));
        Assert.True(game.AcceptMap());
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        Assert.True(game.ToggleAdvance(Red, Advance.Tactics));
        Assert.True(game.IboHas(Red, CivPower.Subterfuge));
        game.ChangeAmount(Blue, Resource.Food, 2 - game.Amount(Blue, Resource.Food));
        game.ChangeAmount(Blue, Resource.CultureToken, 3 - game.Amount(Blue, Resource.CultureToken));
        game.IboDice = new Die(face);
        Assert.Equal(Blue, game.CurrentPlayer);
        return game;
    }

    private static void AssertKept(GameState game, Card card)
    {
        Assert.Equal([card], game.InHand(Blue, [card]));
        Assert.Contains(game.Log, line => line.Text.Contains("anulowana przez Fortel IBO"));
        Assert.False(game.CanUndo);
    }

    [Fact]
    public void A_cancelled_harvest_leaves_the_collecting_to_be_done_without_it()
    {
        var game = Table(6);
        var card = Of(CardEffect.BigHarvest);
        List<Harvest> picks = [new(BlueCity, Resource.Food)];
        game.ChangeAmount(Blue, Resource.Food, -2);

        Assert.True(game.Collect(BlueCity, picks, card: card));

        AssertKept(game, card);
        Assert.Equal((0, 0, 0), (game.Amount(Blue, Resource.Food), game.ActionsTaken, game.TimesActivated(BlueCity)));
        // the die is not to be thrown again and again: the card waits for the next turn, whatever is done meanwhile
        Assert.Equal(TurnRefusal.CardFoiled, game.CheckCollect(BlueCity, picks, card: card));
        Assert.True(game.Collect(BlueCity, picks));
        Assert.Equal(1, game.ActionsTaken);
        Assert.Equal(TurnRefusal.CardFoiled, game.CheckPlayCard(card));
        Assert.True(game.EndTurn());
        for (var i = 0; i < 100 && game.CurrentPlayer != Blue; i++)
        {
            Assert.True(game.TakeIboStep());
        }

        Assert.NotEqual(TurnRefusal.CardFoiled, game.CheckPlayCard(card));
    }

    [Fact]
    public void A_cancelled_card_stays_barred_in_a_saved_game()
    {
        var game = Table(6);
        var card = Of(CardEffect.Militia);
        Assert.True(game.PlayMilitia(card, BlueCity));

        var loaded = GameSave.TryDeserialize(GameSave.Serialize(game))!;

        Assert.Equal(TurnRefusal.CardFoiled, loaded.CheckPlayCard(card));
    }

    [Fact]
    public void A_harvest_the_die_lets_be_is_played_and_cannot_be_taken_back()
    {
        var game = Table(3);
        var card = Of(CardEffect.BigHarvest);
        game.ChangeAmount(Blue, Resource.Food, -2);

        Assert.True(game.Collect(BlueCity, [new(BlueCity, Resource.Food)], card: card));

        Assert.Empty(game.InHand(Blue, [card]));
        Assert.Equal(1, game.Amount(Blue, Resource.Food));
        Assert.False(game.CanUndo);
    }

    [Fact]
    public void A_cancelled_development_leaves_the_building_to_be_paid_for()
    {
        var game = Table(5);
        var card = Of(CardEffect.CityDevelopment, asAction: true, culture: 1);
        Assert.True(game.ToggleAdvance(Blue, Advance.Tactics));
        // a city grows no larger than the number of cities
        Assert.True(game.ToggleCityElement(new HexCoord(1, 0), CityElement.Settlement, Blue));
        var culture = game.Amount(Blue, Resource.CultureToken);

        Assert.True(game.Build(BlueCity, CityElement.Fortress, Paying(Resource.CultureToken, 1), card: card));

        AssertKept(game, card);
        Assert.False(game[BlueCity].CityElements.ContainsKey(CityElement.Fortress));
        Assert.Equal((culture, 0), (game.Amount(Blue, Resource.CultureToken), game.ActionsTaken));
    }

    [Fact]
    public void A_cancelled_synergy_leaves_the_advance_to_be_had_without_it()
    {
        var game = Table(6);
        var card = Of(CardEffect.IdeaSynergy, asAction: true);

        Assert.True(game.BuyAdvance(Advance.Storage, Paying(Resource.Food, 2), card: card));

        AssertKept(game, card);
        Assert.False(game.HasAdvance(Blue, Advance.Storage));
        Assert.Equal((2, 0), (game.Amount(Blue, Resource.Food), game.ActionsTaken));
        Assert.True(game.BuyAdvance(Advance.Storage, Paying(Resource.Food, 2)));
    }

    [Fact]
    public void A_cancelled_card_that_is_the_advance_itself_takes_its_action_with_it()
    {
        var game = Table(6);
        var card = Of(CardEffect.GreatScientist, asAction: true, culture: 1);
        var advance = Enum.GetValues<Advance>().First(a =>
            a.Group() == AdvanceGroup.Science && !game.HasAdvance(Blue, a)
            && game.CheckBuyAdvance(a, card: card) == TurnRefusal.None);

        Assert.True(game.BuyAdvance(advance, Paying(Resource.CultureToken, 1), card: card));

        AssertKept(game, card);
        Assert.False(game.HasAdvance(Blue, advance));
        Assert.Equal((2, 1), (game.Amount(Blue, Resource.CultureToken), game.ActionsTaken));
    }

    [Fact]
    public void A_cancelled_cultural_delight_leaves_the_village_alone()
    {
        var game = Table(6);
        var card = Of(CardEffect.CulturalDelight);
        var cards = new OneHand(card);
        game.Cards = cards;
        Assert.True(game.ToggleCityElement(Village, CityElement.Settlement, PlayerColor.Barbarians));
        Assert.True(game.AddUnit(Village, PlayerColor.Barbarians, UnitType.Infantry));

        Assert.True(game.AttemptInfluence(BlueCity, Village, CityElement.Settlement, new Die(6)));

        AssertKept(game, card);
        Assert.Equal(PlayerColor.Barbarians, game[Village].CityOwner);
        Assert.Equal(3, game.Amount(Blue, Resource.CultureToken));
        Assert.Empty(game.InfluenceableBuildings(Village));
    }

    [Fact]
    public void A_free_card_cancelled_on_its_button_is_not_to_be_tried_again_at_once()
    {
        var game = Table(6);
        var card = Of(CardEffect.Militia);

        Assert.True(game.PlayMilitia(card, BlueCity));

        AssertKept(game, card);
        Assert.Equal(0, game.ActionsTaken);
        Assert.Equal(TurnRefusal.CardFoiled, game.CheckPlayCard(card));
        game.ChangeAmount(Blue, Resource.Food, -2);
        Assert.True(game.Collect(BlueCity, [new(East, Resource.Food)]));
        Assert.Equal(TurnRefusal.CardFoiled, game.CheckPlayCard(card));
    }

    // Blue's hand is the one card
    private sealed class OneHand(Card card) : ICardSource
    {
        private bool _gone;

        public IReadOnlyList<Card> Hand(PlayerColor color) => color == Blue && !_gone ? [card] : [];

        public bool Discard(PlayerColor color, string id)
        {
            _gone = true;
            return true;
        }

        public Card? Draw(PlayerColor color, CardKind kind, IReadOnlyCollection<string> held) => null;
    }
}
