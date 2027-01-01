using CoC.Game;

namespace CoC.Tests;

public class RaidTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;
    private const PlayerColor Grey = PlayerColor.Barbarians;

    private static readonly HexCoord BlueCity = new(1, 2);
    private static readonly HexCoord RedCity = new(7, 2);
    private static readonly HexCoord East = new(2, 2);
    private static readonly HexCoord FurtherEast = new(3, 2);
    private static readonly HexCoord Sea = new(0, 3);
    private static readonly HexCoord OpenSea = new(0, 4);

    // the first die of the attacker shows a one, every die after it a six
    private sealed class AttackerIsUnlucky : Random
    {
        private int _next;

        public override int Next(int minValue, int maxValue) => _next++ == 0 ? 0 : 10;
    }

    // Blue has drawn an event card
    private static GameState Table()
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        game.Paint(Sea, Terrain.Water);
        game.Paint(OpenSea, Terrain.Water);
        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        Assert.True(AcceptWithInfantry(game));
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        Assert.True(game.RemoveUnit(BlueCity, Blue, UnitType.Settler));
        Assert.True(game.RemoveUnit(BlueCity, Blue, UnitType.Infantry));
        game.Turn.EventDue = Blue;
        return game;
    }

    private static void Put(GameState game, HexCoord field, PlayerColor color, UnitType type, int count = 1)
    {
        for (var i = 0; i < count; i++)
        {
            Assert.True(game.AddUnit(field, color, type), $"{color} {type} was refused at {field}");
        }

        game.Turn.EventDue = Blue;
    }

    private static int At(GameState game, HexCoord field, PlayerColor color, UnitType type) =>
        game[field].Units.GetValueOrDefault((color, type));

    [Fact]
    public void Tribal_allies_keep_a_marching_army_at_home_for_a_food()
    {
        var game = Table();
        Assert.True(game.SetCivilization(Red, Civilization.Celts));
        Assert.True(game.ToggleAdvance(Red, Advance.Tactics));
        Assert.True(game.ToggleAdvance(Red, Advance.Draft));
        var food = game.Amount(Red, Resource.Food);
        Assert.True(food > 0);
        Put(game, FurtherEast, Grey, UnitType.Infantry);

        Assert.True(game.BarbariansMove());
        var army = Assert.Single(game.HoldableArmies());
        Assert.True(game.HoldArmy(army));

        Assert.Equal(food - 1, game.Amount(Red, Resource.Food));
        Assert.Empty(game.MarchingArmies());
    }

    [Fact]
    public void Without_an_event_card_there_is_no_raid()
    {
        var game = Table();
        game.Turn.EventDue = null;

        Assert.False(game.CanStartRaid);
        Assert.False(game.BarbariansArrive());
        Assert.False(game.BarbariansMove());
        Assert.False(game.PiratesArrive());
    }

    [Fact]
    public void Barbarians_settle_two_fields_from_the_city_and_get_one_more_unit()
    {
        var game = Table();

        Assert.True(game.BarbariansArrive());

        Assert.True(game.IsBusy);
        Assert.False(game.CanEndTurn);
        Assert.Contains(FurtherEast, game.BarbarianSites());
        Assert.DoesNotContain(East, game.BarbarianSites());
        Assert.DoesNotContain(RedCity, game.BarbarianSites());
        Assert.False(game.BarbariansSettle(East));

        Assert.True(game.BarbariansSettle(FurtherEast));

        Assert.Equal(Grey, game[FurtherEast].CityElements[CityElement.Settlement]);
        Assert.Equal(1, At(game, FurtherEast, Grey, UnitType.Infantry));
        Assert.Equal(RaidStep.Reinforce, game.Raid?.Step);
        Assert.Equal(
            [UnitType.Infantry, UnitType.Cavalry, UnitType.Elephant], game.BarbarianRecruits(FurtherEast));

        Assert.True(game.Reinforce(FurtherEast, UnitType.Elephant));

        Assert.Equal(1, At(game, FurtherEast, Grey, UnitType.Elephant));
        Assert.Null(game.Raid);
        Assert.False(game.IsBusy);
        // the card still has to be put away
        Assert.False(game.CanEndTurn);
        Assert.True(game.DismissEvent());
        Assert.True(game.CanEndTurn);
    }

    [Fact]
    public void With_one_field_to_take_the_settlement_stands_there_at_once()
    {
        var probe = Table();
        Assert.True(probe.BarbariansArrive());

        // armies of Red's stand on every field but one
        var game = Table();
        foreach (var site in probe.BarbarianSites().Where(site => site != FurtherEast))
        {
            Put(game, site, Red, UnitType.Infantry);
        }

        Assert.True(game.BarbariansArrive());

        Assert.Equal(Grey, game[FurtherEast].CityElements[CityElement.Settlement]);
        Assert.Equal(1, At(game, FurtherEast, Grey, UnitType.Infantry));
        // nothing was asked about the field; the unit its city gets is still to be chosen
        Assert.Equal(RaidStep.Reinforce, game.Raid?.Step);
    }

    [Fact]
    public void A_step_of_a_raid_can_be_taken_back()
    {
        var game = Table();
        Assert.True(game.BarbariansArrive());
        Assert.True(game.BarbariansSettle(FurtherEast));

        Assert.True(game.Undo());

        Assert.False(game[FurtherEast].HasSettlement);
        Assert.Equal(RaidStep.Settle, game.Raid?.Step);
    }

    [Fact]
    public void An_army_marches_one_field_nearer()
    {
        var game = Table();
        Put(game, FurtherEast, Grey, UnitType.Infantry);

        Assert.True(game.BarbariansMove());

        Assert.Equal([FurtherEast], game.MarchingArmies());
        Assert.Equal([East], game.MarchTargets(FurtherEast));
        Assert.True(game.March(FurtherEast, East));
        Assert.Equal(1, At(game, East, Grey, UnitType.Infantry));
        // no city of theirs is near, so nothing grows
        Assert.Null(game.Raid);
    }

    [Fact]
    public void With_no_army_near_the_barbarians_only_settle()
    {
        var game = Table();

        Assert.True(game.BarbariansMove());

        Assert.Equal(RaidStep.Settle, game.Raid?.Step);
        Assert.True(game.BarbariansSettle(FurtherEast));
        Assert.Null(game.Raid);
    }

    [Fact]
    public void A_city_taken_by_barbarians_keeps_the_color_of_its_buildings()
    {
        var game = Table();
        Assert.True(game.ToggleCityElement(FurtherEast, CityElement.Settlement, Blue));
        Assert.True(game.ToggleAdvance(Blue, Advance.Myths));
        Assert.True(game.ToggleCityElement(BlueCity, CityElement.Temple, Blue));
        Put(game, East, Grey, UnitType.Infantry, 2);

        Assert.True(game.BarbariansMove());
        Assert.True(game.March(East, BlueCity));

        var hex = game[BlueCity];
        Assert.Equal(Grey, hex.CityElements[CityElement.Settlement]);
        Assert.Equal(Blue, hex.CityElements[CityElement.Temple]);
        Assert.Equal(Mood.Angry, hex.Mood);
        // the settler of the city lost is put first, then the barbarians grow
        Assert.Equal(AftermathKind.Refugee, game.Aftermath?.Kind);
        Assert.Empty(game.MarchingArmies());
        Assert.True(game.SettleAftermath(FurtherEast));
        Assert.Equal(RaidStep.Reinforce, game.Raid?.Step);
        Assert.True(game.Reinforce(BlueCity, UnitType.Cavalry));
        Assert.Null(game.Raid);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Barbarians_near_Sulla_set_out_only_if_his_player_lets_them(bool letThemGo)
    {
        var game = Table();
        Assert.True(game.SetCivilization(Blue, Civilization.Rome));
        Put(game, BlueCity, Blue, UnitType.Leader);
        game.Turn.Leaders[Blue] = [2];
        Put(game, East, Grey, UnitType.Infantry);

        Assert.True(game.BarbariansMove());
        Assert.Equal(Blue, game.SullaDue);
        Assert.Empty(game.MarchingArmies());

        Assert.True(game.AnswerSulla(letThemGo));

        Assert.Null(game.SullaDue);
        Assert.Equal(letThemGo, game.MarchingArmies().Contains(East));
        Assert.Equal(1, At(game, East, Grey, UnitType.Infantry));
    }

    [Fact]
    public void Barbarians_beaten_back_are_worth_gold()
    {
        var game = Table();
        Put(game, BlueCity, Blue, UnitType.Infantry, 4);
        Put(game, East, Grey, UnitType.Infantry);
        var gold = game.Amount(Blue, Resource.Gold);

        Assert.True(game.BarbariansMove());
        Assert.True(game.March(East, BlueCity));
        Assert.Equal(Grey, game.Battle?.Attacker.Color);
        Assert.True(game.ThrowDice(new AttackerIsUnlucky()));

        Assert.Null(game.Battle);
        Assert.Equal(gold + 1, game.Amount(Blue, Resource.Gold));
        Assert.Equal(Blue, game[BlueCity].CityElements[CityElement.Settlement]);
        Assert.Null(game.Raid);
    }

    [Fact]
    public void Pirates_come_first_next_to_a_city_and_take_a_resource()
    {
        var game = Table();
        if (game.Amount(Blue, Resource.Food) == 0)
        {
            Assert.True(game.ChangeAmount(Blue, Resource.Food, 1));
            game.Turn.EventDue = Blue;
        }

        var food = game.Amount(Blue, Resource.Food);

        Assert.True(game.PiratesArrive());

        Assert.Equal([Sea], game.PirateSeas());
        Assert.True(game.PlacePirates(Sea));
        Assert.Contains(OpenSea, game.PirateSeas());
        Assert.True(game.PlacePirates(OpenSea));
        Assert.Equal(Blue, game.TributeDue);
        Assert.Empty(game.TributeCities());
        Assert.True(game.PayTribute(Resource.Food));
        Assert.Equal(food - 1, game.Amount(Blue, Resource.Food));
        Assert.Null(game.Raid);
    }

    [Fact]
    public void With_nothing_to_give_a_city_by_the_pirates_loses_mood()
    {
        var game = Table();
        foreach (var resource in Enum.GetValues<Resource>())
        {
            if (game.Amount(Blue, resource) is > 0 and var had)
            {
                Assert.True(game.ChangeAmount(Blue, resource, -had));
            }
        }

        var mood = game[BlueCity].Mood;
        game.Turn.EventDue = Blue;

        Assert.True(game.PiratesArrive());
        Assert.True(game.PlacePirates(Sea));
        Assert.True(game.PlacePirates(Sea));

        Assert.Empty(game.TributeGoods());
        Assert.Equal([BlueCity], game.TributeCities());
        Assert.True(game.PayTributeInMood(BlueCity));
        Assert.Equal(mood == Mood.Happy ? Mood.None : Mood.Angry, game[BlueCity].Mood);
        Assert.Null(game.Raid);
    }

    [Fact]
    public void With_too_few_pirate_ships_left_some_come_off_the_map_first()
    {
        var game = Table();
        Put(game, OpenSea, Grey, UnitType.Ship, 3);

        Assert.True(game.PiratesArrive());

        Assert.Equal(RaidStep.Recall, game.Raid?.Step);
        Assert.Empty(game.PirateSeas());
        Assert.True(game.RecallPirates(OpenSea));
        Assert.Equal(RaidStep.Sail, game.Raid?.Step);
    }

    [Fact]
    public void The_map_marks_what_a_raid_asks_for_and_takes_the_answer()
    {
        var game = Table();
        var flow = new ActionFlow(game);
        Put(game, FurtherEast, Grey, UnitType.Infantry);
        Assert.True(game.BarbariansMove());

        // the only army is picked already, so the map shows where it can go
        Assert.Equal(FurtherEast, flow.Marching);
        Assert.Contains(new FieldMark(East, MarkKind.Option), flow.Marks());
        Assert.False(flow.IsOpen(TurnAction.Move));

        flow.Click(East);

        Assert.Equal(1, At(game, East, Grey, UnitType.Infantry));
        Assert.Null(game.Raid);
    }

    [Fact]
    public void A_raid_is_saved_with_the_game()
    {
        var game = Table();
        Assert.True(game.BarbariansArrive());
        Assert.True(game.BarbariansSettle(FurtherEast));

        var loaded = GameSave.TryDeserialize(GameSave.Serialize(game));

        Assert.Equal(RaidStep.Reinforce, loaded?.Raid?.Step);
        Assert.Equal([FurtherEast], loaded?.Raid?.Fields);
        Assert.Equal(Blue, loaded?.Raid?.Player);
    }
}
