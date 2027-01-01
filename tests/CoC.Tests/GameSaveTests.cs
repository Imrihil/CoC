using CoC.Game;
using Microsoft.Extensions.Logging.Abstractions;

namespace CoC.Tests;

public sealed class GameSaveTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("coc-tests-").FullName;

    private string SavePath => Path.Combine(_folder, "saves", "game.json");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private GameStore Store() => new(SavePath, NullLogger<GameStore>.Instance);

    [Fact]
    public void Save_restores_the_whole_table()
    {
        var game = new GameState(6, 4);
        var city = new HexCoord(1, 1);
        var sea = new HexCoord(2, 1);
        // with this corner and the opposite one painted there is nothing to trim
        game.Paint(new HexCoord(0, 0), Terrain.Water);
        game.Paint(city, Terrain.Mountains);
        game.Paint(new HexCoord(5, 3), Terrain.Forest);
        game.Paint(sea, Terrain.Water);
        game.Paint(new HexCoord(2, 2), Terrain.Plain);
        game.Play();
        game.Reveal(sea);
        // two more settlements, so that the city may hold a building and a wonder
        foreach (var settled in new[] { city, new HexCoord(5, 3), new HexCoord(2, 2) })
        {
            game.Reveal(settled);
            Assert.True(game.ToggleCityElement(settled, CityElement.Settlement, PlayerColor.Red));
        }

        Assert.True(game.ToggleAdvance(PlayerColor.Yellow, Advance.Fishing));
        Assert.True(game.ToggleCityElement(city, CityElement.Port, PlayerColor.Yellow));
        foreach (var advance in new[] { Advance.Engineering, Advance.Fishing, Advance.Cartography })
        {
            Assert.True(game.ToggleAdvance(PlayerColor.Red, advance));
        }

        Assert.True(game.SetMood(city, Mood.Happy));
        Assert.True(game.ToggleWonder(city, Wonder.Lighthouse, PlayerColor.Red));
        game.SetMood(city, Mood.Angry);
        game.SetBarren(city, true);
        game.AddUnit(city, PlayerColor.Barbarians, UnitType.Infantry);
        game.AddUnit(city, PlayerColor.Barbarians, UnitType.Infantry);
        game.AddUnit(sea, PlayerColor.Purple, UnitType.Ship);

        var restored = GameSave.TryDeserialize(GameSave.Serialize(game))!;

        Assert.Equal((6, 4, GamePhase.Play), (restored.Width, restored.Height, restored.Phase));
        Assert.Equal(Terrain.Forest, restored[new HexCoord(5, 3)].Terrain);
        Assert.Equal(game[city].CityElements, restored[city].CityElements);
        Assert.Equal(game[city].Units, restored[city].Units);
        Assert.Equal(game[city].Wonders, restored[city].Wonders);
        Assert.Equal((Terrain.Mountains, Mood.Angry, true), (restored[city].Terrain, restored[city].Mood, restored[city].IsBarren));
        Assert.Equal(game[sea].Units, restored[sea].Units);
        Assert.Equal(GameSave.Serialize(game), GameSave.Serialize(restored));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("""{"version":99,"phase":"Play","width":5,"height":5,"fields":[]}""")]
    [InlineData("""{"version":5,"phase":"Play","width":5000,"height":5,"fields":[]}""")]
    [InlineData("""{"version":5,"phase":"Play","width":5,"height":5,"fields":null}""")]
    public void Unreadable_text_is_rejected(string json) => Assert.Null(GameSave.TryDeserialize(json));

    [Theory]
    [InlineData("Plain", "Ship", true)]
    [InlineData("Water", "Ship", false)]
    public void Save_cannot_bring_in_a_ship_on_land(string terrain, string unit, bool rejected)
    {
        var json = $$"""
            {"version":5,"phase":"Play","width":5,"height":5,"fields":[
              {"column":1,"row":1,"terrain":"{{terrain}}","mood":"None","barren":false,"wonder":null,
               "cityElements":[],"units":[{"type":"{{unit}}","color":"Red","count":1}]}]}
            """;

        Assert.Equal(rejected, GameSave.TryDeserialize(json) is null);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Save_keeps_the_limited_pieces_switch(bool limited)
    {
        var game = new GameState(5, 5);
        game.SetLimitedPieces(limited);
        game.Play();

        Assert.Equal(limited, GameSave.TryDeserialize(GameSave.Serialize(game))!.LimitedPieces);
    }

    [Fact]
    public void What_a_save_leaves_out_is_no_field()
    {
        var game = GameSave.TryDeserialize("""{"version":5,"phase":"Play","width":5,"height":5,"fields":[]}""")!;

        Assert.All(game.Hexes, h => Assert.False(h.IsField));
    }

    [Fact]
    public void A_save_of_a_format_long_gone_is_rejected() =>
        Assert.Null(GameSave.TryDeserialize("""{"version":3,"phase":"Play","width":5,"height":5,"fields":[]}"""));

    [Fact]
    public void Fog_saved_over_what_is_no_field_any_more_is_forgotten()
    {
        // as saved while the positions without a field were deep water, fogged like the rest
        const string json = """
            {"version":5,"phase":"Play","width":5,"height":5,"fields":[
              {"column":0,"row":0,"terrain":"Water","mood":"None","barren":false,"wonder":null,"cityElements":[],"units":[]},
              {"column":4,"row":4,"terrain":"Plain","mood":"None","barren":false,"wonder":null,"cityElements":[],"units":[]}],
             "hidden":[{"column":2,"row":0},{"column":4,"row":4}]}
            """;

        var game = GameSave.TryDeserialize(json)!;

        Assert.False(game[new HexCoord(2, 0)].IsHidden);
        Assert.True(game[new HexCoord(4, 4)].IsHidden);
    }

    [Fact]
    public void Resources_and_tokens_are_saved_and_a_negative_amount_is_refused()
    {
        var game = new GameState(5, 5);
        game.Paint(new HexCoord(2, 2), Terrain.Plain);
        game.Play();
        game.ChangeAmount(PlayerColor.Blue, Resource.Food, -2);
        game.ChangeAmount(PlayerColor.Red, Resource.CultureToken, 12);

        var json = GameSave.Serialize(game);
        var loaded = GameSave.TryDeserialize(json)!;

        Assert.Equal(0, loaded.Amount(PlayerColor.Blue, Resource.Food));
        Assert.Equal(12, loaded.Amount(PlayerColor.Red, Resource.CultureToken));
        // what was never touched is what one starts with
        Assert.Equal(2, loaded.Amount(PlayerColor.Red, Resource.Food));
        Assert.Null(GameSave.TryDeserialize(json.Replace("\"amount\":12", "\"amount\":-1")));
    }

    [Fact]
    public void A_game_saved_with_empty_margins_opens_trimmed()
    {
        const string json = """
            {"version":5,"phase":"Play","width":10,"height":8,"fields":[
              {"column":4,"row":4,"terrain":"Plain","mood":"None","barren":false,"wonder":null,
               "cityElements":[],"units":[{"type":"Settler","color":"Red","count":1}]},
              {"column":7,"row":6,"terrain":"Water","mood":"None","barren":false,"wonder":null,"cityElements":[],"units":[]}],
             "hidden":[{"column":7,"row":6}]}
            """;

        var game = GameSave.TryDeserialize(json)!;

        Assert.Equal((4, 3), (game.Width, game.Height));
        Assert.Single(game[new HexCoord(0, 0)].Units);
        Assert.True(game[new HexCoord(3, 2)].IsHidden);
    }

    [Fact]
    public void Save_cannot_bring_in_a_unit_where_there_is_no_field()
    {
        const string json = """
            {"version":5,"phase":"Play","width":5,"height":5,"fields":[
              {"column":1,"row":1,"terrain":"None","mood":"None","barren":false,"wonder":null,
               "cityElements":[],"units":[{"type":"Ship","color":"Red","count":1}]}]}
            """;

        Assert.Null(GameSave.TryDeserialize(json));
    }

    [Fact]
    public void Starting_fields_and_set_of_a_map_being_drawn_are_saved()
    {
        var game = Store().Load();
        var moved = game.Hexes.First(h => h.IsField && !h.IsStartTile).Coord;
        game.Paint(moved, Terrain.Plain);
        game.ToggleStartField(moved, PlayerColor.Red);
        game.ToggleStartField(game.StartFields(PlayerColor.Blue)[0], PlayerColor.Blue);
        game.SetStartingSet(new StartingSet(Settlers: 0, Infantry: 0, Cavalry: 1, Elephants: 2));

        var loaded = Store().Load();

        Assert.Equal(GamePhase.MapSetup, loaded.Phase);
        Assert.Equal(game.StartingSet, loaded.StartingSet);
        Assert.Equal(2, loaded.StartFields(PlayerColor.Red).Count);
        Assert.Equal(game.StartFields(PlayerColor.Red), loaded.StartFields(PlayerColor.Red));
        Assert.Equal(game.Players, loaded.Players);
        Assert.DoesNotContain(PlayerColor.Blue, loaded.Players);
        Assert.Equal(game[moved].CityElements, loaded[moved].CityElements);
        Assert.Equal(game[moved].Units, loaded[moved].Units);
        Assert.Equal(Mood.Happy, loaded[moved].Mood);
        Assert.Equal(game.Hexes.Select(h => h.IsStartTile), loaded.Hexes.Select(h => h.IsStartTile));
    }

    [Theory]
    [InlineData(""" "terrain":"Plain","wonders":[{"type":"Wall","color":"Red"}],"cityElements":[],"units":[] """)]
    [InlineData(""" "terrain":"Plain","wonder":null,"cityElements":[],"units":[{"type":"Infantry","color":"Red","count":1}] """)]
    [InlineData(""" "terrain":"Water","wonder":null,"cityElements":[],"units":[{"type":"Settler","color":"Red","count":1}] """)]
    public void A_map_being_drawn_holds_starting_pieces_only(string body)
    {
        var json = $$"""
            {"version":5,"phase":"MapSetup","width":5,"height":5,"fields":[
              {"column":1,"row":1,"mood":"None","barren":false,{{body}}}]}
            """;

        Assert.Null(GameSave.TryDeserialize(json));
    }

    [Fact]
    public void Save_keeps_who_plays()
    {
        var game = new GameState(5, 5);
        foreach (var color in new[] { PlayerColor.Red, PlayerColor.Purple, PlayerColor.Yellow })
        {
            var at = new HexCoord((int)color, 0);
            game.Paint(at, Terrain.Plain);
            game.ToggleStartField(at, color);
        }

        game.Play();

        var restored = GameSave.TryDeserialize(GameSave.Serialize(game))!;
        Assert.Equal([PlayerColor.Red, PlayerColor.Purple, PlayerColor.Yellow], restored.Players);
    }

    [Fact]
    public void Infantry_alone_on_a_starting_field_gets_a_settlement()
    {
        // an earlier version allowed such a set
        const string json = """
            {"version":5,"phase":"MapSetup","width":5,"height":5,"fields":[],
             "startingSet":{"settlement":false,"settlers":0,"infantry":2}}
            """;

        Assert.Equal(new StartingSet(true, 0, 2), GameSave.TryDeserialize(json)!.StartingSet);
    }

    [Fact]
    public void Several_settlers_on_a_starting_field_become_one()
    {
        // an earlier version allowed up to four
        const string json = """
            {"version":5,"phase":"MapSetup","width":5,"height":5,"fields":[],
             "startingSet":{"settlement":false,"settlers":3,"infantry":2}}
            """;

        Assert.Equal(new StartingSet(false, 1, 2), GameSave.TryDeserialize(json)!.StartingSet);
    }

    [Fact]
    public void Save_keeps_the_turn_of_the_map_in_both_steps()
    {
        var game = GameState.Standard();
        game.Rotate(1);
        Assert.Equal(1, GameSave.TryDeserialize(GameSave.Serialize(game))!.Turns);

        game.AcceptMap();
        Assert.Equal(1, GameSave.TryDeserialize(GameSave.Serialize(game))!.Turns);
    }

    [Fact]
    public void Save_keeps_the_order_of_the_starting_fields()
    {
        var game = new GameState(7, 7);
        var fields = Enumerable.Range(0, 6).Select(column => new HexCoord(5 - column, 3)).ToList();
        foreach (var at in fields)
        {
            game.Paint(at, Terrain.Plain);
            game.ToggleStartField(at, PlayerColor.Blue);
        }

        var loaded = GameSave.TryDeserialize(GameSave.Serialize(game))!;

        Assert.Equal(fields, loaded.StartFields(PlayerColor.Blue));
        // the fifth and sixth came after the four settlers were gone
        Assert.DoesNotContain(loaded[fields[4]].Units.Keys, unit => unit.Type == UnitType.Settler);
        Assert.Single(loaded[fields[3]].Units.Keys, unit => unit.Type == UnitType.Settler);
    }

    [Fact]
    public void Save_keeps_the_fog()
    {
        var game = new GameState(5, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        game.Play();
        game.Reveal(new HexCoord(2, 3));
        var seen = game.Hexes.Where(h => !h.IsHidden).Select(h => h.Coord).ToList();

        var restored = GameSave.TryDeserialize(GameSave.Serialize(game))!;

        Assert.Equal(4, seen.Count);
        Assert.Equal(seen, restored.Hexes.Where(h => !h.IsHidden).Select(h => h.Coord));
    }

    [Fact]
    public void Save_made_under_looser_limits_still_loads_as_it_was()
    {
        const string json = """
            {"version":5,"phase":"Play","width":5,"height":5,"fields":[
              {"column":1,"row":1,"terrain":"Plain","mood":"None","barren":false,
               "wonders":[{"type":"Wall","color":"Barbarians"}],
               "cityElements":[{"type":"Fortress","color":"Barbarians"}],
               "units":[{"type":"Infantry","color":"Red","count":9},{"type":"Settler","color":"Barbarians","count":1}]},
              {"column":2,"row":1,"terrain":"Wasteland","mood":"None","barren":true,"wonder":null,
               "cityElements":[],"units":[{"type":"Leader","color":"Red","count":2}]},
              {"column":0,"row":0,"terrain":"Water","mood":"None","barren":false,"cityElements":[],"units":[]},
              {"column":4,"row":4,"terrain":"Water","mood":"None","barren":false,"cityElements":[],"units":[]}]}
            """;

        var game = GameSave.TryDeserialize(json)!;
        var city = new HexCoord(1, 1);

        Assert.Equal(PlayerColor.Barbarians, game[city].CityElements[CityElement.Fortress]);
        Assert.Equal(Wonder.Wall, Assert.Single(game[city].Wonders).Type);
        Assert.Equal(9, game[city].Units[(PlayerColor.Red, UnitType.Infantry)]);
        Assert.True(game[new HexCoord(2, 1)].IsBarren);
        // what breaks the limits can be taken off
        Assert.True(game.ToggleCityElement(city, CityElement.Fortress, PlayerColor.Barbarians));
        Assert.True(game.ToggleWonder(city, Wonder.Wall, PlayerColor.Barbarians));
        Assert.True(game.RemoveUnit(city, PlayerColor.Red, UnitType.Infantry));
        Assert.True(game.SetBarren(new HexCoord(2, 1), false));
    }

    [Theory]
    [InlineData(""" "terrain":"Water","barren":true,"wonder":null,"cityElements":[] """)]
    [InlineData(""" "terrain":"Plain","barren":false,"wonder":null,"cityElements":[{"type":"Port","color":"Red"},{"type":"Port","color":"Blue"}] """)]
    public void Save_describing_an_impossible_field_is_rejected(string body)
    {
        var json = $$"""
            {"version":5,"phase":"Play","width":5,"height":5,"fields":[
              {"column":1,"row":1,"mood":"None","units":[],{{body}}}]}
            """;

        Assert.Null(GameSave.TryDeserialize(json));
    }

    [Fact]
    public void Every_change_is_there_after_loading_again()
    {
        var game = Store().Load();
        Assert.False(File.Exists(SavePath));

        game.Resize(8, 7);
        // fields in two opposite corners, so that accepting the map trims nothing
        game.Paint(new HexCoord(0, 0), Terrain.Water);
        game.Paint(new HexCoord(7, 6), Terrain.Water);
        game.Paint(new HexCoord(2, 2), Terrain.Wasteland);
        Assert.Equal(Terrain.Wasteland, Store().Load()[new HexCoord(2, 2)].Terrain);

        game.Play();
        Assert.Equal(GamePhase.Play, Store().Load().Phase);

        game.Reveal(new HexCoord(2, 2));
        Assert.False(Store().Load()[new HexCoord(2, 2)].IsHidden);

        game.AddUnit(new HexCoord(2, 2), PlayerColor.Blue, UnitType.Settler);
        Assert.Single(Store().Load()[new HexCoord(2, 2)].Units);

        game.Reset();
        var afterReset = Store().Load();
        // cutting the map down left two players, so starting over gives the table for two
        Assert.Equal((8, 7, GamePhase.MapSetup), (afterReset.Width, afterReset.Height, afterReset.Phase));
        Assert.True(afterReset.CanAcceptMap);
    }

    [Fact]
    public void Settlers_over_the_limit_are_left_out_of_a_loaded_game()
    {
        const string json = """
            {"version":5,"phase":"Play","width":5,"height":5,"limitedPieces":false,"fields":[
              {"column":1,"row":1,"terrain":"Plain","mood":"None","barren":false,"wonder":null,"cityElements":[],
               "units":[{"type":"Settler","color":"Blue","count":26},{"type":"Infantry","color":"Blue","count":3}]}]}
            """;

        // found by its pieces: a game in play is trimmed to its fields as it opens
        var units = GameSave.TryDeserialize(json)!.Hexes.Single(hex => hex.Units.Count > 0).Units;

        Assert.Equal(GameState.SettlerLimit, units[(PlayerColor.Blue, UnitType.Settler)]);
        Assert.Equal(3, units[(PlayerColor.Blue, UnitType.Infantry)]);
    }

    [Fact]
    public void Another_game_leaves_the_first_one_alone()
    {
        var store = Store();
        var first = store.Load();
        first.Paint(new HexCoord(1, 1), Terrain.Forest);
        Assert.Equal("game", store.CurrentName);

        var second = store.Create("druga gra")!;
        second.Paint(new HexCoord(1, 1), Terrain.Plain);

        Assert.Equal(["druga gra", "game"], store.Names());
        // what was opened last is what opens next
        Assert.Equal("druga gra", Store().CurrentName);
        Assert.Equal(Terrain.Plain, Store().Load()[new HexCoord(1, 1)].Terrain);
        Assert.Equal(Terrain.Forest, store.Open("game")![new HexCoord(1, 1)].Terrain);
        Assert.Equal("game", store.CurrentName);
    }

    [Fact]
    public void A_saved_game_can_be_deleted_unless_it_is_the_open_one()
    {
        var store = Store();
        store.Load().Paint(new HexCoord(1, 1), Terrain.Forest);
        store.Create("druga")!.Paint(new HexCoord(1, 1), Terrain.Plain);

        Assert.False(store.Delete("druga", "druga"));
        Assert.False(store.Delete("nie ma takiej", "druga"));
        Assert.False(store.Delete(@"..\game", "druga"));
        Assert.True(store.Delete("game", "druga"));

        Assert.Equal(["druga"], store.Names());
        Assert.Null(store.Open("game"));
        Assert.Equal("druga", store.CurrentName);
    }

    [Fact]
    public void Saving_as_goes_on_under_the_new_name()
    {
        var store = Store();
        var game = store.Load();
        game.Paint(new HexCoord(1, 1), Terrain.Forest);

        var copy = store.Copy(game, "kopia")!;
        copy.Paint(new HexCoord(1, 1), Terrain.Plain);

        Assert.Equal("kopia", store.CurrentName);
        Assert.Equal(Terrain.Plain, store.Open("kopia")![new HexCoord(1, 1)].Terrain);
        Assert.Equal(Terrain.Forest, store.Open("game")![new HexCoord(1, 1)].Terrain);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("a/b")]
    [InlineData(@"..\game")]
    [InlineData("..")]
    [InlineData("co?")]
    [InlineData("nul")]
    [InlineData("COM1.x")]
    [InlineData("game.unreadable-1")]
    public void A_name_that_would_not_do_as_a_file_is_refused(string name)
    {
        var store = Store();

        Assert.False(GameStore.IsValidName(name));
        Assert.Null(store.Create(name));
        Assert.Null(store.Open(name));
    }

    [Fact]
    public void A_game_is_never_written_over_another_and_an_unreadable_one_stays_where_it_is()
    {
        var store = Store();
        store.Create("druga")!.Paint(new HexCoord(1, 1), Terrain.Forest);

        Assert.Null(store.Create("druga"));
        Assert.Null(store.Copy(GameState.Standard(), "druga"));
        Assert.Equal(Terrain.Forest, store.Open("druga")![new HexCoord(1, 1)].Terrain);

        var broken = Path.Combine(_folder, "saves", "zepsuta.json");
        File.WriteAllText(broken, "broken");
        Assert.Null(store.Open("zepsuta"));
        Assert.Equal("broken", File.ReadAllText(broken));
    }

    [Fact]
    public void Unreadable_save_is_kept_aside_and_a_new_game_starts()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SavePath)!);
        File.WriteAllText(SavePath, "broken");
        var store = Store();

        var game = store.Load();

        Assert.Equal(GamePhase.MapSetup, game.Phase);
        Assert.False(File.Exists(SavePath));
        Assert.Equal("broken", File.ReadAllText(store.UnreadableCopy!));
    }
}
