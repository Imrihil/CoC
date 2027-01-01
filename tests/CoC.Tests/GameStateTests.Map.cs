using CoC.Game;

namespace CoC.Tests;

// drawing the map and seating the players on it
public partial class GameStateTests
{
    [Theory]
    // the topmost and the leftmost field in shifted and in straight rows
    [InlineData(2, 2, 5, 6)]
    [InlineData(2, 3, 5, 6)]
    [InlineData(2, 3, 1, 4)]
    [InlineData(1, 2, 4, 5)]
    public void Accepting_the_map_trims_it_to_its_fields_and_keeps_their_shape(int column, int row, int left, int below)
    {
        var game = new GameState(12, 12);
        HexCoord[] drawn = [new(column, row), new(column + 1, row), new(left, below), new(6, 7)];
        foreach (var coord in drawn)
        {
            game.Paint(coord, Terrain.Plain);
        }

        game.ToggleStartField(drawn[0], PlayerColor.Blue);
        var before = drawn.Select(Center).OrderBy(p => p.Y).ThenBy(p => p.X).ToList();
        game.Play();
        var after = game.Hexes.Where(h => h.IsField).Select(h => Center(h.Coord)).OrderBy(p => p.Y).ThenBy(p => p.X).ToList();

        // all moved by the same step
        var (dx, dy) = (before[0].X - after[0].X, before[0].Y - after[0].Y);
        Assert.Equal(before.Count, after.Count);
        Assert.All(before.Zip(after), pair =>
        {
            Assert.Equal(dx, pair.First.X - pair.Second.X, 6);
            Assert.Equal(dy, pair.First.Y - pair.Second.Y, 6);
        });

        // no row or column without a field is left around them
        var fields = game.Hexes.Where(h => h.IsField).Select(h => h.Coord).ToList();
        Assert.Equal((0, 0), (fields.Min(c => c.Column), fields.Min(c => c.Row)));
        Assert.Equal((Math.Max(3, fields.Max(c => c.Column) + 1), Math.Max(3, fields.Max(c => c.Row) + 1)),
            (game.Width, game.Height));
        Assert.Single(game.Hexes, h => h.HasSettlement);
    }

    private static (double X, double Y) Center(HexCoord coord) => CoC.Components.Board.HexGeometry.Center(coord);

    [Fact]
    public void A_map_as_wide_as_can_be_keeps_an_empty_row_rather_than_grow_wider()
    {
        var game = new GameState(GameState.MaxSize, 5);
        // the last position of a shifted row and the first of a straight one below it
        game.Paint(new HexCoord(GameState.MaxSize - 1, 1), Terrain.Plain);
        game.Paint(new HexCoord(0, 2), Terrain.Plain);

        game.Play();

        Assert.Equal((GameState.MaxSize, 3), (game.Width, game.Height));
        Assert.Equal(2, game.Hexes.Count(h => h.IsField));
    }

    [Fact]
    public void Starting_over_gives_the_standard_map_again()
    {
        var game = new GameState(12, 9);
        game.Paint(new HexCoord(5, 4), Terrain.Plain);
        game.Play();
        Assert.Equal((3, 3), (game.Width, game.Height));

        game.Reset();

        Assert.Equal((9, 11, GamePhase.MapSetup), (game.Width, game.Height, game.Phase));
        Assert.True(game.CanAcceptMap);
    }

