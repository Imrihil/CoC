using CoC.Game;

namespace CoC.Tests;

public class ActionCardTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;

    private static readonly HexCoord BlueCity = new(1, 2);
    private static readonly HexCoord RedCity = new(7, 2);
    private static readonly HexCoord East = new(2, 2);
    private static readonly HexCoord FurtherEast = new(3, 2);

    private static Card Of(CardEffect effect, int culture = 0, bool asAction = false) =>
        new($"A-{effect}", CardKind.Action, "Karta")
        {
            Effect = effect,
            AsAction = asAction,
            Cost = culture == 0 ? null : new() { [Resource.CultureToken] = culture },
        };

    private static Dictionary<Resource, int> Paying(Resource resource, int amount) => new() { [resource] = amount };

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

        game.ChangeAmount(Blue, Resource.CultureToken, 2 - game.Amount(Blue, Resource.CultureToken));
        Assert.Equal(Blue, game.CurrentPlayer);
        return game;
    }

    // Blue's infantry stands by Red's city, which nobody guards, with a second one behind
    private static GameState Siege()
    {
        var game = Table();
        Assert.True(game.ToggleAdvance(Blue, Advance.Tactics));
        Assert.True(game.ToggleAdvance(Red, Advance.Myths));
        foreach (var (type, count) in game[RedCity].Units.Keys.ToList()
                     .Select(u => (u.Type, game[RedCity].Units[u])))
        {
            for (var i = 0; i < count; i++)
            {
                Assert.True(game.RemoveUnit(RedCity, Red, type));
            }
        }

        Assert.True(game.AddUnit(new(6, 2), Blue, UnitType.Infantry));
        Assert.True(game.AddUnit(FurtherEast, Blue, UnitType.Infantry));
        return game;
    }

    private static readonly Dictionary<UnitType, int> OneFootman = new() { [UnitType.Infantry] = 1 };

    [Fact]
    public void A_taken_city_calls_for_its_cards_until_the_next_move()
    {
        var game = Siege();
        Card[] hand = [Of(CardEffect.GoodIdeas), Of(CardEffect.TeachUs), Of(CardEffect.Leadership)];
        Assert.Empty(game.ConquestCards(hand));

        Assert.True(game.Move(new(6, 2), RedCity, OneFootman));

        Assert.Equal([hand[0], hand[1]], game.ConquestCards(hand));
        // one of them played leaves the other one called for, and the move under way
        Assert.True(game.PlayAtOnce(hand[0]));
        Assert.Equal([hand[1]], game.ConquestCards(hand));
        Assert.True(game.IsMoving);
        // a second card of the same name waits for something else to happen
        Assert.Equal(TurnRefusal.AlreadyAnswered, game.CheckPlayCard(hand[0]));
        Assert.False(game.PlayAtOnce(hand[0]));

        Assert.True(game.Move(FurtherEast, East, OneFootman));
        Assert.Empty(game.ConquestCards(hand));
    }

    [Fact]
    public void Each_taken_city_has_its_own_card_of_a_name()
    {
        var game = Siege();
        var second = new HexCoord(4, 2);
        Assert.True(game.ToggleCityElement(second, CityElement.Settlement, Red));
        var card = Of(CardEffect.GoodIdeas);
        Assert.True(game.Move(new(6, 2), RedCity, OneFootman));
        // Red sends a refugee to the city that is left
        Assert.True(game.SettleAftermath(second));
        Assert.True(game.PlayAtOnce(card));
        Assert.False(game.PlayAtOnce(card));

        Assert.True(game.Move(FurtherEast, second, OneFootman));

        Assert.True(game.PlayAtOnce(card));
        Assert.False(game.PlayAtOnce(card));
        Assert.Equal(4, game.Amount(Blue, Resource.Ideas));
    }

    [Fact]
    public void Teach_us_in_the_middle_of_a_move_leaves_the_other_groups_to_go()
    {
        var game = Siege();
        var card = Of(CardEffect.TeachUs);
        Assert.True(game.Move(new(6, 2), RedCity, OneFootman));

        Assert.True(game.BuyAdvance(Advance.Myths, new Dictionary<Resource, int>(), card: card));

        Assert.True(game.HasAdvance(Blue, Advance.Myths));
        Assert.Equal((true, 2, 1), (game.IsMoving, game.GroupsLeft, game.ActionsTaken));
        Assert.True(game.Move(FurtherEast, East, OneFootman));
        Assert.Equal(1, game.ActionsTaken);
    }

    [Fact]
    public void The_administration_takes_back_what_a_player_no_longer_can()
    {
        var game = Table();
        var cards = new Table2();
        cards.Stack(Plain("A-drawn"));
        game.Cards = cards;
        Assert.True(game.PlayAtOnce(Of(CardEffect.Leadership)));
        Assert.True(game.DrawByHand(Blue, CardKind.Action));
        Assert.False(game.CanUndo);
        Assert.True(game.CanRewind);
        Assert.Equal(Blue, game.RewindFrom?.Player);
        var limit = game.ActionLimit;

        Assert.True(game.Rewind());

        Assert.Equal(limit - 1, game.ActionLimit);
        Assert.False(game.CanRewind);
        Assert.False(game.Rewind());
    }

    [Fact]
    public void Leadership_is_one_more_action_for_a_culture()
    {
        var game = Table();
        var card = Of(CardEffect.Leadership, culture: 1);

        Assert.True(game.PlayAtOnce(card));

        Assert.Equal(GameState.ActionsPerTurn + 1, game.ActionLimit);
        Assert.Equal(0, game.ActionsTaken);
        Assert.Equal(1, game.Amount(Blue, Resource.CultureToken));
    }

    [Fact]
    public void An_assassination_costs_the_other_an_action_in_their_next_turn_only()
    {
        var game = Table();
        var card = Of(CardEffect.Assassination, culture: 1);

        Assert.True(game.PlayOnPlayer(card, Red));
        Assert.Equal(TurnRefusal.NoOneToChoose, game.CheckPlayCard(card));
        Assert.Equal(GameState.ActionsPerTurn, game.ActionLimit);

        Assert.True(game.EndTurn());
        Assert.Equal(GameState.ActionsPerTurn - 1, game.ActionLimit);

        Assert.True(game.EndTurn());
        Assert.True(game.EndTurn());
        Assert.Equal(GameState.ActionsPerTurn, game.ActionLimit);
    }

    [Fact]
    public void Negotiations_rule_out_a_battle_between_the_two()
    {
        var game = Table();
        Assert.True(game.ToggleAdvance(Blue, Advance.Tactics));
        Assert.True(game.ToggleAdvance(Red, Advance.Tactics));
        Assert.True(game.AddUnit(FurtherEast, Blue, UnitType.Infantry));
        Assert.True(game.AddUnit(East, Red, UnitType.Infantry));
        var army = new Dictionary<UnitType, int> { [UnitType.Infantry] = 1 };
        Assert.Equal(TurnRefusal.None, game.CheckMove(FurtherEast, East, army));

        Assert.True(game.PlayOnPlayer(Of(CardEffect.Negotiations, culture: 1), Red));

        Assert.Equal(TurnRefusal.Truce, game.CheckMove(FurtherEast, East, army));
        Assert.True(game.EndTurn());
        Assert.Equal(TurnRefusal.Truce, game.CheckMove(East, FurtherEast, army));
    }

    [Fact]
    public void Good_ideas_wait_for_a_conquest()
    {
        var game = Table();

        Assert.Equal(TurnRefusal.NoConquest, game.CheckPlayCard(Of(CardEffect.GoodIdeas)));
    }

    [Fact]
    public void A_free_development_takes_no_food_no_cube_and_no_action()
    {
        var game = Table();
        var card = Of(CardEffect.FreeAdvance, culture: 1);
        var food = game.Amount(Blue, Resource.Food);
        var cubes = game.EventCubesLeft(Blue);

        Assert.True(game.BuyAdvance(Advance.Storage, Paying(Resource.CultureToken, 1), card: card));

        Assert.True(game.HasAdvance(Blue, Advance.Storage));
        Assert.Equal(food, game.Amount(Blue, Resource.Food));
        Assert.Equal(cubes, game.EventCubesLeft(Blue));
        Assert.Equal(0, game.ActionsTaken);
        Assert.Empty(game.InHand(Blue, [card]));
    }

    [Fact]
    public void Inspiration_copies_only_what_a_neighbour_has()
    {
        var game = Table();
        var card = Of(CardEffect.Inspiration);
        Assert.True(game.ToggleAdvance(Red, Advance.Storage));
        Assert.Equal(TurnRefusal.NothingToCopy, game.CheckPlayCard(card));

        Assert.True(game.AddUnit(new HexCoord(5, 2), Blue, UnitType.Infantry));

        Assert.Equal([Advance.Storage], game.CopiesFor(card));
        Assert.Equal(TurnRefusal.NothingToCopy, game.CheckBuyAdvance(Advance.Writing, card: card));
        Assert.True(game.BuyAdvance(Advance.Storage, new Dictionary<Resource, int>(), card: card));
    }

    [Fact]
    public void A_synergy_of_technologies_gives_a_second_advance_of_the_group_for_no_action()
    {
        var game = Table();
        var card = Of(CardEffect.TechSynergy, asAction: true);
        game.ChangeAmount(Blue, Resource.Food, 2 - game.Amount(Blue, Resource.Food));
        var cubes = game.EventCubesLeft(Blue);
        // the card gives two advances, so food for one is not enough to play it
        Assert.Equal(TurnRefusal.NoSecondStudy, game.CheckBuyAdvance(Advance.Storage, card: card));
        // food is held to two here, so the second is paid with gold
        Assert.True(game.ChangeAmount(Blue, Resource.Gold, 2));

        Assert.True(game.BuyAdvance(Advance.Storage, Paying(Resource.Food, 2), card: card));
        Assert.Equal(1, game.ActionsTaken);
        Assert.Equal(AdvanceGroup.Agriculture, game.OwedStudy);
        Assert.False(game.CanEndTurn);

        Assert.Equal(Study.Second, game.Studies(Advance.Irrigation)[0]);
        Assert.True(game.BuyAdvance(Advance.Irrigation, Paying(Resource.Gold, 2), study: Study.Second));

        Assert.Equal(1, game.ActionsTaken);
        Assert.Equal(cubes, game.EventCubesLeft(Blue));
        Assert.DoesNotContain(Study.Second, game.Studies(Advance.Husbandry));
        Assert.Null(game.OwedStudy);
        Assert.True(game.CanEndTurn);
    }

    [Fact]
    public void Great_harvests_collect_two_more()
    {
        var game = Table();
        var card = Of(CardEffect.BigHarvest);
        List<Harvest> picks =
        [
            new(BlueCity, Resource.Food), new(East, Resource.Food),
            new(BlueCity.Neighbours().First(n => n != East && game.Contains(n)), Resource.Food),
        ];
        game.ChangeAmount(Blue, Resource.Food, -game.Amount(Blue, Resource.Food));
        Assert.True(game.ToggleAdvance(Blue, Advance.Storage));
        Assert.Equal(TurnRefusal.TooMany, game.CheckCollect(BlueCity, picks));

        Assert.True(game.Collect(BlueCity, picks, card: card));

        Assert.Equal(3, game.Amount(Blue, Resource.Food));
        Assert.Empty(game.InHand(Blue, [card]));
    }

    [Fact]
    public void A_harvest_goes_with_the_collecting_of_free_economy_when_the_actions_are_gone()
    {
        var game = Table();
        var card = Of(CardEffect.BigHarvest);
        foreach (var advance in new[] { Advance.Writing, Advance.Philosophy, Advance.Voting, Advance.FreeEconomy })
        {
            Assert.True(game.HasAdvance(Blue, advance) || game.ToggleAdvance(Blue, advance));
        }

        Ready(game, Resource.Food, 0);
        game.ChangeAmount(Blue, Resource.MoodToken, 1 - game.Amount(Blue, Resource.MoodToken));
        game.Turn.Actions = GameState.ActionsPerTurn;
        var flow = new ActionFlow(game);

        flow.PlayCard(card);

        Assert.Equal((card, Ability.FreeEconomy), (flow.CardInPlay, flow.Extra));
        Assert.True(game.Collect(BlueCity, [new(BlueCity, Resource.Food)], freeEconomy: true, card: card));
        Assert.Equal(1, game.Amount(Blue, Resource.Food));
    }

    [Fact]
    public void Free_economy_chosen_after_a_harvest_card_keeps_it()
    {
        var game = Table();
        var card = Of(CardEffect.BigHarvest);
        var flow = new ActionFlow(game);

        flow.PlayCard(card);
        flow.ChooseAbility(Ability.FreeEconomy);

        Assert.Equal((card, Ability.FreeEconomy), (flow.CardInPlay, flow.Extra));
    }

    [Fact]
    public void Hired_barbarians_are_kept_off_the_one_negotiated_with()
    {
        var game = Table();
        var village = new HexCoord(3, 2);
        var theirs = new HexCoord(4, 2);
        Assert.True(game.ToggleCityElement(village, CityElement.Settlement, PlayerColor.Barbarians));
        Assert.True(game.AddUnit(village, PlayerColor.Barbarians, UnitType.Infantry));
        Assert.True(game.AddUnit(theirs, Red, UnitType.Infantry));
        Assert.True(game.AddUnit(East, Blue, UnitType.Infantry));
        Ready(game, Resource.Food, 2);
        game.Turn.Truces.Add(new Truce(Blue, Red));

        Assert.True(game.PlayAtOnce(Of(CardEffect.Mercenaries, asAction: true)));

        Assert.False(game.March(village, theirs, Resource.Food));
    }

    [Fact]
    public void An_assassination_of_the_last_turn_waits_out_the_age_summary()
    {
        var game = Table();
        Assert.True(game.EndTurn());
        game.Turn.Round = GameState.Rounds;

        Assert.True(game.PlayOnPlayer(Of(CardEffect.Assassination), Blue));
        Assert.True(game.EndTurn());

        Assert.Equal(GameStage.Summary, game.Turn.Stage);
        Assert.Contains(Blue, game.Turn.Assassinated);
    }

    [Fact]
    public void Explorers_bring_a_free_settler()
    {
        var game = Table();
        var card = Of(CardEffect.Explorers, culture: 1, asAction: true);
        var before = game[BlueCity].Units.GetValueOrDefault((Blue, UnitType.Settler));

        Assert.True(game.PlayExplorers(card, BlueCity));

        Assert.Equal(before + 1, game[BlueCity].Units[(Blue, UnitType.Settler)]);
        Assert.Equal(1, game.ActionsTaken);
    }

    [Fact]
    public void Explorers_may_discover_a_region_without_a_settler()
    {
        var game = Table();
        var card = Of(CardEffect.Explorers, culture: 1, asAction: true);
        // the region next to the city's is put out of sight
        var far = game.Hexes.Select(h => h.Coord)
            .First(c => game.RegionOf(c) != game.RegionOf(BlueCity) && c.Neighbours()
                .Any(n => game.Contains(n) && game.RegionOf(n) == game.RegionOf(BlueCity)));
        Assert.True(game.Hide(far));
        Assert.True(game.CanExploreNearby);

        Assert.True(game.PlayExplorers(card, null));

        Assert.Equal(ChoreKind.Expedition, game.Chore!.Kind);
        Assert.Contains("Nie odkrywaj", game.ChoreOptions());
        Assert.True(game.DoChore(0));
        Assert.False(game.IsUnexplored(far));
        Assert.Null(game.Chore);
    }

    // hands the test deals, which cards move between as they would with the files
    private sealed class Table2 : ICardSource
    {
        private readonly List<Card> _pile = [];

        public Dictionary<PlayerColor, List<Card>> Held { get; } = new() { [Blue] = [], [Red] = [] };

        public void Deal(PlayerColor color, params Card[] cards) => Held[color].AddRange(cards);

        public void Stack(params Card[] cards) => _pile.AddRange(cards);

        public IReadOnlyList<Card> Hand(PlayerColor color) => Held.GetValueOrDefault(color) ?? [];

        public Card? Draw(PlayerColor color, CardKind kind, IReadOnlyCollection<string> held)
        {
            var card = _pile.FirstOrDefault(c => c.Kind == kind);
            if (card is not null)
            {
                _pile.Remove(card);
                Held[color].Add(card);
            }

            return card;
        }

        public bool Pass(PlayerColor from, PlayerColor to, string id)
        {
            var card = Held[from].First(c => c.Id == id);
            Held[from].Remove(card);
            Held[to].Add(card);
            return true;
        }

        public bool Return(PlayerColor color, string id)
        {
            var card = Held[color].First(c => c.Id == id);
            Held[color].Remove(card);
            _pile.Add(card);
            return true;
        }
    }

    // a die that always shows the same
    private sealed class Sixes : Random
    {
        public override int Next(int minValue, int maxValue) => maxValue - 1;
    }

    private static Card Plain(string id, CardKind kind = CardKind.Action) => new(id, kind, id);

    private static void Ready(GameState game, Resource resource, int amount)
    {
        var by = amount - game.Amount(Blue, resource);
        if (by != 0)
        {
            Assert.True(game.ChangeAmount(Blue, resource, by));
        }
    }

    [Fact]
    public void Spies_change_one_card_for_one_of_the_same_type()
    {
        var game = Table();
        var cards = new Table2();
        game.Cards = cards;
        var spies = Of(CardEffect.Spies, culture: 1, asAction: true);
        cards.Deal(Blue, spies, Plain("A-mine"), Plain("O-mine", CardKind.Objective));
        cards.Deal(Red, Plain("A-theirs"));

        Assert.True(game.PlayOnPlayer(spies, Red));

        Assert.Equal(Red, game.Spying);
        var theirs = Assert.Single(game.SpiedCards());
        Assert.Equal(["A-mine"], game.CardsToGive(theirs).Select(c => c.Id));
        Assert.True(game.SwapSpied("A-theirs", "A-mine"));
        Assert.Contains(cards.Held[Blue], c => c.Id == "A-theirs");
        Assert.Equal(["A-mine"], cards.Held[Red].Select(c => c.Id));
        Assert.Null(game.Spying);
        Assert.Equal((1, 1), (game.ActionsTaken, game.Amount(Blue, Resource.CultureToken)));
    }

    [Fact]
    public void New_goals_draw_two_and_keep_one_in_place_of_one()
    {
        var game = Table();
        var cards = new Table2();
        game.Cards = cards;
        var goals = Of(CardEffect.NewGoals, culture: 1, asAction: true);
        cards.Deal(Blue, goals, Plain("O-old", CardKind.Objective));
        cards.Stack(Plain("O-first", CardKind.Objective), Plain("O-second", CardKind.Objective));

        Assert.True(game.PlayAtOnce(goals));

        Assert.Equal(["O-first", "O-second"], game.OfferedGoals().Select(c => c.Id));
        Assert.Equal(["O-old"], game.OwnGoals().Select(c => c.Id));
        Assert.False(game.CanEndTurn);

        Assert.True(game.ChooseGoal("O-second", "O-old"));

        Assert.Equal(["O-second"], game.OwnGoals().Select(c => c.Id));
        Assert.Empty(game.OfferedGoals());
        Assert.True(game.CanEndTurn);
    }

    [Fact]
    public void An_exchange_of_technology_gives_each_side_an_advance_for_nothing()
    {
        var game = Table();
        Assert.True(game.ToggleAdvance(Blue, Advance.Writing));
        Assert.True(game.ToggleAdvance(Red, Advance.Fishing));
        var card = Of(CardEffect.TechExchange);
        Assert.Equal(TurnRefusal.NothingToCopy, game.CheckPlayCard(card));
        Assert.True(game.AddUnit(FurtherEast, Red, UnitType.Infantry));
        var cubes = (game.EventCubesLeft(Blue), game.EventCubesLeft(Red));

        Assert.True(game.BuyAdvance(Advance.Fishing, new Dictionary<Resource, int>(), card: card));

        Assert.False(game.CanEndTurn);
        Assert.Equal([Red], game.TechSwapDue!.Partners);
        Assert.True(game.TakeSwap(Red, Advance.Writing));
        Assert.True(game.HasAdvance(Blue, Advance.Fishing));
        Assert.True(game.HasAdvance(Red, Advance.Writing));
        Assert.Null(game.TechSwapDue);
        Assert.Equal(cubes, (game.EventCubesLeft(Blue), game.EventCubesLeft(Red)));
        Assert.Equal(0, game.ActionsTaken);
    }

    [Fact]
    public void A_seasonal_harvest_takes_from_one_land_field_again()
    {
        var game = Table();
        var cards = new Table2();
        game.Cards = cards;
        var harvest = Of(CardEffect.SeasonalHarvest);
        cards.Deal(Blue, harvest);
        Ready(game, Resource.Food, 0);
        Harvest[] twice = [new(East, Resource.Food), new(East, Resource.Food)];
        Assert.Equal(TurnRefusal.WrongField, game.CheckCollect(BlueCity, twice));

        Assert.True(game.Collect(BlueCity, twice, card: harvest));

        Assert.Equal((2, 1), (game.Amount(Blue, Resource.Food), game.ActionsTaken));
    }

    [Fact]
    public void Cultural_delight_wins_a_village_and_lets_one_of_its_barbarians_stay()
    {
        var game = Table();
        var cards = new Table2();
        game.Cards = cards;
        var village = new HexCoord(3, 2);
        Assert.True(game.ToggleCityElement(village, CityElement.Settlement, PlayerColor.Barbarians));
        Assert.True(game.AddUnit(village, PlayerColor.Barbarians, UnitType.Infantry));
        Assert.Empty(game.InfluenceableBuildings(village));
        cards.Deal(Blue, Of(CardEffect.CulturalDelight));

        Assert.True(game.AttemptInfluence(BlueCity, village, CityElement.Settlement, new Sixes()));

        Assert.Equal(Blue, game[village].CityElements[CityElement.Settlement]);
        Assert.Empty(game[village].Units);
        Assert.Empty(game.InHand(Blue, cards.Hand(Blue)));
        Assert.True(game.LeaveInVillage(UnitType.Settler));
        Assert.Equal(1, game[village].Units[(Blue, UnitType.Settler)]);
    }

    [Fact]
    public void A_hired_army_may_join_one_yet_to_march_which_then_goes_without_it()
    {
        var game = Table();
        var village = new HexCoord(3, 2);
        var second = new HexCoord(4, 2);
        Assert.True(game.ToggleCityElement(village, CityElement.Settlement, PlayerColor.Barbarians));
        Assert.True(game.AddUnit(village, PlayerColor.Barbarians, UnitType.Infantry));
        Assert.True(game.AddUnit(second, PlayerColor.Barbarians, UnitType.Elephant));
        Assert.True(game.AddUnit(East, Blue, UnitType.Infantry));
        Ready(game, Resource.Food, 2);

        Assert.True(game.PlayAtOnce(Of(CardEffect.Mercenaries, asAction: true)));
        Assert.True(game.March(village, second, Resource.Food));
        Assert.True(game.March(second, village, Resource.Food));

        Assert.Equal(1, game[second].Units[(PlayerColor.Barbarians, UnitType.Infantry)]);
        Assert.Equal(1, game[village].Units[(PlayerColor.Barbarians, UnitType.Elephant)]);
    }

    [Fact]
    public void Gold_pays_mercenaries_like_any_good()
    {
        var game = Table();
        var village = new HexCoord(3, 2);
        Assert.True(game.ToggleCityElement(village, CityElement.Settlement, PlayerColor.Barbarians));
        Assert.True(game.AddUnit(village, PlayerColor.Barbarians, UnitType.Infantry));
        Ready(game, Resource.Gold, 1);

        Assert.True(game.PlayAtOnce(Of(CardEffect.Mercenaries, asAction: true)));
        Assert.True(game.March(village, new(4, 2), Resource.Gold));

        Assert.Equal(0, game.Amount(Blue, Resource.Gold));
    }

    [Fact]
    public void Mercenaries_march_for_a_good_an_army_and_their_village_gets_another()
    {
        var game = Table();
        var village = new HexCoord(3, 2);
        var onward = new HexCoord(4, 2);
        Assert.True(game.ToggleCityElement(village, CityElement.Settlement, PlayerColor.Barbarians));
        Assert.True(game.AddUnit(village, PlayerColor.Barbarians, UnitType.Infantry));
        Ready(game, Resource.Food, 2);

        Assert.True(game.PlayAtOnce(Of(CardEffect.Mercenaries, asAction: true)));
        Assert.Equal([village], game.MarchingArmies());
        Assert.True(game.March(village, onward, Resource.Food));

        Assert.Null(game.Raid);
        Assert.Equal(1, game.Amount(Blue, Resource.Food));
        Assert.Equal(1, game[onward].Units[(PlayerColor.Barbarians, UnitType.Infantry)]);
        Assert.Equal(1, game[village].Units[(PlayerColor.Barbarians, UnitType.Infantry)]);
    }
}
