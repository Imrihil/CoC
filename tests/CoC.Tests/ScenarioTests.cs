using CoC.Game;
using Microsoft.Extensions.Logging.Abstractions;

namespace CoC.Tests;

// the historical tables: a known map, chosen civilizations and an even starting package
public class ScenarioTests
{
    private static readonly (Scenario Scenario, int Players)[] Scenarios =
    [
        (Scenario.Mediterranean, 6),
        (Scenario.Asia, 5),
        (Scenario.Mesopotamia, 4),
        (Scenario.America, 3),
    ];

    [Fact]
    public void A_scenario_lays_its_map_civilizations_and_packages()
    {
        foreach (var (scenario, players) in Scenarios)
        {
        var game = new GameState(12, 12);

        Assert.True(game.UseScenario(scenario));

        Assert.Equal(scenario, game.Scenario);
        Assert.Equal(players, game.Players.Count);
        Assert.Equal(CivilizationMode.Chosen, game.CivilizationMode);
        Assert.Equal(players, game.Players.Select(game.CivilizationOf).Distinct().Count());
        Assert.All(game.Players, color => Assert.NotNull(game.CivilizationOf(color)));

        // the terrain is given, rivers and all: nothing is left to be drawn
        Assert.DoesNotContain(game.Hexes, hex => hex.Terrain == Terrain.Unknown);
        Assert.False(game.IsCustomMap);
        Assert.True(game.IsDivided);
        Assert.Equal(game.Hexes.Count(hex => hex.IsField), game.FieldRegions.Count);

        // every capital is a happy city of three with four units of army and a settler
        foreach (var color in game.Players)
        {
            var capital = Assert.Single(game.Hexes, hex => hex.CityOwner == color);
            Assert.Equal(3, capital.CitySize);
            Assert.Equal(Mood.Happy, capital.Mood);
            Assert.Contains(CityElement.Fortress, capital.CityElements.Keys);
            Assert.Equal(1, capital.Units.GetValueOrDefault((color, UnitType.Settler)));
            var army = game.Hexes.Sum(hex => hex.Units
                .Where(unit => unit.Key.Color == color && unit.Key.Type != UnitType.Settler)
                .Sum(unit => unit.Value));
            Assert.Equal(4, army);
        }
        }
    }

    [Fact]
    public void Every_package_of_a_scenario_has_four_military_units_ships_among_them()
    {
        foreach (var (scenario, _) in Scenarios)
        {
            Assert.All(CoC.Game.Scenarios.For(scenario).Seats, seat =>
            {
                var start = seat.Start;
                Assert.True(start.Infantry + start.Cavalry + start.Elephants + start.Ships == 4,
                    $"{scenario}, {start.Civilization}");
            });
        }
    }

    [Fact]
    public void A_scenario_starts_known_with_six_advances_each()
    {
        foreach (var (scenario, players) in Scenarios)
        {
        var game = new GameState(12, 12);
        game.UseScenario(scenario);

        game.Play();

        Assert.Equal(players, game.Players.Count);
        Assert.DoesNotContain(game.Hexes, hex => hex.IsField && hex.IsHidden);
        Assert.All(game.Players, color =>
            Assert.Equal(6, Enum.GetValues<Advance>().Count(advance => game.HasAdvance(color, advance))));
        }
    }

    [Fact]
    public void Egypt_starts_with_irrigation_and_a_port()
    {
        var game = new GameState(12, 12);
        game.UseScenario(Scenario.Mediterranean);
        var egypt = game.Players.Single(color => game.CivilizationOf(color) == Civilization.Egypt);

        game.Play();

        Assert.True(game.HasAdvance(egypt, Advance.Irrigation));
        var capital = Assert.Single(game.Hexes, hex => hex.CityOwner == egypt);
        Assert.Contains(CityElement.Port, capital.CityElements.Keys);
        Assert.NotNull(capital.PortSide);
    }

    [Fact]
    public void Every_port_capital_lies_by_the_sea()
    {
        foreach (var (scenario, _) in Scenarios)
        {
            var game = new GameState(12, 12);
            game.UseScenario(scenario);

            Assert.All(
                game.Hexes.Where(hex => hex.CityElements.ContainsKey(CityElement.Port)),
                capital => Assert.NotNull(capital.PortSide));
        }
    }

    [Fact]
    public void A_ship_does_not_stay_on_a_sea_painted_over()
    {
        var game = new GameState(12, 12);
        game.UseScenario(Scenario.Mediterranean);
        var ship = game.Hexes.First(hex => hex.Units.Keys.Any(unit => unit.Type == UnitType.Ship));

        Assert.True(game.Paint(ship.Coord, Terrain.Plain));

        Assert.Empty(ship.Units);
        game.Play();
        Assert.NotNull(GameSave.TryDeserialize(GameSave.Serialize(game)));
    }