    [Fact]
    public void Nothing_stands_where_the_map_has_no_field()
    {
        var game = PlayableGame();
        var nothing = new HexCoord(3, 0);

        Assert.False(game[nothing].IsField);
        Assert.False(game[nothing].IsHidden);
        Assert.False(game.Hide(nothing));
        Assert.Equal(UnitRefusal.NoField, game.CheckAddUnit(nothing, PlayerColor.Red, UnitType.Ship));
        Assert.Equal(UnitRefusal.NoField, game.CheckAddUnit(nothing, PlayerColor.Red, UnitType.Infantry));
        Assert.False(game.ToggleCityElement(nothing, CityElement.Settlement, PlayerColor.Red));
        Assert.False(game.SetBarren(nothing, true));
        Assert.True(game.AddUnit(Sea, PlayerColor.Red, UnitType.Ship));
        Assert.True(game.AddUnit(Sea, PlayerColor.Red, UnitType.Infantry));
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(3, 3)]
    public void Neighbours_are_the_six_fields_that_share_an_edge(int column, int row)
    {
        var middle = new HexCoord(column, row);
        var near = middle.Neighbours().ToList();

        // on the board their centers are one field width apart, and there is no other position that close
        var (x, y) = CoC.Components.Board.HexGeometry.Center(middle);
        var close = Enumerable.Range(0, 7)
            .SelectMany(c => Enumerable.Range(0, 7).Select(r => new HexCoord(c, r)))
            .Where(other =>
            {
                var (otherX, otherY) = CoC.Components.Board.HexGeometry.Center(other);
                var distance = Math.Sqrt((x - otherX) * (x - otherX) + (y - otherY) * (y - otherY));
                return distance is > 1 and < 90;
            })
            .ToList();

        Assert.Equal(6, near.Count);
        Assert.Equal(close.OrderBy(c => c.Row).ThenBy(c => c.Column), near.OrderBy(c => c.Row).ThenBy(c => c.Column));
    }

    /// <summary>A board of land only, accepted and still fogged.</summary>
    private static GameState AllPlain()
    {
        var game = new GameState(7, 7);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        return game;
    }

    private static List<HexCoord> InSight(GameState game) =>
        [.. game.Hexes.Where(h => h.IsField && !h.IsHidden).Select(h => h.Coord).OrderBy(c => c.Row).ThenBy(c => c.Column)];

    // the fields of the tiles the given ones are under
    private static List<HexCoord> TilesOf(GameState game, params HexCoord[] coords) =>
        [.. game.FieldRegions.Where(r => coords.Any(c => game.RegionOf(c) == r.Value)).Select(r => r.Key)
            .OrderBy(c => c.Row).ThenBy(c => c.Column)];

    [Fact]
    public void Pieces_put_on_the_map_uncover_nothing_around_them()
    {
        var game = AllPlain();
        game.Play();
        var middle = new HexCoord(3, 3);
        game.Reveal(middle);
        var seen = InSight(game);

        Assert.True(game.AddUnit(middle, PlayerColor.Blue, UnitType.Infantry));
        Assert.True(game.ToggleCityElement(middle, CityElement.Settlement, PlayerColor.Blue));

        Assert.Equal(seen, InSight(game));
    }

    [Fact]
    public void Play_starts_with_the_tiles_of_the_starting_fields_in_sight()
    {
        var game = AllPlain();
        var corner = new HexCoord(0, 0);
        var middle = new HexCoord(4, 4);

        Assert.True(game.ToggleStartField(corner, PlayerColor.Blue));
        Assert.True(game.ToggleStartField(middle, PlayerColor.Red));
        Assert.True(game.AcceptMap());

        foreach (var (at, color) in new[] { (corner, PlayerColor.Blue), (middle, PlayerColor.Red) })
        {
            Assert.Equal(Mood.Happy, game[at].Mood);
            Assert.Equal(color, game[at].CityElements[CityElement.Settlement]);
            Assert.Equal(1, game[at].Units[(color, UnitType.Settler)]);
            Assert.False(game[at].Units.ContainsKey((color, UnitType.Infantry)));
        }

        Assert.Equal(TilesOf(game, corner, middle), InSight(game));
        Assert.False(game.ToggleStartField(middle, PlayerColor.Red));
    }

