using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace CoC.Game;

/// <summary>Why a file could not be taken for a game.</summary>
public enum GameFileRefusal
{
    None,
    NotJson,
    NotAGame,
}

/// <summary>A game read from a file: with the cards in hand, when the file has them, and the name it was under.</summary>
public sealed record ReadGame(GameState Game, string? Cards, string? Name);

/// <summary>
/// A game as one file to take elsewhere: the save and the cards of the game side by side, as a host keeps them in two
/// files. A save on its own, as it lies in the saves folder, is read too. The ways back do not travel.
/// </summary>
public static class GameFile
{
    public const string Extension = ".json";

    private const string Format = "clash-of-cultures";

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        // the file is read by people too, names and all
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static readonly JsonDocumentOptions Lenient = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip,
    };

    /// <param name="cards">The file of the game's cards as <see cref="CardStore.Snapshot"/> gives it, or "".</param>
    public static string Write(string name, GameState game, string cards)
    {
        var file = new JsonObject
        {
            ["format"] = Format,
            ["name"] = name,
            ["game"] = JsonNode.Parse(GameSave.Serialize(game)),
        };
        if (cards.Length > 0)
        {
            file["cards"] = JsonNode.Parse(cards, documentOptions: Lenient);
        }

        return file.ToJsonString(Options);
    }

    /// <summary>The game in the text; null, with the reason why, when there is none that can be read.</summary>
    public static ReadGame? TryRead(string text, out GameFileRefusal refusal)
    {
        refusal = GameFileRefusal.NotJson;
        try
        {
            using var document = JsonDocument.Parse(text, Lenient);
            refusal = GameFileRefusal.NotAGame;
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var save = text;
            string? cards = null;
            string? name = null;
            if (root.TryGetProperty("format", out var format))
            {
                if (format.ValueKind != JsonValueKind.String || format.GetString() != Format
                    || !root.TryGetProperty("game", out var game))
                {
                    return null;
                }

                save = game.GetRawText();
                if (root.TryGetProperty("name", out var named) && named.ValueKind == JsonValueKind.String)
                {
                    name = named.GetString();
                }

                if (root.TryGetProperty("cards", out var hands))
                {
                    cards = hands.GetRawText();
                    if (!CardStore.IsTable(cards))
                    {
                        return null;
                    }
                }
            }

            if (GameSave.TryDeserialize(save) is not { } read)
            {
                return null;
            }

            refusal = GameFileRefusal.None;
            return new(read, cards, name);
        }
        catch (JsonException)
        {
            return null;
        }
        catch (Exception)
        {
            // a file from anywhere can say what no save of the game's own would, and the reading gives up on it
            refusal = GameFileRefusal.NotAGame;
            return null;
        }
    }
}
