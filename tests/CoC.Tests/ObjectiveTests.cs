using CoC.Game;

namespace CoC.Tests;

public class ObjectiveTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;

    private static readonly HexCoord BlueCity = new(1, 2);
    private static readonly HexCoord RedCity = new(7, 2);
    private static readonly HexCoord East = new(2, 2);
    private static readonly HexCoord Coast = new(6, 3);

    private static readonly Card Supplied = Objective("O10", "Dobrze Zaopatrzony", "Desant z Morza",
        ObjectiveGoal.WellSupplied, ObjectiveGoal.SeaLanding);

    private static readonly Card Merchant = Objective("O21", "Kupiec", "Maruder",
        ObjectiveGoal.Merchant, ObjectiveGoal.Marauder);

    private static readonly Card Trader = Objective("O28", "Handlarz", "Bunt",
        ObjectiveGoal.Trader, ObjectiveGoal.Revolt);

    private static readonly Card SeaRoutes = Objective("O29", "Szlaki Morskie", "Despotyczny",
        ObjectiveGoal.SeaRoutes, ObjectiveGoal.Despotic);

    private static readonly Card Migration = Objective("O37", "Wielka Migracja", "Stratowanie",
        ObjectiveGoal.Migration, ObjectiveGoal.Trample);

    private static readonly Card Heritage = Objective("O36", "Dziedzictwo", "Kość Słoniowa",
        ObjectiveGoal.Legacy, ObjectiveGoal.Ivory);

    private static Card Objective(string id, string name, string bottomName, ObjectiveGoal goal,
        ObjectiveGoal bottomGoal) =>
        new(id, CardKind.Objective, name) { BottomName = bottomName, Goal = goal, BottomGoal = bottomGoal };

    // the hands as the test deals them; nothing more is drawn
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

    private static void Settle(GameState game, PlayerColor color, params HexCoord[] fields)
    {
        foreach (var field in fields)
        {
            Assert.True(game.ToggleCityElement(field, CityElement.Settlement, color));
        }
    }

    private static Dictionary<UnitType, int> Group(params (UnitType Type, int Count)[] units) =>
        units.ToDictionary(u => u.Type, u => u.Count);

    // three rounds of two players end the age
    private static void EndAge(GameState game)
    {
        for (var turn = 0; turn < 6; turn++)
        {
            Assert.True(game.EndTurn());
        }
    }

    // three routes, two of them by ship, to Red's three new cities
    private static void Routes(GameState game)
    {
        Learn(game, Blue, Advance.Storage, Advance.Bartering, Advance.TradeRoutes);
        Settle(game, Red, new(4, 3), new(6, 3), new(4, 1));
        Put(game, new(4, 4), Blue, UnitType.Ship);
        Put(game, new(6, 4), Blue, UnitType.Ship);
        Put(game, new(4, 0), Blue, UnitType.Settler);
    }

    [Fact]
    public void An_objective_of_the_status_phase_is_taken_as_the_phase_begins()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Supplied);
        Learn(game, Blue, Advance.Storage);
        foreach (var resource in new[] { Resource.Food, Resource.Ore, Resource.Wood })
        {
            Assert.True(game.ChangeAmount(Blue, resource, 3 - game.Amount(Blue, resource)));
        }

        for (var turn = 0; turn < 5; turn++)
        {
            Assert.True(game.EndTurn());
        }

        Assert.Empty(game.Achieved);
        var points = game.Points(Blue);

        Assert.True(game.EndTurn());

        Assert.Equal([new Achieved(Blue, "O10", ObjectiveGoal.WellSupplied)], game.Achieved);
        Assert.Equal(points + 2, game.Points(Blue));
        Assert.Empty(game.InHand(Blue, hands.Hand(Blue)));
        Assert.Contains("O10", game.Held(hands.Hand));
        Assert.Contains(game.Log, e => e.Text == "Realizuje cel *Dobrze Zaopatrzony*: +2 pkt");
        Assert.Equal(SummaryStep.FreeAdvance, game.Step);
        Assert.Equal(game.Achieved, GameSave.TryDeserialize(GameSave.Serialize(game))!.Achieved);
    }

    [Fact]
    public void Of_two_objectives_that_exclude_each_other_the_player_picks_one()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Trader, SeaRoutes);
        Routes(game);

        EndAge(game);

        Assert.Equal((SummaryStep.Objectives, Blue), (game.Step, game.CurrentPlayer));
        Assert.Equal(["O28", "O29"], game.ObjectiveChoices().Select(card => card.Id));
        Assert.Equal(["Handlarz", "Szlaki Morskie"], game.ObjectiveChoices().Select(game.ChoiceName));
        Assert.Empty(game.Achieved);

        Assert.True(game.ChooseObjective("O29"));

        Assert.Equal([new Achieved(Blue, "O29", ObjectiveGoal.SeaRoutes)], game.Achieved);
        Assert.Equal(["O28"], game.InHand(Blue, hands.Hand(Blue)).Select(card => card.Id));
        Assert.Equal(SummaryStep.FreeAdvance, game.Step);
        Assert.Empty(game.ObjectiveChoices());
        Assert.True(game.Undo());
        Assert.Empty(game.Achieved);
        Assert.Equal(SummaryStep.Objectives, game.Step);
    }

    [Fact]
    public void A_card_another_goal_takes_leaves_no_choice_between_the_two()
    {
        var (game, hands) = Table();
        var both = Objective("O40", "Dobrze Zaopatrzony", "Szlaki Morskie", ObjectiveGoal.WellSupplied,
            ObjectiveGoal.SeaRoutes);
        hands.Give(Blue, Trader, both);
        Routes(game);
        foreach (var resource in new[] { Resource.Food, Resource.Ore, Resource.Wood })
        {
            Assert.True(game.ChangeAmount(Blue, resource, 3 - game.Amount(Blue, resource)));
        }

        EndAge(game);

        Assert.Equal(
            [
                new Achieved(Blue, "O40", ObjectiveGoal.WellSupplied),
                new Achieved(Blue, "O28", ObjectiveGoal.Trader),
            ],
            game.Achieved);
        Assert.Equal(SummaryStep.FreeAdvance, game.Step);
    }

    [Fact]
    public void One_of_the_two_alone_needs_no_choosing()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Trader);
        Routes(game);

        EndAge(game);

        Assert.Equal([new Achieved(Blue, "O28", ObjectiveGoal.Trader)], game.Achieved);
        Assert.Equal(SummaryStep.FreeAdvance, game.Step);
    }

    [Fact]
    public void More_obelisks_than_anyone_else_are_a_legacy()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Heritage);
        hands.Give(Red, Heritage with { Id = "O36b" });
        Learn(game, Blue, Advance.Arts);
        // a city grows no bigger than the number of its owner's cities
        Settle(game, Blue, East);
        Assert.True(game.ToggleCityElement(BlueCity, CityElement.Obelisk, Blue));

        EndAge(game);

        Assert.Equal([new Achieved(Blue, "O36", ObjectiveGoal.Legacy)], game.Achieved);
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void Elephants_in_three_armies_are_ivory(int armies, bool met)
    {
        var (game, hands) = Table();
        hands.Give(Blue, Heritage);
        foreach (var field in new HexCoord[] { new(4, 0), new(4, 2), new(5, 2) }.Take(armies))
        {
            Put(game, field, Blue, UnitType.Elephant);
        }

        EndAge(game);

        Assert.Equal(met, game.Achieved.Contains(new Achieved(Blue, "O36", ObjectiveGoal.Ivory)));
    }

    [Fact]
    public void Settlers_spread_far_apart_are_a_great_migration()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Migration);
        Put(game, new(4, 0), Blue, UnitType.Settler);
        Put(game, new(4, 2), Blue, UnitType.Settler);
        Put(game, new(5, 2), Blue, UnitType.Settler);

        EndAge(game);
        Assert.Empty(game.Achieved);

        var (other, dealt) = Table();
        dealt.Give(Blue, Migration);
        Put(other, new(4, 0), Blue, UnitType.Settler);
        Put(other, new(4, 2), Blue, UnitType.Settler);
        Put(other, new(6, 1), Blue, UnitType.Settler);

        EndAge(other);
        Assert.Equal([new Achieved(Blue, "O37", ObjectiveGoal.Migration)], other.Achieved);
    }

    [Fact]
    public void Four_angry_cities_are_despotic_at_once()
    {
        var (game, hands) = Table();
        hands.Give(Blue, SeaRoutes);
        Settle(game, Blue, new(1, 0), new(3, 0), new(5, 0));
        foreach (var city in new HexCoord[] { BlueCity, new(1, 0), new(3, 0), new(5, 0) })
        {
            Assert.True(game.SetMood(city, Mood.Angry));
        }

        Assert.True(game.EndTurn());

        Assert.Equal([new Achieved(Blue, "O29", ObjectiveGoal.Despotic)], game.Achieved);
    }

    [Fact]
    public void Of_two_cards_with_a_goal_the_one_whose_other_half_waits_is_kept()
    {
        var (game, hands) = Table();
        var trading = Objective("O90", "Dobrze Zaopatrzony", "Kupiec",
            ObjectiveGoal.WellSupplied, ObjectiveGoal.Merchant);
        hands.Give(Blue, trading, Supplied);
        Learn(game, [Advance.Storage, .. AdvanceGroup.Economy.All()]);
        foreach (var resource in new[] { Resource.Food, Resource.Ore, Resource.Wood })
        {
            Assert.True(game.ChangeAmount(Blue, resource, 3 - game.Amount(Blue, resource)));
        }

        EndAge(game);

        Assert.Equal(
            [
                new Achieved(Blue, "O10", ObjectiveGoal.WellSupplied),
                new Achieved(Blue, "O90", ObjectiveGoal.Merchant),
            ],
            game.Achieved);
    }

    [Fact]
    public void A_second_card_for_two_battles_takes_two_battles_of_its_own()
    {
        var (game, hands) = Table();
        hands.Give(Blue,
            Objective("O91", "Kultura Wybrzeża", "Podżegacz",
                ObjectiveGoal.CoastalCulture, ObjectiveGoal.Warmonger),
            Objective("O92", "Rozwinięty", "Podżegacz", ObjectiveGoal.Developed, ObjectiveGoal.Warmonger));
        int[] columns = [1, 3, 5];
        foreach (var column in columns)
        {
            Put(game, new(column, 1), Blue, UnitType.Infantry, 2);
            Put(game, new(column + 1, 1), Red, UnitType.Infantry);
        }

        foreach (var column in columns)
        {
            Assert.True(game.Move(new(column, 1), new(column + 1, 1), Group((UnitType.Infantry, 2))));
            Assert.True(game.ThrowDice(new Sixes()));
            Assert.Null(game.Battle);
        }

        Assert.Equal([new Achieved(Blue, "O91", ObjectiveGoal.Warmonger)], game.Achieved);
    }

    [Fact]
    public void Riding_over_an_army_one_attacked_is_a_trampling()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Migration);
        Put(game, BlueCity, Blue, UnitType.Cavalry);
        Put(game, BlueCity, Blue, UnitType.Infantry);
        Put(game, East, Red, UnitType.Infantry);
        Assert.True(game.Move(BlueCity, East, Group((UnitType.Cavalry, 1), (UnitType.Infantry, 1))));
        Assert.True(game.ThrowDice(new Sixes()));
        Assert.True(game.Lose(true, UnitType.Infantry));

        Assert.Null(game.Battle);
        Assert.Equal([new Achieved(Blue, "O37", ObjectiveGoal.Trample)], game.Achieved);
    }

    [Fact]
    public void Beating_two_of_the_attackers_is_a_revolt()
    {
        var (game, hands) = Table();
        hands.Give(Red, Trader);
        Put(game, BlueCity, Blue, UnitType.Infantry, 2);
        Put(game, East, Red, UnitType.Infantry, 3);
        Assert.True(game.Move(BlueCity, East, Group((UnitType.Infantry, 2))));

        Assert.True(game.ThrowDice(new Sixes()));

        Assert.Null(game.Battle);
        Assert.Equal([new Achieved(Red, "O28", ObjectiveGoal.Revolt)], game.Achieved);
    }

    [Fact]
    public void Taking_a_city_from_the_ships_is_a_landing_from_the_sea()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Supplied);
        Settle(game, Red, Coast);
        Put(game, new(6, 4), Blue, UnitType.Ship);
        Put(game, new(6, 4), Blue, UnitType.Infantry);

        Assert.True(game.Move(new(6, 4), Coast, Group((UnitType.Infantry, 1))));

        Assert.Equal([new Achieved(Blue, "O10", ObjectiveGoal.SeaLanding)], game.Achieved);
    }

    [Fact]
    public void Taking_a_settler_from_a_trading_enemy_is_marauding()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Merchant);
        Learn(game, Red, Advance.Storage, Advance.Bartering, Advance.TradeRoutes);
        Put(game, BlueCity, Blue, UnitType.Infantry);
        Put(game, East, Red, UnitType.Settler);

        Assert.True(game.Move(BlueCity, East, Group((UnitType.Infantry, 1))));

        Assert.Equal([new Achieved(Blue, "O21", ObjectiveGoal.Marauder)], game.Achieved);
    }

    [Fact]
    public void A_settler_of_an_enemy_who_does_not_trade_is_no_loot()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Merchant);
        Put(game, BlueCity, Blue, UnitType.Infantry);
        Put(game, East, Red, UnitType.Settler);

        Assert.True(game.Move(BlueCity, East, Group((UnitType.Infantry, 1))));

        Assert.Empty(game.Achieved);
    }
}