    [Fact]
    public void Whoever_has_a_starting_field_plays_and_the_map_needs_two_of_them()
    {
        var game = AllPlain();
        Assert.Empty(game.Players);
        Assert.False(game.Plays(PlayerColor.Blue));
        Assert.True(game.Plays(PlayerColor.Barbarians));
        Assert.False(game.AcceptMap());

        // two fields of one color are still one player
        game.ToggleStartField(new HexCoord(0, 0), PlayerColor.Blue);
        game.ToggleStartField(new HexCoord(2, 0), PlayerColor.Blue);
        Assert.False(game.AcceptMap());
        Assert.Equal(GamePhase.MapSetup, game.Phase);

        game.ToggleStartField(new HexCoord(4, 4), PlayerColor.Purple);

        Assert.Equal([PlayerColor.Blue, PlayerColor.Purple], game.Players);
        Assert.True(game.AcceptMap());
        Assert.Equal([PlayerColor.Blue, PlayerColor.Purple], game.Players);
        Assert.False(game.Plays(PlayerColor.Red));
        Assert.True(game.Plays(PlayerColor.Barbarians));
    }

    [Fact]
    public void There_is_a_color_to_act_for_even_before_anyone_plays()
    {
        var game = AllPlain();
        Assert.Equal(PlayerColor.Barbarians, game.Playing(PlayerColor.Blue));

        game.ToggleStartField(new HexCoord(0, 0), PlayerColor.Red);

        Assert.Equal(PlayerColor.Red, game.Playing(PlayerColor.Blue));
        Assert.Equal(PlayerColor.Red, game.Playing(PlayerColor.Red));
        Assert.Equal(PlayerColor.Barbarians, game.Playing(PlayerColor.Barbarians));
    }

    [Fact]
    public void A_player_can_start_on_several_fields_which_go_with_their_land()
    {
        var game = AllPlain();
        var at = new HexCoord(2, 2);
        var next = new HexCoord(3, 2);

        Assert.True(game.ToggleStartField(at, PlayerColor.Red));
        Assert.False(game.ToggleStartField(at, PlayerColor.Blue));
        Assert.False(game.ToggleStartField(next, PlayerColor.Barbarians));

        Assert.True(game.ToggleStartField(next, PlayerColor.Red));
        Assert.Equal([at, next], game.StartFields(PlayerColor.Red));
        Assert.True(game[at].HasSettlement);
        Assert.True(game[next].HasSettlement);

        // choosing a field again takes it away
        Assert.True(game.ToggleStartField(next, PlayerColor.Red));
        Assert.True(game[next].IsEmpty);
        Assert.Equal([at], game.StartFields(PlayerColor.Red));

        game.Paint(at, Terrain.Forest);
        Assert.True(game[at].HasSettlement);
        game.Paint(at, Terrain.Water);
        Assert.True(game[at].IsEmpty);
        Assert.Empty(game.StartFields(PlayerColor.Red));
        Assert.False(game.ToggleStartField(at, PlayerColor.Red));

        game.Paint(at, Terrain.Plain);
        game.ToggleStartField(at, PlayerColor.Red);
        game.ToggleStartField(new HexCoord(5, 5), PlayerColor.Red);
        game.Resize(4, 4);
        Assert.Equal([at], game.StartFields(PlayerColor.Red));
        Assert.False(game[at].IsEmpty);
    }

    // seven fields of one row, chosen from the right so that the order chosen is not the order on the board
    private static List<HexCoord> SevenStarts(GameState game, PlayerColor color)
    {
        var fields = Enumerable.Range(0, 7).Select(column => new HexCoord(6 - column, 3)).ToList();
        Assert.All(fields, at => Assert.True(game.ToggleStartField(at, color)));
        return fields;
    }

    private static IEnumerable<int> Units(GameState game, IEnumerable<HexCoord> fields, UnitType type) =>
        fields.Select(at => game[at].Units.GetValueOrDefault((PlayerColor.Blue, type)));

