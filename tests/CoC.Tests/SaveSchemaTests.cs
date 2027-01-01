using System.Text.Json;
using CoC.Game;

namespace CoC.Tests;

/// <summary>
/// The saves kept in Fixtures were written by an earlier build and are not to be written anew to make a test pass: a
/// property renamed or dropped loses what a game in progress holds, and an enum value renamed makes it unreadable.
/// Where that is meant, the file is put right by hand.
/// </summary>
public class SaveSchemaTests
{
    private static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    [Theory]
    [InlineData("midgame.json")]
    // every property of a turn filled in, whether or not a game could stand like that
    [InlineData("every-field.json")]
    public void Nothing_kept_in_a_save_is_lost_on_loading(string name)
    {
        var saved = Fixture(name);
        var game = GameSave.TryDeserialize(saved);
        Assert.NotNull(game);

        using var before = JsonDocument.Parse(saved);
        using var after = JsonDocument.Parse(GameSave.Serialize(game));
        Kept(before.RootElement, after.RootElement, "save");
    }

    private static string Cut(JsonElement value) => value.ToString() is var text && text.Length > 80 ? text[..80] : text;

    // what a save holds now may hold more, but everything it held before as it was
    private static void Kept(JsonElement before, JsonElement after, string at)
    {
        Assert.True(before.ValueKind == after.ValueKind, $"{at}: {Cut(before)} became {Cut(after)}");
        switch (before.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in before.EnumerateObject())
                {
                    Assert.True(after.TryGetProperty(property.Name, out var now), $"{at}.{property.Name} is gone");
                    Kept(property.Value, now, $"{at}.{property.Name}");
                }

                break;
            case JsonValueKind.Array:
                Assert.True(before.GetArrayLength() == after.GetArrayLength(), $"{at}: {before} became {after}");
                foreach (var (first, second, index) in before.EnumerateArray().Zip(after.EnumerateArray(),
                             Enumerable.Range(0, before.GetArrayLength()).ToArray()))
                {
                    Kept(first, second, $"{at}[{index}]");
                }

                break;
            default:
                Assert.True(before.GetRawText() == after.GetRawText(), $"{at}: {before} became {after}");
                break;
        }
    }

    [Fact]
    public void A_game_saved_half_way_plays_on()
    {
        var game = GameSave.TryDeserialize(Fixture("midgame.json"))!;
        game.IboDice = new Random(1);
        Assert.Equal((GamePhase.Play, GameStage.Turns, 3), (game.Phase, game.Stage, game.Age));
        var lines = game.Log.Count;

        // on to the end of whoever's turn it is
        var on = game.CurrentPlayer;
        for (var i = 0; i < 100 && game.CurrentPlayer == on; i++)
        {
            Assert.True(game.IsIboTurn ? game.TakeIboStep() : game.EndTurn());
        }

        Assert.NotEqual(on, game.CurrentPlayer);
        Assert.True(game.Log.Count >= lines);
        Assert.True(game.CanRewind);
        Assert.True(game.Rewind());
    }

    [Fact]
    public void Every_name_written_into_saves_is_still_known()
    {
        var names = JsonSerializer.Deserialize<Dictionary<string, string[]>>(Fixture("enum-names.json"))!;
        var enums = typeof(GameState).Assembly.GetTypes()
            // what a bot keeps to itself, nested in it, is in no save
            .Where(type => type.IsEnum && type.Namespace == "CoC.Game" && !type.IsNested)
            .ToDictionary(type => type.Name);

        Assert.All(names, saved =>
        {
            Assert.True(enums.TryGetValue(saved.Key, out var type), $"the enum {saved.Key} is gone");
            Assert.Empty(saved.Value.Except(Enum.GetNames(type!)));
        });
    }
}
