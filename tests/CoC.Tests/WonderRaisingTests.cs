using CoC.Game;
using Microsoft.Extensions.Logging.Abstractions;

namespace CoC.Tests;

public class WonderRaisingTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;
    private const PlayerColor Grey = PlayerColor.Barbarians;

    private static readonly HexCoord BlueCity = new(1, 2);
    private static readonly HexCoord East = new(2, 2);
    private static readonly HexCoord SecondCity = new(4, 2);
    private static readonly HexCoord RedCity = new(7, 2);
    private static readonly HexCoord Sea = new(0, 3);

    private static readonly Card Gardens = Card(Wonder.Gardens, ore: 2, wood: 5, food: 5);
    private static readonly Card Statue = Card(Wonder.Statue, ore: 5, wood: 4, food: 3);
    private static readonly Card Lighthouse = Card(Wonder.Lighthouse, ore: 4, wood: 5, food: 3);

    private static Card Card(Wonder wonder, int ore, int wood, int food) =>
        new($"W-{wonder}", CardKind.Wonder, wonder.ToString())
        {
            Raises = wonder,
            Cost = new()
            {
                [Resource.Ore] = ore, [Resource.Wood] = wood, [Resource.Food] = food, [Resource.CultureToken] = 5,
            },
        };

    // the hands as the test deals them; what is drawn is only noted
    private sealed class Hands : ICardSource
    {
        private readonly Dictionary<PlayerColor, List<Card>> _cards = [];

        public List<CardKind> Drawn { get; } = [];

        public void Give(PlayerColor color, params Card[] cards) => _cards[color] = [.. cards];

        public IReadOnlyList<Card> Hand(PlayerColor color) => _cards.GetValueOrDefault(color) ?? [];

        public Card? Draw(PlayerColor color, CardKind kind, IReadOnlyCollection<string> held)
        {
            Drawn.Add(kind);
            return new Card($"{kind}{Drawn.Count}", kind);
        }
    }

    // Blue to move, with a second settlement, so that the first city has room for a wonder
    private static (GameState Game, Hands Hands) Table(Civilization? civilization = null)
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        game.Paint(Sea, Terrain.Water);
        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        if (civilization is { } chosen)
        {
            Assert.True(game.SetCivilization(Blue, chosen));
        }

        Assert.True(game.AcceptMap());
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        Assert.True(game.ToggleCityElement(SecondCity, CityElement.Settlement, Blue));
        var hands = new Hands();
        game.Cards = hands;
        return (game, hands);
    }

    private static void Learn(GameState game, params Advance[] advances)
    {
        foreach (var advance in advances)
        {
            foreach (var needed in new[] { advance.Group().Top(), advance })
            {
                if (!game.HasAdvance(Blue, needed))
                {
                    Assert.True(game.ToggleAdvance(Blue, needed), $"{needed} was refused");
                }
            }
        }
    }

    // gold stands in for what the stock cannot hold
    private static void Stock(GameState game)
    {
        foreach (var resource in new[] { Resource.Ore, Resource.Wood, Resource.Gold, Resource.CultureToken })
        {
            var by = 7 - game.Amount(Blue, resource);
            if (by != 0)
            {
                Assert.True(game.ChangeAmount(Blue, resource, by));
            }
        }
    }

    private static Dictionary<Resource, int> Payment(GameState game, HexCoord city, Card card) =>
        game.WonderPrice(city, card).Suggest(r => game.Amount(Blue, r))!;

    [Fact]
    public void A_wonder_card_points_at_the_advances_still_lacked_for_it()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Lighthouse);

        var lacked = game.LackedForWonders(Blue, inHand: true);
        Assert.Equal([Wonder.Lighthouse], lacked[Advance.Cartography]);
        Assert.Equal([Wonder.Lighthouse], lacked[Advances.WonderBuilding]);
        Assert.Equal(2, lacked.Count);

        // what is researched is no longer pointed at
        Learn(game, Advance.Cartography);
        Assert.False(game.LackedForWonders(Blue, inHand: true).Contains(Advance.Cartography));

        // a hand that is not shown gives nothing away
        Assert.Empty(game.LackedForWonders(Blue, inHand: false));
        Assert.Empty(game.LackedForWonders(Red, inHand: true));
    }

    [Fact]
    public void A_happy_city_raises_the_wonder_of_a_card_in_hand_as_an_action()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Gardens);
        Learn(game, Advances.WonderBuilding, Wonder.Gardens.Requirement());
        Stock(game);
        var points = game.Points(Blue);

        Assert.Equal(TurnRefusal.None, game.CheckWonder(BlueCity, Gardens));
        Assert.True(game.BuildWonder(BlueCity, Gardens, Payment(game, BlueCity, Gardens)));

        Assert.Equal([new PlacedWonder(Wonder.Gardens, Blue)], game[BlueCity].Wonders);
        Assert.Equal(1, game.ActionsTaken);
        Assert.Equal(2, game.Amount(Blue, Resource.CultureToken));
        Assert.Equal(points + GameState.WonderValue, game.Points(Blue));
        Assert.Empty(game.WonderCards());
        Assert.Contains(game.Log, entry => entry.Text.Contains("Wznosi cud: Wielkie Ogrody"));
    }

    [Fact]
    public void Darius_raises_a_wonder_for_his_fee_and_no_action()
    {
        var (game, hands) = Table(Civilization.Persia);
        hands.Give(Blue, Gardens);
        Learn(game, Advances.WonderBuilding, Wonder.Gardens.Requirement());
        Lead(game, BlueCity, 1);
        Stock(game);
        var how = new Activation(Royal: true);

        Assert.Equal(TurnRefusal.None, game.CheckWonder(BlueCity, Gardens, how));
        Assert.True(game.BuildWonder(BlueCity, Gardens, Payment(game, BlueCity, Gardens), how));

        Assert.Equal(0, game.ActionsTaken);
        // five for the wonder and two for the king
        Assert.Equal(0, game.Amount(Blue, Resource.CultureToken));
    }

    [Theory]
    [InlineData(Civilization.Egypt, 0)]
    [InlineData(Civilization.Maya, 1)]
    public void The_leader_of_the_city_honours_a_wonder_as_any_building(Civilization civilization, int place)
    {
        var (game, hands) = Table(civilization);
        hands.Give(Blue, Gardens);
        Learn(game, Advances.WonderBuilding, Wonder.Gardens.Requirement());
        Lead(game, BlueCity, place);
        Stock(game);
        var ideas = game.Amount(Blue, Resource.Ideas);

        Assert.True(game.BuildWonder(BlueCity, Gardens, Payment(game, BlueCity, Gardens)));

        if (civilization == Civilization.Egypt)
        {
            Assert.Equal(ideas + 1, game.Amount(Blue, Resource.Ideas));
        }
        else
        {
            Assert.True(game.FreeInfluence is not null);
        }
    }

    [Fact]
    public void Gold_stands_in_for_resources_but_nothing_for_culture()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Gardens);
        Learn(game, Advances.WonderBuilding, Wonder.Gardens.Requirement());
        Stock(game);

        var price = game.WonderPrice(BlueCity, Gardens);

        Assert.Contains(Resource.Gold, price.Accepted);
        Assert.DoesNotContain(Resource.MoodToken, price.Accepted);
        Assert.True(game.ChangeAmount(Blue, Resource.CultureToken, -3));
        Assert.Equal(TurnRefusal.CannotAfford, game.CheckWonder(BlueCity, Gardens));
    }

    [Fact]
    public void A_wonder_asks_for_its_advances_a_happy_city_and_room()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Gardens, Lighthouse);
        Stock(game);
        Assert.Equal(TurnRefusal.NeedsAdvance, game.CheckWonder(BlueCity, Gardens));

        Learn(game, Advances.WonderBuilding, Wonder.Gardens.Requirement(), Wonder.Lighthouse.Requirement());
        Assert.Equal(TurnRefusal.LighthouseNeedsPort, game.CheckWonder(BlueCity, Lighthouse));
        Assert.True(game.SetMood(BlueCity, Mood.None));
        Assert.Equal(TurnRefusal.NotHappy, game.CheckWonder(BlueCity, Gardens));

        Assert.True(game.SetMood(BlueCity, Mood.Happy));
        Assert.True(game.ToggleCityElement(SecondCity, CityElement.Settlement, Blue));
        Assert.Equal(TurnRefusal.CityTooBig, game.CheckWonder(BlueCity, Gardens));
    }

    [Fact]
    public void A_wonder_that_stands_cannot_be_raised_again()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Gardens, Statue);
        Learn(game, Advances.WonderBuilding, Wonder.Gardens.Requirement(), Wonder.Statue.Requirement());
        Stock(game);
        Assert.True(game.ToggleWonder(BlueCity, Wonder.Gardens, Blue));
        Assert.True(game.ToggleCityElement(new(5, 2), CityElement.Settlement, Blue));
        Assert.True(game.SetMood(SecondCity, Mood.Happy));

        Assert.Equal(TurnRefusal.WonderBuilt, game.CheckWonder(SecondCity, Gardens));
    }

    [Fact]
    public void A_city_takes_a_second_wonder_as_long_as_it_may_grow()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Statue);
        Learn(game, Advances.WonderBuilding, Wonder.Gardens.Requirement(), Wonder.Statue.Requirement());
        Stock(game);
        Assert.True(game.ToggleWonder(BlueCity, Wonder.Gardens, Blue));
        var points = game.Points(Blue);
        // with two settlements the city is as big as it gets
        Assert.Equal(TurnRefusal.CityTooBig, game.CheckWonder(BlueCity, Statue));

        Assert.True(game.ToggleCityElement(new(5, 2), CityElement.Settlement, Blue));
        Assert.True(game.BuildWonder(BlueCity, Statue, Payment(game, BlueCity, Statue)));

        Assert.Equal([Wonder.Gardens, Wonder.Statue], game[BlueCity].Wonders.Select(w => w.Type));
        Assert.Equal(3, game[BlueCity].CitySize);
        // the second wonder, and the settlement added for it
        Assert.True(game.Points(Blue) >= points + GameState.WonderValue);
        var restored = GameSave.TryDeserialize(GameSave.Serialize(game))!;
        Assert.Equal(game[BlueCity].Wonders, restored[BlueCity].Wonders);
    }

    [Fact]
    public void A_wonder_card_taken_up_from_the_hand_asks_only_for_the_city()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Gardens);
        Learn(game, Advances.WonderBuilding, Wonder.Gardens.Requirement());
        Stock(game);
        var flow = new ActionFlow(game);

        flow.PlayCard(Gardens);
        flow.Click(BlueCity);

        Assert.Equal((TurnAction.ActivateCity, CityTask.Build, BlueCity), (flow.Action, flow.Task, flow.City));
        Assert.True(flow.BuildWonder());
        Assert.Equal(Wonder.Gardens, Assert.Single(game[BlueCity].Wonders).Type);
        Assert.Null(flow.WonderCard);
    }

    [Fact]
    public void Raising_the_great_statue_draws_an_objective_card()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Statue);
        Learn(game, Advances.WonderBuilding, Wonder.Statue.Requirement());
        Stock(game);

        Assert.True(game.BuildWonder(BlueCity, Statue, Payment(game, BlueCity, Statue)));

        Assert.Equal([CardKind.Objective], hands.Drawn);
    }

    [Fact]
    public void The_lighthouse_gives_no_ship_for_being_raised()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Lighthouse);
        Learn(game, Advances.WonderBuilding, Wonder.Lighthouse.Requirement(), Advance.Fishing);
        Stock(game);
        Assert.True(game.ToggleCityElement(new(5, 2), CityElement.Settlement, Blue));
        Assert.True(game.ToggleCityElement(BlueCity, CityElement.Port, Blue));

        Assert.True(game.BuildWonder(BlueCity, Lighthouse, Payment(game, BlueCity, Lighthouse)));

        Assert.Equal(0, game.Turn.Lighthouse);
    }

    [Fact]
    public void Engineering_brings_a_wonder_card()
    {
        var (game, hands) = Table();
        Learn(game, Advances.WonderBuilding.Group().Top());
        game.ChangeAmount(Blue, Resource.Food, 2 - game.Amount(Blue, Resource.Food));

        Assert.True(game.BuyAdvance(Advances.WonderBuilding,
            new Dictionary<Resource, int> { [Resource.Food] = 2 }));

        Assert.Equal([CardKind.Wonder], hands.Drawn);
    }

    [Fact]
    public void Nebuchadnezzar_raises_the_gardens_for_no_action_and_two_culture_less()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Gardens);
        Learn(game, Advances.WonderBuilding, Wonder.Gardens.Requirement());
        Stock(game);
        Assert.True(game.SetCivilization(Blue, Civilization.Babylonians));
        Assert.True(game.AddUnit(BlueCity, Blue, UnitType.Leader));
        game.Turn.Leaders[Blue] = [1];

        var payment = Payment(game, BlueCity, Gardens);
        Assert.Equal(3, payment[Resource.CultureToken]);
        Assert.True(game.BuildWonder(BlueCity, Gardens, payment));

        Assert.Equal(0, game.ActionsTaken);
    }

    [Fact]
    public void Xerxes_takes_two_off_wherever_the_payer_likes()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Gardens);
        Learn(game, Advances.WonderBuilding, Wonder.Gardens.Requirement());
        Stock(game);
        Assert.True(game.SetCivilization(Blue, Civilization.Persia));
        Assert.True(game.AddUnit(BlueCity, Blue, UnitType.Leader));
        game.Turn.Leaders[Blue] = [2];

        var price = game.WonderPrice(BlueCity, Gardens);
        Assert.Equal(15, price.Total);
        // out of the stock the discount covers the food there is none of, so that the gold stays
        var suggested = Payment(game, BlueCity, Gardens);
        Assert.Equal((1, 5, 15), (suggested[Resource.Gold], suggested[Resource.CultureToken], suggested.Values.Sum()));
        Assert.True(price.IsPaidBy(new Dictionary<Resource, int>
        {
            [Resource.Ore] = 2, [Resource.Wood] = 5, [Resource.Gold] = 5, [Resource.CultureToken] = 3,
        }));
        var offResources = new Dictionary<Resource, int>
        {
            [Resource.Ore] = 2, [Resource.Wood] = 5, [Resource.Gold] = 3, [Resource.CultureToken] = 5,
        };
        Assert.True(price.IsPaidBy(offResources));
        Assert.False(price.IsPaidBy(new Dictionary<Resource, int>(offResources) { [Resource.Gold] = 2 }));
        Assert.False(price.IsPaidBy(new Dictionary<Resource, int>(offResources) { [Resource.Gold] = 4 }));
        Assert.False(price.IsPaidBy(new Dictionary<Resource, int>(offResources) { [Resource.CultureToken] = 6 }));

        Assert.True(game.BuildWonder(BlueCity, Gardens, offResources));
        Assert.Equal(2, game.Amount(Blue, Resource.CultureToken));
    }

    [Fact]
    public void What_is_left_out_of_a_price_saves_the_gold_and_covers_what_is_missing()
    {
        var price = (Price.Resources(ore: 3) + Price.Of(2, Resource.CultureToken)).Less(2);

        Assert.Equal(3, price.Total);
        var payment = price.Suggest(r => r switch { Resource.Ore => 3, Resource.Gold => 5, _ => 0 })!;
        Assert.Equal([KeyValuePair.Create(Resource.Ore, 3)], payment);
        Assert.Null(price.Suggest(r => r == Resource.Ore ? 2 : 0));
    }

    [Fact]
    public void The_great_wall_beats_barbarians_at_a_city_without_a_throw()
    {
        var (game, _) = Table();
        Learn(game, Advances.WonderBuilding, Wonder.Wall.Requirement());
        Assert.True(game.ToggleWonder(BlueCity, Wonder.Wall, Blue));
        game.Turn.EventDue = Blue;
        Assert.True(game.AddUnit(East, Grey, UnitType.Infantry));
        game.Turn.EventDue = Blue;
        var gold = game.Amount(Blue, Resource.Gold);

        Assert.True(game.BarbariansMove());
        Assert.True(game.March(East, BlueCity));

        Assert.Null(game.Battle);
        Assert.Equal(gold + 1, game.Amount(Blue, Resource.Gold));
        Assert.Equal(Blue, game[BlueCity].CityElements[CityElement.Settlement]);
        Assert.False(game[BlueCity].Units.ContainsKey((Grey, UnitType.Infantry)));
    }

    [Fact]
    public void The_wonder_deck_has_all_eight_with_their_prices()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "CoC.Web", "Decks");
        using var store = new CardStore(folder, Path.GetTempPath(), NullLogger<CardStore>.Instance);
        var cards = store.Deck.Where(c => c.Kind == CardKind.Wonder).ToList();

        Assert.Equal(Enum.GetValues<Wonder>().Order(), cards.Select(c => c.Raises!.Value).Order());
        Assert.All(cards, card => Assert.Equal(5, card.Cost![Resource.CultureToken]));
        Assert.All(cards, card => Assert.NotNull(card.Top));
    }
}
