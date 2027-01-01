using CoC.Game;

namespace CoC.Tests;

// what may lie on a field: cities and what is in them, units, and the pieces of the box
public partial class GameStateTests
{
    [Fact]
    public void Nothing_can_be_placed_during_map_setup()
    {
        var game = new GameState(5, 5);
        game.Paint(Land, Terrain.Plain);

        Assert.False(game.AddUnit(Land, PlayerColor.Blue, UnitType.Infantry));
        Assert.False(game.ToggleCityElement(Land, CityElement.Settlement, PlayerColor.Blue));
        Assert.True(game[Land].IsEmpty);
    }

    [Fact]
    public void Ship_stays_on_water()
    {
        var game = PlayableGame();

        Assert.False(game.AddUnit(Land, PlayerColor.Red, UnitType.Ship));
        Assert.True(game.AddUnit(Sea, PlayerColor.Red, UnitType.Ship));
    }

    [Fact]
    public void City_things_stay_on_land()
    {
        var game = PlayableGame();

        Assert.False(game.ToggleCityElement(Sea, CityElement.Port, PlayerColor.Red));
        Assert.False(game.ToggleWonder(Sea, Wonder.Lighthouse, PlayerColor.Red));
        Assert.False(game.SetMood(Sea, Mood.Happy));
        Assert.False(game.SetBarren(Sea, true));
        Assert.True(game[Sea].IsEmpty);
    }

    [Fact]
    public void City_element_is_added_then_recolored_then_removed()
    {
        var game = PlayableGame();
        Settle(game, Land, OtherLand);

        game.ToggleCityElement(Land, CityElement.Temple, PlayerColor.Blue);
        Assert.Equal(PlayerColor.Blue, game[Land].CityElements[CityElement.Temple]);

        game.ToggleCityElement(Land, CityElement.Temple, PlayerColor.Yellow);
        Assert.Equal(PlayerColor.Yellow, game[Land].CityElements[CityElement.Temple]);

        game.ToggleCityElement(Land, CityElement.Temple, PlayerColor.Yellow);
        Assert.False(game[Land].CityElements.ContainsKey(CityElement.Temple));
    }

    private static void Settle(GameState game, params HexCoord[] coords)
    {
        foreach (var coord in coords)
        {
            Assert.True(game.ToggleCityElement(coord, CityElement.Settlement, PlayerColor.Red));
            // happy, so that a wonder can go up; a settlement just taken off has no mood to set
            game.SetMood(coord, Mood.Happy);
        }
    }

    /// <summary>Settlements elsewhere, so that a city may grow.</summary>
    private static void Outposts(GameState game, int count) =>
        Settle(game, Enumerable.Range(0, count).Select(column => new HexCoord(column, 4)).ToArray());

    [Fact]
    public void A_field_belongs_to_its_settlement_before_the_units_on_it()
    {
        var game = PlayableGame();
        Assert.Equal(PlayerColor.Barbarians, game.ColorOf(Land));

        Assert.True(game.AddUnit(Land, PlayerColor.Red, UnitType.Infantry));
        Assert.Equal(PlayerColor.Red, game.ColorOf(Land));

        Assert.True(game.ToggleCityElement(Land, CityElement.Settlement, PlayerColor.Blue));
        Assert.Equal(PlayerColor.Blue, game.ColorOf(Land));
    }

    [Fact]
    public void Buildings_wonder_and_mood_need_a_settlement()
    {
        var game = PlayableGame();

        Assert.Equal(CityRefusal.NeedsSettlement, game.CheckToggleCityElement(Land, CityElement.Port, PlayerColor.Red));
        Assert.False(game.ToggleWonder(Land, Wonder.Wall, PlayerColor.Red));
        Assert.False(game.SetMood(Land, Mood.Happy));
        Assert.True(game[Land].IsEmpty);

        Settle(game, Land);
        Outposts(game, 2);
        Assert.True(game.ToggleCityElement(Land, CityElement.Port, PlayerColor.Red));
        Assert.True(game.ToggleWonder(Land, Wonder.Wall, PlayerColor.Red));
        Assert.True(game.SetMood(Land, Mood.Happy));
    }

