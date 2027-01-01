using CoC.Game;

namespace CoC.Tests;

public class CivBattleTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;

    private static readonly HexCoord BlueCity = new(1, 2);
    private static readonly HexCoord East = new(2, 2);
    private static readonly HexCoord FarRedCity = new(7, 2);

    // the faces of the die, by their place on it
    private const int Cavalry2 = 2;
    private const int Elephant3 = 4;
    private const int Infantry3 = 5;
    private const int Cavalry4 = 6;
    private const int Infantry6 = 10;

    // throws the faces asked for, one after another, and then the last of them again and again
    private sealed class Dice(params int[] faces) : Random
    {
        private int _next;

        public override int Next(int minValue, int maxValue) => faces[Math.Min(_next++, faces.Length - 1)];
    }

    // blue has the civilization, and both know tactics; the city field of blue has no units
    private static GameState Table(Civilization civilization, params PlayerColor[] bots)
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(FarRedCity, Red));
        Assert.True(game.SetCivilization(Blue, civilization));
        foreach (var color in bots)
        {
            Assert.True(game.SetBot(color, true));
        }

        Assert.True(AcceptWithInfantry(game));
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        Assert.True(game.ToggleAdvance(Blue, Advance.Tactics));
        Assert.True(game.ToggleAdvance(Red, Advance.Tactics));
        Assert.True(game.RemoveUnit(BlueCity, Blue, UnitType.Settler));
        Assert.True(game.RemoveUnit(BlueCity, Blue, UnitType.Infantry));
        return game;
    }

    // blue's units set out from the city and fall on red's infantry east of it
    private static GameState Attack(GameState game, int defenders, int place, params (UnitType Type, int Count)[] units)
    {
        foreach (var (type, count) in units)
        {
            Put(game, BlueCity, Blue, type, count);
        }

        if (place >= 0)
        {
            game.Turn.Leaders[Blue] = [place];
        }

        if (defenders > 0)
        {
            Put(game, East, Red, UnitType.Infantry, defenders);
        }

        Assert.True(game.Move(BlueCity, East, units.ToDictionary(u => u.Type, u => u.Count)));
        return game;
    }

    [Fact]
    public void The_Aztecs_keep_the_units_they_defeat_as_captives()
    {
        var game = Table(Civilization.Aztecs);
        Attack(game, 1, -1, (UnitType.Infantry, 2));

        Assert.True(game.ThrowDice(new Dice(Infantry6, Infantry6, Infantry3)));

        Assert.Null(game.Battle);
        Assert.Equal(1, game.Amount(Blue, Resource.Captive));
        Assert.Equal(0, game.Amount(Red, Resource.Captive));
    }

    [Fact]
    public void A_leader_adds_to_the_throw_where_his_rule_says()
    {
        var game = Table(Civilization.Babylonians);
        Attack(game, 2, 2, (UnitType.Leader, 1), (UnitType.Infantry, 1));

        Assert.Contains("Nabopolassar: +2 CV", game.BattleNotes(true));
        Assert.DoesNotContain("Nabopolassar: +2 CV", game.BattleNotes(false));
    }

    [Fact]
    public void Persian_elephants_let_the_enemy_add_two_at_most()
    {
        var game = Table(Civilization.Persia);
        Learn(game, Advance.Storage, Advance.Irrigation, Advance.Husbandry);
        Put(game, East, Red, UnitType.Cavalry);
        Attack(game, 0, -1, (UnitType.Elephant, 1));
        game.Battle!.Defender.CardValue = 2;
        Assert.Contains("Słonie wroga: z bonusów najwyżej +2 CV", game.BattleNotes(false));

        Assert.True(game.ThrowDice(new Dice(Elephant3, Cavalry4)));

        // the four of the die, and of the horse's two and the card's two only two
        Assert.Equal(6, (game.Battle ?? game.BattleFought)!.Defender.Last!.Value);
    }

    [Fact]
    public void Hannibals_enemy_gains_no_more_than_two_in_the_first_round()
    {
        var game = Table(Civilization.Carthage);
        Attack(game, 2, 2, (UnitType.Leader, 1), (UnitType.Infantry, 1));
        game.Battle!.Defender.CardValue = 3;
        Assert.Contains("Hannibal: z bonusów najwyżej +2 CV", game.BattleNotes(false));
        Assert.DoesNotContain("Hannibal: z bonusów najwyżej +2 CV", game.BattleNotes(true));

        Assert.True(game.ThrowDice(new Dice(Infantry3, Infantry3, Infantry6, Infantry6)));

        // two sixes, and of the card's three and the infantry's two only two
        Assert.Equal(14, (game.Battle ?? game.BattleFought)!.Defender.Last!.Value);
    }

    [Fact]
    public void The_great_army_of_Xerxes_wakes_nothing_on_its_dice()
    {
        var game = Table(Civilization.Persia);
        Put(game, BlueCity, Blue, UnitType.Leader);
        game.Turn.Leaders[Blue] = [2];
        Put(game, BlueCity, Blue, UnitType.Infantry, 4);
        Put(game, East, Red, UnitType.Infantry, 4);
        Assert.True(game.Move(BlueCity, East, new Dictionary<UnitType, int>
        {
            [UnitType.Leader] = 1, [UnitType.Infantry] = 4,
        }));

        Assert.True(game.ThrowDice(new Dice(Infantry3)));

        var thrown = (game.Battle ?? game.BattleFought)!.Attacker.Last!;
        Assert.All(thrown.Dice, die => Assert.False(die.Used));
    }

    [Fact]
    public void A_rider_of_Attilas_stops_a_hit_as_an_elephant_would()
    {
        var game = Table(Civilization.Huns);
        Attack(game, 2, 0, (UnitType.Leader, 1), (UnitType.Cavalry, 1));

        Assert.True(game.ThrowDice(new Dice(Cavalry4, Elephant3, Infantry6, Infantry6)));

        var thrown = (game.Battle ?? game.BattleFought)!.Attacker.Last!;
        Assert.True(thrown.Dice[0] is { AsElephant: true, Blocks: true });
        // an elephant on the other die wakes nobody
        Assert.False(thrown.Dice[1].Used);
        Assert.Equal((3, 1), (thrown.Value, thrown.Cancels));
    }

    [Fact]
    public void The_tusks_Akbar_sharpened_stay_sharp_without_him()
    {
        var game = Table(Civilization.India);
        Learn(game, Advance.Storage, Advance.Irrigation, Advance.Husbandry);
        Set(game, Resource.Ore, 1);
        Attack(game, 2, 0, (UnitType.Leader, 1), (UnitType.Elephant, 1));
        Assert.True(game.UseAkbar(true, true));
        Assert.Contains("Akbar Wielki: +1 CV", game.BattleNotes(true));

        Assert.True(game.RemoveUnit(East, Blue, UnitType.Leader));

        Assert.Contains("Akbar Wielki: +1 CV", game.BattleNotes(true));
    }

    [Fact]
    public void Egypt_and_the_Vikings_count_a_battle_withdrawn_from()
    {
        var game = Table(Civilization.Egypt);
        Learn(game, Advance.Myths, Advance.Rituals);
        Set(game, Resource.CultureToken, 0);
        Attack(game, 4, -1, (UnitType.Infantry, 4));
        Assert.True(game.ThrowDice(new Dice(Infantry3)));
        while (game.Battle is { Stage: BattleStage.Casualties })
        {
            Assert.True(game.Lose(true, UnitType.Infantry) || game.Lose(false, UnitType.Infantry));
        }

        Assert.Equal(BattleStage.Decide, game.Battle?.Stage);        Assert.True(game.Withdraw());

        Assert.Equal(1, game.Amount(Blue, Resource.CultureToken));
    }

    // red's infantry falls on the city of blue's from the east, on red's own turn
    private static void Strike(GameState game, int count)
    {
        Assert.True(game.EndTurn());
        Put(game, East, Red, UnitType.Infantry, count);
        Assert.True(game.Move(East, BlueCity, new Dictionary<UnitType, int> { [UnitType.Infantry] = count }));
    }

    [Fact]
    public void A_horseman_of_Japan_counts_for_three_in_defence_of_a_fortress()
    {
        var game = Table(Civilization.Japan);
        Learn(game, Advance.Storage, Advance.Irrigation, Advance.Husbandry);
        // a city takes as many buildings as there are settlements
        Assert.True(game.ToggleCityElement(new(1, 4), CityElement.Settlement, Blue));
        Assert.True(game.ToggleCityElement(BlueCity, CityElement.Fortress, Blue));
        Put(game, BlueCity, Blue, UnitType.Cavalry);
        Strike(game, 2);
        Assert.Contains("Jeździectwo: zdolność jednej Kawalerii to +3 CV", game.BattleNotes(false));

        Assert.True(game.ThrowDice(new Dice(Infantry3, Infantry3, Cavalry2, Infantry3)));

        // two and three on the dice, two for the horse and one more
        Assert.Equal(8, (game.Battle ?? game.BattleFought)!.Defender.Last!.Value);
    }

    // the panel of the battle is closed for as long as a bot is due, so between the rounds the bot waits for the word
    // of a defender with something to do; across two devices the host runs the bot and either may defend
    [Fact]
    public void An_attacking_bot_waits_for_what_the_defender_may_still_do()
    {
        var game = Table(Civilization.Carthage, Red);
        Put(game, BlueCity, Blue, UnitType.Leader);
        game.Turn.Leaders[Blue] = [1];
        Strike(game, 2);
        Assert.True(game.ThrowDice(new Dice(Cavalry2)));
        Assert.True(game.CanSacrificeDido);

        // at one screen
        Assert.True(game.DefenderMayAct);
        Assert.Null(game.BotDue);
        Assert.Equal(Blue, game.Mover);
        Assert.True(game.HereFor(game.Turn.Battle!, attacker: false));
        Assert.False(game.HereFor(game.Turn.Battle!, attacker: true));

        // the host runs the bot, the guest defends
        game.Device = new DeviceSeats([], Host: true);
        Assert.True(game.DefenderMayAct);
        Assert.Null(game.BotDue);
        Assert.Equal(Blue, game.Mover);
        Assert.False(game.MovesHere);

        game.Device = new DeviceSeats([Blue], Host: false);
        Assert.Null(game.BotDue);
        Assert.True(game.MovesHere);
        Assert.True(game.WaiveDecision());

        Assert.False(game.DefenderMayAct);
        Assert.Equal(Red, game.BotDue);
        Assert.False(game.WaiveDecision());
    }

    [Fact]
    public void Dido_gives_herself_up_and_infantry_takes_her_place()
    {
        var game = Table(Civilization.Carthage);
        Put(game, BlueCity, Blue, UnitType.Leader);
        game.Turn.Leaders[Blue] = [1];
        Strike(game, 2);
        Assert.True(game.ThrowDice(new Dice(Cavalry2)));
        Assert.True(game.CanSacrificeDido);

        Assert.True(game.SacrificeDido());

        Assert.Equal((0, 1, 2), (game[BlueCity].Units.GetValueOrDefault((Blue, UnitType.Leader)),
            game[BlueCity].Units.GetValueOrDefault((Blue, UnitType.Infantry)),
            game[East].Units.GetValueOrDefault((Red, UnitType.Infantry))));
        // she is gone: a figure put back stands for one of the others
        Assert.Equal(LeaderState.Lost, game.StateOf(Blue, 1));
        Assert.True(game.AddUnit(BlueCity, Blue, UnitType.Leader));
        Assert.NotEqual(1, game.CurrentLeader(Blue));
    }

    [Fact]
    public void A_leader_who_falls_in_battle_is_gone_for_good()
    {
        var game = Table(Civilization.Rome);
        Attack(game, 2, 0, (UnitType.Leader, 1));
        Assert.True(game.ThrowDice(new Dice(Cavalry2, Infantry6, Infantry6)));

        Assert.Null(game.FindLeader(Blue));
        Assert.Equal(LeaderState.Lost, game.StateOf(Blue, 0));
    }

    [Fact]
    public void Qin_pays_culture_to_block_a_hit()
    {
        var game = Table(Civilization.China);
        Set(game, Resource.CultureToken, 2);
        Attack(game, 2, 0, (UnitType.Leader, 1), (UnitType.Infantry, 1));
        Assert.True(game.ThrowDice(new Dice(Cavalry2, Cavalry2, Infantry6, Infantry6)));

        Assert.Equal(2, game.WardCost(true));
        Assert.True(game.Ward(true));

        Assert.Equal(1, game.Battle!.Attacker.Last!.Cancels);
        Assert.Equal(0, game.Amount(Blue, Resource.CultureToken));
    }

    [Fact]
    public void Embalming_and_rune_stones_answer_what_a_battle_costs()
    {
        var egypt = Table(Civilization.Egypt);
        Learn(egypt, Advance.Myths, Advance.Rituals);
        Set(egypt, Resource.CultureToken, 0);
        Attack(egypt, 1, -1, (UnitType.Infantry, 2));
        Assert.True(egypt.ThrowDice(new Dice(Infantry6, Infantry6, Infantry3)));
        Assert.Equal(1, egypt.Amount(Blue, Resource.CultureToken));

        var vikings = Table(Civilization.Vikings);
        Learn(vikings, Advance.Myths, Advance.Rituals);
        var before = vikings.Points(Blue);
        Attack(vikings, 3, -1, (UnitType.Infantry, 2));
        Assert.True(vikings.ThrowDice(new Dice(Cavalry2, Cavalry2, Infantry6, Infantry6, Infantry6)));

        Assert.Null(vikings.Battle);
        Assert.Equal(before + 1, vikings.Points(Blue));
    }

    [Fact]
    public void Rome_may_make_a_captured_city_happy()
    {
        var game = Table(Civilization.Rome);
        Learn(game, Advance.Draft, Advance.Nationalism);
        Set(game, Resource.CultureToken, 1);
        Assert.True(game.ToggleCityElement(East, CityElement.Settlement, Red));
        Attack(game, 0, -1, (UnitType.Infantry, 1));

        Assert.Equal(Mood.None, game[East].Mood);
        while (game.Aftermath is { Kind: not AftermathKind.Province })
        {
            Assert.True(game.SkipAftermath());
        }

        Assert.True(game.SettleAftermath(East));
        Assert.Equal((Mood.Happy, 0), (game[East].Mood, game.Amount(Blue, Resource.CultureToken)));
    }

    [Fact]
    public void Longships_carry_three()
    {
        var game = Table(Civilization.Vikings);
        Assert.Equal(2, game.ShipRoom(Blue));

        Learn(game, Advance.Fishing, Advance.Navigation, Advance.Warships);

        Assert.Equal((3, 2), (game.ShipRoom(Blue), game.ShipRoom(Red)));
    }

    [Fact]
    public void Fireworks_stop_a_hit_of_the_first_round_for_ore_and_wood()
    {
        var game = Table(Civilization.China);
        Learn(game, Advance.Math, Advance.Metallurgy);
        Set(game, Resource.Ore, 1);
        Set(game, Resource.Wood, 1);
        Attack(game, 2, -1, (UnitType.Infantry, 2));
        Assert.True(game.ThrowDice(new Dice(Infantry6, Infantry6, Infantry6, Infantry6)));
        Assert.True(game.CanUseFireworks(true));

        Assert.True(game.UseFireworks(true));

        Assert.Equal(1, (game.Battle ?? game.BattleFought)!.Attacker.Last!.Cancels);
        Assert.Equal((0, 0), (game.Amount(Blue, Resource.Ore), game.Amount(Blue, Resource.Wood)));
    }

    [Fact]
    public void Pakals_shield_of_the_sun_stops_a_hit_over_an_obelisk()
    {
        var game = Table(Civilization.Maya);
        Learn(game, Advance.Arts);
        Assert.True(game.ToggleCityElement(new(1, 4), CityElement.Settlement, Blue));
        Assert.True(game.ToggleCityElement(BlueCity, CityElement.Obelisk, Blue));
        Put(game, BlueCity, Blue, UnitType.Infantry, 2);
        Put(game, BlueCity, Blue, UnitType.Leader);
        game.Turn.Leaders[Blue] = [2];
        Strike(game, 2);
        // what stops the hit is named before the dice
        Assert.Contains("Pakal: blokuje 1 trafienie", game.BattleNotes(false));
        Assert.DoesNotContain("Pakal: blokuje 1 trafienie", game.BattleNotes(true));

        Assert.True(game.ThrowDice(new Dice(Infantry3)));

        Assert.Equal(1, (game.Battle ?? game.BattleFought)!.Defender.Last!.Cancels);
    }
}
