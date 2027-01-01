namespace CoC.Game;

/// <summary>
/// The course of the game: ages, rounds and turns, the log, and taking actions back. Every action is written in the
/// log and can be undone, unless it gave something away - a die roll or an uncovered field - or the table has been
/// changed by hand since.
/// </summary>
public sealed partial class GameState
{
    public const int Ages = 6;
    public const int Rounds = 3;
    public const int ActionsPerTurn = 3;
    public const int EventCubes = 3;

    private const int UndoDepth = 50;

    // every change made by the rules, as things stood before it: the game as a save and the cards as they lay
    private readonly List<Earlier> _steps = [];

    // the steps no player goes back over: something was given away since, or the table was changed by hand. The
    // administration still can
    private int _sealed;

    // the step before the change under way, which what it adds to old lines of the history is noted in too
    private Earlier? _under;

    // while an action is carried out, its changes are not those of a hand
    private bool _acting;

    internal TurnState Turn { get; private set; } = new();

    public int Age => Turn.Age;

    public int Round => Turn.Round;

    public GameStage Stage => Turn.Stage;

    public SummaryStep Step => Turn.Step;

    public PlayerColor FirstPlayer => Turn.First;

    /// <summary>Whose turn it is, or in the summary whose step; once the game is over, who has won it.</summary>
    public PlayerColor CurrentPlayer =>
        Phase == GamePhase.Play && Turn.Stage == GameStage.Over ? Winners[0] : Turn.Current;

    public int ActionsTaken => Turn.Actions;

    public PlayerColor? EventDue => Turn.EventDue;

    /// <summary>The die thrown for influence that is waiting to be paid up or let go.</summary>
    public InfluenceAttempt? PendingRoll => Turn.Attempt;

    public IReadOnlyList<LogEntry> Log => Turn.Log;

    public int EventCubesLeft(PlayerColor color) => Turn.Cubes.GetValueOrDefault(color, EventCubes);

    /// <summary>The players in the order of their turns, the first player of the age first.</summary>
    public IReadOnlyList<PlayerColor> TurnOrder
    {
        get
        {
            List<PlayerColor> seated = [.. Seating.Where(Players.Contains)];
            var first = Math.Max(0, seated.IndexOf(Turn.First));
            return [.. seated.Skip(first), .. seated.Take(first)];
        }
    }

    public bool CanUndo => Phase == GamePhase.Play && _steps.Count > _sealed;

    public bool Undo() => CanUndo && StepBack(cards: false);

    /// <summary>Whether the administration has a step to take back, whatever happened in it.</summary>
    public bool CanRewind => Phase == GamePhase.Play && _steps.Count > 0;

    /// <summary>The first line of the history a step back would take away; null where it takes none.</summary>
    public LogEntry? RewindFrom => CanRewind && _steps[^1].Lines < Turn.Log.Count ? Turn.Log[_steps[^1].Lines] : null;

    /// <summary>
    /// Takes the last step back though it threw a die or showed what was hidden, the cards drawn since going back to
    /// where they lay. For the administration, to put right what went wrong.
    /// </summary>
    public bool Rewind() => CanRewind && StepBack(cards: true);

    private bool StepBack(bool cards)
    {
        var step = _steps[^1];
        if (GameSave.TryDeserialize(step.Game) is not { } before)
        {
            return false;
        }

        before.Turn.Log = HistoryAt(step);

        _steps.RemoveAt(_steps.Count - 1);
        _sealed = Math.Min(_sealed, _steps.Count);
        if (cards && step.Cards is { } lay)
        {
            Cards?.Restore(lay);
        }

        Act(() => CopyFrom(before));
        return true;
    }

    /// <summary>A turn can be ended with actions left over, though the rules ask for three.</summary>
    public bool CanEndTurn =>
        Phase == GamePhase.Play && Turn.Stage == GameStage.Turns && !IsIbo(Turn.Current)
        // trade routes left unsettled are settled as the turn passes
        && Kinds.All(kind => kind == PendingKind.Trade || !Awaits(kind))
        && !PersonOwesChoice;