    [Fact]
    public void Taking_the_settlement_off_takes_the_whole_city_with_it()
    {
        var game = PlayableGame();
        Settle(game, Land);
        Outposts(game, 3);
        game.ToggleCityElement(Land, CityElement.Temple, PlayerColor.Red);
        // another player's building, as in a city taken over
        game.ToggleCityElement(Land, CityElement.Port, PlayerColor.Blue);
        game.ToggleWonder(Land, Wonder.Wall, PlayerColor.Red);
        game.SetMood(Land, Mood.Angry);
        game.AddUnit(Land, PlayerColor.Red, UnitType.Infantry);

        Assert.True(game.ToggleCityElement(Land, CityElement.Settlement, PlayerColor.Red));

        Assert.Empty(game[Land].CityElements);
        Assert.Empty(game[Land].Wonders);
        Assert.Equal(Mood.None, game[Land].Mood);
        // the units stay, and the pieces of the city are free again
        Assert.Single(game[Land].Units);
        Assert.Null(game.FindWonder(Wonder.Wall));
    }

    [Fact]
    public void A_city_takes_four_buildings_and_keeps_them_in_the_order_they_were_built()
    {
        var game = PlayableGame();
        Settle(game, Land);
        Outposts(game, 5);
        CityElement[] built = [CityElement.Market, CityElement.Port, CityElement.Obelisk, CityElement.Temple];
        foreach (var element in built)
        {
            Assert.True(game.ToggleCityElement(Land, element, PlayerColor.Red));
        }

        Assert.Equal(CityRefusal.CityFull, game.CheckToggleCityElement(Land, CityElement.Academy, PlayerColor.Red));
        Assert.Equal(CityRefusal.CityFull, game.CheckToggleWonder(Land, Wonder.Wall, PlayerColor.Red));
        Assert.True(game.ToggleCityElement(Land, CityElement.Port, PlayerColor.Blue));

        Assert.Equal([CityElement.Settlement, .. built], game[Land].CityElements.Keys);
        var restored = GameSave.TryDeserialize(GameSave.Serialize(game))!;
        Assert.Equal([CityElement.Settlement, .. built], restored[Land].CityElements.Keys);
    }

    [Fact]
    public void A_wonder_takes_one_of_the_four_places()
    {
        var game = PlayableGame();
        Settle(game, Land);
        Outposts(game, 5);
        game.ToggleWonder(Land, Wonder.Wall, PlayerColor.Red);
        game.ToggleCityElement(Land, CityElement.Port, PlayerColor.Red);
        game.ToggleCityElement(Land, CityElement.Temple, PlayerColor.Red);
        game.ToggleCityElement(Land, CityElement.Market, PlayerColor.Red);

        Assert.Equal(5, game[Land].CitySize);
        Assert.Equal(CityRefusal.CityFull, game.CheckToggleCityElement(Land, CityElement.Academy, PlayerColor.Red));
        // a second wonder would need a place of its own
        Assert.False(game.ToggleWonder(Land, Wonder.Pyramid, PlayerColor.Red));
        Assert.Equal(5, game[Land].CitySize);
    }

    [Fact]
    public void A_city_is_no_bigger_than_the_number_of_its_owners_settlements()
    {
        var game = PlayableGame();
        Settle(game, Land);

        // the settlement alone is size 1: nothing fits next to it
        Assert.Equal(CityRefusal.CityTooBig, game.CheckToggleCityElement(Land, CityElement.Port, PlayerColor.Red));
        Assert.Equal(CityRefusal.CityTooBig, game.CheckToggleWonder(Land, Wonder.Wall, PlayerColor.Red));

        // another player's settlements do not count, whoever owns the building
        Assert.True(game.ToggleCityElement(OtherLand, CityElement.Settlement, PlayerColor.Blue));
        Assert.False(game.ToggleCityElement(Land, CityElement.Port, PlayerColor.Blue));

        Outposts(game, 1);
        Assert.True(game.ToggleCityElement(Land, CityElement.Port, PlayerColor.Red));
        Assert.False(game.ToggleWonder(Land, Wonder.Wall, PlayerColor.Red));
    }