    [Fact]
    public void A_color_starts_on_up_to_seven_fields_and_the_units_go_to_the_first_ones()
    {
        var game = AllPlain();
        Assert.True(game.SetStartingSet(new StartingSet(Infantry: 1)));
        var fields = SevenStarts(game, PlayerColor.Blue);

        // the box has seven settlements and no more
        Assert.False(game.CanAddStartField(PlayerColor.Blue));
        Assert.False(game.ToggleStartField(new HexCoord(0, 4), PlayerColor.Blue));
        Assert.True(game.CanAddStartField(PlayerColor.Red));
        Assert.All(fields, at => Assert.True(game[at].HasSettlement));
        Assert.Equal([1, 1, 1, 1, 0, 0, 0], Units(game, fields, UnitType.Settler));
        Assert.Equal([1, 1, 1, 1, 1, 1, 1], Units(game, fields, UnitType.Infantry));

        // a field given up passes its settler on, and one chosen again is the last
        game.ToggleStartField(fields[1], PlayerColor.Blue);
        Assert.Equal(1, Units(game, [fields[4]], UnitType.Settler).Single());
        game.ToggleStartField(fields[1], PlayerColor.Blue);
        List<HexCoord> order = [fields[0], fields[2], fields[3], fields[4], fields[5], fields[6], fields[1]];
        Assert.Equal(order, game.StartFields(PlayerColor.Blue));

        // four settlers, one a field, and sixteen infantry, however many each field asks for
        Assert.True(game.SetStartingSet(new StartingSet(Infantry: 3)));
        Assert.Equal([1, 1, 1, 1, 0, 0, 0], Units(game, order, UnitType.Settler));
        Assert.Equal([3, 3, 3, 3, 3, 1, 0], Units(game, order, UnitType.Infantry));
    }

    [Fact]
    public void Cavalry_and_elephants_stand_on_the_starting_fields_as_far_as_the_box_goes()
    {
        var game = AllPlain();
        var fields = SevenStarts(game, PlayerColor.Blue);

        Assert.True(game.SetStartingSet(new StartingSet(Infantry: 2, Cavalry: 1, Elephants: 1)));

        Assert.Equal([2, 2, 2, 2, 2, 2, 2], Units(game, fields, UnitType.Infantry));
        Assert.Equal([1, 1, 1, 1, 0, 0, 0], Units(game, fields, UnitType.Cavalry));
        Assert.Equal([1, 1, 1, 1, 0, 0, 0], Units(game, fields, UnitType.Elephant));
        // the three kinds are one army
        Assert.False(game.SetStartingSet(new StartingSet(Infantry: 3, Cavalry: 1, Elephants: 1)));
        Assert.False(game.SetStartingSet(new StartingSet(Cavalry: -1)));
    }

    [Fact]
    public void Without_a_settlement_every_starting_field_needs_a_settler_from_the_box()
    {
        var game = AllPlain();
        var fields = SevenStarts(game, PlayerColor.Blue);
        var settlersOnly = new StartingSet(Settlement: false);

        // seven fields are too many for four settlers
        Assert.False(game.SetStartingSet(settlersOnly));
        foreach (var at in fields.Skip(4))
        {
            game.ToggleStartField(at, PlayerColor.Blue);
        }

        Assert.True(game.SetStartingSet(settlersOnly));
        Assert.False(game.CanAddStartField(PlayerColor.Blue));

        // without the limits there are as many as wanted, and then the limits cannot come back
        Assert.True(game.SetLimitedPieces(false));
        Assert.True(game.ToggleStartField(fields[4], PlayerColor.Blue));
        Assert.False(game.CanSetLimitedPieces(true));
        Assert.False(game.SetLimitedPieces(true));
        game.ToggleStartField(fields[4], PlayerColor.Blue);
        Assert.True(game.SetLimitedPieces(true));
    }
    [Fact]
    public void Every_starting_field_gets_the_same_chosen_set()
    {
        var game = AllPlain();
        var first = new HexCoord(1, 1);
        var second = new HexCoord(4, 4);
        game.ToggleStartField(first, PlayerColor.Blue);
        game.ToggleStartField(second, PlayerColor.Red);
        var chosen = new StartingSet(Settlement: false, Settlers: 1, Infantry: 3);

        Assert.True(game.SetStartingSet(chosen));

        foreach (var (at, color) in new[] { (first, PlayerColor.Blue), (second, PlayerColor.Red) })
        {
            Assert.False(game[at].HasSettlement);
            Assert.Equal(Mood.None, game[at].Mood);
            Assert.Equal(1, game[at].Units[(color, UnitType.Settler)]);
            Assert.Equal(3, game[at].Units[(color, UnitType.Infantry)]);
        }

        // a settlement or a settler has to stand there, one settler at most and no more army than a field holds
        Assert.False(game.SetStartingSet(new StartingSet(Settlement: false, Settlers: 0, Infantry: 0)));
        Assert.False(game.SetStartingSet(new StartingSet(Settlement: false, Settlers: 0, Infantry: 2)));
        Assert.False(game.SetStartingSet(new StartingSet(Infantry: GameState.ArmyLimit + 1)));
        Assert.False(game.SetStartingSet(new StartingSet(Settlers: 2)));

        game.Reset();
        Assert.Equal(chosen, game.StartingSet);
    }

