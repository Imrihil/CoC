using CoC.Game;

namespace CoC.Tests;

public class ActionFlowTests
{
    private const PlayerColor Blue = PlayerColor.Blue;

    private static readonly HexCoord City = new(1, 2);
    private static readonly HexCoord Forest = new(0, 1);
    private static readonly HexCoord East = new(2, 2);
    private static readonly HexCoord Sea = new(4, 4);

    private static (GameState Game, ActionFlow Flow) Table()
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        game.Paint(Forest, Terrain.Forest);
        game.Paint(Sea, Terrain.Water);
        Assert.True(game.ToggleStartField(City, Blue));
        Assert.True(game.ToggleStartField(new(7, 2), PlayerColor.Red));
        Assert.True(AcceptWithInfantry(game));
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        return (game, new ActionFlow(game));
    }

    // what it takes for the city to have a building to raise: an advance, a settlement more and the resources
    private static void LetBuild(GameState game)
    {
        Assert.True(game.ToggleAdvance(Blue, Advance.Tactics));
        Assert.True(game.ToggleCityElement(new(4, 2), CityElement.Settlement, Blue));
        Assert.True(game.ChangeAmount(Blue, Resource.Ore, 1));
        Assert.True(game.ChangeAmount(Blue, Resource.Wood, 1));
    }

    [Fact]
    public void A_click_on_an_own_city_that_can_do_nothing_leaves_it_to_be_looked_into()
    {
        var (game, flow) = Table();
        Assert.True(flow.Click(City));
        flow.Reset();
        game.Turn.Actions = 3;

        Assert.False(flow.Click(City));

        Assert.Null(flow.Action);
    }

    [Fact]
    public void Only_something_being_put_together_is_unfinished()
    {
        var (_, flow) = Table();
        Assert.False(flow.Unfinished);

        flow.Choose(TurnAction.Move);
        Assert.True(flow.Unfinished);
        flow.Reset();
        Assert.False(flow.Unfinished);

        flow.OpenBarter(PlayerColor.Red);
        Assert.True(flow.Unfinished);
        flow.CloseBarter();
        Assert.False(flow.Unfinished);
    }

    [Fact]
    public void An_action_chosen_again_is_let_go()
    {
        var (_, flow) = Table();

        flow.Choose(TurnAction.Move);
        flow.Choose(TurnAction.Move);

        Assert.Null(flow.Action);
        Assert.Empty(flow.Marks());
    }

    [Fact]
    public void Collecting_is_put_together_by_the_resources_too()
    {
        var (game, flow) = Table();
        Assert.True(game.ChangeAmount(Blue, Resource.Food, -2));
        flow.Choose(TurnAction.ActivateCity);
        flow.Click(City);
        flow.ChooseTask(CityTask.Collect);

        Assert.True(flow.CanTake(Resource.Food));
        Assert.True(flow.CanTake(Resource.Wood));
        Assert.False(flow.CanTake(Resource.Gold));
        // asking changes nothing
        Assert.Empty(flow.Picks);

        Assert.True(flow.Take(Resource.Wood));
        Assert.True(flow.Take(Resource.Food));
        Assert.Equal(Resource.Wood, flow.Picks[Forest]);
        Assert.Equal(1, flow.Taking(Resource.Food));
        // the city collects no more
        Assert.False(flow.CanTake(Resource.Food));

        flow.Give(Resource.Wood);
        Assert.True(flow.Take(Resource.Food));
        Assert.Equal(2, flow.Taking(Resource.Food));
        // and the store takes no more food than it has room for
        flow.Give(Resource.Food);
        Assert.True(game.ChangeAmount(Blue, Resource.Food, 1));
        Assert.False(flow.CanTake(Resource.Food));
    }

    [Fact]
    public void A_field_already_picked_gives_way_and_finds_another_for_what_it_gave()
    {
        var (game, flow) = Table();
        // only the city's own plain can give anything but wood, with the great gardens in it
        foreach (var hex in game.Hexes.Where(h => h.Coord != City && h.Coord != Forest && h.Coord != new HexCoord(1, 3) && h.Terrain == Terrain.Plain))
        {
            hex.Terrain = Terrain.Water;
        }

        // a wonder asks for a second city
        Assert.True(game.ToggleCityElement(new HexCoord(1, 3), CityElement.Settlement, Blue));
        foreach (var advance in new[] { Advance.Engineering, Advance.Irrigation })
        {
            Assert.True(game.ToggleAdvance(Blue, advance));
        }

        Assert.True(game.SetMood(City, Mood.Happy) || game[City].Mood == Mood.Happy);
        Assert.True(game.ToggleWonder(City, Wonder.Gardens, Blue));
        flow.Choose(TurnAction.ActivateCity);
        flow.Click(City);
        flow.ChooseTask(CityTask.Collect);

        Assert.True(flow.Take(Resource.Wood));
        Assert.Equal(Resource.Wood, flow.Picks[City]);
        Assert.True(flow.Take(Resource.Ore));

        Assert.Equal(Resource.Ore, flow.Picks[City]);
        Assert.Equal(Resource.Wood, flow.Picks[Forest]);
    }

    [Fact]
    public void Collecting_is_put_together_by_clicking_the_fields()
    {
        var (game, flow) = Table();
        Assert.True(game.ChangeAmount(Blue, Resource.Food, -2));
        flow.Choose(TurnAction.ActivateCity);
        Assert.Contains(flow.Marks(), m => m.Field == City);

        flow.Click(City);
        flow.ChooseTask(CityTask.Collect);
        flow.Click(Forest);
        flow.Click(East);

        Assert.Equal(2, flow.Picks.Count);
        Assert.Contains(flow.Marks(), m => m is { Kind: MarkKind.Chosen, Resource: Resource.Wood });

        // over the city's size nothing more is taken, and a field clicked again is let go
        flow.Click(City);
        Assert.Equal(2, flow.Picks.Count);
        Assert.NotNull(flow.Problem);
        flow.Click(East);
        Assert.Single(flow.Picks);

        Assert.True(flow.Collect());
        Assert.Null(flow.Action);
        Assert.Equal(1, game.Amount(Blue, Resource.Wood));
    }

    [Fact]
    public void A_field_with_only_what_there_is_no_room_for_is_not_taken()
    {
        var (game, flow) = Table();
        flow.Choose(TurnAction.ActivateCity);
        flow.Click(City);
        flow.ChooseTask(CityTask.Collect);

        // the food is at the two that can be kept without storage
        Assert.DoesNotContain(flow.Marks(), m => m.Field == East);
        flow.Click(East);

        Assert.Empty(flow.Picks);
        Assert.Equal("Nie zmieści się: Żywność (limit 2)", flow.Problem);
        Assert.Contains(flow.Marks(), m => m.Field == Forest);
        Assert.Equal(2, game.Amount(Blue, Resource.Food));
    }

    [Fact]
    public void A_resource_asked_for_waits_for_the_city_that_collects()
    {
        var (_, flow) = Table();
        flow.Choose(TurnAction.Move);

        Assert.True(flow.ChooseCollecting());

        Assert.Equal((TurnAction.ActivateCity, CityTask.Collect), (flow.Action, flow.Task));
        Assert.Null(flow.City);
        flow.Click(City);
        Assert.Equal((City, CityTask.Collect), (flow.City, flow.Task));

        // asked again, nothing that was picked is lost
        flow.Click(Forest);
        Assert.True(flow.ChooseCollecting());
        Assert.Single(flow.Picks);
    }

    [Fact]
    public void A_drag_moves_what_can_move_and_the_action_stays_for_more_groups()
    {
        var (game, flow) = Table();

        // without tactics the infantry stays behind
        Assert.True(flow.Drag(City, East));

        Assert.Equal(TurnAction.Move, flow.Action);
        Assert.True(game[East].Units.ContainsKey((Blue, UnitType.Settler)));
        Assert.True(game[City].Units.ContainsKey((Blue, UnitType.Infantry)));
        Assert.False(flow.CanDragFrom(East));
    }

    [Fact]
    public void Happiness_goes_up_a_level_with_every_click_and_round_again()
    {
        var (game, flow) = Table();
        Assert.True(game.SetMood(City, Mood.Angry));
        flow.Choose(TurnAction.Happiness);

        flow.Click(City);
        flow.Click(City);
        Assert.Equal(2, flow.Levels[City]);
        flow.Click(City);

        Assert.Empty(flow.Levels);
    }

    [Fact]
    public void A_payment_starts_the_obvious_way_and_can_be_changed()
    {
        var (game, flow) = Table();
        Assert.True(game.ChangeAmount(Blue, Resource.Ideas, 2));
        flow.Choose(TurnAction.Advance);
        flow.ChooseAdvance(Advance.Storage);

        // ideas are good for nothing else, so they are offered first
        Assert.Equal(2, flow.PaymentFor(GameState.AdvancePrice)[Resource.Ideas]);
        flow.Pay(Resource.Ideas, -1);
        flow.Pay(Resource.Food, 1);

        Assert.True(flow.BuyAdvance());
        Assert.Equal((1, 1), (game.Amount(Blue, Resource.Food), game.Amount(Blue, Resource.Ideas)));
    }

    [Fact]
    public void A_payment_is_made_up_anew_when_what_was_put_in_is_gone()
    {
        var (game, flow) = Table();
        Assert.True(game.ChangeAmount(Blue, Resource.Ideas, 2));
        flow.Choose(TurnAction.Advance);
        flow.ChooseAdvance(Advance.Storage);
        var ideas = flow.PaymentFor(GameState.AdvancePrice)[Resource.Ideas];

        Assert.True(game.ChangeAmount(Blue, Resource.Ideas, -ideas));

        Assert.Equal(2, flow.PaymentFor(GameState.AdvancePrice)[Resource.Food]);
    }

    [Fact]
    public void A_city_clicked_is_to_build_then_to_recruit_and_then_let_go()
    {
        var (game, flow) = Table();
        LetBuild(game);

        flow.Click(City);
        Assert.Equal((TurnAction.ActivateCity, City, CityTask.Build), (flow.Action, flow.City, flow.Task));

        flow.Click(City);
        Assert.Equal((City, CityTask.Recruit), (flow.City, flow.Task));

        flow.Click(City);
        Assert.Null(flow.Action);
    }

    [Fact]
    public void The_button_of_the_action_starts_with_building_in_the_city_pointed_out()
    {
        var (game, flow) = Table();
        LetBuild(game);
        flow.Choose(TurnAction.ActivateCity);

        flow.Click(City);

        Assert.Equal((City, CityTask.Build), (flow.City, flow.Task));
    }

    [Fact]
    public void What_was_chosen_to_recruit_is_not_thrown_away_by_the_city_or_a_field()
    {
        var (game, flow) = Table();
        LetBuild(game);
        flow.Click(City);
        flow.Click(City);
        flow.Count(UnitType.Settler, 1);

        flow.Click(City);
        flow.Click(Forest);

        Assert.Equal((City, CityTask.Recruit, 1), (flow.City, flow.Task, flow.Units[UnitType.Settler]));
    }

    [Fact]
    public void With_nothing_chosen_a_field_clicked_is_collected_from()
    {
        var (_, flow) = Table();
        flow.Click(City);

        flow.Click(Forest);

        Assert.Equal((TurnAction.ActivateCity, City, CityTask.Collect), (flow.Action, flow.City, flow.Task));
        Assert.Equal(Resource.Wood, flow.Picks[Forest]);
    }

    [Fact]
    public void With_a_building_chosen_a_field_clicked_leaves_it_be()
    {
        var (game, flow) = Table();
        LetBuild(game);
        flow.Click(City);
        flow.ChooseElement(CityElement.Academy);

        flow.Click(Forest);

        Assert.Equal((CityTask.Build, CityElement.Academy), (flow.Task, flow.Element));
        Assert.Empty(flow.Picks);
    }

    [Fact]
    public void A_city_that_cannot_build_opens_on_what_it_can_do()
    {
        var (_, flow) = Table();

        flow.Click(City);

        // one settlement lets no city grow past it
        Assert.Equal(TurnRefusal.CityTooBig, flow.TaskProblem(City, CityTask.Build));
        Assert.Equal(CityTask.Recruit, flow.Task);
    }

    [Fact]
    public void A_city_with_no_room_in_store_has_nothing_to_collect()
    {
        var (game, flow) = Table();
        Assert.Equal(TurnRefusal.None, flow.TaskProblem(City, CityTask.Collect));

        foreach (var resource in new[] { Resource.Food, Resource.Wood })
        {
            while (game.Amount(Blue, resource) < game.Limit(Blue, resource))
            {
                Assert.True(game.ChangeAmount(Blue, resource, 1));
            }
        }

        Assert.Equal(TurnRefusal.OverLimit, flow.TaskProblem(City, CityTask.Collect));
    }

    [Fact]
    public void A_city_with_no_means_has_nothing_to_recruit()
    {
        var (game, flow) = Table();
        Assert.Equal(TurnRefusal.None, flow.TaskProblem(City, CityTask.Recruit));

        Assert.True(game.ChangeAmount(Blue, Resource.Food, -game.Amount(Blue, Resource.Food)));

        Assert.Equal(TurnRefusal.CannotAfford, flow.TaskProblem(City, CityTask.Recruit));
    }

    [Fact]
    public void Units_clicked_leave_the_group_and_come_back()
    {
        var (game, flow) = Table();
        Assert.True(game.ToggleAdvance(Blue, Advance.Tactics));
        Assert.True(game.AddUnit(East, Blue, UnitType.Infantry));
        Assert.True(game.AddUnit(East, Blue, UnitType.Infantry));
        Assert.True(game.AddUnit(East, Blue, UnitType.Settler));
        var second = new PieceHit(Blue, UnitType.Infantry, 1);
        flow.Click(East, FieldPiece.Unit);
        Assert.Equal(3, flow.Going.Count);

        flow.Click(East, FieldPiece.Unit, second);

        Assert.Equal((TurnAction.Move, East), (flow.Action, flow.Field));
        Assert.Equal((1, 1), (flow.Units[UnitType.Infantry], flow.Units[UnitType.Settler]));
        Assert.DoesNotContain(second, flow.Going);

        flow.Click(East, FieldPiece.Unit, second);
        Assert.Equal(2, flow.Units[UnitType.Infantry]);
        Assert.Contains(second, flow.Going);
    }

    [Fact]
    public void The_counts_in_the_panel_and_the_units_on_the_map_are_one_group()
    {
        var (game, flow) = Table();
        Assert.True(game.ToggleAdvance(Blue, Advance.Tactics));
        Assert.True(game.AddUnit(East, Blue, UnitType.Infantry));
        Assert.True(game.AddUnit(East, Blue, UnitType.Infantry));
        flow.Click(East, FieldPiece.Unit);

        flow.Count(UnitType.Infantry, -1, 2);
        Assert.Equal([new PieceHit(Blue, UnitType.Infantry, 0)], flow.Going);
        flow.Count(UnitType.Infantry, -1, 2);
        Assert.Empty(flow.Going);

        // with nobody left in the group there is nothing to move
        Assert.False(flow.Drag(East, City));
        Assert.Equal(Labels.Of(TurnRefusal.NothingChosen), flow.Problem);
        Assert.Equal(2, game[East].Units[(Blue, UnitType.Infantry)]);
    }

    [Fact]
    public void Only_the_units_left_in_the_group_move()
    {
        var (game, flow) = Table();
        Assert.True(game.ToggleAdvance(Blue, Advance.Tactics));
        Assert.True(game.AddUnit(East, Blue, UnitType.Infantry));
        Assert.True(game.AddUnit(East, Blue, UnitType.Settler));
        flow.Click(East, FieldPiece.Unit);
        flow.Click(East, FieldPiece.Settler, new PieceHit(Blue, UnitType.Settler, 0));

        flow.Click(City);

        Assert.Equal(1, game[East].Units[(Blue, UnitType.Settler)]);
        Assert.False(game[East].Units.ContainsKey((Blue, UnitType.Infantry)));
    }

    [Fact]
    public void The_city_clicked_while_moving_out_of_it_acts_instead()
    {
        var (game, flow) = Table();
        LetBuild(game);
        flow.Click(City, FieldPiece.Settler, new PieceHit(Blue, UnitType.Settler, 0));
        Assert.Equal((TurnAction.Move, City), (flow.Action, flow.Field));

        flow.Click(City);

        Assert.Equal((TurnAction.ActivateCity, City, CityTask.Build), (flow.Action, flow.City, flow.Task));
        Assert.Empty(flow.Going);
    }

    [Fact]
    public void A_settler_clicked_founds_where_it_can_and_else_moves()
    {
        var (game, flow) = Table();

        // in a city there is nothing to found
        flow.Click(City, FieldPiece.Settler);
        Assert.Equal((TurnAction.Move, City), (flow.Action, flow.Field));

        flow.Reset();
        Assert.True(game.AddUnit(East, Blue, UnitType.Settler));
        flow.Click(East, FieldPiece.Settler);
        Assert.Equal((TurnAction.FoundCity, East), (flow.Action, flow.Field));

        flow.Reset();
        Assert.True(game.SetBarren(East, true));
        flow.Click(East);
        Assert.Equal(TurnAction.Move, flow.Action);

        flow.Reset();
        game.Reveal(Sea);
        Assert.True(game.AddUnit(Sea, Blue, UnitType.Ship));
        Assert.True(game.AddUnit(Sea, Blue, UnitType.Settler));
        flow.Click(Sea, FieldPiece.Settler);
        Assert.Equal(TurnAction.Move, flow.Action);
    }

    [Fact]
    public void A_unit_clicked_is_moved_or_told_why_not()
    {
        var (game, flow) = Table();
        Assert.True(game.AddUnit(East, Blue, UnitType.Infantry));

        flow.Click(East);

        Assert.Equal(TurnAction.Move, flow.Action);
        Assert.Equal(Labels.Of(TurnRefusal.NeedsTactics), flow.Problem);
    }

    [Fact]
    public void A_mood_clicked_is_raised()
    {
        var (game, flow) = Table();
        Assert.True(game.SetMood(City, Mood.Angry));
        Assert.True(game.ChangeAmount(Blue, Resource.MoodToken, 1));

        flow.Click(City, FieldPiece.Mood);

        Assert.Equal(TurnAction.Happiness, flow.Action);
        Assert.Equal(1, flow.Levels[City]);
    }

    [Fact]
    public void Without_a_mood_token_happiness_is_closed_and_the_click_says_why()
    {
        var (game, flow) = Table();
        Assert.True(game.SetMood(City, Mood.Angry));

        flow.Click(City, FieldPiece.Mood);

        Assert.Null(flow.Action);
        Assert.False(flow.IsOpen(TurnAction.Happiness));
        Assert.Contains("nastrój", flow.Problem);
    }

    [Fact]
    public void An_action_that_could_come_to_nothing_is_closed()
    {
        var (game, flow) = Table();
        // two food, a settler nowhere, no unit to move but what stands in the city
        Assert.True(flow.IsOpen(TurnAction.Advance));
        Assert.True(flow.IsOpen(TurnAction.ActivateCity));
        Assert.False(flow.IsOpen(TurnAction.FoundCity));
        Assert.False(flow.IsOpen(TurnAction.Happiness));
        // a culture token is not asked for on the city's own buildings, and there are none to influence
        Assert.False(flow.IsOpen(TurnAction.Influence));

        Assert.True(game.ChangeAmount(Blue, Resource.Food, -2));
        Assert.False(flow.IsOpen(TurnAction.Advance));
        Assert.Equal("Nie ma rozwinięcia, które możesz teraz zdobyć", flow.Closed(TurnAction.Advance));

        Assert.True(game.AddUnit(East, Blue, UnitType.Settler));
        Assert.True(flow.IsOpen(TurnAction.FoundCity));
        Assert.True(flow.IsOpen(TurnAction.Move));
    }

    [Fact]
    public void Moving_is_closed_with_nobody_who_could_go()
    {
        var (game, flow) = Table();
        while (game.RemoveUnit(City, Blue, UnitType.Settler))
        {
        }

        Assert.False(flow.IsOpen(TurnAction.Move));

        // an army waits for tactics
        Assert.True(game.AddUnit(East, Blue, UnitType.Infantry));
        Assert.False(flow.IsOpen(TurnAction.Move));
        Assert.True(game.ToggleAdvance(Blue, Advance.Tactics));
        Assert.True(flow.IsOpen(TurnAction.Move));
    }

    [Fact]
    public void A_click_elsewhere_changes_the_action_only_while_little_is_put_together()
    {
        var (game, flow) = Table();
        Assert.True(game.AddUnit(East, Blue, UnitType.Settler));
        flow.Click(City);

        flow.Click(East);
        Assert.Equal(TurnAction.FoundCity, flow.Action);

        flow.Click(City);
        Assert.Equal(TurnAction.ActivateCity, flow.Action);
        flow.ChooseTask(CityTask.Collect);
        flow.Click(new(7, 4));
        Assert.Equal((TurnAction.ActivateCity, CityTask.Collect), (flow.Action, flow.Task));
    }

    [Fact]
    public void An_advance_clicked_is_the_one_to_buy()
    {
        var (_, flow) = Table();

        flow.PickAdvance(Advance.Storage);

        Assert.Equal((TurnAction.Advance, Advance.Storage), (flow.Action, flow.ChosenAdvance));
    }

    private static readonly HexCoord West = new(0, 2);
    private static readonly HexCoord North = new(1, 1);

    // three mountains by a city that collects from all of them, with metallurgy
    private static (GameState Game, ActionFlow Flow) Foundry()
    {
        var (game, flow) = Table();
        foreach (var field in new[] { East, West, North })
        {
            game[field].Terrain = Terrain.Mountains;
        }

        Learn(game, Blue, Advance.Math, Advance.Metallurgy);
        // a city of three: each of its own elements lets it collect one more
        game[City].MutableCityElements[CityElement.Academy] = Blue;
        game[City].MutableCityElements[CityElement.Obelisk] = Blue;
        flow.Choose(TurnAction.ActivateCity);
        flow.Click(City);
        flow.ChooseTask(CityTask.Collect);
        return (game, flow);
    }

    private static (int Ore, int Gold) Metals(ActionFlow flow) =>
        (flow.Taking(Resource.Ore), flow.Taking(Resource.Gold));

    [Fact]
    public void Metallurgy_takes_the_second_ore_as_gold_by_itself()
    {
        var (game, flow) = Foundry();
        Assert.True(flow.Click(East));
        Assert.Null(flow.SmeltField);

        Assert.True(flow.Click(West));

        Assert.Equal(West, flow.SmeltField);
        Assert.Equal((1, 1), Metals(flow));
        Assert.Contains(flow.Marks(), mark => mark.Field == West && mark.Resource == Resource.Gold);
        // the gold stays where it is while more ore is taken
        Assert.True(flow.Click(North));
        Assert.Equal(West, flow.SmeltField);
        Assert.Equal((2, 1), Metals(flow));

        // pointed at again it is ore, and once more it is let go
        Assert.True(flow.Click(West));
        Assert.Equal((3, 0), Metals(flow));
        Assert.True(flow.Click(West));
        Assert.Equal((2, 0), Metals(flow));
        // with one ore left there is nothing to remember: the next one brings gold again
        Assert.True(flow.Click(North));
        Assert.True(flow.Click(North));
        Assert.Equal(North, flow.SmeltField);

        Assert.True(flow.Collect());
        Assert.Equal((1, 1), (game.Amount(Blue, Resource.Ore), game.Amount(Blue, Resource.Gold)));
    }

    [Fact]
    public void The_gold_of_metallurgy_is_given_back_with_its_ore()
    {
        var (_, flow) = Foundry();
        Assert.True(flow.Take(Resource.Ore));
        Assert.True(flow.Take(Resource.Ore));
        Assert.True(flow.Take(Resource.Ore));
        Assert.Equal((2, 1), Metals(flow));

        flow.Give(Resource.Ore);
        Assert.Equal((1, 1), Metals(flow));
        var gold = flow.SmeltField;
        // asking whether there is more changes nothing
        Assert.True(flow.CanTake(Resource.Ore));
        Assert.Equal(gold, flow.SmeltField);
        Assert.True(flow.Take(Resource.Ore));

        flow.Give(Resource.Gold);
        Assert.Equal((2, 0), Metals(flow));
        // and it can be asked for again
        flow.Smelt = true;
        Assert.Equal((1, 1), Metals(flow));
    }

    [Fact]
    public void Metallurgy_makes_gold_only_where_it_can_be_kept()
    {
        var (game, flow) = Foundry();
        Assert.True(game.ChangeAmount(Blue, Resource.Gold, GameState.ResourceLimit));
        Assert.True(flow.Click(East));
        Assert.True(flow.Click(West));

        Assert.False(flow.Smelt);
        Assert.Equal((2, 0), Metals(flow));
    }

    [Fact]
    public void Ore_with_nowhere_to_go_stays_gold_until_it_is_let_go()
    {
        var (game, flow) = Foundry();
        Assert.True(game.ChangeAmount(Blue, Resource.Ore, GameState.ResourceLimit - 1));
        Assert.True(flow.Click(East));
        Assert.True(flow.Click(West));
        Assert.Equal((1, 1), Metals(flow));

        Assert.True(flow.Click(West));

        Assert.Equal((1, 0), Metals(flow));
        Assert.Single(flow.Picks);
    }

    [Fact]
    public void Cultural_influence_is_aimed_at_the_very_building_pointed_at()
    {
        var (game, flow) = Table();
        Assert.True(game.ToggleCityElement(East, CityElement.Settlement, PlayerColor.Red));
        game[East].MutableCityElements[CityElement.Academy] = PlayerColor.Red;
        game[East].MutableCityElements[CityElement.Temple] = PlayerColor.Red;
        flow.Choose(TurnAction.Influence);
        flow.Click(City);

        Assert.True(flow.Click(East, building: CityElement.Temple));

        Assert.Equal((East, CityElement.Temple), (flow.Field, flow.Element));
        var mark = Assert.Single(flow.Marks(), m => m.Field == East);
        Assert.Equal((MarkKind.Chosen, CityElement.Temple, true), (mark.Kind, mark.Building, mark.OnPiece));
        // another one on the same field is pointed at just so
        Assert.True(flow.Click(East, building: CityElement.Academy));
        Assert.Equal(CityElement.Academy, flow.Element);
        // and the field beside them still takes the first
        flow.Click(City);
        Assert.True(flow.Click(East));
        Assert.NotNull(flow.Element);
    }
}
