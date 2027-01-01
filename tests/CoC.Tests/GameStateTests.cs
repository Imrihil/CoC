using CoC.Game;

namespace CoC.Tests;

public partial class GameStateTests
{
    private static readonly HexCoord Land = new(1, 1);
    private static readonly HexCoord OtherLand = new(2, 2);
    private static readonly HexCoord Sea = new(1, 0);

    private static GameState PlayableGame()
    {
        var game = new GameState(5, 5);
        game.Paint(Land, Terrain.Plain);
        game.Paint(OtherLand, Terrain.Forest);
        game.Paint(Sea, Terrain.Water);
        for (var column = 0; column < 5; column++)
        {
            game.Paint(new HexCoord(column, 4), Terrain.Plain);
        }

        game.Play();
        RevealAll(game);
        LearnToBuild(game);
        return game;
    }

    // the advances of every building and wonder, for the tests that are about cities rather than about who may build
    // what; in their order, so that a group is opened before the rest of it is taken
    private static void LearnToBuild(GameState game)
    {
        var needed = Enum.GetValues<CityElement>().Select(element => element.Requirement()).OfType<Advance>()
            .Concat(Enum.GetValues<Wonder>().Select(wonder => wonder.Requirement()))
            .Append(Advances.WonderBuilding)
            .Distinct()
            .Order()
            .ToList();
        foreach (var color in game.Players)
        {
            foreach (var advance in needed)
            {
                Assert.True(game.ToggleAdvance(color, advance));
            }

            // what came with them is handed back, so that the tests of tokens start from none
            foreach (var token in new[] { Resource.MoodToken, Resource.CultureToken })
            {
                game.ChangeAmount(color, token, -game.Amount(color, token));
            }
        }
    }

    private static void RevealAll(GameState game)
    {
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }
    }

    // puts only these colors in the game, by giving each a field to start on along the fourth row
    private static void Only(GameState game, params PlayerColor[] colors)
    {
        for (var column = 0; column < colors.Length; column++)
        {
            var at = new HexCoord(column, 3);
            game.Paint(at, Terrain.Plain);
            game.ToggleStartField(at, colors[column]);
        }
    }

    /// <summary>A board with water in two opposite corners: accepting it trims nothing, so coordinates hold.</summary>
    private static GameState Framed(int width = 5, int height = 5)
    {
        var game = new GameState(width, height);
        game.Paint(new HexCoord(0, 0), Terrain.Water);
        game.Paint(new HexCoord(width - 1, height - 1), Terrain.Water);
        return game;
    }

    [Fact]
    public void Resources_run_from_nothing_to_seven_and_food_starts_on_two()
    {
        var game = PlayableGame();

        Assert.Equal(2, game.Amount(PlayerColor.Blue, Resource.Food));
        Assert.Equal(0, game.Amount(PlayerColor.Blue, Resource.Gold));
        Assert.False(game.ChangeAmount(PlayerColor.Blue, Resource.Gold, -1));

        for (var i = 0; i < GameState.ResourceLimit; i++)
        {
            Assert.True(game.ChangeAmount(PlayerColor.Blue, Resource.Gold, 1));
        }

        Assert.False(game.ChangeAmount(PlayerColor.Blue, Resource.Gold, 1));
        Assert.Equal(7, game.Amount(PlayerColor.Blue, Resource.Gold));
        // every player has a store of their own
        Assert.Equal(0, game.Amount(PlayerColor.Red, Resource.Gold));
    }

    [Theory]
    [InlineData(Resource.MoodToken)]
    [InlineData(Resource.CultureToken)]
    public void Tokens_have_no_limit(Resource token)
    {
        var game = PlayableGame();

        Assert.Null(game.Limit(PlayerColor.Blue, token));
        Assert.True(game.ChangeAmount(PlayerColor.Blue, token, 100));
        Assert.Equal(100, game.Amount(PlayerColor.Blue, token));
    }

    [Fact]
    public void Without_storage_food_stops_at_two()
    {
        var game = PlayableGame();
        Assert.Equal(2, game.Limit(PlayerColor.Blue, Resource.Food));
        Assert.False(game.ChangeAmount(PlayerColor.Blue, Resource.Food, 1));
        Assert.Equal(Advance.Storage, game.OnlyAdvanceMissing(PlayerColor.Blue, Resource.Food));
        Assert.Equal(GameState.ResourceLimit, game.Limit(PlayerColor.Blue, Resource.Gold));
        Assert.Null(game.OnlyAdvanceMissing(PlayerColor.Blue, Resource.Gold));

        Assert.True(game.ToggleAdvance(PlayerColor.Blue, Advance.Storage));
        Assert.Equal(GameState.ResourceLimit, game.Limit(PlayerColor.Blue, Resource.Food));
        Assert.Null(game.OnlyAdvanceMissing(PlayerColor.Blue, Resource.Food));
        Assert.True(game.ChangeAmount(PlayerColor.Blue, Resource.Food, 3));

        // giving storage up keeps what is held, but takes no more
        Assert.True(game.ToggleAdvance(PlayerColor.Blue, Advance.Storage));
        Assert.Equal(5, game.Amount(PlayerColor.Blue, Resource.Food));
        Assert.False(game.ChangeAmount(PlayerColor.Blue, Resource.Food, 1));
        Assert.True(game.ChangeAmount(PlayerColor.Blue, Resource.Food, -1));
    }

    [Fact]
    public void With_unlimited_pieces_a_resource_has_no_upper_limit()
    {
        var game = Framed();
        game.SetLimitedPieces(false);
        game.Play();

        Assert.Null(game.Limit(PlayerColor.Blue, Resource.Wood));
        // nor does food without storage
        Assert.Null(game.Limit(PlayerColor.Blue, Resource.Food));
        Assert.True(game.ChangeAmount(PlayerColor.Blue, Resource.Wood, 20));
        Assert.False(game.ChangeAmount(PlayerColor.Blue, Resource.Wood, -21));
        Assert.False(game.ChangeAmount(PlayerColor.Blue, Resource.Wood, int.MaxValue));
    }

    [Fact]
    public void Only_a_player_in_a_running_game_keeps_resources_and_starting_over_empties_the_stores()
    {
        var game = Framed();
        Assert.False(game.ChangeAmount(PlayerColor.Blue, Resource.Ore, 1));

        Only(game, PlayerColor.Blue, PlayerColor.Purple);
        game.Play();

        Assert.False(game.ChangeAmount(PlayerColor.Red, Resource.Ore, 1));
        Assert.False(game.ChangeAmount(PlayerColor.Barbarians, Resource.Ore, 1));
        Assert.True(game.ChangeAmount(PlayerColor.Blue, Resource.Ore, 1));

        game.Reset();
        game.Play();

        Assert.Equal(0, game.Amount(PlayerColor.Blue, Resource.Ore));
    }
}