    public bool EndTurn()
    {
        if (!CanEndTurn)
        {
            return false;
        }

        Keep(PassTurn);
        return true;
    }

    // on to the next player, or to the end of the age
    private void PassTurn()
    {
            var order = TurnOrder;
            var next = order[(order.ToList().IndexOf(Turn.Current) + 1) % order.Count];
            SettleTrade();
            SettleGifts();
            SettleSchemes();
            // what hung over this turn is spent with it; the age summary takes nobody's turn
            Turn.Assassinated.Remove(Turn.Current);
            Turn.Lost.RemoveAll(color => color == Turn.Current);
            Turn.Truces.RemoveAll(truce => truce.From == Turn.Current);
            ResetTurn();
            Turn.Current = next;

            if (next == Turn.First)
            {
                // a wonder raised in one of the closing rounds lets the round be finished and no more
                if (Turn.Ending)
                {
                    StartSummary(forced: true);
                }
                else if (Turn.Round < Rounds)
                {
                    Turn.Round++;
                    if (EndsByThrow())
                    {
                        StartSummary(forced: true);
                    }
                }
                else
                {
                    StartSummary();
                }
            }

            if (Turn.Stage == GameStage.Turns)
            {
                BeginTurn();
            }
    }

    /// <summary>The card drawn is carried out and goes to the discards.</summary>
    public bool FinishEvent(Card drawn)
    {
        // with the mausoleum what its owner discards goes under the pile; asked before the card changes anything
        var under = DiscardsUnder;
        // the card is moved apart from the change that is remembered, so a page only looking on is stopped here
        if (OnlyLooking || !ResolveEvent(drawn))
        {
            return false;
        }

        Cards?.SeeToEvent(under);
        return true;
    }

    /// <summary>
    /// Whether the event may be closed by hand: a card the app can carry out has to be carried out, or kept.
    /// </summary>
    public bool CanSkipEvent(Card? drawn) =>
        !(Turn.EventDue is { } due && IsIbo(due))
        // nor without a card while something waits: it may be the choice of the card itself
        && (drawn is null ? !IsBusy : CanPutAway(drawn) && !CarriedOutByTheApp(drawn));

    private bool CarriedOutByTheApp(Card drawn) => drawn.Happens is not null && !SignOnly && Turn.EventDue is not null;

    /// <summary>Whether the color may pay for the card on the table and keep it.</summary>
    public bool CanKeep(PlayerColor player, Card drawn) =>
        !IsIbo(player) && drawn.Keepable && CanKeepEvent(player) && CanPutAway(drawn);

    /// <summary>
    /// Who the card on the table is offered to for keeping: its drawer first, then to the left; nobody for one that
    /// cannot be kept.
    /// </summary>
    public IReadOnlyList<PlayerColor> KeepOffer(Card drawn) =>
        drawn.Keepable && !SignOnly && Turn.EventDue is { } due && !IsIbo(due)
            ? [.. Clockwise(due).Where(player => !IsIbo(player))]
            : [];

    /// <summary>Whether the event card waits to be carried out by the app.</summary>
    public bool OffersResolving(Card drawn) =>
        CarriedOutByTheApp(drawn) && !(Turn.EventDue is { } due && IsIbo(due));

    /// <summary>The event is closed without the table carrying anything out; the card, if one lies there, goes.</summary>
    public void SkipEvent(Card? drawn)
    {
        if (OnlyLooking || !CanSkipEvent(drawn))
        {
            return;
        }

        if (drawn is not null)
        {
            Cards?.SeeToEvent(DiscardsUnder);
            // the card stays away, so nothing before it can be taken back
            Seal();
        }

        DismissEvent();
    }

