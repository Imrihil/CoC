using CoC.Game;

namespace CoC.Tests;

// a table of bots alone, looked through on a page
public sealed partial class BotTests
{
    private static string Everything(GameState game) =>
        GameSave.Serialize(game) + string.Join(';', game.Seating.Select(color =>
            string.Join(',', game.Cards!.Hand(color).Select(card => card.Id))));

    [Fact]
    public void Looking_through_the_choices_of_a_bot_changes_nothing()
    {
        var dice = new Random(7);
        var game = Table(2, new Variants(), dice, "watched");
        game.GuardsBots = true;
        var brain = new HeuristicBrain();
        var tried = 0;
        var cardsOnTable = 0;
        for (var at = 0; at < 200 && game.Stage != GameStage.Over; at++)
        {
            Assert.True(game.BotDue is not null, $"nobody is due: {Describe(game)}");
            if (at % 4 == 0)
            {
                var before = Everything(game);
                foreach (var move in BotMoves.For(game, game.BotDue!.Value, new Random(at)))
                {
                    move.Run(game, new Random(at));
                    tried++;
                }

                Assert.Equal(before, Everything(game));
            }

            // the card of an event moves apart from the change that is remembered
            if (game.DrawnEvent is { } drawn)
            {
                var before = Everything(game);
                game.BotPlay.OffersKeeping(drawn);
                game.FinishEvent(drawn);
                game.SkipEvent(drawn);
                foreach (var color in game.Seating)
                {
                    game.KeepDrawnEvent(color, drawn);
                }

                Assert.Equal(before, Everything(game));
                cardsOnTable++;
            }

            var stood = Everything(game);
            var made = Bot.Step(game, brain, dice);
            Assert.NotNull(made);
            Assert.NotEqual(stood, Everything(game));
        }

        Assert.True(tried > 100, $"{tried} moves tried");
        Assert.True(cardsOnTable > 0, "no event card came up");
    }

    [Fact]
    public void A_bot_among_bots_shows_what_it_makes_of_its_choices()
    {
        var game = Table(2, new Variants(), new Random(3), "weighed");
        var color = game.CurrentPlayer;
        var flow = new ActionFlow(game);
        Assert.False(game.Watching);
        game.GuardsBots = true;

        Assert.True(game.Watching);
        Assert.False(game.HandHidden(color, turnedOver: false));
        Assert.Null(flow.Closed(TurnAction.ActivateCity));
        var weighed = game.BotPlay.Appraisal()!;
        var activate = weighed.Of(move => BotAppraisal.ActionOf(move) == TurnAction.ActivateCity)!.Value;
        Assert.NotNull(activate.Value);
        Assert.Contains(Enum.GetValues<TurnAction>(),
            action => weighed.Of(move => BotAppraisal.ActionOf(move) == action) is { Best: true });
        Assert.Same(weighed, game.BotPlay.Appraisal());

        Assert.True(game.BotPlay.Step());

        Assert.NotSame(weighed, game.BotPlay.Appraisal());

        // moving by itself, it is only watched
        game.BotPlay.Pace = 3;
        flow.Reset();
        flow.Choose(TurnAction.Advance);
        Assert.Null(flow.Action);
    }

    [Fact]
    public void The_fields_a_picked_group_can_go_to_say_what_that_is_worth_to_the_bot()
    {
        var game = Table(2, new Variants(), new Random(3), "marches");
        game.GuardsBots = true;
        var color = game.CurrentPlayer;
        var city = game.Cities(color)[0];
        Assert.True(game.AddUnit(city, color, UnitType.Settler));
        var settlers = game[city].Units[(color, UnitType.Settler)];
        var flow = new ActionFlow(game);
        flow.Choose(TurnAction.Move);
        flow.Click(city);

        var targets = flow.Marks().Where(mark => mark.Kind != MarkKind.Source).ToList();

        Assert.NotEmpty(targets);
        Assert.All(targets, mark => Assert.NotNull(mark.Worth));
        // what the brain makes of the same march
        var thought = new HeuristicBrain().Appraise(game, color, BotMoves.For(game, color, new Random(0)));
        foreach (var mark in targets)
        {
            var same = thought.Single(one => one.Move is MarchMove march && march.From == city
                && march.To == mark.Field && march.Into is null
                && march.Group.GetValueOrDefault(UnitType.Settler) == settlers);
            Assert.Equal(same.Value, mark.Worth!.Value.Value);
        }
    }

    [Fact]
    public void The_steps_of_an_IBO_go_through_at_a_table_only_looked_at()
    {
        var dice = new Random(11);
        var game = new GameState(2, 2);
        Assert.True(game.UseStandardMap(2));
        var colors = game.Seating.Where(color => game.StartFields(color).Count > 0).ToList();
        Assert.True(game.SetBot(colors[0], true));
        Assert.True(game.SetIbo(colors[1], true));
        Attach(game, dice, "beside");
        Assert.True(game.AcceptMap(dice));
        game.GuardsBots = true;
        var brain = new HeuristicBrain();
        var steps = 0;
        for (var at = 0; at < 300 && game.Stage != GameStage.Over; at++)
        {
            if (game.BotDue is not null)
            {
                Assert.NotNull(Bot.Step(game, brain, dice));
            }
            else if (game.CanIboStep)
            {
                var stood = Everything(game);
                Assert.True(game.TakeIboStep(), Describe(game));
                Assert.NotEqual(stood, Everything(game));
                steps++;
            }
            else
            {
                // what the table itself has to decide for the IBO, as the placing of a raid
                Assert.NotNull(game.IboWaits);
                break;
            }
        }

        Assert.True(steps > 5, $"{steps} steps of the IBO");
    }

    [Fact]
    public void With_a_player_at_the_table_the_cards_and_choices_of_a_bot_stay_its_own()
    {
        var dice = new Random(3);
        var game = new GameState(2, 2);
        Assert.True(game.UseStandardMap(2));
        var first = game.Seating.First(color => game.StartFields(color).Count > 0);
        Assert.True(game.SetBot(first, true));
        Attach(game, dice, "mixed");
        Assert.True(game.AcceptMap(dice));
        game.GuardsBots = true;
        for (var at = 0; at < 50 && !game.IsBotTurn; at++)
        {
            Assert.True(game.EndTurn());
        }

        var flow = new ActionFlow(game);

        Assert.True(game.IsBotTurn);
        Assert.False(game.Watching);
        Assert.True(game.HandHidden(first, turnedOver: false));
        Assert.NotNull(flow.Closed(TurnAction.ActivateCity));
    }
}