    [Fact]
    public void A_city_keeps_what_it_has_when_its_owner_loses_a_settlement_but_cannot_grow()
    {
        var game = PlayableGame();
        Settle(game, Land);
        Outposts(game, 3);
        game.ToggleCityElement(Land, CityElement.Port, PlayerColor.Red);
        game.ToggleWonder(Land, Wonder.Wall, PlayerColor.Red);

        Outposts(game, 3); // toggles the three off again

        Assert.Equal((1, 3), (game.SettlementCount(PlayerColor.Red), game[Land].CitySize));
        Assert.Equal(CityRefusal.CityTooBig, game.CheckToggleCityElement(Land, CityElement.Temple, PlayerColor.Red));
        Assert.True(game.ToggleCityElement(Land, CityElement.Port, PlayerColor.Blue));
        Assert.True(game.ToggleWonder(Land, Wonder.Wall, PlayerColor.Red));
        // what was taken down cannot go back up
        Assert.False(game.ToggleWonder(Land, Wonder.Wall, PlayerColor.Red));
    }

    [Fact]
    public void Each_wonder_exists_only_once_on_the_map()
    {
        var game = PlayableGame();
        Settle(game, Land, OtherLand);
        game.ToggleWonder(Land, Wonder.Pyramid, PlayerColor.Blue);

        Assert.False(game.ToggleWonder(OtherLand, Wonder.Pyramid, PlayerColor.Red));
        Assert.Empty(game[OtherLand].Wonders);
        Assert.Equal(Land, game.FindWonder(Wonder.Pyramid));
    }

    [Fact]
    public void A_city_holds_several_wonders_each_in_a_place_of_its_own()
    {
        var game = PlayableGame();
        Settle(game, Land, OtherLand);
        Outposts(game, 2);
        Assert.True(game.ToggleWonder(Land, Wonder.Pyramid, PlayerColor.Blue));
        Assert.True(game.ToggleWonder(Land, Wonder.Wall, PlayerColor.Blue));

        Assert.Equal([Wonder.Pyramid, Wonder.Wall], game[Land].Wonders.Select(w => w.Type));
        Assert.Equal(3, game[Land].CitySize);
        // taken off, a wonder is free for another city
        Assert.True(game.ToggleWonder(Land, Wonder.Pyramid, PlayerColor.Blue));
        Assert.Equal(Wonder.Wall, Assert.Single(game[Land].Wonders).Type);
        Assert.True(game.ToggleWonder(OtherLand, Wonder.Pyramid, PlayerColor.Red));
    }

    [Fact]
    public void Units_are_counted_per_color_and_type()
    {
        var game = PlayableGame();
        game.AddUnit(Land, PlayerColor.Purple, UnitType.Infantry);
        game.AddUnit(Land, PlayerColor.Purple, UnitType.Infantry);
        game.AddUnit(Land, PlayerColor.Purple, UnitType.Cavalry);

        game.RemoveUnit(Land, PlayerColor.Purple, UnitType.Infantry);

        Assert.Equal(1, game[Land].Units[(PlayerColor.Purple, UnitType.Infantry)]);
        Assert.Equal(1, game[Land].Units[(PlayerColor.Purple, UnitType.Cavalry)]);
        Assert.False(game.RemoveUnit(Land, PlayerColor.Red, UnitType.Infantry));
    }

    private static void Add(GameState game, HexCoord coord, PlayerColor color, UnitType type, int count)
    {
        for (var i = 0; i < count; i++)
        {
            Assert.True(game.AddUnit(coord, color, type), $"{color} {type} #{i + 1} was refused");
        }
    }

