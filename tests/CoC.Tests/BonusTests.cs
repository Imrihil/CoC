using CoC.Game;

namespace CoC.Tests;

/// <summary>What an action brings on its own is said before it is confirmed, and is what it then gives.</summary>
public class BonusTests
{
    private const PlayerColor Blue = PlayerColor.Blue;

    private static readonly HexCoord BlueCity = new(1, 2);
    private static readonly HexCoord RedCity = new(7, 2);
    private static readonly HexCoord East = new(2, 2);
    private static readonly HexCoord Second = new(4, 2);

    // blue has the civilization and two cities, red one, and everything is an open plain
    private static GameState Table(Civilization civilization)
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, PlayerColor.Red));
        Assert.True(game.SetCivilization(Blue, civilization));
        Assert.True(game.AcceptMap());
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        Assert.True(game.ToggleCityElement(Second, CityElement.Settlement, Blue));
        return game;
    }

    private static ActionFlow Collecting(GameState game)
    {
        var flow = new ActionFlow(game);
        flow.Choose(TurnAction.ActivateCity);
        flow.Click(BlueCity);
        flow.ChooseTask(CityTask.Collect);
        return flow;
    }

    [Fact]
    public void Public_education_shows_its_idea_among_what_is_collected()
    {
        var game = Table(Civilization.Rome);
        Learn(game, Advance.Writing, Advance.PublicEducation);
        Assert.True(game.ToggleCityElement(BlueCity, CityElement.Academy, Blue));
        Set(game, Resource.Food, 0);
        Set(game, Resource.Ideas, 0);

        var shown = Assert.Single(Collecting(game).CollectBonuses());

        Assert.Equal(
            (Resource.Ideas, 1, "Powszechna Edukacja", 0),
            (shown.Resource, shown.Amount, shown.From, shown.Lost));
        Assert.True(game.Collect(BlueCity, [new(BlueCity, Resource.Food)]));
        Assert.Equal(1, game.Amount(Blue, Resource.Ideas));
        // once a turn only
        Assert.Empty(game.CollectBonuses(BlueCity, [new(BlueCity, Resource.Food)]));
    }

    [Fact]
    public void An_idea_there_is_no_room_for_is_shown_as_lost()
    {
        var game = Table(Civilization.Rome);
        Learn(game, Advance.Writing, Advance.PublicEducation);
        Assert.True(game.ToggleCityElement(BlueCity, CityElement.Academy, Blue));
        Set(game, Resource.Ideas, game.Limit(Blue, Resource.Ideas)!.Value);

        var shown = Assert.Single(Collecting(game).CollectBonuses());

        Assert.Equal(1, shown.Lost);
    }

    [Fact]
    public void Canals_show_their_food_only_while_one_is_taken()
    {
        var game = Table(Civilization.Babylonians);
        Learn(game, Advance.Engineering);
        Set(game, Resource.Food, 0);
        var flow = Collecting(game);
        Assert.Empty(flow.CollectBonuses());

        Assert.True(flow.Take(Resource.Food));

        var shown = Assert.Single(flow.CollectBonuses());
        Assert.Equal((Resource.Food, 1), (shown.Resource, shown.Amount));
    }

    [Fact]
    public void An_academy_announces_its_two_ideas()
    {
        var game = Table(Civilization.Rome);
        Learn(game, Advance.Writing);
        Set(game, Resource.Ideas, 0);

        var shown = Assert.Single(game.BuildBonuses(BlueCity, CityElement.Academy));

        Assert.Equal((Resource.Ideas, 2), (shown.Resource, shown.Amount));
    }

    [Fact]
    public void Formal_training_announces_its_idea_for_recruits()
    {
        var game = Table(Civilization.Greece);
        Learn(game, Advance.Writing, Advance.PublicEducation);
        Assert.True(game.ToggleCityElement(BlueCity, CityElement.Academy, Blue));
        var order = new RecruitOrder(new Dictionary<UnitType, int> { [UnitType.Settler] = 1 });

        var shown = Assert.Single(game.RecruitBonuses(BlueCity, order));

        Assert.Equal((Resource.Ideas, 1), (shown.Resource, shown.Amount));
    }

    [Theory]
    [InlineData(Advance.Storage)]
    [InlineData(Advance.Philosophy)]
    public void An_advance_announces_what_comes_with_it(Advance advance)
    {
        var game = Table(Civilization.Rome);
        Learn(game, Advance.Writing, Advance.PublicEducation, Advance.FreeEducation);
        Set(game, Resource.Food, 2);
        Set(game, Resource.Ideas, 0);
        Set(game, Resource.MoodToken, 0);
        Set(game, Resource.CultureToken, 0);
        var shown = game.AdvanceBonuses(advance);

        Assert.True(game.BuyAdvance(advance, new Dictionary<Resource, int> { [Resource.Food] = 2 }));

        foreach (var resource in new[] { Resource.Ideas, Resource.MoodToken, Resource.CultureToken })
        {
            Assert.Equal(
                shown.Where(b => b.Resource == resource).Sum(b => b.Amount),
                game.Amount(Blue, resource));
        }
    }

    [Fact]
    public void A_new_city_of_the_Aztecs_announces_its_gold()
    {
        var game = Table(Civilization.Aztecs);
        Learn(game, Advance.Arts);
        Assert.True(game.AddUnit(East, Blue, UnitType.Settler));
        Set(game, Resource.Gold, 0);

        var shown = Assert.Single(game.FoundBonuses());

        Assert.True(game.FoundCity(East));
        Assert.Equal((Resource.Gold, game.Amount(Blue, Resource.Gold)), (shown.Resource, shown.Amount));
    }

    [Fact]
    public void Aqueducts_leave_only_the_free_action_when_no_action_is_left()
    {
        var game = Table(Civilization.Rome);
        Learn(game, Advance.Engineering);
        Set(game, Resource.Food, 2);
        game.Turn.Actions = 3;
        var flow = new ActionFlow(game);
        flow.Choose(TurnAction.Advance);

        flow.ChooseAdvance(Advance.Sanitation);

        Assert.NotEqual(TurnRefusal.None, game.CheckBuyAdvance(Advance.Sanitation));
        Assert.Equal(Study.Aqueducts, flow.Study);
    }
}
