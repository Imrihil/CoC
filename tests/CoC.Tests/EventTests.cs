using CoC.Game;

namespace CoC.Tests;

public class EventTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;

    private static readonly HexCoord BlueCity = new(1, 2);
    private static readonly HexCoord RedCity = new(7, 2);
    private static readonly HexCoord SecondCity = new(3, 2);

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

        Assert.Equal(Blue, game.CurrentPlayer);
        return game;
    }

    [Fact]
    public void Nothing_moves_while_an_event_card_waits()
    {
        var game = Table();
        game.Turn.EventDue = Blue;
        var settler = new Dictionary<UnitType, int> { [UnitType.Settler] = 1 };

        Assert.Equal(TurnRefusal.RaidPending, game.CheckMove(BlueCity, new HexCoord(2, 2), settler));
        Assert.True(game.DismissEvent());
        Assert.True(game.Move(BlueCity, new HexCoord(2, 2), settler));
    }

    private static Card Event(EventEffect effect, int amount = 0, EventSign? icon = null) =>
        new($"E-{effect}", CardKind.Event, "Wydarzenie") { Happens = effect, Amount = amount, Icon = icon };

    private static void Happen(GameState game, EventEffect effect, int amount = 0)
    {
        game.Turn.EventDue = Blue;
        Assert.True(game.ResolveEvent(Event(effect, amount)));
    }

    private static void Pick(GameState game, string part)
    {
        var at = game.ChoreOptions().ToList().FindIndex(option => option.Contains(part, StringComparison.Ordinal));
        Assert.True(at >= 0, $"no '{part}' in: {string.Join(" | ", game.ChoreOptions())}");
        Assert.True(game.DoChore(at));
    }

    private static void City(GameState game, HexCoord field, PlayerColor color) =>
        Assert.True(game.ToggleCityElement(field, CityElement.Settlement, color));

    [Fact]
    public void A_card_is_not_put_away_before_the_sign_in_its_corner()
    {
        var game = Table();
        var card = Event(EventEffect.Famine, 1, EventSign.Pirates);
        game.Turn.EventDue = Blue;

        game.SkipEvent(card);
        Assert.Equal(Blue, game.Turn.EventDue);
        Assert.False(game.KeepDrawnEvent(Blue, card));

        game.Turn.Raided = true;
        // a card the app carries out is carried out, not put away by hand
        game.SkipEvent(card);
        Assert.Equal(Blue, game.Turn.EventDue);
        game.SkipEvent(card with { Happens = null });
        Assert.Null(game.Turn.EventDue);
    }

    [Fact]
    public void Myths_save_the_mood_in_a_civil_war_but_not_the_infantry()
    {
        var game = Table();
        Learn(game, Advance.Myths);
        Set(game, Blue, Resource.MoodToken, 1);
        Assert.True(game.SetMood(BlueCity, Mood.None));
        Put(game, BlueCity, Blue, UnitType.Infantry);
        var infantry = game[BlueCity].Units[(Blue, UnitType.Infantry)];

        Happen(game, EventEffect.CivilWar);
        Pick(game, "ginie {Infantry}");
        Pick(game, "Mity");

        Assert.Equal(infantry - 1, game[BlueCity].Units.GetValueOrDefault((Blue, UnitType.Infantry)));
        Assert.Equal(Mood.None, game[BlueCity].Mood);
        Assert.Equal(0, game.Amount(Blue, Resource.MoodToken));
    }

    [Fact]
    public void A_drought_angers_only_a_city_by_the_dry_land()
    {
        var game = Table();
        City(game, SecondCity, Blue);
        Assert.True(game.SetBarren(BlueCity.Neighbours().First(game.Contains), true));
        Set(game, Blue, Resource.Food, 0);

        Happen(game, EventEffect.Drought);

        var option = Assert.Single(game.ChoreOptions());
        Assert.Contains(game.CityName(BlueCity), option);
    }

    [Fact]
    public void A_good_year_for_all_feeds_both_and_takes_the_card_off()
    {
        var game = Table();
        Set(game, Blue, Resource.Food, 0);
        Set(game, Red, Resource.Food, 1);

        Happen(game, EventEffect.GoodYearForAll, 1);

        Assert.Equal((1, 2), (game.Amount(Blue, Resource.Food), game.Amount(Red, Resource.Food)));
        Assert.Null(game.EventDue);
        Assert.Null(game.Chore);
        Assert.False(game.CanUndo);
    }

    [Fact]
    public void A_shared_year_is_dealt_out_one_food_at_a_time()
    {
        var game = Table();
        Assert.True(game.ToggleAdvance(Red, Advance.Storage));
        Set(game, Blue, Resource.Food, 0);
        Set(game, Red, Resource.Food, 0);

        Happen(game, EventEffect.SharedYear, 3);
        Assert.False(game.CanEndTurn);
        Pick(game, "+1");
        Pick(game, "+1");
        Pick(game, "+1");

        Assert.Equal(3, game.Amount(Red, Resource.Food));
        Assert.Null(game.Chore);
    }

    [Fact]
    public void A_shared_year_is_not_split_to_one_with_no_room_while_another_can_take_it_all()
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        Assert.True(game.ToggleStartField(SecondCity, PlayerColor.Yellow));
        Assert.True(game.AcceptMap());
        Set(game, Blue, Resource.Food, 0);
        Set(game, Red, Resource.Food, 0);
        Set(game, PlayerColor.Yellow, Resource.Food, 2);

        Happen(game, EventEffect.SharedYear, 2);

        Assert.Equal("Czerwony: +2 {Food}", Assert.Single(game.ChoreOptions()));
    }

    [Fact]
    public void Nobody_is_left_out_of_the_tie_by_a_card_that_counts_as_an_objective()
    {
        var game = Table();
        game.Turn.Trophies.Add(new Trophy(Blue, "E43", GameState.ObjectivePoints, AsObjective: true));
        game.Turn.Achieved.Add(new Achieved(Red, "O1", ObjectiveGoal.Trader));

        Assert.Equal(game.Points(Blue), game.Points(Red));
        Assert.Equal(game.TurnOrder, game.Winners);
    }

    [Fact]
    public void Each_kind_of_card_tells_the_points_it_has_brought()
    {
        var game = Table();
        game.Turn.Trophies.Add(new Trophy(Blue, "E43", GameState.ObjectivePoints, AsObjective: true));
        game.Turn.Achieved.Add(new Achieved(Red, "O1", ObjectiveGoal.Trader));

        Assert.Equal(GameState.ObjectivePoints, game.CardPoints(Blue, CardKind.Event));
        Assert.Equal(0, game.CardPoints(Blue, CardKind.Objective));
        Assert.Equal(GameState.ObjectivePoints, game.CardPoints(Red, CardKind.Objective));
        Assert.Equal(0, game.CardPoints(Red, CardKind.Wonder));
    }

    [Fact]
    public void A_famine_that_cannot_be_paid_angers_a_city_of_ones_choice()
    {
        var game = Table();
        Set(game, Blue, Resource.Food, 1);

        Happen(game, EventEffect.Famine, 2);

        Assert.Equal(0, game.Amount(Blue, Resource.Food));
        Pick(game, "Rozgniewane");
        Assert.Equal(Mood.Angry, game[BlueCity].Mood);
    }

    [Fact]
    public void Irrigation_keeps_a_famine_off()
    {
        var game = Table();
        Assert.True(game.ToggleAdvance(Blue, Advance.Irrigation));
        var food = game.Amount(Blue, Resource.Food);

        Happen(game, EventEffect.Famine, 2);

        Assert.Equal(food, game.Amount(Blue, Resource.Food));
        Assert.Null(game.Chore);
    }

    [Fact]
    public void A_plague_lowers_moods_and_stops_building_without_sanitation()
    {
        var game = Table();
        City(game, SecondCity, Blue);
        Assert.True(game.ToggleAdvance(Blue, Advance.Writing));

        Happen(game, EventEffect.Plague);
        Pick(game, "Obniż nastrój");

        Assert.Null(game.Chore);
        Assert.Equal(Blue, game.PlagueBy);
        Assert.Equal(TurnRefusal.Plague, game.CheckBuild(BlueCity, CityElement.Academy));
    }

    [Fact]
    public void An_epidemic_takes_a_unit_of_each_who_has_two()
    {
        var game = Table();
        Assert.True(game.AddUnit(BlueCity, Blue, UnitType.Infantry));
        Assert.True(game.AddUnit(BlueCity, Blue, UnitType.Infantry));

        Happen(game, EventEffect.Epidemic);
        var units = game[BlueCity].Units.Values.Sum();
        Pick(game, "Usuń");

        Assert.Equal(units - 1, game[BlueCity].Units.Values.Sum());
    }

    [Fact]
    public void A_unit_an_event_takes_can_be_pointed_at_on_the_map()
    {
        var game = Table();
        Assert.True(game.AddUnit(BlueCity, Blue, UnitType.Infantry));
        Assert.True(game.AddUnit(BlueCity, Blue, UnitType.Infantry));
        Happen(game, EventEffect.Epidemic);
        var infantry = game[BlueCity].Units[(Blue, UnitType.Infantry)];
        Assert.Contains(new UnitPick(BlueCity, Blue, UnitType.Infantry), game.UnitPicks());

        var flow = new ActionFlow(game);
        Assert.True(flow.Click(BlueCity, FieldPiece.Unit, new PieceHit(Blue, UnitType.Infantry, 0)));

        Assert.Equal(infantry - 1, game[BlueCity].Units.GetValueOrDefault((Blue, UnitType.Infantry)));
        Assert.Empty(game.UnitPicks());
    }

    [Fact]
    public void A_baby_boom_gives_a_settler_to_the_drawer_and_to_an_enemy()
    {
        var game = Table();
        int Settlers(HexCoord field, PlayerColor color) => game[field].Units.GetValueOrDefault((color, UnitType.Settler));
        var (blue, red) = (Settlers(BlueCity, Blue), Settlers(RedCity, Red));

        Happen(game, EventEffect.BabyBoom);
        Pick(game, "Osadnik");
        Pick(game, "dostaje");
        Pick(game, "Osadnik");

        Assert.Equal((blue + 1, red + 1), (Settlers(BlueCity, Blue), Settlers(RedCity, Red)));
        Assert.Null(game.Chore);
    }

    [Fact]
    public void The_sign_in_the_corner_comes_before_the_text()
    {
        var game = Table();
        var card = Event(EventEffect.GoodYear, 1, EventSign.Barbarians);
        game.Turn.EventDue = Blue;

        Assert.False(game.CanResolveEvent(card));
        Assert.True(game.BarbariansArrive());
        Assert.True(game.Raid is null || !game.CanResolveEvent(card));
    }

    [Fact]
    public void Anarchy_takes_the_government_but_not_what_the_civilization_learnt_of_it()
    {
        var game = Table();
        Assert.True(game.SetCivilization(Blue, Civilization.Babylonians));
        var ziggurats = Civilization.Babylonians.Advances().Single(a => a.With == Advance.Dogma);
        Assert.True(game.ToggleAdvance(Blue, Advance.Writing));
        Assert.True(game.ToggleAdvance(Blue, Advance.Myths));
        Assert.True(game.ToggleAdvance(Blue, Advance.StateReligion));
        Assert.True(game.ToggleAdvance(Blue, Advance.Dogma));
        Assert.True(game.HasCivAdvance(Blue, ziggurats));

        Happen(game, EventEffect.Anarchy);

        Assert.False(game.HasAdvance(Blue, Advance.Dogma));
        Assert.True(game.HasCivAdvance(Blue, ziggurats));
        var reloaded = GameSave.TryDeserialize(GameSave.Serialize(game))!;
        Assert.True(reloaded.HasCivAdvance(Blue, ziggurats));
    }

    [Fact]
    public void Anarchy_leaves_cubes_worth_points_that_go_into_the_next_government()
    {
        var game = Table();
        Assert.True(game.ToggleAdvance(Blue, Advance.Writing));
        Assert.True(game.ToggleAdvance(Blue, Advance.Philosophy));
        Assert.True(game.ToggleAdvance(Blue, Advance.Voting));
        var points = game.Points(Blue);
        var cubes = game.EventCubesLeft(Blue);

        Happen(game, EventEffect.Anarchy);

        Assert.False(game.HasAdvance(Blue, Advance.Voting));
        // half a point for the advance is lost and a whole one for its cube gained
        Assert.Equal(points + 0.5m, game.Points(Blue));
        Assert.Equal(1, Assert.Single(game.Trophies).Points);

        Set(game, Blue, Resource.Food, 2);
        Assert.Equal(TurnRefusal.None, game.CheckBuyAdvance(Advance.Voting));
        Assert.True(game.BuyAdvance(Advance.Voting, new Dictionary<Resource, int> { [Resource.Food] = 2 }));
        Assert.Equal(cubes, game.EventCubesLeft(Blue));
        Assert.Equal(0, Assert.Single(game.Trophies).Points);
    }

    [Fact]
    public void An_earthquake_takes_elements_and_pays_points_for_them()
    {
        var game = Table();
        City(game, SecondCity, Blue);
        City(game, new HexCoord(5, 2), Blue);
        var points = game.Points(Blue);

        Happen(game, EventEffect.Earthquake);
        Pick(game, "Usuń");
        Pick(game, "Wystarczy");

        // the settlement is gone and its point with it, two come off the card
        Assert.Equal(points + 1, game.Points(Blue));
        Assert.Equal(2, game.Cities(Blue).Count);
        // the piece lies on the card and does not come back to the supply
        Assert.Equal(new Buried(Blue, CityElement.Settlement), Assert.Single(game.Turn.Buried));
        Assert.Null(game.Chore);
    }

    [Fact]
    public void A_reformation_gives_no_temple_to_who_has_none_left_in_the_box()
    {
        var game = Table();
        game[BlueCity].MutableCityElements[CityElement.Temple] = Blue;
        foreach (var field in game.Hexes.Select(hex => hex.Coord).Where(at => at.Row == 0).Take(5))
        {
            game[field].MutableCityElements[CityElement.Temple] = Red;
        }

        Happen(game, EventEffect.Reformation);

        Assert.DoesNotContain(game.ChoreOptions(), option => option.Contains("przejmuje", StringComparison.Ordinal));
        Pick(game, "Nikt nie ma");
        Assert.Null(game.Chore);
        Assert.Equal(Blue, game[BlueCity].CityElements[CityElement.Temple]);
    }

    [Fact]
    public void Nothing_but_another_player_takes_the_only_city()
    {
        var game = Table();
        City(game, SecondCity, Blue);
        City(game, new HexCoord(5, 2), Blue);

        Happen(game, EventEffect.Earthquake);
        Pick(game, "Usuń");
        Pick(game, "Usuń");

        // the settlement left is not offered, only to stop
        Assert.DoesNotContain(game.ChoreOptions(), option => option.Contains("Usuń", StringComparison.Ordinal));
        Pick(game, "Wystarczy");
        var city = Assert.Single(game.Cities(Blue));

        // nor can it be taken off by hand
        Assert.Equal(CityRefusal.LastCity, game.CheckToggleCityElement(city, CityElement.Settlement, Blue));
        Assert.False(game.ToggleCityElement(city, CityElement.Settlement, Blue));
        Assert.False(game.ClearHex(city));
        Assert.Single(game.Cities(Blue));

        // another may still take it
        Assert.True(game.ToggleCityElement(city, CityElement.Settlement, Red));
        Assert.Empty(game.Cities(Blue));
    }

    [Fact]
    public void Myths_may_answer_the_mood_an_earthquake_takes_from_a_city_made_smaller()
    {
        var game = Table();
        City(game, SecondCity, Blue);
        City(game, new HexCoord(5, 2), Blue);
        Learn(game, Advance.Myths);
        Assert.True(game.ToggleCityElement(BlueCity, CityElement.Temple, Blue));
        Set(game, Blue, Resource.MoodToken, 1);
        var mood = game[BlueCity].Mood;

        Happen(game, EventEffect.Earthquake);
        Pick(game, "Świątynia");
        Pick(game, "Mity");

        Assert.Equal(mood, game[BlueCity].Mood);
        Assert.Equal(0, game.Amount(Blue, Resource.MoodToken));
    }

    [Fact]
    public void An_uprising_takes_tokens_for_half_a_point_each()
    {
        var game = Table();
        Set(game, Blue, Resource.CultureToken, 1);
        Set(game, Blue, Resource.MoodToken, 1);
        var points = game.Points(Blue);

        Happen(game, EventEffect.Uprising);
        Pick(game, "Odrzuć");
        Pick(game, "Odrzuć");

        Assert.Equal(points + 1, game.Points(Blue));
        Assert.Null(game.Chore);
    }

    [Fact]
    public void A_revolution_takes_its_action_on_top_of_an_assassination()
    {
        var game = Table();
        Learn(game, Advance.Writing, Advance.Philosophy, Advance.Voting);
        game.Turn.Assassinated.Add(Blue);

        Happen(game, EventEffect.Revolution);
        Pick(game, "Strać akcję");

        Assert.Equal(GameState.ActionsPerTurn - 2, game.ActionLimit);
    }

    [Fact]
    public void A_revolution_takes_an_action_and_moves_the_government()
    {
        var game = Table();
        Assert.True(game.ToggleAdvance(Blue, Advance.Writing));
        Assert.True(game.ToggleAdvance(Blue, Advance.Philosophy));
        Assert.True(game.ToggleAdvance(Blue, Advance.Voting));
        Assert.True(game.ToggleAdvance(Blue, Advance.Tactics));
        Assert.True(game.ToggleAdvance(Blue, Advance.Draft));

        Happen(game, EventEffect.Revolution);
        Pick(game, "Strać akcję");

        Assert.Equal(GameState.ActionsPerTurn - 1, game.ActionLimit);
    }

    [Fact]
    public void The_history_knows_which_of_the_cards_of_a_name_was_drawn()
    {
        var good = new Card("E12", CardKind.Event, "Dobry Rok") { Top = "jedna Żywność" };
        var better = new Card("E13", CardKind.Event, "Dobry Rok") { Top = "dwie Żywności" };
        var game = Table();
        game.Cards = new Pile(good, better);

        game.Turn.EventDue = Blue;
        Assert.True(game.DrawEventCard());
        var first = game.Log.Count - 1;
        game.Turn.EventDue = Blue;
        Assert.True(game.DrawEventCard());

        Assert.Equal([good], game.CardsNamed(first, "Dobry Rok"));
        Assert.Equal([better], game.CardsNamed(game.Log.Count - 1, "Dobry Rok"));
        Assert.Empty(game.CardsNamed(first, "Bohaterski Generał"));
        // half of an objective card may go by the name of an event
        game.Turn.Log.Add(game.Log[first] with { Says = LogText.Verbatim("Realizuje cel *Dobry Rok*: +2 pkt"), Card = null });
        Assert.Empty(game.CardsNamed(game.Log.Count - 1, "Dobry Rok"));

        // the sentence itself knows its card, whatever is said beside it
        game.Turn.Log[first] = game.Turn.Log[first] with { Card = null };

        Assert.Equal([good], game.CardsNamed(first, "Dobry Rok"));
    }

    [Fact]
    public void A_field_with_several_answers_narrows_them_and_one_with_a_single_answer_gives_it()
    {
        var game = Table();
        game[BlueCity].MutableCityElements[CityElement.Academy] = Blue;
        game[BlueCity].MutableCityElements[CityElement.Fortress] = Blue;
        game.Turn.Chores.Add(new Chore { Player = Blue, Kind = ChoreKind.Quake, Source = LogText.Verbatim("Trzęsienie"), Left = 3 });
        var flow = new ActionFlow(game);
        Assert.Equal([BlueCity], flow.Marks().Select(mark => mark.Field));

        // the academy or the fortress: which of them is still to be said
        Assert.True(flow.Click(BlueCity));
        Assert.Equal(BlueCity, flow.NarrowedTo);
        Assert.Equal(2, game.ChoreOptions().Count);

        flow.Answer(0);
        Assert.Null(flow.NarrowedTo);

        // with one of them gone the other is the only answer there, so pointing at the city gives it
        Assert.True(flow.Click(BlueCity));
        Assert.Equal([CityElement.Settlement], game[BlueCity].CityElements.Keys);
    }

    // the event cards of a deck, drawn in the order they are given
    private sealed class Pile(params Card[] cards) : ICardSource
    {
        private int _next;

        public IReadOnlyList<Card> Deck => cards;

        public IReadOnlyList<Card> Hand(PlayerColor color) => [];

        public Card? Draw(PlayerColor color, CardKind kind, IReadOnlyCollection<string> held) =>
            kind == CardKind.Event ? cards[_next++] : null;

        public bool Pass(PlayerColor from, PlayerColor to, string id) => false;
    }

    private static Card Great(CardEffect effect) =>
        new($"E-{effect}", CardKind.Action, "Wielki") { Effect = effect, AsAction = true };

    private static GameState Holding(Card card)
    {
        var game = Table();
        var cards = new OneHand();
        cards.Cards.Add(card);
        game.Cards = cards;
        return game;
    }

    private sealed class OneHand : ICardSource
    {
        public List<Card> Cards { get; } = [];

        public IReadOnlyList<Card> Hand(PlayerColor color) => color == PlayerColor.Blue ? Cards : [];

        public Card? Draw(PlayerColor color, CardKind kind, IReadOnlyCollection<string> held) => null;

        public bool Pass(PlayerColor from, PlayerColor to, string id) => false;
    }

    [Fact]
    public void A_great_person_teaches_only_their_own_field()
    {
        var card = Great(CardEffect.GreatPhilosopher);
        var game = Holding(card);
        Set(game, Blue, Resource.Ideas, 0);
        var cubes = game.EventCubesLeft(Blue);

        Assert.Equal(TurnRefusal.OtherField, game.CheckBuyAdvance(Advance.Fishing, card: card));
        Assert.True(game.BuyAdvance(Advance.Writing, new Dictionary<Resource, int>(), card: card));

        Assert.Equal(2, game.Amount(Blue, Resource.Ideas));
        Assert.Equal(cubes, game.EventCubesLeft(Blue));
        Assert.Equal(1, game.ActionsTaken);
    }

    [Fact]
    public void The_great_artist_makes_a_city_happy()
    {
        var card = Great(CardEffect.GreatArtist);
        var game = Holding(card);
        game[BlueCity].Mood = Mood.None;
        var advance = Enum.GetValues<Advance>().First(a => a.Group() == AdvanceGroup.Culture);

        Assert.True(game.BuyAdvance(advance, new Dictionary<Resource, int>(), card: card));
        Pick(game, "Zadowolone");

        Assert.Equal(Mood.Happy, game[BlueCity].Mood);
    }

    [Fact]
    public void The_great_prophet_builds_a_temple_without_activating_the_city()
    {
        var card = Great(CardEffect.GreatProphet);
        var game = Holding(card);
        City(game, SecondCity, Blue);
        foreach (var resource in new[] { Resource.Food, Resource.Wood, Resource.Ore })
        {
            Set(game, Blue, resource, 2);
        }

        Assert.True(game.BuyAdvance(Advance.Myths, new Dictionary<Resource, int>(), card: card));
        Pick(game, "{CultureToken}");

        Assert.Equal(Blue, game[BlueCity].CityElements[CityElement.Temple]);
        Assert.Equal(0, game.TimesActivated(BlueCity));
    }

    [Fact]
    public void The_great_commander_gives_a_march_that_costs_no_action()
    {
        var card = Great(CardEffect.GreatCommander);
        var game = Holding(card);

        Assert.True(game.BuyAdvance(Advance.Tactics, new Dictionary<Resource, int>(), card: card));
        Assert.True(game.Move(BlueCity, new HexCoord(2, 2),
            new Dictionary<UnitType, int> { [UnitType.Settler] = 1 }));

        Assert.Equal(1, game.ActionsTaken);
    }

    [Fact]
    public void The_great_athlete_exchanges_tokens_one_way()
    {
        var card = Great(CardEffect.GreatAthlete);
        var game = Holding(card);
        Set(game, Blue, Resource.CultureToken, 2);
        Set(game, Blue, Resource.MoodToken, 1);
        var advance = Enum.GetValues<Advance>().First(a => a.Group() == AdvanceGroup.Culture);
        Assert.True(game.BuyAdvance(advance, new Dictionary<Resource, int>(), card: card));
        var (culture, mood) = (game.Amount(Blue, Resource.CultureToken), game.Amount(Blue, Resource.MoodToken));

        Pick(game, "{CultureToken} →");
        Assert.Single(game.ChoreOptions(), o => o.Contains('→'));
        Pick(game, "Wystarczy");

        Assert.Equal((culture - 1, mood + 1),
            (game.Amount(Blue, Resource.CultureToken), game.Amount(Blue, Resource.MoodToken)));
    }

    // a table where every card finds something to do: cities by the sea and in the woods, units, temples,
    // a government, goods and tokens
    private static GameState Busy(params Card[] hand)
    {
        var game = new GameState(9, 6);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        game.Paint(new HexCoord(0, 2), Terrain.Water);
        game.Paint(new HexCoord(3, 1), Terrain.Wasteland);
        foreach (var x in new[] { 2, 3, 4, 5, 6 })
        {
            game.Paint(new HexCoord(x, 3), Terrain.Forest);
        }

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        Assert.True(game.AcceptMap());
        foreach (var hex in game.Hexes.Where(h => h.Coord.Row < 4))
        {
            game.Reveal(hex.Coord);
        }

        foreach (var field in new[] { new HexCoord(2, 3), new HexCoord(3, 2), new HexCoord(1, 1), new HexCoord(2, 1) })
        {
            City(game, field, Blue);
        }

        foreach (var field in new[] { new HexCoord(4, 3), new HexCoord(6, 2), new HexCoord(7, 1) })
        {
            City(game, field, Red);
        }

        game.ToggleCityElement(BlueCity, CityElement.Temple, Blue);
        game.ToggleCityElement(RedCity, CityElement.Temple, Red);
        game.ToggleCityElement(new HexCoord(2, 3), CityElement.Academy, Blue);
        foreach (var color in new[] { Blue, Red })
        {
            var home = color == Blue ? BlueCity : RedCity;
            game.AddUnit(home, color, UnitType.Infantry);
            game.AddUnit(home, color, UnitType.Infantry);
            game.AddUnit(home, color, UnitType.Leader);
            foreach (var advance in new[]
                     {
                         Advance.Writing, Advance.Myths, Advance.Philosophy, Advance.Voting, Advance.Draft,
                         Advance.Tactics, Advance.Roads, Advance.TradeRoutes, Advance.Storage,
                     })
            {
                game.ToggleAdvance(color, advance);
            }

            foreach (var resource in new[]
                     {
                         Resource.Food, Resource.Wood, Resource.Ore, Resource.Gold, Resource.Ideas,
                         Resource.MoodToken, Resource.CultureToken,
                     })
            {
                Set(game, color, resource, 2);
            }
        }

        var cards = new OneHand();
        cards.Cards.AddRange(hand);
        game.Cards = cards;
        return game;
    }

    // every choice is the first one offered, or every one the last
    private static void Finish(GameState game, bool last)
    {
        for (var i = 0; game.Chore is not null; i++)
        {
            Assert.True(i < 100, $"the choices never end: {game.ChoreTitle}");
            var options = game.ChoreOptions();
            Assert.NotEmpty(options);
            Assert.True(game.DoChore(last ? options.Count - 1 : 0), game.ChoreTitle);
        }
    }

    public static TheoryData<EventEffect, bool> EveryEffect()
    {
        var data = new TheoryData<EventEffect, bool>();
        foreach (var effect in Enum.GetValues<EventEffect>())
        {
            data.Add(effect, false);
            data.Add(effect, true);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(EveryEffect))]
    public void Every_effect_can_be_seen_through(EventEffect effect, bool last)
    {
        var game = Busy();

        Happen(game, effect, 2);
        Finish(game, last);

        Assert.Null(game.EventDue);
        Assert.True(game.CanEndTurn);
    }

    public static TheoryData<CardEffect, bool> EveryGreatPerson()
    {
        var data = new TheoryData<CardEffect, bool>();
        foreach (var effect in Enum.GetValues<CardEffect>().Where(e => GameState.IsGreat(Great(e))))
        {
            data.Add(effect, false);
            data.Add(effect, true);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(EveryGreatPerson))]
    public void Every_great_person_can_be_played_through(CardEffect effect, bool last)
    {
        var card = Great(effect);
        var game = Busy(card);
        var open = Enum.GetValues<Advance>()
            .Where(a => game.CheckBuyAdvance(a, card: card) == TurnRefusal.None).ToList();

        Assert.True(open.Count > 0
            ? game.BuyAdvance(open[0], new Dictionary<Resource, int>(), card: card)
            : game.PlayAtOnce(card));
        Finish(game, last);
    }

    [Fact]
    public void Every_event_that_cannot_be_kept_says_what_it_does()
    {
        var at = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(at.FullName, "CoC.sln")))
        {
            at = at.Parent!;
        }

        var folder = Directory.CreateTempSubdirectory("coc-events-").FullName;
        using var store = new CardStore(Path.Combine(at.FullName, "src", "CoC.Web", "Decks"), folder,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<CardStore>.Instance);

        var byHand = store.Deck.Where(c => c.Kind == CardKind.Event && !c.Keepable && c.Happens is null)
            .Select(c => c.Id);

        Assert.Empty(byHand);
    }
}
