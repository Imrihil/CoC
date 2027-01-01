using CoC.Game;

namespace CoC.Tests;

public class CivDeedTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;

    private static readonly HexCoord BlueCity = new(1, 2);
    private static readonly HexCoord Beside = new(2, 2);
    private static readonly HexCoord RedCity = new(5, 2);
    private static readonly HexCoord Lake = new(1, 1);

    private static GameState Table(Civilization civilization, params HexCoord[] water) =>
        Table(civilization, limited: true, water);

    // blue has the civilization, both two cities, and everything else is an open plain but for a lake north of blue's
    private static GameState Table(Civilization civilization, bool limited, params HexCoord[] water)
    {
        var game = new GameState(10, 5);
        game.SetLimitedPieces(limited);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, hex.Coord == Lake || water.Contains(hex.Coord) ? Terrain.Water : Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        Assert.True(game.SetCivilization(Blue, civilization));
        Assert.True(game.AcceptMap());
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        Assert.True(game.ToggleCityElement(new HexCoord(0, 4), CityElement.Settlement, Blue));
        Assert.True(game.ToggleCityElement(new HexCoord(9, 4), CityElement.Settlement, Red));
        return game;
    }

    private static int Units(GameState game, HexCoord field, UnitType type, PlayerColor color = Blue) =>
        game[field].Units.GetValueOrDefault((color, type));

    [Fact]
    public void A_captive_is_as_good_as_a_token()
    {
        var game = Table(Civilization.Aztecs);
        Learn(game, Advance.Myths, Advance.Rituals);
        Assert.DoesNotContain(Deed.CaptiveForMood, game.Deeds);
        Set(game, Resource.Captive, 1);
        Set(game, Resource.MoodToken, 0);

        Assert.True(game.Perform(Deed.CaptiveForMood));

        Assert.Equal(1, game.Amount(Blue, Resource.MoodToken));
        Assert.Equal(0, game.Amount(Blue, Resource.Captive));
        Assert.Equal(0, game.ActionsTaken);
    }

    [Fact]
    public void Cleopatra_lays_one_offering_a_turn()
    {
        var game = Table(Civilization.Egypt);
        Lead(game, BlueCity, 1);
        Set(game, Resource.CultureToken, 2);

        Assert.True(game.Perform(Deed.Offering));

        Assert.Equal(TurnRefusal.AlreadyUsed, game.CheckDeed(Deed.Offering));
        Assert.Equal(1, game.Amount(Blue, Resource.CultureToken));
    }

    [Fact]
    public void Tribal_allies_call_the_barbarians_for_an_action()
    {
        var game = Table(Civilization.Celts);
        Learn(game, Advance.Tactics, Advance.Draft);

        Assert.True(game.Perform(Deed.Spawn));

        Assert.Equal(RaidStep.Settle, game.Raid?.Step);
        Assert.Equal(1, game.ActionsTaken);
    }

    [Fact]
    public void Caesar_improves_his_city_on_the_side()
    {
        var game = Table(Civilization.Rome);
        Lead(game, BlueCity, 0);
        Set(game, Resource.MoodToken, 2);
        Assert.True(game.SetMood(BlueCity, Mood.None));

        Assert.True(game.Decree(1));

        Assert.Equal(Mood.Happy, game[BlueCity].Mood);
        Assert.Equal(0, game.ActionsTaken);
        Assert.Equal(1, game.TimesActivated(BlueCity));
    }

    [Fact]
    public void Cyrus_gathers_a_token_for_each_region_with_a_city_up_to_the_size_of_his()
    {
        var game = Table(Civilization.Persia);
        Learn(game, Advance.Writing, Advance.PublicEducation);
        Lead(game, BlueCity, 0);
        Set(game, Resource.CultureToken, 0);
        Assert.NotEqual(game.RegionOf(BlueCity), game.RegionOf(new HexCoord(0, 4)));
        // two regions, but his city is only a settlement
        Assert.Equal(1, game.CyrusReach);
        Assert.True(game.ToggleCityElement(BlueCity, CityElement.Academy, Blue));
        Assert.Equal(2, game.CyrusReach);

        Assert.True(game.Gather(Resource.CultureToken));

        Assert.Equal(2, game.Amount(Blue, Resource.CultureToken));
        Assert.Equal(1, game.ActionsTaken);
    }

    [Fact]
    public void Darius_lets_his_city_build_for_two_culture_and_no_action()
    {
        var game = Table(Civilization.Persia);
        Learn(game, Advance.Myths, Advance.Bartering);
        Assert.True(game.ToggleCityElement(new HexCoord(0, 0), CityElement.Settlement, Blue));
        Lead(game, BlueCity, 1);
        Set(game, Resource.CultureToken, 2);
        Set(game, Resource.Food, 2);
        Set(game, Resource.Ore, 1);
        Set(game, Resource.Wood, 1);
        var how = new Activation(Royal: true);
        var payment = game.BuildPrice(BlueCity, CityElement.Temple).Suggest(r => game.Amount(Blue, r))!;

        Assert.True(game.Build(BlueCity, CityElement.Temple, payment, how: how));

        Assert.Equal(0, game.ActionsTaken);
        Assert.Equal(0, game.Amount(Blue, Resource.CultureToken));

        // once a turn only
        Set(game, Resource.CultureToken, 2);
        Set(game, Resource.Food, 1);
        Set(game, Resource.Ore, 1);
        Set(game, Resource.Wood, 1);
        Assert.Equal(TurnRefusal.AlreadyUsed, game.CheckBuild(BlueCity, CityElement.Market, how));
    }

    [Fact]
    public void Wu_Zetian_teaches_farming_for_a_token_in_her_happy_city()
    {
        var game = Table(Civilization.China);
        Lead(game, BlueCity, 1);
        Set(game, Resource.Food, 0);
        Set(game, Resource.MoodToken, 1);
        Assert.True(game.SetMood(BlueCity, Mood.None));
        Assert.Contains(Study.Patron, game.Studies(Advance.Storage));
        var payment = game.PriceOf(Advance.Storage, Study.Patron).Suggest(r => game.Amount(Blue, r))!;
        Assert.False(game.BuyAdvance(Advance.Storage, payment, study: Study.Patron));

        Assert.True(game.SetMood(BlueCity, Mood.Happy));
        Assert.True(game.BuyAdvance(Advance.Storage, payment, study: Study.Patron));

        Assert.True(game.HasAdvance(Blue, Advance.Storage));
        Assert.Equal(0, game.TimesActivated(BlueCity));
        Assert.Equal(1, game.ActionsTaken);
    }

    [Fact]
    public void Gupta_opens_a_new_group_for_a_culture_more_and_no_action()
    {
        var game = Table(Civilization.India);
        Lead(game, BlueCity, 2);
        Set(game, Resource.Food, 2);
        Set(game, Resource.CultureToken, 1);

        var price = game.PriceOf(Advance.Fishing, Study.NewField);
        Assert.Equal(3, price.Total);
        Assert.True(game.BuyAdvance(Advance.Fishing, price.Suggest(r => game.Amount(Blue, r))!,
            study: Study.NewField));

        Assert.Equal(0, game.ActionsTaken);
        Assert.DoesNotContain(Study.NewField, game.Studies(Advance.Navigation));
    }

    [Fact]
    public void What_Gupta_teaches_of_science_uses_the_priesthood_up()
    {
        var game = Table(Civilization.India);
        Learn(game, Advance.Myths, Advance.Priesthood);
        Lead(game, BlueCity, 2);
        Set(game, Resource.Food, 2);
        Set(game, Resource.CultureToken, 1);

        var price = game.PriceOf(Advance.Math, Study.NewField);
        Assert.True(game.BuyAdvance(Advance.Math, price.Suggest(r => game.Amount(Blue, r))!,
            study: Study.NewField));

        Assert.Equal(2, game.PriceOf(Advance.Astronomy).Total);
    }

    [Fact]
    public void Aqueducts_give_sanitation_for_nothing_or_for_no_action()
    {
        var game = Table(Civilization.Rome);
        Learn(game, Advance.Engineering);
        Set(game, Resource.Food, 2);

        Assert.Equal(0, game.PriceOf(Advance.Sanitation).Total);
        Assert.Equal(2, game.PriceOf(Advance.Sanitation, Study.Aqueducts).Total);
        Assert.Contains(Study.Aqueducts, game.Studies(Advance.Sanitation));
    }

    [Fact]
    public void The_history_credits_the_aqueducts_for_sanitation()
    {
        var game = Table(Civilization.Rome);
        Learn(game, Advance.Engineering);
        Set(game, Resource.Food, 2);

        var paid = new Dictionary<Resource, int> { [Resource.Food] = 2 };
        Assert.True(game.BuyAdvance(Advance.Sanitation, paid, study: Study.Aqueducts));

        Assert.Contains(game.Turn.Log, entry => entry.Text == "Akwedukty: Rozwija: Higiena");
    }

    [Fact]
    public void Hegemony_turns_a_ship_into_a_city_and_lands_what_it_carried()
    {
        var game = Table(Civilization.Carthage);
        Learn(game, Advance.Fishing, Advance.Navigation, Advance.Cartography);
        Assert.True(game.AddUnit(Lake, Blue, UnitType.Ship));
        Assert.True(game.AddUnit(Lake, Blue, UnitType.Settler));
        var site = new HexCoord(2, 0);
        var step = new ErrandStep(Lake, site);
        Assert.Contains(step, game.ErrandSteps(Errand.Hegemony));

        Assert.True(game.RunErrand(Errand.Hegemony, step));

        Assert.Equal(Blue, game[site].CityElements[CityElement.Settlement]);
        Assert.Equal(0, Units(game, Lake, UnitType.Ship));
        Assert.Equal(1, Units(game, site, UnitType.Settler));
        Assert.Equal(1, game.ActionsTaken);
    }

    [Fact]
    public void Hegemony_lands_only_what_the_removed_ship_carried()
    {
        var game = Table(Civilization.Carthage);
        Learn(game, Advance.Fishing, Advance.Navigation, Advance.Cartography);
        foreach (var type in (UnitType[])[UnitType.Ship, UnitType.Ship, UnitType.Infantry, UnitType.Infantry,
                     UnitType.Infantry])
        {
            Assert.True(game.AddUnit(Lake, Blue, type));
        }

        var site = new HexCoord(2, 0);

        Assert.True(game.RunErrand(Errand.Hegemony, new ErrandStep(Lake, site)));

        Assert.Equal((2, 1, 1), (Units(game, site, UnitType.Infantry), Units(game, Lake, UnitType.Infantry),
            Units(game, Lake, UnitType.Ship)));
    }

    // Carthage with ships and whoever else on the lake, about to found a city north of it
    private static (GameState Game, ErrandStep Step) Colonising(params UnitType[] aboard)
    {
        var game = Table(Civilization.Carthage);
        Learn(game, Advance.Fishing, Advance.Navigation, Advance.Cartography);
        foreach (var type in aboard)
        {
            Assert.True(game.AddUnit(Lake, Blue, type));
        }

        return (game, new ErrandStep(Lake, new HexCoord(2, 0)));
    }

    [Fact]
    public void Hegemony_lets_the_player_choose_who_leaves_the_ship()
    {
        var (game, step) = Colonising(UnitType.Ship, UnitType.Ship, UnitType.Settler, UnitType.Settler,
            UnitType.Infantry, UnitType.Infantry);
        Assert.True(game.AsksWhoGoesAshore(step));
        // two can stay on the ship left, so two have to go
        Assert.Equal(2, game.LeastAshore(step));
        Assert.False(game.RunErrand(Errand.Hegemony, step, new Dictionary<UnitType, int> { [UnitType.Infantry] = 1 }));
        Assert.False(game.RunErrand(Errand.Hegemony, step,
            new Dictionary<UnitType, int> { [UnitType.Infantry] = 2, [UnitType.Settler] = 1 }));

        Assert.True(game.RunErrand(Errand.Hegemony, step,
            new Dictionary<UnitType, int> { [UnitType.Settler] = 1, [UnitType.Infantry] = 1 }));

        Assert.Equal((1, 1), (Units(game, step.To, UnitType.Settler), Units(game, step.To, UnitType.Infantry)));
        Assert.Equal((1, 1), (Units(game, Lake, UnitType.Settler), Units(game, Lake, UnitType.Infantry)));
    }

    [Fact]
    public void Hegemony_may_leave_everybody_on_the_other_ships()
    {
        var (game, step) = Colonising(UnitType.Ship, UnitType.Ship, UnitType.Settler);
        Assert.True(game.AsksWhoGoesAshore(step));

        Assert.True(game.RunErrand(Errand.Hegemony, step, new Dictionary<UnitType, int>()));

        Assert.Equal((0, 1), (Units(game, step.To, UnitType.Settler), Units(game, Lake, UnitType.Settler)));
    }

    [Fact]
    public void Hegemony_with_the_only_ship_puts_all_aboard_ashore_without_asking()
    {
        var (game, step) = Colonising(UnitType.Ship, UnitType.Settler, UnitType.Infantry);
        Assert.False(game.AsksWhoGoesAshore(step));
        Assert.False(game.RunErrand(Errand.Hegemony, step, new Dictionary<UnitType, int>()));

        Assert.True(game.RunErrand(Errand.Hegemony, step));

        Assert.Equal((1, 1), (Units(game, step.To, UnitType.Settler), Units(game, step.To, UnitType.Infantry)));
    }

    [Fact]
    public void Hegemony_on_the_map_asks_who_goes_ashore_before_it_founds()
    {
        var (game, step) = Colonising(UnitType.Ship, UnitType.Ship, UnitType.Infantry);
        var flow = new ActionFlow(game);
        flow.ChooseErrand(Errand.Hegemony);

        flow.Click(step.From);
        flow.Click(step.To);

        Assert.Equal(step, flow.Colony);
        Assert.Equal(1, flow.Ashore[UnitType.Infantry]);
        Assert.Equal(0, Units(game, step.To, UnitType.Infantry));
        Assert.Null(game[step.To].CityOwner);
        flow.SetAshore(UnitType.Infantry, 0);

        Assert.True(flow.FoundColony());

        Assert.Equal(Blue, game[step.To].CityOwner);
        Assert.Equal((0, 1), (Units(game, step.To, UnitType.Infantry), Units(game, Lake, UnitType.Infantry)));
        Assert.Null(flow.Colony);
    }

    [Fact]
    public void Marqzen_pushes_an_enemy_unit_away()
    {
        var game = Table(Civilization.Aztecs);
        Lead(game, BlueCity, 2);
        Assert.True(game.AddUnit(Beside, Red, UnitType.Infantry));
        var away = new HexCoord(3, 2);
        var step = new ErrandStep(Beside, away, UnitType.Infantry);

        Assert.True(game.RunErrand(Errand.Push, step));

        Assert.Equal(1, Units(game, away, UnitType.Infantry, Red));
        Assert.Empty(game.ErrandSteps(Errand.Push));
    }

    [Fact]
    public void Eric_goes_ashore_with_who_sails_with_him()
    {
        var game = Table(Civilization.Vikings);
        Assert.True(game.AddUnit(Lake, Blue, UnitType.Ship));
        Lead(game, Lake, 1);
        Set(game, Resource.CultureToken, 1);
        var points = game.Points(Blue);

        Assert.True(game.Perform(Deed.Claim));
        Assert.Equal(points + 1, game.Points(Blue));
        Set(game, Resource.CultureToken, 1);
        Assert.Equal(TurnRefusal.RegionClaimed, game.CheckDeed(Deed.Claim));

        var shore = new HexCoord(2, 0);
        Assert.True(game.RunErrand(Errand.Landing, new ErrandStep(Lake, shore)));
        Assert.Equal(1, Units(game, shore, UnitType.Leader));
        Assert.Equal(1, Units(game, Lake, UnitType.Ship));
    }

    [Fact]
    public void Nomads_move_a_village_and_live_off_the_new_field()
    {
        var game = Table(Civilization.Huns);
        Learn(game, Advance.Storage);
        Set(game, Resource.Food, 0);

        Assert.True(game.Move(BlueCity, Beside, new Dictionary<UnitType, int>(), city: true));

        Assert.Equal(Blue, game[Beside].CityElements[CityElement.Settlement]);
        Assert.False(game[BlueCity].HasSettlement);
        Assert.Equal(1, game.Amount(Blue, Resource.Food));
        Assert.Equal(1, game.ActionsTaken);
        Assert.True(game.IsMoving);
    }

    [Fact]
    public void Settlers_spread_from_cities_after_one_is_recruited()
    {
        var game = Table(Civilization.China);
        Learn(game, Advance.Storage, Advance.Irrigation, Advance.Husbandry);
        Set(game, Resource.Food, 2);
        var order = new RecruitOrder(new Dictionary<UnitType, int> { [UnitType.Settler] = 1 });
        Assert.Empty(game.ErrandSteps(Errand.Sprawl));
        Assert.True(game.Recruit(BlueCity, order, game.RecruitPrice(BlueCity, order).Suggest(r => game.Amount(Blue, r))!));

        Assert.True(game.RunErrand(Errand.Sprawl, new ErrandStep(BlueCity, Beside)));

        Assert.Equal(1, Units(game, Beside, UnitType.Settler));
        Assert.Equal(1, game.ActionsTaken);
    }

    [Fact]
    public void Vercingetorix_sends_his_recruits_around_the_city()
    {
        var game = Table(Civilization.Celts);
        Lead(game, BlueCity, 2);
        Set(game, Resource.Food, 2);
        var order = new RecruitOrder(new Dictionary<UnitType, int> { [UnitType.Settler] = 1 });
        Assert.True(game.Recruit(BlueCity, order, game.RecruitPrice(BlueCity, order).Suggest(r => game.Amount(Blue, r))!));

        Assert.True(game.RunErrand(Errand.Deploy, new ErrandStep(BlueCity, Beside, UnitType.Settler)));

        Assert.Equal(1, Units(game, Beside, UnitType.Settler));
        Assert.Empty(game.ErrandSteps(Errand.Deploy));
    }

    [Fact]
    public void Recruits_of_Vercingetorix_may_overfill_his_city_until_they_are_sent_out()
    {
        var game = Table(Civilization.Celts);
        Lead(game, BlueCity, 2);
        Put(game, BlueCity, Blue, UnitType.Infantry, 3);
        Set(game, Resource.Food, 2);
        Set(game, Resource.Ore, 2);
        var order = new RecruitOrder(new Dictionary<UnitType, int> { [UnitType.Infantry] = 1 });
        Assert.True(game.Recruit(BlueCity, order, game.RecruitPrice(BlueCity, order).Suggest(r => game.Amount(Blue, r))!));

        Assert.Equal(BlueCity, game.CrowdedCity);
        Assert.False(game.CanEndTurn);
        Assert.True(game.RunErrand(Errand.Deploy, new ErrandStep(BlueCity, Beside, UnitType.Infantry)));

        Assert.Null(game.CrowdedCity);
        Assert.True(game.CanEndTurn);
    }

    [Fact]
    public void Suiko_brings_back_what_was_influenced_in_her_city()
    {
        var game = Table(Civilization.Japan);
        Assert.True(game.ToggleAdvance(Red, Advance.Bartering));
        Assert.True(game.ToggleCityElement(BlueCity, CityElement.Market, Red));
        Lead(game, BlueCity, 0);
        Set(game, Resource.CultureToken, 0);
        Assert.Equal(TurnRefusal.CannotAfford, game.CheckRevert(CityElement.Market));
        Set(game, Resource.CultureToken, 1);

        Assert.True(game.Revert(CityElement.Market));

        Assert.Equal(Blue, game[BlueCity].CityElements[CityElement.Market]);
        Assert.Equal((1, 0), (game.ActionsTaken, game.Amount(Blue, Resource.CultureToken)));
    }

    [Fact]
    public void Suiko_cannot_take_a_port_of_the_independent_cities()
    {
        var game = Table(Civilization.Japan);
        Assert.True(game.SetCivilization(Red, Civilization.Phoenicians));
        Assert.True(game.ToggleAdvance(Red, Advance.Fishing));
        Assert.True(game.ToggleCityElement(BlueCity, CityElement.Port, Red));
        Lead(game, BlueCity, 0);

        Assert.Empty(game.Reversions);
    }

    [Fact]
    public void Wak_Chanil_puts_up_another_building_in_the_city_just_taken()
    {
        var game = Table(Civilization.Maya);
        Learn(game, Advance.Tactics, Advance.Myths);
        Assert.True(game.ToggleAdvance(Red, Advance.Bartering));
        Assert.True(game.ToggleCityElement(Beside, CityElement.Settlement, Red));
        Assert.True(game.ToggleCityElement(Beside, CityElement.Market, Red));
        Lead(game, BlueCity, 0);
        Assert.True(game.AddUnit(BlueCity, Blue, UnitType.Infantry));
        Assert.True(game.Move(BlueCity, Beside,
            new Dictionary<UnitType, int> { [UnitType.Leader] = 1, [UnitType.Infantry] = 1 }));
        game.SkipAftermath();
        // only what could be built there now
        Assert.DoesNotContain(CityElement.Academy, game.RebuildAdditions(CityElement.Market));

        Assert.True(game.Rebuild(CityElement.Market, CityElement.Temple));

        Assert.False(game[Beside].CityElements.ContainsKey(CityElement.Market));
        Assert.Equal(Blue, game[Beside].CityElements[CityElement.Temple]);
        Assert.Null(game.Rebuildable);
    }

    [Fact]
    public void Hanno_sails_his_fleet_once_a_turn_for_no_action()
    {
        var east = new HexCoord(2, 1);
        var game = Table(Civilization.Carthage, east);
        Assert.True(game.AddUnit(Lake, Blue, UnitType.Ship));
        Lead(game, Lake, 0);

        Assert.True(game.RunErrand(Errand.Fleet, new ErrandStep(Lake, east)));

        Assert.Equal(1, Units(game, east, UnitType.Ship));
        Assert.Equal(1, Units(game, east, UnitType.Leader));
        Assert.Equal(0, game.ActionsTaken);
        Assert.Empty(game.ErrandSteps(Errand.Fleet));
    }

    [Fact]
    public void Hanno_leaves_behind_a_fleet_that_has_moved_already()
    {
        var east = new HexCoord(2, 1);
        var game = Table(Civilization.Carthage, east);
        Assert.True(game.AddUnit(Lake, Blue, UnitType.Ship));
        Lead(game, Lake, 0);
        game.Turn.Voyaged.Add(Lake);

        Assert.Empty(game.ErrandSteps(Errand.Fleet));
    }

    private static Card Negotiations() =>
 new("A-terms", CardKind.Action, "Negocjacje")
    {
        Effect = CardEffect.Negotiations,
    };

    [Fact]
    public void Hanno_sails_on_to_nobody_he_has_made_terms_with()
    {
        var east = new HexCoord(2, 1);
        var game = Table(Civilization.Carthage, east);
        Assert.True(game.AddUnit(Lake, Blue, UnitType.Ship));
        Lead(game, Lake, 0);
        Assert.True(game.AddUnit(east, Red, UnitType.Ship));
        Assert.Contains(new ErrandStep(Lake, east), game.ErrandSteps(Errand.Fleet));

        Assert.True(game.PlayOnPlayer(Negotiations(), Red));

        Assert.DoesNotContain(new ErrandStep(Lake, east), game.ErrandSteps(Errand.Fleet));
    }

    [Fact]
    public void No_ships_are_raised_among_those_of_somebody_under_terms()
    {
        var game = Table(Civilization.Carthage);
        Learn(game, CityElement.Port.Requirement()!.Value);
        Assert.True(game.ToggleCityElement(BlueCity, CityElement.Port, Blue));
        Assert.True(game.AddUnit(Lake, Red, UnitType.Ship));
        Set(game, Resource.Wood, 2);
        var order = new RecruitOrder(new Dictionary<UnitType, int> { [UnitType.Ship] = 1 });
        Assert.Equal(TurnRefusal.None, game.CheckRecruit(BlueCity, order));

        Assert.True(game.PlayOnPlayer(Negotiations(), Red));

        Assert.Equal(TurnRefusal.Truce, game.CheckRecruit(BlueCity, order));
    }

    [Fact]
    public void Eric_takes_no_more_settlers_ashore_than_a_field_holds()
    {
        var game = Table(Civilization.Vikings, limited: false);
        var shore = new HexCoord(2, 0);
        Assert.True(game.AddUnit(Lake, Blue, UnitType.Ship));
        Assert.True(game.AddUnit(Lake, Blue, UnitType.Ship));
        Lead(game, Lake, 1);
        foreach (var field in new[] { Lake, Lake, shore, shore })
        {
            Assert.True(game.AddUnit(field, Blue, UnitType.Settler));
        }

        Assert.Contains(new ErrandStep(Lake, shore), game.ErrandSteps(Errand.Landing));

        Assert.True(game.AddUnit(shore, Blue, UnitType.Settler));

        Assert.DoesNotContain(new ErrandStep(Lake, shore), game.ErrandSteps(Errand.Landing));
    }

    [Fact]
    public void Boxers_arm_nobody_on_a_field_full_of_army_even_with_pieces_without_number()
    {
        var game = Table(Civilization.China, limited: false);
        Learn(game, Advance.Writing, Advance.Philosophy, Advance.Voting);
        Assert.True(game.AddUnit(Beside, Blue, UnitType.Settler));
        for (var i = 0; i < 4; i++)
        {
            Assert.True(game.AddUnit(Beside, Blue, UnitType.Infantry));
        }

        Assert.Equal(TurnRefusal.ArmyFull, game.CheckExchange([new Exchange(Beside, 1, 0)]));
    }

    [Fact]
    public void Augustus_draws_both_cards_for_a_culture_token_and_an_action_of_his_city()
    {
        var game = Table(Civilization.Rome);
        Lead(game, BlueCity, 1);
        Set(game, Resource.CultureToken, 1);

        Assert.True(game.Perform(Deed.DrawCards));

        Assert.Equal((1, 1, 0), (game.ActionsTaken, game.TimesActivated(BlueCity),
            game.Amount(Blue, Resource.CultureToken)));
        Assert.Equal(TurnRefusal.CannotAfford, game.CheckDeed(Deed.DrawCards));
    }

    // a deck that deals into the hand it is asked about
    private sealed class Dealing : ICardSource
    {
        private readonly List<Card> _hand = [new("A1", CardKind.Action), new("O1", CardKind.Objective)];

        public IReadOnlyList<Card> Hand(PlayerColor color) => color == Blue ? _hand : [];

        public Card? Draw(PlayerColor color, CardKind kind, IReadOnlyCollection<string> held)
        {
            var card = new Card(kind == CardKind.Action ? "A2" : "O2", kind);
            _hand.Add(card);
            return card;
        }
    }

    [Fact]
    public void Augustus_has_one_card_of_each_kind_thrown_away_before_the_turn_ends()
    {
        var game = Table(Civilization.Rome);
        game.Cards = new Dealing();
        Lead(game, BlueCity, 1);
        Set(game, Resource.CultureToken, 1);
        List<Card> Hand() => [.. game.InHand(Blue, game.Cards!.Hand(Blue))];

        Assert.True(game.Perform(Deed.DrawCards));

        Assert.Equal(CardKind.Action, game.MustDiscard);
        Assert.False(game.CanEndTurn);
        Assert.True(game.DiscardOwed(Hand().Single(card => card.Id == "A1")));
        Assert.False(game.DiscardOwed(Hand().Single(card => card.Id == "A2")));
        Assert.Equal(CardKind.Objective, game.MustDiscard);
        Assert.True(game.DiscardOwed(Hand().Single(card => card.Id == "O1")));
        Assert.Null(game.MustDiscard);
        Assert.Equal(["A2", "O2"], Hand().Select(card => card.Id));
        Assert.True(game.CanEndTurn);
    }

    [Fact]
    public void The_calendar_puts_an_event_away_for_a_culture_token()
    {
        var game = Table(Civilization.Maya);
        Learn(game, Advance.Math, Advance.Astronomy);
        Set(game, Resource.CultureToken, 1);

        Assert.True(game.Perform(Deed.Calendar));

        Assert.Equal(0, game.Amount(Blue, Resource.CultureToken));
        Assert.Equal(0, game.ActionsTaken);
    }

    [Fact]
    public void A_sacrificed_captive_calls_off_the_event_drawn()
    {
        var game = Table(Civilization.Aztecs);
        Learn(game, Advance.Storage, Advance.Myths, Advance.Rituals);
        Set(game, Resource.Food, 6);
        foreach (var advance in new[] { Advance.Irrigation, Advance.Husbandry, Advance.Engineering })
        {
            var payment = game.PriceOf(advance).Suggest(r => game.Amount(Blue, r))!;
            Assert.True(game.BuyAdvance(advance, payment), $"{advance} was refused");
        }

        Set(game, Resource.Captive, 1);

        Assert.True(game.Perform(Deed.Sacrifice));

        Assert.Equal(0, game.Amount(Blue, Resource.Captive));
    }

    [Fact]
    public void A_sacrifice_gives_back_the_gold_of_the_card_and_comes_too_late_for_its_raid()
    {
        var game = Table(Civilization.Aztecs);
        Learn(game, Advance.Myths, Advance.Rituals);
        Set(game, Resource.Captive, 2);
        Set(game, Resource.Gold, 3);
        game.Turn.EventDue = Blue;
        game.Turn.EventGold = 2;

        Assert.True(game.Perform(Deed.Sacrifice));

        Assert.Equal(1, game.Amount(Blue, Resource.Gold));

        game.Turn.Raided = true;
        Assert.DoesNotContain(Deed.Sacrifice, game.Deeds);
        Assert.False(game.Perform(Deed.Sacrifice));
    }

    [Fact]
    public void A_sacrifice_answers_the_event_of_the_free_advance_too()
    {
        var game = Table(Civilization.Aztecs);
        Learn(game, Advance.Myths, Advance.Rituals);
        Set(game, Resource.Captive, 1);
        game.Turn.Stage = GameStage.Summary;
        game.Turn.Step = SummaryStep.FreeAdvance;
        game.Turn.SummaryHeld = true;
        game.Turn.EventDue = Blue;

        Assert.Contains(Deed.Sacrifice, game.Deeds);
        Assert.True(game.Perform(Deed.Sacrifice));
        Assert.Equal(Blue, game.Turn.EventDue);
    }

    [Fact]
    public void Boxers_arm_one_settler_and_settle_one_infantry_once_a_turn()
    {
        var game = Table(Civilization.China);
        Learn(game, Advance.Writing, Advance.Philosophy, Advance.Voting);
        var boxers = Civilization.China.Advances().Single(a => a.Power == CivPower.Boxers);
        Assert.Null(boxers.With);
        Assert.True(game.AddUnit(Beside, Blue, UnitType.Settler));
        Assert.True(game.AddUnit(Beside, Blue, UnitType.Settler));
        Assert.True(game.AddUnit(Lake, Blue, UnitType.Ship));
        Assert.True(game.AddUnit(Lake, Blue, UnitType.Infantry));
        Assert.Equal(TurnRefusal.TooMany, game.CheckExchange([new Exchange(Beside, 2, 0)]));

        Assert.True(game.Exchange([new Exchange(Beside, 1, 0), new Exchange(Lake, 0, 1)]));

        Assert.Equal(1, Units(game, Beside, UnitType.Infantry));
        Assert.Equal(1, Units(game, Beside, UnitType.Settler));
        Assert.Equal(1, Units(game, Lake, UnitType.Settler));
        Assert.Equal(1, game.ActionsTaken);
        Assert.Equal(TurnRefusal.AlreadyUsed, game.CheckExchange([new Exchange(Beside, 0, 1)]));
    }

    [Fact]
    public void Caesar_puts_infantry_into_the_city_just_taken_for_a_gold()
    {
        var game = Table(Civilization.Rome);
        Learn(game, Advance.Tactics);
        Lead(game, BlueCity, 0);
        Assert.True(game.ToggleCityElement(Beside, CityElement.Settlement, Red));
        Assert.True(game.AddUnit(BlueCity, Blue, UnitType.Infantry));
        Assert.DoesNotContain(Deed.Proconsul, game.Deeds);
        Assert.True(game.Move(BlueCity, Beside,
            new Dictionary<UnitType, int> { [UnitType.Leader] = 1, [UnitType.Infantry] = 1 }));
        Assert.Equal(Blue, game[Beside].CityElements[CityElement.Settlement]);
        // the refugees have nowhere they need to go
        game.SkipAftermath();
        Set(game, Resource.Gold, 1);
        var (taken, infantry) = (game.ActionsTaken, Units(game, Beside, UnitType.Infantry));

        Assert.True(game.Perform(Deed.Proconsul));

        Assert.Equal((taken, 0, infantry + 1),
            (game.ActionsTaken, game.Amount(Blue, Resource.Gold), Units(game, Beside, UnitType.Infantry)));
        Assert.DoesNotContain(Deed.Proconsul, game.Deeds);
    }

    [Fact]
    public void The_shogunate_plays_one_card_a_turn_on_the_side()
    {
        var game = Table(Civilization.Japan);
        Learn(game, Advance.Writing, Advance.Philosophy, Advance.Voting);
        Assert.True(game.ToggleCityElement(BlueCity, CityElement.Academy, Blue));
        static Card Ideas(string id) => new(id, CardKind.Action, "Próba")
        {
            AsAction = true,
            Effect = CardEffect.AcademyIdeas,
            Battle = BattleCard.TacticalManeuver,
        };

        Assert.True(game.PlayAcademyIdeas(Ideas("A90")));
        Assert.Equal(0, game.ActionsTaken);
        Assert.False(game.CardIsExtra(Ideas("A91")));
        Assert.True(game.PlayAcademyIdeas(Ideas("A91")));
        Assert.Equal(1, game.ActionsTaken);
    }

    [Fact]
    public void The_shogun_drafts_a_card_instead_of_a_unit()
    {
        var game = Table(Civilization.Japan);
        Learn(game, Advance.Tactics, Advance.Draft, Advance.Nationalism);
        Set(game, Resource.MoodToken, 1);
        var order = new RecruitOrder(new Dictionary<UnitType, int>(), Card: true);

        Assert.True(game.Recruit(BlueCity, order, game.RecruitPrice(BlueCity, order).Suggest(r => game.Amount(Blue, r))!));

        Assert.Equal(0, game.Amount(Blue, Resource.MoodToken));
        Assert.Contains(game.Log, entry => entry.Text.Contains("kartę akcji"));
    }

    [Fact]
    public void Acamapichtli_collects_from_his_city_for_two_mood_and_no_action()
    {
        var game = Table(Civilization.Aztecs);
        Lead(game, BlueCity, 0);
        Set(game, Resource.Food, 0);
        Set(game, Resource.MoodToken, 2);
        Harvest[] picks = [new(Beside, Resource.Food)];
        var daniny = new Activation(Royal: true);

        Assert.True(game.Collect(BlueCity, picks, how: daniny));

        Assert.Equal((1, 0, 0),
            (game.Amount(Blue, Resource.Food), game.Amount(Blue, Resource.MoodToken), game.ActionsTaken));
        Assert.NotEqual(TurnRefusal.None, game.CheckCollect(BlueCity, picks, how: daniny));
    }

    [Fact]
    public void Acamapichtli_builds_with_a_captive_for_two_resources()
    {
        var game = Table(Civilization.Aztecs);
        Assert.True(game.ToggleCityElement(new HexCoord(0, 0), CityElement.Settlement, Blue));
        Lead(game, BlueCity, 0);
        Learn(game, Advance.Writing);
        Set(game, Resource.Captive, 1);
        Set(game, Resource.Food, 1);
        Set(game, Resource.Ore, 0);
        Set(game, Resource.Wood, 0);

        Assert.True(game.Build(BlueCity, CityElement.Academy, new Dictionary<Resource, int>
        {
            [Resource.Food] = 1, [Resource.Captive] = 1,
        }));

        Assert.Equal((0, 0), (game.Amount(Blue, Resource.Food), game.Amount(Blue, Resource.Captive)));
    }

    // a deck with the gardens in it, which red holds
    private sealed class Treasury : ICardSource
    {
        public static readonly Card Gardens = new("W1", CardKind.Wonder, "Wielkie Ogrody") { Raises = Wonder.Gardens };

        private int _drawn;

        public Dictionary<PlayerColor, List<Card>> Held { get; } = new() { [Blue] = [], [Red] = [Gardens] };

        public IReadOnlyList<Card> Deck => [Gardens];

        public IReadOnlyList<Card> Hand(PlayerColor color) => Held.GetValueOrDefault(color) ?? [];

        public Card? Draw(PlayerColor color, CardKind kind, IReadOnlyCollection<string> held)
        {
            var card = new Card($"D{++_drawn}", kind);
            Held[color].Add(card);
            return card;
        }

        public bool Pass(PlayerColor from, PlayerColor to, string id)
        {
            var card = Held[from].First(c => c.Id == id);
            Held[from].Remove(card);
            Held[to].Add(card);
            return true;
        }
    }

    [Fact]
    public void Nebuchadnezzar_takes_the_gardens_from_whoever_holds_them()
    {
        var game = Table(Civilization.Babylonians);
        var cards = new Treasury();
        game.Cards = cards;
        Lead(game, BlueCity, 1);
        Set(game, Resource.Food, 2);
        var payment = game.PriceOf(Advance.Engineering).Suggest(r => game.Amount(Blue, r))!;

        Assert.True(game.BuyAdvance(Advance.Engineering, payment));

        Assert.Equal([Treasury.Gardens], cards.Held[Blue]);
        Assert.Equal(CardKind.Wonder, Assert.Single(cards.Held[Red]).Kind);
    }

    [Fact]
    public void Ahuitzotl_raises_a_wonder_for_two_captives_and_no_action()
    {
        var game = Table(Civilization.Aztecs);
        var cards = new Treasury();
        game.Cards = cards;
        cards.Held[Blue].Add(Treasury.Gardens);
        Lead(game, BlueCity, 1);
        Learn(game, Advance.Engineering, Advance.Storage, Advance.Irrigation);
        Assert.True(game.SetMood(BlueCity, Mood.Happy));
        Set(game, Resource.Captive, 2);
        var sacrifice = new Activation(Royal: true);

        Assert.Equal(TurnRefusal.None, game.CheckWonder(BlueCity, Treasury.Gardens, sacrifice));
        Assert.True(game.BuildWonder(BlueCity, Treasury.Gardens, new Dictionary<Resource, int>(), sacrifice));

        Assert.Equal((0, 0), (game.Amount(Blue, Resource.Captive), game.ActionsTaken));
    }
}
