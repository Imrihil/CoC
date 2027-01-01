using CoC.Game;
using CoC.Online;
using Microsoft.Extensions.Logging.Abstractions;

namespace CoC.Tests;

// two devices, each with its own saves and cards, and a Drive of our own making between them
public sealed class OnlineTests : IDisposable
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;
    private const string Game = "razem";

    private static readonly DriveKeys Keys = new(
        "123456789012-abcdefghijklmnop.apps.googleusercontent.com", "AIzaSyA0123456789abcdefghijklmnopqrstu",
        "123456789012");

    private readonly string _folder = Directory.CreateTempSubdirectory("coc-online").FullName;
    private readonly FakeDrive _drive = new();
    private readonly FakeClock _clock = new();
    private readonly Device _host;
    private readonly Device _guest;

    public OnlineTests()
    {
        _host = new Device(Path.Combine(_folder, "host"), _drive, _clock);
        _guest = new Device(Path.Combine(_folder, "guest"), _drive, _clock);
    }

    public void Dispose()
    {
        _host.Cards.Dispose();
        _guest.Cards.Dispose();
        Directory.Delete(_folder, true);
    }

    // ----- making and joining a game -----

    [Fact]
    public async Task The_guest_gets_the_game_and_the_keys_with_the_invitation()
    {
        var host = await Host();
        Assert.Equal([("file-000001", "friend@example.com")], _drive.Shared);
        Assert.Equal("friend@example.com", _host.Online.LinkOf(Game)!.Email);

        var (name, guest) = await Join();

        Assert.Equal(Game, name);
        Assert.Equal(Keys, _guest.Page.Keys);
        Assert.Equal(Keys, _guest.Page.PickedWith);
        Assert.Equal(GameSave.Serialize(host), GameSave.Serialize(guest));
        Assert.Equal(_host.Cards.Snapshot(Game), _guest.Cards.Snapshot(name));
        var seats = _guest.Online.SeatsOf(name, guest)!;
        Assert.False(seats.Host);
        Assert.Equal([Red], seats.Colors);
        var own = _host.Online.SeatsOf(Game, host)!;
        Assert.True(own.Host);
        Assert.Equal([Blue], own.Colors);
    }

    [Fact]
    public async Task Picking_the_file_again_opens_the_game_already_joined()
    {
        await Host();
        var (name, guest) = await Join();
        _guest.Page.Invitation = _host.Online.InvitationFor(Game);
        var again = new OnlineSession(
            _guest.Store, _guest.Cards, _drive, _guest.Page, _guest.Token, _clock);
        await again.StartAsync();
        await again.AcceptInvitationAsync();
        Assert.True(await again.SignInAsync());

        var joined = await again.JoinAsync();

        Assert.Equal((name, guest), joined);
        Assert.Single(_guest.Store.Names());
    }

    [Fact]
    public async Task A_game_of_the_same_name_is_not_written_over()
    {
        await Host();
        Assert.NotNull(_guest.Store.Create(Game));
        var mine = GameSave.Serialize(_guest.Store.Open(Game)!);

        var (name, _) = await Join();

        Assert.NotEqual(Game, name);
        Assert.Equal(mine, GameSave.Serialize(_guest.Store.Open(Game)!));
        Assert.Null(_guest.Online.LinkOf(Game));
    }

    [Fact]
    public async Task Only_a_game_on_the_way_with_a_player_on_each_side_is_shared()
    {
        var game = Table();
        Assert.False(OnlineSession.CanShare(game, []));
        Assert.False(OnlineSession.CanShare(game, [Blue, Red]));
        Assert.False(OnlineSession.CanShare(game, [PlayerColor.Green]));
        Assert.True(OnlineSession.CanShare(game, [Red]));
        Assert.False(OnlineSession.CanShare(GameState.Standard(), [Red]));

        await _host.Ready();
        var standard = GameState.Standard();
        Assert.NotNull(_host.Store.Add(Game, standard));
        Assert.False(await _host.Online.HostAsync(Game, standard, "friend@example.com", [Red]));
        Assert.Empty(_drive.Files);
    }

    [Fact]
    public async Task A_guest_not_let_in_can_be_let_in_later()
    {
        await _host.Ready();
        var game = _host.Store.Add(Game, Table())!;
        _drive.RefuseShare = true;

        Assert.False(await _host.Online.HostAsync(Game, game, "friend@example.com", [Red]));

        Assert.NotNull(_host.Online.LinkOf(Game));
        Assert.Null(_host.Online.LinkOf(Game)!.Email);
        Assert.Equal(DriveProblem.Refused, _host.Online.Trouble);
        _drive.RefuseShare = false;
        Assert.True(await _host.Online.ShareAsync(Game, " friend@example.com "));
        Assert.Equal("friend@example.com", _host.Online.LinkOf(Game)!.Email);
        Assert.Null(_host.Online.Trouble);
    }

    // ----- keeping in step -----

    [Fact]
    public async Task A_move_on_either_side_comes_to_the_other()
    {
        var host = await Host();
        var (name, guest) = await Join();
        Assert.Equal(SyncOutcome.Unchanged, await _host.Online.SyncAsync(Game, host));
        Assert.Equal(SyncOutcome.Unchanged, await _guest.Online.SyncAsync(name, guest));
        var changes = 0;
        guest.Changed += () => changes++;

        Assert.True(host.EndTurn());
        Assert.True(host.CanUndo);
        Assert.Equal(SyncOutcome.Sent, await _host.Online.SyncAsync(Game, host));
        Assert.Equal(SyncOutcome.Received, await _guest.Online.SyncAsync(name, guest));

        Assert.Equal(1, changes);
        Assert.Equal(GameSave.Serialize(host), GameSave.Serialize(guest));
        Assert.Equal(OnlineNews.Received, _guest.Online.News);
        Assert.Equal(Red, guest.CurrentPlayer);
        // the turn is kept in the guest's save too
        Assert.Equal(GameSave.Serialize(guest), GameSave.Serialize(_guest.Store.Peek(name)!));
        // nothing of the other side is taken back here, and one's own turn still can be until the other moves
        Assert.False(guest.CanUndo);
        Assert.Equal(SyncOutcome.Unchanged, await _host.Online.SyncAsync(Game, host));
        Assert.True(host.CanUndo);

        Assert.True(guest.EndTurn());
        Assert.Equal(SyncOutcome.Sent, await _guest.Online.SyncAsync(name, guest));
        Assert.Equal(SyncOutcome.Received, await _host.Online.SyncAsync(Game, host));
        Assert.False(host.CanUndo);
        Assert.Equal(GameSave.Serialize(guest), GameSave.Serialize(host));
        Assert.Single(_host.Store.Names());
    }

    [Fact]
    public async Task The_one_who_sends_second_gives_way_and_keeps_a_copy()
    {
        var host = await Host();
        var (name, guest) = await Join();
        Assert.True(host.ChangeAmount(Blue, Resource.Wood, 2));
        Assert.True(guest.ChangeAmount(Red, Resource.Wood, 3));
        var mine = GameSave.Serialize(guest);
        Assert.Equal(SyncOutcome.Sent, await _host.Online.SyncAsync(Game, host));

        Assert.Equal(SyncOutcome.Conflict, await _guest.Online.SyncAsync(name, guest));

        Assert.Equal(GameSave.Serialize(host), GameSave.Serialize(guest));
        Assert.Equal(OnlineNews.Conflict, _guest.Online.News);
        var aside = Assert.Single(_guest.Store.Names(), other => other != name);
        Assert.Equal(mine, GameSave.Serialize(_guest.Store.Peek(aside)!));
        Assert.Null(_guest.Online.LinkOf(aside));
        Assert.Equal(name, _guest.Store.CurrentName);
    }

    [Fact]
    public async Task The_same_move_made_on_both_sides_sets_nothing_aside()
    {
        var host = await Host();
        var (name, guest) = await Join();
        Assert.True(host.ChangeAmount(Blue, Resource.Wood, 2));
        Assert.True(guest.ChangeAmount(Blue, Resource.Wood, 2));
        Assert.Equal(SyncOutcome.Sent, await _host.Online.SyncAsync(Game, host));

        Assert.Equal(SyncOutcome.Received, await _guest.Online.SyncAsync(name, guest));

        Assert.Single(_guest.Store.Names());
    }

    [Fact]
    public async Task Without_the_network_the_move_waits_and_goes_out_later()
    {
        var host = await Host();
        var (name, guest) = await Join();
        Assert.True(host.EndTurn());
        _drive.Broken = DriveProblem.Offline;

        Assert.Null(await _host.Online.SyncAsync(Game, host));
        Assert.Equal(DriveProblem.Offline, _host.Online.Trouble);
        var calls = _drive.Calls;

        // not tried again at once, unless asked by hand
        _drive.Broken = null;
        Assert.Null(await _host.Online.SyncAsync(Game, host));
        Assert.Equal(calls, _drive.Calls);
        _clock.Pass(6);
        Assert.Equal(SyncOutcome.Sent, await _host.Online.SyncAsync(Game, host));
        Assert.Null(_host.Online.Trouble);
        Assert.Equal(SyncOutcome.Received, await _guest.Online.SyncAsync(name, guest));
        Assert.Equal(GameSave.Serialize(host), GameSave.Serialize(guest));
    }

    [Fact]
    public async Task A_token_run_out_asks_for_the_sign_in_again_and_nothing_is_lost()
    {
        var host = await Host();
        Assert.True(host.EndTurn());

        _clock.Pass(3600);
        Assert.False(_host.Online.SignedIn);
        Assert.Null(await _host.Online.SyncAsync(Game, host));
        Assert.True(await _host.Online.SignInAsync());
        _drive.Broken = DriveProblem.SignedOut;
        Assert.Null(await _host.Online.SyncAsync(Game, host));
        Assert.False(_host.Online.SignedIn);

        _drive.Broken = null;
        Assert.True(await _host.Online.SignInAsync());
        Assert.Equal(SyncOutcome.Sent, await _host.Online.SyncAsync(Game, host));
    }

    [Fact]
    public async Task What_cannot_be_read_is_left_alone()
    {
        var host = await Host();
        var was = GameSave.Serialize(host);
        _drive.Put("file-000001", "{}");

        Assert.Equal(SyncOutcome.Unreadable, await _host.Online.SyncAsync(Game, host));

        Assert.Equal(was, GameSave.Serialize(host));
        Assert.Equal("{}", _drive.Files["file-000001"].Content);
        Assert.Equal(OnlineNews.Unreadable, _host.Online.News);
    }

    [Fact]
    public async Task A_game_left_or_deleted_is_no_longer_shared()
    {
        var host = await Host();
        var (name, guest) = await Join();

        _guest.Online.Leave(name);
        Assert.Null(_guest.Online.LinkOf(name));
        Assert.Null(await _guest.Online.SyncAsync(name, guest));

        Assert.True(_host.Store.Delete(Game, "inna"));
        Assert.Null(_host.Online.LinkOf(Game));
        var next = _host.Store.Add(Game, Table())!;
        Assert.Null(_host.Online.LinkOf(Game));
        Assert.Null(await _host.Online.SyncAsync(Game, next));
    }

    [Fact]
    public async Task A_game_started_over_under_the_link_is_not_sent()
    {
        var host = await Host();
        var there = _drive.Files["file-000001"].Content;
        host.StartOver();

        Assert.Equal(SyncOutcome.Unreadable, await _host.Online.SyncAsync(Game, host));

        Assert.Equal(there, _drive.Files["file-000001"].Content);
    }

    // ----- the table taken over -----

    [Theory]
    [InlineData("midgame.json")]
    [InlineData("every-field.json")]
    public void A_table_taken_over_is_the_same_in_everything_a_save_holds(string fixture)
    {
        var there = GameSave.TryDeserialize(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", fixture)))!;
        var here = GameState.Standard();
        Assert.True(here.SetBot(Red, true));
        Assert.True(here.SetIbo(Blue, true));

        here.Adopt(there);

        Assert.Equal(GameSave.Serialize(there), GameSave.Serialize(here));
    }

    // a game of bots gives a table in every sort of state; taken over, and written into the shared file and read back,
    // it has to say the same, or a move of one's own would be seen where there is none
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Every_state_of_a_game_goes_through_the_file_as_it_is(int seed)
    {
        var dice = new Random(seed);
        var game = new GameState(2, 2);
        Assert.True(game.UseStandardMap(3));
        foreach (var color in game.Seating.Where(c => game.StartFields(c).Count > 0).ToList())
        {
            Assert.True(game.SetBot(color, true));
        }

        Assert.True(game.SetCivilizationMode(CivilizationMode.Random));
        game.Cards = _host.Cards.For(Game, dice);
        game.IboDice = dice;
        game.TileDraw = dice;
        game.Lots = dice;
        Assert.True(game.AcceptMap(dice));
        var here = GameState.Standard();
        var brain = new HeuristicBrain();
        for (var at = 0; at < 300 && game.Stage != GameStage.Over; at++)
        {
            Assert.NotNull(Bot.Step(game, brain, dice));
            if (at % 15 != 0)
            {
                continue;
            }

            var file = OnlineFile.Write(Game, game, _host.Cards.Snapshot(Game)!, [Red]);
            var read = OnlineFile.TryRead(file)!;
            here.Adopt(read.Read.Game);
            Assert.Equal(file, OnlineFile.Write(Game, here, read.Read.Cards!, read.Guest));
        }
    }

    // ----- who sees and says what -----

    [Fact]
    public void Each_device_sees_its_own_hand_and_speaks_for_its_own_color()
    {
        var game = Table();
        Assert.True(game.Here(Red));
        Assert.True(game.Runs);
        Assert.True(game.HandHidden(Red, turnedOver: false));
        Assert.False(game.HandHidden(Red, turnedOver: true));

        game.Device = new DeviceSeats([Red], Host: false);

        Assert.False(game.Runs);
        Assert.True(game.Here(Red));
        Assert.False(game.Here(Blue));
        Assert.False(game.Here(PlayerColor.Barbarians));
        // its own hand at any time, the other one never, whatever is turned over
        Assert.False(game.HandHidden(Red, turnedOver: false));
        Assert.True(game.HandHidden(Blue, turnedOver: false));
        Assert.True(game.HandHidden(Blue, turnedOver: true));
        Assert.Equal(Blue, game.Mover);
        Assert.False(game.MovesHere);
        Assert.True(game.EndTurn());
        Assert.True(game.MovesHere);
    }

    [Fact]
    public void A_side_with_nobody_behind_it_is_spoken_for_by_the_player_across()
    {
        var game = Table();
        game.Device = new DeviceSeats([Red], Host: false);
        var battle = new Battle
        {
            Attacker = new BattleSide { Color = PlayerColor.Barbarians },
            Defender = new BattleSide { Color = Red },
        };

        Assert.Equal(Red, game.SpeakerOf(battle, attacker: true));
        Assert.True(game.HereFor(battle, attacker: true));
        battle.Attacker.Color = Blue;
        Assert.False(game.HereFor(battle, attacker: true));
        Assert.True(game.HereFor(battle, attacker: false));
    }

    [Fact]
    public void Across_two_devices_the_players_say_in_turn_whether_they_keep_the_card()
    {
        var game = Table();
        var card = new Card("E1", CardKind.Event, "Wydarzenie") { Keepable = true };
        game.Cards = new Lying(card);
        game.Turn.EventDue = Blue;
        Assert.True(game.ChangeAmount(Blue, Resource.CultureToken, 3));
        Assert.True(game.ChangeAmount(Red, Resource.CultureToken, 3));
        game.Device = new DeviceSeats([Red], Host: false);

        // whoever drew it answers first, and the card waits for them
        Assert.Equal(Blue, game.KeepAsked(card));
        Assert.True(game.KeeperElsewhere(card));

        game.Device = new DeviceSeats([Blue], Host: true);
        Assert.True(game.PassKeeping(Blue, card.Id));
        Assert.False(game.PassKeeping(Blue, card.Id));
        Assert.Equal(Red, game.KeepAsked(card));
        Assert.True(game.KeeperElsewhere(card));

        game.Device = new DeviceSeats([Red], Host: false);
        Assert.False(game.KeeperElsewhere(card));
    }

    [Fact]
    public void On_the_other_devices_turn_the_map_is_only_looked_at()
    {
        var game = Table();
        var flow = new ActionFlow(game);
        var city = new HexCoord(1, 1);
        game.Device = new DeviceSeats([Red], Host: false);

        Assert.False(flow.CanDragFrom(city));
        Assert.False(flow.Click(city));
        Assert.Empty(flow.Marks());

        game.Device = new DeviceSeats([Blue], Host: true);
        Assert.True(flow.CanDragFrom(city));
    }

    private sealed class Lying(Card card) : ICardSource
    {
        public Card? OnTable => card;

        public IReadOnlyList<Card> Hand(PlayerColor color) => [];

        public Card? Draw(PlayerColor color, CardKind kind, IReadOnlyCollection<string> held) => null;
    }

    // ----- what the app calls the Drive with -----

    [Fact]
    public void The_invitation_carries_the_keys_and_the_file_after_the_mark()
    {
        var invite = new Invite(Keys, "1AbC_def-0123456789", "Sobotnia gra ąę");

        var link = invite.Link("https://example.com/CoC/#old");

        Assert.StartsWith("https://example.com/CoC/#invite=", link);
        Assert.DoesNotContain(Keys.ApiKey, link);
        Assert.True(Invite.Carried(link));
        Assert.Equal(invite, Invite.TryRead(link));
    }

    [Theory]
    [InlineData("https://example.com/CoC/")]
    [InlineData("https://example.com/CoC/#invite=")]
    [InlineData("https://example.com/CoC/#invite=%%%")]
    [InlineData("https://example.com/CoC/#invite=eyJjIjoieCJ9")]
    public void Anything_else_is_no_invitation(string address) => Assert.Null(Invite.TryRead(address));

    [Fact]
    public void An_invitation_with_a_key_that_does_not_look_like_one_is_refused()
    {
        var bad = new Invite(Keys with { ApiKey = "<script>" }, "1AbC_def-0123456789", "x");

        Assert.Null(Invite.TryRead(bad.Link("https://example.com/")));
    }

    [Fact]
    public void Keys_are_checked_for_their_look()
    {
        Assert.Null(Keys.Problem());
        Assert.Null((Keys with { ApiKey = $" {Keys.ApiKey}\n" }).Trimmed().Problem());
        Assert.NotNull((Keys with { ClientId = "abc" }).Problem());
        Assert.NotNull((Keys with { ApiKey = "short" }).Problem());
        Assert.NotNull((Keys with { ProjectNumber = "12x" }).Problem());
        Assert.NotNull((Keys with { ProjectNumber = "999999999999" }).Problem());
    }

    // ----- the table and the devices -----

    // two players in play on a small plain, neither of them the app
    private static GameState Table()
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(new HexCoord(1, 1), Blue));
        Assert.True(game.ToggleStartField(new HexCoord(6, 2), Red));
        Assert.True(AcceptWithInfantry(game));
        Assert.Equal(Blue, game.CurrentPlayer);
        return game;
    }

    // the host's game on the Drive, the guest to play red
    private async Task<GameState> Host()
    {
        await _host.Ready();
        var game = _host.Store.Add(Game, Table())!;
        Assert.True(await _host.Online.HostAsync(Game, game, "friend@example.com", [Red]));
        return game;
    }

    private async Task<(string Name, GameState Game)> Join()
    {
        _guest.Page.Invitation = _host.Online.InvitationFor(Game);
        await _guest.Online.StartAsync();
        await _guest.Online.AcceptInvitationAsync();
        Assert.True(await _guest.Online.SignInAsync());
        var joined = await _guest.Online.JoinAsync();
        Assert.NotNull(joined);
        Assert.Null(_guest.Online.Joining);
        return joined.Value;
    }

    private sealed class Device
    {
        public Device(string folder, FakeDrive drive, FakeClock clock)
        {
            var root = new DirectoryInfo(AppContext.BaseDirectory);
            while (!Directory.Exists(Path.Combine(root.FullName, "src", "CoC.Web", "Decks")))
            {
                root = root.Parent!;
            }

            Store = new GameStore(Path.Combine(folder, "game.json"), NullLogger<GameStore>.Instance);
            Cards = new CardStore(Path.Combine(root.FullName, "src", "CoC.Web", "Decks"), folder,
                NullLogger<CardStore>.Instance);
            Token = new DriveToken(clock);
            Online = new OnlineSession(Store, Cards, drive, Page, Token, clock);
        }

        public GameStore Store { get; }

        public CardStore Cards { get; }

        public DriveToken Token { get; }

        public FakePage Page { get; } = new();

        public OnlineSession Online { get; }

        public async Task Ready()
        {
            await Online.KeepKeysAsync(Keys);
            Assert.True(await Online.SignInAsync());
        }
    }

    private sealed class FakeClock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 12, 31, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;

        public void Pass(int seconds) => _now += TimeSpan.FromSeconds(seconds);
    }

    private sealed class FakePage : IDrivePage
    {
        public DriveKeys? Keys { get; private set; }

        public DriveKeys? PickedWith { get; private set; }

        public string? Invitation { get; set; }

        public string Address => "https://example.com/CoC/";

        public Task<DriveKeys?> KeysAsync() => Task.FromResult(Keys);

        public Task KeepKeysAsync(DriveKeys? keys)
        {
            Keys = keys;
            return Task.CompletedTask;
        }

        public Task PrepareAsync(DriveKeys keys) => Task.CompletedTask;

        public Task<(string Token, int Seconds)> SignInAsync(DriveKeys keys) => Task.FromResult(("token", 3600));

        public Task<bool> PickAsync(DriveKeys keys, string token, string fileId)
        {
            PickedWith = keys;
            return Task.FromResult(true);
        }

        public Task<string?> TakeInvitationAsync()
        {
            var taken = Invitation;
            Invitation = null;
            return Task.FromResult(taken);
        }

        public Task CopyAsync(string text) => Task.CompletedTask;
    }

    private sealed class FakeDrive : IGameDrive
    {
        public Dictionary<string, (string Content, int Revision)> Files { get; } = [];

        public List<(string File, string Email)> Shared { get; } = [];

        public DriveProblem? Broken { get; set; }

        public bool RefuseShare { get; set; }

        public int Calls { get; private set; }

        public void Put(string fileId, string content) => Files[fileId] = (content, Files[fileId].Revision + 1);

        public Task<string> RevisionAsync(string fileId) => Task.FromResult($"r{Find(fileId).Revision}");

        public Task<(string Content, string Revision)> ReadAsync(string fileId)
        {
            var file = Find(fileId);
            return Task.FromResult((file.Content, $"r{file.Revision}"));
        }

        public Task<DriveStamp> CreateAsync(string name, string content)
        {
            Reach();
            var id = $"file-{Files.Count + 1:D6}";
            Files[id] = (content, 1);
            return Task.FromResult(new DriveStamp(id, "r1"));
        }

        public Task<string> WriteAsync(string fileId, string content)
        {
            Find(fileId);
            Put(fileId, content);
            return Task.FromResult($"r{Files[fileId].Revision}");
        }

        public Task ShareAsync(string fileId, string email)
        {
            Find(fileId);
            if (RefuseShare)
            {
                throw new DriveException(DriveProblem.Refused, "no such address");
            }

            Shared.Add((fileId, email));
            return Task.CompletedTask;
        }

        private void Reach()
        {
            Calls++;
            if (Broken is { } problem)
            {
                throw new DriveException(problem, "broken on purpose");
            }
        }

        private (string Content, int Revision) Find(string fileId)
        {
            Reach();
            return Files.TryGetValue(fileId, out var file)
                ? file
                : throw new DriveException(DriveProblem.NoAccess, "no such file");
        }
    }
}
