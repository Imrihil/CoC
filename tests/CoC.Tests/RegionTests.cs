using CoC.Game;

namespace CoC.Tests;

public class RegionTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;

    private static readonly HexCoord BlueCity = new(1, 2);
    private static readonly HexCoord East = new(2, 2);
    private static readonly HexCoord FarRedCity = new(7, 2);

    private static List<List<HexCoord>> Regions(GameState game) =>
        [.. game.FieldRegions.GroupBy(at => at.Value, at => at.Key).Select(group => group.ToList())];

    private static bool HangTogether(List<HexCoord> fields)
    {
        var reached = new HashSet<HexCoord> { fields[0] };
        while (fields.Any(at => !reached.Contains(at) && at.Neighbours().Any(reached.Contains)))
        {
            reached.UnionWith(fields.Where(at => at.Neighbours().Any(reached.Contains)).ToList());
        }

        return reached.Count == fields.Count;
    }

    [Fact]
    public void A_drawn_map_is_divided_only_when_asked()
    {
        var game = new GameState(6, 4);
        Assert.False(game.CanDivide);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        Assert.False(game.IsDivided);
        Assert.True(game.Divide());
        Assert.True(game.IsDivided);
        Assert.False(game.Divide());

        // other terrain leaves the tiles as they are; a field less does not
        Assert.True(game.Paint(BlueCity, Terrain.Forest));
        Assert.True(game.IsDivided);
        Assert.True(game.Paint(BlueCity, Terrain.None));
        Assert.False(game.IsDivided);
        Assert.True(game.CanDivide);
    }

    [Fact]
    public void A_standard_table_comes_divided()
    {
        Assert.True(GameState.Standard().IsDivided);

        var game = new GameState(6, 4);
        Assert.True(game.UseStandardMap(3));
        Assert.True(game.IsDivided);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Whether_the_map_is_divided_is_saved_with_it(bool divided)
    {
        var game = new GameState(6, 4);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        if (divided)
        {
            game.Divide();
        }

        var loaded = GameSave.TryDeserialize(GameSave.Serialize(game));

        Assert.NotNull(loaded);
        Assert.Equal(divided, loaded.IsDivided);
    }

    // blue has the civilization; every field is a plain unless named as water
    private static GameState Table(Civilization civilization)
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(FarRedCity, Red));
        Assert.True(game.SetCivilization(Blue, civilization));
        Assert.True(AcceptWithInfantry(game));
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        return game;
    }

    [Theory]
    [InlineData(2, 10)]
    [InlineData(3, 15)]
    [InlineData(4, 18)]
    [InlineData(5, 22)]
    [InlineData(6, 30)]
    [InlineData(7, 31)]
    [InlineData(8, 34)]
    public void A_standard_map_is_made_of_tiles_of_four_fields(int players, int tiles)
    {
        var game = new GameState(5, 5);
        Assert.True(game.UseStandardMap(players));

        var regions = Regions(game);

        Assert.Equal(tiles, regions.Count);
        Assert.All(regions, region => Assert.Equal(4, region.Count));
        Assert.All(regions, region => Assert.True(HangTogether(region)));
        // a starting tile is a region of its own, and so is each tile of the sea in the middle
        Assert.All(regions, region => Assert.Single(region.Select(at => game[at].IsStartTile).Distinct()));
        Assert.All(regions, region =>
            Assert.Single(region.Select(at => game[at].Terrain == Terrain.Water).Distinct()));
    }

    [Fact]
    public void A_standard_map_keeps_its_tiles_wherever_it_lies()
    {
        var table = new GameState(5, 5);
        Assert.True(table.UseStandardMap(3));
        var expected = Regions(table);

        // one row down and two fields right, which shifts the other rows
        static HexCoord Moved(HexCoord at) => new(at.Column + 2 + (at.Row % 2), at.Row + 1);
        var game = new GameState(20, 20);
        foreach (var hex in table.Hexes.Where(h => h.IsField))
        {
            game.Paint(Moved(hex.Coord), Terrain.Plain);
        }

        foreach (var region in expected)
        {
            Assert.Single(region.Select(at => game.RegionOf(Moved(at))).Distinct());
        }
    }

    [Fact]
    public void Another_map_is_cut_into_whole_tiles_where_they_fit()
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        var regions = Regions(game);

        Assert.Equal(45, regions.Sum(region => region.Count));
        Assert.All(regions, region => Assert.InRange(region.Count, 1, 4));
        Assert.All(regions, region => Assert.True(HangTogether(region)));
        Assert.True(regions.Count(region => region.Count == 4) >= 8);
    }

    [Fact]
    public void Alexander_counts_the_regions_with_cities_away_from_where_he_started()
    {
        var game = Table(Civilization.Greece);
        Assert.True(game.ToggleAdvance(Blue, Advance.Tactics));
        Assert.True(game.ToggleCityElement(new HexCoord(8, 0), CityElement.Settlement, Blue));
        Assert.NotEqual(game.RegionOf(BlueCity), game.RegionOf(new HexCoord(8, 0)));
        Attack(game, 0);

        Assert.Contains("Aleksander Wielki: +1 CV", game.BattleNotes(true));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Augustus_is_stronger_on_a_region_without_his_city(bool cityThere)
    {
        var game = Table(Civilization.Rome);
        Assert.True(game.ToggleAdvance(Blue, Advance.Tactics));
        Assert.NotEqual(game.RegionOf(BlueCity), game.RegionOf(East));
        if (cityThere)
        {
            var near = new HexCoord(2, 3);
            Assert.Equal(game.RegionOf(East), game.RegionOf(near));
            Assert.True(game.ToggleCityElement(near, CityElement.Settlement, Blue));
        }

        Attack(game, 1);

        Assert.Equal(!cityThere, game.BattleNotes(true).Contains("Cesarz Oktawian August: +2 CV"));
    }

    // blue's leader of that place and an infantry set out from the city and fall on red's infantry east of it
    private static void Attack(GameState game, int place)
    {
        Assert.True(game.AddUnit(BlueCity, Blue, UnitType.Leader));
        game.Turn.Leaders[Blue] = [place];
        Assert.True(game.AddUnit(East, Red, UnitType.Infantry));
        Assert.True(game.AddUnit(East, Red, UnitType.Infantry));
        Assert.True(game.Move(BlueCity, East,
            new Dictionary<UnitType, int> { [UnitType.Leader] = 1, [UnitType.Infantry] = 1 }));
        Assert.NotNull(game.Battle);
    }
}