    [Fact]
    public void Four_military_units_fit_on_land_and_a_fifth_only_in_the_army_of_Xerxes()
    {
        var game = PlayableGame();
        Add(game, Land, PlayerColor.Red, UnitType.Infantry, 2);
        Add(game, Land, PlayerColor.Red, UnitType.Elephant, 1);
        Add(game, Land, PlayerColor.Red, UnitType.Cavalry, 1);

        Assert.Equal(UnitRefusal.ArmyFull, game.CheckAddUnit(Land, PlayerColor.Red, UnitType.Infantry));
        Assert.False(game.AddUnit(Land, PlayerColor.Red, UnitType.Cavalry));
        Add(game, Land, PlayerColor.Red, UnitType.Settler, 2);
        // any other leader is one of the four
        Assert.Equal(UnitRefusal.ArmyFull, game.CheckAddUnit(Land, PlayerColor.Red, UnitType.Leader));

        // Xerxes leads five
        Assert.True(game.SetCivilization(PlayerColor.Red, Civilization.Persia));
        Assert.True(game.RemoveUnit(Land, PlayerColor.Red, UnitType.Cavalry));
        Add(game, Land, PlayerColor.Red, UnitType.Leader, 1);
        game.Turn.Leaders[PlayerColor.Red] = [2];
        Add(game, Land, PlayerColor.Red, UnitType.Cavalry, 1);
        Assert.False(game.AddUnit(Land, PlayerColor.Red, UnitType.Infantry));
        Assert.Equal(5, game[Land].ArmySize);

        // taken off and put back, he is still the one who leads five
        Assert.True(game.RemoveUnit(Land, PlayerColor.Red, UnitType.Leader));
        Add(game, Land, PlayerColor.Red, UnitType.Leader, 1);
        Assert.Equal(5, game[Land].ArmySize);
    }

    [Fact]
    public void The_leader_is_one_of_the_four()
    {
        var game = PlayableGame();
        Add(game, Land, PlayerColor.Red, UnitType.Leader, 1);
        Add(game, Land, PlayerColor.Red, UnitType.Infantry, 3);

        Assert.False(game.AddUnit(Land, PlayerColor.Red, UnitType.Infantry));
        Assert.True(game.RemoveUnit(Land, PlayerColor.Red, UnitType.Leader));
        Add(game, Land, PlayerColor.Red, UnitType.Infantry, 1);
        Assert.False(game.AddUnit(Land, PlayerColor.Red, UnitType.Infantry));
    }

    [Fact]
    public void A_player_has_one_leader_on_the_map()
    {
        var game = PlayableGame();
        Add(game, Land, PlayerColor.Blue, UnitType.Leader, 1);

        Assert.Equal(UnitRefusal.LeaderAlreadyOnMap, game.CheckAddUnit(OtherLand, PlayerColor.Blue, UnitType.Leader));
        Assert.Equal(UnitRefusal.LeaderAlreadyOnMap, game.CheckAddUnit(Land, PlayerColor.Blue, UnitType.Leader));
        Assert.True(game.AddUnit(OtherLand, PlayerColor.Red, UnitType.Leader));
    }

    [Fact]
    public void Units_of_only_one_player_stand_on_a_field_but_buildings_mix()
    {
        var game = PlayableGame();
        game.ToggleCityElement(Land, CityElement.Settlement, PlayerColor.Blue);
        game.ToggleCityElement(OtherLand, CityElement.Settlement, PlayerColor.Blue);
        game.ToggleCityElement(Land, CityElement.Temple, PlayerColor.Yellow);
        Add(game, Land, PlayerColor.Red, UnitType.Infantry, 1);

        Assert.Equal(UnitRefusal.OtherPlayer, game.CheckAddUnit(Land, PlayerColor.Blue, UnitType.Settler));
        Assert.False(game.AddUnit(Land, PlayerColor.Barbarians, UnitType.Infantry));
        Assert.Equal(2, game[Land].CityElements.Count);

        game.RemoveUnit(Land, PlayerColor.Red, UnitType.Infantry);
        Assert.True(game.AddUnit(Land, PlayerColor.Blue, UnitType.Infantry));
    }

