using CoC.Game;

namespace CoC.Tests;

public class AdvanceTests
{
    private static GameState Playing()
    {
        var game = GameState.Standard();
        // sea in place of the forest beside where red starts, so that a port can be built there
        var start = Assert.Single(game.StartFields(PlayerColor.Red));
        game.Paint(start.Neighbours().Single(at => game.Contains(at) && game[at].Terrain == Terrain.Forest),
            Terrain.Water);
        Assert.True(game.AcceptMap());
        return game;
    }

    private static void Take(GameState game, params Advance[] advances)
    {
        foreach (var advance in advances)
        {
            Assert.True(game.ToggleAdvance(PlayerColor.Red, advance), $"{advance} was refused");
        }
    }

    [Fact]
    public void Twelve_groups_of_four()
    {
        var groups = Enum.GetValues<AdvanceGroup>();

        Assert.Equal(12, groups.Length);
        Assert.Equal(Enum.GetValues<Advance>(), groups.SelectMany(group => group.All()));
        Assert.All(Enum.GetValues<Advance>(), advance => Assert.Contains(advance, advance.Group().All()));
        Assert.Equal(Advance.Mining, AdvanceGroup.Construction.Top());
        Assert.Equal(Advance.Voting, AdvanceGroup.Democracy.Top());
        Assert.Equal(Advance.Dogma, AdvanceGroup.Theocracy.Top());
    }

    [Fact]
    public void Everybody_starts_with_farming_and_mining()
    {
        var game = Playing();

        foreach (var color in game.Players)
        {
            Assert.Equal([Advance.Farming, Advance.Mining],
                Enum.GetValues<Advance>().Where(advance => game.HasAdvance(color, advance)));
        }

        Assert.False(game.HasAdvance(PlayerColor.Barbarians, Advance.Farming));
    }

    [Fact]
    public void There_is_nothing_to_mark_before_play_or_for_the_barbarians()
    {
        var drawing = GameState.Standard();
        Assert.Equal(AdvanceRefusal.NotHere, drawing.CheckToggleAdvance(PlayerColor.Red, Advance.Farming));
        Assert.False(drawing.HasAdvance(PlayerColor.Red, Advance.Farming));

        Assert.False(Playing().ToggleAdvance(PlayerColor.Barbarians, Advance.Farming));
    }

    [Fact]
    public void A_group_is_opened_by_its_first_advance()
    {
        var game = Playing();
        Assert.Equal(AdvanceRefusal.NeedsTopAdvance, game.CheckToggleAdvance(PlayerColor.Red, Advance.Navigation));

        Take(game, Advance.Fishing, Advance.Cartography);

        Assert.Equal(2, game.AdvanceCount(PlayerColor.Red, AdvanceGroup.Seafaring));
        Assert.Equal(0, game.AdvanceCount(PlayerColor.Blue, AdvanceGroup.Seafaring));
    }

    [Fact]
    public void The_first_advance_stays_while_others_of_its_group_are_marked()
    {
        var game = Playing();
        Take(game, Advance.Fishing, Advance.Navigation);
        Assert.Equal(AdvanceRefusal.GroupInUse, game.CheckToggleAdvance(PlayerColor.Red, Advance.Fishing));

        Take(game, Advance.Navigation, Advance.Fishing);

        Assert.Equal(0, game.AdvanceCount(PlayerColor.Red, AdvanceGroup.Seafaring));
    }

    [Theory]
    [InlineData(Advance.Voting, Advance.Writing, Advance.Philosophy)]
    [InlineData(Advance.Nationalism, Advance.Tactics, Advance.Draft)]
    [InlineData(Advance.Dogma, Advance.Myths, Advance.StateReligion)]
    public void A_government_asks_for_an_advance(Advance government, Advance top, Advance needed)
    {
        var game = Playing();
        Assert.Equal(AdvanceRefusal.NeedsRequirement, game.CheckToggleAdvance(PlayerColor.Red, government));

        Take(game, top, needed, government);

        Assert.Equal(AdvanceRefusal.GovernmentInUse, game.CheckToggleAdvance(PlayerColor.Red, needed));
        Take(game, government, needed);
    }

