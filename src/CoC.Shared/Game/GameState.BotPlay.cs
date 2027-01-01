namespace CoC.Game;

// what the pages need to know of the bots at the table; none of it is part of the save
public sealed partial class GameState
{
    private BotPlay? _botPlay;

    /// <summary>How the bots of this table go on, the same for every page open on it.</summary>
    public BotPlay BotPlay => _botPlay ??= new(this);

    // a bot has drawn a card it does not keep, and a player still may: it is theirs to say before it is carried out,
    // once the sign in its corner has been seen to
    private bool AwaitsKeepers =>
        DrawnEvent is { } drawn && Turn.EventDue is { } due && IsBot(due) && !IsBusy
        && (drawn.Icon is null || SignSeenTo(drawn)) && !CanKeep(due, drawn)
        && KeepOffer(drawn).Any(color => !IsBot(color) && CanKeep(color, drawn) && !HasPassed(color, drawn.Id));

    /// <summary>The turn under way is a bot's: its actions are not for a player to take.</summary>
    public bool IsBotTurn => Phase == GamePhase.Play && Turn.Stage != GameStage.Over && IsBot(Turn.Current);

    /// <summary>Whether no player sits at the table: bots do, and every other color is an IBO's.</summary>
    public bool OnlyBots => Phase == GamePhase.Play && _bots.Count > 0 && TurnOrder.All(c => IsBot(c) || IsIbo(c));

    /// <summary>
    /// A page showing the game looks on at the turn of a bot with nobody to hide anything from: its panel is shown as
    /// a player's, with what it makes of each choice, to be gone through but not made.
    /// </summary>
    public bool Watching => GuardsBots && OnlyBots && IsBotTurn;

    /// <summary>
    /// Set by a page that shows the game. At a table of bots alone it only looks on: while a bot is waited for,
    /// nothing done but by the bot itself changes the game. It is not part of the save.
    /// </summary>
    public bool GuardsBots { get; set; }

    private bool _byTheApp;

    /// <summary>Whether what a page does now is not to change the game.</summary>
    public bool OnlyLooking => GuardsBots && !_byTheApp && OnlyBots && BotDue is not null;

    // what the players the app plays do is let through, wherever it is done from
    internal T ByTheApp<T>(Func<T> move)
    {
        var was = _byTheApp;
        _byTheApp = true;
        try
        {
            return move();
        }
        finally
        {
            _byTheApp = was;
        }
    }
}