    [Fact]
    public void At_sea_land_units_need_ships_and_the_army_limit_does_not_apply()
    {
        var game = PlayableGame();
        Assert.Equal(UnitRefusal.NoRoomOnShips, game.CheckAddUnit(Sea, PlayerColor.Red, UnitType.Infantry));

        Add(game, Sea, PlayerColor.Red, UnitType.Ship, 4);
        Add(game, Sea, PlayerColor.Red, UnitType.Infantry, 7);
        Add(game, Sea, PlayerColor.Red, UnitType.Settler, 1);

        Assert.Equal(UnitRefusal.NoRoomOnShips, game.CheckAddUnit(Sea, PlayerColor.Red, UnitType.Infantry));
        Assert.False(game.RemoveUnit(Sea, PlayerColor.Red, UnitType.Ship));
        game.RemoveUnit(Sea, PlayerColor.Red, UnitType.Infantry);
        game.RemoveUnit(Sea, PlayerColor.Red, UnitType.Settler);
        Assert.True(game.RemoveUnit(Sea, PlayerColor.Red, UnitType.Ship));
    }

    [Fact]
    public void Barbarians_have_no_city_element_but_the_settlement()
    {
        var game = PlayableGame();

        Assert.True(game.ToggleCityElement(Land, CityElement.Settlement, PlayerColor.Barbarians));
        Assert.False(game.ToggleCityElement(Land, CityElement.Port, PlayerColor.Barbarians));
        Assert.False(game.ToggleWonder(Land, Wonder.Wall, PlayerColor.Barbarians));

        // nobody builds in their city, however many settlements barbarians have
        Assert.True(game.ToggleCityElement(OtherLand, CityElement.Settlement, PlayerColor.Barbarians));
        Assert.Equal(CityRefusal.BarbarianCity,
            game.CheckToggleCityElement(Land, CityElement.Temple, PlayerColor.Red));
        Assert.Equal(CityRefusal.BarbarianCity, game.CheckToggleWonder(Land, Wonder.Wall, PlayerColor.Red));
        Assert.Equal(1, game[Land].CitySize);
    }

    [Fact]
    public void Barbarians_cannot_take_over_a_city_that_has_buildings()
    {
        var game = PlayableGame();
        Settle(game, Land, OtherLand);
        game.ToggleCityElement(Land, CityElement.Temple, PlayerColor.Red);

        Assert.Equal(CityRefusal.SettlementInUse,
            game.CheckToggleCityElement(Land, CityElement.Settlement, PlayerColor.Barbarians));
    }

    [Theory]
    [InlineData(UnitType.Settler)]
    [InlineData(UnitType.Leader)]
    public void Barbarians_have_no_settlers_or_leaders(UnitType type)
    {
        var game = PlayableGame();

        Assert.Equal(UnitRefusal.NotForBarbarians, game.CheckAddUnit(Land, PlayerColor.Barbarians, type));
        Assert.True(game.AddUnit(Sea, PlayerColor.Barbarians, UnitType.Ship));
    }

    private static GameState AllPlain(bool limited)
    {
        var game = new GameState(5, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, hex.Coord.Row > 0 ? Terrain.Plain : Terrain.Water);
        }

