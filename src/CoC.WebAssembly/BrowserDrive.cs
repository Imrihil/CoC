using CoC.Online;
using Microsoft.AspNetCore.Components.WebAssembly.Http;
using Microsoft.JSInterop;

namespace CoC.WebAssembly;

/// <summary>What the page in the browser does for a game shared over a Drive; the script is drive.js.</summary>
internal sealed class BrowserDrive(IJSRuntime js) : IDrivePage
{
    // the calls that return at once have to: a window of Google's opens only while the click still counts
    private readonly IJSInProcessRuntime _js = (IJSInProcessRuntime)js;

    private sealed record Signed(string? Token, int Seconds, string? Problem, string? Detail);

    private sealed record Choice(bool Picked, string? Problem, string? Detail);

    /// <summary>The address of the stand-in for Google, on a page of one's own machine that asks for it.</summary>
    public string? FakeRoot => _js.Invoke<string?>("cocDrive.root");

    public string Address => _js.Invoke<string>("cocDrive.address");

    public Task<DriveKeys?> KeysAsync() => Task.FromResult(_js.Invoke<DriveKeys?>("cocDrive.keys"));

    public Task KeepKeysAsync(DriveKeys? keys)
    {
        _js.InvokeVoid("cocDrive.keep", keys);
        return Task.CompletedTask;
    }

    public async Task PrepareAsync(DriveKeys keys)
    {
        if (await js.InvokeAsync<Signed?>("cocDrive.prepare") is { Problem: not null } failed)
        {
            throw new DriveException(DriveProblem.Offline, failed.Detail ?? "");
        }
    }

    public async Task<(string Token, int Seconds)> SignInAsync(DriveKeys keys)
    {
        var signed = await js.InvokeAsync<Signed>("cocDrive.signIn", keys.ClientId);
        return signed is { Token: { } token }
            ? (token, signed.Seconds)
            : throw new DriveException(
                signed.Problem == "Offline" ? DriveProblem.Offline : DriveProblem.SignedOut, signed.Detail ?? "");
    }

    public async Task<bool> PickAsync(DriveKeys keys, string token, string fileId)
    {
        var choice = await js.InvokeAsync<Choice>("cocDrive.pick",
            keys.ApiKey, keys.ProjectNumber, token, fileId, Lang.English ? "en" : "pl");
        return choice.Problem is null
            ? choice.Picked
            : throw new DriveException(DriveProblem.Offline, choice.Detail ?? "");
    }

    public Task<string?> TakeInvitationAsync() => Task.FromResult(_js.Invoke<string?>("cocDrive.invitation"));

    public async Task CopyAsync(string text)
    {
        try
        {
            await js.InvokeVoidAsync("cocDrive.copy", text);
        }
        catch (JSException)
        {
            // the link is on the screen to be copied by hand
        }
    }
}

/// <summary>
/// Calls to the Drive that the browser answers from the Drive every time, never from its cache.
/// </summary>
internal sealed class NoCache() : DelegatingHandler(new HttpClientHandler())
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.SetBrowserRequestCache(BrowserRequestCache.NoStore);
        return base.SendAsync(request, cancellationToken);
    }
}