    [Theory]
    [InlineData(2, 8, 7, 32, 0)]
    [InlineData(3, 10, 10, 48, 0)]
    [InlineData(4, 9, 11, 56, 0)]
    [InlineData(5, 11, 12, 60, 8)]
    [InlineData(6, 13, 13, 96, 0)]
    [InlineData(7, 14, 14, 88, 8)]
    [InlineData(8, 13, 15, 96, 8)]
    public void The_standard_map_for_any_number_of_players_leaves_the_terrain_to_be_explored(int players, int width,
        int height, int unexplored, int sea)
    {
        var game = new GameState(5, 5);

        Assert.True(game.UseStandardMap(players));

        Assert.Equal((width, height), (game.Width, game.Height));
        Assert.Equal(players, game.Players.Count);
        Assert.True(game.CanAcceptMap);
        Assert.Equal(4 * players, game.Hexes.Count(h => h.IsStartTile));

        // the terrain is already left to be drawn, and the open sea in the middle stays as it is
        Assert.False(game.CanLeaveUnknown);
        var blank = game.Hexes.Where(h => h.IsField && !h.IsStartTile).ToList();
        Assert.Equal(unexplored, blank.Count(h => h.Terrain == Terrain.Unknown));
        Assert.Equal(sea, blank.Count(h => h.Terrain == Terrain.Water));
        Assert.All(blank, h => Assert.True(h.Terrain is Terrain.Unknown or Terrain.Water));

        foreach (var color in game.Players)
        {
            // one start each, on the plain of a tile of four joined fields of four kinds
            var start = Assert.Single(game.StartFields(color));
            Assert.Equal(Terrain.Plain, game[start].Terrain);
            HashSet<HexCoord> tile = [start];
            for (var step = 0; step < 3; step++)
            {
                tile.UnionWith(tile.SelectMany(c => c.Neighbours())
                    .Where(c => game.Contains(c) && game[c].IsStartTile)
                    .ToList());
            }

            Assert.Equal(
                [Terrain.Plain, Terrain.Forest, Terrain.Mountains, Terrain.Wasteland],
                tile.Select(c => game[c].Terrain).Order());
        }
    }

    [Fact]
    public void The_standard_map_seats_the_colors_already_in_the_game_first()
    {
        var game = AllPlain();
        game.ToggleStartField(new HexCoord(0, 0), PlayerColor.Purple);

        Assert.True(game.UseStandardMap(2));
        Assert.Equal([PlayerColor.Blue, PlayerColor.Purple], game.Players);
        Assert.True(game.UseStandardMap(3));
        Assert.Equal([PlayerColor.Blue, PlayerColor.Red, PlayerColor.Purple], game.Players);

        // starting over keeps the number of players
        game.Reset();
        Assert.Equal([PlayerColor.Blue, PlayerColor.Red, PlayerColor.Purple], game.Players);
        Assert.Equal((10, 10), (game.Width, game.Height));

        Assert.False(game.UseStandardMap(1));
        Assert.False(game.UseStandardMap(9));
        game.Play();
        Assert.False(game.UseStandardMap(2));
    }

