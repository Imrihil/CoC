namespace CoC.Online;

public enum SyncOutcome
{
    /// <summary>Both are the same.</summary>
    Unchanged,

    /// <summary>What was done here is now in the file.</summary>
    Sent,

    /// <summary>What was done on the other device is now here.</summary>
    Received,

    /// <summary>
    /// The file had moved on under what was done here: the file is now here, and what was done is kept aside.
    /// </summary>
    Conflict,

    /// <summary>The file is not one this version can read; nothing was touched.</summary>
    Unreadable,

    /// <summary>The game was left or unlinked while the Drive was answering.</summary>
    Left,
}

/// <summary>The game of this device, as the synchronizing sees it.</summary>
public interface ISyncedGame
{
    /// <summary>Whether it is still the game to synchronize.</summary>
    bool Wanted { get; }

    /// <summary>The file as this device would write it now; null where the cards cannot be read.</summary>
    string? Snapshot();

    /// <summary>Whether the content says the same as this device does; false for what cannot be read.</summary>
    bool Matches(string content);

    bool CanRead(string content);

    /// <summary>A copy of this device's game, before it gives way.</summary>
    void KeepAside();

    /// <summary>Puts the content in the place of this device's game.</summary>
    void Adopt(string content);
}

/// <summary>
/// One look at the shared file. The file wins: a change made here is written only over the revision it was made on,
/// which is asked for right before writing, as the Drive has no write of its own that would see to it.
/// </summary>
public static class DriveSync
{
    public static async Task<SyncOutcome> RunAsync(
        IGameDrive drive, ISyncedGame game, OnlineLink link, Action<OnlineLink> keep)
    {
        var revision = await drive.RevisionAsync(link.FileId);
        if (!game.Wanted)
        {
            return SyncOutcome.Left;
        }

        if (revision != link.Revision)
        {
            var (content, read) = await drive.ReadAsync(link.FileId);
            if (!game.Wanted)
            {
                return SyncOutcome.Left;
            }

            if (!game.CanRead(content))
            {
                return SyncOutcome.Unreadable;
            }

            var lost = game.Snapshot() is { } mine
                       && OnlineFile.Fingerprint(mine) != link.Synced && !game.Matches(content);
            if (lost)
            {
                game.KeepAside();
            }

            game.Adopt(content);
            link.Revision = read;
            link.Synced = game.Snapshot() is { } now ? OnlineFile.Fingerprint(now) : "";
            keep(link);
            return lost ? SyncOutcome.Conflict : SyncOutcome.Received;
        }

        if (game.Snapshot() is not { } here)
        {
            return SyncOutcome.Unreadable;
        }

        var print = OnlineFile.Fingerprint(here);
        if (print == link.Synced)
        {
            return SyncOutcome.Unchanged;
        }

        // what is done while this goes out is seen at the next look, as it will not match the print
        link.Revision = await drive.WriteAsync(link.FileId, here);
        link.Synced = print;
        keep(link);
        return SyncOutcome.Sent;
    }
}
