using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CoC.Online;

/// <summary>
/// What a project in Google Cloud gives the app to call the Drive with. None of it is a secret that opens anything by
/// itself (the key is tied to the address of the page), but none of it is in the repository either: the host types it
/// in, and the guest gets it with the invitation.
/// </summary>
public sealed record DriveKeys(string ClientId, string ApiKey, string ProjectNumber)
{
    private static readonly Regex Client = new(@"^\d{4,25}-[a-z0-9]{8,64}\.apps\.googleusercontent\.com$");
    private static readonly Regex Api = new(@"^[A-Za-z0-9_-]{30,80}$");
    private static readonly Regex Number = new(@"^\d{6,25}$");

    public DriveKeys Trimmed() => new(ClientId.Trim(), ApiKey.Trim(), ProjectNumber.Trim());

    /// <summary>What is wrong with the look of them, or null.</summary>
    public string? Problem() =>
        !Client.IsMatch(ClientId)
            ? Tr("Client ID ma postać 123456-abc.apps.googleusercontent.com.",
                "A Client ID looks like 123456-abc.apps.googleusercontent.com.")
        : !Api.IsMatch(ApiKey)
            ? Tr("To nie wygląda na klucz API (np. AIza…).", "This does not look like an API key (AIza…).")
        : !Number.IsMatch(ProjectNumber)
            ? Tr("Numer projektu to same cyfry.", "The project number is digits only.")
        : !ClientId.StartsWith(ProjectNumber + "-", StringComparison.Ordinal)
            ? Tr("Client ID zaczyna się numerem swojego projektu, a ten jest inny.",
                "A Client ID starts with the number of its project, and this one differs.")
        : null;
}

/// <summary>
/// The invitation the host sends: the keys and the file, after the "#" of the page's address, which a browser does not
/// send to any server.
/// </summary>
public sealed record Invite(DriveKeys Keys, string FileId, string Title)
{
    private const string Mark = "#invite=";

    private static readonly Regex File = new("^[A-Za-z0-9_-]{10,200}$");

    public string Link(string page) => page.Split('#')[0] + Mark + Encode();

    private string Encode()
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(
            new Said(Keys.ClientId, Keys.ApiKey, Keys.ProjectNumber, FileId, Title));
        return Convert.ToBase64String(json).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    /// <summary>Whether the address carries an invitation, good or not.</summary>
    public static bool Carried(string address) => address.Contains(Mark, StringComparison.Ordinal);

    /// <summary>The invitation of the address; null where there is none, or what there is does not look right.</summary>
    public static Invite? TryRead(string address)
    {
        var at = address.IndexOf(Mark, StringComparison.Ordinal);
        if (at < 0 || address.Length > 4000)
        {
            return null;
        }

        var text = address[(at + Mark.Length)..].Trim().Replace('-', '+').Replace('_', '/');
        try
        {
            var json = Encoding.UTF8.GetString(Convert.FromBase64String(text.PadRight((text.Length + 3) / 4 * 4, '=')));
            if (JsonSerializer.Deserialize<Said>(json) is not { c: { } client, k: { } key, p: { } number, f: { } file } said)
            {
                return null;
            }

            var keys = new DriveKeys(client, key, number);
            return keys.Problem() is null && File.IsMatch(file)
                ? new(keys, file, said.n is { Length: <= 80 } title ? title : "")
                : null;
        }
        catch (Exception e) when (e is FormatException or JsonException)
        {
            return null;
        }
    }

    // short names, as they go into a link
    private sealed record Said(string? c, string? k, string? p, string? f, string? n);
}
