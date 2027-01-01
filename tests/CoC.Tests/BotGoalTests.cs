using CoC.Game;

namespace CoC.Tests;

/// <summary>What the heuristic bot makes of the points that wait at the end of a few actions.</summary>
public class BotGoalTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;
    private static readonly HexCoord City = new(1, 2);
    private static readonly HexCoord Forest = new(2, 2);
    private static readonly HexCoord Plain = new(0, 2);

    // a hand of one objective card for Blue
    private sealed class Hand(ObjectiveGoal goal) : ICardSource
    {
        private readonly Card _card = new("O", CardKind.Objective, "Cel") { Goal = goal };

        IReadOnlyList<Card> ICardSource.Hand(PlayerColor color) => color == Blue ? [_card] : [];

        public IReadOnlyList<Card> Deck => [_card];

        public Card? Draw(PlayerColor color, CardKind kind, IReadOnlyCollection<string> held) => null;
    }

    private static GameState Start(ObjectiveGoal? goal = null)
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, hex.Coord == Forest ? Terrain.Forest : Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(City, Blue));
        Assert.True(game.ToggleStartField(new HexCoord(7, 2), Red));
        Assert.True(game.AcceptMap());
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        game.Cards = goal is { } wanted ? new Hand(wanted) : null;
        return game;
    }

    private static BotMove First(GameState game, params BotMove[] moves) =>
        new HeuristicBrain().Order(game, Blue, moves, new Random(1)).First();

    [Fact]
    public void A_free_advance_that_completes_a_goal_goes_before_a_better_one()
    {
        BotMove better = new FreeAdvanceMove(Advance.Storage);
        BotMove last = new FreeAdvanceMove(Advance.Metallurgy);
        GameState Learnt(ObjectiveGoal? goal)
        {
            var game = Start(goal);
            foreach (var advance in new[] { Advance.Math, Advance.Astronomy, Advance.Medicine })
            {
                Assert.True(game.ToggleAdvance(Blue, advance));
            }

            return game;
        }

        Assert.Equal(better, First(Learnt(null), better, last));
        Assert.Equal(last, First(Learnt(ObjectiveGoal.Science), better, last));
    }

    [Fact]
    public void What_a_goal_asks_to_have_in_store_is_collected()
    {
        BotMove food = new CollectMove(City, [new Harvest(Plain, Resource.Food)]);
        BotMove wood = new CollectMove(City, [new Harvest(Forest, Resource.Wood)]);

        GameState Hungry(ObjectiveGoal? goal)
        {
            var game = Start(goal);
            game.ChangeAmount(Blue, Resource.Food, -game.Amount(Blue, Resource.Food));
            return game;
        }

        // food is wanted more, until a card asks for wood
        Assert.Equal(food, First(Hungry(null), food, wood));
        Assert.Equal(wood, First(Hungry(ObjectiveGoal.Timber), food, wood));
    }
}
