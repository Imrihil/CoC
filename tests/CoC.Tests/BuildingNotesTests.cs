using CoC.Game;

namespace CoC.Tests;

public class BuildingNotesTests
{
    private const PlayerColor Blue = PlayerColor.Blue;

    private static GameState Table()
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(new(1, 2), Blue));
        Assert.True(game.ToggleStartField(new(7, 2), PlayerColor.Red));
        Assert.True(TestTable.AcceptWithInfantry(game));
        return game;
    }

    [Fact]
    public void Every_building_of_a_player_says_what_it_gives()
    {
        var game = Table();

        foreach (var element in Enum.GetValues<CityElement>().Where(e => e != CityElement.Settlement))
        {
            Assert.False(string.IsNullOrWhiteSpace(game.BuildingGives(element, Blue)));
        }

        Assert.Null(game.BuildingGives(CityElement.Settlement, Blue));
        Assert.Null(game.BuildingGives(CityElement.Market, PlayerColor.Barbarians));
    }

    [Fact]
    public void What_an_advance_of_the_owner_adds_is_said_too()
    {
        var game = Table();
        var plain = game.BuildingGives(CityElement.Academy, Blue)!;

        TestTable.Learn(game, Blue, Advance.Writing, Advance.PublicEducation);

        Assert.DoesNotContain(Labels.Of(Advance.PublicEducation), plain);
        Assert.Contains(Labels.Of(Advance.PublicEducation), game.BuildingGives(CityElement.Academy, Blue));
    }
}
