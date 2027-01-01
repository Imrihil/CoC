using CoC.Game;

namespace CoC.Tests;

/// <summary>What the table waits for is said in one place; what may be done meanwhile follows from it.</summary>
public class PendingTests
{
    private static readonly PlayerColor Blue = PlayerColor.Blue;
    private static readonly PlayerColor Red = PlayerColor.Red;

    private static GameState Playing()
    {
        var game = GameState.Standard();
        Assert.True(AcceptWithInfantry(game));
        return game;
    }

    [Fact]
    public void A_table_in_the_middle_of_a_turn_waits_for_nothing()
    {
        var game = Playing();

        Assert.Empty(game.Waiting);
        Assert.False(game.IsBusy);
        Assert.True(game.CanEndTurn);
        Assert.Equal(TurnRefusal.None, game.CheckBuyAdvance(Advance.Storage));
    }

    [Fact]
    public void An_event_due_stops_everything_until_it_is_seen_to()
    {
        var game = Playing();
        game.Turn.EventDue = Blue;

        Assert.Equal([new Pending(PendingKind.Event, Blue)], game.Waiting);
        Assert.False(game.IsBusy);
        Assert.False(game.CanEndTurn);
        Assert.Equal(TurnRefusal.RaidPending, game.CheckBuyAdvance(Advance.Storage));
    }

    [Fact]
    public void A_question_of_a_card_comes_before_the_event_and_waits_for_whom_it_is_put_to()
    {
        var game = Playing();
        game.Turn.EventDue = Blue;
        game.Turn.Chores.Add(new Chore { Player = Red });

        Assert.Equal([new Pending(PendingKind.Chore, Red), new Pending(PendingKind.Event, Blue)], game.Waiting);
        Assert.Equal(PendingKind.Chore, game.Unfinished);
        Assert.True(game.IsBusy);
    }

    [Fact]
    public void In_a_battle_it_waits_for_the_side_with_losses_to_pick()
    {
        var game = Playing();
        game.Turn.Battle = new Battle
        {
            Stage = BattleStage.Casualties,
            Attacker = new BattleSide { Color = Blue },
            Defender = new BattleSide { Color = Red, Last = new SideThrow { Losses = 1 } },
        };

        Assert.Equal(Red, game.AwaitedFor(PendingKind.Battle));

        game.Turn.Battle.Stage = BattleStage.Decide;

        Assert.Equal(Blue, game.AwaitedFor(PendingKind.Battle));
    }

    [Fact]
    public void A_choice_left_for_the_end_of_the_turn_holds_up_only_that()
    {
        var game = Playing();
        game.Turn.Offered = ["a card"];

        Assert.Equal([new Pending(PendingKind.Goal, Blue)], game.Waiting);
        Assert.False(game.CanEndTurn);
        Assert.Equal(TurnRefusal.None, game.CheckBuyAdvance(Advance.Storage));
    }
}
