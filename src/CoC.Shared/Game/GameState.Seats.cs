namespace CoC.Game;

/// <summary>
/// What a device plays of a game two play on two devices: its own colors, and for the host everything no person plays.
/// </summary>
public sealed record DeviceSeats(IReadOnlyCollection<PlayerColor> Colors, bool Host);

// who at which device may see and do what; none of it is part of the save
public sealed partial class GameState
{
    /// <summary>
    /// Set while the game is played on two devices: what this one speaks for. Null where the whole table is at one
    /// screen, and then everything is.
    /// </summary>
    public DeviceSeats? Device { get; set; }

    /// <summary>Whether what the app plays by itself, bots and IBOs, is this device's to run.</summary>
    public bool Runs => Device?.Host ?? true;

    // a color somebody sits behind: not the barbarians, an IBO or a bot
    private bool IsPerson(PlayerColor color) => IsHuman(color) && !IsBot(color);

    /// <summary>
    /// Whether this device speaks for the color: a person's color where it is one of its own, anything the app plays
    /// where the device runs it.
    /// </summary>
    public bool Here(PlayerColor color) =>
        Device is not { } device || (IsPerson(color) ? device.Colors.Contains(color) : device.Host);

    /// <summary>
    /// Who speaks for a side of the battle: its own color, and for a side with nobody behind it, the barbarians or an
    /// IBO, the person across the field.
    /// </summary>
    public PlayerColor SpeakerOf(Battle battle, bool attacker)
    {
        var color = battle.Side(attacker).Color;
        var other = battle.Side(!attacker).Color;
        return IsPerson(color) || IsBot(color) || !IsPerson(other) ? color : other;
    }

    /// <summary>Whether what the color presses is pressed at this device: played here, and not by the app.</summary>
    public bool PressedHere(PlayerColor color) => Here(color) && !IsBot(color);

    /// <summary>Whether the side of the battle is pressed for by hand at this device.</summary>
    public bool HereFor(Battle battle, bool attacker) => PressedHere(SpeakerOf(battle, attacker));

    /// <summary>The side of the battle that may send an enemy away with Viriatus, if either.</summary>
    public bool? ExpelSide => Expeller;

    /// <summary>
    /// Whom the table is stopped for, else whose turn it is: the one whose hand the map is in.
    /// </summary>
    public PlayerColor Mover
    {
        get
        {
            if (Phase != GamePhase.Play || Turn.Stage == GameStage.Over)
            {
                return CurrentPlayer;
            }

            if (Waiting.FirstOrDefault(wait => wait.Kind <= PendingKind.Event) is not { } holding)
            {
                return Turn.Current;
            }

            if (holding.Kind != PendingKind.Battle || Turn.Battle is not { } battle)
            {
                return holding.Player;
            }

            // between the rounds it is the defender who is waited for, where they have something to do
            return SpeakerOf(battle, !DefenderMayAct && holding.Player == battle.Attacker.Color);
        }
    }

    /// <summary>Whether it is for this device to go on with the game.</summary>
    public bool MovesHere => Device is null || Here(Mover);

    /// <summary>Whether the turn under way, and what its player does in it, is this device's.</summary>
    public bool TurnHere => Here(CurrentPlayer);

    /// <summary>
    /// Whether the defender has something of their own to do after the round just thrown, before the attacker goes on,
    /// and has not said that they leave it: asked only where nobody can say so across the table, of a bot attacking or
    /// across two devices.
    /// </summary>
    public bool DefenderMayAct =>
        Turn.Battle is { Stage: BattleStage.Decide } battle && (Device is not null || IsBot(battle.Attacker.Color))
        && battle.Waived != battle.Round && IsPerson(battle.Defender.Color)
        && (CanSacrificeDido || (Expeller == false && ExpelChoices.Count > 0));

    public bool WaiveDecision()
    {
        if (OnlyLooking || !DefenderMayAct)
        {
            return false;
        }

        Act(() => Turn.Battle!.Waived = Turn.Battle.Round);
        return true;
    }

    /// <summary>
    /// Whether somebody playing on another device has yet to say whether they keep the card on the table: it stays
    /// there until they have.
    /// </summary>
    public bool KeeperElsewhere(Card drawn) =>
        Device is not null && KeepOffer(drawn).Any(color => !Here(color) && MayStillKeep(color, drawn));

    /// <summary>Whether the color could keep the card and has not said that it will not.</summary>
    public bool MayStillKeep(PlayerColor color, Card drawn) =>
        IsPerson(color) && CanKeep(color, drawn) && !HasPassed(color, drawn.Id);

    /// <summary>
    /// Across two devices the players say one after another whether they keep the card, from whoever drew it to the
    /// left: the one it is up to now, nobody once all have said.
    /// </summary>
    public PlayerColor? KeepAsked(Card drawn) =>
        KeepOffer(drawn).Where(color => MayStillKeep(color, drawn)).Cast<PlayerColor?>().FirstOrDefault();

    /// <summary>The same for the card an IBO asks about: somebody elsewhere has yet to say.</summary>
    public bool IboKeeperElsewhere =>
        Device is not null && IboAsk is { } ask
        && IboKeepers.Any(color => IsPerson(color) && !Here(color) && !HasPassed(color, ask.Card));

    public bool HasPassed(PlayerColor color, string card) => Turn.Passed.Contains(Pass(color, card));

    /// <summary>
    /// The color says it will not keep the card, for the one who plays it on another device to read.
    /// </summary>
    public bool PassKeeping(PlayerColor color, string card)
    {
        if (OnlyLooking || (Turn.EventDue is null && Turn.IboAsk is null) || HasPassed(color, card))
        {
            return false;
        }

        Act(() => Turn.Passed.Add(Pass(color, card)));
        return true;
    }

    private static string Pass(PlayerColor color, string card) => $"{color}/{card}";

    /// <summary>
    /// The table as another device has left it, in the place of this one: every page open on it goes on with it, and
    /// nothing done before is taken back.
    /// </summary>
    internal void Adopt(GameState other)
    {
        _acting = true;
        try
        {
            CopyFrom(other);
            _bots.Clear();
            foreach (var (color, kind) in other._bots)
            {
                _bots[color] = kind;
            }

            _ibos.Clear();
            _ibos.UnionWith(other._ibos);
            _levels.Clear();
            foreach (var (color, level) in other._levels)
            {
                _levels[color] = level;
            }

            _starts.Clear();
            foreach (var (coord, color) in other._starts)
            {
                _starts[coord] = color;
            }

            _division = other._division;
            _steps.Clear();
            _sealed = 0;
            _drew = false;
            _revealed = null;
            Changed?.Invoke();
        }
        finally
        {
            _acting = false;
        }
    }
}