    [Fact]
    public void Taking_up_another_government_gives_up_the_old_one()
    {
        var game = Playing();
        Take(game, Advance.Writing, Advance.Philosophy, Advance.Tactics, Advance.Draft, Advance.Voting,
            Advance.FreeEconomy);

        // only its first advance can start the new one
        Assert.Equal(AdvanceRefusal.NeedsTopAdvance,
            game.CheckToggleAdvance(PlayerColor.Red, Advance.Totalitarianism));
        Assert.Equal([Advance.Voting, Advance.FreeEconomy],
            game.GivenUpFor(PlayerColor.Red, Advance.Nationalism));

        Take(game, Advance.Nationalism);

        Assert.Equal(0, game.AdvanceCount(PlayerColor.Red, AdvanceGroup.Democracy));
        Assert.Equal(1, game.AdvanceCount(PlayerColor.Red, AdvanceGroup.Autocracy));
        // nothing outside the governments goes
        Assert.True(game.HasAdvance(PlayerColor.Red, Advance.Philosophy));
        Assert.Empty(game.GivenUpFor(PlayerColor.Red, Advance.Totalitarianism));
    }

    [Fact]
    public void A_government_held_whole_moves_over_whole()
    {
        var game = Playing();
        Take(game, Advance.Writing, Advance.Philosophy, Advance.Tactics, Advance.Draft);
        Take(game, [.. AdvanceGroup.Democracy.All()]);

        // any advance of another one will do, but its requirement still holds
        Assert.Equal(AdvanceRefusal.NeedsRequirement, game.CheckToggleAdvance(PlayerColor.Red, Advance.Devotion));
        Assert.True(game.TradesWholeGovernment(PlayerColor.Red, Advance.Totalitarianism));
        Take(game, Advance.Totalitarianism);

        Assert.Equal(0, game.AdvanceCount(PlayerColor.Red, AdvanceGroup.Democracy));
        Assert.Equal(4, game.AdvanceCount(PlayerColor.Red, AdvanceGroup.Autocracy));
        Assert.True(game.HasAdvance(PlayerColor.Red, Advance.Philosophy));

        // and back again, from its last one
        Take(game, Advance.FreeEconomy);
        Assert.Equal(4, game.AdvanceCount(PlayerColor.Red, AdvanceGroup.Democracy));
        Assert.Equal(0, game.AdvanceCount(PlayerColor.Red, AdvanceGroup.Autocracy));
    }

    [Fact]
    public void Another_government_still_asks_for_its_advance()
    {
        var game = Playing();
        Take(game, Advance.Writing, Advance.Philosophy, Advance.Voting);

        Assert.False(game.ToggleAdvance(PlayerColor.Red, Advance.Nationalism));

        Assert.True(game.HasAdvance(PlayerColor.Red, Advance.Voting));
    }

    [Fact]
    public void A_locked_building_or_wonder_names_the_advance_still_missing()
    {
        var game = Playing();
        var city = game.Hexes.First(h =>
            h.CityElements.TryGetValue(CityElement.Settlement, out var owner) && owner == PlayerColor.Red).Coord;

        // named although one settlement lets the city take no building anyway
        Assert.Equal(Advance.Fishing, game.MissingAdvance(city, CityElement.Port, PlayerColor.Red));
        Assert.Equal(Advance.Engineering, game.MissingAdvance(city, null, PlayerColor.Red));
        // a wonder's own advance goes before the one every wonder asks for
        Assert.Equal(Advance.Rituals, game.MissingAdvance(city, Wonder.Pyramid, PlayerColor.Red));

        Take(game, Advance.Fishing, Advance.Myths, Advance.Rituals);
        Assert.Null(game.MissingAdvance(city, CityElement.Port, PlayerColor.Red));
        Assert.Equal(Advance.Engineering, game.MissingAdvance(city, Wonder.Pyramid, PlayerColor.Red));

        // the mood does not hide it either
        Assert.True(game.SetMood(city, Mood.None));
        Assert.Equal(Advance.Engineering, game.MissingAdvance(city, null, PlayerColor.Red));

        Take(game, Advance.Engineering);
        Assert.Null(game.MissingAdvance(city, null, PlayerColor.Red));
        Assert.Null(game.MissingAdvance(city, Wonder.Pyramid, PlayerColor.Red));
        Assert.Equal(Wonder.Arena.Requirement(), game.MissingAdvance(city, Wonder.Arena, PlayerColor.Red));
    }

