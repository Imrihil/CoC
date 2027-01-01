using CoC.Game;

namespace CoC.Tests;

public class TradeTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;
    private const PlayerColor Grey = PlayerColor.Barbarians;

    private static readonly HexCoord BlueCity = new(1, 2);
    private static readonly HexCoord RedCity = new(7, 2);
    private static readonly HexCoord Trader = new(3, 2);
    private static readonly HexCoord Partner = new(4, 2);
    private static readonly HexCoord Sea = new(0, 3);
    private static readonly HexCoord NextSea = new(0, 4);

    // Blue has trade routes and room for food, and a settler two fields from nothing but Red's new city
    private static GameState Table(bool ibo = false)
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        game.Paint(Sea, Terrain.Water);
        game.Paint(NextSea, Terrain.Water);
        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        Assert.True(!ibo || game.SetIbo(Red, true));
        Assert.True(game.AcceptMap());
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        Learn(game, Blue, Advance.Storage, Advance.Bartering, Advance.TradeRoutes);
        Assert.True(game.ToggleCityElement(Partner, CityElement.Settlement, Red));
        Assert.True(game.AddUnit(Trader, Blue, UnitType.Settler));
        return game;
    }

    private static void Round(GameState game)
    {
        Assert.True(game.EndTurn());
        Assert.True(game.EndTurn());
    }

    [Fact]
    public void A_settler_in_reach_of_an_enemy_city_brings_food_when_the_turn_begins()
    {
        var game = Table();
        var food = game.Amount(Blue, Resource.Food);

        Round(game);

        Assert.Equal(food + 1, game.Amount(Blue, Resource.Food));
        Assert.Null(game.TradeOffer);
        Assert.Contains(game.Log, e => e.Text == "Szlaki Handlowe: 1");
    }

    [Fact]
    public void A_city_takes_one_route_and_an_angry_one_none()
    {
        var game = Table();
        Assert.True(game.AddUnit(Trader, Blue, UnitType.Settler));
        Assert.Equal(1, game.Routes(Blue).All);

        Assert.True(game.SetMood(Partner, Mood.Angry));

        Assert.Equal(0, game.Routes(Blue).All);
    }

    [Fact]
    public void A_market_is_paid_only_when_its_route_is_chosen()
    {
        var game = Table();
        Learn(game, Red, Advance.Bartering);
        Assert.True(game.ToggleCityElement(Partner, CityElement.Market, Red));
        var food = game.Amount(Blue, Resource.Food);
        Round(game);
        Assert.Equal((1, 0), (game.TradeOffer!.All, game.TradeOffer.Free));
        Assert.Equal(food, game.Amount(Blue, Resource.Food));

        Assert.True(game.TakeTrade(game.SuggestTrade()));

        Assert.Equal((food + 1, 1), (game.Amount(Blue, Resource.Food), game.Amount(Red, Resource.Gold)));
        Assert.Null(game.TradeOffer);
    }

    [Fact]
    public void A_market_of_an_IBO_is_not_asked_about_as_an_IBO_keeps_no_gold()
    {
        var game = Table(ibo: true);
        Assert.True(game.ToggleCityElement(Partner, CityElement.Market, Red));
        var food = game.Amount(Blue, Resource.Food);
        var culture = game.Amount(Red, Resource.CultureToken);
        Assert.Equal((1, 1), (game.Routes(Blue).All, game.Routes(Blue).Free));
        Assert.Empty(game.TradeMarkets);
        Assert.Empty(game.TradePartners);

        Assert.True(game.EndTurn());
        game.IboDice = new Random(1);
        for (var step = 0; game.IsIboTurn && step < 50; step++)
        {
            Assert.True(game.TakeIboStep(), game.IboWaits);
        }

        Assert.False(game.IsIboTurn);
        Assert.Null(game.TradeOffer);
        Assert.Equal(food + 1, game.Amount(Blue, Resource.Food));
        Assert.Equal((0, culture), (game.Amount(Red, Resource.Gold), game.Amount(Red, Resource.CultureToken)));
    }

    [Fact]
    public void A_route_not_chosen_by_the_end_of_the_turn_pays_nobody()
    {
        var game = Table();
        Learn(game, Red, Advance.Bartering);
        Assert.True(game.ToggleCityElement(Partner, CityElement.Market, Red));
        Round(game);
        var food = game.Amount(Blue, Resource.Food);

        Assert.True(game.EndTurn());

        Assert.Equal((food, 0), (game.Amount(Blue, Resource.Food), game.Amount(Red, Resource.Gold)));
        Assert.Null(game.TradeOffer);
    }

    // the great library stands in Blue's city, with what it takes to raise it
    private static void Library(GameState game)
    {
        foreach (var advance in new[] { Advances.WonderBuilding, Wonder.Library.Requirement() })
        {
            foreach (var needed in new[] { advance.Group().Top(), advance })
            {
                if (!game.HasAdvance(Blue, needed))
                {
                    Assert.True(game.ToggleAdvance(Blue, needed), $"{needed} was refused");
                }
            }
        }

        // a second city, so that the first one may grow by a wonder
        Assert.True(game.ToggleCityElement(new(0, 1), CityElement.Settlement, Blue));
        Assert.True(game.ToggleWonder(BlueCity, Wonder.Library, Blue));
    }

    [Fact]
    public void The_great_library_can_lend_the_currency_before_the_routes_are_settled()
    {
        var game = Table();
        Library(game);

        // food is all the routes could bring, yet they wait: the currency may still be borrowed
        Round(game);
        Assert.True(game.TradePending);
        Assert.Contains(Advance.Currency, game.LibraryChoices());

        var flow = new ActionFlow(game);
        flow.ToggleBorrowing();
        Assert.True(flow.Borrowing);
        Assert.True(flow.Borrow(Advance.Currency));
        Assert.False(flow.Borrowing);

        Assert.Equal(1, flow.Trading.Of(Resource.Gold));
        Assert.True(flow.TakeTrade());
        Assert.Equal(1, game.Amount(Blue, Resource.Gold));
    }

    [Fact]
    public void The_great_library_can_lend_the_storage_for_food_the_routes_would_lose()
    {
        var game = Table();
        Assert.True(game.ToggleAdvance(Blue, Advance.Storage));
        Library(game);
        // as much food as fits without the storage
        TestTable.Set(game, Blue, Resource.Food, 2);

        Round(game);

        Assert.True(game.TradePending);
        Assert.True(game.Borrow(Advance.Storage));
        Assert.True(game.TakeTrade(game.SuggestTrade()));
        Assert.Equal(3, game.Amount(Blue, Resource.Food));
    }

    [Fact]
    public void With_a_currency_a_route_pays_in_gold_or_food()
    {
        var game = Table();
        Learn(game, Blue, Advance.Currency);
        var food = game.Amount(Blue, Resource.Food);

        Round(game);

        var suggested = game.SuggestTrade();
        Assert.Equal((1, 0), (suggested.Of(Resource.Gold), suggested.Of(Resource.Food)));
        Assert.Equal(TurnRefusal.TradePending, game.CheckBuyAdvance(Advance.Mining));
        var other = suggested with { Goods = new Dictionary<Resource, int> { [Resource.Food] = 1 } };
        Assert.Equal([new TradeRoute(Trader, Partner)], game.TradeRoutesOf(other));
        Assert.True(game.TakeTrade(other));
        Assert.Equal((food + 1, 0), (game.Amount(Blue, Resource.Food), game.Amount(Blue, Resource.Gold)));
    }

    [Fact]
    public void Food_is_still_a_good_of_the_routes_when_there_is_no_room_for_it()
    {
        var game = Table();
        Learn(game, Blue, Advance.Currency);
        Round(game);
        Assert.True(game.ChangeAmount(Blue, Resource.Food, game.Limit(Blue, Resource.Food)!.Value - game.Amount(Blue, Resource.Food)));

        Assert.True(game.TradeBrings(Resource.Food));
        Assert.Equal(0, game.TradeMost(Resource.Food));
        Assert.False(game.TradeBrings(Resource.MoodToken));
    }

    [Fact]
    public void Each_market_reached_takes_at_most_one_gold_and_only_as_many_are_paid_as_needed()
    {
        var game = Table();
        Learn(game, Red, Advance.Bartering);
        Assert.True(game.ToggleCityElement(Partner, CityElement.Market, Red));
        var second = new HexCoord(3, 3);
        Assert.True(game.ToggleCityElement(second, CityElement.Settlement, Red));
        Assert.True(game.ToggleCityElement(second, CityElement.Market, Red));
        Assert.True(game.AddUnit(Trader, Blue, UnitType.Settler));
        Learn(game, Blue, Advance.Currency);

        Round(game);

        var both = game.SuggestTrade();
        Assert.Equal(2, both.Routes);
        Assert.Equal([Red], both.Paid);
        Assert.Equal((1, 1), (game.TradeToll(1), game.TradeToll(2)));
        Assert.Equal(TradeProblem.Unpaid, game.CheckTrade(both with { Paid = [] }));
        Assert.True(game.TakeTrade(both));
        Assert.Equal((2, 1), (game.Amount(Blue, Resource.Gold), game.Amount(Red, Resource.Gold)));
    }

    [Fact]
    public void With_no_room_for_food_a_currency_route_pays_gold_at_once()
    {
        var game = Table();
        Learn(game, Blue, Advance.Currency);
        Set(game, Blue, Resource.Food, game.Limit(Blue, Resource.Food)!.Value);

        Round(game);

        Assert.Empty(game.Gifts);
        Assert.Equal(1, game.Amount(Blue, Resource.Gold));
    }

    [Fact]
    public void Pirates_keep_ships_from_trading_and_cities_from_collecting_at_sea()
    {
        var game = Table();
        Learn(game, Blue, Advance.Fishing);
        // only the settler by Red's new city and a ship are to trade here
        Assert.True(game.RemoveUnit(BlueCity, Blue, UnitType.Settler));
        Assert.True(game.ToggleCityElement(new HexCoord(2, 4), CityElement.Settlement, Red));
        Assert.True(game.AddUnit(Sea, Blue, UnitType.Ship));
        Assert.NotEmpty(game.Yields(BlueCity, Sea));
        Assert.Equal(2, game.Routes(Blue).All);

        Assert.True(game.AddUnit(NextSea, Grey, UnitType.Ship));

        Assert.Empty(game.Yields(BlueCity, Sea));
        Assert.Equal(1, game.Routes(Blue).All);
    }
}