    /// <summary>The card drawn is paid for and stays with the color.</summary>
    public bool KeepDrawnEvent(PlayerColor player, Card drawn)
    {
        if (OnlyLooking || !CanPutAway(drawn) || !PayToKeep(player, drawn))
        {
            return false;
        }

        Cards?.KeepEvent(player);
        DismissEvent();
        return true;
    }

    /// <summary>The event card has been seen to.</summary>
    public bool DismissEvent()
    {
        if (Turn.EventDue is null)
        {
            return false;
        }

        Act(() => Turn.EventDue = null);

        return true;
    }

    /// <summary>A line in the history about something that happened on the table, such as a card played.</summary>
    public bool Note(PlayerColor player, LogText text)
    {
        if (Phase != GamePhase.Play)
        {
            return false;
        }

        Act(() => Write(player, null, text, []));

        return true;
    }

    // whatever changes the table by hand makes the way back wrong, and may leave a battle without anybody in it
    private void ForgetUndo()
    {
        if (!_acting)
        {
            Seal();
            CheckBattle();
        }
    }

    // A change made by the rules rather than by hand: it neither drops the way back nor looks for a battle left without
    // anybody in it. It is told of once, when all of it is done; if it breaks off half way, everything is put back as it
    // stood, so that no half of an action stays on the table.
    private void Act(Action change, Earlier? before = null)
    {
        if (_acting)
        {
            change();
            return;
        }

        // a page looking through the choices of a bot
        if (OnlyLooking)
        {
            return;
        }

        before ??= Now();
        var remembered = _steps.Count;
        var sealedAt = _sealed;
        _acting = true;
        _under = before;
        try
        {
            try
            {
                change();
            }
            catch
            {
                PutBack(before, remembered, sealedAt);
                Changed?.Invoke();
                throw;
            }

            Changed?.Invoke();
        }
        finally
        {
            _acting = false;
            _under = null;
        }
    }

    // how things stood before a change that broke off, the cards and the ways back with them
    private void PutBack(Earlier before, int remembered, int sealedAt)
    {
        if (GameSave.TryDeserialize(before.Game) is not { } game)
        {
            return;
        }

        if (before.Cards is { } lay)
        {
            Cards?.Restore(lay);
        }

        game.Turn.Log = HistoryAt(before);
        CopyFrom(game);
        _steps.RemoveRange(Math.Min(remembered, _steps.Count), Math.Max(0, _steps.Count - remembered));
        _sealed = Math.Min(sealedAt, _steps.Count);
        _drew = false;
        _revealed = null;
    }

    // a change that can be taken back
    private void Keep(Action change)
    {
        var step = Now();
        var hidden = HiddenCount();
        Act(() =>
        {
            Turn.Fought = null;
            _drew = false;
            change();
            SettleAtOnce();
            Remember(step, gaveAway: HiddenCount() < hidden || _drew);
        }, step);
    }

    // how things stand, before a change that is to be remembered
    private Earlier Now() => _forked
        ? new("", null, Turn.Log.Count, [])
        : new(GameSave.Serialize(this, history: false), Cards?.Snapshot(), Turn.Log.Count, []);

    // the history as it read at the step: what has been written since is left out, what has been added to is as it was
    private List<LogEntry> HistoryAt(Earlier step)
    {
        List<LogEntry> log = [.. Turn.Log.Take(step.Lines)];
        foreach (var (at, entry) in step.Amended)
        {
            if (at < log.Count)
            {
                log[at] = entry;
            }
        }

        return log;
    }

    /// <summary>The ways back, to be kept beside the save, so that they outlive the app.</summary>
    public UndoSteps UndoSteps => new(_sealed, [.. _steps]);

    /// <summary>Takes up the ways back kept with this very state of the game.</summary>
    public void RestoreUndo(UndoSteps undo)
    {
        _steps.Clear();
        // none of them may reach past the history there is
        _steps.AddRange(undo.Steps.Where(step => step.Lines <= Turn.Log.Count).TakeLast(UndoDepth));
        _sealed = Math.Clamp(undo.Sealed, 0, _steps.Count);
    }

