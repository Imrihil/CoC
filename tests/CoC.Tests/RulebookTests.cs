using CoC.Game;

namespace CoC.Tests;

/// <summary>Points of the rulebook that a reading of the code against it found it had not kept.</summary>
public class RulebookTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;
    private const PlayerColor Grey = PlayerColor.Barbarians;

    private static readonly HexCoord BlueCity = new(1, 2);
    private static readonly HexCoord East = new(2, 2);
    private static readonly HexCoord RedCity = new(7, 2);
    private static readonly HexCoord Shore = new(0, 2);
    private static readonly HexCoord OpenSea = new(0, 3);

    // blue's city with water west of it, and whatever other sea is asked for
    private static GameState Table(Civilization? civilization = null, params HexCoord[] seas)
    {
        HexCoord[] water = seas.Length > 0 ? seas : [Shore, OpenSea];
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, water.Contains(hex.Coord) ? Terrain.Water : Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        if (civilization is { } chosen)
        {
            Assert.True(game.SetCivilization(Blue, chosen));
        }

        Assert.True(AcceptWithInfantry(game));
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        return game;
    }

    private static int Units(GameState game, HexCoord field, UnitType type, PlayerColor color = Blue) =>
        game[field].Units.GetValueOrDefault((color, type));

    private static Dictionary<UnitType, int> Group(params (UnitType Type, int Count)[] units) =>
        units.ToDictionary(u => u.Type, u => u.Count);

    // barbarians beside blue's city, with nobody in it, march in
    private static void Overrun(GameState game)
    {
        Assert.True(game.RemoveUnit(BlueCity, Blue, UnitType.Settler));
        Assert.True(game.RemoveUnit(BlueCity, Blue, UnitType.Infantry));
        game.Turn.EventDue = Blue;
        Put(game, East, Grey, UnitType.Infantry);
        game.Turn.EventDue = Blue;
        Assert.True(game.BarbariansMove());
        Assert.True(game.March(East, BlueCity));
    }

    [Fact]
    public void Who_climbs_a_mountain_holds_back_nobody_already_there()
    {
        var game = Table();
        Learn(game, Advance.Tactics);
        game[East].Terrain = Terrain.Mountains;
        Put(game, East, Blue, UnitType.Infantry);

        Assert.True(game.Move(BlueCity, East, Group((UnitType.Infantry, 1))));

        Assert.Equal(1, game.Movable(East, UnitType.Infantry));
    }

    [Fact]
    public void Who_was_attacked_in_their_own_turn_does_not_move_again()
    {
        var game = Table();
        Put(game, BlueCity, Blue, UnitType.Infantry, 3);
        Put(game, East, Grey, UnitType.Infantry);
        game.Turn.EventDue = Blue;

        Assert.True(game.BarbariansMove());
        Assert.True(game.March(East, BlueCity));
        Assert.True(game.ThrowDice(new FirstAttackerDieIsOne()));

        Assert.Null(game.Battle);
        Assert.Equal(4, Units(game, BlueCity, UnitType.Infantry));
        Assert.Equal(0, game.Movable(BlueCity, UnitType.Infantry));
    }

    [Fact]
    public void The_first_unit_had_for_mood_can_be_put_on_the_order()
    {
        var game = Table();
        Learn(game, Advance.Sanitation);
        Set(game, Blue, Resource.Food, 0);
        Set(game, Blue, Resource.Gold, 0);
        Set(game, Blue, Resource.MoodToken, 1);
        var flow = new ActionFlow(game) { SettlerForMood = true };

        var one = flow.OrderWithOneMore(UnitType.Settler);

        Assert.True(one.SettlerForMood);
        Assert.Equal(TurnRefusal.None, game.CheckRecruit(BlueCity, one));
    }

    [Fact]
    public void How_a_settler_is_paid_for_is_said_once_it_is_on_the_order()
    {
        var game = Table();
        Learn(game, Advance.Sanitation);
        Set(game, Blue, Resource.Food, 2);
        Set(game, Blue, Resource.MoodToken, 1);
        var flow = new ActionFlow(game);
        flow.Choose(TurnAction.ActivateCity);
        flow.Click(BlueCity);
        flow.Count(UnitType.Settler, 1);

        Assert.False(flow.Order().SettlerForMood);
        Assert.True(flow.CanPayWith(UnitType.Settler, mood: true));

        flow.PayWith(UnitType.Settler, mood: true);

        Assert.True(flow.Order().SettlerForMood);
    }

    [Fact]
    public void With_only_mood_to_pay_with_a_settler_goes_on_the_order_for_mood()
    {
        var game = Table();
        Learn(game, Advance.Sanitation);
        Set(game, Blue, Resource.Food, 0);
        Set(game, Blue, Resource.Gold, 0);
        Set(game, Blue, Resource.MoodToken, 1);
        var flow = new ActionFlow(game);
        flow.Choose(TurnAction.ActivateCity);
        flow.Click(BlueCity);
        flow.Count(UnitType.Settler, 1);

        Assert.True(flow.Order().SettlerForMood);
        Assert.False(flow.CanPayWith(UnitType.Settler, mood: false));
        Assert.Equal(TurnRefusal.None, game.CheckRecruit(BlueCity, flow.Order()));
    }

    // the first die of the attacker shows a one, every die after it a six
    private sealed class FirstAttackerDieIsOne : Random
    {
        private int _next;

        public override int Next(int minValue, int maxValue) => _next++ == 0 ? 0 : 10;
    }

    // every die shows its first face, which hits nobody
    private sealed class LowThrows : Random
    {
        public override int Next(int minValue, int maxValue) => 0;
    }

    [Fact]
    public void Who_boards_a_ship_sails_with_it_in_the_same_action_but_does_not_land()
    {
        var game = Table();
        Learn(game, Advance.Tactics);
        Put(game, Shore, Blue, UnitType.Ship);
        Assert.True(game.Move(BlueCity, Shore, Group((UnitType.Infantry, 1))));

        Assert.Equal(TurnRefusal.NoUnits, game.CheckMove(Shore, BlueCity, Group((UnitType.Infantry, 1))));
        Assert.Equal(1, new ActionFlow(game).MovableAt(Shore)[UnitType.Infantry]);
        Assert.True(game.Move(Shore, OpenSea, Group((UnitType.Ship, 1), (UnitType.Infantry, 1))));

        Assert.Equal(1, Units(game, OpenSea, UnitType.Infantry));
        // there it has moved, and it leaves nothing behind that would hold back others
        Assert.Equal(0, game.Movable(OpenSea, UnitType.Infantry));
        Assert.DoesNotContain(game.Turn.Moved, u => u.Field == Shore);
        Assert.Equal(1, game.ActionsTaken);
    }

    [Fact]
    public void Who_was_already_aboard_lands_in_the_action_its_ship_sails_in()
    {
        var game = Table();
        Learn(game, Advance.Tactics);
        Put(game, Shore, Blue, UnitType.Ship);
        Put(game, Shore, Blue, UnitType.Infantry);
        Assert.Contains(BlueCity, OpenSea.Neighbours());
        Assert.True(game.Move(Shore, OpenSea, Group((UnitType.Ship, 1), (UnitType.Infantry, 1))));
        Assert.True(game.Move(OpenSea, BlueCity, Group((UnitType.Infantry, 1))));

        // beside the one the city started with
        Assert.Equal((2, 0), (Units(game, BlueCity, UnitType.Infantry), Units(game, OpenSea, UnitType.Infantry)));
        Assert.Equal(1, game.ActionsTaken);
    }

    [Fact]
    public void A_withdrawal_back_aboard_does_not_hold_the_ship()
    {
        var game = Table();
        Learn(game, Advance.Tactics);
        var beach = Shore.Neighbours().First(n => game.Contains(n) && game[n].IsLand && n != BlueCity);
        Put(game, Shore, Blue, UnitType.Ship);
        Put(game, Shore, Blue, UnitType.Infantry);
        Put(game, beach, Red, UnitType.Infantry, 2);
        Assert.True(game.Move(Shore, beach, Group((UnitType.Infantry, 1))));
        Assert.True(game.ThrowDice(new LowThrows()));
        Assert.True(game.Withdraw());
        Assert.Null(game.Battle);

        // the troops are spent, the ship is not: it takes them along, and spent they stay
        Assert.True(game.Move(Shore, OpenSea, Group((UnitType.Ship, 1), (UnitType.Infantry, 1))));

        Assert.Equal(1, Units(game, OpenSea, UnitType.Infantry));
        Assert.Equal(0, game.Movable(OpenSea, UnitType.Infantry));
    }

    [Fact]
    public void A_drag_ashore_lands_those_who_were_aboard_and_leaves_who_has_just_boarded()
    {
        var game = Table();
        Learn(game, Advance.Tactics);
        Put(game, Shore, Blue, UnitType.Ship);
        Put(game, Shore, Blue, UnitType.Infantry);
        Assert.True(game.Move(BlueCity, Shore, Group((UnitType.Infantry, 1))));

        Assert.True(new ActionFlow(game).Drag(Shore, BlueCity));

        Assert.Equal((1, 1), (Units(game, BlueCity, UnitType.Infantry), Units(game, Shore, UnitType.Infantry)));
    }

    [Fact]
    public void A_ship_does_not_go_round_the_map_from_a_field_where_an_enemy_stops_it()
    {
        // a bay whose only field at the edge lies north of it, and another sea further along the edge
        var (bay, mouth, beyond) = (new HexCoord(1, 1), new HexCoord(1, 0), new HexCoord(6, 0));
        var game = Table(null, bay, mouth, beyond);
        Learn(game, Advance.Fishing, Advance.Navigation);
        Put(game, bay, Blue, UnitType.Ship);
        Assert.Equal(TurnRefusal.None, game.CheckMove(bay, beyond, Group((UnitType.Ship, 1))));

        Put(game, mouth, Grey, UnitType.Ship);

        Assert.Equal(TurnRefusal.TooFar, game.CheckMove(bay, beyond, Group((UnitType.Ship, 1))));
    }

    [Fact]
    public void A_wonder_barbarians_take_is_set_aside_and_half_its_worth_stays_with_its_builder()
    {
        var game = Table();
        // arts open the group the arena's own advance belongs to
        Learn(game, Advances.WonderBuilding, Advance.Arts, Wonder.Arena.Requirement());
        // a second settlement lets the first city grow by the wonder
        Assert.True(game.ToggleCityElement(new HexCoord(5, 4), CityElement.Settlement, Blue));
        Assert.True(game.SetMood(BlueCity, Mood.Happy));
        Assert.True(game.ToggleWonder(BlueCity, Wonder.Arena, Blue));

        Overrun(game);

        Assert.Equal(new PlacedWonder(Wonder.Arena, Grey, Blue), Assert.Single(game[BlueCity].Wonders));
        Assert.Equal([(Wonder.Arena, GameState.WonderValue / 2)], game.WonderWorths(Blue));
    }

    [Fact]
    public void With_every_figure_on_the_map_one_is_brought_to_the_recruiting_city()
    {
        var game = Table();
        var supply = Box.Count(Blue, UnitType.Settler);
        // one stands in the city already, the others out on their own
        var away = Enumerable.Range(3, supply - 1).Select(column => new HexCoord(column, 4)).ToList();
        foreach (var field in away)
        {
            Put(game, field, Blue, UnitType.Settler);
        }

        Set(game, Resource.Food, 2);
        var food = new Dictionary<Resource, int> { [Resource.Food] = 2 };
        var order = new RecruitOrder(Group((UnitType.Settler, 1)));
        Assert.Equal(TurnRefusal.PickPiece, game.CheckRecruit(BlueCity, order));
        Assert.Equal(away, game.Spares(BlueCity, UnitType.Settler).Select(spare => spare.Field).Order(ByColumn));

        Assert.True(game.Recruit(BlueCity, order with { Brought = [(UnitType.Settler, away[0])] }, food));

        Assert.Equal(2, Units(game, BlueCity, UnitType.Settler));
        Assert.Equal(0, Units(game, away[0], UnitType.Settler));
    }

    private static readonly Comparer<HexCoord> ByColumn = Comparer<HexCoord>.Create((a, b) => a.Column - b.Column);

    [Fact]
    public void With_the_arena_culture_does_for_the_mood_the_ballcourts_ask()
    {
        var game = Table(Civilization.Maya);
        Learn(game, Advances.WonderBuilding, Advance.Arts, Wonder.Arena.Requirement());
        Assert.True(game.ToggleCityElement(new HexCoord(5, 4), CityElement.Settlement, Blue));
        Assert.True(game.ToggleWonder(BlueCity, Wonder.Arena, Blue));
        Set(game, Resource.Food, 0);
        Set(game, Resource.MoodToken, 0);
        Set(game, Resource.CultureToken, 1);
        Harvest[] picks = [new(BlueCity, Resource.Food), new(East, Resource.Food)];

        Assert.True(game.Collect(BlueCity, picks, how: new Activation(Enlarged: true)));

        Assert.Equal((2, 0), (game.Amount(Blue, Resource.Food), game.Amount(Blue, Resource.CultureToken)));
    }

    [Fact]
    public void Embalming_answers_a_battle_in_which_nothing_was_thrown()
    {
        var game = Table(Civilization.Egypt);
        Learn(game, Advance.Myths, Advance.Rituals);
        Set(game, Resource.CultureToken, 0);

        Overrun(game);

        Assert.Equal(1, game.Amount(Blue, Resource.CultureToken));
    }

    private static GameState Allied()
    {
        var game = Table(Civilization.Carthage);
        Learn(game, Advance.Fishing, Advance.Navigation);
        Put(game, Shore, Blue, UnitType.Ship);
        Put(game, OpenSea, Grey, UnitType.Ship);
        return game;
    }

    private static void Choose(GameState game, string option) =>
        Assert.True(game.DoChore(game.ChoreOptions().ToList().IndexOf(option)));

    [Fact]
    public void Sailing_to_the_pirates_the_ally_stays_with_them_or_turns_on_them()
    {
        var game = Allied();
        Assert.True(game.Move(Shore, OpenSea, Group((UnitType.Ship, 1))));
        Assert.Equal(["Dziel pole z Piratami", "Zaatakuj Piratów"], game.ChoreOptions());

        Choose(game, "Zaatakuj Piratów");

        Assert.Equal(Grey, game.Battle!.Defender.Color);
        Assert.Equal(1, game.Fighters(true)[UnitType.Ship]);
        Assert.Equal(1, game.Fighters(false)[UnitType.Ship]);
    }

    [Fact]
    public void Pirates_sail_with_their_ally_and_can_be_turned_on_from_the_same_field()
    {
        var game = Allied();
        Assert.True(game.Move(Shore, OpenSea, Group((UnitType.Ship, 1))));
        Choose(game, "Dziel pole z Piratami");
        Assert.Equal(1, game.MovablePirates(OpenSea));
        // nobody of the ally's going with them, they stay
        Assert.Equal(TurnRefusal.NoUnits, game.CheckMove(OpenSea, Shore, Group(), pirates: 1));

        Assert.True(game.EndMove());
        Assert.True(game.Move(OpenSea, Shore, Group((UnitType.Ship, 1)), pirates: 1));

        Assert.Equal((1, 1), (Units(game, Shore, UnitType.Ship), Units(game, Shore, UnitType.Ship, Grey)));
        Assert.Equal(0, game.MovablePirates(Shore));
        Assert.True(game.EndMove());
        Assert.True(game.BoardPirates(Shore));
        Assert.Equal(Grey, game.Battle!.Defender.Color);
    }

    // the three dice of the attacker show sixes, every die after them a one
    private sealed class AttackerIsLucky : Random
    {
        private int _next;

        public override int Next(int minValue, int maxValue) => _next++ < 3 ? 10 : 0;
    }

    [Fact]
    public void Sinking_the_pirates_that_sail_for_their_ally_pays_nothing()
    {
        var game = Table(Civilization.Carthage);
        Learn(game, Advance.Fishing, Advance.Navigation);
        Put(game, Shore, Grey, UnitType.Ship);
        Put(game, Shore, Blue, UnitType.Ship);
        Put(game, OpenSea, Red, UnitType.Ship, 3);
        Learn(game, Red, Advance.Tactics);
        Assert.True(game.EndTurn());
        Assert.True(game.Move(OpenSea, Shore, Group((UnitType.Ship, 3))));

        Assert.True(game.ThrowDice(new AttackerIsLucky()));

        Assert.Null(game.Battle);
        Assert.Equal(0, Units(game, Shore, UnitType.Ship, Grey));
        Assert.Equal(0, game.Amount(Red, Resource.Gold));
        Assert.Null(game.Aftermath);
    }
}
