namespace CoC.Game;

/// <summary>
/// Keeps the games in files, one per name, so they survive a page reload and a restart of the app. They stand next
/// to the file given to the constructor; its name is the name of the first game. Every page open on a game works on the
/// same one, so that players at different screens see each other's moves and do not write over them.
/// Where the files do not last by themselves, as in a browser, <c>written</c> is told of every one written or removed.
/// </summary>
public sealed class GameStore(
    string filePath, ILogger<GameStore> logger, Func<string, ICardSource>? cards = null,
    Action<string>? written = null)
{
    public const int MaxNameLength = 60;

    // Windows treats these as devices, whatever extension follows
    private static readonly HashSet<string> DeviceNames = new(
        ["CON", "PRN", "AUX", "NUL", .. Enumerable.Range(1, 9).SelectMany(i => new[] { $"COM{i}", $"LPT{i}" })],
        StringComparer.OrdinalIgnoreCase);

    private readonly string _defaultPath = Path.GetFullPath(filePath);
    private readonly Lock _gate = new();

    // the games in memory, each with the time its file had when it was last read or written here
    private readonly Dictionary<string, (GameState Game, DateTime Written)> _open = new(StringComparer.OrdinalIgnoreCase);

    // the last change did not reach the disk; the host's word that what is written does not last
    private bool _failed;
    private bool _lost;

    /// <summary>True when the games are not being kept.</summary>
    public bool SaveFailed => _failed || _lost;

    /// <summary>Where a save that could not be read was moved to, or null.</summary>
    public string? UnreadableCopy { get; private set; }

    private string Folder => Path.GetDirectoryName(_defaultPath)!;

    private string DefaultName => Path.GetFileNameWithoutExtension(_defaultPath);

    private string Extension => Path.GetExtension(_defaultPath);

    // holds the name of the game opened last
    private string PointerPath => Path.Combine(Folder, DefaultName + ".current");

    /// <summary>The game opened last, or the first one.</summary>
    public string CurrentName
    {
        get
        {
            lock (_gate)
            {
                var name = File.Exists(PointerPath) ? File.ReadAllText(PointerPath).Trim() : "";
                return IsValidName(name) && File.Exists(PathOf(name)) ? name : DefaultName;
            }
        }
    }

    /// <summary>A name has to do as a file name anywhere.</summary>
    public static bool IsValidName(string name) =>
        name.Length is > 0 and <= MaxNameLength
        && name == name.Trim()
        && !name.StartsWith('.') && !name.EndsWith('.')
        && name.IndexOfAny(['<', '>', ':', '"', '/', '\\', '|', '?', '*']) < 0
        && !name.Any(char.IsControl)
        && !name.Contains(".unreadable-")
        && !DeviceNames.Contains(name.Split('.')[0].TrimEnd());

    public bool Exists(string name) => IsValidName(name) && File.Exists(PathOf(name));

    /// <summary>Whether there is a game under the name, however its capitals are written.</summary>
    public bool Taken(string name)
    {
        lock (_gate)
        {
            // the one on the table may not have a file yet
            return _open.ContainsKey(name) || Names().Contains(name, StringComparer.OrdinalIgnoreCase);
        }
    }

    /// <summary>A usable name for a game brought in from elsewhere, as near the one wished for as is still free.</summary>
    public string FreeName(string? wished)
    {
        var cleaned = new string(
        [
            .. (wished ?? "").Select(c => "<>:\"/\\|?*".Contains(c) || char.IsControl(c) || char.IsSurrogate(c) ? ' ' : c),
        ]).Trim(' ', '.');
        // room for the number that may have to follow
        if (cleaned.Length > MaxNameLength - 4)
        {
            cleaned = cleaned[..(MaxNameLength - 4)].TrimEnd(' ', '.');
        }

        var name = IsValidName(cleaned) ? cleaned : "Import";
        var free = name;
        for (var next = 2; Taken(free); next++)
        {
            free = $"{name} {next}";
        }

        return free;
    }

    /// <summary>The game under the name is no longer the one held: deleted, or read anew from its file.</summary>
    public event Action<string>? Dropped;

    /// <summary>Whether this is still the game held under the name, so that its changes are written.</summary>
    public bool Holds(string name, GameState game)
    {
        lock (_gate)
        {
            return _open.TryGetValue(name, out var held) && held.Game == game;
        }
    }

    /// <summary>The games there are, by name.</summary>
    public IReadOnlyList<string> Names() =>
        Directory.Exists(Folder)
            ?
            [
                .. Directory.EnumerateFiles(Folder, "*" + Extension)
                    .Select(path => Path.GetFileNameWithoutExtension(path))
                    .Where(IsValidName)
                    .Order(StringComparer.CurrentCultureIgnoreCase),
            ]
            : [];

    /// <summary>The game opened last, or a new one. Every later change of the returned game is written back.</summary>
    public GameState Load()
    {
        var name = CurrentName;
        var path = PathOf(name);
        lock (_gate)
        {
            if (Shared(name, path) is { } game)
            {
                return game;
            }

            if (File.Exists(path))
            {
                // Keep it: the next change writes a new save under the old name.
                UnreadableCopy = Path.ChangeExtension(path, $".unreadable-{DateTime.Now:yyyyMMdd-HHmmss-fff}{Extension}");
                File.Move(path, UnreadableCopy);
                written?.Invoke(path);
                written?.Invoke(UnreadableCopy);
                logger.LogWarning("Could not read the saved game, moved it to {Path}", UnreadableCopy);
            }

            return Watch(name, GameState.Standard(), path);
        }
    }

    /// <summary>The game saved under the name; null, with the file left as it is, when it cannot be read.</summary>
    public GameState? Open(string name)
    {
        if (!Exists(name))
        {
            return null;
        }

        var path = PathOf(name);
        lock (_gate)
        {
            if (Shared(name, path) is not { } game)
            {
                return null;
            }

            Remember(name);
            return game;
        }
    }

    /// <summary>
    /// The game under the name, to look at: it is not opened by this, and what is done to it is not written back.
    /// Null when there is none that can be read.
    /// </summary>
    public GameState? Peek(string name)
    {
        if (!Exists(name))
        {
            return null;
        }

        var path = PathOf(name);
        lock (_gate)
        {
            if (_open.TryGetValue(name, out var held) && held.Written == WrittenAt(path))
            {
                return held.Game;
            }

            try
            {
                return Read(path);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning(e, "Could not look at the saved game {Name}", name);
                return null;
            }
        }
    }

    /// <summary>A new game under the name; null when the name is taken or unusable, or nothing could be written.</summary>
    public GameState? Create(string name) => Add(name, GameState.Standard());

    /// <summary>
    /// A copy of the game under another name, the one to go on with; null as for <see cref="Create"/>.
    /// </summary>
    public GameState? Copy(GameState game, string name)
    {
        if (GameSave.TryDeserialize(GameSave.Serialize(game)) is not { } copy)
        {
            return null;
        }

        copy.RestoreUndo(game.UndoSteps);
        return Add(name, copy);
    }

    /// <summary>
    /// Removes a saved game for good. The one that is open stays: there would be nothing left to show.
    /// </summary>
    public bool Delete(string name, string open)
    {
        if (!Exists(name) || string.Equals(name, open, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        lock (_gate)
        {
            try
            {
                File.Delete(PathOf(name));
                File.Delete(WaysPath(PathOf(name)));
                written?.Invoke(PathOf(name));
                written?.Invoke(WaysPath(PathOf(name)));
                _open.Remove(name);
                WriteNote(name, null);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                logger.LogError(e, "Could not delete the saved game {Name}", name);
                return false;
            }

            // another tab may have left the deleted one as the game to open next
            Remember(open);
        }

        Dropped?.Invoke(name);
        return true;
    }

    /// <summary>The files do not last, whatever was written to them: told by the host that keeps them.</summary>
    public void Lost()
    {
        _lost = true;
        Warned?.Invoke();
    }

    /// <summary>The games have stopped being kept.</summary>
    public event Action? Warned;

    /// <summary>
    /// Somebody else has written or removed files: the games held that this changes are read again, and those whose
    /// file is gone are dropped.
    /// </summary>
    public void Reread()
    {
        lock (_gate)
        {
            foreach (var (name, held) in _open.ToList())
            {
                var path = PathOf(name);
                if (File.Exists(path))
                {
                    Shared(name, path);
                }
                else if (held.Written != default)
                {
                    _open.Remove(name);
                    Dropped?.Invoke(name);
                }
            }
        }
    }

    // kept beside the save of a game, not a part of it: what this browser knows of the file it is shared through
    private string NotePath(string name) => Path.ChangeExtension(PathOf(name), ".online");

    /// <summary>What has been noted beside the game, or null.</summary>
    public string? ReadNote(string name)
    {
        if (!IsValidName(name))
        {
            return null;
        }

        lock (_gate)
        {
            try
            {
                return File.Exists(NotePath(name)) ? File.ReadAllText(NotePath(name)) : null;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning(e, "Could not read the note of {Name}", name);
                return null;
            }
        }
    }

    /// <summary>Notes something beside the game; null takes the note away.</summary>
    public void WriteNote(string name, string? note)
    {
        if (!IsValidName(name))
        {
            return;
        }

        lock (_gate)
        {
            try
            {
                var path = NotePath(name);
                if (note is null)
                {
                    if (!File.Exists(path))
                    {
                        return;
                    }

                    File.Delete(path);
                }
                else
                {
                    Directory.CreateDirectory(Folder);
                    File.WriteAllText(path + ".tmp", note);
                    Swap(path + ".tmp", path);
                }

                written?.Invoke(path);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                logger.LogError(e, "Could not write the note of {Name}", name);
                _failed = true;
            }
        }
    }

    /// <summary>
    /// A game under a name not yet taken, to go on with; null when the name is taken or unusable, or nothing could be
    /// written.
    /// </summary>
    /// <param name="open">Whether it is the one to open next time.</param>
    public GameState? Add(string name, GameState game, bool open = true)
    {
        if (!IsValidName(name))
        {
            return null;
        }

        var path = PathOf(name);
        lock (_gate)
        {
            // never over another game, not even one whose name differs in capitals alone
            if (File.Exists(path) || Names().Contains(name, StringComparer.OrdinalIgnoreCase))
            {
                return null;
            }

            // nothing left by a game of the same name, removed by hand, is taken for this one's
            WriteNote(name, null);
            Save(name, game, path);
            if (_failed)
            {
                return null;
            }

            if (open)
            {
                Remember(name);
            }

            return Watch(name, game, path);
        }
    }

    private string PathOf(string name) =>
        string.Equals(name, DefaultName, StringComparison.OrdinalIgnoreCase)
            ? _defaultPath
            : Path.Combine(Folder, name + Extension);

    // A file that exists but cannot be opened throws: better an error page than overwriting the save.
    private GameState? Read(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        var save = File.ReadAllText(path);
        var game = GameSave.TryDeserialize(save);
        if (game is not null && ReadWays(path, save) is { } ways)
        {
            game.RestoreUndo(ways);
        }

        return game;
    }

    // the ways back are kept beside the save, not among the games
    private static string WaysPath(string path) => Path.ChangeExtension(path, ".undo");

    private UndoSteps? ReadWays(string path, string save)
    {
        try
        {
            var ways = WaysPath(path);
            return File.Exists(ways) ? GameSave.TryUnpack(File.ReadAllBytes(ways), save) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // the game is there without them
            logger.LogWarning(e, "Could not read the ways back of {Path}", path);
            return null;
        }
    }

    // a game saved without them only loses what could be taken back after a restart
    private void WriteWays(GameState game, string path, string save)
    {
        try
        {
            var ways = WaysPath(path);
            var temporary = ways + ".tmp";
            File.WriteAllBytes(temporary, GameSave.Pack(game.UndoSteps, save));
            Swap(temporary, ways);
            written?.Invoke(ways);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(e, "Could not save the ways back of {Path}", path);
        }
    }

    // the game under the name: the one in memory, unless its file has been changed by somebody else since; null when
    // there is nothing to read
    private GameState? Shared(string name, string path)
    {
        var written = WrittenAt(path);
        if (_open.TryGetValue(name, out var held) && held.Written == written)
        {
            return held.Game;
        }

        var replaced = _open.ContainsKey(name);
        if (Read(path) is not { } game)
        {
            return null;
        }

        Watch(name, game, path);
        if (replaced)
        {
            Dropped?.Invoke(name);
        }

        return game;
    }

    private static DateTime WrittenAt(string path) => File.Exists(path) ? File.GetLastWriteTimeUtc(path) : default;

    private GameState Watch(string name, GameState game, string path)
    {
        _open[name] = (game, WrittenAt(path));
        game.Cards = cards?.Invoke(name);
        game.Changed += () =>
        {
            // a page left on a deleted game, or on one read anew since, must not write it over what is there now
            lock (_gate)
            {
                if (Holds(name, game))
                {
                    Save(name, game, path);
                }
            }
        };
        return game;
    }

    private void Save(string name, GameState game, string path)
    {
        lock (_gate)
        {
            try
            {
                Directory.CreateDirectory(Folder);

                // Write next to the save and swap, so a crash never leaves a half-written game.
                var temporary = path + ".tmp";
                var save = GameSave.Serialize(game);
                File.WriteAllText(temporary, save);
                Swap(temporary, path);
                _failed = false;
                written?.Invoke(path);
                WriteWays(game, path, save);
                if (_open.TryGetValue(name, out var held) && held.Game == game)
                {
                    _open[name] = (game, WrittenAt(path));
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                logger.LogError(e, "Could not save the game to {Path}", path);
                _failed = true;
            }
        }
    }

    // on Windows a file just written can be held for a moment by a scanner or an indexer, and cannot be replaced then
    internal static void Swap(string from, string to)
    {
        for (var left = 4; ; left--)
        {
            try
            {
                File.Move(from, to, overwrite: true);
                return;
            }
            catch (Exception e) when (left > 0 && e is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(25);
            }
        }
    }

    private void Remember(string name)
    {
        try
        {
            File.WriteAllText(PointerPath, name);
            written?.Invoke(PointerPath);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // only the choice of the game to open next time is lost
            logger.LogWarning(e, "Could not note the open game in {Path}", PointerPath);
        }
    }
}
