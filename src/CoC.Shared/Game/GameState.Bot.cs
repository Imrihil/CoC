namespace CoC.Game;

/// <summary>
/// The computer player: a color the app plays by the rules of everybody else, with the same moves a player has and
/// knowing no more than one. Which moves there are is said by <see cref="BotMoves"/>, which of them is made by a
/// <see cref="IBotBrain"/>. To the rules a bot is a player like any other, unlike an IBO.
/// </summary>
public sealed partial class GameState
{
    private readonly Dictionary<PlayerColor, BotKind> _bots = [];

    public IReadOnlyCollection<PlayerColor> Bots => _bots.Keys;

    /// <summary>Which bot plays each color that a bot plays.</summary>
    public IReadOnlyDictionary<PlayerColor, BotKind> BotKinds => _bots;

    public bool IsBot(PlayerColor color) => _bots.ContainsKey(color);

    /// <summary>Which bot plays the color; null where no bot does.</summary>
    public BotKind? BotKindOf(PlayerColor color) =>
        _bots.TryGetValue(color, out var kind) ? kind : null;

    /// <summary>
    /// Said with the map: whether a color is played by the players or by the app as a bot. A bot newly said so is the
    /// quick one; one already a bot keeps its kind.
    /// </summary>
    public bool SetBot(PlayerColor color, bool bot) =>
        bot ? !IsBot(color) && SetBot(color, BotKind.Quick)
        : Phase == GamePhase.MapSetup && _bots.Remove(color) && Told();

    /// <summary>Said with the map: which bot plays the color.</summary>
    public bool SetBot(PlayerColor color, BotKind kind)
    {
        if (Phase != GamePhase.MapSetup || color == PlayerColor.Barbarians
            || BotKindOf(color) == kind)
        {
            return false;
        }

        _bots[color] = kind;

        // one or the other
        _ibos.Remove(color);
        return Told();
    }

    private bool Told()
    {
        Notify();
        return true;
    }

    internal void RestoreBots(
        IEnumerable<PlayerColor>? bots, IReadOnlyDictionary<PlayerColor, BotKind>? kinds = null)
    {
        _bots.Clear();
        foreach (var color in bots ?? [])
        {
            _bots[color] = kinds is not null && kinds.TryGetValue(color, out var kind) ? kind : BotKind.Quick;
        }
    }

    /// <summary>
    /// The bot the table waits for now: the one asked for what is most pressing, or else the one whose turn or step of
    /// the status phase it is. None while a player has to answer, or with no bot in the game.
    /// </summary>
    public PlayerColor? BotDue
    {
        get
        {
            if (_bots.Count == 0 || Phase != GamePhase.Play || Turn.Stage == GameStage.Over)
            {
                return null;
            }

            if (AwaitsKeepers)
            {
                return null;
            }

            // an IBO asks whether somebody keeps the card: the bots answer it where no player is asked with them
            if (Turn.IboAsk is not null)
            {
                return IboKeepers is [var first, ..] && IboKeepers.All(IsBot) ? first : null;
            }

            var waiting = Waiting.ToList();
            if (waiting.FirstOrDefault(wait => wait.Kind <= PendingKind.Event) is { } holding)
            {
                // a bot attacking gives a player defending the time to do what they may between the rounds
                if (holding.Kind == PendingKind.Battle && DefenderMayAct)
                {
                    return null;
                }

                // the attacker chooses first, but no dice are thrown before a defender with a choice says they are
                // ready: a bot says so at once, and is asked again when the attacker then lays something down
                return holding.Kind == PendingKind.Battle && AwaitsDefender
                       && (CardPlayerOf(false) ?? Turn.Battle!.Defender.Color) is var defender && IsBot(defender)
                    ? defender
                    : BotFor(holding.Player);
            }

            // what a player owes is waited for, before the bot goes on with its turn
            return waiting.FirstOrDefault(wait => IsBot(wait.Player)) is { } own ? own.Player
                : IsBot(Turn.Current) && !waiting.Any(wait => IsHuman(wait.Player)) && !PersonOwesChoice ? Turn.Current
                : null;
        }
    }

    // the bot asked, or in a battle the one that presses for the barbarians or the IBO it fights, as a player would;
    // what else is asked of the barbarians or an IBO falls to the stand-in
    private PlayerColor? BotFor(PlayerColor asked)
    {
        if (IsBot(asked))
        {
            return asked;
        }

        if (asked != PlayerColor.Barbarians && !IsIbo(asked))
        {
            return null;
        }

        var fighting = Turn.Battle is { } battle
            ? new[] { battle.Attacker.Color, battle.Defender.Color }.Where(IsBot).Cast<PlayerColor?>().FirstOrDefault()
            : null;
        return fighting ?? StandIn;
    }

    /// <summary>
    /// The bot that does what is left to somebody at the table where no person plays: what an IBO's card or a battle of
    /// the barbarians with an IBO leaves to be chosen, and the IBO's own step does not see to. The one whose turn it is,
    /// or else the first; none where a person plays or the IBO can go on by itself.
    /// </summary>
    internal PlayerColor? StandIn =>
        TurnOrder.Any(IsPerson) || CanIboStep ? null
        : IsBot(Turn.Current) ? Turn.Current
        : TurnOrder.Where(IsBot).Cast<PlayerColor?>().FirstOrDefault();
}
