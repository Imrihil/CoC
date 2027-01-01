using CoC.Game;

namespace CoC.Tests;

/// <summary>A bot at a table with a player: what the pages see of it.</summary>
public class BotPlayTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;

    // one event card on the table, until somebody keeps it or it is seen to
    private sealed class Table : ICardSource
    {
        public Card? OnTable { get; private set; } =
            new("E-1", CardKind.Event, "Wydarzenie") { Keepable = true, Happens = EventEffect.Famine, Amount = 1 };

        public PlayerColor? Keeper { get; private set; }

        public IReadOnlyList<Card> Hand(PlayerColor color) => [];

        public Card? Draw(PlayerColor color, CardKind kind, IReadOnlyCollection<string> held) => null;

        public bool KeepEvent(PlayerColor color)
        {
            (Keeper, OnTable) = (color, null);
            return true;
        }
    }

    // Blue is a bot and begins, Red is a player
    private static (GameState Game, Table Cards) Start()
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(new HexCoord(1, 2), Blue));
        Assert.True(game.ToggleStartField(new HexCoord(7, 2), Red));
        Assert.True(game.SetBot(Blue, true));
        Assert.True(game.AcceptMap());
        var cards = new Table();
        game.Cards = cards;
        return (game, cards);
    }

    private static void Culture(GameState game, PlayerColor color, int amount)
    {
        game.ChangeAmount(color, Resource.CultureToken, amount - game.Amount(color, Resource.CultureToken));
        Assert.Equal(amount, game.Amount(color, Resource.CultureToken));
    }

    private sealed class Clock : TimeProvider
    {
        public long Now { get; set; }

        public override long GetTimestamp() => Now;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
    }

    [Fact]
    public void A_bot_moves_by_itself_no_faster_than_its_pace_however_many_pages_beat()
    {
        var (game, _) = Start();
        var clock = new Clock();
        var play = new BotPlay(game, clock: clock);
        Assert.Equal(Blue, game.BotDue);

        Assert.False(play.Beat());
        play.Pace = 3;
        Assert.False(play.Beat());
        clock.Now += TimeSpan.FromSeconds(3).Ticks;
        Assert.True(play.Beat());
        // the timer of a second page, a moment later
        Assert.False(play.Beat());
    }

    [Fact]
    public void A_bot_with_no_waiting_is_due_as_soon_as_it_has_moved()
    {
        var (game, _) = Start();
        var play = new BotPlay(game, clock: new Clock());

        play.Pace = 0;

        Assert.True(play.Beat());
        Assert.True(play.Beat());
    }

    // asks for another step while its own move is still being thought out, as a second page's timer would;
    // it makes no move, so that the table is left waiting for the same bot
    private sealed class Hasty : IBotBrain
    {
        private bool _thinking;

        public Func<bool>? Again { get; set; }
        public int Asked { get; private set; }

        public IEnumerable<BotMove> Order(
            GameState game, PlayerColor color, IReadOnlyList<BotMove> moves, Random random)
        {
            Asked++;
            if (!_thinking)
            {
                _thinking = true;
                Again!();
                _thinking = false;
            }

            return [];
        }
    }

    [Fact]
    public void A_bot_thinks_out_one_move_at_a_time_and_forgets_the_game_begun_anew()
    {
        var (game, _) = Start();
        var made = 0;
        var brain = new Hasty();
        var play = new BotPlay(game, _ =>
        {
            made++;
            return brain;
        });
        brain.Again = play.Step;

        play.Step();
        Assert.Equal(1, brain.Asked);
        Assert.Equal(1, made);

        play.Forget();
        play.Step();
        Assert.Equal(2, made);
    }

    [Fact]
    public void A_bot_s_hand_is_never_shown_and_its_turn_is_not_for_others()
    {
        var (game, _) = Start();

        Assert.True(game.HandHidden(Blue, turnedOver: true));
        Assert.False(game.MayTurnOver(Blue));
        Assert.True(game.IsBotTurn);

        // nor is anything of its turn for a player to do
        var flow = new ActionFlow(game);
        Assert.Null(flow.AdvanceOffer(Blue));
        Assert.NotNull(flow.Closed(TurnAction.Advance));
        Assert.False(flow.Click(new HexCoord(1, 2)));
        Assert.Empty(flow.Marks());
    }

    [Fact]
    public void A_bot_waits_for_a_player_who_may_keep_the_card_it_lets_go()
    {
        var (game, cards) = Start();
        Culture(game, Blue, 0);
        Culture(game, Red, 6);
        game.Turn.EventDue = Blue;

        Assert.Null(game.BotDue);
        Assert.True(game.KeepDrawnEvent(Red, cards.OnTable!));
        Assert.Equal(Red, cards.Keeper);
        Assert.Equal(Blue, game.BotDue);
    }

    [Fact]
    public void A_bot_keeps_the_card_it_drew_when_it_can()
    {
        var (game, cards) = Start();
        Culture(game, Blue, 3);
        Culture(game, Red, 6);
        game.Turn.EventDue = Blue;

        Assert.True(game.BotPlay.Step());
        Assert.Equal(Blue, cards.Keeper);
    }

    [Fact]
    public void A_bot_takes_the_card_a_player_passes_on_only_out_of_plenty()
    {
        var (game, cards) = Start();
        game.Turn.EventDue = Red;
        Culture(game, Blue, 3);

        Assert.False(game.BotPlay.OffersKeeping(cards.OnTable!));
        Culture(game, Blue, 6);
        Assert.True(game.BotPlay.OffersKeeping(cards.OnTable!));
        Assert.Equal(Blue, cards.Keeper);
    }
}
