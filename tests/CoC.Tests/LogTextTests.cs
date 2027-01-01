using System.Text.Json;
using System.Text.Json.Nodes;
using CoC.Game;

namespace CoC.Tests;

public class LogTextTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;

    private static readonly HexCoord BlueCity = new(1, 2);
    private static readonly HexCoord East = new(2, 2);

    // two cities on a strip of plains, and Blue with something in the history to tell
    private static GameState Played()
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(new HexCoord(7, 2), Red));
        // the draw of who starts is settled, so that it is Blue's turn
        Assert.True(game.AcceptMap(new First()));
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        Assert.True(game.RemoveUnit(BlueCity, Blue, UnitType.Settler));
        Assert.True(game.AddUnit(East, Blue, UnitType.Settler));
        Assert.True(game.FoundCity(East));
        return game;
    }

    private sealed class First : Random
    {
        public override int Next(int minValue, int maxValue) => 0;
    }

    private static LogText Reread(LogText text) =>
        JsonSerializer.Deserialize<LogText>(JsonSerializer.Serialize(text))!;

    [Fact]
    public void Every_kind_of_parameter_comes_back_as_it_was_saved()
    {
        var text = LogText.List(LogCode.Commas,
        [
            "M1", 3, 2.5m, LogText.Nothing, LogText.Verbatim("Stary wpis"), new LogText(LogCode.Starred, "Dobry Rok"),
            PlayerColor.Red, Advance.Fishing, AdvanceGroup.Education, CityElement.Academy, Wonder.Lighthouse,
            UnitType.Ship, Resource.Gold, Ability.Sports, BattleCard.HighMorale, IboAction.Recruit, CardKind.Wonder,
            CivPower.Codex, Leader.Caesar, Terrain.Forest, Heading.NorthEast,
        ]);

        var back = Reread(text);

        Assert.Equal(LogPolish.Of(text), LogPolish.Of(back));
        Assert.Equal(JsonSerializer.Serialize(text), JsonSerializer.Serialize(back));
    }

    [Fact]
    public void A_line_added_to_stays_one_flat_list_of_its_parts()
    {
        var line = LogText.Verbatim("a");
        foreach (var more in new[] { "b", "c" })
        {
            line = LogText.Concat(line, LogText.Verbatim(more), LogText.Nothing);
        }

        Assert.Equal(3, line.Args.Count);
        Assert.Equal("abc", LogPolish.Of(Reread(line)));
    }

    [Fact]
    public void Nothing_but_names_numbers_texts_and_listed_values_is_taken() =>
        Assert.Throws<ArgumentException>(() => new LogText(LogCode.Commas, new HexCoord(1, 1)));

    [Fact]
    public void A_line_is_saved_as_its_code_and_parameters_and_read_back_the_same()
    {
        var game = Played();

        var json = GameSave.Serialize(game);
        var loaded = GameSave.TryDeserialize(json)!;

        var last = JsonNode.Parse(json)!["turn"]!["log"]!.AsArray().Last()!;
        Assert.Equal("FoundsCity", (string?)last["text"]!["code"]);
        Assert.Equal("M2", (string?)last["text"]!["args"]![0]);
        Assert.Equal("Zakłada miasto M2", loaded.Log[^1].Text);
        Assert.Equal(game.Log.Select(line => (line.Text, line.Note)), loaded.Log.Select(line => (line.Text, line.Note)));
        Assert.Equal(json, GameSave.Serialize(loaded));
    }

    [Fact]
    public void A_save_from_before_the_codes_shows_its_history_as_it_stands()
    {
        var save = JsonNode.Parse(GameSave.Serialize(Played()))!;
        save["version"] = 4;
        var line = save["turn"]!["log"]!.AsArray().Last()!;
        line["text"] = "Realizuje cel *Dobry Rok*: +2 pkt";
        line["note"] = "Karta {Settler} – stary dopisek.";
        save["turn"]!["gifts"] = JsonNode.Parse(
            """[{"player":"Blue","why":"Stary dar","options":[{"resource":"Gold","by":1}]}]""");

        var loaded = GameSave.TryDeserialize(save.ToJsonString())!;

        Assert.Equal("Realizuje cel *Dobry Rok*: +2 pkt", loaded.Log[^1].Text);
        Assert.Equal("Karta {Settler} – stary dopisek.", loaded.Log[^1].Note);
        Assert.Equal("Stary dar", Assert.Single(loaded.Gifts).Why);

        // saved again, the old sentences are still sentences
        var again = JsonNode.Parse(GameSave.Serialize(loaded))!["turn"]!;
        Assert.Equal("Realizuje cel *Dobry Rok*: +2 pkt", (string?)again["log"]!.AsArray().Last()!["text"]);
        Assert.Equal("Stary dar", (string?)again["gifts"]![0]!["why"]);
    }

    [Theory]
    [InlineData("""{"code":"NoSuchCode"}""")]
    [InlineData("""{"code":"7"}""")]
    [InlineData("""{"code":"Colon","args":["M1"]}""")]
    [InlineData("""{"code":"Commas","args":[{"Advance":"NoSuchAdvance"}]}""")]
    [InlineData("""{"code":"Commas","args":[true]}""")]
    [InlineData("""{"code":"Commas","args":5}""")]
    [InlineData("5")]
    public void A_line_that_cannot_be_told_costs_neither_the_game_nor_itself(string line)
    {
        var save = JsonNode.Parse(GameSave.Serialize(Played()))!;
        save["turn"]!["log"]!.AsArray().Last()!["text"] = JsonNode.Parse(line);

        var loaded = GameSave.TryDeserialize(save.ToJsonString())!;

        Assert.Equal("(wpis, którego nie da się odczytać)", loaded.Log[^1].Text);

        // saved again, it is there as it was, for a version that can tell it
        var again = JsonNode.Parse(GameSave.Serialize(loaded))!["turn"]!["log"]!.AsArray().Last()!["text"];
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(line), again));
    }
}