    [Fact]
    public void Eight_colors_can_be_seated_and_play()
    {
        var game = new GameState(5, 5);

        Assert.True(game.UseStandardMap(GameState.MaxPlayers));
        Assert.Equal(8, game.Players.Count);
        Assert.Equal(8, game.Seating.Count);
        Assert.Equal(game.Seating.Count, game.Seating.Select(Labels.Of).Distinct().Count());
        Assert.All(game.Seating, color => Assert.Single(game.StartFields(color)));

        // the seating and the new colors survive a save, and play goes round all eight
        var loaded = GameSave.TryDeserialize(GameSave.Serialize(game));
        Assert.Equal(game.Seating, loaded?.Seating);
        Assert.True(game.AcceptMap());
        Assert.Equal(8, game.TurnOrder.Count);
        Assert.Equal(game.Seating, game.TurnOrder);

        // the two tiles of sea in the middle lie face up from the start, and stay so in a save
        var waters = game.Hexes.Where(h => h.Terrain == Terrain.Water).ToList();
        Assert.Equal(8, waters.Count);
        Assert.All(waters, h => Assert.False(h.IsHidden));
        var reloaded = GameSave.TryDeserialize(GameSave.Serialize(game));
        Assert.NotNull(reloaded);
        Assert.All(reloaded.Hexes.Where(h => h.Terrain == Terrain.Water), h => Assert.False(h.IsHidden));
    }

    [Fact]
    public void An_order_of_turns_saved_with_four_colors_gets_the_others_after_them()
    {
        var game = new GameState(5, 5);
        Assert.True(game.MoveSeat(PlayerColor.Yellow, PlayerColor.Blue));
        var saved = GameSave.Serialize(game).Replace(",\"Green\",\"Orange\",\"Pink\",\"Cyan\"", "");

        var loaded = GameSave.TryDeserialize(saved);

        Assert.Equal(game.Seating, loaded?.Seating);
    }

    [Fact]
    public void The_map_can_be_cleared_and_a_standard_one_put_back()
    {
        var game = GameState.Standard();

        Assert.True(game.ClearMap());
        Assert.Equal((9, 11), (game.Width, game.Height));
        Assert.All(game.Hexes, h => Assert.True(!h.IsField && h.IsEmpty && !h.IsStartTile));
        Assert.Empty(game.Players);

        Assert.True(game.UseStandardMap(4));
        Assert.Equal(4, game.Players.Count);
    }

    [Fact]
    public void A_map_is_custom_when_its_shape_or_starting_fields_are_no_standard_ones()
    {
        var game = GameState.Standard();
        var field = game.Hexes.First(h => h.IsField && !h.IsStartTile).Coord;
        Assert.False(game.IsCustomMap);

        // the terrain does not count
        game.Paint(field, Terrain.Mountains);
        Assert.False(game.IsCustomMap);

        // a field fewer is another shape; more room around it is not
        game.Paint(field, Terrain.None);
        Assert.True(game.IsCustomMap);
        game.Paint(field, Terrain.Forest);
        Assert.False(game.IsCustomMap);
        game.Resize(game.Width + 2, game.Height);
        Assert.False(game.IsCustomMap);

        // a starting field given up, or two colors changing places
        var blue = game.StartFields(PlayerColor.Blue)[0];
        var red = game.StartFields(PlayerColor.Red)[0];
        game.ToggleStartField(blue, PlayerColor.Blue);
        Assert.True(game.IsCustomMap);
        game.ToggleStartField(red, PlayerColor.Red);
        game.ToggleStartField(blue, PlayerColor.Red);
        game.ToggleStartField(red, PlayerColor.Blue);
        Assert.True(game.IsCustomMap);

        foreach (var players in new[] { 2, 3, 4, 5, 6, 7, 8 })
        {
            game.UseStandardMap(players);
            Assert.False(game.IsCustomMap);
        }

        // nothing to lose
        game.ClearMap();
        Assert.False(game.IsCustomMap);
    }

