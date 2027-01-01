using CoC.Game;

namespace CoC.Tests;

public class AbilityTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;

    private static readonly HexCoord BlueCity = new(1, 2);
    private static readonly HexCoord RedCity = new(7, 2);

    private static GameState Table()
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        Assert.True(game.AcceptMap());
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        return game;
    }

    [Fact]
    public void An_advance_used_once_a_turn_says_so()
    {
        var limited = Enum.GetValues<Ability>().Where(GameState.OncePerTurn)
            .Select(GameState.AdvanceOf).OfType<Advance>()
            // what is not a button of its own, marked on the player board just the same
            .Concat([Advance.Husbandry, Advance.PublicEducation, Advance.FreeEducation, Advance.Priesthood,
                Advance.StateReligion]);

        Assert.All(limited, advance => Assert.StartsWith("1×: ", Labels.Effect(advance)));
    }

    // leaves the player with exactly that many of the token
    private static Dictionary<Resource, int> Paying(Resource resource, int amount) => new() { [resource] = amount };

    // three turns' worth of actions, with nothing else changed
    private static void Spend(GameState game)
    {
        Set(game, Resource.Food, 1);
        Assert.True(game.Collect(BlueCity, [new(BlueCity, Resource.Food)]));
        Set(game, Resource.MoodToken, game.Amount(Blue, Resource.MoodToken) + 1);
        Assert.True(game.SetMood(BlueCity, Mood.None));
        Assert.True(game.IncreaseHappiness(new Dictionary<HexCoord, int> { [BlueCity] = 1 },
            Paying(Resource.MoodToken, 1)));
        Assert.True(game.BuyAdvance(Advance.Storage, Paying(Resource.Food, 2)));
        Assert.Equal(TurnRefusal.NoActionsLeft, game.CheckActivate(BlueCity));
    }

    [Fact]
    public void Taxes_are_an_action_that_takes_one_resource_for_every_city()
    {
        var game = Table();
        Assert.True(game.ToggleCityElement(new(4, 2), CityElement.Settlement, Blue));
        Learn(game, Advance.Bartering, Advance.Taxes);
        Set(game, Resource.MoodToken, 2);
        var wood = new Dictionary<Resource, int> { [Resource.Wood] = 1, [Resource.Ore] = 1 };

        Assert.Equal(TurnRefusal.TooMany, game.CheckTaxes(Paying(Resource.Wood, 3)));
        Assert.Equal(TurnRefusal.NothingChosen, game.CheckTaxes(Paying(Resource.Gold, 1)));
        Assert.True(game.Tax(wood));

        Assert.Equal((1, 1, 1, 1), (game.ActionsTaken, game.Amount(Blue, Resource.Wood),
            game.Amount(Blue, Resource.Ore), game.Amount(Blue, Resource.MoodToken)));
        Assert.Equal(TurnRefusal.AlreadyUsed, game.CheckTaxes(wood));
    }

    [Fact]
    public void With_a_currency_taxes_can_be_taken_in_gold()
    {
        var game = Table();
        Learn(game, Advance.Bartering, Advance.Taxes, Advance.Currency);
        Set(game, Resource.MoodToken, 1);

        Assert.True(game.Tax(Paying(Resource.Gold, 1)));

        Assert.Equal(1, game.Amount(Blue, Resource.Gold));
    }

    [Fact]
    public void Sport_cheers_one_city_up_for_culture()
    {
        var game = Table();
        Learn(game, Advance.Arts, Advance.Sports);
        Assert.True(game.SetMood(BlueCity, Mood.Angry));
        Set(game, Resource.CultureToken, 2);

        Assert.True(game.Sport(BlueCity, 2));

        Assert.Equal((Mood.Happy, 1, 0), (game[BlueCity].Mood, game.ActionsTaken,
            game.Amount(Blue, Resource.CultureToken)));
        Assert.Equal(TurnRefusal.TooMany, game.CheckSports(BlueCity, 1));
    }

    [Fact]
    public void Sanitation_takes_a_mood_token_for_a_settler()
    {
        var game = Table();
        Learn(game, Advance.Sanitation);
        Set(game, Resource.MoodToken, 1);
        var order = new RecruitOrder(new Dictionary<UnitType, int> { [UnitType.Settler] = 1 }, SettlerForMood: true);

        Assert.Equal(1, game.RecruitPrice(BlueCity, order).Total);
        Assert.True(game.Recruit(BlueCity, order, Paying(Resource.MoodToken, 1)));
        Assert.Equal(0, game.Amount(Blue, Resource.MoodToken));
    }

    [Fact]
    public void Medicine_gives_one_spent_resource_back_after_recruiting()
    {
        var game = Table();
        Learn(game, Advance.Math, Advance.Astronomy, Advance.Medicine);
        Set(game, Resource.Food, 2);
        var order = new RecruitOrder(new Dictionary<UnitType, int> { [UnitType.Settler] = 1 });

        Assert.True(game.Recruit(BlueCity, order, Paying(Resource.Food, 2), medicine: Resource.Food));

        Assert.Equal(1, game.Amount(Blue, Resource.Food));
    }

    [Fact]
    public void Public_education_brings_an_idea_from_a_city_with_an_academy_once_a_turn()
    {
        var game = Table();
        Assert.True(game.ToggleCityElement(new(4, 2), CityElement.Settlement, Blue));
        Learn(game, Advance.Writing, Advance.PublicEducation);
        Assert.True(game.ToggleCityElement(BlueCity, CityElement.Academy, Blue));
        var ideas = game.Amount(Blue, Resource.Ideas);
        Set(game, Resource.Food, 0);

        Assert.True(game.Collect(BlueCity, [new(BlueCity, Resource.Food)]));
        Assert.True(game.Collect(BlueCity, [new(BlueCity, Resource.Food)]));

        Assert.Equal(ideas + 1, game.Amount(Blue, Resource.Ideas));
    }

    [Fact]
    public void Civil_liberties_bring_mood_and_make_the_draft_dearer()
    {
        var game = Table();
        Learn(game, Advance.Writing, Advance.Philosophy, Advance.Voting, Advance.CivilLiberties, Advance.Tactics,
            Advance.Draft);
        var mood = game.Amount(Blue, Resource.MoodToken);

        Assert.True(game.UseAbility(Ability.CivilLiberties));

        Assert.Equal((mood + 3, 1), (game.Amount(Blue, Resource.MoodToken), game.ActionsTaken));
        var order = new RecruitOrder(new Dictionary<UnitType, int> { [UnitType.Infantry] = 1 }, InfantryForMood: true);
        Assert.Equal(2, game.RecruitPrice(BlueCity, order).Total);
    }

    [Fact]
    public void Voting_raises_a_mood_on_top_of_the_three_actions_for_a_token_more()
    {
        var game = Table();
        Learn(game, Advance.Writing, Advance.Philosophy, Advance.Voting);
        Spend(game);
        Assert.True(game.SetMood(BlueCity, Mood.None));
        Set(game, Resource.MoodToken, 2);
        var levels = new Dictionary<HexCoord, int> { [BlueCity] = 1 };

        Assert.Equal(TurnRefusal.NoActionsLeft, game.CheckHappiness(levels));
        Assert.Equal(2, game.HappinessPrice(levels, voting: true).Total);
        Assert.True(game.IncreaseHappiness(levels, Paying(Resource.MoodToken, 2), voting: true));

        Assert.Equal((Mood.Happy, 3, 0), (game[BlueCity].Mood, game.ActionsTaken,
            game.Amount(Blue, Resource.MoodToken)));
        Assert.True(game.Log[^1] is { Number: null, Extra: true });
    }

    [Fact]
    public void Free_economy_collects_on_top_and_as_the_only_collecting_of_the_turn()
    {
        var game = Table();
        Learn(game, Advance.Writing, Advance.Philosophy, Advance.Voting, Advance.FreeEconomy);
        Set(game, Resource.MoodToken, 2);
        Set(game, Resource.Food, 0);
        Harvest[] picks = [new(BlueCity, Resource.Food)];

        Assert.True(game.Collect(BlueCity, picks, freeEconomy: true));

        Assert.Equal((0, 1), (game.ActionsTaken, game.Amount(Blue, Resource.MoodToken)));
        Assert.Equal(TurnRefusal.OnlyCollect, game.CheckCollect(BlueCity, picks));
        Assert.Equal(TurnRefusal.AlreadyUsed, game.CheckUse(Ability.FreeEconomy));
        Assert.True(game.EndTurn());
        Assert.True(game.EndTurn());
        Assert.True(game.Collect(BlueCity, picks));
        Assert.Equal(TurnRefusal.OnlyCollect, game.CheckUse(Ability.FreeEconomy));
    }

    [Fact]
    public void Theatre_swaps_one_token_for_the_other_once_a_turn()
    {
        var game = Table();
        Learn(game, Advance.Arts, Advance.Theatre);
        Set(game, Resource.MoodToken, 1);
        Set(game, Resource.CultureToken, 0);

        Assert.False(game.UseAbility(Ability.Theatre, Resource.CultureToken));
        Assert.True(game.UseAbility(Ability.Theatre, Resource.MoodToken));

        Assert.Equal((0, 1, 0), (game.Amount(Blue, Resource.MoodToken), game.Amount(Blue, Resource.CultureToken),
            game.ActionsTaken));
        Assert.Equal(TurnRefusal.AlreadyUsed, game.CheckUse(Ability.Theatre));
        Assert.True(game.Undo());
        Assert.Equal(TurnRefusal.None, game.CheckUse(Ability.Theatre));
    }

    [Fact]
    public void Bartering_gives_for_a_card_thrown_away()
    {
        var game = Table();
        Learn(game, Advance.Bartering);

        Assert.True(game.UseAbility(Ability.Bartering, Resource.Gold));

        Assert.Equal(1, game.Amount(Blue, Resource.Gold));
        Assert.False(game.UseAbility(Ability.Bartering, Resource.Gold));
    }

    // a hand of one card of each kind for whoever asks, drawn from no deck
    private sealed class OneOfEach : ICardSource
    {
        public static readonly Card Action = new("A1", CardKind.Action);
        public static readonly Card Objective = new("O1", CardKind.Objective);

        public IReadOnlyList<Card> Hand(PlayerColor color) => [Action, Objective];

        public Card? Draw(PlayerColor color, CardKind kind, IReadOnlyCollection<string> held) => null;
    }

    [Fact]
    public void With_a_deck_bartering_takes_any_card_from_the_hand()
    {
        var game = Table();
        game.Cards = new OneOfEach();
        Learn(game, Advance.Bartering);
        List<string> Hand() => [.. game.InHand(Blue, game.Cards!.Hand(Blue)).Select(card => card.Id)];

        // one has to be pointed out
        Assert.False(game.UseAbility(Ability.Bartering, Resource.Gold));
        Assert.True(game.UseAbility(Ability.Bartering, Resource.Gold, OneOfEach.Objective));

        Assert.Equal(["A1"], Hand());
        Assert.Equal(1, game.Amount(Blue, Resource.Gold));
        // the move taken back gives the card back
        Assert.True(game.Undo());
        Assert.Equal(["A1", "O1"], Hand());
        Assert.Equal(0, game.Amount(Blue, Resource.Gold));
    }

    [Fact]
    public void Without_a_card_to_give_bartering_is_refused()
    {
        var game = Table();
        game.Cards = new OneOfEach();
        Learn(game, Advance.Bartering);
        Assert.True(game.UseAbility(Ability.Bartering, Resource.Gold, OneOfEach.Action));
        Assert.True(game.EndTurn());
        while (game.CurrentPlayer != Blue)
        {
            Assert.True(game.EndTurn());
        }

        Assert.True(game.UseAbility(Ability.Bartering, Resource.Gold, OneOfEach.Objective));
        Assert.True(game.EndTurn());

        // the cards are gone when the turn comes round again
        while (game.CurrentPlayer != Blue)
        {
            Assert.True(game.EndTurn());
        }

        Assert.Equal(TurnRefusal.NoCard, game.CheckUse(Ability.Bartering));
    }

    [Fact]
    public void Absolute_power_buys_a_fourth_action()
    {
        var game = Table();
        Learn(game, Advance.Tactics, Advance.Draft, Advance.Nationalism, Advance.AbsolutePower);
        Spend(game);
        Set(game, Resource.MoodToken, 2);

        Assert.True(game.UseAbility(Ability.AbsolutePower));

        Assert.Equal((4, 3, 0), (game.ActionLimit, game.ActionsTaken, game.Amount(Blue, Resource.MoodToken)));
        Assert.Equal(TurnRefusal.None, game.CheckActivate(BlueCity));
        Assert.True(game.EndTurn());
        Assert.Equal(3, game.ActionLimit);
    }

    [Fact]
    public void Forced_labor_makes_angry_cities_work_like_neutral_ones_for_a_turn()
    {
        var game = Table();
        Assert.True(game.ToggleCityElement(new(4, 2), CityElement.Settlement, Blue));
        Assert.True(game.ToggleCityElement(new(5, 2), CityElement.Settlement, Blue));
        Learn(game, Advance.Tactics, Advance.Draft, Advance.Nationalism, Advance.ForcedLabor, Advance.Myths);
        Assert.True(game.ToggleCityElement(BlueCity, CityElement.Temple, Blue));
        Assert.True(game.ToggleCityElement(BlueCity, CityElement.Fortress, Blue));
        Set(game, Resource.MoodToken, 1);
        Assert.Equal(TurnRefusal.NoAngryCity, game.CheckUse(Ability.ForcedLabor));
        Assert.True(game.SetMood(BlueCity, Mood.Angry));
        Assert.Equal(1, game.Capacity(BlueCity));

        Assert.True(game.UseAbility(Ability.ForcedLabor));

        Assert.Equal(3, game.Capacity(BlueCity));
        Assert.NotEqual(TurnRefusal.AngryCity, game.CheckBuild(BlueCity, CityElement.Academy));
    }

    [Fact]
    public void The_great_statue_buys_an_action_with_an_objective_card()
    {
        var game = Table();
        Assert.True(game.ToggleCityElement(new(4, 2), CityElement.Settlement, Blue));
        Learn(game, Advance.Engineering, Advance.Arts, Advance.Monuments);
        Assert.False(game.Has(Ability.Statue));
        Assert.True(game.ToggleWonder(BlueCity, Wonder.Statue, Blue));

        Assert.True(game.UseAbility(Ability.Statue));

        Assert.Equal(4, game.ActionLimit);
    }

    [Fact]
    public void An_extra_action_with_nothing_to_be_used_on_is_not_offered()
    {
        var game = Table();
        Learn(game, Advance.Writing, Advance.Philosophy, Advance.Voting, Advance.Arts, Advance.Sports);
        Assert.True(game.SetMood(BlueCity, Mood.Happy));
        Set(game, Resource.CultureToken, 7);
        Set(game, Resource.MoodToken, 7);

        // no building of another within reach, and no city left to cheer
        Assert.Equal(TurnRefusal.NothingToInfluence, game.CheckUse(Ability.Arts));
        Assert.Equal(TurnRefusal.NothingToCheer, game.CheckUse(Ability.Voting));
        Assert.Equal(TurnRefusal.NothingToCheer, game.CheckUse(Ability.Sports));

        Assert.True(game.ToggleCityElement(new(4, 2), CityElement.Settlement, Red));
        Assert.True(game.ToggleAdvance(Red, Advance.Writing));
        Assert.True(game.ToggleCityElement(RedCity, CityElement.Academy, Red));
        Assert.True(game.SetMood(BlueCity, Mood.Angry));

        Assert.Equal(TurnRefusal.None, game.CheckUse(Ability.Arts));
        Assert.Equal(TurnRefusal.None, game.CheckUse(Ability.Voting));
        Assert.Equal(TurnRefusal.None, game.CheckUse(Ability.Sports));
    }

    [Fact]
    public void Arts_spread_culture_on_top_of_the_three_actions_once_a_turn()
    {
        var game = Table();
        Assert.True(game.ToggleCityElement(new(4, 2), CityElement.Settlement, Red));
        Assert.True(game.ToggleAdvance(Red, Advance.Writing));
        Assert.True(game.ToggleCityElement(RedCity, CityElement.Academy, Red));
        Learn(game, Advance.Arts);
        Spend(game);
        Set(game, Resource.CultureToken, 7);

        // five steps beyond the city's one, and one token for the ability
        Assert.Equal(TurnRefusal.None, game.CheckInfluence(BlueCity, RedCity, CityElement.Academy, arts: true));
        Assert.Contains(RedCity, game.InfluenceTargets(BlueCity, arts: true));
        Assert.True(game.AttemptInfluence(BlueCity, RedCity, CityElement.Academy, new Dice(4), arts: true));
        Assert.Equal(1, game.Amount(Blue, Resource.CultureToken));
        Assert.True(game.ResolveInfluence(true));

        Assert.Equal(Blue, game[RedCity].CityElements[CityElement.Academy]);
        Assert.Equal((3, 0), (game.ActionsTaken, game.Amount(Blue, Resource.CultureToken)));
        Assert.Contains("dopłata 1 {CultureToken}, sukces", game.Log[^1].Text);
        Assert.Equal(TurnRefusal.AlreadyUsed, game.CheckUse(Ability.Arts));
    }

    [Fact]
    public void The_flow_takes_an_extra_action_and_lets_it_go()
    {
        var game = Table();
        Learn(game, Advance.Writing, Advance.Philosophy, Advance.Voting);
        var flow = new ActionFlow(game);

        flow.ChooseAbility(Ability.Voting);
        Assert.Equal((TurnAction.Happiness, Ability.Voting), (flow.Action, flow.Extra));
        flow.ChooseAbility(Ability.Voting);

        Assert.Null(flow.Action);
        Assert.Null(flow.Extra);
    }

    [Fact]
    public void Dogma_leaves_two_ideas_and_gives_an_advance_of_theocracy_with_a_new_temple()
    {
        var game = Table();
        Assert.True(game.ToggleCityElement(new(4, 2), CityElement.Settlement, Blue));
        Learn(game, Advance.Myths, Advance.StateReligion);
        Set(game, Resource.Ideas, 5);
        Set(game, Resource.Food, 2);
        Set(game, Resource.Ore, 1);
        Set(game, Resource.Wood, 1);
        Assert.True(game.BuyAdvance(Advance.Dogma, Paying(Resource.Food, 2)));
        Assert.Equal(2, game.Amount(Blue, Resource.Ideas));
        Assert.Equal(2, game.Limit(Blue, Resource.Ideas));
        var cubes = game.EventCubesLeft(Blue);

        Assert.True(game.Build(BlueCity, CityElement.Temple,
            new Dictionary<Resource, int> { [Resource.Ore] = 1, [Resource.Wood] = 1 }));

        Assert.Equal([Advance.Devotion, Advance.Conversion, Advance.Fanaticism], game.DogmaChoices());
        Assert.False(game.EndTurn());
        Assert.True(game.TakeDogmaAdvance(Advance.Conversion));
        Assert.True(game.HasAdvance(Blue, Advance.Conversion));
        Assert.Empty(game.DogmaChoices());
        Assert.NotEqual(cubes, game.EventCubesLeft(Blue));
        Assert.True(game.EndTurn());
    }

    [Fact]
    public void The_advance_a_temple_gives_can_be_picked_on_the_board()
    {
        var game = Table();
        Assert.True(game.ToggleCityElement(new(4, 2), CityElement.Settlement, Blue));
        Learn(game, Advance.Myths, Advance.StateReligion, Advance.Dogma);
        Set(game, Resource.Ore, 1);
        Set(game, Resource.Wood, 1);
        Assert.True(game.Build(BlueCity, CityElement.Temple,
            new Dictionary<Resource, int> { [Resource.Ore] = 1, [Resource.Wood] = 1 }));
        var flow = new ActionFlow(game);

        Assert.True(flow.PicksAdvance(Blue));
        var offer = flow.AdvanceOffer(Blue)!;
        Assert.Equal(TurnRefusal.None, offer(Advance.Conversion));
        Assert.Equal(TurnRefusal.AlreadyOwned, offer(Advance.Dogma));
        Assert.Equal(TurnRefusal.NotDogma, offer(Advance.Arts));
        Assert.Null(flow.AdvanceCosts(Blue));

        // an action chosen meanwhile has the board to itself
        flow.Choose(TurnAction.Move);
        Assert.False(flow.PicksAdvance(Blue));
        flow.Reset();

        flow.PickFromBoard(Advance.Conversion);
        Assert.True(game.HasAdvance(Blue, Advance.Conversion));
        Assert.False(flow.PicksAdvance(Blue));
    }

    [Fact]
    public void Abilities_used_in_a_turn_are_kept_with_the_save()
    {
        var game = Table();
        Learn(game, Advance.Bartering, Advance.Writing);
        Assert.True(game.UseAbility(Ability.Bartering, Resource.Gold));

        var loaded = GameSave.TryDeserialize(GameSave.Serialize(game))!;

        Assert.Equal(TurnRefusal.AlreadyUsed, loaded.CheckUse(Ability.Bartering));
        Assert.True(loaded.Log[^1].Extra);
    }

    private sealed class Dice(int face) : Random
    {
        public override int Next(int minValue, int maxValue) => face;
    }
}