        game.SetLimitedPieces(limited);
        game.Play();
        RevealAll(game);
        LearnToBuild(game);
        return game;
    }

    /// <summary>The n-th field below the top row (which stays water).</summary>
    private static HexCoord Plain(int n) => new(n % 5, 1 + n / 5);

    [Fact]
    public void Limited_pieces_is_on_by_default_and_chosen_only_during_map_setup()
    {
        var game = new GameState(5, 5);
        Assert.True(game.LimitedPieces);

        Assert.True(game.SetLimitedPieces(false));
        game.Play();
        Assert.False(game.SetLimitedPieces(true));
        game.Reset();
        Assert.False(game.LimitedPieces);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_player_has_only_the_units_of_the_box_when_limited(bool limited)
    {
        var game = AllPlain(limited);
        for (var i = 0; i < 4; i++)
        {
            Add(game, Plain(i), PlayerColor.Red, UnitType.Infantry, 4);
        }

        Add(game, new HexCoord(0, 0), PlayerColor.Red, UnitType.Ship, 4);

        Assert.Equal(!limited, game.AddUnit(Plain(4), PlayerColor.Red, UnitType.Infantry));
        Assert.Equal(!limited, game.AddUnit(new HexCoord(1, 0), PlayerColor.Red, UnitType.Ship));
        Assert.True(game.AddUnit(Plain(5), PlayerColor.Blue, UnitType.Infantry));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_field_takes_no_more_than_four_settlers(bool limited)
    {
        var game = AllPlain(limited);
        Add(game, Plain(0), PlayerColor.Red, UnitType.Settler, GameState.SettlerLimit);

        // with limited pieces the box is empty by then; without them it is the field that is full
        Assert.Equal(limited ? UnitRefusal.NoPieceLeft : UnitRefusal.SettlersFull,
            game.CheckAddUnit(Plain(0), PlayerColor.Red, UnitType.Settler));
        Assert.False(game.AddUnit(Plain(0), PlayerColor.Red, UnitType.Settler));
        Assert.Equal(!limited, game.AddUnit(Plain(1), PlayerColor.Red, UnitType.Settler));
    }

    [Fact]
    public void A_removed_unit_goes_back_to_the_box()
    {
        var game = AllPlain(limited: true);
        Add(game, Plain(0), PlayerColor.Red, UnitType.Settler, 4);
        Assert.Equal(UnitRefusal.NoPieceLeft, game.CheckAddUnit(Plain(1), PlayerColor.Red, UnitType.Settler));

        game.RemoveUnit(Plain(0), PlayerColor.Red, UnitType.Settler);

        Assert.True(game.AddUnit(Plain(1), PlayerColor.Red, UnitType.Settler));
    }

    [Theory]
    [InlineData(true, CityElement.Settlement, PlayerColor.Blue, 7)]
    [InlineData(true, CityElement.Temple, PlayerColor.Blue, 5)]
    [InlineData(true, CityElement.Settlement, PlayerColor.Barbarians, 10)]
    [InlineData(false, CityElement.Settlement, PlayerColor.Blue, 15)]
    public void City_elements_are_counted_per_color(bool limited, CityElement element, PlayerColor color, int fits)
    {
        var game = AllPlain(limited);
        if (element != CityElement.Settlement)
        {
            Settle(game, Enumerable.Range(0, fits + 2).Select(Plain).ToArray());
        }

        for (var i = 0; i < fits; i++)
        {
            Assert.True(game.ToggleCityElement(Plain(i), element, color));
        }

        game.ToggleCityElement(Plain(fits), element, PlayerColor.Yellow);

        // one more, both on an empty field and by repainting somebody else's piece
        Assert.Equal(!limited, game.CheckToggleCityElement(Plain(fits + 1), element, color) == CityRefusal.None);
        Assert.Equal(!limited, game.CheckToggleCityElement(Plain(fits), element, color) == CityRefusal.None);
        Assert.True(game.ToggleCityElement(Plain(0), element, color));
    }

    [Fact]
    public void Barren_markers_never_run_out()
    {
        // the box has six, but anything can stand in for the next one
        var game = AllPlain(limited: true);

        for (var i = 0; i < 12; i++)
        {
            Assert.True(game.SetBarren(Plain(i), true));
        }

        Assert.Equal(12, game.Hexes.Count(h => h.IsBarren));
    }

    [Fact]
    public void Barren_marker_does_not_go_on_wasteland()
    {
        var game = new GameState(5, 5);
        game.Paint(Land, Terrain.Wasteland);
        game.Play();

        Assert.False(game.SetBarren(Land, true));
        Assert.False(game[Land].IsBarren);
    }
}
