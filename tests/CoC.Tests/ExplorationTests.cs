using CoC.Game;

namespace CoC.Tests;

/// <summary>Tiles drawn and laid as somebody gets to them.</summary>
public class ExplorationTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;

    // draws the tile with this number of those left in the box
    private sealed class Drawing(int tile) : Random
    {
        public override int Next(int maxValue) => Math.Min(tile, maxValue - 1);
    }

    // the standard table of two, with a blue unit next to a tile nobody has seen: where it stands and where it can go
    private static (GameState Game, HexCoord From, HexCoord To) Table(int tile, params Advance[] advances)
    {
        var game = new GameState(5, 5);
        Assert.True(game.UseStandardMap(2));
        Assert.True(AcceptWithInfantry(game));
        game.TileDraw = new Drawing(tile);
        foreach (var advance in advances)
        {
            game.ToggleAdvance(Blue, advance);
        }

        var (from, to) = (
            from hex in game.Hexes
            where hex.IsStartTile && hex.IsLand && hex.CityElements.Count == 0
            from next in hex.Coord.Neighbours()
            where game.IsUnexplored(next)
            select (hex.Coord, next)).First();
        Assert.True(game.AddUnit(from, Blue, UnitType.Settler));
        return (game, from, to);
    }

    private static List<HexCoord> TileOf(GameState game, HexCoord field) =>
        [.. game.FieldRegions.Where(r => r.Value == game.RegionOf(field)).Select(r => r.Key)];

    private static Dictionary<UnitType, int> One(UnitType type) => new() { [type] = 1 };

    [Fact]
    public void The_box_has_sixteen_tiles_with_the_terrain_of_64_fields()
    {
        var fields = RegionTiles.Box.SelectMany(tile => tile).ToList();

        Assert.Equal(16, RegionTiles.Box.Count);
        Assert.Equal(64, fields.Count);
        Assert.Equal(16, fields.Count(t => t == Terrain.Water));
        Assert.Equal(17, fields.Count(t => t == Terrain.Plain));
        Assert.Equal(5, fields.Count(t => t == Terrain.Wasteland));
        // no tile has sea at both its far corners, or on both its near ones, so turning it always finds land
        Assert.All(RegionTiles.Box, tile =>
        {
            Assert.False(tile[0] == Terrain.Water && tile[3] == Terrain.Water);
            Assert.False(tile[1] == Terrain.Water && tile[2] == Terrain.Water);
        });
    }

    [Fact]
    public void Only_the_starting_tiles_lie_face_up()
    {
        var (game, _, _) = Table(0);

        Assert.All(game.Hexes.Where(h => h.IsStartTile), h => Assert.False(h.IsHidden));
        Assert.All(game.Hexes.Where(h => h.IsField && !h.IsStartTile), h =>
        {
            Assert.True(h.IsHidden);
            Assert.Equal(Terrain.Unknown, h.Terrain);
        });
    }

    [Fact]
    public void The_region_a_great_explorer_is_to_discover_can_be_pointed_out_on_the_map()
    {
        var (game, _, to) = Table(0);
        game.Turn.Chores.Add(new Chore { Player = Blue, Kind = ChoreKind.Explore, Source = LogText.Verbatim("Wielki Odkrywca") });
        var flow = new ActionFlow(game);
        var region = TileOf(game, to);
        Assert.All(region, at => Assert.Contains(flow.Marks(), mark => mark.Field == at));

        // any of its four fields stands for it
        Assert.True(flow.Click(region[^1]));

        Assert.All(region, at => Assert.False(game[at].IsHidden));
    }

    [Theory]
    [MemberData(nameof(Tiles))]
    public void A_unit_that_explores_draws_the_tile_and_stands_on_land(int tile)
    {
        var (game, from, to) = Table(tile);
        var fields = TileOf(game, to);

        Assert.True(game.Move(from, to, One(UnitType.Settler)));

        Assert.All(fields, at => Assert.False(game[at].IsHidden));
        Assert.Equal(RegionTiles.Box[tile].Order(), fields.Select(at => game[at].Terrain).Order());
        Assert.True(game[to].IsLand);
        Assert.Equal(1, game[to].Units[(Blue, UnitType.Settler)]);
    }

    public static TheoryData<int> Tiles() => [.. Enumerable.Range(0, 16)];

    [Fact]
    public void A_tile_that_fits_two_ways_can_be_turned_round_before_it_is_confirmed()
    {
        // every tile without sea can lie either way
        var tile = RegionTiles.Box.ToList().FindIndex(t => !t.Contains(Terrain.Water));
        var (game, from, to) = Table(tile);
        var fields = TileOf(game, to);
        Assert.True(game.Move(from, to, One(UnitType.Settler)));
        Assert.NotNull(game.Laying);
        var before = fields.Select(at => game[at].Terrain).ToList();
        Assert.False(game.CanUndo);
        // only the button that confirms the layout is drawn as a confirmation
        Assert.Equal(game.ChoreOptions().Select(option => option == "Zatwierdź ułożenie"), game.ChoreConfirms());

        Assert.True(game.DoChore(game.ChoreOptions().ToList().IndexOf("Obróć kafel")));
        var turned = fields.Select(at => game[at].Terrain).ToList();
        Assert.NotEqual(before, turned);
        Assert.Equal(before.Order(), turned.Order());

        Assert.True(game.DoChore(game.ChoreOptions().ToList().IndexOf("Zatwierdź ułożenie")));
        Assert.Null(game.Laying);
        Assert.Equal(turned, fields.Select(at => game[at].Terrain));
    }

    [Fact]
    public void Nothing_else_is_done_until_the_tile_is_laid()
    {
        var tile = RegionTiles.Box.ToList().FindIndex(t => !t.Contains(Terrain.Water));
        var (game, from, to) = Table(tile);
        Assert.True(game.Move(from, to, One(UnitType.Settler)));

        Assert.True(game.AddUnit(from, Blue, UnitType.Settler));
        Assert.Equal(TurnRefusal.RaidPending, game.CheckMove(from, to, One(UnitType.Settler)));
        Assert.Equal(0, game.GroupsLeft);
    }

    [Fact]
    public void A_tile_being_laid_is_saved_with_the_game()
    {
        var tile = RegionTiles.Box.ToList().FindIndex(t => !t.Contains(Terrain.Water));
        var (game, from, to) = Table(tile);
        Assert.True(game.Move(from, to, One(UnitType.Settler)));

        var loaded = GameSave.TryDeserialize(GameSave.Serialize(game));

        Assert.NotNull(loaded);
        Assert.NotNull(loaded.Laying);
        Assert.Equal(game.Turn.Laid, loaded.Turn.Laid);
        Assert.True(loaded.DoChore(loaded.ChoreOptions().ToList().IndexOf("Obróć kafel")));
    }

    [Fact]
    public void A_drawn_tile_is_out_of_the_box()
    {
        var (game, from, to) = Table(0);
        Assert.True(game.Move(from, to, One(UnitType.Settler)));

        var other = game.Hexes.First(h => h.IsHidden).Coord;
        Assert.True(game.Reveal(other));

        Assert.Equal([0, 1], game.Turn.Laid.Select(laid => laid.Tile));
    }

    [Fact]
    public void A_drawn_tile_turned_back_goes_into_the_box_and_is_drawn_anew()
    {
        var (game, _, to) = Table(0);
        var fields = TileOf(game, to);
        Assert.True(game.Reveal(to));

        Assert.True(game.Hide(to));
        Assert.All(fields, at => Assert.True(game[at].IsHidden));
        Assert.All(fields, at => Assert.Equal(Terrain.Unknown, game[at].Terrain));
        Assert.Empty(game.Turn.Laid);

        Assert.True(game.Reveal(to));
        Assert.All(fields, at => Assert.NotEqual(Terrain.Unknown, game[at].Terrain));
        Assert.Single(game.Turn.Laid);
    }

    [Fact]
    public void Terrain_painted_by_hand_stays_under_the_fog_when_the_tile_is_turned_back()
    {
        var game = new GameState(5, 5);
        Assert.True(game.UseStandardMap(2));
        var to = game.Hexes.First(hex => hex.Terrain == Terrain.Unknown).Coord;
        var fields = TileOf(game, to);
        foreach (var at in fields)
        {
            Assert.True(game.Paint(at, Terrain.Forest));
        }

        Assert.True(AcceptWithInfantry(game));
        Assert.True(game.Reveal(to));
        Assert.True(game.Hide(to));

        Assert.All(fields, at => Assert.Equal(Terrain.Forest, game[at].Terrain));
    }

    [Theory]
    [InlineData(Civilization.Carthage, new[] { Terrain.Water, Terrain.Plain, Terrain.Forest, Terrain.Mountains })]
    [InlineData(Civilization.Vikings, new[] { Terrain.Water, Terrain.Plain, Terrain.Forest, Terrain.Mountains })]
    [InlineData(Civilization.Phoenicians, new[] { Terrain.Water, Terrain.Plain, Terrain.Forest, Terrain.Mountains })]
    [InlineData(Civilization.Maya, new[] { Terrain.Plain, Terrain.Forest, Terrain.Mountains, Terrain.Mountains })]
    [InlineData(Civilization.Egypt, new[] { Terrain.Plain, Terrain.Mountains, Terrain.Wasteland, Terrain.Wasteland })]
    [InlineData(Civilization.Rome, new[] { Terrain.Plain, Terrain.Forest, Terrain.Mountains, Terrain.Wasteland })]
    public void Some_civilizations_start_on_a_tile_of_their_own(Civilization civilization, Terrain[] expected)
    {
        for (var players = GameState.MinPlayers; players <= GameState.MaxPlayers; players++)
        {
            var game = new GameState(5, 5);
            Assert.True(game.UseStandardMap(players));
            var colors = game.Players.ToList();
            for (var i = 0; i < colors.Count; i++)
            {
                var start = Assert.Single(game.StartFields(colors[i]));
                var tile = TileOf(game, start);

                Assert.True(game.SetCivilization(colors[i], civilization));
                Assert.Equal(expected, tile.Select(at => game[at].Terrain).Order());
                Assert.Equal(Terrain.Plain, game[start].Terrain);

                // and gives it back with another, one for each seat
                var common = new[]
                {
                    Civilization.Aztecs, Civilization.Babylonians, Civilization.Celts, Civilization.China,
                    Civilization.Greece, Civilization.India, Civilization.Japan, Civilization.Persia,
                };
                Assert.True(game.SetCivilization(colors[i], common[i]));
                Assert.Equal([Terrain.Plain, Terrain.Forest, Terrain.Mountains, Terrain.Wasteland],
                    tile.Select(at => game[at].Terrain).Order());
            }
        }
    }

    // plains all over, but for one tile still to be explored next to the field, which is not on that field's tile
    private static (GameState Game, HexCoord To) Beside(HexCoord field, HexCoord start, Action<GameState> setUp)
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        var to = field.Neighbours().First(next => game.Contains(next)
            && game.RegionOf(next) != game.RegionOf(field) && game.RegionOf(next) != game.RegionOf(start));
        foreach (var at in TileOf(game, to))
        {
            game.Paint(at, Terrain.Unknown);
        }

        setUp(game);
        Assert.True(game.ToggleStartField(start, Blue));
        Assert.True(game.ToggleStartField(new HexCoord(8, 4), Red));
        return (game, to);
    }

    [Fact]
    public void A_ship_that_explores_sails_on_to_the_sea_of_the_new_tile_or_stays()
    {
        var port = new HexCoord(2, 2);
        var sailed = 0;
        for (var tile = 0; tile < RegionTiles.Box.Count; tile++)
        {
            var (game, to) = Beside(port, new HexCoord(1, 2), map => map.Paint(port, Terrain.Water));
            Assert.True(AcceptWithInfantry(game));
            game.TileDraw = new Drawing(tile);
            game.Reveal(port);
            Assert.True(game.AddUnit(port, Blue, UnitType.Ship));

            Assert.True(game.Move(port, to, One(UnitType.Ship)));

            var ship = game.Hexes.Single(h => h.Units.ContainsKey((Blue, UnitType.Ship))).Coord;
            Assert.Equal(Terrain.Water, game[ship].Terrain);
            Assert.True(ship == port || TileOf(game, to).Contains(ship));
            if (ship != port)
            {
                sailed++;
            }
            else
            {
                Assert.DoesNotContain(TileOf(game, to),
                    at => game[at].Terrain == Terrain.Water && at.Neighbours().Contains(port));
            }
        }

        Assert.True(sailed > 0);
    }

    [Fact]
    public void An_allys_pirates_go_wherever_the_exploring_ships_are_put()
    {
        var port = new HexCoord(2, 2);
        var moved = 0;
        for (var tile = 0; tile < RegionTiles.Box.Count; tile++)
        {
            var (game, to) = Beside(port, new HexCoord(1, 2), map => map.Paint(port, Terrain.Water));
            Assert.True(game.SetCivilization(Blue, Civilization.Carthage));
            Assert.True(AcceptWithInfantry(game));
            Assert.True(game.ToggleAdvance(Blue, Advance.Fishing));
            Assert.True(game.ToggleAdvance(Blue, Advance.Navigation));
            game.TileDraw = new Drawing(tile);
            game.Reveal(port);
            Assert.True(game.AddUnit(port, Blue, UnitType.Ship));
            Assert.True(game.AddUnit(port, PlayerColor.Barbarians, UnitType.Ship));

            Assert.True(game.Move(port, to, One(UnitType.Ship), pirates: 1));
            WithItsPirates(game);

            // every way the tile can lie and every sea field the ships can be put on
            for (var step = 0; step < 4 && game.Laying is not null; step++)
            {
                var options = game.ChoreOptions().ToList();
                var pick = options.IndexOf(step % 2 == 0 ? "Obróć kafel" : "Przestaw statek na inne pole morza");
                if (pick >= 0)
                {
                    var before = game.Laying.Stands;
                    Assert.True(game.DoChore(pick));
                    moved += game.Laying!.Stands == before ? 0 : 1;
                    WithItsPirates(game);
                }
            }
        }

        Assert.True(moved > 0);

        static void WithItsPirates(GameState game)
        {
            var ship = game.Hexes.Single(h => h.Units.ContainsKey((Blue, UnitType.Ship))).Coord;
            var pirates = game.Hexes.Single(h => h.Units.ContainsKey((PlayerColor.Barbarians, UnitType.Ship))).Coord;
            Assert.Equal(ship, pirates);
        }
    }

    [Fact]
    public void Nomads_explore_with_their_city_and_live_off_what_they_find()
    {
        var city = new HexCoord(2, 2);
        var (game, to) = Beside(city, city, _ => { });
        Assert.True(game.SetCivilization(Blue, Civilization.Huns));
        Assert.True(AcceptWithInfantry(game));
        // what brings the nomads
        Assert.True(game.ToggleAdvance(Blue, Advance.Storage));
        // mountains, two plains and a forest: each of them feeds the city something
        game.TileDraw = new Drawing(8);
        game.ChangeAmount(Blue, Resource.Food, -2);
        int Stores() => game.Amount(Blue, Resource.Food) + game.Amount(Blue, Resource.Wood)
                        + game.Amount(Blue, Resource.Ore);
        var before = Stores();

        Assert.True(game.Move(city, to, new Dictionary<UnitType, int>(), city: true));
        if (game.Laying is not null)
        {
            Assert.True(game.DoChore(game.ChoreOptions().ToList().IndexOf("Zatwierdź ułożenie")));
        }

        Assert.True(game[to].HasSettlement);
        Assert.False(game[city].HasSettlement);
        Assert.Equal(before + 1, Stores());
    }

    // a village of the nomads on a plain, with the advance that lets it move
    private static (GameState Game, ActionFlow Flow, HexCoord City, HexCoord East) Village()
    {
        var (city, east) = (new HexCoord(2, 2), new HexCoord(3, 2));
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(city, Blue));
        Assert.True(game.ToggleStartField(new HexCoord(8, 4), Red));
        Assert.True(game.SetCivilization(Blue, Civilization.Huns));
        Assert.True(AcceptWithInfantry(game));
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        Assert.True(game.ToggleAdvance(Blue, Advance.Storage));
        return (game, new ActionFlow(game), city, east);
    }

    [Fact]
    public void The_city_is_ticked_to_go_along_with_the_units()
    {
        var (game, flow, city, east) = Village();
        flow.Choose(TurnAction.Move);
        flow.Click(city);
        Assert.False(flow.WithCity);

        flow.ToggleCity();
        flow.Click(east);

        Assert.True(game[east].HasSettlement);
        Assert.Equal(1, game[east].Units[(Blue, UnitType.Settler)]);
    }

    [Fact]
    public void A_city_with_nobody_in_it_is_dragged_off_by_itself()
    {
        var (game, flow, city, east) = Village();
        Assert.True(game.RemoveUnit(city, Blue, UnitType.Settler));
        Assert.True(game.RemoveUnit(city, Blue, UnitType.Infantry));

        Assert.True(flow.CanDragFrom(city));
        Assert.True(flow.Drag(city, east));

        Assert.True(game[east].HasSettlement);
        Assert.False(game[city].HasSettlement);
        // once a move, and only then
        Assert.Equal(TurnRefusal.CityStays,
            game.CheckMove(east, city, new Dictionary<UnitType, int>(), city: true));
    }
}
