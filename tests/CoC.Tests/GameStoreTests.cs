using CoC.Game;
using Microsoft.Extensions.Logging.Abstractions;

namespace CoC.Tests;

public sealed class GameStoreTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "coc-games-" + Guid.NewGuid().ToString("N"));
    private readonly GameStore _store;

    public GameStoreTests() => _store = new GameStore(Path.Combine(_folder, "game.json"), NullLogger<GameStore>.Instance);

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void Every_page_open_on_a_game_has_the_same_one()
    {
        var first = _store.Load();
        Assert.Same(first, _store.Load());

        var other = _store.Create("druga");
        Assert.NotNull(other);
        Assert.NotSame(first, other);
        Assert.Same(other, _store.Load());
        Assert.Same(other, _store.Open("druga"));

        // a change is saved and the game stays the one it was
        Assert.True(other.Rotate(1));
        Assert.Same(other, _store.Load());
    }

    [Fact]
    public void A_save_changed_by_somebody_else_is_read_again()
    {
        var game = _store.Create("druga");
        Assert.NotNull(game);
        var path = Path.Combine(_folder, "druga.json");
        File.SetLastWriteTimeUtc(path, File.GetLastWriteTimeUtc(path).AddSeconds(5));

        Assert.NotSame(game, _store.Open("druga"));
    }

    [Fact]
    public void A_look_at_a_game_does_not_open_it()
    {
        Assert.NotNull(_store.Create("druga"));
        var last = _store.Create("trzecia");
        Assert.NotNull(last);

        // the one in memory is shown as it is, and the one open last stays so
        Assert.Same(last, _store.Peek("trzecia"));
        Assert.NotNull(_store.Peek("druga"));
        Assert.Equal("trzecia", _store.CurrentName);
        Assert.Null(_store.Peek("czwarta"));

        // a file that cannot be read is left where it is
        var path = Path.Combine(_folder, "czwarta.json");
        File.WriteAllText(path, "{");
        Assert.Null(_store.Peek("czwarta"));
        Assert.True(File.Exists(path));
    }

    [Fact]
    public void A_deleted_game_does_not_come_back_with_its_name()
    {
        var game = _store.Create("druga");
        Assert.NotNull(_store.Create("trzecia"));
        Assert.True(_store.Delete("druga", "trzecia"));

        var fresh = _store.Create("druga");
        Assert.NotNull(fresh);
        Assert.NotSame(game, fresh);
    }

    [Fact]
    public void A_page_left_on_a_deleted_game_writes_nothing_back()
    {
        var game = _store.Create("druga")!;
        Assert.NotNull(_store.Create("trzecia"));
        var dropped = new List<string>();
        _store.Dropped += dropped.Add;
        Assert.True(_store.Delete("druga", "trzecia"));

        Assert.Equal(["druga"], dropped);
        Assert.False(_store.Holds("druga", game));
        Assert.True(game.Rotate(1));
        Assert.False(_store.Exists("druga"));

        var fresh = _store.Create("druga")!;
        var path = Path.Combine(_folder, "druga.json");
        var written = File.ReadAllText(path);
        Assert.True(game.Rotate(1));
        Assert.Equal(written, File.ReadAllText(path));
        Assert.True(_store.Holds("druga", fresh));
    }

    [Fact]
    public void What_can_be_taken_back_outlives_the_app_and_goes_with_a_copy()
    {
        var game = _store.Create("druga");
        Assert.NotNull(game);
        Assert.True(game.AcceptMap());
        var blue = game.CurrentPlayer;
        var city = game.Cities(blue).First();
        var next = city.Neighbours().First(field => game.Contains(field) && game.CheckMove(city, field,
            new Dictionary<UnitType, int> { [UnitType.Settler] = 1 }) == TurnRefusal.None);

        // the move and the raising of the mood are two actions, each a step of its own
        Assert.True(game.Move(city, next, new Dictionary<UnitType, int> { [UnitType.Settler] = 1 }));
        var lines = game.Log.Count;
        var told = game.Log[^1].Text;
        Assert.True(game.EndTurn());

        var again = new GameStore(Path.Combine(_folder, "game.json"), NullLogger<GameStore>.Instance).Open("druga");
        Assert.NotNull(again);
        Assert.NotSame(game, again);
        Assert.True(again.CanUndo);
        var copy = _store.Copy(game, "kopia");
        Assert.NotNull(copy);
        Assert.True(copy.CanUndo);

        Assert.True(again.Undo());
        Assert.Equal(blue, again.CurrentPlayer);
        Assert.Equal((lines, told), (again.Log.Count, again.Log[^1].Text));
        Assert.True(again.Undo());
        Assert.Contains(again[city].Units.Keys, unit => unit.Type == UnitType.Settler);
        Assert.False(again.CanUndo);
        // the games listed are the saves alone
        Assert.DoesNotContain(_store.Names(), name => name.Contains("undo", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Steps_kept_for_another_save_are_left_alone()
    {
        var game = _store.Create("druga");
        Assert.NotNull(game);
        Assert.True(game.AcceptMap());
        Assert.True(game.EndTurn());

        // the save put right by hand, outside the app
        var path = Path.Combine(_folder, "druga.json");
        File.WriteAllText(path, File.ReadAllText(path) + " ");

        var again = new GameStore(Path.Combine(_folder, "game.json"), NullLogger<GameStore>.Instance).Open("druga");
        Assert.NotNull(again);
        Assert.False(again.CanRewind);
    }
}
