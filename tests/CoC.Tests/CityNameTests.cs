using CoC.Game;

namespace CoC.Tests;

public class CityNameTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;

    private static readonly HexCoord BlueCity = new(1, 2);
    private static readonly HexCoord RedCity = new(7, 2);

    // Blue plays Rome, Red has no civilization
    private static GameState Table(bool limited = true)
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        game.SetLimitedPieces(limited);
        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        Assert.True(game.AcceptMap());
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        Assert.True(game.SetCivilization(Blue, Civilization.Rome));
        return game;
    }

    private static void Settle(GameState game, PlayerColor color, params HexCoord[] fields)
    {
        foreach (var field in fields)
        {
            Assert.True(game.ToggleCityElement(field, CityElement.Settlement, color));
        }
    }

    [Fact]
    public void Every_civilization_has_cities_of_its_own_for_every_name()
    {
        var all = Enum.GetValues<Civilization>().SelectMany(c => c.CityNames()).ToList();

        Assert.All(Enum.GetValues<Civilization>(), c => Assert.Equal(14, c.CityNames().Count));
        Assert.Equal(all.Distinct(), all);
    }

    [Fact]
    public void The_names_added_later_are_drawn_after_the_others()
    {
        var game = Table(limited: false);
        var names = Civilization.Rome.CityNames();
        var first = names.SkipLast(Civilization.Rome.LaterCityNames()).ToList();

        var fields = game.Hexes.Select(h => h.Coord).Where(c => c != BlueCity && c != RedCity).Take(13).ToArray();
        Settle(game, Blue, fields);
        var drawn = fields.Prepend(BlueCity).Select(game.CityName).ToList();

        Assert.Equal(first.Order(), drawn.Take(first.Count).Order());
        Assert.Equal(names.Order(), drawn.Order());
    }

    [Fact]
    public void A_city_that_changes_hands_keeps_its_name_and_its_founder_does_not_get_it_again()
    {
        var game = Table();
        Settle(game, Blue, new HexCoord(2, 0));
        var name = game.CityName(new(2, 0));

        // painted over with another color, as when it is conquered
        Settle(game, Red, new HexCoord(2, 0));
        Settle(game, Blue, new HexCoord(6, 0));

        Assert.Equal(Red, game[new(2, 0)].CityOwner);
        Assert.Equal(name, game.CityName(new(2, 0)));
        Assert.NotEqual(name, game.CityName(new(6, 0)));
        var loaded = GameSave.TryDeserialize(GameSave.Serialize(game))!;
        Assert.Equal((Blue, name), (loaded[new(2, 0)].CityFounder, loaded.CityName(new(2, 0))));
    }

    [Fact]
    public void The_first_city_of_a_civilization_is_its_capital_and_the_next_are_drawn_from_the_rest()
    {
        var game = Table();
        HexCoord[] more = [new(0, 0), new(2, 0), new(4, 0), new(6, 0), new(0, 4), new(2, 4)];

        Settle(game, Blue, more);

        var names = more.Prepend(BlueCity).Select(game.CityName).ToList();
        Assert.Equal("Rzym", names[0]);
        Assert.Equal(7, names.Distinct().Count());
        Assert.All(names, name => Assert.Contains(name, Civilization.Rome.CityNames()));
        Assert.Equal("M1", game.CityName(RedCity));
        // the same after saving and loading
        var loaded = GameSave.TryDeserialize(GameSave.Serialize(game))!;
        Assert.Equal(names, more.Prepend(BlueCity).Select(loaded.CityName));
    }

    [Fact]
    public void A_lost_name_goes_to_the_next_city_founded()
    {
        var game = Table();
        Settle(game, Blue, new(2, 0), new(4, 0));
        var second = game.CityName(new(2, 0));
        var third = game.CityName(new(4, 0));

        Assert.True(game.ClearHex(new(2, 0)));
        Settle(game, Blue, new HexCoord(6, 0));

        Assert.Equal(second, game.CityName(new(6, 0)));
        Assert.Equal(third, game.CityName(new(4, 0)));
    }

    [Fact]
    public void Past_the_last_name_it_is_numbers()
    {
        var game = Table(limited: false);
        var fields = game.Hexes.Select(h => h.Coord).Where(c => c != BlueCity && c != RedCity).Take(14).ToArray();

        Settle(game, Blue, fields);

        Assert.Equal("M15", game.CityName(fields[^1]));
    }

    [Fact]
    public void Another_game_draws_other_names()
    {
        var drawn = Enumerable.Range(0, 8).Select(_ =>
        {
            var game = Table();
            Settle(game, Blue, new HexCoord(2, 0), new HexCoord(4, 0));
            return $"{game.CityName(new(2, 0))} {game.CityName(new(4, 0))}";
        });

        Assert.True(drawn.Distinct().Count() > 1);
    }
}
