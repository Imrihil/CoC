using CoC.Game;

namespace CoC.Tests;

public class CivilizationTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;

    private static readonly HexCoord BlueCity = new(1, 2);
    private static readonly HexCoord RedCity = new(7, 2);

    // whatever is drawn is the one at this place among those left
    private sealed class Lot(int place) : Random
    {
        public override int Next(int minValue, int maxValue) => place;
    }

    [Fact]
    public void The_tabs_of_a_civilization_s_leaders_tell_them_apart()
    {
        foreach (var civilization in Enum.GetValues<Civilization>())
        {
            var initials = civilization.LeaderInitials();
            Assert.Equal(civilization.Leaders().Count, initials.Distinct().Count());
        }

        Assert.Equal(["GJC", "OA", "S"], Civilization.Rome.LeaderInitials());
        Assert.Equal(["D", "Hanni"], Civilization.Carthage.LeaderInitials().Where(i => i is "D" or "Hanni").Order());
    }

    private static GameState Table(Civilization? blue = Civilization.Huns)
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        if (blue is not null)
        {
            Assert.True(game.SetCivilization(Blue, blue));
        }

        // the leaders here come by lot; picking them is with the variants
        Assert.True(game.SetVariants(new Variants(RandomLeaders: true)));
        Assert.True(game.AcceptMap());
        return game;
    }

    private static void RecruitLeader(GameState game, Lot lot)
    {
        foreach (var token in (Resource[])[Resource.MoodToken, Resource.CultureToken])
        {
            if (game.Amount(Blue, token) == 0)
            {
                Assert.True(game.ChangeAmount(Blue, token, 1));
            }
        }

        var order = new RecruitOrder(new Dictionary<UnitType, int> { [UnitType.Leader] = 1 });
        var payment = new Dictionary<Resource, int> { [Resource.MoodToken] = 1, [Resource.CultureToken] = 1 };
        Assert.True(game.Recruit(BlueCity, order, payment, draw: lot));
    }

    [Fact]
    public void Every_civilization_has_a_name_four_advances_and_three_leaders_of_its_own()
    {
        var civilizations = Enum.GetValues<Civilization>();

        // the boards list them in the order of their enums, so none is missing and none is on two boards
        Assert.Equal(Enum.GetValues<CivPower>(), civilizations.SelectMany(c => c.Advances()).Select(a => a.Power));
        Assert.Equal(Enum.GetValues<Leader>(), civilizations.SelectMany(c => c.Leaders()).Select(l => l.Leader));
        foreach (var civilization in civilizations)
        {
            Assert.Equal(Civilizations.AdvancesEach, civilization.Advances().Count);
            Assert.Equal(Civilizations.LeadersEach, civilization.Leaders().Count);
            Assert.All(civilization.Advances(), a => Assert.NotEmpty(a.Text));
            Assert.All(civilization.Leaders(), l => Assert.NotEmpty(l.Text));
            Assert.False(string.IsNullOrEmpty(Labels.Of(civilization)));
        }
    }

    [Fact]
    public void One_civilization_goes_to_one_player()
    {
        var game = Table();

        Assert.False(game.SetCivilization(Red, Civilization.Huns));
        Assert.True(game.SetCivilization(Red, Civilization.Rome));
        Assert.Equal(Civilization.Huns, game.CivilizationOf(Blue));
        Assert.False(game.SetCivilization(PlayerColor.Barbarians, Civilization.Egypt));
    }

    [Fact]
    public void Advances_of_the_civilization_come_with_their_own_and_score()
    {
        var game = Table();
        var looters = Civilization.Huns.Advances().Single(a => a.With == Advance.Tactics);
        var tribes = Civilization.Huns.Advances().Single(a => a.With is null);
        var points = game.Points(Blue);
        var cubes = game.EventCubesLeft(Blue);

        Assert.False(game.HasCivAdvance(Blue, looters));
        Assert.True(game.ToggleAdvance(Blue, Advance.Tactics));

        Assert.True(game.HasCivAdvance(Blue, looters));
        Assert.False(game.HasCivAdvance(Blue, tribes));
        // half for the advance and half for what came with it, and no cube for the latter
        Assert.Equal((points + 1, cubes), (game.Points(Blue), game.EventCubesLeft(Blue)));

        Assert.True(game.ToggleAdvance(Blue, Advance.Draft));
        Assert.True(game.ToggleAdvance(Blue, Advance.Nationalism));
        Assert.True(game.HasCivAdvance(Blue, tribes));
    }

    [Fact]
    public void A_recruited_leader_is_drawn_from_those_not_had_yet()
    {
        var game = Table();

        RecruitLeader(game, new Lot(1));

        Assert.Equal(1, game.CurrentLeader(Blue));
        Assert.Contains(game.Log, entry => entry.Text == "Przywódca: Ruas");
        Assert.False(game.CanUndo);

        // a new one takes the place of the old, which does not come back
        RecruitLeader(game, new Lot(1));
        Assert.Equal([1, 2], game.LeadersDrawn(Blue));
        Assert.Equal(2, game.CurrentLeader(Blue));

        Assert.True(game.EndTurn());
        Assert.True(game.EndTurn());
        RecruitLeader(game, new Lot(0));
        Assert.Equal([1, 2, 0], game.LeadersDrawn(Blue));

        var order = new RecruitOrder(new Dictionary<UnitType, int> { [UnitType.Leader] = 1 });
        Assert.Equal(TurnRefusal.NoLeaderLeft, game.CheckRecruit(BlueCity, order));
    }

    [Fact]
    public void Civilizations_and_leaders_are_saved_with_the_game()
    {
        var game = Table();
        RecruitLeader(game, new Lot(2));

        var loaded = GameSave.TryDeserialize(GameSave.Serialize(game));

        Assert.NotNull(loaded);
        Assert.Equal(Civilization.Huns, loaded.CivilizationOf(Blue));
        Assert.Equal(2, loaded.CurrentLeader(Blue));
        Assert.Null(loaded.CivilizationOf(Red));
    }

    // a map drawn with a starting field for blue and one for red
    private static GameState Drawn()
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        return game;
    }

    [Fact]
    public void By_lot_everybody_gets_a_civilization_of_their_own()
    {
        var game = Drawn();
        Assert.True(game.SetCivilizationMode(CivilizationMode.Random));

        // the same lot for both, who still may not have the same board
        Assert.True(game.AcceptMap(new Lot(0)));

        Assert.NotNull(game.CivilizationOf(Blue));
        Assert.NotNull(game.CivilizationOf(Red));
        Assert.NotEqual(game.CivilizationOf(Blue), game.CivilizationOf(Red));
    }

    // the four fields of the starting tile the field is on
    private static List<HexCoord> Tile(GameState game, HexCoord start) =>
        Tiling.Groups(game.Hexes.Where(h => h.IsStartTile).Select(h => h.Coord)).Single(t => t.Contains(start)).ToList();

    [Fact]
    public void Carthage_starts_with_the_sea_behind_its_field_instead_of_the_wasteland()
    {
        var game = new GameState(5, 5);
        Assert.True(game.UseStandardMap(2));
        var tile = Tile(game, Assert.Single(game.StartFields(Blue)));
        var back = Assert.Single(tile, at => game[at].Terrain == Terrain.Wasteland);

        Assert.True(game.SetCivilization(Blue, Civilization.Carthage));
        Assert.Equal(Terrain.Water, game[back].Terrain);
        Assert.DoesNotContain(tile, at => game[at].Terrain == Terrain.Wasteland);

        Assert.True(game.SetCivilization(Blue, Civilization.Rome));
        Assert.Equal(Terrain.Wasteland, game[back].Terrain);
    }

    [Fact]
    public void Carthage_drawn_by_lot_gets_its_sea_too()
    {
        var game = new GameState(5, 5);
        Assert.True(game.UseStandardMap(2));
        Assert.True(game.SetCivilizationMode(CivilizationMode.Random));

        Assert.True(game.AcceptMap(new Drawing((int)Civilization.Carthage)));

        var carthage = game.TurnOrder.Single(color => game.CivilizationOf(color) == Civilization.Carthage);
        var city = game.Hexes.Single(h => h.CityElements.GetValueOrDefault(CityElement.Settlement) == carthage
                                          && h.CityElements.Count > 0).Coord;
        var terrain = Tile(game, city).Select(at => game[at].Terrain).Order();
        Assert.Equal([Terrain.Water, Terrain.Plain, Terrain.Forest, Terrain.Mountains], terrain);
    }

    // the one at this place, or the last there is
    private sealed class Drawing(int place) : Random
    {
        public override int Next(int minValue, int maxValue) => Math.Min(place, maxValue - 1);
    }

    [Fact]
    public void Whoever_has_none_picked_gets_one_by_lot()
    {
        var game = Drawn();
        Assert.True(game.SetCivilization(Red, Civilization.Aztecs));
        Assert.Equal(CivilizationMode.Chosen, game.CivilizationMode);

        Assert.True(game.AcceptMap(new Lot(0)));

        Assert.Equal(Civilization.Aztecs, game.CivilizationOf(Red));
        Assert.Equal(Civilization.Babylonians, game.CivilizationOf(Blue));
    }

    [Fact]
    public void Choosing_starts_from_a_proposal_for_everybody_at_the_table()
    {
        var game = Drawn();
        game.Lots = new Lot(0);

        Assert.True(game.SetCivilizationMode(CivilizationMode.Chosen));

        Assert.Equal(Civilization.Aztecs, game.CivilizationOf(Blue));
        Assert.Equal(Civilization.Babylonians, game.CivilizationOf(Red));

        // whoever joins later is offered one too
        Assert.True(game.ToggleStartField(new HexCoord(4, 4), PlayerColor.Purple));
        Assert.Equal(Civilization.Celts, game.CivilizationOf(PlayerColor.Purple));
    }

    [Fact]
    public void Asking_for_the_chosen_ones_again_draws_them_anew()
    {
        var game = Drawn();
        game.Lots = new Lot(0);
        Assert.True(game.SetCivilizationMode(CivilizationMode.Chosen));
        Assert.True(game.SetCivilization(Blue, Civilization.Huns));

        game.Lots = new Lot(3);
        Assert.True(game.SetCivilizationMode(CivilizationMode.Chosen));

        Assert.Equal(Civilization.China, game.CivilizationOf(Blue));
        Assert.NotEqual(Civilization.China, game.CivilizationOf(Red));
        // the other ways are not drawn again
        Assert.True(game.SetCivilizationMode(CivilizationMode.Random));
        Assert.False(game.SetCivilizationMode(CivilizationMode.Random));
    }

    [Fact]
    public void A_field_moved_keeps_the_civilization_of_its_player()
    {
        var game = Drawn();
        game.Lots = new Lot(0);
        game.SetCivilizationMode(CivilizationMode.Chosen);
        Assert.True(game.SetCivilization(Blue, Civilization.Huns));

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(new HexCoord(4, 4), Blue));

        Assert.Equal(Civilization.Huns, game.CivilizationOf(Blue));
    }

    [Fact]
    public void Picks_are_dropped_when_nobody_is_to_have_a_civilization()
    {
        var game = Drawn();
        Assert.True(game.SetCivilization(Blue, Civilization.Huns));
        Assert.True(game.SetCivilizationMode(CivilizationMode.None));
        // kept in case the mode comes back
        Assert.Equal(Civilization.Huns, game.CivilizationOf(Blue));

        Assert.True(game.AcceptMap(new Lot(0)));

        Assert.Null(game.CivilizationOf(Blue));
        Assert.Null(game.CivilizationOf(Red));
        Assert.False(game.SetCivilizationMode(CivilizationMode.Random));
    }

    [Theory]
    [InlineData(CivilizationMode.None)]
    [InlineData(CivilizationMode.Chosen)]
    [InlineData(CivilizationMode.Random)]
    public void The_way_to_get_civilizations_is_saved_with_a_map(CivilizationMode mode)
    {
        var game = Drawn();
        game.SetCivilizationMode(mode);

        var loaded = GameSave.TryDeserialize(GameSave.Serialize(game));

        Assert.NotNull(loaded);
        Assert.Equal(mode, loaded.CivilizationMode);
    }

    [Fact]
    public void Without_a_civilization_a_leader_is_just_a_piece()
    {
        var game = Table(blue: null);

        RecruitLeader(game, new Lot(0));

        Assert.Empty(game.LeadersDrawn(Blue));
        Assert.Null(game.CurrentLeader(Blue));
        Assert.True(game.CanUndo);
    }

    [Fact]
    public void A_leader_put_on_the_map_by_hand_is_drawn_unless_one_is_waiting()
    {
        var game = Table();

        // with no figure on the map there is nobody to choose
        Assert.False(game.ChooseLeader(Blue, 2));
        Assert.True(game.AddUnit(BlueCity, Blue, UnitType.Leader, new Random(1)));
        var first = game.CurrentLeader(Blue)!.Value;
        var (second, third) = ((first + 1) % 3, (first + 2) % 3);
        // there is nothing to do to the one on the map
        Assert.False(game.ChooseLeader(Blue, first));
        Assert.False(game.ReturnLeader(Blue, first));
        Assert.False(game.DiscardLeader(Blue, first));

        // another takes the figure over, and the one before is gone
        Assert.True(game.ChooseLeader(Blue, second));
        Assert.Equal((LeaderState.OnMap, LeaderState.Lost), (game.StateOf(Blue, second), game.StateOf(Blue, first)));

        // with the figure off the map the leader waits for it, and comes back with it
        Assert.True(game.RemoveUnit(BlueCity, Blue, UnitType.Leader));
        Assert.Equal(LeaderState.Chosen, game.StateOf(Blue, second));
        Assert.False(game.ChooseLeader(Blue, third));
        Assert.True(game.AddUnit(BlueCity, Blue, UnitType.Leader));
        Assert.Equal(second, game.CurrentLeader(Blue));

        // the one waiting can be given up; then the next figure draws one of those still to be had
        Assert.True(game.RemoveUnit(BlueCity, Blue, UnitType.Leader));
        Assert.True(game.DiscardLeader(Blue, second));
        Assert.Equal(LeaderState.Lost, game.StateOf(Blue, second));
        Assert.True(game.AddUnit(BlueCity, Blue, UnitType.Leader));
        Assert.Equal(third, game.CurrentLeader(Blue));

        // with all three gone, the last with the whole field, no figure is added until one is put back. The only
        // city cannot be cleared, so there is another first
        var other = BlueCity.Neighbours().First(next => game.Contains(next) && !game[next].IsFaceDown);
        Assert.True(game.ToggleCityElement(other, CityElement.Settlement, Blue));
        Assert.True(game.ClearHex(BlueCity));
        Assert.True(game.DiscardLeader(Blue, third));
        Assert.Equal(UnitRefusal.NoLeaderLeft, game.CheckAddUnit(BlueCity, Blue, UnitType.Leader));
        Assert.True(game.ReturnLeader(Blue, third));
        // those gone before stay gone
        Assert.Equal((LeaderState.Lost, LeaderState.Lost), (game.StateOf(Blue, first), game.StateOf(Blue, second)));
        Assert.True(game.AddUnit(BlueCity, Blue, UnitType.Leader));
        Assert.Equal(third, game.CurrentLeader(Blue));
    }

    [Fact]
    public void A_player_with_a_civilization_is_named_by_it_instead_of_the_color()
    {
        var game = Table(Civilization.Egypt);

        Assert.Equal("Egipt", game.Called(Blue));
        Assert.Equal("Wybiera pierwszego gracza: Egipt", LogPolish.Of(new(LogCode.IboChoosesFirst, Blue), game));
        Assert.Equal("wygrywa Egipt (3 pkt)", LogPolish.Of(new(LogCode.WinsGame, Blue, 3m), game));
        // a color with no civilization keeps its name, and so does one read without the game
        Assert.Equal("Czerwony", game.Called(Red));
        Assert.Equal("wygrywa Niebieski (3 pkt)", LogPolish.Of(new(LogCode.WinsGame, Blue, 3m)));

        // the civilizations that are many take the plural
        Assert.True(game.SetCivilization(Red, Civilization.Phoenicians));
        Assert.Equal("wygrywają Fenicjanie (3 pkt)", LogPolish.Of(new(LogCode.WinsGame, Red, 3m), game));
    }
}
