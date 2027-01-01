using CoC.Game;

namespace CoC.Tests;

/// <summary>How the heuristic bot weighs a fight: its odds, what it leaves open and whom it takes points from.</summary>
public class BotWarTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;
    private const PlayerColor Yellow = PlayerColor.Yellow;
    private static readonly HexCoord BlueCity = new(0, 2);
    private static readonly HexCoord Army = new(4, 2);

    private static BattleOdds.Force Infantry(int count) => new(count, 0, 0, 0);

    [Fact]
    public void The_odds_follow_the_numbers_and_the_walls()
    {
        Assert.Equal(1, BattleOdds.Of(Infantry(1), Infantry(0)).Win, 6);
        Assert.Equal(0, BattleOdds.Of(Infantry(0), Infantry(1)).Win, 6);

        // of two alike each wins as often, and now and then both fall
        Assert.InRange(BattleOdds.Of(Infantry(1), Infantry(1)).Win, 0.3, 0.5);
        Assert.True(BattleOdds.Of(Infantry(3), Infantry(1)).Win > 0.9);
        Assert.True(BattleOdds.Of(Infantry(2), Infantry(1), fortress: true).Win
                    < BattleOdds.Of(Infantry(2), Infantry(1)).Win);
        var outcome = BattleOdds.Of(Infantry(3), Infantry(2));
        Assert.InRange(BattleOdds.Outcome.Lost(Infantry(3), outcome.Attackers, _ => 1), 0.1, 2.9);
    }

    private static GameState Start(params PlayerColor[] more)
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(new HexCoord(8, 2), Red));
        foreach (var (color, at) in more.Select((color, i) => (color, new HexCoord(4 + i, 4))))
        {
            Assert.True(game.ToggleStartField(at, color));
        }

        Assert.True(game.AcceptMap());
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        Assert.True(game.ToggleAdvance(Blue, Advance.Tactics));
        Assert.True(game.ToggleAdvance(Red, Advance.Tactics));
        return game;
    }

    private static void Put(GameState game, HexCoord field, PlayerColor color, int infantry)
    {
        for (var i = 0; i < infantry; i++)
        {
            Assert.True(game.AddUnit(field, color, UnitType.Infantry));
        }
    }

    private static void Settle(GameState game, HexCoord field, PlayerColor color) =>
        Assert.True(game.ToggleCityElement(field, CityElement.Settlement, color));

    private static MarchMove March(HexCoord from, HexCoord to, int infantry) =>
        new(from, to, new Dictionary<UnitType, int> { [UnitType.Infantry] = infantry });

    private static BotMove First(GameState game, params BotMove[] moves) =>
        new HeuristicBrain().Order(game, Blue, moves, new Random(1)).First();

    [Fact]
    public void An_empty_city_is_taken_and_a_fortified_one_full_of_troops_is_left_alone()
    {
        var game = Start();
        var city = Army.Neighbours().First(game.Contains);
        Put(game, Army, Blue, 2);
        Settle(game, city, Red);
        BotMove attack = March(Army, city, 2);
        BotMove wait = new EndTurnMove();

        Assert.Equal(attack, First(game, wait, attack));

        Assert.True(game.ToggleCityElement(city, CityElement.Fortress, Red));
        Put(game, city, Red, 3);

        Assert.Equal(wait, First(game, wait, attack));
    }

    [Fact]
    public void The_army_that_leaves_no_city_open_goes()
    {
        var game = Start();
        var target = new HexCoord(5, 2);
        var guarded = new HexCoord(4, 2);
        var free = new HexCoord(6, 2);
        Settle(game, target, Red);
        Settle(game, guarded, Blue);
        Put(game, guarded, Blue, 2);
        Put(game, free, Blue, 2);
        // an army that would walk into the city left empty, and cannot reach the other
        Put(game, new HexCoord(3, 2), Red, 3);

        BotMove goes = March(free, target, 2);
        Assert.Same(goes, First(game, March(guarded, target, 2), goes));
    }

    [Theory]
    [InlineData(Red)]
    [InlineData(Yellow)]
    public void Of_two_cities_that_of_the_one_ahead_is_taken(PlayerColor ahead)
    {
        var game = Start(Yellow);
        var near = Army.Neighbours().Where(game.Contains).ToList();
        var theirs = near[0];
        var others = near[3];
        Put(game, Army, Blue, 2);
        Settle(game, theirs, Red);
        Settle(game, others, Yellow);
        foreach (var advance in new[] { Advance.Storage, Advance.Irrigation, Advance.Engineering, Advance.Roads,
                     Advance.Fishing, Advance.Navigation })
        {
            game.ToggleAdvance(ahead, advance);
        }

        BotMove red = March(Army, theirs, 2);
        BotMove green = March(Army, others, 2);
        var wanted = ahead == Red ? red : green;

        Assert.Equal(wanted, First(game, red, green));
    }
}
