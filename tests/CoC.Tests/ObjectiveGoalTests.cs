using CoC.Game;

namespace CoC.Tests;

/// <summary>The goals that came with the whole deck of objectives, one or two of every way of meeting them.</summary>
public partial class ObjectiveGoalTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;

    private static readonly HexCoord BlueCity = new(1, 2);
    private static readonly HexCoord RedCity = new(7, 2);
    private static readonly HexCoord East = new(2, 2);

    // a card of one goal: the other half of it asks for what no test here does
    private static Card Objective(ObjectiveGoal goal, string id = "O1") =>
        new(id, CardKind.Objective, goal.ToString()) { BottomName = "-", Goal = goal, BottomGoal = goal };

    private sealed class Hands : ICardSource
    {
        private readonly Dictionary<PlayerColor, List<Card>> _cards = [];

        public void Give(PlayerColor color, params Card[] cards) => _cards[color] = [.. cards];

        public IReadOnlyList<Card> Hand(PlayerColor color) => _cards.GetValueOrDefault(color) ?? [];

        public Card? Draw(PlayerColor color, CardKind kind, IReadOnlyCollection<string> held) => null;
    }

    // every die shows the infantry's six
    private sealed class Sixes : Random
    {
        public override int Next(int minValue, int maxValue) => 10;
    }

    // Blue to move; the bottom row is sea, and Blue's city starts with nobody in it
    private static (GameState Game, Hands Hands) Table()
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, hex.Coord.Row == 4 ? Terrain.Water : Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        Assert.True(AcceptWithInfantry(game));
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        Learn(game, Blue, Advance.Tactics);
        Assert.True(game.RemoveUnit(BlueCity, Blue, UnitType.Settler));
        Assert.True(game.RemoveUnit(BlueCity, Blue, UnitType.Infantry));
        var hands = new Hands();
        game.Cards = hands;
        return (game, hands);
    }

    private static void Have(GameState game, Resource resource, int amount) =>
        Assert.True(game.ChangeAmount(Blue, resource, amount - game.Amount(Blue, resource)));

    private static void EndAge(GameState game)
    {
        for (var turn = 0; turn < 6; turn++)
        {
            Assert.True(game.EndTurn());
        }
    }

    private static bool Met(GameState game, PlayerColor color, ObjectiveGoal goal) =>
        game.Achieved.Any(done => done.Player == color && done.Goal == goal);

    private static Dictionary<UnitType, int> Group(int infantry) => new() { [UnitType.Infantry] = infantry };

    [Fact]
    public void A_goal_the_status_phase_would_find_met_is_said_to_wait_for_it()
    {
        var (game, hands) = Table();
        var card = new Card("O1", CardKind.Objective, "Spichlerz")
        {
            BottomName = "Żeglarz", Goal = ObjectiveGoal.Granary, BottomGoal = ObjectiveGoal.Sailor,
        };
        hands.Give(Blue, card);
        Assert.Null(game.Awaiting(Blue, card, lower: false));

        Learn(game, Blue, Advance.Storage);
        Have(game, Resource.Food, 5);

        Assert.Equal("Spełnione teraz – w Fazie Podsumowania za 2 × Żywność",
            game.Awaiting(Blue, card, lower: false));
        Assert.Null(game.Awaiting(Blue, card, lower: true));

        // once the status phase is there, nothing waits for it any more
        EndAge(game);
        Assert.Null(game.Awaiting(Blue, card, lower: false));
    }

    [Fact]
    public void Of_two_goals_that_exclude_each_other_the_hint_says_only_one_counts()
    {
        var (game, hands) = Table();
        var (ready, mighty) = (Objective(ObjectiveGoal.ArmyInReadiness), Objective(ObjectiveGoal.MilitaryMight, "O2"));
        hands.Give(Blue, ready, mighty);
        HexCoord[] cities = [BlueCity, new(3, 0), new(5, 0), new(7, 0)];
        foreach (var city in cities.Skip(1))
        {
            Assert.True(game.ToggleCityElement(city, CityElement.Settlement, Blue));
        }

        foreach (var city in cities)
        {
            for (var unit = 0; unit < 3; unit++)
            {
                Assert.True(game.AddUnit(city, Blue, UnitType.Infantry));
            }
        }

        Assert.Contains("z celem „MilitaryMight”", game.Awaiting(Blue, ready, lower: false));
        Assert.Contains("z celem „ArmyInReadiness”", game.Awaiting(Blue, mighty, lower: false));
    }

    // a card of the governments, as there are two, each with its own other half
    private static Card Governing(string id, ObjectiveGoal other) =>
        new(id, CardKind.Objective, "Rządy")
        {
            BottomName = other.ToString(), Goal = ObjectiveGoal.Government, BottomGoal = other,
        };

    // democracy, whole
    private static void Govern(GameState game) =>
        Learn(game, Blue, Advance.Writing, Advance.Philosophy, Advance.Voting, Advance.SeparationOfPowers,
            Advance.CivilLiberties, Advance.FreeEconomy);

    [Fact]
    public void Of_two_cards_with_one_goal_the_player_says_which_takes_it()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Governing("O24", ObjectiveGoal.Assimilator), Governing("O25", ObjectiveGoal.Aggressor));
        Govern(game);

        EndAge(game);

        Assert.Equal((SummaryStep.Objectives, Blue), (game.Step, game.CurrentPlayer));
        Assert.Empty(game.Achieved);
        Assert.True(game.ChoosesCard);
        Assert.Equal(["O24", "O25"], game.ObjectiveChoices().Select(card => card.Id));

        Assert.True(game.ChooseObjective("O25"));

        Assert.Equal(new Achieved(Blue, "O25", ObjectiveGoal.Government), Assert.Single(game.Achieved));
        Assert.Equal(SummaryStep.FreeAdvance, game.Step);
    }

    [Fact]
    public void A_card_whose_other_half_is_met_is_left_for_it_without_a_question()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Governing("O24", ObjectiveGoal.Enlightened), Governing("O25", ObjectiveGoal.Aggressor));
        Govern(game);
        Learn(game, Blue, Advance.PublicEducation, Advance.FreeEducation);

        EndAge(game);

        Assert.Empty(game.ObjectiveChoices());
        Assert.Equal(
            [("O24", ObjectiveGoal.Enlightened), ("O25", ObjectiveGoal.Government)],
            game.Achieved.Select(done => (done.Id, done.Goal)).Order());
    }

    [Fact]
    public void The_administration_gives_a_used_card_back_and_takes_another_by_hand()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Governing("O24", ObjectiveGoal.Assimilator), Governing("O25", ObjectiveGoal.Aggressor));
        Govern(game);
        EndAge(game);
        Assert.True(game.ChooseObjective("O25"));

        Assert.True(game.ReturnObjective(Blue, "O25"));
        Assert.False(game.ReturnObjective(Blue, "O25"));
        Assert.Empty(game.Achieved);
        Assert.True(game.CompleteObjective(Blue, "O24", lower: false));

        Assert.Equal(new Achieved(Blue, "O24", ObjectiveGoal.Government), Assert.Single(game.Achieved));
        Assert.False(game.CompleteObjective(Blue, "O24", lower: true));
    }

    [Fact]
    public void A_choice_settled_by_hand_moves_the_status_phase_on()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Governing("O24", ObjectiveGoal.Assimilator), Governing("O25", ObjectiveGoal.Aggressor));
        Govern(game);
        EndAge(game);

        Assert.True(game.CompleteObjective(Blue, "O24", lower: false));

        Assert.Equal(SummaryStep.FreeAdvance, game.Step);
    }

    [Fact]
    public void A_paid_goal_given_back_gives_back_its_price()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Objective(ObjectiveGoal.Ideas));
        Have(game, Resource.Ideas, 5);
        EndAge(game);
        var (card, _, cost) = Assert.Single(game.PaidOffers());
        Assert.True(game.AnswerPaidGoal(card.Id, cost, true));

        Assert.True(game.ReturnObjective(Blue, card.Id));
        Assert.Equal(5, game.Amount(Blue, Resource.Ideas));

        Have(game, Resource.Ideas, 1);
        Assert.NotNull(game.WhyNotComplete(Blue, card, lower: false));
        Assert.False(game.CompleteObjective(Blue, card.Id, lower: false));
    }

    [Fact]
    public void A_goal_that_is_paid_for_takes_two_of_the_resource()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Objective(ObjectiveGoal.Ideas));
        Have(game, Resource.Ideas, 5);

        EndAge(game);

        // nothing is paid without a yes
        Assert.Equal((SummaryStep.Objectives, Blue), (game.Step, game.CurrentPlayer));
        Assert.False(Met(game, Blue, ObjectiveGoal.Ideas));
        var (card, _, cost) = Assert.Single(game.PaidOffers());
        Assert.True(game.AnswerPaidGoal(card.Id, cost, true));

        Assert.True(Met(game, Blue, ObjectiveGoal.Ideas));
        Assert.Equal(3, game.Amount(Blue, Resource.Ideas));
        Assert.Equal(SummaryStep.FreeAdvance, game.Step);
    }

    [Theory]
    [InlineData(BotKind.Quick)]
    [InlineData(BotKind.Thinking)]
    [InlineData(BotKind.Court)]
    public void Every_bot_pays_for_a_goal_it_meets(BotKind kind)
    {
        var (game, hands) = Table();
        hands.Give(Blue, Objective(ObjectiveGoal.Ideas));
        Have(game, Resource.Ideas, 5);
        EndAge(game);
        Assert.Single(game.PaidOffers());

        var random = new Random(1);
        var brain = BotBrains.Create(kind);
        var made = brain.Order(game, Blue, BotMoves.For(game, Blue, random), random)
            .FirstOrDefault(move => move.Run(game, random));

        Assert.NotNull(made);
        Assert.True(Met(game, Blue, ObjectiveGoal.Ideas), $"it chose {made}");
    }

    [Fact]
    public void A_paid_goal_turned_down_costs_nothing_and_is_asked_about_again_next_age()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Objective(ObjectiveGoal.Ideas));
        Have(game, Resource.Ideas, 5);
        EndAge(game);

        var (card, _, cost) = Assert.Single(game.PaidOffers());
        Assert.True(game.AnswerPaidGoal(card.Id, cost, false));

        Assert.False(Met(game, Blue, ObjectiveGoal.Ideas));
        Assert.Equal(5, game.Amount(Blue, Resource.Ideas));
        Assert.Empty(game.PaidOffers());
        Assert.Equal(SummaryStep.FreeAdvance, game.Step);
    }

    [Fact]
    public void A_card_met_both_ways_is_not_paid_for()
    {
        var (game, hands) = Table();
        hands.Give(Blue, new Card("O14", CardKind.Objective, "-")
        {
            BottomName = "-", Goal = ObjectiveGoal.Granary, BottomGoal = ObjectiveGoal.ArmyInReadiness,
        });
        Learn(game, Blue, Advance.Storage);
        Have(game, Resource.Food, 5);
        foreach (var city in new HexCoord[] { new(3, 0), new(5, 0), new(7, 0) })
        {
            Assert.True(game.ToggleCityElement(city, CityElement.Settlement, Blue));
            Assert.True(game.AddUnit(city, Blue, UnitType.Infantry));
        }

        Assert.True(game.AddUnit(BlueCity, Blue, UnitType.Infantry));

        EndAge(game);

        Assert.True(Met(game, Blue, ObjectiveGoal.ArmyInReadiness));
        Assert.False(Met(game, Blue, ObjectiveGoal.Granary));
        Assert.Equal(5, game.Amount(Blue, Resource.Food));
    }

    [Fact]
    public void Four_ideas_pay_for_nothing()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Objective(ObjectiveGoal.Ideas));
        Have(game, Resource.Ideas, 4);

        EndAge(game);

        Assert.Empty(game.Achieved);
        Assert.Equal(4, game.Amount(Blue, Resource.Ideas));
    }

    // these goals show no progress until a building stands, so the bot would never set out towards them
    [Theory]
    [InlineData(ObjectiveGoal.Educated, Advance.Writing)]
    [InlineData(ObjectiveGoal.Government, Advance.Draft)] // autocracy asks for it; Tactics, before it, is held here
    public void The_thinking_bot_sees_a_way_to_a_goal_in_the_advance_that_opens_it(ObjectiveGoal goal, Advance opening)
    {
        var (game, hands) = Table();
        hands.Give(Blue, Objective(goal));
        var parts = new double[ThinkingBrain.Features];
        ThinkingBrain.Weigh(game, Blue, parts);
        var before = parts[(int)ThinkingBrain.Feature.ObjectiveOpen];

        Learn(game, Blue, opening);
        ThinkingBrain.Weigh(game, Blue, parts);

        Assert.True(parts[(int)ThinkingBrain.Feature.ObjectiveOpen] > before);
    }

    [Fact]
    public void Having_more_of_a_building_than_the_others_counts_at_the_end_of_the_age()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Objective(ObjectiveGoal.Educated));
        hands.Give(Red, Objective(ObjectiveGoal.Religious, "O2"));
        // a city holds as many elements as its owner has settlements
        Assert.True(game.ToggleCityElement(new(3, 0), CityElement.Settlement, Blue));
        Learn(game, Blue, CityElement.Academy.Requirement()!.Value);
        Assert.True(game.ToggleCityElement(BlueCity, CityElement.Academy, Blue));

        EndAge(game);

        Assert.True(Met(game, Blue, ObjectiveGoal.Educated));
        Assert.False(Met(game, Red, ObjectiveGoal.Religious));
    }

    [Fact]
    public void A_city_far_from_home_is_a_new_founders_at_once_and_a_colony_only_later()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Objective(ObjectiveGoal.NewFounder), Objective(ObjectiveGoal.Colony, "O2"));
        var far = new HexCoord(6, 0);
        Put(game, far, Blue, UnitType.Settler);

        Assert.True(game.FoundCity(far));

        Assert.True(Met(game, Blue, ObjectiveGoal.NewFounder));
        EndAge(game);
        Assert.False(Met(game, Blue, ObjectiveGoal.Colony));
    }

    [Fact]
    public void Three_units_fallen_in_one_battle_make_a_warlord_of_both_sides()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Objective(ObjectiveGoal.Warlord));
        hands.Give(Red, Objective(ObjectiveGoal.Warlord, "O2"));
        Put(game, BlueCity, Blue, UnitType.Infantry, 3);
        Put(game, East, Red, UnitType.Infantry, 3);

        Assert.True(game.Move(BlueCity, East, Group(3)));
        Assert.True(game.ThrowDice(new Sixes()));

        Assert.True(Met(game, Blue, ObjectiveGoal.Warlord));
        Assert.True(Met(game, Red, ObjectiveGoal.Warlord));
    }

    [Fact]
    public void A_big_battle_won_by_the_attacker_meets_what_it_should()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Objective(ObjectiveGoal.GreatBattle), Objective(ObjectiveGoal.Aggressor, "O2"),
            Objective(ObjectiveGoal.AgainstTheOdds, "O3"));
        Put(game, BlueCity, Blue, UnitType.Infantry, 4);
        Put(game, East, Red, UnitType.Infantry, 2);

        Assert.True(game.Move(BlueCity, East, Group(4)));
        Assert.True(game.ThrowDice(new Sixes()));

        Assert.True(Met(game, Blue, ObjectiveGoal.GreatBattle));
        Assert.True(Met(game, Blue, ObjectiveGoal.Aggressor));
        Assert.False(Met(game, Blue, ObjectiveGoal.AgainstTheOdds));
    }

    [Fact]
    public void A_defended_city_taken_makes_a_conqueror()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Objective(ObjectiveGoal.Conqueror));
        var city = new HexCoord(3, 2);
        Assert.True(game.ToggleCityElement(city, CityElement.Settlement, Red));
        Put(game, city, Red, UnitType.Infantry);
        Put(game, East, Blue, UnitType.Infantry, 3);

        Assert.True(game.Move(East, city, Group(3)));
        Assert.True(game.ThrowDice(new Sixes()));

        Assert.True(Met(game, Blue, ObjectiveGoal.Conqueror));
    }

    [Fact]
    public void Two_battles_in_one_turn_by_two_armies_are_warmongering()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Objective(ObjectiveGoal.Warmonger));
        var (north, south) = (new HexCoord(3, 0), new HexCoord(3, 3));
        Put(game, new(2, 0), Blue, UnitType.Infantry, 2);
        Put(game, new(2, 3), Blue, UnitType.Infantry, 2);
        Put(game, north, Red, UnitType.Infantry);
        Put(game, south, Red, UnitType.Infantry);

        Assert.True(game.Move(new(2, 0), north, Group(2)));
        Assert.True(game.ThrowDice(new Sixes()));
        Assert.Empty(game.Achieved);
        Assert.True(game.Move(new(2, 3), south, Group(2)));
        Assert.True(game.ThrowDice(new Sixes()));

        Assert.True(Met(game, Blue, ObjectiveGoal.Warmonger));
    }
}

/// <summary>The thinking bot takes a goal offered for its price.</summary>
public partial class ObjectiveGoalTests
{
    [Fact]
    public void The_thinking_bot_pays_for_a_goal_it_is_offered()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Objective(ObjectiveGoal.Timber));
        Have(game, Resource.Wood, 5);
        EndAge(game);
        Assert.Single(game.PaidOffers());
        var brain = new ThinkingBrain();

        var first = brain.Order(game, Blue, BotMoves.For(game, Blue, new Random(1)), new Random(1)).First();
        Assert.True(first.Run(game, new Random(1)));

        Assert.True(Met(game, Blue, ObjectiveGoal.Timber));
    }
}
