using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace CoC.Online;

/// <summary>
/// The Drive by its REST calls (version 3), with the token the browser holds. The files are those the app has made
/// or been given with the picker: the scope asked for, drive.file, reaches no others.
/// </summary>
/// <param name="token">The access token, or null where nobody is signed in.</param>
/// <param name="root">Where the Drive answers; another only in trials on this computer.</param>
public sealed class DriveRest(HttpClient http, Func<string?> token, Func<string?>? root = null) : IGameDrive
{
    public const string Google = "https://www.googleapis.com";

    private const string Json = "application/json";

    private string Root => root?.Invoke() ?? Google;

    private string FileUrl(string fileId) => $"{Root}/drive/v3/files/{Uri.EscapeDataString(fileId)}";

    private string UploadUrl => $"{Root}/upload/drive/v3/files";

    public async Task<string> RevisionAsync(string fileId)
    {
        using var reply = await Send(HttpMethod.Get, FileUrl(fileId) + "?fields=headRevisionId");
        return await Text(reply, "headRevisionId");
    }

    public async Task<(string Content, string Revision)> ReadAsync(string fileId)
    {
        // the revision first: a write that comes in between is then seen at the next look, not lost
        var revision = await RevisionAsync(fileId);
        using var reply = await Send(HttpMethod.Get, FileUrl(fileId) + "?alt=media");
        return (await reply.Content.ReadAsStringAsync(), revision);
    }

    public async Task<DriveStamp> CreateAsync(string name, string content)
    {
        var body = new MultipartContent("related")
        {
            new StringContent(JsonSerializer.Serialize(new { name, mimeType = Json }), Encoding.UTF8, Json),
            new StringContent(content, Encoding.UTF8, Json),
        };
        using var reply = await Send(
            HttpMethod.Post, UploadUrl + "?uploadType=multipart&fields=id,headRevisionId", body);
        return new(await Text(reply, "id"), await Text(reply, "headRevisionId"));
    }

    public async Task<string> WriteAsync(string fileId, string content)
    {
        using var reply = await Send(
            HttpMethod.Patch, $"{UploadUrl}/{Uri.EscapeDataString(fileId)}?uploadType=media&fields=headRevisionId",
            new StringContent(content, Encoding.UTF8, Json));
        return await Text(reply, "headRevisionId");
    }

    public async Task ShareAsync(string fileId, string email)
    {
        using var reply = await Send(
            HttpMethod.Post, FileUrl(fileId) + "/permissions?sendNotificationEmail=true",
            JsonContent.Create(new { role = "writer", type = "user", emailAddress = email }));
    }

    private async Task<HttpResponseMessage> Send(HttpMethod method, string url, HttpContent? body = null)
    {
        if (token() is not { } held)
        {
            throw new DriveException(DriveProblem.SignedOut, "No token.");
        }

        using var request = new HttpRequestMessage(method, url) { Content = body };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", held);
        HttpResponseMessage reply;
        try
        {
            reply = await http.SendAsync(request);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            throw new DriveException(DriveProblem.Offline, e.Message, e);
        }

        if (reply.IsSuccessStatusCode)
        {
            return reply;
        }

        using (reply)
        {
            throw await Refusal(reply);
        }
    }

    // what Google says of a call it would not take
    private static async Task<DriveException> Refusal(HttpResponseMessage reply)
    {
        var said = "";
        var reason = "";
        try
        {
            using var body = JsonDocument.Parse(await reply.Content.ReadAsStringAsync());
            var error = body.RootElement.GetProperty("error");
            said = error.TryGetProperty("message", out var message) ? message.GetString() ?? "" : "";
            reason = error.TryGetProperty("errors", out var errors) && errors.GetArrayLength() > 0
                     && errors[0].TryGetProperty("reason", out var why)
                ? why.GetString() ?? ""
                : "";
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            // the status alone has to do
        }

        var problem = reply.StatusCode switch
        {
            HttpStatusCode.Unauthorized => DriveProblem.SignedOut,
            HttpStatusCode.NotFound => DriveProblem.NoAccess,
            HttpStatusCode.TooManyRequests => DriveProblem.Busy,
            HttpStatusCode.Forbidden => reason switch
            {
                "rateLimitExceeded" or "userRateLimitExceeded" or "dailyLimitExceeded" => DriveProblem.Busy,
                "appNotAuthorizedToFile" => DriveProblem.NoAccess,
                // the box for the Drive was left unticked while signing in
                "insufficientPermissions" => DriveProblem.SignedOut,
                "insufficientFilePermissions" => DriveProblem.Denied,
                _ => DriveProblem.Refused,
            },
            >= HttpStatusCode.InternalServerError => DriveProblem.Busy,
            _ => DriveProblem.Refused,
        };
        return new(problem, $"{(int)reply.StatusCode} {reason}: {said}");
    }

    private static async Task<string> Text(HttpResponseMessage reply, string property)
    {
        try
        {
            using var body = JsonDocument.Parse(await reply.Content.ReadAsStringAsync());
            if (body.RootElement.TryGetProperty(property, out var value) && value.GetString() is { Length: > 0 } text)
            {
                return text;
            }
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            throw new DriveException(DriveProblem.Refused, "An answer that cannot be read.", e);
        }

        throw new DriveException(DriveProblem.Refused, $"An answer without {property}.");
    }
}
