using System.Runtime.Versioning;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CoC.Game;

/// <summary>
/// The cards of the game and who holds which. The decks are part of the project, one <c>*.json</c> file each, with an
/// entry for every card, blank until its text is copied from the physical one. What was drawn in a game is kept in its
/// own file, <c>hands/&lt;game&gt;.json</c>. A file is parsed again once it has changed, so what is written into it
/// by hand is there at once. Where the files do not last by themselves, as in a browser, <c>written</c> is told of
/// every file of hands written or removed.
/// </summary>
public sealed class CardStore : IDisposable
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
        // the files are read and written by people too
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _decks;
    private readonly string _folder;
    private readonly ILogger<CardStore> _logger;
    private readonly Action<string>? _written;
    private readonly FileSystemWatcher[] _watchers;
    private readonly Lock _gate = new();

    // the cards of each deck file as last read; parsing all of them for every look at a hand made each click slow
    private readonly Dictionary<string, (DateTime Written, long Length, List<Card> Cards)> _pages = [];

    // the pages put together, and the card of each id, as of the files the stamp lists; once in the deck's own words
    // and once in English, the cards of both in one order, so that a draw gives the same card in either
    private List<(string Path, DateTime Written, long Length)>? _stamp;
    private Reading _polish = Reading.Empty;
    private Reading _english = Reading.Empty;

    private sealed record Reading(IReadOnlyList<Card> Deck, Dictionary<string, Card> ById)
    {
        public static Reading Empty { get; } = new([], []);

        public static Reading Of(List<Card> cards)
        {
            Dictionary<string, Card> byId = [];
            foreach (var card in cards)
            {
                // of two with one id the first is the one
                byId.TryAdd(card.Id, card);
            }

            return new(cards, byId);
        }
    }

    // and who holds what in each game: a page asks for that several times while it is drawn
    private readonly Dictionary<string, (DateTime Written, long Length, CardTable Table)> _tables = [];

    public CardStore(string decks, string folder, ILogger<CardStore> logger, Action<string>? written = null)
    {
        _written = written;
        _decks = Path.GetFullPath(decks);
        _folder = Path.GetFullPath(folder);
        _logger = logger;
        Directory.CreateDirectory(_decks);
        Directory.CreateDirectory(Path.Combine(_folder, "hands"));

        // in a browser nothing but the app touches the files
        _watchers = OperatingSystem.IsBrowser() ? [] : [Watch(_decks), Watch(Path.Combine(_folder, "hands"))];
    }

    /// <summary>A card file has changed; raised off any request.</summary>
    public event Action? Changed;

    /// <summary>Somebody else has written the files, where nothing watches them.</summary>
    public void Reread() => Changed?.Invoke();

    /// <summary>Whether every card file that is there can be read; a broken one is left as it is.</summary>
    public bool CanRead(string game) => TryReadDeck(out _) && TryLookAt(game, out _);

    /// <summary>Every card of the decks.</summary>
    public IReadOnlyList<Card> Deck => TryReadDeck(out var deck) ? deck : [];

    /// <summary>The cards of the color in the game, in the order they were drawn.</summary>
    public IReadOnlyList<Card> Hand(string game, PlayerColor color)
    {
        if (!TryLookAt(game, out var table) || !table.Hands.TryGetValue(color, out var ids))
        {
            return [];
        }

        // an event that was kept is an action card from then on
        return
        [
            .. ids.Select(Finder())
                .Select(card => card.Kind == CardKind.Event ? Kept(card) : card),
        ];
    }

    // a kept event is read without what it takes to keep it: the sign in its corner and the price are behind it
    private static Card Kept(Card card)
    {
        var lines = (card.Top ?? "").Split('\n').Skip(1).ToList();
        // the app says "as an action" itself and puts the card away once it is played
        if (GameState.IsGreat(card))
        {
            lines = [CardPhrases.Current.InOrder, .. lines.Where(line => line.StartsWith('•'))];
        }

        return card with { Kind = CardKind.Action, FromEvent = true, Icon = null, Top = string.Join('\n', lines) };
    }

    /// <summary>The event card drawn and not yet seen to.</summary>
    public Card? Event(string game) =>
        TryLookAt(game, out var table) && table.Event is { } id ? Finder()(id) : null;

    /// <summary>
    /// What a card of the kind would be drawn from now: those nobody has had in the game, and once they have all been
    /// drawn, those no hand holds. <paramref name="held"/> are the ids in the hands, played cards aside.
    /// </summary>
    public IReadOnlyList<Card> Pile(string game, CardKind kind, IReadOnlyCollection<string> held) =>
        TryLookAt(game, out var table) ? Pile(table, kind, held) : [];

    /// <summary>Gives the color a card of the kind drawn at random; null when there is none to draw.</summary>
    public Card? Draw(string game, PlayerColor color, CardKind kind, IReadOnlyCollection<string> held, Random random)
    {
        Card? drawn = null;
        Change(game, table =>
        {
            var pile = Pile(table, kind, held);
            if (pile.Count == 0)
            {
                return false;
            }

            // what has been looked at comes first
            drawn = (table.Next.Remove(kind, out var next) ? pile.FirstOrDefault(card => card.Id == next) : null)
                    ?? pile[random.Next(pile.Count)];
            if (kind == CardKind.Event)
            {
                // one at a time lies on the table: what was there has had its say
                if (table.Event is { } last)
                {
                    table.Discarded.Add(last);
                }

                table.Event = drawn.Id;
                return true;
            }

            if (!table.Hands.TryGetValue(color, out var ids))
            {
                table.Hands[color] = ids = [];
            }

            ids.Add(drawn.Id);
            return true;
        });
        return drawn;
    }

    /// <summary>The cards of the game of that name, for the game to draw from.</summary>
    public ICardSource For(string game) => new Source(this, game, Random.Shared);

    /// <summary>The same, shuffled with dice of one's own: a game that is to go the same way again.</summary>
    internal ICardSource For(string game, Random random) => new Source(this, game, random);

    private sealed record Source(CardStore Store, string Game, Random Shuffle) : ICardSource
    {
        public IReadOnlyList<Card> Hand(PlayerColor color) => Store.Hand(Game, color);

        public IReadOnlyList<Card> Deck => Store.Deck;

        public Card? Draw(PlayerColor color, CardKind kind, IReadOnlyCollection<string> held) =>
            Store.Draw(Game, color, kind, held, Shuffle);

        public bool Pass(PlayerColor from, PlayerColor to, string id) => Store.Pass(Game, from, to, id);

        public bool Take(PlayerColor color, string id) => Store.Take(Game, color, id);

        public bool Return(PlayerColor color, string id) => Store.Return(Game, color, id);

        public bool Discard(PlayerColor color, string id) => Store.Discard(Game, color, id);

        public Card? TurnOver(IReadOnlyCollection<string> held) => Store.TurnOver(Game, held, Shuffle);

        public bool ToBottom(PlayerColor color, string id) => Store.ToBottom(Game, color, id);

        public Card? Peek(CardKind kind, IReadOnlyCollection<string> held) =>
            Store.Peek(Game, kind, held, Shuffle);

        public bool Bury(CardKind kind, string id) => Store.Bury(Game, kind, id);

        public IReadOnlyList<Card> DiscardedEvents => Store.DiscardedEvents(Game);

        public bool Reshow(string id) => Store.Reshow(Game, id);

        public bool SeeToEvent(bool under) => Store.SeeToEvent(Game, under);

        public bool KeepEvent(PlayerColor color) => Store.KeepEvent(Game, color);

        public Card? OnTable => Store.Event(Game);

        public void Forget() => Store.Forget(Game);

        public string? Snapshot() => Store.Snapshot(Game);

        public void Restore(string snapshot) => Store.Restore(Game, snapshot);
    }

    /// <summary>Chooses the card to be drawn next, unless one has been chosen, and says which it is.</summary>
    public Card? Peek(string game, CardKind kind, IReadOnlyCollection<string> held, Random random)
    {
        Card? seen = null;
        Change(game, table =>
        {
            var pile = Pile(table, kind, held);
            if (pile.Count == 0)
            {
                return false;
            }

            seen = table.Next.TryGetValue(kind, out var next) ? pile.FirstOrDefault(card => card.Id == next) : null;
            seen ??= pile[random.Next(pile.Count)];
            table.Next[kind] = seen.Id;
            return true;
        });
        return seen;
    }

    /// <summary>The card goes under its pile.</summary>
    public bool Bury(string game, CardKind kind, string id) => Change(game, table =>
    {
        if (table.Next.GetValueOrDefault(kind) == id)
        {
            table.Next.Remove(kind);
        }

        table.Buried.Remove(id);
        table.Buried.Add(id);
        return true;
    });

    /// <summary>The discarded event cards, the last one first.</summary>
    public IReadOnlyList<Card> DiscardedEvents(string game) =>
        TryLookAt(game, out var table)
            ? [.. table.Discarded.AsEnumerable().Reverse().Select(Finder()).Where(card => card.Kind == CardKind.Event)]
            : [];

    /// <summary>Takes a discarded event card back on to the table.</summary>
    public bool Reshow(string game, string id) => Change(game, table =>
    {
        if (!table.Discarded.Remove(id))
        {
            return false;
        }

        if (table.Event is { } last)
        {
            table.Discarded.Add(last);
        }

        table.Event = id;
        return true;
    });

    /// <summary>Takes one card with the id out of the hand, played or thrown away.</summary>
    public bool Discard(string game, PlayerColor color, string id) => Change(game, table =>
    {
        if (!table.Hands.TryGetValue(color, out var ids) || !ids.Remove(id))
        {
            return false;
        }

        table.Discarded.Add(id);
        return true;
    });

    /// <summary>Takes a card out of a hand and leaves it to be drawn again.</summary>
    public bool Return(string game, PlayerColor color, string id) => Change(game, table =>
        table.Hands.TryGetValue(color, out var ids) && ids.Remove(id));

    /// <summary>The top event card turned over straight on to the discards.</summary>
    public Card? TurnOver(string game, IReadOnlyCollection<string> held, Random random)
    {
        Card? turned = null;
        Change(game, table =>
        {
            var pile = Pile(table, CardKind.Event, held);
            if (pile.Count == 0)
            {
                return false;
            }

            turned = (table.Next.Remove(CardKind.Event, out var next) ? pile.FirstOrDefault(card => card.Id == next) : null)
                     ?? pile[random.Next(pile.Count)];
            table.Discarded.Add(turned.Id);
            return true;
        });
        return turned;
    }

    /// <summary>Puts a card of a hand under the others of it.</summary>
    public bool ToBottom(string game, PlayerColor color, string id) => Change(game, table =>
    {
        if (!table.Hands.TryGetValue(color, out var ids) || !ids.Remove(id))
        {
            return false;
        }

        ids.Add(id);
        return true;
    });

    /// <summary>Puts a card nobody holds into a hand.</summary>
    public bool Take(string game, PlayerColor color, string id) => Change(game, table =>
    {
        if (table.Hands.Values.Any(held => held.Contains(id)))
        {
            return false;
        }

        table.Discarded.Remove(id);
        if (!table.Hands.TryGetValue(color, out var ids))
        {
            table.Hands[color] = ids = [];
        }

        ids.Add(id);
        return true;
    });

    /// <summary>Moves a card out of one hand into another.</summary>
    public bool Pass(string game, PlayerColor from, PlayerColor to, string id) => Change(game, table =>
    {
        if (!table.Hands.TryGetValue(from, out var ids) || !ids.Remove(id))
        {
            return false;
        }

        if (!table.Hands.TryGetValue(to, out var other))
        {
            table.Hands[to] = other = [];
        }

        other.Add(id);
        return true;
    });

    /// <summary>The color keeps the event card that lies on the table.</summary>
    public bool KeepEvent(string game, PlayerColor color) => Change(game, table =>
    {
        if (table.Event is not { } id)
        {
            return false;
        }

        if (!table.Hands.TryGetValue(color, out var ids))
        {
            table.Hands[color] = ids = [];
        }

        ids.Add(id);
        table.Event = null;
        return true;
    });

    /// <summary>The event card has had its say; with the mausoleum it goes under the discarded ones.</summary>
    public bool SeeToEvent(string game, bool under = false) => Change(game, table =>
    {
        if (table.Event is not { } id)
        {
            return false;
        }

        table.Discarded.Insert(under ? 0 : table.Discarded.Count, id);
        table.Event = null;
        return true;
    });

    /// <summary>The file of the game's cards as it stands, empty where there is none; null when it cannot be read.</summary>
    public string? Snapshot(string game)
    {
        lock (_gate)
        {
            try
            {
                return File.Exists(TablePath(game)) ? File.ReadAllText(TablePath(game)) : "";
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                _logger.LogError(e, "Could not read the cards of {Game}", game);
                return null;
            }
        }
    }

    /// <summary>Writes back what <see cref="Snapshot"/> gave.</summary>
    public void Restore(string game, string snapshot)
    {
        if (snapshot.Length == 0)
        {
            Forget(game);
            return;
        }

        lock (_gate)
        {
            _tables.Remove(TablePath(game));
            try
            {
                var temporary = TablePath(game) + ".tmp";
                File.WriteAllText(temporary, snapshot);
                GameStore.Swap(temporary, TablePath(game));
                _written?.Invoke(TablePath(game));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                _logger.LogError(e, "Could not put back the cards of {Game}", game);
            }
        }
    }

    /// <summary>Whether the text is a file of a game's cards, as <see cref="Snapshot"/> gives it.</summary>
    public static bool IsTable(string text)
    {
        try
        {
            // the annotations do not reach into the lists
            return JsonSerializer.Deserialize<CardTable>(text, Options) is { } table
                   && table.Hands.Values.All(ids => ids is not null && ids.All(id => id is not null))
                   && table.Discarded.Concat(table.Buried).All(id => id is not null);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    /// <summary>The hands go with a game saved under another name.</summary>
    public void Copy(string from, string to)
    {
        lock (_gate)
        {
            Forget(to);
            // a copy is as old as the file it was made of, so nothing read of the target before can stand for it
            if (File.Exists(TablePath(from)))
            {
                try
                {
                    File.Copy(TablePath(from), TablePath(to), overwrite: true);
                    _written?.Invoke(TablePath(to));
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    _logger.LogError(e, "Could not copy the cards of {Game}", from);
                }
            }
        }
    }

    /// <summary>Nothing has been drawn in the game: it is new, started over or gone.</summary>
    public void Forget(string game)
    {
        lock (_gate)
        {
            _tables.Remove(TablePath(game));
            try
            {
                File.Delete(TablePath(game));
                _written?.Invoke(TablePath(game));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                _logger.LogError(e, "Could not remove the cards of {Game}", game);
            }
        }
    }

    public void Dispose()
    {
        foreach (var watcher in _watchers)
        {
            watcher.Dispose();
        }
    }

    [UnsupportedOSPlatform("browser")]
    private FileSystemWatcher Watch(string folder)
    {
        var watcher = new FileSystemWatcher(folder, "*.json");
        watcher.Changed += Notice;
        watcher.Created += Notice;
        watcher.Deleted += Notice;
        watcher.Renamed += Notice;
        watcher.EnableRaisingEvents = true;
        return watcher;
    }

    private List<Card> Pile(CardTable table, CardKind kind, IReadOnlyCollection<string> held)
    {
        var had = table.Hands.Values.SelectMany(ids => ids).Concat(table.Discarded).Concat(table.Buried).ToHashSet();
        // what is held is in a hand, lies in front of its owner or, for a wonder, stands on the map
        var cards = Deck.Where(card => card.Kind == kind && !held.Contains(card.Id)).ToList();
        var fresh = cards.Where(card => !had.Contains(card.Id)).ToList();
        return fresh.Count > 0 ? fresh : cards;
    }

    // a card the deck does not know still shows, so that a slip in the files can be seen
    private Func<string, Card> Finder()
    {
        TryReadDeck(out _);
        Dictionary<string, Card> byId;
        lock (_gate)
        {
            // the dictionary is replaced, never changed, so it can be read without the lock
            byId = (English ? _english : _polish).ById;
        }

        return id => byId.GetValueOrDefault(id)
                     ?? new Card(id, CardKind.Action, Tr($"Nieznana karta: {id}", $"Unknown card: {id}"));
    }

    private void Notice(object sender, FileSystemEventArgs e) => Changed?.Invoke();

    private string TablePath(string game) => Path.Combine(_folder, "hands", game + ".json");

    private bool TryReadDeck(out IReadOnlyList<Card> deck)
    {
        lock (_gate)
        {
            var files = new DirectoryInfo(_decks).GetFiles("*.json")
                .OrderBy(f => f.FullName, StringComparer.OrdinalIgnoreCase)
                .ToList();
            var stamp = files.Select(f => (f.FullName, f.LastWriteTimeUtc, f.Length)).ToList();
            if (_stamp is not null && stamp.SequenceEqual(_stamp))
            {
                deck = (English ? _english : _polish).Deck;
                return true;
            }

            List<Card> merged = [];
            var read = true;
            foreach (var file in files)
            {
                if (_pages.TryGetValue(file.FullName, out var page)
                    && (page.Written, page.Length) == (file.LastWriteTimeUtc, file.Length))
                {
                    merged.AddRange(page.Cards);
                }
                else if (TryRead(file.FullName, out DeckFile? content))
                {
                    var cards = content?.Cards ?? [];
                    _pages[file.FullName] = (file.LastWriteTimeUtc, file.Length, cards);
                    merged.AddRange(cards);
                }
                else
                {
                    read = false;
                }
            }

            // a file that cannot be read now is tried again next time
            _stamp = read ? stamp : null;
            (_polish, _english) = (Reading.Of(merged), Reading.Of([.. merged.Select(card => card.InEnglish())]));
            deck = (English ? _english : _polish).Deck;
            return read;
        }
    }

    private bool TryReadTable(string game, out CardTable table)
    {
        var read = TryRead(TablePath(game), out CardTable? file);
        table = file ?? new CardTable();
        return read;
    }

    // the table for looking only: it is shared between those who look, so a change reads the file afresh
    private bool TryLookAt(string game, out CardTable table)
    {
        var path = TablePath(game);
        lock (_gate)
        {
            var file = new FileInfo(path);
            if (file.Exists && _tables.TryGetValue(path, out var kept)
                            && (kept.Written, kept.Length) == (file.LastWriteTimeUtc, file.Length))
            {
                table = kept.Table;
                return true;
            }

            var read = TryReadTable(game, out table);
            if (read && file.Exists)
            {
                _tables[path] = (file.LastWriteTimeUtc, file.Length, table);
            }

            return read;
        }
    }

    // true with nothing for a file that is not there; false for one that is there and makes no sense
    private bool TryRead<T>(string path, out T? content)
        where T : class
    {
        content = null;
        lock (_gate)
        {
            try
            {
                if (File.Exists(path))
                {
                    content = JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options);
                }

                return true;
            }
            catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
            {
                _logger.LogWarning(e, "Could not read the cards in {Path}", path);
                return false;
            }
        }
    }

    private bool Change(string game, Func<CardTable, bool> change)
    {
        lock (_gate)
        {
            // never over a file that could not be read: what is in it would be lost
            if (!TryReadTable(game, out var table) || !change(table))
            {
                return false;
            }

            _tables.Remove(TablePath(game));
            try
            {
                // written next to the file and swapped, so a crash never leaves half of the hands
                var temporary = TablePath(game) + ".tmp";
                File.WriteAllText(temporary, JsonSerializer.Serialize(table, Options));
                GameStore.Swap(temporary, TablePath(game));
                _written?.Invoke(TablePath(game));
                return true;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                _logger.LogError(e, "Could not write the cards of {Game}", game);
                return false;
            }
        }
    }

    private sealed record DeckFile(List<Card> Cards);
}