    private void Remember(Earlier step, bool gaveAway)
    {
        if (_forked)
        {
            return;
        }

        _steps.Add(step);
        if (_steps.Count > UndoDepth)
        {
            _steps.RemoveAt(0);
            _sealed = Math.Max(0, _sealed - 1);
        }

        if (gaveAway)
        {
            Seal();
        }
    }

    // no player goes back over what has been so far
    private void Seal() => _sealed = _steps.Count;

    // something done with no action that is not an ability of an advance, written in the log like one
    private void ActFree(LogText text, Action change) =>
        Keep(() =>
        {
            var player = Turn.Current;
            var stock = StockOf(player);
            EndMoving();
            change();
            Write(player, null, text, Changes(player, stock), extra: true);
        });

    // one of the actions of the turn; what it returns is written under it, as an event it set off. An action taken
    // with an ability that puts it on top of the three is not counted among them. A free card played within what is going
    // on leaves a move under way open, and what was to be done at once with it.
    private void Act(
        LogText text, Func<LogText?> change, Ability? with = null, bool free = false, bool within = false)
    {
        Keep(() =>
        {
            var player = Turn.Current;
            var stock = StockOf(player);
            var onTop = free || (with is { } ability && !IsAction(ability));
            if (!within)
            {
                EndMoving();
                CloseOffers();
                Turn.FreshConquest = false;
            }

            if (!onTop)
            {
                Turn.Actions++;
            }

            var follow = change();
            Write(player, onTop ? null : Turn.Actions,
                onTop && with is { } by ? new(LogCode.Dots, by, text) : text, Changes(player, stock), onTop);
            if (follow is not null)
            {
                Write(player, null, follow, []);
            }
        });
    }

    private void Write(PlayerColor player, int? number, LogText text, List<ResourceChange> changes,
        bool extra = false, LogText? note = null, string? shows = null)
    {
        // what an IBO does on a card it turned over is its action of that number, as the actions of a player are
        if (number is null && !extra && Turn.IboActions > 0 && Turn.Stage == GameStage.Turns && player == Turn.Current
            && IsIbo(player))
        {
            number = Turn.IboActions;
        }

        var card = shows;
        if (card is null && _revealed is { } drawn && text.CardIds().Contains(drawn.Id))
        {
            card = drawn.Id;
            _revealed = null;
        }

        Turn.Log.Add(new LogEntry(Turn.Age, Turn.Round, player, number, text, changes,
            Turn.Stage != GameStage.Turns, extra, card, note));
    }

    // adds to a line of the history what came after it was written, with what that cost or brought
    private void Amend(int at, LogText text, IEnumerable<ResourceChange>? more = null)
    {
        if (at < 0)
        {
            return;
        }

        var entry = Turn.Log[at];
        foreach (var step in _under is { } under ? _steps.Append(under) : _steps)
        {
            if (at < step.Lines)
            {
                step.Amended.TryAdd(at, entry);
            }
        }

        var changes = entry.Changes.Concat(more ?? [])
            .GroupBy(c => c.Resource)
            .Select(g => new ResourceChange(g.Key, g.Sum(c => c.By)))
            .Where(c => c.By != 0);
        Turn.Log[at] = entry with { Says = LogText.Concat(entry.Says, text), Changes = [.. changes] };
    }

    private Dictionary<Resource, int> StockOf(PlayerColor player) =>
        Enum.GetValues<Resource>().ToDictionary(resource => resource, resource => Amount(player, resource));

    private List<ResourceChange> Changes(PlayerColor player, Dictionary<Resource, int> before) =>
    [
        .. before.Select(b => new ResourceChange(b.Key, Amount(player, b.Key) - b.Value)).Where(c => c.By != 0),
    ];

