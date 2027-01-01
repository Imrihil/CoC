using CoC.Game;

namespace CoC.Tests;

/// <summary>Where two people fight, the dice wait for the defender's word.</summary>
public class DefenderReadyTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;

    private static readonly HexCoord BlueCity = new(1, 2);
    private static readonly HexCoord East = new(2, 2);
    private static readonly HexCoord RedCity = new(7, 2);

    private static Card Tactic(BattleCard battle) =>
        new($"A-{battle}", CardKind.Action, "Karta") { Battle = battle };

    private sealed class Hands(params Card[] red) : ICardSource
    {
        public IReadOnlyList<Card> Hand(PlayerColor color) => color == Red ? red : [];

        public Card? Draw(PlayerColor color, CardKind kind, IReadOnlyCollection<string> held) => null;

        public bool Discard(PlayerColor color, string id) => true;
    }

    // two of Blue's infantry attack two of Red's, both of whom know tactics
    private static GameState Skirmish(params Card[] redHand)
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        Assert.True(TestTable.AcceptWithInfantry(game));
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        Assert.True(game.ToggleAdvance(Blue, Advance.Tactics));
        Assert.True(game.ToggleAdvance(Red, Advance.Tactics));
        for (var i = 0; i < 2; i++)
        {
            Assert.True(game.AddUnit(BlueCity, Blue, UnitType.Infantry));
            Assert.True(game.AddUnit(East, Red, UnitType.Infantry));
        }

        game.Cards = new Hands(redHand);
        Assert.True(game.Move(BlueCity, East, new Dictionary<UnitType, int> { [UnitType.Infantry] = 2 }));
        return game;
    }

    [Fact]
    public void The_dice_wait_until_a_defender_with_a_card_says_so()
    {
        var game = Skirmish(Tactic(BattleCard.HighMorale));

        Assert.True(game.AwaitsDefender);
        Assert.False(game.CanThrow);
        Assert.False(game.ThrowDice());

        Assert.True(game.SayReady());

        Assert.False(game.SayReady());
        Assert.True(game.ThrowDice());
    }

    [Fact]
    public void A_card_of_the_attacker_asks_the_defender_again()
    {
        var game = Skirmish(Tactic(BattleCard.HighMorale));
        Assert.True(game.SayReady());

        Assert.True(game.PlayInBattle(Tactic(BattleCard.Flanking), attacker: true));

        Assert.True(game.AwaitsDefender);
        Assert.Equal(Red, game.AwaitedFor(PendingKind.Battle));
        Assert.True(game.PlayInBattle(Tactic(BattleCard.HighMorale), attacker: false));
        Assert.True(game.AwaitsDefender);
        Assert.True(game.SayReady());
        Assert.True(game.CanThrow);
    }

    [Fact]
    public void A_defender_with_nothing_to_choose_is_not_asked()
    {
        var game = Skirmish();

        Assert.False(game.AwaitsDefender);
        Assert.True(game.ThrowDice());
    }
}