    [Fact]
    public void Everything_that_keeps_a_building_off_is_told_at_once()
    {
        var game = Playing();
        var city = game.Hexes.First(h =>
            h.CityElements.TryGetValue(CityElement.Settlement, out var owner) && owner == PlayerColor.Red).Coord;

        Assert.Equal([CityRefusal.NeedsAdvance, CityRefusal.CityTooBig],
            game.BuildingRefusals(city, CityElement.Port, PlayerColor.Red));
        Take(game, Advance.Fishing);
        Assert.Equal([CityRefusal.CityTooBig], game.BuildingRefusals(city, CityElement.Port, PlayerColor.Red));

        // a barbarian village takes no building, whatever else is missing
        var village = game.Hexes.First(h => game.CanBuild(h.Coord) && h.CityElements.Count == 0).Coord;
        Assert.True(game.ToggleCityElement(village, CityElement.Settlement, PlayerColor.Barbarians));
        Assert.Equal([CityRefusal.BarbarianCity],
            game.BuildingRefusals(village, CityElement.Temple, PlayerColor.Red));
        Assert.Empty(game.BuildingRefusals(village, CityElement.Settlement, PlayerColor.Red));
        Assert.Null(game.MissingAdvance(village, CityElement.Temple, PlayerColor.Red));
    }

    [Fact]
    public void Everything_that_keeps_a_wonder_off_is_told_at_once()
    {
        var game = Playing();
        var city = game.Hexes.First(h =>
            h.CityElements.TryGetValue(CityElement.Settlement, out var owner) && owner == PlayerColor.Red).Coord;
        Assert.True(game.SetMood(city, Mood.None));

        CityRefusal[] all = [CityRefusal.NeedsAdvance, CityRefusal.NotHappy, CityRefusal.CityTooBig];
        Assert.Equal(all, game.WonderRefusals(city, null, PlayerColor.Red));
        Assert.Equal(all, game.WonderRefusals(city, Wonder.Pyramid, PlayerColor.Red));

        var other = game.Hexes.First(h => game.CanBuild(h.Coord) && h.CityElements.Count == 0).Coord;
        Assert.True(game.ToggleCityElement(other, CityElement.Settlement, PlayerColor.Red));
        Take(game, Advance.Engineering);
        Assert.Equal([CityRefusal.NotHappy], game.WonderRefusals(city, null, PlayerColor.Red));
        // the wonder's own advance counts although the mood is what the game checks first
        Assert.Equal([CityRefusal.NeedsAdvance, CityRefusal.NotHappy],
            game.WonderRefusals(city, Wonder.Pyramid, PlayerColor.Red));

        // a field with no settlement is refused for that alone
        var empty = game.Hexes.First(h => game.CanBuild(h.Coord) && h.CityElements.Count == 0).Coord;
        Assert.Equal([CityRefusal.NeedsSettlement], game.WonderRefusals(empty, null, PlayerColor.Red));
    }

    [Fact]
    public void Buildings_and_wonders_stand_in_the_order_of_their_advances()
    {
        var buildings = Enum.GetValues<CityElement>().Select(element => element.Requirement()).OfType<Advance>().ToList();
        var wonders = Enum.GetValues<Wonder>().Select(wonder => wonder.Requirement()).ToList();

        Assert.Equal(buildings.Order(), buildings);
        Assert.Equal(wonders.Order(), wonders);
    }

    [Fact]
    public void Thirteen_advances_bring_mood_thirteen_culture_and_no_government_either()
    {
        var advances = Enum.GetValues<Advance>();

        Assert.Equal(13, advances.Count(advance => advance.Token() == Resource.MoodToken));
        Assert.Equal(13, advances.Count(advance => advance.Token() == Resource.CultureToken));
        Assert.All(advances.Where(advance => advance.Group().IsGovernment()), advance => Assert.Null(advance.Token()));
    }

    [Theory]
    [InlineData(Advance.Storage, Resource.MoodToken)]
    [InlineData(Advance.Writing, Resource.CultureToken)]
    public void A_token_comes_with_its_advance_and_goes_with_it(Advance advance, Resource token)
    {
        var game = Playing();

        Take(game, advance);
        Assert.Equal(1, game.Amount(PlayerColor.Red, token));
        Assert.Equal(0, game.Amount(PlayerColor.Blue, token));

        Take(game, advance);
        Assert.Equal(0, game.Amount(PlayerColor.Red, token));
    }