    private int HiddenCount() => _hexes.Count(hex => hex.IsHidden);

    // an extra action, taken on top of the three, can be had when they are all done. An event drawn is seen to
    // before anything else, or the next one drawn would push it off the table
    private TurnRefusal CheckAct(bool extra = false, bool atEvent = false) =>
        Phase != GamePhase.Play || (Turn.Stage != GameStage.Turns && !(atEvent && EventInSummary))
                                || IsIbo(Turn.Current)
            ? TurnRefusal.NotNow
        : FirstAwaited(atEvent ? HoldingAtEvent : Holding) is { } held ? Refusal(held)
        : !extra && Turn.Actions >= ActionLimit ? TurnRefusal.NoActionsLeft
        : TurnRefusal.None;

    private void ResetTurn()
    {
        Turn.Actions = 0;
        Turn.IboActions = 0;
        Turn.ExtraActions = 0;
        Turn.FreeMarch = false;
        Turn.Marching = false;
        Turn.Plundered.Clear();
        Turn.SecondStudy = null;
        Turn.GoldSwaps = 0;
        Turn.Barter = null;
        Turn.Spying = null;
        Turn.Offered = [];
        Turn.Swap = null;
        Turn.Delighted = null;
        Turn.Cities.Clear();
        Turn.Used.Clear();
        Turn.Tired.Clear();
        Turn.Wooded.Clear();
        Turn.OnPlains.Clear();
        Turn.Influenced = false;
        (Turn.Victory, Turn.TookCity, Turn.FreshConquest) = (false, false, false);
        (Turn.Recruits, Turn.Drafts) = (0, 0);
        (Turn.Wins, Turn.Walkovers) = (0, 0);
        Turn.Answered.Clear();
        Turn.FoiledCards.Clear();
        Turn.Fights.Clear();
        Turn.Discards.Clear();
        Turn.Attempt = null;
        Turn.Trade = null;
        Turn.Dogma = 0;
        Turn.Lighthouse = 0;
        GiveBack();
        (Turn.FreeInfluence, Turn.FreeDevelopment) = (null, false);
        Turn.Camped.Clear();
        Turn.Cleared.Clear();
        Turn.Inspired = false;
        CloseOffers();
        EndMoving();
        Turn.Voyaged.Clear();
    }

    // what was to be done at once is let go of when something else is begun
    private void CloseOffers()
    {
        Turn.Sprawling = false;
        Turn.Sprawled.Clear();
        Turn.Strayed.Clear();
        Turn.Deploying.Clear();
        Turn.Galloping.Clear();
        Turn.Conquest = null;
    }

    private void EndMoving()
    {
        Turn.Moves = 0;
        Turn.Marching = false;
        Turn.Voyaged.AddRange(Turn.Moved.Where(u => u.Type == UnitType.Ship).Select(u => u.Field));
        Turn.Moved.Clear();
        Turn.Corsairs.Clear();
        Turn.Shifted.Clear();
        (Turn.Sailed, Turn.Navigated) = (false, false);
    }

    // what is paid goes back to the common supply
    private void Pay(PlayerColor player, IReadOnlyDictionary<Resource, int> payment)
    {
        foreach (var (resource, amount) in payment.Where(p => p.Value > 0))
        {
            _stock[(player, resource)] = Amount(player, resource) - amount;
        }
    }

    // what goes over the top of a track is lost; more than that, put there by hand, stays
    private void Pay(PlayerColor player, Resource resource, int amount = 1) =>
        Pay(player, new Dictionary<Resource, int> { [resource] = amount });

    // the price paid the usual way, once it is known that it can be
    private void Pay(PlayerColor player, Price price) => Pay(player, price.Suggest(r => Amount(player, r))!);