    [Fact]
    public void Terrain_left_unknown_on_a_scenario_map_is_still_to_be_explored()
    {
        var game = new GameState(12, 12);
        game.UseScenario(Scenario.America);
        Assert.True(game.LeaveUnknown());

        game.Play();

        Assert.Contains(game.Hexes, hex => hex.Terrain == Terrain.Unknown);
        Assert.All(
            game.Hexes.Where(hex => hex.IsField),
            hex => Assert.Equal(hex.Terrain == Terrain.Unknown, hex.IsHidden));
    }

    [Fact]
    public void A_scenario_in_the_short_game_has_a_second_settler()
    {
        var game = new GameState(12, 12);
        Assert.True(game.SetVariants(game.Variants with { Length = GameLength.Short }));

        game.UseScenario(Scenario.Asia);

        Assert.All(game.Players, color => Assert.Equal(2,
            game.Hexes.Sum(hex => hex.Units.GetValueOrDefault((color, UnitType.Settler)))));
    }

    [Fact]
    public void A_scenario_deals_the_cards_its_advances_would_have_brought()
    {
        var folder = Directory.CreateTempSubdirectory("coc-scenario").FullName;
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(root.FullName, "src", "CoC.Web", "Decks")))
        {
            root = root.Parent!;
        }

        using var cards = new CardStore(Path.Combine(root.FullName, "src", "CoC.Web", "Decks"), folder,
            NullLogger<CardStore>.Instance);
        var game = new GameState(12, 12);
        game.UseScenario(Scenario.Mediterranean);
        game.Cards = cards.For("scenario", new Random(1));

        game.Play();

        foreach (var color in game.Players)
        {
            var hand = game.Cards.Hand(color);
            var written = game.HasAdvance(color, Advance.Writing) ? 2 : 1;
            var engineers = game.HasAdvance(color, Advance.Engineering) ? 1 : 0;
            Assert.Equal(written, hand.Count(card => card.Kind == CardKind.Action));
            Assert.Equal(written, hand.Count(card => card.Kind == CardKind.Objective));
            Assert.Equal(engineers, hand.Count(card => card.Kind == CardKind.Wonder));
        }

        Directory.Delete(folder, true);
    }

    [Fact]
    public void A_save_keeps_the_scenario_while_the_map_is_drawn_and_in_play()
    {
        foreach (var (scenario, players) in Scenarios)
        {
        var game = new GameState(12, 12);
        game.UseScenario(scenario);

        var drawn = GameSave.TryDeserialize(GameSave.Serialize(game))!;
        Assert.Equal(scenario, drawn.Scenario);
        Assert.Equal(players, drawn.Players.Count);
        Assert.Equal(
            game.Players.Select(game.CivilizationOf).OrderBy(civ => civ),
            drawn.Players.Select(drawn.CivilizationOf).OrderBy(civ => civ));
        Assert.All(drawn.Players, color =>
            Assert.Equal(3, Assert.Single(drawn.Hexes, hex => hex.CityOwner == color).CitySize));

        game.Play();
        var played = GameSave.TryDeserialize(GameSave.Serialize(game))!;
        Assert.Equal(scenario, played.Scenario);
        Assert.DoesNotContain(played.Hexes, hex => hex.IsField && hex.IsHidden);
        Assert.All(played.Players, color =>
            Assert.Equal(6, Enum.GetValues<Advance>().Count(advance => played.HasAdvance(color, advance))));
        }
    }

    [Fact]
    public void A_standard_table_or_an_empty_map_leaves_the_scenario_behind()
    {
        var game = new GameState(12, 12);
        game.UseScenario(Scenario.Asia);

        Assert.True(game.UseStandardMap(4));
        Assert.Null(game.Scenario);

        game.UseScenario(Scenario.America);
        Assert.True(game.ClearMap());
        Assert.Null(game.Scenario);
    }

    [Fact]
    public void Every_scenario_is_cut_into_whole_tiles()
    {
        foreach (var (scenario, _) in Scenarios)
        {
            var game = new GameState(12, 12);
            game.UseScenario(scenario);

            // every region is a tile of the box: a rhombus of four fields, no small groups left over
            Assert.All(
                game.FieldRegions.GroupBy(field => field.Value),
                region => AssertRhombus(region.Select(field => field.Key).ToList()));
        }
    }

    // a rhombus of four fields: the two ends each touch two of the tile, the two between them three
    private static void AssertRhombus(List<HexCoord> tile)
    {
        Assert.Equal(4, tile.Count);
        Assert.Equal(
            [2, 2, 3, 3],
            tile.Select(at => at.Neighbours().Count(tile.Contains)).OrderBy(near => near));
    }

    [Theory]
    [InlineData(Scenario.Mediterranean, 152, 38)]
    [InlineData(Scenario.Asia, 100, 25)]
    [InlineData(Scenario.Mesopotamia, 88, 22)]
    [InlineData(Scenario.America, 56, 14)]
    public void A_scenario_has_its_fields_and_tiles(Scenario scenario, int fields, int tiles)
    {
        var game = new GameState(12, 12);
        game.UseScenario(scenario);

        Assert.Equal(fields, game.Hexes.Count(hex => hex.IsField));
        Assert.Equal(tiles, game.FieldRegions.Values.Distinct().Count());
    }

    [Fact]
    public void Every_capital_stands_on_a_plain_beside_mountains_and_a_forest()
    {
        foreach (var (scenario, _) in Scenarios)
        {
            var game = new GameState(12, 12);
            game.UseScenario(scenario);
            var terrain = game.Hexes.ToDictionary(hex => hex.Coord, hex => hex.Terrain);

            foreach (var color in game.Players)
            {
                var capital = Assert.Single(game.Hexes, hex => hex.CityOwner == color);
                Assert.Equal(Terrain.Plain, capital.Terrain);
                var beside = capital.Coord.Neighbours()
                    .Select(at => terrain.GetValueOrDefault(at))
                    .ToList();
                Assert.Contains(Terrain.Mountains, beside);

                // Egypt gathers food and wood from the wasteland with Irrigation, so it needs no forest
                if (game.CivilizationOf(color) != Civilization.Egypt)
                {
                    Assert.Contains(Terrain.Forest, beside);
                }
            }
        }
    }

    [Fact]
    public void A_game_begun_anew_lays_the_scenario_again_with_the_civilizations_chosen()
    {
        var game = new GameState(12, 12);
        game.UseScenario(Scenario.Mesopotamia);
        var color = game.TurnOrder[0];
        Assert.True(game.SetCivilization(color, Civilization.Rome));
        var chosen = game.Players.ToDictionary(player => player, game.CivilizationOf);
        Assert.True(game.Play());

        game.Reset();

        Assert.Equal((Scenario.Mesopotamia, GamePhase.MapSetup), (game.Scenario, game.Phase));
        Assert.Equal(chosen, game.Players.ToDictionary(player => player, game.CivilizationOf));
        Assert.False(game.IsCustomMap);
        Assert.All(game.Players, player => Assert.Single(game.Hexes, hex => hex.CityOwner == player && hex.CitySize == 3));
    }

    [Fact]
    public void The_turns_go_clockwise_round_every_table_the_app_lays()
    {
        var game = new GameState(12, 12);
        foreach (var players in Enumerable.Range(2, 7))
        {
            Assert.True(game.UseStandardMap(players));
            AssertClockwise(game);
        }

        foreach (var (scenario, _) in Scenarios)
        {
            Assert.True(game.UseScenario(scenario));
            AssertClockwise(game);
        }

        // the table for four is the order the colors are in anyway
        game.UseStandardMap(4);
        Assert.Equal([PlayerColor.Blue, PlayerColor.Red, PlayerColor.Purple, PlayerColor.Yellow],
            game.Seating.Where(game.Players.Contains));
    }

    private static void AssertClockwise(GameState game)
    {
        var spots = game.Seating.Where(game.Players.Contains)
            .Select(color => Assert.Single(game.Hexes, hex => hex.CityOwner == color).Coord.Middle())
            .ToList();
        var (x, y) = (spots.Average(spot => spot.X), spots.Average(spot => spot.Y));
        var from = Math.Atan2(spots[0].Y - y, spots[0].X - x);
        // how far round from the first one, clockwise as the map is drawn: each further than the one before
        var round = spots.Select(spot => (Math.Atan2(spot.Y - y, spot.X - x) - from + 4 * Math.PI + 1e-9)
                                         % (2 * Math.PI)).ToList();
        Assert.Equal(round.Order(), round);
    }

    [Fact]
    public void Editing_a_scenario_map_makes_it_custom_but_keeps_the_scenario()
    {
        var game = new GameState(12, 12);
        game.UseScenario(Scenario.Mesopotamia);
        var field = game.Hexes.First(hex => hex.Terrain == Terrain.Wasteland);

        Assert.True(game.Paint(field.Coord, Terrain.None));

        Assert.Equal(Scenario.Mesopotamia, game.Scenario);
        Assert.True(game.IsCustomMap);
    }
}
