using CoC.Game;

namespace CoC.Tests;

public class CivPowerTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;

    private static readonly HexCoord BlueCity = new(1, 2);
    private static readonly HexCoord RedCity = new(7, 2);
    private static readonly HexCoord East = new(2, 2);
    private static readonly HexCoord West = new(0, 2);

    // blue has the civilization, both a city, and everything else is an open plain
    private static GameState Table(Civilization civilization, Terrain east = Terrain.Plain)
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, hex.Coord == East ? east : Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        Assert.True(game.SetCivilization(Blue, civilization));
        Assert.True(game.AcceptMap());
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        return game;
    }

    // the leader in that place on the board, on blue's city
    private static void Lead(GameState game, int place)
    {
        Assert.True(game.AddUnit(BlueCity, Blue, UnitType.Leader));
        game.Turn.Leaders[Blue] = [place];
    }

    private static RecruitOrder One(UnitType type) => new(new Dictionary<UnitType, int> { [type] = 1 });

    [Fact]
    public void Canals_bring_a_second_food_to_a_city_that_collects_one()
    {
        var game = Table(Civilization.Babylonians);
        Set(game, Resource.Food, 0);
        Learn(game, Advance.Engineering);

        Assert.True(game.Collect(BlueCity, [new(BlueCity, Resource.Food)]));

        Assert.Equal(2, game.Amount(Blue, Resource.Food));
    }

    [Fact]
    public void Rice_paddies_add_food_for_a_plain_with_a_settler()
    {
        var game = Table(Civilization.China);
        Set(game, Resource.Food, 0);
        Learn(game, Advance.Storage, Advance.Irrigation);
        Assert.True(game.AddUnit(East, Blue, UnitType.Settler));

        Assert.True(game.Collect(BlueCity, [new(BlueCity, Resource.Food), new(East, Resource.Food)]));

        Assert.Equal(3, game.Amount(Blue, Resource.Food));
    }

    [Fact]
    public void Food_added_without_pointing_a_field_is_taken_from_a_paddy_first()
    {
        var game = Table(Civilization.China);
        Set(game, Resource.Food, 0);
        Learn(game, Advance.Storage, Advance.Irrigation);
        Assert.True(game.AddUnit(East, Blue, UnitType.Settler));
        var flow = new ActionFlow(game);
        flow.Choose(TurnAction.ActivateCity);
        flow.Click(BlueCity);
        flow.ChooseTask(CityTask.Collect);

        Assert.True(flow.Take(Resource.Food));

        Assert.Equal([new Harvest(East, Resource.Food)], flow.Harvests());
        Assert.Contains(Resource.Food, game.Gatherable(BlueCity));
    }

    [Fact]
    public void Pottery_gives_culture_for_three_food_at_once()
    {
        var game = Table(Civilization.Japan);
        Set(game, Resource.Food, 0);
        Learn(game, Advance.Storage, Advance.Writing, Advance.PublicEducation);
        Set(game, Resource.CultureToken, 0);
        Assert.True(game.ToggleCityElement(new(4, 2), CityElement.Settlement, Blue));
        Assert.True(game.ToggleCityElement(BlueCity, CityElement.Academy, Blue));

        Assert.True(game.Collect(BlueCity,
            [new(BlueCity, Resource.Food), new(East, Resource.Food), new(West, Resource.Food)]));

        Assert.Equal(1, game.Amount(Blue, Resource.CultureToken));

        // once a turn only
        Set(game, Resource.Food, 0);
        Assert.True(game.Collect(BlueCity,
            [new(BlueCity, Resource.Food), new(East, Resource.Food), new(West, Resource.Food)]));
        Assert.Equal(1, game.Amount(Blue, Resource.CultureToken));
    }

    [Fact]
    public void A_unit_waits_for_the_advance_behind_the_building_it_asks_for()
    {
        var game = Table(Civilization.Japan);

        Assert.Equal(Advance.Bartering, game.MissingRecruitAdvance(BlueCity, UnitType.Cavalry));
        Assert.Equal(Advance.Bartering, game.MissingRecruitAdvance(BlueCity, UnitType.Elephant));
        Assert.Equal(Advance.Fishing, game.MissingRecruitAdvance(BlueCity, UnitType.Ship));
        Assert.Null(game.MissingRecruitAdvance(BlueCity, UnitType.Infantry));
        Assert.Null(game.MissingRecruitAdvance(BlueCity, UnitType.Settler));

        // horsemen of Japan ride out of a fortress, so there they wait for no market
        Learn(game, Advance.Storage, Advance.Irrigation, Advance.Husbandry, Advance.Tactics);
        Assert.True(game.ToggleCityElement(new(4, 2), CityElement.Settlement, Blue));
        Assert.True(game.ToggleCityElement(BlueCity, CityElement.Fortress, Blue));

        Assert.Null(game.MissingRecruitAdvance(BlueCity, UnitType.Cavalry));
        Assert.Equal(Advance.Bartering, game.MissingRecruitAdvance(BlueCity, UnitType.Elephant));
    }

    [Fact]
    public void Horsemen_of_Japan_need_no_market_in_a_city_with_a_fortress()
    {
        var game = Table(Civilization.Japan);
        Learn(game, Advance.Storage, Advance.Irrigation, Advance.Husbandry, Advance.Tactics);
        Assert.True(game.ToggleCityElement(new(4, 2), CityElement.Settlement, Blue));
        Assert.Equal(TurnRefusal.NeedsMarket, game.CheckRecruit(BlueCity, One(UnitType.Cavalry)));

        Assert.True(game.ToggleCityElement(BlueCity, CityElement.Fortress, Blue));

        Assert.NotEqual(TurnRefusal.NeedsMarket, game.CheckRecruit(BlueCity, One(UnitType.Cavalry)));
        Assert.Equal(TurnRefusal.NeedsMarket, game.CheckRecruit(new(4, 2), One(UnitType.Cavalry)));
    }

    [Fact]
    public void Terracing_and_flood_plains_open_more_of_the_land()
    {
        var maya = Table(Civilization.Maya, Terrain.Mountains);
        Learn(maya, Advance.Storage, Advance.Irrigation);
        Assert.Equal([Resource.Ore, Resource.Food, Resource.Wood], maya.Yields(BlueCity, East));

        var egypt = Table(Civilization.Egypt, Terrain.Wasteland);
        Learn(egypt, Advance.Storage, Advance.Irrigation);
        Assert.Equal([Resource.Food, Resource.Wood], egypt.Yields(BlueCity, East));
    }

    [Fact]
    public void Flood_plains_let_a_city_be_founded_on_a_wasteland_but_not_on_barren_land()
    {
        var game = Table(Civilization.Egypt, Terrain.Wasteland);
        Learn(game, Advance.Storage, Advance.Irrigation);
        Assert.True(game.AddUnit(East, Blue, UnitType.Settler));
        Assert.Equal(TurnRefusal.None, game.CheckFoundCity(East));

        var plain = East.Neighbours().First(c => c != BlueCity && game.Contains(c));
        Assert.True(game.AddUnit(plain, Blue, UnitType.Settler));
        Assert.True(game.SetBarren(plain, true));

        Assert.Equal(TurnRefusal.BadSite, game.CheckFoundCity(plain));
    }

    [Fact]
    public void Aztec_gold_comes_with_a_new_city_and_the_mountains_around_it()
    {
        var game = Table(Civilization.Aztecs, Terrain.Mountains);
        Learn(game, Advance.Arts);
        var site = East.Neighbours().First(c => c != BlueCity && game.Contains(c));
        Assert.True(game.AddUnit(site, Blue, UnitType.Settler));
        Set(game, Resource.Food, 2);
        Set(game, Resource.Gold, 0);
        Assert.Empty(game.GoldSources());

        Assert.True(game.FoundCity(site));

        Assert.Equal((1, 1), (game.Amount(Blue, Resource.Gold), game.GoldSwaps));
        Assert.True(game.SwapForGold(Resource.Food));
        Assert.Equal((2, 1), (game.Amount(Blue, Resource.Gold), game.Amount(Blue, Resource.Food)));
        Assert.Empty(game.GoldSources());
    }

    [Fact]
    public void The_tribute_takes_from_a_barbarian_city_and_captives_from_it()
    {
        var game = Table(Civilization.Aztecs);
        var village = new HexCoord(3, 2);
        Assert.True(game.ToggleCityElement(village, CityElement.Settlement, PlayerColor.Barbarians));
        Assert.True(game.AddUnit(village, PlayerColor.Barbarians, UnitType.Infantry));
        Assert.Empty(game.Yields(BlueCity, village));

        Learn(game, Advance.Tactics, Advance.Draft, Advance.Nationalism);

        Assert.Equal([Resource.Food, Resource.Captive], game.Yields(BlueCity, village));
        Assert.True(game.Collect(BlueCity, [new(village, Resource.Captive)]));
        Assert.Equal(1, game.Amount(Blue, Resource.Captive));
        Assert.Empty(game[village].Units);
    }

    [Fact]
    public void Ballcourts_make_a_city_bigger_for_a_mood_token()
    {
        var game = Table(Civilization.Maya);
        Set(game, Resource.Food, 0);
        Learn(game, Advance.Arts, Advance.Sports);
        Set(game, Resource.MoodToken, 1);
        Assert.True(game.SetMood(BlueCity, Mood.None));
        var bigger = new Activation(Enlarged: true);
        Harvest[] picks = [new(BlueCity, Resource.Food), new(East, Resource.Food)];

        Assert.Equal(TurnRefusal.TooMany, game.CheckCollect(BlueCity, picks));
        Assert.True(game.Collect(BlueCity, picks, how: bigger));

        Assert.Equal((2, 0), (game.Amount(Blue, Resource.Food), game.Amount(Blue, Resource.MoodToken)));
    }

    [Fact]
    public void Bledas_city_works_as_a_happy_one_the_first_time()
    {
        var game = Table(Civilization.Huns);
        Assert.True(game.SetMood(BlueCity, Mood.Angry));
        Assert.Equal(1, game.Capacity(BlueCity));

        Lead(game, 2);

        Assert.Equal(2, game.Capacity(BlueCity));
        Assert.True(game.ChangeAmount(Blue, Resource.Food, -2));
        Assert.True(game.Collect(BlueCity, [new(BlueCity, Resource.Food), new(East, Resource.Food)]));
        Assert.Equal(1, game.Capacity(BlueCity));
        Assert.Equal(TurnRefusal.CityTired, game.CheckActivate(BlueCity));
    }

    [Fact]
    public void Leaders_and_civilizations_change_what_building_costs()
    {
        var babylon = Table(Civilization.Babylonians);
        Assert.Equal(3, babylon.BuildPrice(BlueCity, CityElement.Fortress).Total);
        Lead(babylon, 0);
        Assert.Equal(1, babylon.BuildPrice(BlueCity, CityElement.Fortress).Total);

        var rome = Table(Civilization.Rome);
        Learn(rome, Advance.Bartering);
        Assert.True(rome.BuildPrice(BlueCity, CityElement.Port)
            .IsPaidBy(new Dictionary<Resource, int> { [Resource.MoodToken] = 3 }));

        var maya = Table(Civilization.Maya);
        Lead(maya, 2);
        var price = maya.BuildPrice(BlueCity, CityElement.Academy);
        Assert.True(price.IsPaidBy(new Dictionary<Resource, int> { [Resource.CultureToken] = 1, [Resource.Wood] = 1 }));
        Assert.False(price.IsPaidBy(new Dictionary<Resource, int> { [Resource.CultureToken] = 1 }));
        Assert.False(price.IsPaidBy(new Dictionary<Resource, int>
        {
            [Resource.CultureToken] = 2, [Resource.Wood] = 2,
        }));
        // one culture, however many there are: it takes two off and the third has to be a resource
        Assert.Null(price.Suggest(r => r is Resource.CultureToken ? 2 : 0));
        Assert.NotNull(price.Suggest(r => r is Resource.CultureToken ? 2 : r is Resource.Wood ? 1 : 0));
    }

    [Fact]
    public void An_obelisk_of_the_maya_gives_culture_or_an_idea()
    {
        var game = Table(Civilization.Maya);
        Learn(game, Advance.Arts);
        Assert.True(game.ToggleCityElement(new(4, 2), CityElement.Settlement, Blue));
        foreach (var resource in (Resource[])[Resource.Food, Resource.Ore, Resource.Wood])
        {
            Set(game, resource, 1);
        }

        Assert.True(game.Build(BlueCity, CityElement.Obelisk,
            game.BuildPrice(BlueCity, CityElement.Obelisk).Suggest(r => game.Amount(Blue, r))!));
        Assert.Equal("Stele: obelisk", game.Gifts.Single().Why);
        // the turn waits for what the player takes
        Assert.False(game.CanEndTurn);
        Assert.True(game.TakeGift(1));
        Assert.True(game.CanEndTurn);

        Assert.Equal((1, 0), (game.Amount(Blue, Resource.Ideas), game.Gifts.Count));
    }

    [Fact]
    public void Mounted_archers_need_no_market_for_cavalry()
    {
        var game = Table(Civilization.Huns);
        Assert.Equal(TurnRefusal.NeedsMarket, game.CheckRecruit(BlueCity, One(UnitType.Cavalry)));

        Learn(game, Advance.Storage, Advance.Irrigation, Advance.Husbandry);

        Assert.NotEqual(TurnRefusal.NeedsMarket, game.CheckRecruit(BlueCity, One(UnitType.Cavalry)));
    }

    [Fact]
    public void Provinces_of_Rome_need_no_market_for_cavalry_three_fields_from_the_capital()
    {
        var game = Table(Civilization.Rome);
        HexCoord near = new(3, 2), far = new(4, 2);
        Assert.True(game.ToggleCityElement(near, CityElement.Settlement, Blue));
        Assert.True(game.ToggleCityElement(far, CityElement.Settlement, Blue));
        Assert.Equal(TurnRefusal.NeedsMarket, game.CheckRecruit(far, One(UnitType.Cavalry)));

        // the provinces come with any form of government
        Learn(game, Advance.Writing, Advance.Philosophy, Advance.Voting);

        Assert.Equal(TurnRefusal.NeedsMarket, game.CheckRecruit(BlueCity, One(UnitType.Cavalry)));
        Assert.Equal(TurnRefusal.NeedsMarket, game.CheckRecruit(near, One(UnitType.Cavalry)));
        Assert.NotEqual(TurnRefusal.NeedsMarket, game.CheckRecruit(far, One(UnitType.Cavalry)));
    }

    [Fact]
    public void War_beasts_need_no_market_when_gold_or_culture_goes_for_a_part()
    {
        var game = Table(Civilization.Carthage);
        Learn(game, Advance.Storage, Advance.Irrigation, Advance.Husbandry);
        static Dictionary<Resource, int> Pay(params Resource[] paid) =>
            paid.GroupBy(r => r).ToDictionary(g => g.Key, g => g.Count());

        var price = game.RecruitPrice(BlueCity, One(UnitType.Elephant));
        Assert.False(price.IsPaidBy(Pay(Resource.Food, Resource.Food)));
        Assert.True(price.IsPaidBy(Pay(Resource.Food, Resource.Gold)));
        Assert.True(price.IsPaidBy(Pay(Resource.Food, Resource.CultureToken)));
        Assert.True(price.IsPaidBy(Pay(Resource.CultureToken, Resource.CultureToken)));

        // a market needs bartering, and a city takes as many buildings as there are settlements
        Learn(game, Advance.Bartering);
        Assert.True(game.ToggleCityElement(new(4, 2), CityElement.Settlement, Blue));
        Assert.True(game.ToggleCityElement(BlueCity, CityElement.Market, Blue));
        price = game.RecruitPrice(BlueCity, One(UnitType.Elephant));
        Assert.True(price.IsPaidBy(Pay(Resource.Food, Resource.Food)));
        Assert.True(price.IsPaidBy(Pay(Resource.Food, Resource.CultureToken)));
    }

    [Fact]
    public void Formal_training_gives_an_idea_for_recruiting_by_the_academy()
    {
        var game = Table(Civilization.Greece);
        Learn(game, Advance.Writing, Advance.PublicEducation);
        Assert.True(game.ToggleCityElement(new(4, 2), CityElement.Settlement, Blue));
        Assert.True(game.ToggleCityElement(BlueCity, CityElement.Academy, Blue));
        Set(game, Resource.Food, 2);

        Assert.True(game.Recruit(BlueCity, One(UnitType.Settler),
            new Dictionary<Resource, int> { [Resource.Food] = 2 }));

        Assert.Equal(1, game.Amount(Blue, Resource.Ideas));
    }

    [Fact]
    public void Polis_marks_another_city_instead_of_tiring_one()
    {
        var game = Table(Civilization.Greece);
        var other = new HexCoord(4, 2);
        Assert.True(game.ToggleCityElement(other, CityElement.Settlement, Blue));
        Assert.True(game.SetMood(other, Mood.Happy));
        Learn(game, Advance.Tactics, Advance.Draft, Advance.Nationalism);
        Harvest[] picks = [new(BlueCity, Resource.Food)];
        Assert.True(game.ChangeAmount(Blue, Resource.Food, -2));
        Assert.True(game.Collect(BlueCity, picks));
        Assert.Equal([other], game.PolisChoices(BlueCity));

        Assert.True(game.Collect(BlueCity, picks, how: new Activation(StandIn: other)));

        Assert.Equal((Mood.Happy, 1, 1), (game[BlueCity].Mood, game.TimesActivated(BlueCity),
            game.TimesActivated(other)));
        // once a turn
        Assert.Empty(game.PolisChoices(BlueCity));
    }

    [Fact]
    public void The_huns_steer_the_barbarians_of_an_event_of_their_own()
    {
        var game = Table(Civilization.Huns);
        Learn(game, Advance.Writing, Advance.Philosophy, Advance.Voting);
        var village = new HexCoord(3, 2);
        var away = new HexCoord(4, 2);
        Assert.True(game.ToggleCityElement(village, CityElement.Settlement, PlayerColor.Barbarians));
        Assert.True(game.AddUnit(village, PlayerColor.Barbarians, UnitType.Infantry));
        Set(game, Resource.CultureToken, 1);
        game.Turn.Raid = new Raid { Player = Blue, Step = RaidStep.March, Fields = [village] };
        Assert.DoesNotContain(away, game.MarchTargets(village));
        Assert.Equal([Blue], game.CanSteerBarbarians);

        Assert.True(game.SteerBarbarians(Blue, Resource.CultureToken));

        Assert.Empty(game.CanSteerBarbarians);
        Assert.True(game.March(village, away));
        Assert.Equal(1, game[away].Units[(PlayerColor.Barbarians, UnitType.Infantry)]);
    }

    [Fact]
    public void The_huns_may_decline_where_only_steering_would_move_an_army()
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            // a strait cuts the barbarians off from the cities of the drawer
            game.Paint(hex.Coord, hex.Coord.Column == 3 ? Terrain.Water : Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        Assert.True(game.SetCivilization(Blue, Civilization.Huns));
        Assert.True(game.AcceptMap());
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        Learn(game, Advance.Writing, Advance.Philosophy, Advance.Voting);
        var village = new HexCoord(4, 2);
        Assert.True(game.ToggleCityElement(village, CityElement.Settlement, PlayerColor.Barbarians));
        Assert.True(game.AddUnit(village, PlayerColor.Barbarians, UnitType.Infantry));
        Set(game, Resource.CultureToken, 1);
        game.Turn.Raid = new Raid { Player = Blue, Step = RaidStep.March, Fields = [village] };

        Assert.True(game.CanDeclineSteering);
        Assert.True(game.DeclineSteering());

        Assert.NotEqual(RaidStep.March, game.Turn.Raid?.Step);
        Assert.Equal(1, game.Amount(Blue, Resource.CultureToken));
    }

    [Fact]
    public void Persia_rears_elephants_next_to_the_wastes()
    {
        var plain = Table(Civilization.Persia);
        var waste = Table(Civilization.Persia, Terrain.Wasteland);
        foreach (var game in new[] { plain, waste })
        {
            Learn(game, Advance.Storage, Advance.Irrigation, Advance.Husbandry);
            Set(game, Resource.Food, 2);
        }

        Assert.Equal(TurnRefusal.NeedsMarket, plain.CheckRecruit(BlueCity, One(UnitType.Elephant)));
        Assert.Equal(TurnRefusal.None, waste.CheckRecruit(BlueCity, One(UnitType.Elephant)));
    }

    [Fact]
    public void Mounted_archers_ride_out_of_villages_only()
    {
        var game = Table(Civilization.Huns);
        Learn(game, Advance.Storage, Advance.Irrigation, Advance.Husbandry, Advance.Writing);
        Set(game, Resource.Food, 1);
        Set(game, Resource.Wood, 1);
        Assert.Equal(TurnRefusal.None, game.CheckRecruit(BlueCity, One(UnitType.Cavalry)));

        Assert.True(game.ToggleCityElement(new HexCoord(0, 0), CityElement.Settlement, Blue));
        Assert.True(game.ToggleCityElement(BlueCity, CityElement.Academy, Blue));

        Assert.Equal(TurnRefusal.NeedsMarket, game.CheckRecruit(BlueCity, One(UnitType.Cavalry)));
    }
}
