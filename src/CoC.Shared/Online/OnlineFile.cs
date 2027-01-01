using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using CoC.Game;

namespace CoC.Online;

/// <summary>A game read from the file two share: the game with its cards, and which colors the guest plays.</summary>
public sealed record SharedGame(ReadGame Read, IReadOnlyList<PlayerColor> Guest);

/// <summary>
/// The file two players share: a game file as downloaded (<see cref="GameFile"/>), so that it can be imported as one,
/// with a word on who plays what beside it.
/// </summary>
public static class OnlineFile
{
    private static readonly JsonSerializerOptions Options = new()
    {
        Converters = { new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false) },
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string Write(string title, GameState game, string cards, IReadOnlyList<PlayerColor> guest)
    {
        var file = JsonNode.Parse(GameFile.Write(title, game, cards))!.AsObject();
        file["online"] = new JsonObject { ["guest"] = JsonSerializer.SerializeToNode(guest.Order(), Options) };
        return file.ToJsonString(Options);
    }

    /// <summary>Null for anything but a game shared this way.</summary>
    public static SharedGame? TryRead(string text)
    {
        if (GameFile.TryRead(text, out _) is not { } read)
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(text);
            return document.RootElement.TryGetProperty("online", out var online)
                   && online.TryGetProperty("guest", out var colors)
                   && colors.Deserialize<List<PlayerColor>>(Options) is { Count: > 0 } guest
                ? new(read, guest)
                : null;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>Tells one content from another without keeping it.</summary>
    public static string Fingerprint(string content) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content)));
}

/// <summary>
/// What a device keeps of a game it plays through the Drive, beside its save.
/// </summary>
public sealed record OnlineLink
{
    public required string FileId { get; init; }

    /// <summary>The one who made the file: runs the bots and IBOs, and may set the table right by hand.</summary>
    public required bool Host { get; init; }

    public required List<PlayerColor> Guest { get; init; }

    /// <summary>The name of the game in the file, the same for both, whatever each has saved it under.</summary>
    public required string Title { get; init; }

    /// <summary>The revision of the file this device last read or wrote.</summary>
    public required string Revision { get; set; }

    /// <summary>The fingerprint of the game as it was then: any other is a change still to be sent.</summary>
    public required string Synced { get; set; }

    /// <summary>Whom the host has let in; null while the file has not been shared.</summary>
    public string? Email { get; set; }

    /// <summary>The colors of the players on this device.</summary>
    public DeviceSeats Seats(GameState game) =>
        new(Host ? [.. OnlineSession.People(game).Where(color => !Guest.Contains(color))] : Guest, Host);

    private static readonly JsonSerializerOptions Options = new()
    {
        Converters = { new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false) },
        RespectNullableAnnotations = true,
    };

    public string Serialize() => JsonSerializer.Serialize(this, Options);

    public static OnlineLink? TryDeserialize(string text)
    {
        try
        {
            return JsonSerializer.Deserialize<OnlineLink>(text, Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