    private void Gain(PlayerColor player, Resource resource, int amount = 1)
    {
        // an IBO keeps no resources: its gold comes as culture, and the rest it has no use for
        if (IsIbo(player))
        {
            if (resource == Resource.Gold)
            {
                resource = Resource.CultureToken;
            }
            else if (resource is not (Resource.CultureToken or Resource.Captive))
            {
                return;
            }
        }

        _stock[(player, resource)] = Topped(player, resource, Amount(player, resource), amount);
    }

    // so much more on top of what is had, as far as there is room
    private int Topped(PlayerColor player, Resource resource, int had, int amount) =>
        Math.Max(had, Math.Min(had + amount, Limit(player, resource) ?? int.MaxValue));

    private bool CanPay(PlayerColor player, Price price) => price.Suggest(r => Amount(player, r)) is not null;

    // the price has to be met exactly, out of what the player has
    private TurnRefusal CheckPayment(PlayerColor player, Price price, IReadOnlyDictionary<Resource, int> payment) =>
        !price.IsPaidBy(payment) ? TurnRefusal.WrongPayment
        : payment.Any(p => p.Value > Amount(player, p.Key)) ? TurnRefusal.CannotAfford
        : TurnRefusal.None;

    // for a game entering play, and for a save from before turns were counted
    private void StartTurns()
    {
        Turn = new TurnState { CityLot = Lots.Next() };
        var first = Seating.FirstOrDefault(Players.Contains);
        Turn.First = first;
        Turn.Current = first;
        _steps.Clear();
        _sealed = 0;
    }

    // said in the history, so that it is clear it was not the seating that decided
    private void DrawFirstPlayer(Random draw)
    {
        // against an IBO a player goes first
        var order = Humans.Any() ? Humans.ToList() : [.. TurnOrder];
        Turn.First = Turn.Current = order[draw.Next(0, order.Count)];
        Write(Turn.First, null, new(LogCode.FirstDrawn, Turn.First), []);
    }

    // for a save: what it says about the turn, when it does, and names for the cities that have none
    internal void RestoreTurn(TurnState? saved)
    {
        if (Phase != GamePhase.Play)
        {
            return;
        }

        if (saved is null || !Players.Contains(saved.First) || !Players.Contains(saved.Current))
        {
            StartTurns();
        }
        else
        {
            Turn = saved;
            // only places that are on a civilization board, each once
            Turn.Leaders = (saved.Leaders ?? []).ToDictionary(had => had.Key,
                had => (had.Value ?? []).Where(l => l is >= 0 and < Civilizations.LeadersEach).Distinct().ToList());
            Turn.LostLeaders = (saved.LostLeaders ?? []).ToDictionary(gone => gone.Key, gone => gone.Value ?? []);
            Turn.Dealt = (saved.Dealt ?? []).ToDictionary(dealt => dealt.Key,
                dealt => (dealt.Value ?? []).Distinct().Take(Civilizations.LeadersEach).ToList());
        }

        NumberCities();
        CheckBattle();
    }

    // takes over everything of another copy of the game, for going back to it
    private void CopyFrom(GameState other)
    {
        Width = other.Width;
        Height = other.Height;
        _hexes = other._hexes;
        Phase = other.Phase;
        Turns = other.Turns;
        StartingSet = other.StartingSet;
        Scenario = other.Scenario;
        LimitedPieces = other.LimitedPieces;
        _players.Clear();
        _players.UnionWith(other._players);
        RestoreSeating(other.Seating);
        _stock.Clear();
        foreach (var (key, amount) in other._stock)
        {
            _stock[key] = amount;
        }

        _advances.Clear();
        _advances.UnionWith(other._advances);
        TryRestoreCivilizations(other.ChosenCivilizations);
        CivilizationMode = other.CivilizationMode;
        Variants = other.Variants;
        Turn = other.Turn;

        // the fields are new ones, and have to be drawn anew
        foreach (var hex in _hexes)
        {
            hex.Version++;
        }
    }
}
