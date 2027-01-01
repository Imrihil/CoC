using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CoC.Game;

/// <summary>
/// The saved-game format. Only the fields there are get written (a position left out has none), and enum values
/// are written by name, so reordering an enum does not break old saves.
/// </summary>
public static class GameSave
{
    private const int FormatVersion = 5;

    // the history written as codes came with the current format; the one before it reads the same otherwise
    private const int OldestVersion = 4;

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false) },
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    public static string Serialize(GameState game, bool history = true)
    {
        var log = game.Turn.Log;
        if (!history)
        {
            game.Turn.Log = [];
        }

        try
        {
            return Written(game);
        }
        finally
        {
            game.Turn.Log = log;
        }
    }

    /// <summary>The ways back as they are kept beside the save they belong to.</summary>
    public static byte[] Pack(UndoSteps ways, string save)
    {
        using var packed = new MemoryStream();
        using (var zip = new GZipStream(packed, CompressionLevel.Fastest, leaveOpen: true))
        {
            JsonSerializer.Serialize(zip, new Packed(Fingerprint(save), ways), Options);
        }

        return packed.ToArray();
    }

    /// <summary>The ways back of that very save; null for those of another, or for what cannot be read.</summary>
    public static UndoSteps? TryUnpack(byte[] packed, string save)
    {
        try
        {
            using var zip = new GZipStream(new MemoryStream(packed), CompressionMode.Decompress);
            var read = JsonSerializer.Deserialize<Packed>(zip, Options);
            return read?.Of == Fingerprint(save) ? read.Ways : null;
        }
        catch (Exception e) when (e is JsonException or InvalidDataException or NotSupportedException)
        {
            return null;
        }
    }

    private static string Fingerprint(string save) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(save)));

    private sealed record Packed(string Of, UndoSteps Ways);

    private static string Written(GameState game)
    {
        // the pieces of a map being drawn only show the starting fields, which are written as such
        var drawing = game.Phase == GamePhase.MapSetup;
        var fields = game.Hexes
            .Where(hex => hex.IsField)
            .Select(hex => new FieldData(
                hex.Coord.Column,
                hex.Coord.Row,
                hex.Terrain,
                drawing ? Mood.None : hex.Mood,
                hex.IsBarren,
                drawing ? [] : [.. hex.CityElements.Select(e => new ElementData(e.Key, e.Value))],
                drawing ? [] : [.. hex.Units.Select(u => new UnitData(u.Key.Type, u.Key.Color, u.Value))],
                hex.IsStartTile,
                drawing ? 0 : hex.CityNumber,
                !drawing && hex.CityElements.ContainsKey(CityElement.Port) ? hex.PortSide : null,
                hex.Wonders.Count > 0 ? [.. hex.Wonders] : null,
                // only a city that has changed hands needs it said
                drawing || hex.CityFounder == hex.CityOwner ? null : hex.CityFounder))
            .ToList();

        // in the order chosen, which says who gets the units while there are any
        var starts = game.Starts
            .Select(start => new StartData(start.Color, start.Coord.Column, start.Coord.Row))
            .ToList();

        var hidden = game.Hexes
            .Where(hex => hex.IsHidden)
            .Select(hex => new CoordData(hex.Coord.Column, hex.Coord.Row))
            .ToList();

        var data = new SaveData(FormatVersion, game.Phase, game.Width, game.Height, fields, game.LimitedPieces, hidden,
            [.. game.Players], [.. game.Stock.Select(s => new StockData(s.Key.Color, s.Key.Resource, s.Value))],
            game.StartingSet, starts, game.Turns,
            [.. game.Owned.Select(owned => new AdvanceData(owned.Color, owned.Advance))],
            drawing ? null : game.Turn, [.. game.Seating],
            new Dictionary<PlayerColor, Civilization>(game.ChosenCivilizations), game.CivilizationMode,
            drawing ? game.IsDivided : null, game.Variants,
            game.Ibos.Count > 0 ? [.. game.Ibos] : null,
            IboLevels: game.Levels.Count > 0 ? new Dictionary<PlayerColor, IboDifficulty>(game.Levels) : null,
            Bots: game.Bots.Count > 0 ? [.. game.Bots] : null,
            // only a bot that is not the classic one needs its kind said
            BotKinds: game.BotKinds.Any(bot => bot.Value != BotKind.Classic)
                ? new Dictionary<PlayerColor, BotKind>(game.BotKinds)
                : null,
            Scenario: game.Scenario);
        return JsonSerializer.Serialize(data, Options);
    }

    /// <summary>
    /// Rebuilds a game from a save. Returns null when the text is not a save this version can read, or when it
    /// describes an impossible table (something on the wrong kind of field, a wonder twice). The limits on what
    /// may be added during play are not checked, so a table saved under looser limits stays loadable.
    /// </summary>
    public static GameState? TryDeserialize(string json)
    {
        if (Read(json) is not { } data)
        {
            return null;
        }

        var game = new GameState(data.Width, data.Height);
        game.SetLimitedPieces(data.LimitedPieces);
        // first, as what stands on the starting fields goes by it
        game.RestoreVariants(data.Variants);
        game.RestoreIbos(data.Ibos, data.IboLevels, data.Difficulty);
        game.RestoreBots(data.Bots, data.BotKinds);
        // before the map and the pieces: a scenario being drawn gets its starting packages back,
        // and one in play its known map and advances
        game.RestoreScenario(data.Scenario);
        var fields = data.Fields.OfType<FieldData>().ToList();

        // each step leans on those before it
        if (!TryRestoreMap(game, data, fields) || !TryRestoreTable(game, data, fields)
                                              || !TryRestoreHoldings(game, data))
        {
            return null;
        }

        FinishLoading(game, data);
        return game;
    }

    // what the file says, when it is a save this version reads at all
    private static SaveData? Read(string json)
    {
        SaveData? data;
        try
        {
            data = JsonSerializer.Deserialize<SaveData>(json, Options);
        }
        catch (JsonException)
        {
            return null;
        }

        return data is not { Version: >= OldestVersion and <= FormatVersion }
               || data.Width is < GameState.MinSize or > GameState.MaxSize
               || data.Height is < GameState.MinSize or > GameState.MaxSize
            ? null
            : data;
    }

    // the terrain, who sits where and whether play has started
    private static bool TryRestoreMap(GameState game, SaveData data, List<FieldData> fields)
    {
        var seen = new HashSet<HexCoord>();
        foreach (var field in fields)
        {
            var coord = new HexCoord(field.Column, field.Row);
            if (!game.Contains(coord) || !seen.Add(coord))
            {
                return false;
            }

            game.Paint(coord, field.Terrain);
            game[coord].IsStartTile = field.StartTile && game[coord].IsField;
        }

        game.RestoreTurns(data.Turns);

        // a game saved before the order could be chosen goes on in the one it was played in
        if ((data.Seating ?? (data.Phase == GamePhase.Play ? [.. StandardMap.SeatOrder] : null)) is { } seating)
        {
            game.RestoreSeating(seating);
        }

        if (data.StartingSet is { } set && !game.TryRestoreStartingSet(set))
        {
            return false;
        }

        if (data.Phase == GamePhase.Play)
        {
            game.EnterPlay();
            // while a map is drawn, who plays follows from the starting fields
            game.RestorePlayers(data.Players ?? []);

            // pieces go in first; the saved fog comes back over the fields afterwards
            foreach (var hex in game.Hexes)
            {
                game.Uncover(hex.Coord);
            }
        }

        return true;
    }

    // what stands on the map, the starting fields of a map being drawn, and the fog over it all
    private static bool TryRestoreTable(GameState game, SaveData data, List<FieldData> fields)
    {
        if (!fields.All(field => TryPlacePieces(game, field)))
        {
            return false;
        }

        if (game.Phase == GamePhase.MapSetup)
        {
            if (!game.TryRestoreStartFields((data.Starts?.OfType<StartData>() ?? [])
                         .Select(start => (start.Color, new HexCoord(start.Column, start.Row)))))
            {
                return false;
            }
        }

        foreach (var hidden in data.Hidden?.OfType<CoordData>() ?? [])
        {
            var coord = new HexCoord(hidden.Column, hidden.Row);
            if (!game.Contains(coord))
            {
                return false;
            }

            // leaves a field with pieces on it in sight
            game.Cover(coord);
        }

        return true;
    }

    // what the players have: resources, advances and civilizations
    private static bool TryRestoreHoldings(GameState game, SaveData data)
    {
        // there is nothing to keep before play starts, and a hand-edited file cannot bring a negative amount
        if (!(data.Stock?.OfType<StockData>() ?? []).All(s => game.TryRestoreAmount(s.Color, s.Resource, s.Amount)))
        {
            return false;
        }

        // an older save does not list the advances, and then everybody has what one starts with
        if (data.Advances is null)
        {
            if (game.Phase == GamePhase.Play)
            {
                game.GiveStartingAdvances();
            }
        }
        else if (!game.TryRestoreAdvances(data.Advances.OfType<AdvanceData>().Select(a => (a.Color, a.Advance))))
        {
            return false;
        }

        if (data.Civilizations is { } chosen && !game.TryRestoreCivilizations(chosen))
        {
            return false;
        }

        game.RestoreCivilizationMode(data.CivilizationMode);
        game.ProposeCivilizations();
        return true;
    }

    private static void FinishLoading(GameState game, SaveData data)
    {
        // a map saved before dividing was asked for was shown divided; of those only a standard one is kept so
        if (data.Divided ?? !game.IsCustomMap)
        {
            game.Divide();
        }

        // a game saved before play trimmed the map gets trimmed as it opens
        if (game.Phase == GamePhase.Play)
        {
            game.Trim();
        }

        // after the trimming, which the saved fields of a turn are already given in
        game.RestoreTurn(data.Turn);
    }

    // Writes the pieces directly: a hand-edited file still cannot put a ship on land, but the play limits
    // (army size, one owner per field, what barbarians may own) must not turn an older save into a lost one.
    private static bool TryPlacePieces(GameState game, FieldData field)
    {
        var coord = new HexCoord(field.Column, field.Row);
        var hex = game[coord];
        List<PlacedWonder> wonders = field.Wonders ?? [];
        var hasCityThings = field.Mood != Mood.None || field.Barren || wonders.Count > 0
                            || field.CityElements.Count > 0;

        if (hasCityThings && !hex.IsLand)
        {
            return false;
        }

        // while the map is drawn only the players' starting pieces can stand on it
        if (game.Phase == GamePhase.MapSetup
            && (field.Barren || wonders.Count > 0
                || field.CityElements.OfType<ElementData>()
                    .Any(e => e.Type != CityElement.Settlement || e.Color == PlayerColor.Barbarians)
                || field.Units.OfType<UnitData>()
                    .Any(u => u.Type != UnitType.Settler || u.Color == PlayerColor.Barbarians || !hex.IsLand)))
        {
            return false;
        }

        hex.Mood = field.Mood;
        hex.CityNumber = Math.Max(0, field.City);
        hex.PortSide = field.Port;
        hex.IsBarren = field.Barren;

        foreach (var wonder in wonders)
        {
            if (wonder is null || !game.CanPlaceWonder(coord, wonder.Type)
                || hex.Wonders.Any(there => there.Type == wonder.Type))
            {
                return false;
            }

            hex.MutableWonders.Add(wonder);
        }

        foreach (var element in field.CityElements.OfType<ElementData>())
        {
            if (!hex.MutableCityElements.TryAdd(element.Type, element.Color))
            {
                return false;
            }
        }

        hex.CityFounder = hex.HasSettlement ? field.Founder ?? hex.CityOwner : null;

        foreach (var unit in field.Units.OfType<UnitData>())
        {
            // an older save may hold more settlers than a field takes now; the extra ones are left behind
            var count = unit.Type == UnitType.Settler ? Math.Min(unit.Count, GameState.SettlerLimit) : unit.Count;
            if (count < 1 || !hex.IsField
                || (unit.Type == UnitType.Ship && hex.IsLand)
                || !hex.MutableUnits.TryAdd((unit.Color, unit.Type), count))
            {
                return false;
            }
        }

        return true;
    }

    // The defaults let older saves load: with the limited pieces switch on, nothing under the fog and all four
    // player colors.
    private sealed record SaveData(
        int Version,
        GamePhase Phase,
        int Width,
        int Height,
        List<FieldData> Fields,
        bool LimitedPieces = true,
        List<CoordData>? Hidden = null,
        List<PlayerColor>? Players = null,
        List<StockData>? Stock = null,
        StartingSet? StartingSet = null,
        List<StartData>? Starts = null,
        int Turns = 0,
        List<AdvanceData>? Advances = null,
        TurnState? Turn = null,
        List<PlayerColor>? Seating = null,
        Dictionary<PlayerColor, Civilization>? Civilizations = null,
        CivilizationMode? CivilizationMode = null,
        bool? Divided = null,
        Variants? Variants = null,
        List<PlayerColor>? Ibos = null,
        // one level for every IBO, as older saves have it
        IboDifficulty? Difficulty = null,
        Dictionary<PlayerColor, IboDifficulty>? IboLevels = null,
        List<PlayerColor>? Bots = null,
        // which bot plays a color, where it is not the classic one an older save knows
        Dictionary<PlayerColor, BotKind>? BotKinds = null,
        // the scenario the table is, if it is one; an older save has none
        Scenario? Scenario = null);

    private sealed record AdvanceData(PlayerColor Color, Advance Advance);

    private sealed record CoordData(int Column, int Row);

    private sealed record StartData(PlayerColor Color, int Column, int Row);

    private sealed record StockData(PlayerColor Color, Resource Resource, int Amount);

    private sealed record FieldData(
        int Column,
        int Row,
        Terrain Terrain,
        Mood Mood,
        bool Barren,
        List<ElementData> CityElements,
        List<UnitData> Units,
        bool StartTile = false,
        int City = 0,
        HexSide? Port = null,
        List<PlacedWonder>? Wonders = null,
        PlayerColor? Founder = null);

    private sealed record ElementData(CityElement Type, PlayerColor Color);

    private sealed record UnitData(UnitType Type, PlayerColor Color, int Count);
}

/// <summary>
/// How things stood before a change: the game as a save without its history, the cards as they lay, how many lines the
/// history had, and what those lines said where they have been added to since.
/// </summary>
public sealed record Earlier(string Game, string? Cards, int Lines, Dictionary<int, LogEntry> Amended);

/// <summary>The ways back of a game: the steps, oldest first, and how many of them are closed to the players.</summary>
public sealed record UndoSteps(int Sealed, IReadOnlyList<Earlier> Steps);