    [Fact]
    public void A_token_spent_already_is_not_taken_back()
    {
        var game = Playing();
        Take(game, Advance.Writing);
        Assert.True(game.ChangeAmount(PlayerColor.Red, Resource.CultureToken, -1));

        Take(game, Advance.Writing);

        Assert.Equal(0, game.Amount(PlayerColor.Red, Resource.CultureToken));
    }

    // where a player of the standard table has their settlement
    private static HexCoord City(GameState game, PlayerColor color) =>
        game.Hexes.First(hex => hex.CityElements.TryGetValue(CityElement.Settlement, out var owner) && owner == color)
            .Coord;

    // two more settlements, so that a city may grow
    private static void Grow(GameState game, PlayerColor color)
    {
        foreach (var hex in game.Hexes.Where(hex => hex.IsLand && hex.IsEmpty).Take(2).ToList())
        {
            game.Reveal(hex.Coord);
            Assert.True(game.ToggleCityElement(hex.Coord, CityElement.Settlement, color));
        }
    }

    [Theory]
    [InlineData(CityElement.Port, Advance.Fishing)]
    [InlineData(CityElement.Temple, Advance.Myths)]
    [InlineData(CityElement.Fortress, Advance.Tactics)]
    [InlineData(CityElement.Academy, Advance.Writing)]
    [InlineData(CityElement.Obelisk, Advance.Arts)]
    [InlineData(CityElement.Market, Advance.Bartering)]
    [InlineData(CityElement.Observatory, Advance.Math)]
    public void A_building_asks_for_its_advance(CityElement building, Advance needed)
    {
        var game = Playing();
        // the starting city, which is by the sea, so that a port can stand in it
        var city = City(game, PlayerColor.Red);
        Grow(game, PlayerColor.Red);
        Assert.Equal(CityRefusal.NeedsAdvance, game.CheckToggleCityElement(city, building, PlayerColor.Red));

        Take(game, needed);

        Assert.True(game.ToggleCityElement(city, building, PlayerColor.Red));

        // without the advance the building stays, and can be taken off
        Take(game, needed);
        Assert.True(game.ToggleCityElement(city, building, PlayerColor.Red));
    }

    [Fact]
    public void Taking_over_a_building_asks_for_no_advance()
    {
        var game = Playing();
        Grow(game, PlayerColor.Red);
        var city = City(game, PlayerColor.Red);
        Take(game, Advance.Writing);
        Assert.True(game.ToggleCityElement(city, CityElement.Academy, PlayerColor.Red));

        // cultural influence: Blue, who cannot write, gets the academy
        Assert.True(game.ToggleCityElement(city, CityElement.Academy, PlayerColor.Blue));

        Assert.Equal(PlayerColor.Blue, game[city].CityElements[CityElement.Academy]);
    }

    // the advance, after the one that opens its group
    private static void Learn(GameState game, Advance advance)
    {
        var top = advance.Group().Top();
        if (!game.HasAdvance(PlayerColor.Red, top))
        {
            Take(game, top);
        }

        if (advance != top)
        {
            Take(game, advance);
        }
    }

    [Theory]
    [InlineData(Wonder.Arena, Advance.Sports)]
    [InlineData(Wonder.Mausoleum, Advance.Priesthood)]
    [InlineData(Wonder.Gardens, Advance.Irrigation)]
    [InlineData(Wonder.Pyramid, Advance.Rituals)]
    [InlineData(Wonder.Library, Advance.Philosophy)]
    [InlineData(Wonder.Statue, Advance.Monuments)]
    [InlineData(Wonder.Lighthouse, Advance.Cartography)]
    [InlineData(Wonder.Wall, Advance.SiegeCraft)]
    public void A_wonder_asks_for_engineering_and_an_advance_of_its_own(Wonder wonder, Advance needed)
    {
        var game = Playing();
        // the starting city, which is happy: found before the others are put up
        var city = City(game, PlayerColor.Red);
        Grow(game, PlayerColor.Red);

        Learn(game, needed);
        Assert.Equal(CityRefusal.NeedsAdvance, game.CheckRaiseWonder(city, PlayerColor.Red));
        Assert.False(game.ToggleWonder(city, wonder, PlayerColor.Red));

        Learn(game, Advance.Engineering);
        Take(game, needed);
        Assert.Equal(CityRefusal.None, game.CheckRaiseWonder(city, PlayerColor.Red));
        Assert.Equal(CityRefusal.NeedsAdvance, game.CheckToggleWonder(city, wonder, PlayerColor.Red));

        Take(game, needed);
        Assert.True(game.ToggleWonder(city, wonder, PlayerColor.Red));
    }