    [Fact]
    public void There_is_nothing_to_leave_unknown_or_clear_without_fields_for_it()
    {
        var game = new GameState(5, 5);
        Assert.False(game.CanLeaveUnknown);
        Assert.False(game.CanClearMap);
        Assert.False(game.ClearMap());

        game.Paint(new HexCoord(0, 0), Terrain.Plain);
        Assert.True(game.CanLeaveUnknown);
        Assert.True(game.CanClearMap);

        // a starting field keeps its terrain: nothing left to take, but still something to clear
        game.ToggleStartField(new HexCoord(0, 0), PlayerColor.Blue);
        Assert.False(game.CanLeaveUnknown);
        Assert.True(game.CanClearMap);

        game.Paint(new HexCoord(0, 0), Terrain.None);
        Assert.False(game.CanLeaveUnknown);
        Assert.False(game.CanClearMap);
    }

    [Fact]
    public void Leaving_the_terrain_unknown_spares_the_starting_tiles_and_starting_fields()
    {
        var game = GameState.Standard();
        // a start outside the starting tiles keeps its terrain too
        var outside = game.Hexes.First(h => h.IsField && !h.IsStartTile).Coord;
        game.Paint(outside, Terrain.Plain);
        game.ToggleStartField(outside, PlayerColor.Blue);
        var other = game.Hexes.Last(h => h.IsField && !h.IsStartTile).Coord;
        game.Paint(other, Terrain.Forest);
        List<(HexCoord, Terrain)> Kept() =>
            [.. game.Hexes.Where(h => h.IsStartTile || h.Coord == outside).Select(h => (h.Coord, h.Terrain))];
        var kept = Kept();

        Assert.True(game.LeaveUnknown());

        Assert.Equal(kept, Kept());
        Assert.Equal(Terrain.Unknown, game[other].Terrain);
        Assert.False(game.LeaveUnknown());

        game.Play();
        Assert.False(game.LeaveUnknown());
    }

    [Fact]
    public void A_color_outside_the_game_gets_nothing_on_the_map()
    {
        var game = Framed();
        game.Paint(Land, Terrain.Plain);
        Only(game, PlayerColor.Blue, PlayerColor.Purple);
        game.Play();
        RevealAll(game);

        Assert.Equal(UnitRefusal.NotInGame, game.CheckAddUnit(Land, PlayerColor.Red, UnitType.Infantry));
        Assert.Equal(CityRefusal.NotInGame, game.CheckToggleCityElement(Land, CityElement.Settlement, PlayerColor.Red));
        game.ToggleCityElement(Land, CityElement.Settlement, PlayerColor.Blue);
        Assert.Equal(CityRefusal.NotInGame, game.CheckToggleWonder(Land, Wonder.Wall, PlayerColor.Red));
        Assert.True(game.AddUnit(Land, PlayerColor.Barbarians, UnitType.Infantry));
    }

    [Fact]
    public void Play_starts_with_every_field_under_the_fog_but_the_open_sea()
    {
        var game = Framed();
        game.Paint(Land, Terrain.Plain);
        Assert.DoesNotContain(game.Hexes, h => h.IsHidden);
        Assert.False(game.Hide(Land));

        game.Play();

        // where there is no field there is nothing to hide, and the sea lies face up from the start
        Assert.All(game.Hexes, h => Assert.Equal(h.IsField && h.Terrain != Terrain.Water, h.IsHidden));
        Assert.Equal(UnitRefusal.FieldHidden, game.CheckAddUnit(Land, PlayerColor.Blue, UnitType.Infantry));
        Assert.False(game.ToggleCityElement(Land, CityElement.Settlement, PlayerColor.Blue));
        Assert.False(game.SetBarren(Land, true));
    }

    [Fact]
    public void A_piece_of_sea_painted_into_a_tile_leaves_the_tile_face_down()
    {
        var game = GameState.Standard();
        var field = game.Hexes.First(hex => hex.Terrain == Terrain.Unknown);
        var tile = game.FieldRegions
            .Where(region => region.Value == game.FieldRegions[field.Coord])
            .Select(region => region.Key)
            .ToList();
        Assert.True(game.Paint(field.Coord, Terrain.Water));

        game.Play();

        Assert.All(tile, at => Assert.True(game[at].IsHidden));
        Assert.Equal(3, tile.Count(at => game[at].Terrain == Terrain.Unknown));
    }

