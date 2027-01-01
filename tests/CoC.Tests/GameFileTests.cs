using CoC.Game;
using Microsoft.Extensions.Logging.Abstractions;

namespace CoC.Tests;

public sealed class GameFileTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "coc-file-" + Guid.NewGuid().ToString("N"));
    private readonly List<string> _written = [];
    private readonly GameStore _store;

    public GameFileTests() =>
        _store = new GameStore(
            Path.Combine(_folder, "game.json"), NullLogger<GameStore>.Instance, written: _written.Add);

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void A_game_comes_back_with_its_cards_and_its_name()
    {
        var game = _store.Create("Wyprawa na północ");
        Assert.NotNull(game);
        Assert.True(game.Rotate(1));
        const string cards = """{"hands":{"Blue":["A1","W2"]},"discarded":[],"buried":[]}""";
        Assert.True(CardStore.IsTable(cards));

        var file = GameFile.Write("Wyprawa na północ", game, cards);
        var read = GameFile.TryRead(file, out var refusal);

        Assert.Equal(GameFileRefusal.None, refusal);
        Assert.NotNull(read);
        Assert.Equal("Wyprawa na północ", read.Name);
        // the name is readable in the file, and the game is the one written
        Assert.Contains("północ", file);
        Assert.Equal(GameSave.Serialize(game), GameSave.Serialize(read.Game));
        Assert.NotNull(read.Cards);
        Assert.True(CardStore.IsTable(read.Cards));
        Assert.Contains("W2", read.Cards);
    }

    [Fact]
    public void A_save_on_its_own_is_taken_too()
    {
        var game = GameState.Standard();

        var read = GameFile.TryRead(GameSave.Serialize(game), out var refusal);

        Assert.Equal(GameFileRefusal.None, refusal);
        Assert.NotNull(read);
        Assert.Null(read.Name);
        Assert.Null(read.Cards);
    }

    [Theory]
    [InlineData("to nie jest plik z gry", GameFileRefusal.NotJson)]
    [InlineData("{ \"version\": ", GameFileRefusal.NotJson)]
    [InlineData("[1, 2, 3]", GameFileRefusal.NotAGame)]
    [InlineData("{}", GameFileRefusal.NotAGame)]
    [InlineData("""{"version":99,"width":5,"height":5}""", GameFileRefusal.NotAGame)]
    [InlineData("""{"format":"something-else","game":{}}""", GameFileRefusal.NotAGame)]
    [InlineData("""{"format":"clash-of-cultures"}""", GameFileRefusal.NotAGame)]
    [InlineData("""{"format":"clash-of-cultures","game":{}}""", GameFileRefusal.NotAGame)]
    [InlineData("""{"format":"clash-of-cultures","game":"abc","cards":5}""", GameFileRefusal.NotAGame)]
    public void Anything_else_is_refused_with_the_reason(string text, GameFileRefusal expected)
    {
        Assert.Null(GameFile.TryRead(text, out var refusal));
        Assert.Equal(expected, refusal);
    }

    [Fact]
    public void Broken_cards_refuse_the_whole_file()
    {
        var file = GameFile.Write("gra", GameState.Standard(), """{"hands":{"Blue":[null]}}""");

        Assert.Null(GameFile.TryRead(file, out var refusal));
        Assert.Equal(GameFileRefusal.NotAGame, refusal);
    }

    [Theory]
    [InlineData("Morze", "Morze")]
    [InlineData("  a/b:c  ", "a b c")]
    [InlineData("...", "Import")]
    [InlineData("", "Import")]
    [InlineData(null, "Import")]
    [InlineData("CON", "Import")]
    public void A_name_from_a_file_is_made_usable(string? wished, string expected)
    {
        Assert.Equal(expected, _store.FreeName(wished));
    }

    [Fact]
    public void A_name_too_long_is_cut_and_leaves_room_for_a_number()
    {
        var name = _store.FreeName(new string('a', 200));

        Assert.True(GameStore.IsValidName(name));
        Assert.True(name.Length < GameStore.MaxNameLength);
    }

    [Fact]
    public void A_taken_name_gets_a_number_whatever_its_capitals()
    {
        Assert.NotNull(_store.Create("Morze"));
        Assert.Equal("morze 2", _store.FreeName("morze"));
        Assert.Null(_store.Add("MORZE", GameState.Standard()));

        Assert.NotNull(_store.Add("morze 2", GameState.Standard()));
        Assert.Equal("Morze 3", _store.FreeName("Morze"));
    }

    [Fact]
    public void The_name_of_the_game_on_the_table_is_taken_before_it_has_a_file()
    {
        _store.Load();

        Assert.Equal("game 2", _store.FreeName("game"));
    }

    [Fact]
    public void The_host_is_told_of_every_file_written_and_removed()
    {
        _store.Create("druga");
        Assert.Contains(Path.Combine(_folder, "druga.json"), _written);
        Assert.Contains(Path.Combine(_folder, "game.current"), _written);

        _written.Clear();
        Assert.True(_store.Delete("druga", "inna"));

        Assert.Contains(Path.Combine(_folder, "druga.json"), _written);
        Assert.Contains(Path.Combine(_folder, "druga.undo"), _written);
    }

    [Fact]
    public void Files_changed_by_another_page_are_read_again()
    {
        var game = _store.Create("druga");
        Assert.NotNull(game);
        List<string> dropped = [];
        _store.Dropped += dropped.Add;

        _store.Reread();
        Assert.Empty(dropped);

        var path = Path.Combine(_folder, "druga.json");
        File.SetLastWriteTimeUtc(path, File.GetLastWriteTimeUtc(path).AddSeconds(5));
        _store.Reread();
        Assert.Equal(["druga"], dropped);
        Assert.False(_store.Holds("druga", game));

        dropped.Clear();
        File.Delete(path);
        _store.Reread();
        Assert.Equal(["druga"], dropped);
    }

    [Fact]
    public void A_host_whose_files_do_not_last_makes_the_store_say_so()
    {
        var warned = 0;
        _store.Warned += () => warned++;
        Assert.False(_store.SaveFailed);

        _store.Lost();

        Assert.True(_store.SaveFailed);
        Assert.Equal(1, warned);
    }
}
