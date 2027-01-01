using CoC.Game;

namespace CoC.Tests;

public class TurnTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;

    private static readonly HexCoord BlueCity = new(1, 2);
    private static readonly HexCoord RedCity = new(7, 2);

    // of the fields around Blue's city
    private static readonly HexCoord Forest = new(0, 1);
    private static readonly HexCoord Mountains = new(1, 1);
    private static readonly HexCoord East = new(2, 2);
    private static readonly HexCoord Sea = new(0, 3);

    private const int StartingFood = 2;

    private sealed class Dice(int face) : Random
    {
        public override int Next(int minValue, int maxValue) => face;
    }

    // a wide strip of plains with a little of everything next to Blue's city; Red sits far to the east
    private static GameState Table(params HexCoord[] moreSeas)
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        game.Paint(Forest, Terrain.Forest);
        game.Paint(Mountains, Terrain.Mountains);
        game.Paint(Sea, Terrain.Water);
        foreach (var sea in moreSeas)
        {
            game.Paint(sea, Terrain.Water);
        }

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        Assert.True(AcceptWithInfantry(game));
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        return game;
    }

    [Theory]
    [InlineData(0, Blue, Red)]
    [InlineData(1, Red, Blue)]
    public void The_first_player_is_drawn_from_those_who_play(int drawn, PlayerColor first, PlayerColor second)
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));

        Assert.True(game.AcceptMap(new Dice(drawn)));

        Assert.Equal(first, game.FirstPlayer);
        Assert.Equal(first, game.CurrentPlayer);
        Assert.Equal([first, second], game.TurnOrder);
        // the lot, then what each starts with, in turn order
        Assert.Equal(first, game.Log[0].Player);
        Assert.Equal(
        [
            (first, "Zakłada miasto M1"), (first, "M1 · Werbuje: {Settler}"),
            (second, "Zakłada miasto M1"), (second, "M1 · Werbuje: {Settler}"),
        ], game.Log.Skip(1).Select(entry => (entry.Player, entry.Text)));
        Assert.False(game.CanUndo);
    }

    [Fact]
    public void Turns_go_in_the_order_the_colors_were_put_in()
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        Assert.True(game.ToggleStartField(new HexCoord(4, 0), PlayerColor.Yellow));

        // yellow is dropped on blue, and blue and red move along
        Assert.True(game.MoveSeat(PlayerColor.Yellow, Blue));
        Assert.Equal(
            [PlayerColor.Yellow, Blue, Red, PlayerColor.Purple,
                PlayerColor.Green, PlayerColor.Orange, PlayerColor.Pink, PlayerColor.Cyan],
            game.Seating);
        Assert.False(game.MoveSeat(Blue, Blue));
        Assert.Equal(game.Seating, GameSave.TryDeserialize(GameSave.Serialize(game))?.Seating);

        Assert.True(AcceptWithInfantry(game));

        Assert.Equal([PlayerColor.Yellow, Blue, Red], game.TurnOrder);
        Assert.False(game.MoveSeat(Blue, Red));
    }

    [Fact]
    public void A_game_saved_without_an_order_keeps_the_one_it_had()
    {
        var saved = GameSave.Serialize(Table());
        var older = saved[..saved.IndexOf(",\"seating\"", StringComparison.OrdinalIgnoreCase)] + "}";

        var loaded = GameSave.TryDeserialize(older);

        Assert.Equal(
            [Blue, Red, PlayerColor.Yellow, PlayerColor.Purple,
                PlayerColor.Green, PlayerColor.Orange, PlayerColor.Pink, PlayerColor.Cyan],
            loaded?.Seating);
    }

    private static void Give(GameState game, Resource resource, int amount, PlayerColor color = Blue) =>
        Assert.True(game.ChangeAmount(color, resource, amount), $"{amount} of {resource} was refused");

    private static Dictionary<Resource, int> Paying(params (Resource Resource, int Amount)[] parts) =>
        parts.ToDictionary(p => p.Resource, p => p.Amount);

    private static Dictionary<UnitType, int> Group(UnitType type, int count = 1) => new() { [type] = count };

    private static void PassTurns(GameState game, int count)
    {
        for (var i = 0; i < count; i++)
        {
            Assert.True(game.EndTurn());
        }
    }

    [Fact]
    public void A_new_game_starts_with_the_first_age_and_the_first_player()
    {
        var game = Table();

        Assert.Equal((1, 1, GameStage.Turns), (game.Age, game.Round, game.Stage));
        Assert.Equal([Blue, Red], game.TurnOrder);
        Assert.Equal(Blue, game.CurrentPlayer);
        Assert.Equal(0, game.ActionsTaken);
        Assert.Equal(3, game.EventCubesLeft(Blue));
        Assert.Equal("M1", game.CityName(BlueCity));
        Assert.Equal("M1", game.CityName(RedCity));
        Assert.False(game.CanUndo);
    }

    [Fact]
    public void Turns_go_round_and_after_three_rounds_comes_the_summary()
    {
        var game = Table();

        Assert.True(game.EndTurn());
        Assert.Equal((1, Red), (game.Round, game.CurrentPlayer));
        Assert.True(game.EndTurn());
        Assert.Equal((2, Blue), (game.Round, game.CurrentPlayer));
        PassTurns(game, 4);

        Assert.Equal(GameStage.Summary, game.Stage);
        Assert.Equal(SummaryStep.FreeAdvance, game.Step);
        Assert.Equal(Blue, game.CurrentPlayer);
        Assert.False(game.EndTurn());
    }

    [Fact]
    public void Buying_an_advance_costs_two_food_and_a_cube_and_can_be_taken_back()
    {
        var game = Table();
        var start = game.Log.Count;

        Assert.True(game.BuyAdvance(Advance.Storage, Paying((Resource.Food, 2))));

        Assert.True(game.HasAdvance(Blue, Advance.Storage));
        Assert.Equal(0, game.Amount(Blue, Resource.Food));
        Assert.Equal(1, game.Amount(Blue, Resource.MoodToken));
        Assert.Equal((1, 2), (game.ActionsTaken, game.EventCubesLeft(Blue)));
        var entry = Assert.Single(game.Log.Skip(start));
        Assert.Equal("Rozwija: Magazynowanie", entry.Text);
        Assert.Contains(new ResourceChange(Resource.Food, -2), entry.Changes);
        Assert.Contains(new ResourceChange(Resource.MoodToken, 1), entry.Changes);

        Assert.True(game.Undo());

        Assert.False(game.HasAdvance(Blue, Advance.Storage));
        Assert.Equal(2, game.Amount(Blue, Resource.Food));
        Assert.Equal(0, game.ActionsTaken);
        Assert.Equal(start, game.Log.Count);
        Assert.False(game.CanUndo);
    }

    [Fact]
    public void Ideas_and_gold_pay_for_an_advance_and_the_third_one_brings_an_event()
    {
        var game = Table();
        var start = game.Log.Count;
        Give(game, Resource.Ideas, 4);
        Give(game, Resource.Gold, 2);

        Assert.True(game.BuyAdvance(Advance.Storage, Paying((Resource.Ideas, 2))));
        Assert.True(game.BuyAdvance(Advance.Irrigation, Paying((Resource.Gold, 1), (Resource.Food, 1))));
        Assert.True(game.BuyAdvance(Advance.Husbandry, Paying((Resource.Ideas, 2))));

        Assert.Equal(Blue, game.EventDue);
        Assert.Equal(3, game.EventCubesLeft(Blue));
        Assert.Equal(start + 4, game.Log.Count);
        Assert.Null(game.Log[^1].Number);
        // the card drawn is seen to before anything else
        Assert.Equal(TurnRefusal.RaidPending, game.CheckBuyAdvance(Advance.Fishing));
        Assert.False(game.CanEndTurn);
        Assert.True(game.DismissEvent());
        Assert.Null(game.EventDue);
        Assert.Equal(TurnRefusal.NoActionsLeft, game.CheckBuyAdvance(Advance.Fishing));
        Assert.True(game.CanUndo);
    }

    [Fact]
    public void A_payment_has_to_meet_the_price()
    {
        var game = Table();
        Give(game, Resource.Gold, 1);

        Assert.False(game.BuyAdvance(Advance.Storage, Paying((Resource.Food, 1))));
        Assert.False(game.BuyAdvance(Advance.Storage, Paying((Resource.Food, 2), (Resource.Gold, 1))));
        Assert.False(game.BuyAdvance(Advance.Storage, Paying((Resource.Ideas, 2))));
        Assert.Equal(0, game.ActionsTaken);
    }

    [Fact]
    public void A_change_by_hand_forgets_the_way_back()
    {
        var game = Table();
        Assert.True(game.BuyAdvance(Advance.Storage, Paying((Resource.Food, 2))));

        Give(game, Resource.Wood, 1);

        Assert.False(game.CanUndo);
    }

    [Fact]
    public void Happiness_costs_a_mood_token_for_every_level_and_size()
    {
        var game = Table();
        Assert.True(game.SetMood(BlueCity, Mood.Angry));
        Give(game, Resource.MoodToken, 3);
        var levels = new Dictionary<HexCoord, int> { [BlueCity] = 2 };

        Assert.True(game.IncreaseHappiness(levels, Paying((Resource.MoodToken, 2))));

        Assert.Equal(Mood.Happy, game[BlueCity].Mood);
        Assert.Equal(1, game.Amount(Blue, Resource.MoodToken));
        Assert.Equal("Zwiększa szczęśliwość: M1", game.Log[^1].Text);
    }

    [Fact]
    public void A_settler_founds_a_city()
    {
        var game = Table();
        Assert.Equal(TurnRefusal.CityThere, game.CheckFoundCity(BlueCity));
        Assert.True(game.RemoveUnit(BlueCity, Blue, UnitType.Settler));
        Assert.True(game.AddUnit(East, Blue, UnitType.Settler));

        Assert.True(game.FoundCity(East));

        Assert.True(game[East].HasSettlement);
        Assert.Equal(Mood.None, game[East].Mood);
        Assert.Empty(game[East].Units);
        Assert.Equal("M2", game.CityName(East));
        Assert.Equal("Zakłada miasto M2", game.Log[^1].Text);
    }

    [Fact]
    public void A_city_collects_from_the_fields_around_it_and_tires()
    {
        var game = Table();
        Harvest[] picks = [new(Forest, Resource.Wood), new(Mountains, Resource.Ore)];

        Assert.Equal(2, game.Capacity(BlueCity));
        Assert.True(game.Collect(BlueCity, picks));
        Assert.Equal(Mood.Happy, game[BlueCity].Mood);
        Assert.True(game.Collect(BlueCity, picks));

        Assert.Equal(Mood.None, game[BlueCity].Mood);
        Assert.Equal((2, 2), (game.Amount(Blue, Resource.Wood), game.Amount(Blue, Resource.Ore)));
        Assert.Equal(1, game.Capacity(BlueCity));
        Assert.Equal("M1 · Zbiera surowce", game.Log[^1].Text);
    }

    [Fact]
    public void Collecting_takes_what_the_fields_give_and_no_more_than_the_city_can()
    {
        var game = Table();

        Assert.Empty(game.Yields(BlueCity, Sea));
        Assert.Equal(TurnRefusal.WrongField, game.CheckCollect(BlueCity, [new(Forest, Resource.Food)]));
        Assert.Equal(TurnRefusal.WrongField,
            game.CheckCollect(BlueCity, [new(Forest, Resource.Wood), new(Forest, Resource.Wood)]));
        Assert.Equal(TurnRefusal.TooMany, game.CheckCollect(BlueCity,
            [new(Forest, Resource.Wood), new(Mountains, Resource.Ore), new(East, Resource.Food)]));
        Learn(game, Blue, Advance.Fishing);
        Assert.Equal([Resource.Food], game.Yields(BlueCity, Sea));
    }

    [Fact]
    public void The_sea_of_a_port_gives_gold_before_anything_else()
    {
        var nextDoor = new HexCoord(0, 2);
        var game = Table(nextDoor);
        Learn(game, Blue, Advance.Fishing);
        // a city grows no bigger than there are cities
        Assert.True(game.ToggleCityElement(new(4, 1), CityElement.Settlement, Blue));
        Assert.True(game.ToggleCityElement(BlueCity, CityElement.Port, Blue));

        Assert.Equal([Resource.Gold, Resource.Food, Resource.MoodToken], game.Yields(BlueCity, nextDoor));
    }

    [Fact]
    public void Nothing_is_collected_that_there_is_no_room_for()
    {
        var game = Table();
        Harvest[] food = [new(East, Resource.Food)];
        Assert.Equal(2, game.Amount(Blue, Resource.Food));

        // two food is all there is room for without storage
        Assert.Equal(TurnRefusal.OverLimit, game.CheckCollect(BlueCity, food));
        Assert.False(game.Collect(BlueCity, food));

        Learn(game, Blue, Advance.Storage);
        Assert.True(game.Collect(BlueCity, food));
    }

    [Fact]
    public void An_ore_there_is_no_room_for_may_be_taken_as_gold()
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        game.Paint(Mountains, Terrain.Mountains);
        game.Paint(East, Terrain.Mountains);
        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        Assert.True(AcceptWithInfantry(game));
        game.Reveal(Mountains);
        game.Reveal(East);
        Assert.True(game.ChangeAmount(Blue, Resource.Ore, GameState.ResourceLimit - 1));
        Harvest[] ores = [new(Mountains, Resource.Ore), new(East, Resource.Ore)];

        Assert.Equal(TurnRefusal.OverLimit, game.CheckCollect(BlueCity, ores));
        Learn(game, Blue, Advance.Math, Advance.Metallurgy);
        Assert.Equal(TurnRefusal.OverLimit, game.CheckCollect(BlueCity, ores));

        Assert.True(game.Collect(BlueCity, ores, smelt: true));
        Assert.Equal((GameState.ResourceLimit, 1),
            (game.Amount(Blue, Resource.Ore), game.Amount(Blue, Resource.Gold)));
    }

    [Fact]
    public void An_angry_city_works_once_a_turn()
    {
        var game = Table();
        Assert.True(game.SetMood(BlueCity, Mood.Angry));

        Assert.True(game.Collect(BlueCity, [new(Forest, Resource.Wood)]));

        Assert.Equal(TurnRefusal.CityTired, game.CheckActivate(BlueCity));
    }

    [Fact]
    public void A_city_builds_for_food_ore_and_wood_once_it_may_grow()
    {
        var game = Table();
        Learn(game, Blue, Advance.Writing);
        Give(game, Resource.Ore, 1);
        Give(game, Resource.Wood, 1);
        var price = Paying((Resource.Food, 1), (Resource.Ore, 1), (Resource.Wood, 1));
        Assert.Equal(TurnRefusal.CannotBuild, game.CheckBuild(BlueCity, CityElement.Academy));
        Assert.True(game.ToggleCityElement(East, CityElement.Settlement, Blue));

        Assert.True(game.Build(BlueCity, CityElement.Academy, price));

        Assert.Equal(Blue, game[BlueCity].CityElements[CityElement.Academy]);
        Assert.Equal(2, game.Amount(Blue, Resource.Ideas));
        Assert.Equal("M1 · Wznosi: Akademia", game.Log[^1].Text);
    }

    [Fact]
    public void A_city_recruits_as_many_units_as_it_is_big()
    {
        var game = Table();
        Give(game, Resource.Gold, 2);
        var order = new RecruitOrder(new Dictionary<UnitType, int> { [UnitType.Settler] = 1, [UnitType.Infantry] = 1 });

        Assert.True(game.Recruit(BlueCity, order, Paying((Resource.Food, 2), (Resource.Gold, 2))));

        Assert.Equal(2, game[BlueCity].Units[(Blue, UnitType.Settler)]);
        Assert.Equal(2, game[BlueCity].Units[(Blue, UnitType.Infantry)]);
        Assert.Equal("M1 · Werbuje: {Settler}, {Infantry}", game.Log[^1].Text);
        Assert.Equal(TurnRefusal.TooMany, game.CheckRecruit(BlueCity, new(Group(UnitType.Settler, 3))));
    }

    [Fact]
    public void Three_groups_move_for_one_action()
    {
        var game = Table();
        var start = game.Log.Count;
        var next = new HexCoord(3, 2);
        Assert.Equal(TurnRefusal.NeedsTactics, game.CheckMove(BlueCity, East, Group(UnitType.Infantry)));

        Assert.True(game.Move(BlueCity, East, Group(UnitType.Settler)));

        // nothing has come to light, so it can still be taken back
        Assert.True(game.CanUndo);
        Assert.Equal((1, 2), (game.ActionsTaken, game.GroupsLeft));
        Assert.Equal(TurnRefusal.NoUnits, game.CheckMove(East, next, Group(UnitType.Settler)));

        Learn(game, Blue, Advance.Tactics);
        Assert.True(game.Move(BlueCity, Mountains, Group(UnitType.Infantry)));
        Assert.True(game.EndMove());

        Assert.Equal("Rusza: {Settler}; {Infantry}", Assert.Single(game.Log.Skip(start)).Text);
        // what went into the mountains stays there for the turn, and what moved before may move in a new action
        Assert.Equal(0, game.Movable(Mountains, UnitType.Infantry));
        Assert.Equal(1, game.Movable(East, UnitType.Settler));
    }

    [Fact]
    public void A_settler_does_not_move_in_on_an_enemy()
    {
        var game = Table();
        Assert.True(game.ToggleCityElement(East, CityElement.Settlement, Red));

        Assert.Equal(TurnRefusal.NeedsArmy, game.CheckMove(BlueCity, East, Group(UnitType.Settler)));
    }

    // Red's city gets an academy, and Blue the culture to reach it
    private static GameState WithAnAcademyToTake(int culture)
    {
        var game = Table();
        Assert.True(game.ToggleCityElement(new(6, 2), CityElement.Settlement, Red));
        Learn(game, Red, Advance.Writing);
        Assert.True(game.ToggleCityElement(RedCity, CityElement.Academy, Red));
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        Give(game, Resource.CultureToken, culture);
        return game;
    }

    [Fact]
    public void Influence_reaches_as_far_as_the_city_is_big_and_culture_lengthens_it()
    {
        var game = WithAnAcademyToTake(4);
        Assert.Equal(6, game.Distance(BlueCity, RedCity));
        Assert.Equal(TurnRefusal.TooFar, game.CheckInfluence(BlueCity, RedCity, CityElement.Academy));
        Give(game, Resource.CultureToken, 1);

        Assert.True(game.AttemptInfluence(BlueCity, RedCity, CityElement.Academy, new Dice(6)));

        Assert.Equal(Blue, game[RedCity].CityElements[CityElement.Academy]);
        Assert.Equal(0, game.Amount(Blue, Resource.CultureToken));
        Assert.Contains("sukces", game.Log[^1].Text);
        Assert.False(game.CanUndo);
        Assert.Equal(TurnRefusal.AlreadySucceeded,
            game.CheckInfluence(BlueCity, RedCity, CityElement.Academy));
    }

    [Fact]
    public void Philosophy_brings_an_idea_and_one_with_every_science_advance_after_it()
    {
        var game = Table();
        Learn(game, Blue, Advance.Writing);
        Give(game, Resource.Gold, 4);

        Assert.True(game.BuyAdvance(Advance.Philosophy, Paying((Resource.Gold, 2))));
        Assert.Equal(1, game.Amount(Blue, Resource.Ideas));
        Assert.True(game.BuyAdvance(Advance.Math, Paying((Resource.Gold, 2))));

        Assert.Equal(2, game.Amount(Blue, Resource.Ideas));
    }

    [Fact]
    public void Priesthood_gives_one_science_advance_a_turn_and_math_the_engineering_after_it()
    {
        var game = Table();
        Learn(game, Blue, Advance.Myths, Advance.Priesthood);
        Assert.Equal(Price.Free.Key, game.PriceOf(Advance.Math).Key);
        // as the board writes it on the advances not yet bought
        Assert.Equal(0, game.AdvanceUnits(Advance.Math));
        Assert.Equal(2, game.AdvanceUnits(Advance.Mining));

        Assert.True(game.BuyAdvance(Advance.Math, Paying()));

        Assert.Equal(GameState.AdvancePrice.Key, game.PriceOf(Advance.Astronomy).Key);
        Assert.Equal(Advance.Math, game.FreeBy(Advance.Engineering));
        Assert.Equal(0, game.AdvanceUnits(Advance.Engineering));
        Assert.True(game.BuyAdvance(Advance.Engineering, Paying()));
        Assert.Contains(game.Log, e => e.Text.Contains("kartę cudu"));
        Assert.Equal(StartingFood, game.Amount(Blue, Resource.Food));
    }

    [Fact]
    public void Free_education_turns_an_idea_into_a_mood_token_once_a_turn()
    {
        var game = Table();
        Learn(game, Blue, Advance.Writing, Advance.FreeEducation);
        Give(game, Resource.Ideas, 4);
        var mood = game.Amount(Blue, Resource.MoodToken);

        // nothing to exchange after food alone
        Assert.False(game.CanEducate(Advance.Storage, Paying((Resource.Food, 2))));
        Assert.True(game.BuyAdvance(Advance.Storage, Paying((Resource.Ideas, 2)), educate: Resource.Ideas));

        // one mood token comes with storage, the other from the exchange
        Assert.Equal(mood + 2, game.Amount(Blue, Resource.MoodToken));
        Assert.Equal(1, game.Amount(Blue, Resource.Ideas));
        Assert.False(game.CanEducate(Advance.Irrigation, Paying((Resource.Ideas, 1), (Resource.Food, 1))));
    }

    [Fact]
    public void Monuments_keep_others_off_a_city_with_a_wonder()
    {
        var game = WithAnAcademyToTake(7);
        Assert.True(game.ToggleCityElement(new(6, 4), CityElement.Settlement, Red));
        Learn(game, Red, Advance.Engineering, Advance.Arts, Advance.Monuments);
        Assert.True(game.SetMood(RedCity, Mood.Happy));
        Assert.True(game.ToggleWonder(RedCity, Wonder.Statue, Red));

        Assert.Equal(TurnRefusal.Guarded, game.CheckInfluence(BlueCity, RedCity, CityElement.Academy));
        Assert.Empty(game.InfluenceTargets(BlueCity));
    }

    [Fact]
    public void A_throw_short_of_success_can_be_paid_up()
    {
        var game = WithAnAcademyToTake(7);

        Assert.True(game.AttemptInfluence(BlueCity, RedCity, CityElement.Academy, new Dice(3)));
        Assert.Equal(Red, game[RedCity].CityElements[CityElement.Academy]);
        Assert.False(game.EndTurn());
        Assert.True(game.ResolveInfluence(true));

        Assert.Equal(Blue, game[RedCity].CityElements[CityElement.Academy]);
        Assert.Equal(0, game.Amount(Blue, Resource.CultureToken));
        Assert.Contains("dopłata 2 {CultureToken}, sukces", game.Log[^1].Text);
        Assert.Contains(new ResourceChange(Resource.CultureToken, -7), game.Log[^1].Changes);
    }

    [Fact]
    public void The_most_tokens_names_the_first_player_and_a_tie_goes_by_the_turn_order()
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        Assert.True(game.ToggleStartField(new(4, 2), PlayerColor.Yellow));
        Assert.True(AcceptWithInfantry(game));
        Assert.Equal(Blue, game.Chooser);

        // the first player is not among the two, so the first of them after that one
        Give(game, Resource.MoodToken, 1, Red);
        Give(game, Resource.CultureToken, 1, PlayerColor.Yellow);
        Assert.Equal(Red, game.Chooser);

        // all three level: the first player
        Give(game, Resource.CultureToken, 1, Blue);
        Assert.Equal(Blue, game.Chooser);

        Give(game, Resource.MoodToken, 1, PlayerColor.Yellow);
        Assert.Equal((PlayerColor.Yellow, 2), (game.Chooser, game.Tokens(PlayerColor.Yellow)));
    }

    [Fact]
    public void An_event_of_the_free_advance_holds_the_summary_until_it_is_seen_to()
    {
        var game = Table();
        Give(game, Resource.Ideas, 4);
        Assert.True(game.BuyAdvance(Advance.Storage, Paying((Resource.Ideas, 2))));
        Assert.True(game.BuyAdvance(Advance.Irrigation, Paying((Resource.Ideas, 2))));
        PassTurns(game, 6);

        Assert.True(game.TakeFreeAdvance(Advance.Fishing));

        Assert.Equal((Blue, SummaryStep.FreeAdvance), (game.CurrentPlayer, game.Step));
        Assert.False(game.SkipSummaryStep());
        Assert.False(game.CanContinueSummary);
        Assert.True(game.DismissEvent());
        Assert.True(game.ContinueSummary());
        Assert.Equal(Red, game.CurrentPlayer);
    }

    [Fact]
    public void The_only_city_of_a_player_cannot_be_burned()
    {
        var game = Table();
        PassTurns(game, 6);
        Assert.True(game.TakeFreeAdvance(Advance.Storage));
        Assert.True(game.TakeFreeAdvance(Advance.Fishing));

        // neither player has a city to spare, so neither is asked
        Assert.False(game.Raze(BlueCity));
        Assert.Equal(SummaryStep.FirstPlayer, game.Step);
    }

    [Fact]
    public void The_summary_gives_an_advance_to_everybody_and_names_who_starts_the_next_age()
    {
        var game = Table();
        Give(game, Resource.MoodToken, 1, Red);
        // a second city, so that there is one to burn
        Assert.True(game.ToggleCityElement(new HexCoord(3, 0), CityElement.Settlement, Blue));
        PassTurns(game, 6);

        // the free advance is received: there is no leaving it out
        Assert.False(game.SkipSummaryStep());
        Assert.True(game.TakeFreeAdvance(Advance.Storage));
        Assert.Equal(Red, game.CurrentPlayer);
        Assert.True(game.TakeFreeAdvance(Advance.Fishing));
        Assert.Equal(SummaryStep.RazeCity, game.Step);
        Assert.True(game.Raze(BlueCity));

        // Red has one city only and nobody has a government to change, so nobody is asked about either
        Assert.Equal(SummaryStep.FirstPlayer, game.Step);
        Assert.Equal(Red, game.CurrentPlayer);
        Assert.True(game.ChooseFirstPlayer(Red));

        Assert.Equal((2, 1, GameStage.Turns), (game.Age, game.Round, game.Stage));
        Assert.Equal([Red, Blue], game.TurnOrder);
        Assert.Equal(1, game.Amount(Blue, Resource.Gold));
    }

    [Fact]
    public void Between_ages_the_government_cubes_can_move_to_another_form()
    {
        var game = Table();
        Learn(game, Blue, Advance.Writing, Advance.Philosophy, Advance.Voting, Advance.SeparationOfPowers,
            Advance.Tactics, Advance.Draft);
        PassTurns(game, 6);
        Assert.True(game.TakeFreeAdvance(Advance.Storage));
        Assert.True(game.TakeFreeAdvance(Advance.Storage));

        Assert.Equal((SummaryStep.Government, Blue), (game.Step, game.CurrentPlayer));
        Assert.Equal([AdvanceGroup.Autocracy], game.GovernmentChoices());
        Assert.False(game.ChangeGovernment(AdvanceGroup.Autocracy, []));
        Assert.True(game.ChangeGovernment(AdvanceGroup.Autocracy, [Advance.Totalitarianism]));

        Assert.True(game.HasAdvance(Blue, Advance.Nationalism));
        Assert.True(game.HasAdvance(Blue, Advance.Totalitarianism));
        Assert.False(game.HasAdvance(Blue, Advance.Voting));
        Assert.Equal(SummaryStep.FirstPlayer, game.Step);
    }

    [Fact]
    public void A_player_left_without_a_city_ends_the_game_at_the_end_of_the_age()
    {
        var game = Table();
        Assert.True(game.ToggleCityElement(RedCity, CityElement.Settlement, PlayerColor.Barbarians));

        PassTurns(game, 6);

        Assert.Equal(GameStage.Over, game.Stage);
        Assert.Equal("Koniec gry: wygrywa Niebieski (2 pkt)", game.Log[^1].Text);
        Assert.Equal(2m, game.Points(Blue));
    }

    [Fact]
    public void A_game_that_is_over_is_the_winners_and_tells_what_every_point_is_for()
    {
        var game = Table();
        Assert.True(game.ToggleCityElement(RedCity, CityElement.Settlement, PlayerColor.Barbarians));
        // Red has nothing on the map but knows more than Blue has to show
        for (var advance = Advance.Farming; game.Points(Red) <= 2m; advance++)
        {
            game.ToggleAdvance(Red, advance);
        }

        PassTurns(game, 6);

        Assert.Equal(GameStage.Over, game.Stage);
        Assert.Equal(Red, game.CurrentPlayer);
        Assert.Equal([Red, Blue], game.Standings);
        Assert.Equal(
            [ScoreKind.Settlements, ScoreKind.Advances, ScoreKind.Objectives, ScoreKind.Wonders, ScoreKind.Events,
             ScoreKind.Leaders],
            game.Score(Red).Take(6).Select(part => part.Kind));
        Assert.All(game.TurnOrder, player =>
            Assert.Equal(game.Points(player), game.Score(player).Sum(part => part.Points)));
        Assert.Equal(0m, game.Score(Red).Single(part => part.Kind == ScoreKind.Settlements).Points);
        Assert.Equal(game.Points(Red), game.Score(Red).Single(part => part.Kind == ScoreKind.Advances).Points);
        Assert.Equal((1m, 1m), (game.Score(Blue).Single(part => part.Kind == ScoreKind.Settlements).Points,
            game.Score(Blue).Single(part => part.Kind == ScoreKind.Advances).Points));
    }

    [Theory]
    [InlineData(0, "0")]
    [InlineData(0.5, "0,5")]
    [InlineData(4, "4")]
    [InlineData(6.5, "6,5")]
    public void Points_of_a_finished_game_write_a_half_after_a_comma(double points, string written) =>
        Assert.Equal(written, Labels.Summed((decimal)points));

    [Fact]
    public void A_save_keeps_the_turn_the_log_and_the_names_of_the_cities()
    {
        var game = Table();
        Assert.True(game.EndTurn());
        Assert.True(game.BuyAdvance(Advance.Storage, Paying((Resource.Food, 2))));
        Assert.True(game.Move(RedCity, new(6, 2), Group(UnitType.Settler)));
        Assert.True(game.FoundCity(new(6, 2)));

        var loaded = GameSave.TryDeserialize(GameSave.Serialize(game));

        Assert.NotNull(loaded);
        Assert.Equal((1, 1, Red, 3), (loaded.Age, loaded.Round, loaded.CurrentPlayer, loaded.ActionsTaken));
        Assert.Equal(2, loaded.EventCubesLeft(Red));
        Assert.Equal(game.Log.Select(e => e.Text), loaded.Log.Select(e => e.Text));
        Assert.Equal(game.Log[0].Changes, loaded.Log[0].Changes);
        Assert.Equal("M2", loaded.CityName(new(6, 2)));
        Assert.Equal(game.GroupsLeft, loaded.GroupsLeft);
    }

    [Fact]
    public void A_save_keeps_what_a_turn_has_used_up()
    {
        var game = Table();
        Learn(game, Blue, Advance.Tactics);
        Assert.True(game.Collect(BlueCity, [new(Forest, Resource.Wood)]));
        Assert.True(game.Move(BlueCity, Mountains, Group(UnitType.Infantry)));

        var loaded = GameSave.TryDeserialize(GameSave.Serialize(game));

        Assert.NotNull(loaded);
        Assert.Equal(1, loaded.TimesActivated(BlueCity));
        Assert.Equal(0, loaded.Movable(Mountains, UnitType.Infantry));
        Assert.True(loaded.IsMoving);
    }
}