    [Fact]
    public void Uncovered_field_can_be_hidden_again_only_while_it_is_empty()
    {
        var game = Framed();
        game.Paint(Land, Terrain.Plain);
        game.Play();

        Assert.True(game.Reveal(Land));
        Assert.False(game.Reveal(Land));
        Assert.True(game.Hide(Land));
        Assert.True(game[Land].IsHidden);

        game.Reveal(Land);
        game.AddUnit(Land, PlayerColor.Blue, UnitType.Settler);
        Assert.False(game.Hide(Land));

        game.ClearHex(Land);
        Assert.True(game.Hide(Land));
    }

    [Fact]
    public void A_new_game_is_the_standard_map_for_four_players()
    {
        var game = GameState.Standard();

        Assert.Equal((9, 11, GamePhase.MapSetup), (game.Width, game.Height, game.Phase));
        Assert.Equal(16, game.Hexes.Count(h => h.IsStartTile));
        // the fourteen unexplored tiles of four fields each
        var unexplored = game.Hexes.Where(h => h.IsField && !h.IsStartTile).ToList();
        Assert.Equal(56, unexplored.Count);
        Assert.All(unexplored, h => Assert.Equal(Terrain.Unknown, h.Terrain));
        Assert.Equal(
            [new HexCoord(1, 2), new HexCoord(7, 2), new HexCoord(1, 8), new HexCoord(7, 8)],
            new[] { PlayerColor.Blue, PlayerColor.Red, PlayerColor.Yellow, PlayerColor.Purple }
                .Select(color => Assert.Single(game.StartFields(color))));
        Assert.Equal(new StartingSet(true, 1, 0), game.StartingSet);
        Assert.True(game.CanAcceptMap);
    }

    [Fact]
    public void The_map_turns_by_quarters_while_it_is_drawn_and_stays_turned()
    {
        var game = GameState.Standard();
        var fields = game.Hexes.Select(h => (h.Coord, h.Terrain)).ToList();
        Assert.Equal(0, game.Turns);

        Assert.True(game.Rotate(-1));
        Assert.Equal(3, game.Turns);
        Assert.False(game.Rotate(4));
        Assert.True(game.Rotate(2));
        Assert.Equal(1, game.Turns);
        // only the view turns
        Assert.Equal(fields, game.Hexes.Select(h => (h.Coord, h.Terrain)));

        game.ClearMap();
        game.UseStandardMap(2);
        game.AcceptMap();
        Assert.False(game.Rotate(1));
        game.Reset();
        Assert.Equal(1, game.Turns);
    }

    [Fact]
    public void Terrain_cannot_change_after_the_map_is_accepted()
    {
        var game = PlayableGame();

        Assert.False(game.Paint(Land, Terrain.Mountains));
        Assert.False(game.Resize(10, 10));
        Assert.Equal(Terrain.Plain, game[Land].Terrain);
        Assert.Equal(5, game.Width);
    }

    [Fact]
    public void Resize_keeps_terrain_that_still_fits_and_clamps_the_size()
    {
        var game = new GameState(5, 5);
        game.Paint(Land, Terrain.Wasteland);

        game.Resize(1000, 1);

        Assert.Equal((GameState.MaxSize, GameState.MinSize), (game.Width, game.Height));
        Assert.Equal(Terrain.Wasteland, game[Land].Terrain);
    }

    [Fact]
    public void Reset_returns_to_the_standard_map()
    {
        var game = PlayableGame();
        game.AddUnit(Land, PlayerColor.Blue, UnitType.Leader);

        game.Reset();

        Assert.Equal(GamePhase.MapSetup, game.Phase);
        Assert.DoesNotContain(game.Hexes, h => h.Units.Keys.Any(unit => unit.Type == UnitType.Leader));
        Assert.True(game.CanAcceptMap);
    }
}
