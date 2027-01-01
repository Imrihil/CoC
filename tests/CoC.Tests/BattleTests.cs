using CoC.Game;

namespace CoC.Tests;

public class BattleTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;
    private const PlayerColor Grey = PlayerColor.Barbarians;

    private static readonly HexCoord BlueCity = new(1, 2);
    private static readonly HexCoord RedCity = new(7, 2);
    private static readonly HexCoord Forest = new(0, 1);
    private static readonly HexCoord East = new(2, 2);
    private static readonly HexCoord FurtherEast = new(3, 2);
    private static readonly HexCoord Sea = new(0, 3);
    private static readonly HexCoord OpenSea = new(0, 4);

    // the faces of the die, by their place on it
    private const int Leader1 = 0;
    private const int Cavalry2 = 2;
    private const int Elephant2 = 3;
    private const int Elephant3 = 4;
    private const int Infantry3 = 5;
    private const int Cavalry4 = 6;
    private const int Infantry5 = 9;
    private const int Infantry6 = 10;

    // throws the faces asked for, one after another, and then the last of them again and again
    private sealed class Dice(params int[] faces) : Random
    {
        private int _next;

        public override int Next(int minValue, int maxValue) => faces[Math.Min(_next++, faces.Length - 1)];
    }

    private static GameState Table()
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        game.Paint(Forest, Terrain.Forest);
        game.Paint(Sea, Terrain.Water);
        game.Paint(OpenSea, Terrain.Water);
        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        Assert.True(AcceptWithInfantry(game));
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        Learn(game, Blue, Advance.Tactics);
        // Blue's city starts without its settler and infantry, which would only get in the way of the counting
        Assert.True(game.RemoveUnit(BlueCity, Blue, UnitType.Settler));
        Assert.True(game.RemoveUnit(BlueCity, Blue, UnitType.Infantry));
        return game;
    }

    private static void Fanatics(GameState game) =>
        Learn(game, Blue, Advance.Myths, Advance.StateReligion, Advance.Dogma, Advance.Fanaticism);

    private static void Build(GameState game, HexCoord city, PlayerColor color, params CityElement[] elements)
    {
        foreach (var element in elements)
        {
            Assert.True(game.ToggleCityElement(city, element, color), $"{element} was refused");
        }
    }

    // more settlements, for cities to grow
    private static void Settle(GameState game, PlayerColor color, params HexCoord[] fields)
    {
        foreach (var field in fields)
        {
            Build(game, field, color, CityElement.Settlement);
        }
    }

    private static Dictionary<UnitType, int> Group(params (UnitType Type, int Count)[] units) =>
        units.ToDictionary(u => u.Type, u => u.Count);

    private static int Count(GameState game, HexCoord field, PlayerColor color, UnitType type) =>
        game[field].Units.GetValueOrDefault((color, type));

    [Fact]
    public void A_side_reaches_for_its_cards_once_a_round_and_only_with_the_tactics()
    {
        var game = Skirmish(2, 2);
        Assert.Equal(Red, game.CardPlayerOf(attacker: false));
        Assert.Equal(TurnRefusal.None, game.CheckBattleHand(attacker: true));
        Assert.Equal(TurnRefusal.CardsNeedTactics, game.CheckBattleHand(attacker: false));

        var card = new Card("A1", CardKind.Action, "Karta") { Battle = BattleCard.HighMorale };
        Assert.True(game.PlayInBattle(card, attacker: true));

        Assert.Equal(TurnRefusal.CardSpent, game.CheckBattleHand(attacker: true));
    }

    [Fact]
    public void A_card_goes_back_to_the_hand_until_the_dice_are_thrown()
    {
        var game = Skirmish(2, 2);
        var card = new Card("A1", CardKind.Action, "Karta") { Battle = BattleCard.HighMorale };
        Assert.Null(game.TakesBack(attacker: true));
        var lines = game.Log.Count;
        Assert.True(game.PlayInBattle(card, attacker: true));
        Assert.Empty(game.InHand(Blue, [card]));
        Assert.Equal(Blue, game.TakesBack(attacker: true));

        Assert.True(game.TakeBackCard(attacker: true));

        var side = game.Battle!.Attacker;
        Assert.Equal((null, null, 0), (side.CardPlayed, side.CardId, side.CardValue));
        Assert.Equal([card], game.InHand(Blue, [card]));
        Assert.Equal(lines, game.Log.Count);
        Assert.Equal(TurnRefusal.None, game.CheckPlayInBattle(card, attacker: true));
        Assert.False(game.TakeBackCard(attacker: true));

        // taking it back is a step of its own
        Assert.True(game.Undo());
        Assert.Equal(BattleCard.HighMorale, game.Battle!.Attacker.CardPlayed);

        Assert.True(game.ThrowDice(new Random(1)));
        Assert.Null(game.TakesBack(attacker: true));
    }

    [Fact]
    public void The_bonuses_of_a_side_are_summed_before_the_dice_and_after_them()
    {
        var game = Table();
        Settle(game, Red, East);
        Learn(game, Red, Advance.Tactics);
        Build(game, East, Red, CityElement.Fortress);
        Put(game, East, Red, UnitType.Infantry, 2);
        Put(game, BlueCity, Blue, UnitType.Infantry, 2);
        Assert.True(game.Move(BlueCity, East, Group((UnitType.Infantry, 2))));
        var battle = game.Battle!;
        var card = new Card("A1", CardKind.Action, "Karta") { Battle = BattleCard.HighMorale };
        Assert.True(game.PlayInBattle(card, attacker: true));

        // the fortress of the defender is there to see; the card of the attacker lies face down
        Assert.Equal((0, 0), game.BattleBonus(battle, attacker: true));
        Assert.Equal((0, 1), game.BattleBonus(battle, attacker: false));

        Assert.True(game.ThrowDice(new Random(1)));

        var thrown = battle.Attacker.Last!;
        var woken = thrown.Dice.Count(d => d.Used && !d.Blocks && d.Face.Icon == UnitType.Infantry);
        Assert.Equal((GameState.MoraleValue + woken, thrown.Cancels), game.BattleBonus(battle, attacker: true));
    }

    [Fact]
    public void A_card_face_down_is_not_told_of_until_the_dice()
    {
        var game = Skirmish(2, 2);
        var battle = game.Battle!;
        var card = new Card("A1", CardKind.Action, "Karta") { Battle = BattleCard.Flanking };
        Assert.True(game.PlayInBattle(card, attacker: true));

        Assert.Null(game.CardShown(battle, attacker: true));
        Assert.Equal(2, game.KnownDiceCount(attacker: true));
        Assert.Equal(3, game.DiceCount(true));
        Assert.DoesNotContain(game.BattleNotes(true), note => note.StartsWith("Karta"));
        Assert.DoesNotContain(game.Log, entry => entry.Card == "A1");

        Assert.True(game.ThrowDice(new Random(1)));

        Assert.Equal(3, battle.Attacker.Last!.Dice.Count);
        Assert.Single(game.Log, entry => entry.Card == "A1" && entry.Text.StartsWith("Karta w walce"));
    }

    [Fact]
    public void The_die_has_the_faces_of_the_one_in_the_box()
    {
        var faces = CombatDie.Faces.Select(face => (face.Value, face.Icon)).Order();

        Assert.Equal(
            [
                (1, UnitType.Leader), (1, UnitType.Leader),
                (2, UnitType.Elephant), (2, UnitType.Cavalry),
                (3, UnitType.Infantry), (3, UnitType.Elephant),
                (4, UnitType.Elephant), (4, UnitType.Cavalry),
                (5, UnitType.Infantry), (5, UnitType.Cavalry),
                (6, UnitType.Infantry), (6, UnitType.Infantry),
            ],
            faces);
    }

    // Blue's infantry next to its city, Red's on the field east of it; then Blue attacks
    private static GameState Skirmish(int attackers, int defenders)
    {
        var game = Table();
        Put(game, BlueCity, Blue, UnitType.Infantry, attackers);
        Put(game, East, Red, UnitType.Infantry, defenders);
        Assert.True(game.Move(BlueCity, East, Group((UnitType.Infantry, attackers))));
        return game;
    }

    [Fact]
    public void A_city_razed_for_want_of_a_settlement_pays_for_its_size_and_for_each_element()
    {
        var game = Table();
        Settle(game, Red, East);
        Learn(game, Red, Advance.Myths);
        Build(game, East, Red, CityElement.Temple);
        // blue has all seven settlements out, so it has none to put in the captured one
        Settle(game, Blue, [.. Enumerable.Range(3, Box.Count(Blue, CityElement.Settlement) - 1)
            .Select(column => new HexCoord(column, 4))]);
        Put(game, BlueCity, Blue, UnitType.Infantry);
        var gold = game.Amount(Blue, Resource.Gold);

        Assert.True(game.Move(BlueCity, East, Group((UnitType.Infantry, 1))));

        Assert.Empty(game[East].CityElements);
        Assert.Equal(gold + 4, game.Amount(Blue, Resource.Gold));
    }

    [Fact]
    public void Moving_on_to_an_enemy_starts_a_battle_that_holds_up_everything_else()
    {
        var game = Skirmish(2, 2);

        var battle = Assert.IsType<Battle>(game.Battle);
        Assert.Equal((East, (HexCoord?)BlueCity, Blue, Red), (battle.Field, battle.From, battle.Attacker.Color, battle.Defender.Color));
        Assert.Equal((2, 2), (game.DiceCount(true), game.DiceCount(false)));
        Assert.False(game.EndTurn());
        Assert.False(game.EndMove());
        Assert.Equal(TurnRefusal.BattlePending, game.CheckFoundCity(BlueCity));
        Assert.Equal(TurnRefusal.BattlePending, game.CheckMove(East, BlueCity, Group((UnitType.Infantry, 2))));
    }

    [Fact]
    public void The_throws_of_the_rulebook_examples_come_to_what_it_says()
    {
        // three infantry: 3 + 5 + 4 and two infantry icons; two infantry: 6 + 1 and one icon
        var game = Skirmish(3, 2);

        Assert.True(game.ThrowDice(new Dice(Infantry3, Infantry5, Cavalry4, Infantry6, Leader1)));

        Assert.Contains(game.Log, e => e.Text.StartsWith("Runda walki 1: Niebieski 14 CV, Czerwony 8 CV"));
    }

    [Fact]
    public void A_leader_throws_one_die_again_and_a_cavalry_adds_two()
    {
        var game = Table();
        Put(game, BlueCity, Blue, UnitType.Infantry, 2);
        Put(game, BlueCity, Blue, UnitType.Cavalry);
        Put(game, BlueCity, Blue, UnitType.Leader);
        Put(game, East, Red, UnitType.Infantry, 4);
        Assert.True(game.Move(BlueCity, East,
            Group((UnitType.Infantry, 2), (UnitType.Cavalry, 1), (UnitType.Leader, 1))));

        Assert.True(game.ThrowDice(new Dice(Cavalry4, Cavalry2, Elephant3, Leader1, Infantry6, Infantry3)));

        var thrown = game.Battle!.Attacker.Last!;
        Assert.Equal(18, thrown.Value);
        Assert.Contains(thrown.Dice, die => die.First?.Icon == UnitType.Leader && die.Face.Value == 6);
    }

    [Theory]
    [InlineData(false, 4, 1, 0)]
    [InlineData(true, 7, 0, 1)]
    public void An_elephants_die_may_count_instead_when_that_costs_the_enemy_more(
        bool spare, int value, int cancels, int fallen)
    {
        var game = Table();
        Put(game, BlueCity, Blue, UnitType.Infantry);
        Put(game, BlueCity, Blue, UnitType.Elephant);
        Put(game, East, Red, UnitType.Infantry, 2);
        Assert.True(game.Move(BlueCity, East, Group((UnitType.Infantry, 1), (UnitType.Elephant, 1))));

        // Blue: an elephant's three and a footman's three; Red: two riders it does not have
        Assert.True(game.ThrowDice(new Dice(Elephant3, Infantry3, Cavalry2, Cavalry2)));

        var battle = game.Battle!;
        Assert.Equal(BattleStage.Boost, battle.Stage);
        Assert.True(game.CanSpareElephant(true));
        Assert.False(game.ToggleElephant(true, 1));
        // it can be put back as often as wanted before going on
        Assert.True(game.ToggleElephant(true, 0));
        Assert.True(game.ToggleElephant(true, 0));
        if (spare)
        {
            Assert.True(game.ToggleElephant(true, 0));
        }

        Assert.Equal((value, cancels), (battle.Attacker.Last!.Value, battle.Attacker.Last.Cancels));
        Assert.True(game.DeclineBoost(true));
        Assert.Equal(fallen, battle.Defender.Last!.Lost.Count);
        Assert.False(game.CanSpareElephant(true));
    }

    [Fact]
    public void Barbarians_are_not_asked_about_their_elephants()
    {
        var game = Table();
        Put(game, BlueCity, Blue, UnitType.Infantry, 2);
        Put(game, East, Grey, UnitType.Infantry);
        Put(game, East, Grey, UnitType.Elephant);
        Assert.True(game.Move(BlueCity, East, Group((UnitType.Infantry, 2))));

        // Blue: two riders it does not have; the barbarians' elephant and footman
        Assert.True(game.ThrowDice(new Dice(Cavalry2, Cavalry2, Elephant3, Infantry3)));

        Assert.False(game.CanSpareElephant(false));
        Assert.NotEqual(BattleStage.Boost, game.Battle?.Stage ?? BattleStage.Decide);
    }

    [Fact]
    public void An_elephant_gives_up_its_die_and_cancels_a_hit()
    {
        var game = Table();
        Put(game, BlueCity, Blue, UnitType.Infantry);
        Put(game, BlueCity, Blue, UnitType.Leader);
        Put(game, BlueCity, Blue, UnitType.Elephant);
        Put(game, East, Red, UnitType.Infantry, 2);
        Assert.True(game.Move(BlueCity, East,
            Group((UnitType.Infantry, 1), (UnitType.Leader, 1), (UnitType.Elephant, 1))));

        // Blue: a leader thrown again, a leader left as it is and an elephant; Red: two sixes
        Assert.True(game.ThrowDice(new Dice(Leader1, Leader1, Elephant2, Infantry5, Infantry6)));

        var battle = game.Battle!;
        Assert.Equal(7, battle.Attacker.Last!.Value);
        Assert.Equal(1, battle.Attacker.Last.Cancels);
        // 14 of Red's make two hits, one of them cancelled; Blue says who falls
        Assert.Equal(BattleStage.Casualties, battle.Stage);
        Assert.Equal(1, battle.Attacker.Last.Losses);
        Assert.False(game.CanUndo);
        Assert.False(game.CanLose(false, UnitType.Infantry));
        Assert.True(game.Lose(true, UnitType.Elephant));
        Assert.Equal(0, Count(game, East, Blue, UnitType.Elephant));
        Assert.Equal(BattleStage.Decide, game.Battle!.Stage);
    }

    [Fact]
    public void Units_fall_without_asking_where_there_is_no_choice_and_the_battle_ends()
    {
        var game = Skirmish(4, 1);

        Assert.True(game.ThrowDice(new Dice(Infantry6)));

        Assert.Null(game.Battle);
        Assert.Equal(0, Count(game, East, Red, UnitType.Infantry));
        // Red's one die made a hit too
        Assert.Equal(3, Count(game, East, Blue, UnitType.Infantry));
        Assert.Equal(0, game.Movable(East, UnitType.Infantry));
        Assert.Contains(game.Log, e => e.Text == "Niebieski wygrywa bitwę");
    }

    [Fact]
    public void The_attacker_can_draw_back_with_everything_and_stays_put_for_the_turn()
    {
        var game = Table();
        Put(game, BlueCity, Blue, UnitType.Infantry, 2);
        Put(game, BlueCity, Blue, UnitType.Settler);
        Put(game, East, Red, UnitType.Infantry, 2);
        Assert.True(game.Move(BlueCity, East, Group((UnitType.Infantry, 2), (UnitType.Settler, 1))));
        // nothing but low throws, which hit nobody
        Assert.True(game.ThrowDice(new Dice(Leader1)));
        Assert.Equal(BattleStage.Decide, game.Battle!.Stage);

        Assert.True(game.Withdraw());

        Assert.Null(game.Battle);
        Assert.Equal(2, Count(game, BlueCity, Blue, UnitType.Infantry));
        Assert.Equal(1, Count(game, BlueCity, Blue, UnitType.Settler));
        Assert.Equal(0, game.Movable(BlueCity, UnitType.Infantry));
        Assert.Equal(2, Count(game, East, Red, UnitType.Infantry));
        // the move action goes on with its other groups
        Assert.True(game.IsMoving);
    }

    [Fact]
    public void Fighting_on_is_another_round()
    {
        var game = Skirmish(2, 2);
        Assert.True(game.ThrowDice(new Dice(Leader1)));

        Assert.True(game.FightOn());

        Assert.Equal((2, BattleStage.Throw), (game.Battle!.Round, game.Battle.Stage));
        Assert.True(game.ThrowDice(new Dice(Infantry6)));
        Assert.Null(game.Battle);
        Assert.Contains(game.Log, e => e.Text == "Bitwa bez zwycięzcy: obie strony straciły wojsko");
    }

    [Fact]
    public void Settlers_without_an_army_fall_without_a_die_thrown()
    {
        var game = Table();
        Put(game, BlueCity, Blue, UnitType.Infantry);
        Put(game, East, Red, UnitType.Settler, 2);

        Assert.True(game.Move(BlueCity, East, Group((UnitType.Infantry, 1))));

        Assert.Null(game.Battle);
        Assert.Equal(0, Count(game, East, Red, UnitType.Settler));
        Assert.Equal(0, game.Movable(East, UnitType.Infantry));
        // nothing was left to chance, so it can be taken back
        Assert.True(game.Undo());
        Assert.Equal(2, Count(game, East, Red, UnitType.Settler));
        Assert.Equal(1, Count(game, BlueCity, Blue, UnitType.Infantry));
    }

    [Fact]
    public void Settlers_do_not_go_to_an_enemy_alone()
    {
        var game = Table();
        Put(game, BlueCity, Blue, UnitType.Settler);
        Put(game, East, Red, UnitType.Infantry);

        Assert.Equal(TurnRefusal.NeedsArmy, game.CheckMove(BlueCity, East, Group((UnitType.Settler, 1))));
    }

    [Fact]
    public void An_undefended_city_is_taken_with_its_buildings_and_pays_for_its_size()
    {
        var game = Table();
        Settle(game, Red, East);
        Learn(game, Red, Advance.Writing);
        Build(game, East, Red, CityElement.Academy);
        Assert.True(game.SetMood(East, Mood.Happy));
        Put(game, BlueCity, Blue, UnitType.Infantry);

        Assert.True(game.Move(BlueCity, East, Group((UnitType.Infantry, 1))));

        Assert.Null(game.Battle);
        Assert.Equal(Blue, game[East].CityElements[CityElement.Settlement]);
        Assert.Equal(Blue, game[East].CityElements[CityElement.Academy]);
        Assert.Equal(Mood.Angry, game[East].Mood);
        // taken over, it is still called as its founder called it
        Assert.Equal((Red, "M2"), (game[East].CityFounder, game.CityName(East)));
        // size two, and one more for a happy city
        Assert.Equal(3, game.Amount(Blue, Resource.Gold));

        // the one who lost it may put a settler in another city
        var open = Assert.IsType<Aftermath>(game.Aftermath);
        Assert.Equal((AftermathKind.Refugee, Red), (open.Kind, open.Player));
        Assert.Equal([RedCity], game.AftermathCities());
        Assert.False(game.EndTurn());
        Assert.True(game.SettleAftermath(RedCity));
        Assert.Equal(2, Count(game, RedCity, Red, UnitType.Settler));
        Assert.Null(game.Aftermath);
        Assert.True(game.EndTurn());
    }

    [Fact]
    public void An_angry_city_is_worth_one_gold_and_influenced_buildings_stay()
    {
        var game = Table();
        Settle(game, Red, East, FurtherEast);
        Learn(game, Red, Advance.Writing, Advance.Myths);
        Learn(game, Blue, Advance.Myths);
        Build(game, East, Red, CityElement.Academy);
        // as if Blue's culture had taken the temple over
        Build(game, East, Blue, CityElement.Temple);
        Assert.True(game.SetMood(East, Mood.Angry));
        Put(game, BlueCity, Blue, UnitType.Infantry);

        Assert.True(game.Move(BlueCity, East, Group((UnitType.Infantry, 1))));

        Assert.Equal(1, game.Amount(Blue, Resource.Gold));
        Assert.Equal(Blue, game[East].CityElements[CityElement.Temple]);
        Assert.True(game.SkipAftermath());
        Assert.Null(game.Aftermath);
    }

    [Fact]
    public void A_fortress_fights_without_an_army_for_one_round()
    {
        var game = Table();
        Settle(game, Red, East);
        Learn(game, Red, Advance.Tactics);
        Build(game, East, Red, CityElement.Fortress);
        Put(game, BlueCity, Blue, UnitType.Infantry);
        Assert.True(game.Move(BlueCity, East, Group((UnitType.Infantry, 1))));
        Assert.Equal((1, 1), (game.DiceCount(true), game.DiceCount(false)));

        // Blue scores a hit, which the fortress cancels, and misses the fortress's own
        Assert.True(game.ThrowDice(new Dice(Infantry6, Leader1)));

        // the attacker lived through the round, so the city is taken
        Assert.Null(game.Battle);
        Assert.Equal(Blue, game[East].CityElements[CityElement.Settlement]);
    }

    [Fact]
    public void A_fortress_without_an_army_wins_when_the_attacker_falls_in_the_first_round()
    {
        var game = Table();
        Settle(game, Red, East);
        Learn(game, Red, Advance.Tactics);
        Build(game, East, Red, CityElement.Fortress);
        Put(game, BlueCity, Blue, UnitType.Infantry);
        Assert.True(game.Move(BlueCity, East, Group((UnitType.Infantry, 1))));

        Assert.True(game.ThrowDice(new Dice(Leader1, Infantry6)));

        Assert.Null(game.Battle);
        Assert.Equal(0, Count(game, East, Blue, UnitType.Infantry));
        Assert.Equal(Red, game[East].CityElements[CityElement.Settlement]);
        Assert.Contains(game.Log, e => e.Text == "Czerwony wygrywa bitwę");
    }

    [Fact]
    public void Siege_craft_is_paid_for_at_the_first_throw()
    {
        var game = Table();
        Settle(game, Red, East);
        Learn(game, Red, Advance.Tactics);
        Build(game, East, Red, CityElement.Fortress);
        Learn(game, Blue, Advance.SiegeCraft);
        Put(game, BlueCity, Blue, UnitType.Infantry);
        Assert.True(game.ChangeAmount(Blue, Resource.Wood, 2));
        Assert.True(game.Move(BlueCity, East, Group((UnitType.Infantry, 1))));

        // no ore, so the cancelling of the hit cannot be taken away
        Assert.False(game.UseSiegeCraft(noDie: true, noCancel: true));
        Assert.True(game.UseSiegeCraft(noDie: true, noCancel: false));
        Assert.Equal(0, game.DiceCount(false));
        Assert.True(game.ThrowDice(new Dice(Infantry6)));

        Assert.Equal(0, game.Amount(Blue, Resource.Wood));
        Assert.Equal(Blue, game[East].CityElements[CityElement.Settlement]);
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 1)]
    public void Steel_weapons_add_more_against_an_enemy_without_them(bool enemyHasThem, int bonus)
    {
        var game = Table();
        Learn(game, Blue, Advance.SteelWeapons);
        if (enemyHasThem)
        {
            Learn(game, Red, Advance.Tactics, Advance.SteelWeapons);
        }

        Put(game, BlueCity, Blue, UnitType.Infantry, 2);
        Put(game, East, Red, UnitType.Infantry, 2);
        Assert.True(game.ChangeAmount(Blue, Resource.Ore, 1));
        Assert.True(game.Move(BlueCity, East, Group((UnitType.Infantry, 2))));
        Assert.True(game.UseSteelWeapons(true, true));
        if (enemyHasThem)
        {
            // the defender answers: the attacker's mind is made up
            Assert.True(game.ChangeAmount(Red, Resource.Ore, 1));
            Assert.True(game.UseSteelWeapons(false, true));
            Assert.False(game.UseSteelWeapons(true, false));
            Assert.True(game.UseSteelWeapons(false, false));
        }

        // a defender with steel weapons of their own has to say they are done
        game.SayReady();
        Assert.True(game.ThrowDice(new Dice(Leader1)));

        Assert.Equal(2 + bonus, game.Battle!.Attacker.Last!.Value);
        Assert.Equal(0, game.Amount(Blue, Resource.Ore));
    }

    [Fact]
    public void What_a_card_adds_counts_and_so_does_fanaticism()
    {
        var game = Table();
        Settle(game, Red, East);
        Learn(game, Red, Advance.Myths, Advance.Tactics);
        Build(game, East, Red, CityElement.Temple);
        Fanatics(game);
        Put(game, East, Red, UnitType.Infantry, 2);
        Put(game, BlueCity, Blue, UnitType.Infantry, 2);
        Assert.True(game.Move(BlueCity, East, Group((UnitType.Infantry, 2))));
        (game.Battle!.Defender.CardValue, game.Battle.Defender.CardCancels) = (3, 1);

        Assert.True(game.ThrowDice(new Dice(Leader1)));

        Assert.Equal((4, 5, 1), (game.Battle!.Attacker.Last!.Value, game.Battle.Defender.Last!.Value,
            game.Battle.Defender.Last.Cancels));
        Assert.True(game.FightOn());
        Assert.Equal((0, 0), (game.Battle!.Defender.CardValue, game.Battle.Defender.CardCancels));
    }

    [Fact]
    public void A_fanatic_who_loses_in_a_temple_city_gets_an_infantry()
    {
        var game = Table();
        Settle(game, Red, East);
        Learn(game, Red, Advance.Myths);
        Build(game, East, Red, CityElement.Temple);
        Fanatics(game);
        Put(game, East, Red, UnitType.Infantry);
        Put(game, BlueCity, Blue, UnitType.Infantry);
        Assert.True(game.Move(BlueCity, East, Group((UnitType.Infantry, 1))));

        // Blue's die with the two of fanaticism stays short of a hit, Red's makes one
        Assert.True(game.ThrowDice(new Dice(Leader1, Infantry6)));

        var open = Assert.IsType<Aftermath>(game.Aftermath);
        Assert.Equal((AftermathKind.Fanatic, Blue), (open.Kind, open.Player));
        Assert.True(game.SettleAftermath(BlueCity));
        Assert.Equal(1, Count(game, BlueCity, Blue, UnitType.Infantry));
    }

    [Fact]
    public void The_great_wall_holds_back_an_attack_on_a_happy_city()
    {
        var game = Table();
        Settle(game, Red, East);
        Learn(game, Red, Advance.Engineering, Advance.Myths, Advance.Tactics, Advance.SiegeCraft);
        Assert.True(game.SetMood(East, Mood.Happy));
        Assert.True(game.ToggleWonder(East, Wonder.Wall, Red));
        Put(game, East, Red, UnitType.Infantry, 2);
        Put(game, BlueCity, Blue, UnitType.Infantry, 2);
        Assert.True(game.Move(BlueCity, East, Group((UnitType.Infantry, 2))));

        Assert.True(game.ThrowDice(new Dice(Infantry6, Infantry6, Leader1)));

        // 6 + 6 and two icons, less two
        Assert.Contains(game.Log, e => e.Text.Contains("Niebieski 12 CV"));
    }

    [Fact]
    public void The_great_arena_sells_one_more_point_that_makes_a_hit()
    {
        var game = Table();
        Settle(game, Blue, FurtherEast);
        Learn(game, Blue, Advance.Engineering, Advance.Arts, Advance.Sports);
        Assert.True(game.SetMood(BlueCity, Mood.Happy));
        Assert.True(game.ToggleWonder(BlueCity, Wonder.Arena, Blue));
        Put(game, East, Red, UnitType.Infantry, 2);
        Put(game, BlueCity, Blue, UnitType.Infantry, 2);
        Assert.True(game.Move(BlueCity, East, Group((UnitType.Infantry, 2))));
        var culture = game.Amount(Blue, Resource.CultureToken);

        // 6 + 2 and an infantry icon come to nine: one short of the second hit
        Assert.True(game.ThrowDice(new Dice(Infantry6, Cavalry2, Leader1)));
        Assert.Equal(BattleStage.Boost, game.Battle!.Stage);
        Assert.Equal(9, game.Battle.Attacker.Last!.Value);

        Assert.True(game.BoostThrow(true, Resource.CultureToken));

        Assert.Null(game.Battle);
        Assert.Equal(culture - 1, game.Amount(Blue, Resource.CultureToken));
        Assert.Equal(0, Count(game, East, Red, UnitType.Infantry));
    }

    [Fact]
    public void An_obelisk_stays_with_who_raised_it_when_the_city_is_taken()
    {
        var game = Table();
        Settle(game, Red, East);
        Learn(game, Red, Advance.Arts, Advance.Myths);
        Build(game, East, Red, CityElement.Obelisk);
        Put(game, BlueCity, Blue, UnitType.Infantry);

        Assert.True(game.Move(BlueCity, East, Group((UnitType.Infantry, 1))));

        Assert.Equal(Blue, game[East].CityElements[CityElement.Settlement]);
        Assert.Equal(Red, game[East].CityElements[CityElement.Obelisk]);
    }

    [Fact]
    public void A_killed_leader_is_worth_two_points()
    {
        var game = Table();
        Put(game, East, Red, UnitType.Leader);
        Put(game, BlueCity, Blue, UnitType.Infantry, 3);
        var points = game.Points(Blue);
        Assert.True(game.Move(BlueCity, East, Group((UnitType.Infantry, 3))));

        // Red's leader throws its die again
        Assert.True(game.ThrowDice(new Dice(Infantry6, Infantry6, Infantry6, Leader1, Cavalry2)));

        Assert.Equal(points + 2, game.Points(Blue));
    }

    [Fact]
    public void Barbarians_beaten_pay_one_gold_and_their_village_one_more()
    {
        var game = Table();
        Settle(game, Grey, East);
        Put(game, East, Grey, UnitType.Infantry);
        Put(game, BlueCity, Blue, UnitType.Infantry, 3);
        Assert.True(game.Move(BlueCity, East, Group((UnitType.Infantry, 3))));

        Assert.True(game.ThrowDice(new Dice(Infantry6, Infantry6, Infantry6, Leader1)));

        Assert.Equal(Blue, game[East].CityElements[CityElement.Settlement]);
        Assert.Equal(2, game.Amount(Blue, Resource.Gold));
        // nobody to ask about a settler
        Assert.Null(game.Aftermath);
    }

    [Fact]
    public void Who_went_into_a_forest_does_not_attack_in_the_same_turn()
    {
        var game = Table();
        Put(game, BlueCity, Blue, UnitType.Infantry, 2);
        // next to the forest
        var beyond = new HexCoord(0, 0);
        Put(game, beyond, Red, UnitType.Infantry);
        Assert.True(game.Move(BlueCity, Forest, Group((UnitType.Infantry, 1))));
        Assert.True(game.EndMove());

        Assert.Equal(TurnRefusal.Wooded, game.CheckMove(Forest, beyond, Group((UnitType.Infantry, 1))));
        // moving on where nobody is stays open, and carries the forest along
        Assert.True(game.Move(Forest, BlueCity, Group((UnitType.Infantry, 1))));
        Assert.True(game.EndMove());
        Assert.Equal(1, game.ReadyToAttack(BlueCity, East, UnitType.Infantry));
        Assert.True(game.EndTurn());
        Assert.True(game.EndTurn());
        Assert.Equal(2, game.ReadyToAttack(BlueCity, East, UnitType.Infantry));
    }

    [Fact]
    public void A_drag_on_to_an_enemy_takes_the_army_and_leaves_the_settlers()
    {
        var game = Table();
        Put(game, BlueCity, Blue, UnitType.Infantry, 2);
        Put(game, BlueCity, Blue, UnitType.Settler);
        Put(game, East, Red, UnitType.Infantry);
        var flow = new ActionFlow(game);

        Assert.True(flow.Drag(BlueCity, East));

        Assert.Equal(1, Count(game, BlueCity, Blue, UnitType.Settler));
        Assert.Equal(2, Count(game, East, Blue, UnitType.Infantry));
        // the board points at the battle, and nothing else can be taken up
        Assert.Contains(flow.Marks(), m => m.Field == East && m.Kind == MarkKind.Battle);
        Assert.False(flow.IsOpen(TurnAction.Advance));
    }

    [Fact]
    public void Ships_recruited_on_to_enemy_ships_fight_and_cannot_draw_back()
    {
        var game = Table();
        Settle(game, Blue, FurtherEast);
        Learn(game, Blue, Advance.Fishing);
        Build(game, BlueCity, Blue, CityElement.Port);
        var harbour = game.PortSea(BlueCity)!.Value;
        Put(game, harbour, Red, UnitType.Ship);
        Assert.True(game.ChangeAmount(Blue, Resource.Wood, 4));

        var order = new RecruitOrder(Group((UnitType.Ship, 2)));
        Assert.True(game.Recruit(BlueCity, order, new Dictionary<Resource, int> { [Resource.Wood] = 4 }));

        var battle = Assert.IsType<Battle>(game.Battle);
        Assert.True(battle.Naval);
        Assert.Null(battle.From);
        Assert.True(game.ThrowDice(new Dice(Leader1)));
        Assert.False(game.CanWithdraw);
        Assert.True(game.FightOn());
    }

    [Fact]
    public void Cargo_without_room_is_dropped_as_its_owner_chooses()
    {
        var game = Table();
        Put(game, Sea, Blue, UnitType.Ship, 2);
        Put(game, Sea, Blue, UnitType.Infantry, 2);
        Put(game, Sea, Blue, UnitType.Settler, 1);
        Put(game, OpenSea, Red, UnitType.Ship, 1);
        Assert.True(game.Move(Sea, OpenSea,
            Group((UnitType.Ship, 2), (UnitType.Infantry, 2), (UnitType.Settler, 1))));
        Assert.True(game.Battle!.Naval);
        Assert.Equal((2, 1), (game.DiceCount(true), game.DiceCount(false)));

        // Red's die and Blue's two: a hit each way
        Assert.True(game.ThrowDice(new Dice(Infantry3, Infantry3, Infantry6)));

        var open = Assert.IsType<Aftermath>(game.Aftermath);
        Assert.Equal((AftermathKind.Cargo, Blue, 1), (open.Kind, open.Player, open.Count));
        // a click on the unit on the map drops it, as the button in the panel does
        var flow = new ActionFlow(game);
        Assert.True(flow.Click(OpenSea, FieldPiece.Settler, new PieceHit(Blue, UnitType.Settler, 0)));
        Assert.Null(game.Aftermath);
        Assert.Equal(2, Count(game, OpenSea, Blue, UnitType.Infantry));
        Assert.Equal(0, game.Movable(OpenSea, UnitType.Ship));
    }

    [Fact]
    public void Sunken_pirates_give_gold_and_a_token()
    {
        var game = Table();
        Put(game, Sea, Blue, UnitType.Ship, 3);
        Put(game, OpenSea, Grey, UnitType.Ship, 1);
        Assert.True(game.Move(Sea, OpenSea, Group((UnitType.Ship, 3))));
        var culture = game.Amount(Blue, Resource.CultureToken);

        Assert.True(game.ThrowDice(new Dice(Infantry6, Infantry6, Infantry6, Leader1)));

        Assert.Equal(1, game.Amount(Blue, Resource.Gold));
        Assert.Equal(AftermathKind.Pirate, game.Aftermath!.Kind);
        Assert.False(game.SkipAftermath());
        Assert.True(game.TakePirateToken(Resource.CultureToken));
        Assert.Equal(culture + 1, game.Amount(Blue, Resource.CultureToken));
        Assert.Null(game.Aftermath);
    }

    [Fact]
    public void A_battle_is_saved_and_taken_up_again()
    {
        var game = Skirmish(2, 2);
        // one hit by Blue, none by Red
        Assert.True(game.ThrowDice(new Dice(Infantry3, Infantry3, Leader1)));

        var loaded = GameSave.TryDeserialize(GameSave.Serialize(game));

        Assert.NotNull(loaded);
        Assert.Equal(game.Battle!.Stage, loaded.Battle?.Stage);
        Assert.Equal(game.Battle.Attacker.Last!.Value, loaded.Battle!.Attacker.Last!.Value);
        Assert.Equal(game.Battle.Attacker.Last.Dice, loaded.Battle.Attacker.Last.Dice);
    }

    [Fact]
    public void A_battle_waiting_for_the_fallen_is_kept_though_one_side_is_gone()
    {
        var game = Table();
        Put(game, BlueCity, Blue, UnitType.Infantry, 2);
        Put(game, BlueCity, Blue, UnitType.Cavalry);
        Put(game, East, Red, UnitType.Infantry);
        Assert.True(game.Move(BlueCity, East, Group((UnitType.Infantry, 2), (UnitType.Cavalry, 1))));
        // both make a hit: Red's only unit falls by itself, Blue has a choice
        Assert.True(game.ThrowDice(new Dice(Infantry3, Infantry3, Infantry3, Infantry6)));
        Assert.Equal(BattleStage.Casualties, game.Battle!.Stage);

        var loaded = GameSave.TryDeserialize(GameSave.Serialize(game))!;

        Assert.Equal(BattleStage.Casualties, loaded.Battle?.Stage);
        Assert.True(loaded.Lose(true, UnitType.Cavalry));
        Assert.Null(loaded.Battle);
    }

    [Fact]
    public void Taking_the_enemy_away_by_hand_ends_the_battle()
    {
        var game = Skirmish(2, 1);

        Assert.True(game.RemoveUnit(East, Red, UnitType.Infantry));

        Assert.Null(game.Battle);
        Assert.True(game.EndTurn());
    }
}
