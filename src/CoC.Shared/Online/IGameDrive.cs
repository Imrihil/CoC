namespace CoC.Online;

/// <summary>Why the Drive would not do what was asked of it.</summary>
public enum DriveProblem
{
    /// <summary>Nobody is signed in, or the token has run out.</summary>
    SignedOut,

    /// <summary>The Drive cannot be reached.</summary>
    Offline,

    /// <summary>There is no such file for this account, or the app has not been given it with the picker.</summary>
    NoAccess,

    /// <summary>The account may read the file and not change it.</summary>
    Denied,

    /// <summary>Too many calls, or the Drive's own trouble: to be tried again later.</summary>
    Busy,

    /// <summary>Anything else.</summary>
    Refused,
}

public sealed class DriveException(DriveProblem problem, string message, Exception? inner = null)
    : Exception(message, inner)
{
    public DriveProblem Problem { get; } = problem;
}

/// <summary>A file of the Drive: its id and the revision of its content, which changes with every write.</summary>
public sealed record DriveStamp(string Id, string Revision);

/// <summary>
/// The few things asked of Google Drive. Every one throws a <see cref="DriveException"/> where it cannot be done. The
/// Drive has no write that goes through only over a given revision, so whoever writes asks for the revision first.
/// </summary>
public interface IGameDrive
{
    Task<string> RevisionAsync(string fileId);

    Task<(string Content, string Revision)> ReadAsync(string fileId);

    Task<DriveStamp> CreateAsync(string name, string content);

    /// <returns>The revision written.</returns>
    Task<string> WriteAsync(string fileId, string content);

    /// <summary>Lets the account of the address read and change the file.</summary>
    Task ShareAsync(string fileId, string email);
}
