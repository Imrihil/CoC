namespace CoC.Online;

/// <summary>
/// What only the page in the browser can do: keep the keys, sign in with Google's window, show its picker. Google's
/// scripts are fetched by <see cref="PrepareAsync"/> and nothing else, so that without keys none ever is.
/// </summary>
public interface IDrivePage
{
    Task<DriveKeys?> KeysAsync();

    /// <summary>Null forgets them.</summary>
    Task KeepKeysAsync(DriveKeys? keys);

    /// <summary>
    /// Fetches Google's scripts, ahead of the click that signs in: a window opened after a wait is taken for a pop-up.
    /// </summary>
    Task PrepareAsync(DriveKeys keys);

    /// <summary>Google's window for signing in; throws a <see cref="DriveException"/> where no token comes of it.</summary>
    Task<(string Token, int Seconds)> SignInAsync(DriveKeys keys);

    /// <summary>
    /// Google's picker showing the one file, which gives the app access to it; false where it was closed without
    /// picking.
    /// </summary>
    Task<bool> PickAsync(DriveKeys keys, string token, string fileId);

    /// <summary>The address of the app, without anything after "#".</summary>
    string Address { get; }

    /// <summary>The address the page was opened with, if it held an invitation, which is then taken off it.</summary>
    Task<string?> TakeInvitationAsync();

    Task CopyAsync(string text);
}

/// <summary>The access token, kept in the memory of the page only, and dropped as it runs out.</summary>
public sealed class DriveToken(TimeProvider? clock = null)
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private string? _token;
    private DateTimeOffset _expires;

    public string? Value => _clock.GetUtcNow() < _expires ? _token : null;

    public void Keep(string token, int seconds)
    {
        _token = token;
        // a minute early, so that it does not run out on the way
        _expires = _clock.GetUtcNow() + TimeSpan.FromSeconds(Math.Max(0, seconds - 60));
    }

    public void Drop() => _token = null;
}
