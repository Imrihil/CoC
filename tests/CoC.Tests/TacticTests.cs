using CoC.Game;

namespace CoC.Tests;

public class TacticTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;

    // the faces of the combat die by their place on it
    private const int Infantry3 = 4;
    private const int Infantry6 = 10;

    private static readonly HexCoord BlueCity = new(1, 2);
    private static readonly HexCoord East = new(2, 2);
    private static readonly HexCoord RedCity = new(7, 2);
    private static readonly HexCoord ByRedCity = new(6, 2);

    // throws the faces asked for, one after another, and then the last of them again and again
    private sealed class Dice(params int[] faces) : Random
    {
        private int _next;

        public override int Next(int minValue, int maxValue) => faces[Math.Min(_next++, faces.Length - 1)];
    }

    private static Card Tactic(BattleCard battle) =>
        new($"A-{battle}", CardKind.Action, "Karta") { Battle = battle };

    [Fact]
    public void Archers_that_hit_take_a_unit_before_the_dice()
    {
        var game = Skirmish();
        var battle = game.Battle!;

        Assert.True(game.PlayInBattle(Tactic(BattleCard.Archers), attacker: true));
        Assert.True(game.ThrowDice(new Dice(Infantry6, Infantry3)));

        Assert.Equal(2, battle.Defender.Fallen);
        Assert.Equal(0, battle.Attacker.Fallen);
        // the one the archers took counts with the losses of the round
        Assert.Equal(2, battle.Defender.Last!.Lost.Count);
        Assert.Contains(game.Log, entry => entry.Text.StartsWith("Łucznicy: 6"));
    }

    [Fact]
    public void Who_archers_take_is_named_by_the_owner_before_the_dice()
    {
        var game = Table();
        Put(game, BlueCity, Blue, 2);
        Put(game, East, Red, 2);
        Assert.True(game.AddUnit(East, Red, UnitType.Cavalry));
        Assert.True(game.Move(BlueCity, East, new Dictionary<UnitType, int> { [UnitType.Infantry] = 2 }));
        var battle = game.Battle!;

        Assert.True(game.PlayInBattle(Tactic(BattleCard.Archers), attacker: true));
        Assert.True(game.ThrowDice(new Dice(Infantry6)));

        // nothing is thrown before the choice
        Assert.Equal(BattleStage.Struck, battle.Stage);
        Assert.Null(battle.Defender.Last);
        // the units to name can be pointed at on the map, those of the side that has to name one only
        Assert.Contains(new UnitPick(East, Red, UnitType.Infantry), game.UnitPicks());
        Assert.All(game.UnitPicks(), pick => Assert.Equal(Red, pick.Color));
        Assert.False(game.PickUnit(new UnitPick(East, Blue, UnitType.Infantry)));
        Assert.True(game.PickUnit(new UnitPick(East, Red, UnitType.Cavalry), new Dice(Infantry3)));

        Assert.Equal([UnitType.Cavalry], battle.Defender.Last!.Lost.Take(1));
        Assert.NotNull(battle.Attacker.Last);
    }

    [Fact]
    public void Archers_that_take_the_last_defender_still_leave_a_battle_behind()
    {
        var game = Table();
        Put(game, BlueCity, Blue, 2);
        Put(game, East, Red, 1);
        Assert.True(game.Move(BlueCity, East, new Dictionary<UnitType, int> { [UnitType.Infantry] = 2 }));

        Assert.True(game.PlayInBattle(Tactic(BattleCard.Archers), attacker: true));
        Assert.True(game.ThrowDice(new Dice(Infantry6)));

        Assert.Null(game.Battle);
        Assert.Equal([UnitType.Infantry], game.BattleFought!.Defender.Struck);
    }

    [Fact]
    public void A_battle_waiting_for_a_victim_is_kept_across_a_save()
    {
        var game = Table();
        Put(game, BlueCity, Blue, 1);
        Assert.True(game.AddUnit(BlueCity, Blue, UnitType.Cavalry));
        Put(game, East, Red, 1);
        Assert.True(game.Move(BlueCity, East,
            new Dictionary<UnitType, int> { [UnitType.Infantry] = 1, [UnitType.Cavalry] = 1 }));
        Assert.True(game.PlayInBattle(Tactic(BattleCard.Sacrifice), attacker: true));
        Assert.True(game.ThrowDice(new Dice(Infantry3)));
        Assert.Equal(BattleStage.Struck, game.Battle!.Stage);

        var loaded = GameSave.TryDeserialize(GameSave.Serialize(game));

        Assert.Equal(BattleStage.Struck, loaded?.Battle?.Stage);
    }

    [Fact]
    public void A_sacrifice_takes_one_of_each_side_and_the_other_card_with_it()
    {
        var game = Skirmish();
        var battle = game.Battle!;

        Assert.True(game.PlayInBattle(Tactic(BattleCard.HighMorale), attacker: false));
        Assert.True(game.PlayInBattle(Tactic(BattleCard.Sacrifice), attacker: true));
        Assert.True(game.SayReady());
        Assert.True(game.ThrowDice(new Dice(Infantry3)));

        Assert.Null(battle.Defender.CardPlayed);
        Assert.Equal(0, battle.Defender.CardValue);
        Assert.Equal(2, game.Log.Count(entry => entry.Text.StartsWith("Poświęcenie: ")));
    }

    [Fact]
    public void Prepared_defence_is_a_die_for_the_defender_only()
    {
        var game = Skirmish();
        var card = Tactic(BattleCard.PreparedDefense);
        Assert.Equal(TurnRefusal.DefenderOnly, game.CheckPlayInBattle(card, true));
        var battle = game.Battle!;

        Assert.True(game.PlayInBattle(card, attacker: false));
        Assert.True(game.SayReady());
        Assert.True(game.ThrowDice(new Dice(Infantry3)));

        Assert.Equal(3, battle.Defender.Last!.Dice.Count);
    }

    [Fact]
    public void Provocation_costs_the_enemy_one_for_every_unit_and_a_better_position_its_abilities()
    {
        var game = Skirmish();
        var battle = game.Battle!;

        Assert.True(game.PlayInBattle(Tactic(BattleCard.Provocation), attacker: false));
        Assert.True(game.PlayInBattle(Tactic(BattleCard.BetterPosition), attacker: true));
        Assert.True(game.SayReady());
        Assert.True(game.ThrowDice(new Dice(Infantry6)));

        // two sixes and two infantry abilities, less one for each of the two units
        Assert.Equal(12, battle.Attacker.Last!.Value);
        Assert.Equal(12, battle.Defender.Last!.Value);
        Assert.All(battle.Defender.Last.Dice, die => Assert.False(die.Used));
    }

    [Fact]
    public void A_siege_is_for_cities_and_food_buys_the_abilities_back()
    {
        Assert.Equal(TurnRefusal.CityOnly, Skirmish().CheckPlayInBattle(Tactic(BattleCard.Siege), true));

        var game = Table();
        Put(game, ByRedCity, Blue, 3);
        Assert.True(game.Move(ByRedCity, RedCity, new Dictionary<UnitType, int> { [UnitType.Infantry] = 3 }));
        var battle = game.Battle!;
        game.ChangeAmount(Red, Resource.Food, 2 - game.Amount(Red, Resource.Food));

        Assert.True(game.PlayInBattle(Tactic(BattleCard.Siege), attacker: true));
        // face down, the card asks nothing of the defender yet
        Assert.False(game.SiegeBreakable);

        // the cards are turned up first: the defender has a siege to answer before the dice
        Assert.True(game.ThrowDice(new Dice(Infantry6)));
        Assert.Equal(BattleStage.Throw, battle.Stage);
        Assert.Null(battle.Defender.Last);
        Assert.False(game.CanUndo);
        Assert.Null(game.TakesBack(attacker: true));
        Assert.Equal(TurnRefusal.NotNow, game.CheckBattleHand(attacker: false));
        Assert.Contains(game.Log, entry => entry.Text.StartsWith("Karta w walce"));
        Assert.True(game.SiegeBreakable);
        Assert.True(game.ToggleBreakSiege());
        Assert.True(game.SayReady());
        Assert.True(game.ThrowDice(new Dice(Infantry6)));

        Assert.Equal(0, game.Amount(Red, Resource.Food));
        Assert.Contains(battle.Defender.Last!.Dice, die => die.Used);
        Assert.Single(game.Log, entry => entry.Text.StartsWith("Karta w walce"));
    }

    [Fact]
    public void A_siege_nobody_can_pay_off_goes_straight_to_the_dice()
    {
        var game = Table();
        Put(game, ByRedCity, Blue, 3);
        Assert.True(game.Move(ByRedCity, RedCity, new Dictionary<UnitType, int> { [UnitType.Infantry] = 3 }));
        var battle = game.Battle!;
        game.ChangeAmount(Red, Resource.Food, -game.Amount(Red, Resource.Food));

        Assert.True(game.PlayInBattle(Tactic(BattleCard.Siege), attacker: true));
        Assert.True(game.ThrowDice(new Dice(Infantry6)));

        Assert.NotNull(battle.Defender.Last);
    }

    private static GameState Table()
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        Assert.True(AcceptWithInfantry(game));
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        foreach (var color in new[] { Blue, Red })
        {
            Assert.True(game.ToggleAdvance(color, Advance.Tactics));
        }

        Assert.True(game.RemoveUnit(BlueCity, Blue, UnitType.Settler));
        Assert.True(game.RemoveUnit(BlueCity, Blue, UnitType.Infantry));
        return game;
    }

    private static void Put(GameState game, HexCoord field, PlayerColor color, int infantry)
    {
        for (var i = 0; i < infantry; i++)
        {
            Assert.True(game.AddUnit(field, color, UnitType.Infantry));
        }
    }

    // two of Blue's infantry attack two of Red's on the field east of Blue's city
    private static GameState Skirmish()
    {
        var game = Table();
        Put(game, BlueCity, Blue, 2);
        Put(game, East, Red, 2);
        Assert.True(game.Move(BlueCity, East, new Dictionary<UnitType, int> { [UnitType.Infantry] = 2 }));
        return game;
    }
}