    [Fact]
    public void A_wonder_goes_up_only_in_a_happy_city_and_stays_when_the_mood_drops()
    {
        var game = Playing();
        // the starting city, which is happy: found before the others are put up
        var city = City(game, PlayerColor.Red);
        Grow(game, PlayerColor.Red);
        Learn(game, Advance.Engineering);
        Learn(game, Advance.SiegeCraft);

        foreach (var mood in new[] { Mood.None, Mood.Angry })
        {
            Assert.True(game.SetMood(city, mood));
            Assert.Equal(CityRefusal.NotHappy, game.CheckToggleWonder(city, Wonder.Wall, PlayerColor.Red));
        }

        Assert.True(game.SetMood(city, Mood.Happy));
        Assert.True(game.ToggleWonder(city, Wonder.Wall, PlayerColor.Red));
        Assert.True(game.SetMood(city, Mood.Angry));
        Assert.Equal(Wonder.Wall, Assert.Single(game[city].Wonders).Type);
        Assert.True(game.ToggleWonder(city, Wonder.Wall, PlayerColor.Red));
    }

    [Fact]
    public void Taking_over_a_wonder_asks_for_nothing()
    {
        var game = Playing();
        // the starting city, which is happy: found before the others are put up
        var city = City(game, PlayerColor.Red);
        Grow(game, PlayerColor.Red);
        Learn(game, Advance.Engineering);
        Learn(game, Advance.SiegeCraft);
        Assert.True(game.ToggleWonder(city, Wonder.Wall, PlayerColor.Red));
        Assert.True(game.SetMood(city, Mood.Angry));

        // Blue knows neither, and gets the wonder with the city
        Assert.True(game.ToggleWonder(city, Wonder.Wall, PlayerColor.Blue));

        // and remembers who built it, for the points
        Assert.Equal([new PlacedWonder(Wonder.Wall, PlayerColor.Blue, PlayerColor.Red)], game[city].Wonders);
    }

    [Fact]
    public void Marked_advances_are_saved()
    {
        var game = Playing();
        Take(game, Advance.Fishing, Advance.Navigation, Advance.Farming);

        var loaded = GameSave.TryDeserialize(GameSave.Serialize(game))!;

        Assert.False(loaded.HasAdvance(PlayerColor.Red, Advance.Farming));
        Assert.True(loaded.HasAdvance(PlayerColor.Red, Advance.Navigation));
        Assert.True(loaded.HasAdvance(PlayerColor.Blue, Advance.Farming));
        Assert.Equal(GameSave.Serialize(game), GameSave.Serialize(loaded));
    }

    [Fact]
    public void A_save_without_advances_gets_the_starting_ones()
    {
        const string json = """
            {"version":5,"phase":"Play","width":5,"height":5,"players":["Blue","Red"],"fields":[
              {"column":1,"row":1,"terrain":"Plain","mood":"None","barren":false,"wonder":null,"cityElements":[],"units":[]}]}
            """;

        var game = GameSave.TryDeserialize(json)!;

        Assert.True(game.HasAdvance(PlayerColor.Red, Advance.Farming));
        Assert.True(game.HasAdvance(PlayerColor.Blue, Advance.Mining));
        Assert.False(game.HasAdvance(PlayerColor.Yellow, Advance.Farming));
    }

    [Fact]
    public void Starting_over_forgets_the_advances()
    {
        var game = Playing();
        Take(game, Advance.Fishing);

        game.Reset();
        Assert.True(game.AcceptMap());

        Assert.False(game.HasAdvance(PlayerColor.Red, Advance.Fishing));
        Assert.True(game.HasAdvance(PlayerColor.Red, Advance.Farming));
    }
}
