using CoC.Game;

namespace CoC.Tests;

// the court bot's own rules of play, where they differ from those of the thinking bot
public class CourtRulesTests
{
    private const PlayerColor Blue = PlayerColor.Blue;

    private static readonly HexCoord Big = new(1, 1);
    private static readonly HexCoord Small = new(5, 3);
    private static readonly HexCoord Theirs = new(8, 1);
    private static readonly Card Card = new("W1", CardKind.Wonder, "Piramidy");

    // two cities of Blue, the first the bigger, each worked once this turn
    private static GameState Worked()
    {
        var game = new GameState(11, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(Big, Blue));
        Assert.True(game.ToggleStartField(Theirs, PlayerColor.Red));
        Assert.True(game.AcceptMap());
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        Assert.True(game.ToggleCityElement(Small, CityElement.Settlement, Blue));
        Assert.True(game.ToggleAdvance(Blue, Advance.Arts));
        Assert.True(game.ToggleCityElement(Big, CityElement.Obelisk, Blue));
        if (game.CurrentPlayer != Blue)
        {
            Assert.True(game.EndTurn());
        }

        Assert.True(game.ChangeAmount(Blue, Resource.Food, -game.Amount(Blue, Resource.Food)));
        foreach (var city in new[] { Big, Small })
        {
            var field = city.Neighbours().First(at => game.Contains(at) && game[at].IsLand);
            Assert.True(game.Collect(city, [new Harvest(field, Resource.Food)]));
        }

        return game;
    }

    [Fact]
    public void No_city_is_worked_twice_in_a_turn_the_lesser_ones_neither()
    {
        var game = Worked();
        var (big, small) = (new RecruitMove(Big, new(new Dictionary<UnitType, int>())),
            new RecruitMove(Small, new(new Dictionary<UnitType, int>())));

        Assert.True(CourtBrain.Sours(game, Blue, big));
        Assert.True(CourtBrain.Sours(game, Blue, small));
        Assert.True(CourtBrain.Forbidden(game, Blue, small));
        // the thinking bot keeps to that for the biggest city only
        Assert.False(ThinkingBrain.Sours(game, Blue, small));
    }

    [Fact]
    public void A_wonder_is_worth_the_mood_of_a_lesser_city()
    {
        var game = Worked();

        Assert.True(CourtBrain.Sours(game, Blue, new WonderMove(Big, Card)));
        Assert.False(CourtBrain.Sours(game, Blue, new WonderMove(Small, Card)));
    }
}
