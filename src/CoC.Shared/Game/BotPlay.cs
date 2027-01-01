namespace CoC.Game;

/// <summary>
/// How the bots of one table go on: by the button or by themselves every few seconds. It belongs to the table, not to
/// a page, so that two pages open on a game do not move a bot twice as fast. It is not part of the save.
/// </summary>
public sealed class BotPlay(
    GameState game, Func<PlayerColor, IBotBrain>? brains = null, TimeProvider? clock = null)
{
    // timers of the pages beat a little early as often as late
    private static readonly TimeSpan Slack = TimeSpan.FromMilliseconds(200);

    // a brain of its own for every color, as each keeps count of its own moves; a color whose kind is changed
    // while the map is drawn gets the brain of the new kind
    private readonly Dictionary<(PlayerColor Color, BotKind Kind), IBotBrain> _brains = [];
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly Random _random = new();
    private int? _pace;
    private long _moved;
    private BotAppraisal? _weighed;
    private bool _stale = true;
    private bool _watched;
    private IReadOnlyList<BotMove> _moves = [];
    private (string? Key, IReadOnlyList<BotWorth> Worths) _asked;
    private int _stepping;

    /// <summary>What the bots have picked up in the game so far is dropped, as it begins anew.</summary>
    public void Forget() => _brains.Clear();

    // the brain of the bot that plays the color, made when first asked for and kept for the game
    private IBotBrain BrainFor(PlayerColor color)
    {
        var kind = game.BotKindOf(color) ?? BotKind.Classic;
        if (!_brains.TryGetValue((color, kind), out var brain))
        {
            brain = brains?.Invoke(color) ?? BotBrains.Create(kind);
            _brains[(color, kind)] = brain;
        }

        return brain;
    }

    /// <summary>
    /// What the bot whose turn it is makes of what it can do, as the table stands; null while it is not weighing that:
    /// with another's turn, or with something to be answered first. Worked out once for every change of the game.
    /// </summary>
    public BotAppraisal? Appraisal()
    {
        if (!_watched)
        {
            _watched = true;
            game.Changed += () => _stale = true;
        }

        if (_stale)
        {
            _moves = Weighable() ? BotMoves.For(game, game.CurrentPlayer, new Random(0)) : [];
            _weighed = Weigh();
            _asked = default;
            _stale = false;
        }

        return _weighed;
    }

    /// <summary>
    /// What moves picked out by whoever watches are worth to the bot, weighed among all it could do, whether or not it
    /// would think of them itself; null while it is not weighing.
    /// </summary>
    public IReadOnlyList<BotWorth>? Worths(IReadOnlyList<MarchMove> asked)
    {
        if (Appraisal() is not { } weighed || BrainFor(game.CurrentPlayer) is not IAppraisingBrain brain)
        {
            return null;
        }

        // the board asks again every time it is drawn
        var key = string.Join('|', asked.Select(move =>
            $"{move.From}{move.To}{string.Join(',', move.Group.OrderBy(u => u.Key))}"
            + $"{move.Roads}{move.Into}{move.City}{move.Pirates}"));
        if (_asked.Key != key)
        {
            var values = brain.Appraise(game, game.CurrentPlayer, [.. _moves, .. asked]).Skip(_moves.Count);
            _asked = (key, [.. values.Select(one => weighed.Worth(one.Value))]);
        }

        return _asked.Worths;
    }

    private bool Weighable() =>
        game.IsBotTurn && BrainFor(game.CurrentPlayer) is IAppraisingBrain
        && game.BotDue == game.CurrentPlayer && game.IboAsk is null
        && !game.Waiting.Any(wait => wait.Kind <= PendingKind.Event);

    // dice of its own go into the moves, so that looking does not change what the bot goes on to do
    private BotAppraisal? Weigh() =>
        Weighable() && BrainFor(game.CurrentPlayer) is IAppraisingBrain brain
            ? new(brain.Appraise(game, game.CurrentPlayer, _moves))
            : null;

    /// <summary>
    /// The seconds between the moves of a bot; 0 while they follow one another with no waiting; null while each is
    /// asked for by hand.
    /// </summary>
    public int? Pace
    {
        get => _pace;
        set
        {
            _pace = value;
            _moved = _clock.GetTimestamp();
        }
    }

    /// <summary>One move of the bot due; none while another page's is still being thought out.</summary>
    public bool Step()
    {
        if (Interlocked.CompareExchange(ref _stepping, 1, 0) != 0)
        {
            return false;
        }

        try
        {
            if (game.BotDue is not { } color)
            {
                return false;
            }

            var made = Bot.Step(game, BrainFor(color), _random) is not null;
            // a bot that found nothing to do is waited for as long, or every beat would have it think again
            _moved = _clock.GetTimestamp();
            return made;
        }
        finally
        {
            Volatile.Write(ref _stepping, 0);
        }
    }

    /// <summary>Whether it is time for a bot to move by itself: the pace has passed since the last move.</summary>
    public bool Due =>
        Pace is { } seconds && game.BotDue is not null
        && _clock.GetElapsedTime(_moved) >= TimeSpan.FromSeconds(seconds) - Slack;

    /// <summary>A beat of the timer of some page: a move, when one is due.</summary>
    public bool Beat() => Due && Step();

    /// <summary>Whether <see cref="Think"/> is under way.</summary>
    public bool Thinking { get; private set; }

    /// <summary>
    /// Thinks out the move of the bot due ahead of <see cref="Step"/>, in short steps with <paramref name="pause"/>
    /// between them: for a host with a single thread, which a long thought would freeze. False when there is no move to
    /// step to: no bot is due, a thought is under way already, or the table has changed meanwhile.
    /// </summary>
    public async Task<bool> Think(Func<Task> pause)
    {
        if (game.BotDue is not { } color || Interlocked.CompareExchange(ref _stepping, 1, 0) != 0)
        {
            return false;
        }

        var changed = false;
        void Mark() => changed = true;
        game.Changed += Mark;
        Thinking = true;
        try
        {
            foreach (var _ in BrainFor(color).Think(game, color, BotMoves.For(game, color, _random), _random))
            {
                await pause();
                if (changed)
                {
                    // the move asked for was for a table that is no more; a bot moving by itself is asked again in time
                    _moved = _clock.GetTimestamp();
                    return false;
                }
            }

            return true;
        }
        finally
        {
            Thinking = false;
            game.Changed -= Mark;
            Volatile.Write(ref _stepping, 0);
        }
    }

    /// <summary>The bot that keeps the card an IBO drew once no player does; null where none means to.</summary>
    public PlayerColor? IboKeeper() =>
        game.IboKeepers.Where(color => game.IsBot(color) && game.Amount(color, Resource.CultureToken) >= 4)
            .Cast<PlayerColor?>().FirstOrDefault();

    /// <summary>
    /// The drawer of an event card has passed on keeping it: a bot that may keep it now and means to, takes it.
    /// </summary>
    public bool OffersKeeping(Card drawn)
    {
        // where a page only looks on, the bot sees to the card in its own move
        if (game.OnlyLooking)
        {
            return false;
        }

        foreach (var color in game.KeepOffer(drawn).Where(game.IsBot))
        {
            // twice the price is paid for another's card, so only out of plenty
            if (game.Amount(color, Resource.CultureToken) >= 4 && game.CanKeep(color, drawn)
                                                                && game.ByTheApp(() => game.KeepDrawnEvent(color, drawn)))
            {
                return true;
            }
        }

        return false;
    }
}
