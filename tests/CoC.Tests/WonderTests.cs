using CoC.Game;

namespace CoC.Tests;

public class WonderTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;

    private static readonly HexCoord BlueCity = new(1, 2);
    private static readonly HexCoord RedCity = new(7, 2);
    private static readonly HexCoord Sea = new(0, 3);

    // two cities for Blue, so the first one has room for a wonder, and a sea next to it
    private static GameState Table()
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        game.Paint(Sea, Terrain.Water);
        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        Assert.True(game.AcceptMap());
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        Assert.True(game.ToggleCityElement(new(4, 2), CityElement.Settlement, Blue));
        return game;
    }

    private static void Raise(GameState game, Wonder wonder)
    {
        foreach (var advance in new[] { Advances.WonderBuilding, wonder.Requirement() })
        {
            foreach (var needed in new[] { advance.Group().Top(), advance })
            {
                if (!game.HasAdvance(Blue, needed))
                {
                    Assert.True(game.ToggleAdvance(Blue, needed), $"{needed} was refused");
                }
            }
        }

        Assert.True(game.ToggleWonder(BlueCity, wonder, Blue), $"{wonder} was refused");
    }

    [Fact]
    public void With_the_great_arena_culture_pays_where_mood_is_asked()
    {
        var game = Table();
        Raise(game, Wonder.Arena);
        Set(game, Resource.MoodToken, 0);
        Set(game, Resource.CultureToken, 2);
        Assert.True(game.SetMood(BlueCity, Mood.None));
        var levels = new Dictionary<HexCoord, int> { [BlueCity] = 1 };
        Assert.Contains(Resource.CultureToken, game.HappinessPrice(levels).Accepted);

        Assert.True(game.IncreaseHappiness(levels, new Dictionary<Resource, int> { [Resource.CultureToken] = 2 }));

        Assert.Equal(0, game.Amount(Blue, Resource.CultureToken));
    }

    [Fact]
    public void The_great_gardens_take_anything_from_a_plain()
    {
        var game = Table();
        var field = new HexCoord(2, 2);
        Assert.Equal([Resource.Food], game.Yields(BlueCity, field));

        Raise(game, Wonder.Gardens);

        Assert.Equal([Resource.Food, Resource.Wood, Resource.Ore, Resource.Gold, Resource.Ideas],
            game.Yields(BlueCity, field));
    }

    [Fact]
    public void Metallurgy_turns_one_of_two_ores_collected_into_gold()
    {
        var game = Table();
        Raise(game, Wonder.Gardens);
        foreach (var advance in new[] { Advance.Math, Advance.Metallurgy })
        {
            if (!game.HasAdvance(Blue, advance))
            {
                Assert.True(game.ToggleAdvance(Blue, advance), $"{advance} was refused");
            }
        }

        // the gardens give ore from any plain
        List<Harvest> ores = [new(BlueCity, Resource.Ore), new(new HexCoord(2, 2), Resource.Ore)];
        Set(game, Resource.Ore, 0);
        Set(game, Resource.Gold, 0);

        Assert.True(game.Collect(BlueCity, ores, smelt: true));

        Assert.Equal((1, 1), (game.Amount(Blue, Resource.Ore), game.Amount(Blue, Resource.Gold)));
    }

    [Theory]
    [InlineData(Wonder.Pyramid, 5, 0)]
    [InlineData(Wonder.Arena, 2, 2)]
    public void A_wonder_taken_over_still_counts_for_who_built_it(Wonder wonder, int builder, int holder)
    {
        var game = Table();
        Raise(game, wonder);
        var blue = game.Points(Blue);
        var red = game.Points(Red);

        Assert.True(game.ToggleWonder(BlueCity, wonder, Red));

        var full = wonder == Wonder.Pyramid ? GameState.PyramidValue : GameState.WonderValue;
        Assert.Equal(blue - full + builder, game.Points(Blue));
        Assert.Equal(red + holder, game.Points(Red));
        Assert.Equal(game.Points(Blue), GameSave.TryDeserialize(GameSave.Serialize(game))!.Points(Blue));
    }

    [Fact]
    public void Activating_the_lighthouse_city_gives_a_ship_and_its_holder_names_who_starts()
    {
        var game = Table();
        Raise(game, Wonder.Lighthouse);
        Set(game, Resource.MoodToken, 0);
        Set(game, Resource.CultureToken, 0);
        Assert.Empty(game.LighthouseSeas());
        Assert.True(game.ChangeAmount(Red, Resource.MoodToken, 5));
        Assert.Equal(Blue, game.Chooser);

        Assert.True(game.ChangeAmount(Blue, Resource.Food, -1));
        Assert.True(game.Collect(BlueCity, [new(BlueCity, Resource.Food)]));

        Assert.Equal([Sea], game.LighthouseSeas());
        Assert.False(game.EndTurn());
        Assert.True(game.PlaceLighthouseShip(Sea));
        Assert.Equal(1, game[Sea].Units[(Blue, UnitType.Ship)]);
        Assert.Empty(game.LighthouseSeas());
        Assert.True(game.EndTurn());
    }

    [Fact]
    public void The_great_library_lends_an_advance_until_the_turn_ends()
    {
        var game = Table();
        Assert.Empty(game.LibraryChoices());
        Raise(game, Wonder.Library);
        Assert.Empty(game.Yields(BlueCity, Sea));

        Assert.True(game.Borrow(Advance.Fishing));

        Assert.False(game.HasAdvance(Blue, Advance.Fishing));
        Assert.Equal([Resource.Food], game.Yields(BlueCity, Sea));
        Assert.Empty(game.LibraryChoices());
        Assert.True(game.EndTurn());
        Assert.False(game.Uses(Blue, Advance.Fishing));
    }

    [Fact]
    public void Trade_routes_lent_by_the_library_pay_at_once()
    {
        var game = Table();
        Raise(game, Wonder.Library);
        // a settler two fields from the other city makes a route
        Assert.True(game.AddUnit(new(5, 2), Blue, UnitType.Settler));
        Set(game, Resource.Food, 0);

        Assert.True(game.Borrow(Advance.TradeRoutes));

        Assert.Equal(1, game.Amount(Blue, Resource.Food));
    }

    [Fact]
    public void What_a_borrowed_storage_held_is_lost_when_it_goes_back()
    {
        var game = Table();
        Raise(game, Wonder.Library);
        Assert.True(game.Borrow(Advance.Storage));
        Set(game, Resource.Food, 5);

        Assert.True(game.EndTurn());

        Assert.Equal(2, game.Amount(Blue, Resource.Food));
    }
}
