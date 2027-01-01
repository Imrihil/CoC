namespace CoC.Game;

/// <summary>
/// What the table can be waiting for, the most pressing first. Up to <see cref="Event"/> nothing else can be done
/// until it is seen to; what follows only holds up the end of the turn.
/// </summary>
public enum PendingKind
{
    /// <summary>A culture roll to be boosted or let go.</summary>
    Roll,

    /// <summary>A battle under way.</summary>
    Battle,

    /// <summary>A choice a battle has left behind.</summary>
    Aftermath,

    /// <summary>Recruits that have taken a city over the army limit.</summary>
    CrowdedCity,

    /// <summary>Trade routes to be settled.</summary>
    Trade,

    /// <summary>The barbarians or pirates of an event.</summary>
    Raid,

    /// <summary>Something a card, a discovery or a leader asks.</summary>
    Chore,

    /// <summary>An exchange offered to another player, to be agreed to or not.</summary>
    Barter,

    /// <summary>An event card drawn and not seen to.</summary>
    Event,

    /// <summary>The advance a new temple offers with dogma.</summary>
    Dogma,

    /// <summary>The ship a lighthouse gives.</summary>
    Lighthouse,

    /// <summary>A card to be thrown away.</summary>
    Discard,

    /// <summary>The advance to be taken back in an exchange of technology.</summary>
    Swap,

    /// <summary>An objective to be picked of those newly drawn.</summary>
    Goal,

    /// <summary>The second advance of a synergy.</summary>
    Study,
}

/// <summary>One thing the table waits for, and who is to see to it.</summary>
public sealed record Pending(PendingKind Kind, PlayerColor Player);

/// <summary>
/// The one place that says what the table is waiting for. What may be done meanwhile, and whether the turn can end,
/// is read from here: a new kind of choice is added here and nowhere else.
/// </summary>
public sealed partial class GameState
{
    private static readonly PendingKind[] Kinds = Enum.GetValues<PendingKind>();

    // what stops everything else, and the same for what answers the event due
    private static readonly PendingKind[] Holding = [.. Kinds.Where(kind => kind <= PendingKind.Event)];
    private static readonly PendingKind[] HoldingAtEvent = [.. Holding.Where(kind => kind != PendingKind.Event)];

    private static readonly PendingKind[] Unhandled =
        [PendingKind.Battle, PendingKind.Aftermath, PendingKind.Raid, PendingKind.Chore];

    /// <summary>
    /// What somebody has to finish before the players get back to their actions: a battle, a raid or a question of a
    /// card. It is also what the map is for answering meanwhile.
    /// </summary>
    public PendingKind? Unfinished => FirstAwaited(Unhandled);

    /// <summary>All that the table waits for, the most pressing first.</summary>
    public IEnumerable<Pending> Waiting =>
        Kinds.Select(kind => (Kind: kind, Player: AwaitedFor(kind)))
            .Where(wait => wait.Player is not null)
            .Select(wait => new Pending(wait.Kind, wait.Player!.Value));

    /// <summary>Whether the table waits for this.</summary>
    public bool Awaits(PendingKind kind) => AwaitedFor(kind) is not null;

    /// <summary>The most pressing of the kinds named that the table waits for; none where it waits for none.</summary>
    public PendingKind? FirstAwaited(params PendingKind[] among)
    {
        foreach (var kind in Kinds)
        {
            if (among.Contains(kind) && Awaits(kind))
            {
                return kind;
            }
        }

        return null;
    }

    /// <summary>Who has to see to this kind of thing now; nobody where the table does not wait for it.</summary>
    public PlayerColor? AwaitedFor(PendingKind kind) => kind switch
    {
        PendingKind.Roll => Current(Turn.Attempt is not null),
        PendingKind.Battle => Turn.Battle is { } battle ? WhoseMove(battle) : null,
        PendingKind.Aftermath => Turn.Aftermath is [var open, ..] ? open.Player : null,
        PendingKind.CrowdedCity => Current(CrowdedCity is not null),
        PendingKind.Trade => Current(TradePending),
        PendingKind.Raid => Turn.Raid?.Player,
        PendingKind.Barter => Turn.Barter?.Partner,
        PendingKind.Chore => Turn.Chores is [var chore, ..] ? chore.Player : null,
        PendingKind.Event => Turn.EventDue,
        PendingKind.Dogma => Current(DogmaChoices().Count > 0),
        PendingKind.Lighthouse => Current(LighthouseSeas().Count > 0),
        PendingKind.Discard => Current(MustDiscard is not null),
        PendingKind.Swap => Turn.Swap?.Partners.Where(partner => SwapChoices(partner).Count > 0)
            .Cast<PlayerColor?>().FirstOrDefault(),
        PendingKind.Goal => Current(Turn.Offered.Count > 0),
        PendingKind.Study => Current(OwedStudy is not null),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    private PlayerColor? Current(bool waits) => waits ? Turn.Current : null;

    // the side a throw or a card asks something of, the attacker first; where neither is asked, the attacker goes on
    private PlayerColor WhoseMove(Battle battle)
    {
        // the attacker chooses first: the defender is asked once something of theirs lies there, or once a bot
        // attacking has said that nothing more will
        if (battle.Stage == BattleStage.Throw && AwaitsDefender
            && (battle.CardsUp || battle.Attacker.CardId is not null || AttackerLaid))
        {
            return CardPlayerOf(false) ?? battle.Defender.Color;
        }

        bool Asked(bool attacker) => battle.Stage switch
        {
            BattleStage.Boost => HasOffer(attacker),
            BattleStage.Casualties => battle.Side(attacker).Last is { Losses: > 0 },
            BattleStage.Struck => battle.Side(attacker).Due > 0,
            _ => false,
        };

        return !Asked(true) && Asked(false) ? battle.Defender.Color : battle.Attacker.Color;
    }

    // why nothing else can be done while the table waits for this
    private static TurnRefusal Refusal(PendingKind kind) => kind switch
    {
        PendingKind.Roll => TurnRefusal.RollPending,
        PendingKind.Battle or PendingKind.Aftermath => TurnRefusal.BattlePending,
        PendingKind.CrowdedCity => TurnRefusal.CityCrowded,
        PendingKind.Trade => TurnRefusal.TradePending,
        PendingKind.Barter => TurnRefusal.OfferPending,
        PendingKind.Raid or PendingKind.Chore or PendingKind.Event => TurnRefusal.RaidPending,
        _ => TurnRefusal.None,
    };
}
