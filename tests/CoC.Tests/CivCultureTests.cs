using CoC.Game;

namespace CoC.Tests;

public class CivCultureTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;

    private static readonly HexCoord BlueCity = new(1, 2);
    private static readonly HexCoord East = new(2, 2);
    private static readonly HexCoord RedCity = new(3, 2);
    private static readonly HexCoord FarRedCity = new(7, 2);

    // a die that always shows the same
    private sealed class Die(int face) : Random
    {
        public override int Next(int minValue, int maxValue) => face;
    }

    // blue has the civilization, both two cities, so that a city can be of size two, and everything else is an open
    // plain but for a lake north of blue's city
    private static GameState Table(Civilization civilization, HexCoord? red = null)
    {
        var game = new GameState(10, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, hex.Coord == new HexCoord(1, 1) ? Terrain.Water : Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(red ?? RedCity, Red));
        Assert.True(game.SetCivilization(Blue, civilization));
        Assert.True(game.AcceptMap());
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        Raise(game, new HexCoord(0, 4), CityElement.Settlement, Blue);
        Raise(game, new HexCoord(9, 4), CityElement.Settlement, Red);
        return game;
    }

    private static void Set(GameState game, Resource resource, int amount, PlayerColor color = Blue)
    {
        var by = amount - game.Amount(color, resource);
        if (by != 0)
        {
            Assert.True(game.ChangeAmount(color, resource, by));
        }
    }

    private static void Raise(GameState game, HexCoord city, CityElement element, PlayerColor color)
    {
        if (element == CityElement.Temple && !game.HasAdvance(color, Advance.Myths))
        {
            Assert.True(game.ToggleAdvance(color, Advance.Myths));
        }

        Assert.True(game.ToggleCityElement(city, element, color), $"{element} was refused");
    }

    [Fact]
    public void Cleopatra_reaches_one_field_farther()
    {
        var game = Table(Civilization.Egypt);
        Assert.Equal(1, game.ReachCost(BlueCity, RedCity));

        Lead(game, BlueCity, 1);

        Assert.Equal(0, game.ReachCost(BlueCity, RedCity));
    }

    [Fact]
    public void Indian_settlers_preach_to_a_city_of_others()
    {
        var game = Table(Civilization.India);
        Learn(game, Advance.Myths, Advance.StateReligion);
        Set(game, Resource.CultureToken, 0);
        Raise(game, RedCity, CityElement.Temple, Red);
        Assert.False(game.IsInfluenceSource(East));

        Assert.True(game.AddUnit(East, Blue, UnitType.Settler));

        Assert.Equal(2, game.ReachOf(East, RedCity));
        Assert.True(game.AttemptInfluence(East, RedCity, CityElement.Temple, new Die(6)));
        Assert.Equal(Blue, game[RedCity].CityElements[CityElement.Temple]);
    }

    [Fact]
    public void Druids_leave_a_token_worth_a_point_under_barbarians()
    {
        var game = Table(Civilization.Celts, FarRedCity);
        Learn(game, Advance.Myths, Advance.Priesthood);
        Raise(game, RedCity, CityElement.Settlement, PlayerColor.Barbarians);
        Set(game, Resource.CultureToken, 1);
        var points = game.Points(Blue);

        Assert.True(game.AttemptInfluence(BlueCity, RedCity, CityElement.Settlement, new Die(6)));

        Assert.Equal(PlayerColor.Barbarians, game[RedCity].CityElements[CityElement.Settlement]);
        Assert.Equal(points + 1, game.Points(Blue));
        Assert.Empty(game.InfluenceableBuildings(RedCity));
    }

    [Fact]
    public void Ports_of_the_independent_cities_are_worth_more_and_cannot_be_influenced()
    {
        var game = Table(Civilization.Phoenicians);
        Learn(game, Advance.Fishing);
        var points = game.Points(Blue);
        Raise(game, BlueCity, CityElement.Port, Blue);

        Assert.Equal(points + 1.5m, game.Points(Blue));
    }

    [Fact]
    public void Sulla_keeps_foreign_culture_out_of_his_city()
    {
        var game = Table(Civilization.Rome, FarRedCity);
        Lead(game, BlueCity, 2);
        Raise(game, BlueCity, CityElement.Temple, Blue);
        Assert.True(game.EndTurn());

        Assert.Equal(TurnRefusal.Guarded, game.CheckInfluence(FarRedCity, BlueCity, CityElement.Temple));
    }

    [Fact]
    public void Darius_is_pleased_by_influence_from_his_city()
    {
        var game = Table(Civilization.Persia);
        Lead(game, BlueCity, 1);
        Raise(game, RedCity, CityElement.Temple, Red);
        Set(game, Resource.CultureToken, 1);
        Set(game, Resource.MoodToken, 0);
        Assert.Equal(Resource.MoodToken, Assert.Single(game.InfluenceBonuses(BlueCity)).Resource);

        Assert.True(game.AttemptInfluence(BlueCity, RedCity, CityElement.Temple, new Die(6)));

        Assert.Equal(1, game.Amount(Blue, Resource.MoodToken));
    }

    [Fact]
    public void Ashoka_throws_again_for_a_temple()
    {
        var game = Table(Civilization.India);
        Lead(game, BlueCity, 1);
        Raise(game, RedCity, CityElement.Temple, Red);
        Set(game, Resource.CultureToken, 1);

        Assert.True(game.AttemptInfluence(BlueCity, RedCity, CityElement.Temple, new Die(1)));
        Assert.True(game.PendingRoll is { Reroll: true });
        Assert.False(game.CanPayInfluence);

        Assert.True(game.RerollInfluence(new Die(6)));

        Assert.Equal(Blue, game[RedCity].CityElements[CityElement.Temple]);
        Assert.Null(game.PendingRoll);
    }

    [Fact]
    public void Zoroastrians_win_an_enemy_unit_over()
    {
        var game = Table(Civilization.Persia, FarRedCity);
        Learn(game, Advance.Myths, Advance.Priesthood);
        Assert.True(game.AddUnit(RedCity, Red, UnitType.Infantry));
        Set(game, Resource.CultureToken, 1);

        Assert.True(game.AttemptWinOver(BlueCity, RedCity, Red, UnitType.Infantry, new Die(6)));

        Assert.Equal(1, game[RedCity].Units[(Blue, UnitType.Infantry)]);
        Assert.False(game[RedCity].Units.ContainsKey((Red, UnitType.Infantry)));
        Assert.False(game.IsFighting);
    }

    [Fact]
    public void Persian_bankers_add_to_gold_at_the_start_of_a_turn()
    {
        var game = Table(Civilization.Persia);
        Learn(game, Advance.Bartering, Advance.Currency);
        Set(game, Resource.Gold, 1);

        Assert.True(game.EndTurn());
        Assert.True(game.EndTurn());

        Assert.Contains(game.Gifts, gift => gift.Player == Blue);
        Assert.True(game.TakeGift(0));
        Assert.Equal(2, game.Amount(Blue, Resource.Gold));
    }

    [Fact]
    public void Peace_and_poetry_takes_a_mood_token_for_two_food()
    {
        var game = Table(Civilization.India);
        Learn(game, Advance.Arts, Advance.Theatre);

        var price = game.PriceOf(Advance.Farming);

        Assert.True(price.IsPaidBy(new Dictionary<Resource, int> { [Resource.MoodToken] = 1 }));
    }

    [Fact]
    public void Ballcourts_make_spirituality_cheaper()
    {
        var game = Table(Civilization.Maya);
        Learn(game, Advance.Arts, Advance.Sports);

        Assert.Equal(1, game.PriceOf(Advance.Myths).Total);
        Assert.Equal(2, game.PriceOf(Advance.Farming).Total);
    }

    [Fact]
    public void The_god_king_rules_as_an_autocrat_with_what_he_has_of_theocracy()
    {
        var game = Table(Civilization.Egypt);
        Learn(game, Advance.Myths, Advance.Priesthood, Advance.StateReligion, Advance.Dogma);

        Assert.True(game.Uses(Blue, Advance.Nationalism));
        Assert.False(game.HasAdvance(Blue, Advance.Nationalism));
    }

    [Fact]
    public void Shipcraft_gives_navigation_for_nothing()
    {
        var game = Table(Civilization.Vikings);
        Learn(game, Advance.Fishing);

        Assert.Equal(0, game.PriceOf(Advance.Navigation).Total);
    }

    [Fact]
    public void Hammurabi_makes_his_city_happy_for_a_culture_token()
    {
        var game = Table(Civilization.Babylonians);
        Lead(game, BlueCity, 0);
        Assert.True(game.SetMood(BlueCity, Mood.Angry));

        var price = game.HappinessPrice(new Dictionary<HexCoord, int> { [BlueCity] = 2 });

        Assert.Equal(1, price.Total);
        Assert.Contains(Resource.CultureToken, price.Accepted);
    }

    [Fact]
    public void Ziggurats_lift_the_limit_of_dogma()
    {
        var game = Table(Civilization.Babylonians);
        Learn(game, Advance.Myths, Advance.Priesthood, Advance.StateReligion, Advance.Dogma);

        Assert.Equal(GameState.ResourceLimit, game.Limit(Blue, Resource.Ideas));
    }

    [Fact]
    public void Cnut_counts_the_way_from_home()
    {
        var game = Table(Civilization.Vikings, FarRedCity);
        var far = new HexCoord(5, 2);
        Raise(game, far, CityElement.Settlement, Blue);
        var points = game.Points(Blue);

        Lead(game, far, 2);

        Assert.Equal(points + 2m, game.Points(Blue));
    }

    [Fact]
    public void A_unit_to_win_over_is_pointed_out_on_the_map()
    {
        var game = Table(Civilization.Persia, FarRedCity);
        Learn(game, Advance.Myths, Advance.Priesthood);
        Assert.True(game.AddUnit(RedCity, Red, UnitType.Infantry));
        Set(game, Resource.CultureToken, 1);
        var flow = new ActionFlow(game);
        flow.Choose(TurnAction.Influence);
        flow.Click(BlueCity);

        Assert.True(flow.Click(RedCity, FieldPiece.Unit, new PieceHit(Red, UnitType.Infantry, 0)));

        Assert.Equal((Red, UnitType.Infantry), flow.WinOver);
        Assert.Contains(flow.Marks(), mark => mark.Field == RedCity && mark.Unit == new PieceHit(Red, UnitType.Infantry, 0));
    }
}
