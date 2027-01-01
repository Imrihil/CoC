using CoC.Game;

namespace CoC.Online;

/// <summary>What the last look at the Drive has to tell.</summary>
public enum OnlineNews
{
    None,

    /// <summary>The other side has moved, and it is here.</summary>
    Received,

    /// <summary>The other side had moved first: what was done here was set aside.</summary>
    Conflict,

    /// <summary>The file, or the game here, cannot be read or sent.</summary>
    Unreadable,
}

/// <summary>
/// The games played with somebody on another device, through a file of Google Drive: making one, joining one, and
/// keeping the open one in step with the file. There is one for the page.
/// </summary>
public sealed class OnlineSession(
    GameStore store, CardStore cards, IGameDrive drive, IDrivePage page, DriveToken token, TimeProvider? clock = null)
{
    private static readonly TimeSpan FirstWait = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan LongestWait = TimeSpan.FromMinutes(1);

    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private Task? _starting;
    private TimeSpan _wait = FirstWait;
    private DateTimeOffset _notBefore;

    /// <summary>The keys, a link or what there is to tell has changed.</summary>
    public event Action? Changed;

    public DriveKeys? Keys { get; private set; }

    /// <summary>The invitation the page was opened with, until it is taken up or turned down.</summary>
    public Invite? Invitation { get; private set; }

    /// <summary>The page was opened with a link that is not a whole invitation.</summary>
    public bool BadInvitation { get; private set; }

    /// <summary>An invitation taken up: what is left is to sign in and pick the file.</summary>
    public Invite? Joining { get; private set; }

    public bool SignedIn => token.Value is not null;

    /// <summary>A call to the Drive is under way.</summary>
    public bool Busy { get; private set; }

    /// <summary>Why the last call to the Drive failed; null after one that did not.</summary>
    public DriveProblem? Trouble { get; private set; }

    public OnlineNews News { get; private set; }

    /// <summary>What was said of the last failure, for whoever has to find the cause.</summary>
    public string? Detail { get; private set; }

    /// <summary>The address of the app, for Google Cloud's list of origins.</summary>
    public string Address => page.Address;

    /// <summary>Reads what the page was opened with; once, however often it is asked for.</summary>
    public Task StartAsync() => _starting ??= Start();

    private async Task Start()
    {
        Keys = await page.KeysAsync();
        if (await page.TakeInvitationAsync() is { } address)
        {
            Invitation = Invite.TryRead(address);
            BadInvitation = Invitation is null;
        }

        if (Keys is not null)
        {
            await Prepare();
        }

        Tell();
    }

    public async Task KeepKeysAsync(DriveKeys? keys)
    {
        keys = keys?.Trimmed();
        await page.KeepKeysAsync(keys);
        Keys = keys;
        // a token is of the client that asked for it
        token.Drop();
        if (keys is not null)
        {
            await Prepare();
        }

        Tell();
    }

    // Google's scripts, so that the window of the sign-in opens straight from the click
    private async Task Prepare()
    {
        try
        {
            await page.PrepareAsync(Keys!);
        }
        catch (DriveException e)
        {
            Fail(e);
        }
    }

    public void DismissBadInvitation()
    {
        BadInvitation = false;
        Tell();
    }

    /// <summary>The guest agrees: the keys of the host are kept, and the file waits to be picked.</summary>
    public async Task AcceptInvitationAsync()
    {
        if (Invitation is not { } invitation)
        {
            return;
        }

        Invitation = null;
        Joining = invitation;
        if (invitation.Keys != Keys)
        {
            await KeepKeysAsync(invitation.Keys);
        }

        Tell();
    }

    public void DeclineInvitation()
    {
        Invitation = null;
        Joining = null;
        Tell();
    }

    public async Task<bool> SignInAsync()
    {
        if (Keys is not { } keys)
        {
            return false;
        }

        try
        {
            var (held, seconds) = await page.SignInAsync(keys);
            token.Keep(held, seconds);
            Trouble = null;
            _notBefore = default;
            Tell();
            return true;
        }
        catch (DriveException e)
        {
            Fail(e);
            return false;
        }
    }

    /// <summary>What this browser knows of the file the game is shared through; null for one that is not.</summary>
    public OnlineLink? LinkOf(string name) =>
        store.ReadNote(name) is { } note ? OnlineLink.TryDeserialize(note) : null;

    public DeviceSeats? SeatsOf(string name, GameState game) => LinkOf(name)?.Seats(game);

    /// <summary>The colors that players sit behind, which can be shared out between two devices.</summary>
    public static IReadOnlyList<PlayerColor> People(GameState game) =>
        [.. game.Seating.Where(game.Players.Contains).Where(color => !game.IsBot(color) && !game.IsIbo(color))];

    /// <summary>
    /// Whether the game can be shared with such a guest: one in play, each side with a player of its own.
    /// </summary>
    public static bool CanShare(GameState game, IReadOnlyCollection<PlayerColor> guest)
    {
        var people = People(game);
        return game.Phase == GamePhase.Play && guest.Count > 0 && guest.All(people.Contains)
               && guest.Count < people.Count;
    }

    /// <summary>Puts the game in a file of the host's Drive and lets the guest in.</summary>
    public async Task<bool> HostAsync(
        string name, GameState game, string email, IReadOnlyList<PlayerColor> guest)
    {
        if (Busy || LinkOf(name) is not null || !CanShare(game, guest) || cards.Snapshot(name) is not { } hands)
        {
            return false;
        }

        var content = OnlineFile.Write(name, game, hands, guest);
        var made = await Call(async () =>
        {
            var stamp = await drive.CreateAsync($"{name} – Clash of Cultures.json", content);
            Keep(name, new OnlineLink
            {
                FileId = stamp.Id,
                Host = true,
                Guest = [.. guest],
                Title = name,
                Revision = stamp.Revision,
                Synced = OnlineFile.Fingerprint(content),
            });
        });
        // the game is linked even where the guest could not be let in: that can be tried again
        return made && await ShareAsync(name, email);
    }

    public async Task<bool> ShareAsync(string name, string email)
    {
        if (LinkOf(name) is not { Host: true } link)
        {
            return false;
        }

        return await Call(async () =>
        {
            await drive.ShareAsync(link.FileId, email.Trim());
            link = LinkOf(name) ?? link;
            link.Email = email.Trim();
            Keep(name, link);
        });
    }

    /// <summary>The link to send the guest; null while there is nothing to send.</summary>
    public string? InvitationFor(string name) =>
        Keys is { } keys && LinkOf(name) is { Host: true } link
            ? new Invite(keys, link.FileId, link.Title).Link(page.Address)
            : null;

    public Task CopyAsync(string text) => page.CopyAsync(text);

    /// <summary>
    /// Has the guest pick the file, which lets the app at it, and makes a game of it here; the one already made of it
    /// where there is one. Null where nothing came of it.
    /// </summary>
    public async Task<(string Name, GameState Game)?> JoinAsync()
    {
        if (Busy || Joining is not { } invitation || Keys is not { } keys)
        {
            return null;
        }

        (string, GameState)? joined = null;
        await Call(async () =>
        {
            if (token.Value is not { } held)
            {
                throw new DriveException(DriveProblem.SignedOut, "No token.");
            }

            if (!await page.PickAsync(keys, held, invitation.FileId))
            {
                return;
            }

            if (store.Names().FirstOrDefault(name => LinkOf(name)?.FileId == invitation.FileId) is { } had
                && store.Open(had) is { } open)
            {
                Joining = null;
                joined = (had, open);
                return;
            }

            var (content, revision) = await drive.ReadAsync(invitation.FileId);
            if (OnlineFile.TryRead(content) is not { Read.Game.Phase: GamePhase.Play } there)
            {
                News = OnlineNews.Unreadable;
                return;
            }

            var title = there.Read.Name ?? invitation.Title;
            var name = store.FreeName(title);
            // first, so that no cards left behind under the name come into the game
            cards.Restore(name, there.Read.Cards ?? "");
            if (store.Add(name, there.Read.Game) is not { } game || cards.Snapshot(name) is not { } hands)
            {
                return;
            }

            Keep(name, new OnlineLink
            {
                FileId = invitation.FileId,
                Host = false,
                Guest = [.. there.Guest],
                Title = title,
                Revision = revision,
                Synced = OnlineFile.Fingerprint(OnlineFile.Write(title, game, hands, there.Guest)),
            });
            Joining = null;
            joined = (name, game);
        });
        Tell();
        return joined;
    }

    /// <summary>Has the file picked again, where the app has lost its way to it.</summary>
    public async Task PickAgainAsync(string name)
    {
        if (LinkOf(name) is { } link && Keys is { } keys && token.Value is { } held)
        {
            await Call(async () => await page.PickAsync(keys, held, link.FileId));
            _notBefore = default;
        }
    }

    /// <summary>
    /// One look at the file of the open game, and whatever it calls for. Nothing for a game that is not shared, without
    /// a token, while another call is under way, or so soon after a failed one.
    /// </summary>
    /// <param name="now">Asked for by hand: not held back by an earlier failure.</param>
    public async Task<SyncOutcome?> SyncAsync(string name, GameState game, bool now = false)
    {
        if (Busy || !SignedIn || (!now && _clock.GetUtcNow() < _notBefore) || LinkOf(name) is not { } link)
        {
            return null;
        }

        SyncOutcome? outcome = null;
        var trouble = Trouble;
        var news = News;
        Busy = true;
        try
        {
            outcome = await DriveSync.RunAsync(drive, new Local(this, name, game, link), link, kept =>
            {
                // not where the game has been unlinked while the file was on its way
                if (LinkOf(name)?.FileId == kept.FileId)
                {
                    Keep(name, kept);
                }
            });
            Succeeded();
            News = outcome switch
            {
                SyncOutcome.Received => News == OnlineNews.Conflict ? News : OnlineNews.Received,
                SyncOutcome.Conflict => OnlineNews.Conflict,
                SyncOutcome.Unreadable => OnlineNews.Unreadable,
                SyncOutcome.Sent => OnlineNews.None,
                _ => News,
            };
        }
        catch (DriveException e)
        {
            Fail(e);
        }
        finally
        {
            Busy = false;
        }

        // a look that changes nothing is not worth drawing the page again for
        if (outcome is not (null or SyncOutcome.Unchanged) || trouble != Trouble || news != News)
        {
            Tell();
        }

        return outcome;
    }

    public void DismissNews()
    {
        News = OnlineNews.None;
        Tell();
    }

    /// <summary>The game stays in this browser and is no longer kept in step with the file.</summary>
    public void Leave(string name)
    {
        store.WriteNote(name, null);
        Trouble = null;
        News = OnlineNews.None;
        Tell();
    }

    private void Keep(string name, OnlineLink link) => store.WriteNote(name, link.Serialize());

    private async Task<bool> Call(Func<Task> call)
    {
        Busy = true;
        try
        {
            await call();
            Succeeded();
            return true;
        }
        catch (DriveException e)
        {
            Fail(e);
            return false;
        }
        finally
        {
            Busy = false;
            Tell();
        }
    }

    private void Succeeded()
    {
        Trouble = null;
        Detail = null;
        _wait = FirstWait;
        _notBefore = default;
    }

    private void Fail(DriveException e)
    {
        Trouble = e.Problem;
        Detail = e.Message;
        if (e.Problem == DriveProblem.SignedOut)
        {
            token.Drop();
        }
        else
        {
            // the longer it lasts, the more seldom it is tried; what will not mend by itself, seldom from the start
            var passing = e.Problem is DriveProblem.Offline or DriveProblem.Busy;
            _notBefore = _clock.GetUtcNow() + (passing ? _wait : LongestWait);
            _wait = TimeSpan.FromTicks(Math.Min(_wait.Ticks * 2, LongestWait.Ticks));
        }

        Tell();
    }

    private void Tell() => Changed?.Invoke();

    private sealed class Local(OnlineSession session, string name, GameState game, OnlineLink link) : ISyncedGame
    {
        public bool Wanted => session.Store.Holds(name, game) && session.LinkOf(name)?.FileId == link.FileId;

        // a shared game is always in play; anything else under its name is not to be written over it
        public string? Snapshot() =>
            game.Phase == GamePhase.Play && session.Cards.Snapshot(name) is { } hands
                ? OnlineFile.Write(link.Title, game, hands, link.Guest)
                : null;

        public bool CanRead(string content) => OnlineFile.TryRead(content) is { Read.Game.Phase: GamePhase.Play };

        public bool Matches(string content) =>
            OnlineFile.TryRead(content) is { } there
            && Snapshot() == OnlineFile.Write(link.Title, there.Read.Game, there.Read.Cards ?? "", there.Guest);

        public void KeepAside()
        {
            if (GameSave.TryDeserialize(GameSave.Serialize(game)) is not { } copy)
            {
                return;
            }

            var aside = session.Store.FreeName($"{name} – {Tr("odłożone", "set aside")}");
            session.Cards.Copy(name, aside);
            session.Store.Add(aside, copy, open: false);
        }

        public void Adopt(string content)
        {
            var there = OnlineFile.TryRead(content)!;
            // the cards first: the change of the game is what draws the page anew
            session.Cards.Restore(name, there.Read.Cards ?? "");
            game.Adopt(there.Read.Game);
        }
    }

    private GameStore Store => store;

    private CardStore Cards => cards;
}
