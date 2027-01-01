namespace CoC.Game;

/// <summary>What the screen asks before it offers something of the turn, so that it keeps no rule of its own.</summary>
public sealed partial class ActionFlow
{
    // whose turn and which step of it the game was at when last looked
    private (GamePhase, PlayerColor, GameStage, SummaryStep) _turn =
        (game.Phase, game.CurrentPlayer, game.Stage, game.Step);

    /// <summary>
    /// Takes note of a change of the game: what was being put together for a turn that is over, or with a card that is
    /// gone, stands for nothing. True when the game has moved on to another turn or step.
    /// </summary>
    public bool Follow()
    {
        var turn = (Game.Phase, Game.CurrentPlayer, Game.Stage, Game.Step);
        var moved = turn != _turn;
        // a card taken up here may have been played on another page
        if (moved || (CardInPlay is { } taken && !Game.InCurrentHand(taken)))
        {
            _turn = turn;
            Reset();
        }

        return moved;
    }

    /// <summary>
    /// What the advance board of the color shown offers, with why each advance cannot be taken; null where nothing is
    /// to be picked from it.
    /// </summary>
    public Func<Advance, TurnRefusal>? AdvanceOffer(PlayerColor shown)
    {
        // a bot picks its own advances; where only bots play, its board is gone through like a player's
        if (shown != Game.CurrentPlayer || (Game.IsBotTurn && !Game.OnlyBots))
        {
            return null;
        }

        // while the great library's advance is picked, the board offers what it lends
        if (Borrowing)
        {
            var lent = Game.LibraryChoices();
            return advance => lent.Contains(advance) ? TurnRefusal.None : TurnRefusal.NotLent;
        }

        // so is the advance a new temple gives for nothing
        if (PicksDogma)
        {
            return Game.CheckDogmaAdvance;
        }

        return CardInPlay is { } card && GameState.TakesAdvance(card)
                ? advance => Game.CheckBuyAdvance(advance, Study.Usual, card)
            : Game.HasTimeFor(TurnAction.Advance) ? Game.CheckAnyStudy
            : Game.InFreeAdvance && !Game.SummaryHeld ? Game.CheckFreeAdvance
            : null;
    }

    /// <summary>
    /// What each advance would take of the current player, to be written on their board; null where nothing is to be
    /// written: on another board, on that of an IBO, which pays no such price, and for what is borrowed.
    /// </summary>
    public Func<Advance, int>? AdvanceCosts(PlayerColor shown)
    {
        if (Game.Stage == GameStage.Over || shown != Game.CurrentPlayer || Game.IsIbo(shown) || Borrowing || PicksDogma)
        {
            return null;
        }

        var paying = CardInPlay is { } card && GameState.TakesAdvance(card) ? card : null;
        return advance => Game.AdvanceUnits(advance, paying);
    }

    /// <summary>Whether an advance is being picked, so that the board is to stay up.</summary>
    public bool PicksAdvance(PlayerColor shown) =>
        AdvanceOffer(shown) is not null
        && (Borrowing || PicksDogma || Action == TurnAction.Advance || Game.Stage == GameStage.Summary);

    /// <summary>An advance was clicked on the board: borrowed, given by a temple, or picked to be taken.</summary>
    public void PickFromBoard(Advance advance)
    {
        if (Borrowing)
        {
            Borrow(advance);
        }
        else if (PicksDogma)
        {
            Game.TakeDogmaAdvance(advance);
        }
        else
        {
            PickAdvance(advance);
        }
    }

    // the table waits for the advance a temple gives before anything else, and no action is being put together: one
    // that is chosen has the board, or the map, to itself
    private bool PicksDogma =>
        Action is null && CardInPlay is null && !Borrowing && Game.Waiting.FirstOrDefault()?.Kind == PendingKind.Dogma;

    /// <summary>
    /// A token clicked on the bar of the current player: a mood token stands for raising happiness, a culture token for
    /// spreading culture. False where that action is not to be had.
    /// </summary>
    public bool ChooseByToken(PlayerColor shown, Resource token)
    {
        var action = token == Resource.MoodToken ? TurnAction.Happiness : TurnAction.Influence;
        if (shown != Game.CurrentPlayer || !IsOpen(action))
        {
            return false;
        }

        Choose(action);
        return true;
    }

    /// <summary>
    /// A resource clicked on the bar of the current player: the first takes up the collecting, and with the city pointed
    /// out each one takes one of it.
    /// </summary>
    public bool CollectOne(PlayerColor shown, Resource resource)
    {
        if (shown != Game.CurrentPlayer || (!Collecting && !ChooseCollecting()))
        {
            return false;
        }

        Take(resource);
        return true;
    }

    /// <summary>Whether a press on that field, or on that unit of it, answers something the game is asking.</summary>
    public bool Answers(HexCoord field, PieceHit? unit) =>
        (Game.Chore is not null && Marks().Any(mark => mark.Field == field))
        || (unit is { } hit && Game.UnitPicks().Contains(new UnitPick(field, hit.Color, hit.Type)));
}
