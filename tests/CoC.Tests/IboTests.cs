using System.Text.Json.Nodes;
using CoC.Game;
using Microsoft.Extensions.Logging.Abstractions;

namespace CoC.Tests;

public sealed class IboTests : IDisposable
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;

    private static readonly HexCoord BlueCity = new(1, 2);
    private static readonly HexCoord RedCity = new(5, 2);

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "coc-ibo-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    // plains all round, Blue a player and Red an IBO four fields east of them
    private static GameState Table(Variants? variants = null, HexCoord? water = null)
    {
        var game = new GameState(9, 5);
        game.SetVariants(variants ?? new Variants());
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, hex.Coord == water ? Terrain.Water : Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        Assert.True(game.SetIbo(Red, true));
        Assert.True(AcceptWithInfantry(game));
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        game.IboDice = new Random(1);
        return game;
    }

    // on to Red's turn
    private static GameState Theirs()
    {
        var game = Table();
        Assert.True(game.EndTurn());
        Assert.True(game.IsIboTurn);
        return game;
    }

    private static void Step(GameState game, params IboStep[] steps)
    {
        game.Queue(steps);
        Assert.True(game.TakeIboStep());
    }

    [Fact]
    public void An_IBO_gives_each_of_three_players_the_same_chance_to_begin()
    {
        var dice = new Random(7);
        var begun = new Dictionary<PlayerColor, int>();
        for (var throwing = 0; throwing < 300; throwing++)
        {
            var game = new GameState(9, 5);
            foreach (var hex in game.Hexes)
            {
                game.Paint(hex.Coord, Terrain.Plain);
            }

            Assert.True(game.ToggleStartField(BlueCity, Blue));
            Assert.True(game.ToggleStartField(RedCity, Red));
            Assert.True(game.ToggleStartField(new(4, 1), PlayerColor.Yellow));
            Assert.True(game.SetIbo(Red, true));
            Assert.True(AcceptWithInfantry(game));
            game.IboDice = dice;
            for (var turn = 0; turn < 3 && !game.IsIboTurn; turn++)
            {
                Assert.True(game.EndTurn());
            }

            Step(game, new IboStep(IboStepKind.ChooseFirst));
            begun[game.FirstPlayer] = begun.GetValueOrDefault(game.FirstPlayer) + 1;
        }

        Assert.Equal(3, begun.Count);
        Assert.All(begun.Values, times => Assert.InRange(times, 70, 130));
    }

    [Fact]
    public void An_IBO_starts_as_the_solo_rules_say()
    {
        var game = Table();

        Assert.Equal(Blue, game.CurrentPlayer);
        Assert.True(game.Variants.SharedWonders);
        Assert.Equal(Mood.Happy, game[RedCity].Mood);
        Assert.Equal(1, game[RedCity].Units[(Red, UnitType.Settler)]);
        Assert.Equal(1, game[RedCity].Units[(Red, UnitType.Infantry)]);
        Assert.Equal(0, game.Amount(Red, Resource.Food));
        Assert.Equal(
            [Resource.Wood, null, null, Resource.Ore, null, Resource.Gold, null, Resource.Ideas],
            game.IboScale(Red).Select(piece => piece?.Token));
        Assert.False(game.TakeIboStep());
    }

    [Fact]
    public void The_piece_marked_as_next_is_the_one_it_then_builds()
    {
        var game = Theirs();
        Assert.Null(game.IboNextBuild(Blue));
        var next = Assert.NotNull(game.IboNextBuild(Red));
        var before = game.IboScale(Red).ToList();

        Step(game, new IboStep(IboStepKind.Construct));

        // it goes, and the ones to its right move up
        Assert.Equal(
            before.Where((piece, slot) => piece is not null && slot != next),
            game.IboScale(Red).Where(piece => piece is not null));
    }

    [Fact]
    public void The_reach_of_its_attack_shows_what_it_could_take_what_holds_and_the_lone_settlers()
    {
        var game = Theirs();
        var (near, strong, far, lone) =
            (new HexCoord(4, 2), new HexCoord(6, 2), new HexCoord(3, 2), new HexCoord(5, 1));
        Put(game, near, Blue, UnitType.Infantry);
        Put(game, strong, Blue, UnitType.Infantry, 3);
        Put(game, far, Blue, UnitType.Infantry);
        Put(game, lone, Blue, UnitType.Settler);

        var threat = game.ThreatOf(Red);

        Assert.Contains(near, threat.Land);
        Assert.DoesNotContain(far, threat.Land);
        Assert.Equal(
            new Dictionary<HexCoord, ThreatKind>
            {
                [near] = ThreatKind.Attack, [strong] = ThreatKind.Safe, [lone] = ThreatKind.Settlers,
            },
            threat.Targets.ToDictionary(t => t.Field, t => t.Kind));
        Assert.Equal((RedCity, 1, 1),
            threat.Targets.Where(t => t.Field == near).Select(t => (t.From!.Value, t.Attackers, t.Defenders)).Single());

        // from the field of one of its cities, and from one with no city of its
        Assert.Contains(near, game.ThreatOf(Red, RedCity).Land);
        Assert.Empty(game.ThreatOf(Red, near).Land);
        Assert.Empty(game.ThreatOf(Blue).Land);
    }

    [Theory]
    [InlineData(1, ThreatKind.Attack)]
    [InlineData(2, ThreatKind.Safe)]
    public void A_fleet_reaches_the_ships_beside_it(int ships, ThreatKind kind)
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        var (theirs, mine) = (new HexCoord(7, 0), new HexCoord(8, 0));
        game.Paint(theirs, Terrain.Water);
        game.Paint(mine, Terrain.Water);
        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        Assert.True(game.SetIbo(Red, true));
        Assert.True(AcceptWithInfantry(game));
        game.Reveal(theirs);
        game.Reveal(mine);
        Put(game, theirs, Red, UnitType.Ship);
        Put(game, mine, Blue, UnitType.Ship, ships);

        var threat = game.ThreatOf(Red);

        Assert.Contains(mine, threat.Sea);
        Assert.Equal(kind, threat.Targets.Single(t => t.Field == mine).Kind);
    }

    [Fact]
    public void The_reach_marks_the_barbarians_and_another_IBO_too()
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        var (other, village, theirs) = (new HexCoord(7, 2), new HexCoord(4, 2), new HexCoord(6, 2));
        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        Assert.True(game.ToggleStartField(other, PlayerColor.Yellow));
        Assert.True(game.SetIbo(Red, true));
        Assert.True(game.SetIbo(PlayerColor.Yellow, true));
        Assert.True(AcceptWithInfantry(game));
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        Assert.True(game.ToggleCityElement(village, CityElement.Settlement, PlayerColor.Barbarians));
        Put(game, village, PlayerColor.Barbarians, UnitType.Infantry, 2);
        Put(game, theirs, PlayerColor.Yellow, UnitType.Infantry);

        var targets = game.ThreatOf(Red).Targets.ToDictionary(t => t.Field, t => t.Kind);

        Assert.Equal(ThreatKind.Safe, targets[village]);
        Assert.Equal(ThreatKind.Attack, targets[theirs]);
    }

    [Fact]
    public void Negotiations_keep_its_army_off_a_player()
    {
        var game = Theirs();
        var near = new HexCoord(4, 2);
        Put(game, near, Blue, UnitType.Infantry);
        Assert.Equal(ThreatKind.Attack, game.ThreatOf(Red).Targets.Single(t => t.Field == near).Kind);

        game.Turn.Truces.Add(new Truce(Red, Blue));

        Assert.Equal(ThreatKind.Safe, game.ThreatOf(Red).Targets.Single(t => t.Field == near).Kind);
    }

    [Fact]
    public void An_IBO_bids_its_culture_alone_for_the_first_player()
    {
        var game = Table();
        TestTable.Set(game, Red, Resource.CultureToken, 2);
        TestTable.Set(game, Red, Resource.MoodToken, 4);
        TestTable.Set(game, Blue, Resource.CultureToken, 1);
        TestTable.Set(game, Blue, Resource.MoodToken, 2);

        Assert.Equal((Blue, 2), (game.Chooser, game.Bid(Red)));
    }

    [Fact]
    public void A_city_that_is_not_happy_strikes_nowhere()
    {
        var game = Theirs();
        Put(game, new HexCoord(4, 2), Blue, UnitType.Infantry);
        Assert.True(game.SetMood(RedCity, Mood.None));

        var threat = game.ThreatOf(Red);

        Assert.Empty(threat.Land);
        Assert.Empty(threat.Targets);
    }

    [Fact]
    public void Its_actions_are_the_cards_of_the_age_and_fill_as_they_are_turned_over()
    {
        var game = Theirs();
        game.Turn.Age = 5;

        Assert.Equal((0, 3), (game.IboActionsTaken, game.IboActionLimit));
        Assert.True(game.TakeIboStep());

        Assert.Equal((1, 3), (game.IboActionsTaken, game.IboActionLimit));
    }

    [Fact]
    public void An_assassination_takes_a_card_from_an_IBO()
    {
        var game = Table();
        game.Turn.Age = 5;
        var card = new Card("A-zamach", CardKind.Action, "Zamach") { Effect = CardEffect.Assassination };

        Assert.True(game.PlayOnPlayer(card, Red));
        Assert.True(game.EndTurn());

        Assert.Equal(2, game.IboActionLimit);
        Assert.True(game.TakeIboStep());
        Assert.Equal((1, 2), (game.IboActionsTaken, game.IboActionLimit));
    }

    [Fact]
    public void Its_turn_turns_over_a_card_a_step_and_comes_back_to_the_player()
    {
        var game = Theirs();
        Assert.False(game.CanEndTurn);
        var before = game.Log.Count;

        for (var i = 0; i < 40 && game.IsIboTurn; i++)
        {
            if (!game.TakeIboStep())
            {
                break;
            }
        }

        Assert.Equal(Blue, game.CurrentPlayer);
        Assert.Contains(game.Log.Skip(before), line => line.Text.StartsWith("Karta IBO") && line.Note is not null);
        Assert.Contains(game.Log.Skip(before), line => line.Text == "Koniec tury IBO");
    }

    [Fact]
    public void One_press_takes_a_card_with_all_it_brings_and_numbers_the_lines_by_it()
    {
        var game = Theirs();
        // three cards a turn by now
        game.Turn.Age = 6;

        for (var card = 1; card <= 3; card++)
        {
            var before = game.Log.Count;
            Assert.True(game.TakeIboStep());

            var taken = game.Log.Skip(before).ToList();
            Assert.Single(taken, line => line.Text.StartsWith("Karta IBO"));
            Assert.True(taken.Count > 1);
            Assert.All(taken, line => Assert.Equal(card, line.Number));
        }

        Assert.True(game.TakeIboStep());

        Assert.Equal(("Koniec tury IBO", null), (game.Log[^1].Text, game.Log[^1].Number));
        Assert.Equal(Blue, game.CurrentPlayer);
    }

    [Theory]
    [InlineData(IboDifficulty.Easy, 1, 1)]
    [InlineData(IboDifficulty.Normal, 3, 2)]
    [InlineData(IboDifficulty.Hard, 6, 3)]
    // the longer game has a seventh age, played like the sixth
    [InlineData(IboDifficulty.Easy, 7, 3)]
    [InlineData(IboDifficulty.Hard, 7, 3)]
    public void The_cards_of_a_turn_go_by_difficulty_and_age(IboDifficulty difficulty, int age, int cards)
    {
        var game = new GameState(9, 5);
        game.SetDifficulty(Red, difficulty);
        game.Turn.Current = Red;
        game.Turn.Age = age;

        Assert.Equal(cards, game.IboCards);
    }

    [Theory]
    [InlineData(IboDifficulty.Easy, 1, 1, 1, 2)]
    [InlineData(IboDifficulty.Easier, 1, 1, 2, 2)]
    [InlineData(IboDifficulty.Normal, 1, 1, 2, 2)]
    [InlineData(IboDifficulty.Harder, 1, 2, 2, 2)]
    [InlineData(IboDifficulty.Hard, 1, 2, 2, 3)]
    public void The_shorter_game_takes_the_cards_of_its_first_four_ages(IboDifficulty difficulty, int first, int second, int third,
        int fourth)
    {
        var game = new GameState(9, 5);
        game.SetVariants(new Variants(Length: GameLength.Short));
        game.SetDifficulty(Red, difficulty);
        game.Turn.Current = Red;

        Assert.Equal([first, second, third, fourth], Enumerable.Range(1, 4).Select(age =>
        {
            game.Turn.Age = age;
            return game.IboCards;
        }));
    }

    // the levels as they are listed: the objectives, then in how many ages a turn takes one card, two and three
    [Theory]
    [InlineData(IboDifficulty.Easy, 2, 3, 2, 1)]
    [InlineData(IboDifficulty.Easier, 3, 2, 3, 1)]
    [InlineData(IboDifficulty.Normal, 4, 2, 2, 2)]
    [InlineData(IboDifficulty.Harder, 5, 1, 3, 2)]
    [InlineData(IboDifficulty.Hard, 6, 1, 2, 3)]
    public void A_level_is_its_objectives_and_its_cards_over_six_ages(IboDifficulty difficulty, int objectives, int one,
        int two, int three)
    {
        var cards = GameState.IboCardTable(difficulty);

        Assert.Equal(objectives, new GameState(9, 5).IboObjectivesAt(difficulty));
        Assert.Equal([one, two, three], Enumerable.Range(1, 3).Select(n => cards.Count(taken => taken == n)));
    }

    [Theory]
    [InlineData(GameLength.Standard, IboDifficulty.Easy, new[] { 3, 6 })]
    [InlineData(GameLength.Standard, IboDifficulty.Easier, new[] { 2, 4, 6 })]
    [InlineData(GameLength.Standard, IboDifficulty.Normal, new[] { 2, 3, 5, 6 })]
    [InlineData(GameLength.Standard, IboDifficulty.Harder, new[] { 2, 3, 4, 5, 6 })]
    [InlineData(GameLength.Standard, IboDifficulty.Hard, new[] { 1, 2, 3, 4, 5, 6 })]
    [InlineData(GameLength.Short, IboDifficulty.Easy, new[] { 4 })]
    [InlineData(GameLength.Short, IboDifficulty.Normal, new[] { 2, 3, 4 })]
    [InlineData(GameLength.Short, IboDifficulty.Hard, new[] { 1, 2, 3, 4, 4 })]
    public void A_level_spreads_its_objectives_over_the_ages(GameLength length, IboDifficulty difficulty, int[] ages)
    {
        var game = new GameState(9, 5);
        game.SetVariants(new Variants(Length: length));

        Assert.Equal(ages, game.IboObjectiveAges(difficulty));
    }

    [Fact]
    public void Its_objectives_count_from_the_status_phase_of_their_age()
    {
        var game = Table();
        game.RestoreIbos([Red], new Dictionary<PlayerColor, IboDifficulty> { [Red] = IboDifficulty.Hard }, null);
        Assert.Equal(0, game.IboObjectivesMet(Red));

        var dice = new Random(1);
        for (var move = 0; move < 200 && game.Stage != GameStage.Summary; move++)
        {
            Assert.True(Move(game, dice));
        }

        Assert.Equal(1, game.IboObjectivesMet(Red));
        Assert.Equal(GameState.ObjectivePoints, game.CardPoints(Red, CardKind.Objective));
        Assert.Contains(game.Log, line => line.Player == Red && line.Text == "Realizuje cel (1 z 6): +2 pkt");
        Assert.Equal(0, game.IboObjectivesMet(Blue));

        game.Turn.Stage = GameStage.Turns;
        game.Turn.Age = 5;
        Assert.Equal(4, game.IboObjectivesMet(Red));

        game.Turn.Stage = GameStage.Over;
        Assert.Equal(6, game.IboObjectivesMet(Red));
    }

    [Fact]
    public void Each_color_has_a_level_of_its_own_that_the_save_keeps()
    {
        var game = new GameState(9, 5);
        Assert.True(game.SetIbo(Red, true));
        Assert.True(game.SetDifficulty(Red, IboDifficulty.Hard));
        Assert.True(game.SetDifficulty(Blue, IboDifficulty.Easy));
        Assert.True(game.SetIbo(Red, false));
        Assert.True(game.SetIbo(Red, true));

        var loaded = GameSave.TryDeserialize(GameSave.Serialize(game))!;

        Assert.Equal(IboDifficulty.Hard, loaded.DifficultyOf(Red));
        Assert.Equal(IboDifficulty.Easy, loaded.DifficultyOf(Blue));
        Assert.Equal(IboDifficulty.Normal, loaded.DifficultyOf(PlayerColor.Yellow));
        Assert.Equal(6, loaded.IboObjectives(Red));
        Assert.Equal(2, loaded.IboObjectives(Blue));
    }

    [Fact]
    public void A_save_with_one_level_for_all_gives_it_to_every_IBO()
    {
        var game = new GameState(9, 5);
        Assert.True(game.SetIbo(Red, true));
        var save = JsonNode.Parse(GameSave.Serialize(game))!;
        save["difficulty"] = "Harder";

        var loaded = GameSave.TryDeserialize(save.ToJsonString())!;

        Assert.Equal(IboDifficulty.Harder, loaded.DifficultyOf(Red));
        Assert.Equal(IboDifficulty.Normal, loaded.DifficultyOf(Blue));
    }

    [Fact]
    public void A_village_taken_is_razed_and_the_army_goes_home()
    {
        var game = Theirs();
        var village = new HexCoord(4, 2);
        Assert.True(game.ToggleCityElement(village, CityElement.Settlement, Blue));

        Step(game, new IboStep(IboStepKind.Attack));

        Assert.False(game[village].HasSettlement);
        Assert.Equal(1, game[RedCity].Units[(Red, UnitType.Infantry)]);
        Assert.Equal(1, game.Amount(Red, Resource.CultureToken));
    }

    [Fact]
    public void A_city_taken_gets_the_left_settlement_of_the_scale_and_the_scale_moves_up()
    {
        var game = Theirs();
        var town = new HexCoord(4, 2);
        Assert.True(game.ToggleCityElement(town, CityElement.Settlement, Blue));
        Learn(game, CityElement.Temple.Requirement()!.Value);
        Assert.True(game.ToggleCityElement(town, CityElement.Temple, Blue));

        Step(game, new IboStep(IboStepKind.Attack));

        Assert.Equal(Red, game[town].CityOwner);
        Assert.Equal(Red, game[town].CityElements[CityElement.Temple]);
        Assert.Equal(Mood.Angry, game[town].Mood);
        Assert.Equal(1, game[town].Units[(Red, UnitType.Infantry)]);
        Assert.Equal(
            [null, null, Resource.Ore, null, Resource.Gold, null, Resource.Ideas, null],
            game.IboScale(Red).Select(piece => piece?.Token));
    }

    [Fact]
    public void It_builds_the_left_piece_that_fits_in_the_city_of_its_settler()
    {
        var game = Theirs();
        game.Turn.Ibos[Red].Scale[0] = new ScalePiece(CityElement.Temple);

        Step(game, new IboStep(IboStepKind.Construct));

        Assert.Equal(Red, game[RedCity].CityElements[CityElement.Temple]);
        Assert.Equal(1, game.Amount(Red, Resource.CultureToken));
    }

    [Fact]
    public void Its_city_lost_puts_the_settlement_back_on_the_scale()
    {
        var game = Table();
        var village = new HexCoord(4, 2);
        Assert.True(game.ToggleCityElement(village, CityElement.Settlement, Red));
        game.Turn.Ibos[Red].Scale[7] = null;
        Put(game, new HexCoord(3, 2), Blue, UnitType.Infantry);

        Learn(game, Advance.Tactics);
        var group = new Dictionary<UnitType, int> { [UnitType.Infantry] = 1 };
        Assert.True(game.Move(new HexCoord(3, 2), village, group));

        Assert.Equal(Blue, game[village].CityOwner);
        Assert.Equal(CityElement.Settlement, game.IboScale(Red)[7]?.Element);
    }

    [Fact]
    public void The_save_keeps_who_is_an_IBO_and_what_is_on_its_scale()
    {
        var game = Theirs();
        Step(game, new IboStep(IboStepKind.ScalePiece, Element: CityElement.Port), new IboStep(IboStepKind.EndTurn));

        var loaded = GameSave.TryDeserialize(GameSave.Serialize(game))!;

        Assert.True(loaded.IsIbo(Red));
        Assert.True(loaded.IsIboTurn);
        Assert.Equal(game.IboScale(Red), loaded.IboScale(Red));
        Assert.True(loaded.TakeIboStep());
        Assert.Equal(Blue, loaded.CurrentPlayer);
    }

    [Fact]
    public void A_market_by_its_cities_brings_the_player_gold_when_its_turn_starts()
    {
        var game = Table();
        var mine = new HexCoord(3, 2);
        Assert.True(game.ToggleCityElement(mine, CityElement.Settlement, Blue));
        Learn(game, CityElement.Market.Requirement()!.Value);
        Assert.True(game.ToggleCityElement(mine, CityElement.Market, Blue));
        Assert.True(game.ToggleCityElement(new HexCoord(7, 2), CityElement.Settlement, Red));
        Assert.True(game.ToggleCityElement(RedCity, CityElement.Market, Red));
        var gold = game.Amount(Blue, Resource.Gold);

        Assert.True(game.EndTurn());

        Assert.Equal(gold + 1, game.Amount(Blue, Resource.Gold));
    }

    // the first so many of a category, which for an IBO are that many cubes
    private static void Cubes(GameState game, AdvanceGroup group, int count)
    {
        foreach (var advance in group.All().Take(count).Where(advance => !game.HasAdvance(Red, advance)))
        {
            Assert.True(game.ToggleAdvance(Red, advance), $"{advance} was refused");
        }
    }

    [Fact]
    public void Its_civilization_gives_it_an_advance_with_enough_cubes_in_the_category()
    {
        var game = Theirs();
        Assert.True(game.SetCivilization(Red, Civilization.Maya));
        Assert.False(game.IboHas(Red, CivPower.Stelae));

        Cubes(game, AdvanceGroup.Culture, 1);

        Assert.True(game.IboHas(Red, CivPower.Stelae));
        Assert.False(game.Has(Red, CivPower.Stelae));
        game.Turn.Ibos[Red].Scale[0] = new ScalePiece(CityElement.Temple);
        var culture = game.Amount(Red, Resource.CultureToken);
        Step(game, new IboStep(IboStepKind.Construct));
        // one for the temple, one for the stelae
        Assert.Equal(culture + 2, game.Amount(Red, Resource.CultureToken));
    }

    [Fact]
    public void The_nomads_of_the_Huns_have_their_settlements_further_left()
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        Assert.True(game.SetIbo(Red, true));
        Assert.True(game.SetCivilization(Red, Civilization.Huns));
        Assert.True(AcceptWithInfantry(game));

        Assert.Equal(
            [Resource.Wood, Resource.Ore, null, Resource.Gold, null, Resource.Ideas, null, null],
            game.IboScale(Red).Select(piece => piece?.Token));
    }

    [Fact]
    public void Its_completed_objectives_gather_mood_and_buy_a_building()
    {
        var game = Theirs();
        Assert.True(game.SetCivilization(Red, Civilization.Babylonians));
        Cubes(game, AdvanceGroup.Construction, 2);
        // a second city, so that the first may grow
        Assert.True(game.ToggleCityElement(new HexCoord(7, 2), CityElement.Settlement, Red));
        Assert.True(game.ToggleCityElement(RedCity, CityElement.Temple, Red));
        Set(game, Red, Resource.MoodToken, 5);
        var waiting = game.IboScale(Red).Count(piece => piece is not null);

        Step(game, new IboStep(IboStepKind.Objectives));

        // one for the city of size two, and six pay for a construct, taken by the same press
        Assert.Equal(0, game.Amount(Red, Resource.MoodToken));
        Assert.Equal(waiting - 1, game.IboScale(Red).Count(piece => piece is not null));
    }

    [Fact]
    public void It_waits_while_the_player_says_what_its_Marauders_take()
    {
        var sea = new HexCoord(2, 2);
        var game = Table(water: sea);
        Assert.True(game.EndTurn());
        Assert.True(game.SetCivilization(Red, Civilization.Vikings));
        Cubes(game, AdvanceGroup.Economy, 2);
        Put(game, sea, Red, UnitType.Ship);
        // two cities of the player within reach of the ship, and one of each of two goods
        Assert.True(game.ToggleCityElement(new HexCoord(3, 1), CityElement.Settlement, Blue));
        foreach (var resource in new[] { Resource.Food, Resource.Wood, Resource.Ore, Resource.Gold, Resource.Ideas })
        {
            Set(game, Blue, resource, resource is Resource.Food or Resource.Wood ? 1 : 0);
        }

        Step(game, new IboStep(IboStepKind.Objectives));

        Assert.Equal([Blue, Blue], game.Gifts.Select(gift => gift.Player));
        Assert.NotNull(game.IboWaits);
        Assert.False(game.TakeIboStep());

        Assert.True(game.TakeGift(0));

        // one kind of goods is left, so the second city takes it without asking
        Assert.Empty(game.Gifts);
        Assert.Equal((0, 0), (game.Amount(Blue, Resource.Food), game.Amount(Blue, Resource.Wood)));
        Assert.Null(game.IboWaits);
        Assert.True(game.TakeIboStep());
    }

    [Fact]
    public void Marqzen_leaves_an_army_of_three_a_die_short()
    {
        var game = Table();
        Assert.True(game.SetCivilization(Red, Civilization.Aztecs));
        Put(game, RedCity, Red, UnitType.Leader);
        Assert.True(game.ChooseLeader(Red, 2));
        Assert.Equal(Leader.Marqzen, game.IboLeader(Red));
        var field = new HexCoord(4, 2);
        Put(game, field, Blue, UnitType.Infantry, 3);
        Learn(game, Advance.Tactics);

        Assert.True(game.Move(field, RedCity, new Dictionary<UnitType, int> { [UnitType.Infantry] = 3 }));

        Assert.Equal(2, game.DiceCount(true));
    }

    [Theory]
    // Blue's city is out of reach of its influence: nothing to use the card on
    [InlineData(IboAction.Influence, false)]
    [InlineData(IboAction.Advance, true)]
    public void A_bonus_action_costs_a_card_only_where_it_finds_something_to_do(IboAction action, bool thrown)
    {
        var game = Theirs();
        var cards = new OneCard(new Card("A1", CardKind.Action, "Karta"), Red);
        game.Cards = cards;

        Step(game, new IboStep(IboStepKind.Bonus, action));

        Assert.Equal(thrown, cards.Gone);
        Assert.Equal(thrown, game.Log.Any(entry => entry.Says.Code == LogCode.IboExtraAction));
    }

    // one card in one hand, and no others
    private sealed class OneCard(Card card, PlayerColor holder) : ICardSource
    {
        public bool Gone { get; private set; }

        public IReadOnlyList<Card> Hand(PlayerColor color) => color == holder && !Gone ? [card] : [];

        public bool Discard(PlayerColor color, string id) => Gone = color == holder && id == card.Id;

        public Card? Draw(PlayerColor color, CardKind kind, IReadOnlyCollection<string> held) => null;

        public IReadOnlyList<Card> Deck => [card];
    }

    [Fact]
    public void The_card_it_puts_into_a_battle_is_there_to_be_read()
    {
        var game = Table();
        var card = new Card("A-battle", CardKind.Action, "Karta") { Battle = BattleCard.HighMorale };
        game.Cards = new OneCard(card, Red);
        var field = new HexCoord(4, 2);
        Put(game, field, Blue, UnitType.Infantry, 1);
        Learn(game, Advance.Tactics);
        Assert.True(game.Move(field, RedCity, new Dictionary<UnitType, int> { [UnitType.Infantry] = 1 }));
        Assert.Null(game.CardShown(game.Battle!, attacker: false));

        Assert.True(game.ThrowDice(new Random(1)));

        Assert.Equal(card, game.CardShown((game.Battle ?? game.BattleFought)!, attacker: false));
        var line = game.Log.ToList().FindIndex(entry => entry.Text.StartsWith("Karta w walce"));
        Assert.Equal([card], game.CardsNamed(line, "Karta"));
    }

    [Fact]
    public void A_card_it_turns_up_in_vain_is_shown_too()
    {
        var game = Table();
        // only an attacker flanks, and the IBO defends
        var card = new Card("A-battle", CardKind.Action, "Karta") { Battle = BattleCard.Flanking };
        game.Cards = new OneCard(card, Red);
        var field = new HexCoord(4, 2);
        Put(game, field, Blue, UnitType.Infantry, 1);
        Learn(game, Advance.Tactics);
        Assert.True(game.Move(field, RedCity, new Dictionary<UnitType, int> { [UnitType.Infantry] = 1 }));
        var battle = game.Battle!;

        Assert.True(game.ThrowDice(new Random(1)));

        Assert.Null(battle.Defender.CardId);
        Assert.Equal(card.Id, battle.Defender.WastedId);
        Assert.Equal(card, game.CardShown(battle, attacker: false));
    }

    [Fact]
    public void Against_it_the_card_of_the_player_counts_at_once_and_its_own_only_at_the_dice()
    {
        var game = Table();
        var field = new HexCoord(4, 2);
        Put(game, field, Blue, UnitType.Infantry, 1);
        Learn(game, Advance.Tactics);
        Assert.True(game.Move(field, RedCity, new Dictionary<UnitType, int> { [UnitType.Infantry] = 1 }));
        var battle = game.Battle!;

        var card = new Card("A1", CardKind.Action, "Karta") { Battle = BattleCard.HighMorale };
        Assert.True(game.PlayInBattle(card, attacker: true));
        // as a card of its own would leave it, lying on the table before the throw
        battle.Defender.CardValue = 2;

        Assert.False(game.CardsFaceDown);
        Assert.Equal(GameState.MoraleValue, game.BattleBonus(battle, attacker: true)!.Value.Value);
        Assert.Equal(0, game.BattleBonus(battle, attacker: false)!.Value.Value);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void It_is_known_before_the_dice_whether_it_turns_a_card_up(int moreDefenders, bool turns)
    {
        var game = Table();
        game.Cards = new OneCard(new Card("A-none", CardKind.Action, "Karta"), Red);
        var field = new HexCoord(4, 2);
        Put(game, field, Blue, UnitType.Infantry, 1);
        if (moreDefenders > 0)
        {
            Put(game, RedCity, Red, UnitType.Infantry, moreDefenders);
        }

        Learn(game, Advance.Tactics);
        Assert.True(game.Move(field, RedCity, new Dictionary<UnitType, int> { [UnitType.Infantry] = 1 }));
        var battle = game.Battle!;
        Assert.True(game.IboPlaysFor(attacker: false));
        Assert.False(game.IboPlaysFor(attacker: true));
        Assert.Equal(turns, game.IboWillPlayCard(attacker: false));

        Assert.True(game.ThrowDice(new Random(1)));

        // a card that does not fit the fight has been turned up all the same
        Assert.Equal(turns, battle.Defender.CardTurned);
        Assert.Null(battle.Defender.CardPlayed);
    }

    // no text of an event card does anything to an IBO
    private static void Happen(GameState game, EventEffect effect, PlayerColor drawer = Blue)
    {
        game.Turn.EventDue = drawer;
        Assert.True(game.ResolveEvent(new Card($"E-{effect}", CardKind.Event, "Wydarzenie") { Happens = effect, Amount = 2 }));
    }

    private static void Pick(GameState game, string part)
    {
        var at = game.ChoreOptions().ToList().FindIndex(option => option.Contains(part, StringComparison.Ordinal));
        Assert.True(at >= 0, $"no '{part}' in: {string.Join(" | ", game.ChoreOptions())}");
        Assert.True(game.DoChore(at));
    }

    private static int Settlers(GameState game, HexCoord field, PlayerColor color) =>
        game[field].Units.GetValueOrDefault((color, UnitType.Settler));

    [Fact]
    public void A_baby_boom_gives_it_no_settler()
    {
        var game = Table();
        var (blue, red) = (Settlers(game, BlueCity, Blue), Settlers(game, RedCity, Red));

        Happen(game, EventEffect.BabyBoom);
        Pick(game, "Osadnik");

        Assert.Null(game.Chore);
        Assert.Equal((blue + 1, red), (Settlers(game, BlueCity, Blue), Settlers(game, RedCity, Red)));
    }

    [Theory]
    [InlineData(EventEffect.SharedYear)]
    [InlineData(EventEffect.Emissaries)]
    public void It_is_not_among_those_a_card_gives_to(EventEffect effect)
    {
        var game = Table();
        var held = (game.Amount(Red, Resource.Food), game.Amount(Red, Resource.CultureToken));

        Happen(game, effect);

        Assert.Null(game.Chore);
        Assert.Equal(held, (game.Amount(Red, Resource.Food), game.Amount(Red, Resource.CultureToken)));
    }

    // the player draws it, or an IBO with no temple of its own, so that the player sees to it as their own
    [Theory]
    [InlineData(Blue)]
    [InlineData(Red)]
    public void By_a_reformation_it_takes_one_of_the_players_temples(PlayerColor drawer)
    {
        var game = Table();
        Learn(game, CityElement.Temple.Requirement()!.Value);
        // a city grows no further than the number of its owner's cities
        Assert.True(game.ToggleCityElement(new HexCoord(0, 0), CityElement.Settlement, Blue));
        Assert.True(game.ToggleCityElement(BlueCity, CityElement.Temple, Blue));

        Happen(game, EventEffect.Reformation, drawer);
        Pick(game, "przejmuje");

        Assert.Null(game.Chore);
        Assert.Equal(Red, game[BlueCity].CityElements[CityElement.Temple]);
    }

    [Fact]
    public void By_a_reformation_it_turns_over_the_player_takes_one_of_its_temples()
    {
        var game = Table();
        Assert.True(game.ToggleCityElement(new HexCoord(5, 0), CityElement.Settlement, Red));
        Assert.True(game.ToggleCityElement(RedCity, CityElement.Temple, Red));

        Happen(game, EventEffect.Reformation, Red);
        Pick(game, "Świątynia");

        Assert.Null(game.Chore);
        Assert.Equal(Blue, game[RedCity].CityElements[CityElement.Temple]);
    }

    // of a card an IBO turns over, what it gives to others comes to the player, what it tells the drawer does not
    [Theory]
    [InlineData(EventEffect.SharedYear, 2, 0)]
    [InlineData(EventEffect.Emissaries, 0, 1)]
    [InlineData(EventEffect.Famine, 0, 0)]
    [InlineData(EventEffect.GoodYear, 0, 0)]
    public void Of_a_card_it_turns_over_the_player_gets_what_others_get(EventEffect effect, int food, int culture)
    {
        var game = Table();
        Set(game, Blue, Resource.Food, 0);
        var had = game.Amount(Blue, Resource.CultureToken);
        var theirs = (game.Amount(Red, Resource.Food), game.Amount(Red, Resource.CultureToken));

        Happen(game, effect, Red);

        Assert.Null(game.Chore);
        Assert.Equal((food, had + culture), (game.Amount(Blue, Resource.Food), game.Amount(Blue, Resource.CultureToken)));
        Assert.Equal(theirs, (game.Amount(Red, Resource.Food), game.Amount(Red, Resource.CultureToken)));
    }

    [Theory]
    [InlineData(EventEffect.BabyBoom)]
    [InlineData(EventEffect.Migration)]
    public void The_settler_its_card_gives_to_an_opponent_is_the_players(EventEffect effect)
    {
        var game = Table();
        var (blue, red) = (Settlers(game, BlueCity, Blue), Settlers(game, RedCity, Red));
        var mood = game[RedCity].Mood;

        Happen(game, effect, Red);
        Assert.Equal(Blue, game.Chore!.Player);
        Pick(game, "Osadnik");

        Assert.Null(game.Chore);
        Assert.Equal((blue + 1, red), (Settlers(game, BlueCity, Blue), Settlers(game, RedCity, Red)));
        Assert.Equal(mood, game[RedCity].Mood);
    }

    [Fact]
    public void Its_cities_count_for_a_prosperous_year_but_it_gets_nothing()
    {
        var game = Table();
        Assert.True(game.ToggleCityElement(new HexCoord(5, 0), CityElement.Settlement, Red));
        Assert.True(game.ToggleCityElement(new HexCoord(5, 4), CityElement.Settlement, Red));
        Set(game, Blue, Resource.Food, 0);
        var theirs = game.Amount(Red, Resource.Food);

        Happen(game, EventEffect.ProsperousYear);

        Assert.Equal(2, game.Amount(Blue, Resource.Food));
        Assert.Equal(theirs, game.Amount(Red, Resource.Food));
    }

    // whether the player's fire or one an IBO turns over: the player's city loses mood and its own does not
    [Theory]
    [InlineData(Blue)]
    [InlineData(Red)]
    public void A_fire_does_not_spread_to_its_city(PlayerColor drawer)
    {
        var game = Table();
        foreach (var column in Enumerable.Range(1, 5))
        {
            game[new HexCoord(column, 2)].Terrain = Terrain.Forest;
        }

        game[BlueCity].Mood = Mood.Happy;
        game[RedCity].Mood = Mood.Happy;

        Happen(game, EventEffect.Fire, drawer);
        if (drawer == Blue)
        {
            Pick(game, "Płonie");
        }

        Assert.Null(game.Chore);

        Assert.Equal((Mood.None, Mood.Happy), (game[BlueCity].Mood, game[RedCity].Mood));
    }

    private sealed class Face(int face) : Random
    {
        public override int Next(int minValue, int maxValue) => face;
    }

    // the one round of a battle, the player saying who falls where asked
    private static void Round(GameState game, int face)
    {
        Assert.True(game.ThrowDice(new Face(face)));
        while (game.Battle is { Stage: BattleStage.Casualties })
        {
            Assert.True(game.Lose(game.CanLose(true, UnitType.Infantry), UnitType.Infantry));
        }
    }

    // the face of the die, by its place on it: the first has no hit for so few, the eleventh counts six
    [Theory]
    [InlineData(4, 1, 10, true)]
    [InlineData(2, 2, 0, false)]
    public void Under_the_eclipse_the_player_attacking_it_keeps_the_card_only_by_winning(
        int attackers, int defenders, int face, bool kept)
    {
        var game = Table();
        var (field, town) = (new HexCoord(3, 2), new HexCoord(4, 2));
        Assert.True(game.ToggleCityElement(town, CityElement.Settlement, Red));
        Put(game, town, Red, UnitType.Infantry, defenders);
        Put(game, field, Blue, UnitType.Infantry, attackers);
        Learn(game, Advance.Tactics);
        Happen(game, EventEffect.Eclipse);

        Assert.True(game.Move(field, town, new Dictionary<UnitType, int> { [UnitType.Infantry] = attackers }));
        Assert.NotNull(game.Battle!.Eclipse);
        Round(game, face);

        Assert.Null(game.Battle);
        Assert.Equal(kept ? [Blue] : [], game.Trophies.Select(trophy => trophy.Player));
        Assert.Empty(game.Omens);
    }

    [Fact]
    public void Under_the_eclipse_the_card_is_the_players_when_it_attacks_in_vain()
    {
        var game = Theirs();
        var village = new HexCoord(4, 2);
        Assert.True(game.ToggleCityElement(village, CityElement.Settlement, Blue));
        Put(game, village, Blue, UnitType.Infantry, 2);
        Put(game, RedCity, Red, UnitType.Infantry, 2);
        Happen(game, EventEffect.Eclipse);

        Step(game, new IboStep(IboStepKind.Attack));
        Assert.NotNull(game.Battle!.Eclipse);
        Round(game, 0);

        Assert.Null(game.Battle);
        Assert.Equal([Blue], game.Trophies.Select(trophy => trophy.Player));
        Assert.Equal(2, game[village].Units[(Blue, UnitType.Infantry)]);
    }

    [Fact]
    public void The_Trojan_horse_keeps_it_from_its_card()
    {
        var game = Table();
        var (field, town) = (new HexCoord(3, 2), new HexCoord(4, 2));
        Assert.True(game.ToggleCityElement(town, CityElement.Settlement, Red));
        Put(game, town, Red, UnitType.Infantry, 2);
        Put(game, field, Blue, UnitType.Infantry, 2);
        Learn(game, Advance.Tactics);
        Set(game, Blue, Resource.CultureToken, 1);
        Set(game, Blue, Resource.Wood, 1);
        Happen(game, EventEffect.TrojanHorse);
        Assert.True(game.Move(field, town, new Dictionary<UnitType, int> { [UnitType.Infantry] = 2 }));
        Assert.False(game.IsDeniedCards(attacker: false));

        Assert.True(game.UseTrojanHorse());

        Assert.True(game.IsDeniedCards(attacker: false));
        Assert.Equal([Blue], game.Trophies.Select(trophy => trophy.Player));
    }

    // whole games with every civilization and every leader for the IBO, so that all of their powers get a turn
    [Theory]
    [MemberData(nameof(EveryLeader))]
    public void A_game_against_every_leader_runs_to_the_end(Civilization civilization, int leader) =>
        Play((int)civilization * 3 + leader, IboDifficulty.Hard, civilization, leader);

    public static TheoryData<Civilization, int> EveryLeader()
    {
        var all = new TheoryData<Civilization, int>();
        foreach (var civilization in Enum.GetValues<Civilization>())
        {
            for (var leader = 0; leader < 3; leader++)
            {
                all.Add(civilization, leader);
            }
        }

        return all;
    }

    // a game in which the Marauders of the IBO come to a player with two kinds of goods, who has to say which goes
    [Fact]
    public void A_game_goes_on_past_a_choice_the_player_owes_in_the_turn_of_the_IBO() =>
        Play((int)Civilization.Vikings * 3, IboDifficulty.Hard, Civilization.Vikings, deck: 917179728);

    // whole games against it with the decks of the project, the player doing no more than they have to
    [Theory]
    [InlineData(1, IboDifficulty.Easy)]
    [InlineData(2, IboDifficulty.Normal)]
    [InlineData(3, IboDifficulty.Hard)]
    [InlineData(4, IboDifficulty.Hard)]
    [InlineData(5, IboDifficulty.Harder)]
    [InlineData(6, IboDifficulty.Normal)]
    [InlineData(7, IboDifficulty.Hard)]
    [InlineData(8, IboDifficulty.Hard)]
    public void A_game_against_it_runs_to_the_end(int seed, IboDifficulty difficulty) => Play(seed, difficulty);

    // every length of the game with every rule for events; the other variants take turns
    public static TheoryData<int, GameLength, EventRule> EveryVariant()
    {
        var all = new TheoryData<int, GameLength, EventRule>();
        var seed = 0;
        foreach (var length in Enum.GetValues<GameLength>())
        {
            foreach (var events in Enum.GetValues<EventRule>())
            {
                all.Add(++seed, length, events);
            }
        }

        return all;
    }

    [Theory]
    [MemberData(nameof(EveryVariant))]
    public void A_game_against_it_runs_to_the_end_by_every_variant(int seed, GameLength length, EventRule events)
    {
        var variants = new Variants(events, length, RandomLeaders: seed % 2 == 0, AlternativeHistory: seed % 3 == 0);

        var game = Play(seed, IboDifficulty.Hard, variants: variants, limited: seed % 4 != 0);

        Assert.True(game.Turn.Age <= game.LastAge);
        // the text of a card counts for nobody where the sign alone does
        if (events == EventRule.SignOnly)
        {
            Assert.DoesNotContain(game.Log, line => line.Text.StartsWith("Treść wydarzenia"));
        }

        // and where it is a choice, a die makes it for the IBO
        if (events == EventRule.Choice)
        {
            Assert.Contains(game.Log, line => line.Note?.Contains("Opcjonalne Wydarzenia") == true);
        }
    }

    [Fact]
    public void The_wonders_lie_open_while_an_IBO_has_a_field_to_start_on()
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        Assert.True(game.SetIbo(Red, true));
        Assert.False(game.HasIbo);
        Assert.True(game.ToggleStartField(RedCity, Red));
        Assert.True(game.HasIbo);
        Assert.True(game.ToggleStartField(RedCity, Red));
        Assert.False(game.HasIbo);
    }

    [Theory]
    [InlineData(GameLength.Short, 2)]
    [InlineData(GameLength.Standard, 1)]
    public void The_shorter_game_gives_an_IBO_its_building_before_anybodys_turn(GameLength length, int cities)
    {
        var game = Table(new Variants(Length: length));

        Assert.Equal(cities, game.Cities(Red).Count());
        Assert.Single(game.Cities(Blue));
        Assert.Equal(Blue, game.Turn.Current);
        Assert.Equal(0, game.IboActionsTaken);
        Assert.Empty(game.Turn.IboSteps);
        Assert.Equal(cities - 1, game.Log.Count(entry => entry.Says.Code == LogCode.IboSetupBuild));
    }

    [Fact]
    public void The_second_free_advance_of_the_shorter_game_takes_its_cube_from_the_supply()
    {
        var game = Table(new Variants(Length: GameLength.Short));
        game.Turn.Stage = GameStage.Summary;
        game.Turn.Step = SummaryStep.SecondAdvance;
        game.Turn.Current = Red;
        var (cubes, advances) = (game.EventCubesLeft(Red), game.Owned.Count(owned => owned.Color == Red));

        Assert.True(game.TakeIboStep());

        Assert.Equal(advances + 1, game.Owned.Count(owned => owned.Color == Red));
        Assert.Equal(cubes, game.EventCubesLeft(Red));
    }

    private GameState Play(int seed, IboDifficulty difficulty, Civilization? civilization = null, int leader = 0,
        Variants? variants = null, bool limited = true, int? deck = null)
    {
        var decks = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(decks.FullName, "src", "CoC.Web", "Decks")))
        {
            decks = decks.Parent!;
        }

        using var cards = new CardStore(Path.Combine(decks.FullName, "src", "CoC.Web", "Decks"), _folder,
            NullLogger<CardStore>.Instance);
        var dice = new Random(seed);
        // the cards are shuffled with seeded dice too, so that a game goes the same way every time it is run
        var shuffle = deck is { } order ? new Random(order) : dice;
        var game = new GameState(2, 2);
        Assert.True(game.UseStandardMap(2));
        var ibo = game.Seating.Where(color => game.StartFields(color).Count > 0).Skip(seed % 2).First();
        Assert.True(game.SetIbo(ibo, true));
        if (civilization is { } theirs)
        {
            // the player takes another civilization each time, its powers meeting those of the IBO
            var mine = game.Seating.Where(color => game.StartFields(color).Count > 0).First(color => color != ibo);
            var other = (Civilization)(((int)theirs + 1 + leader * 4) % Enum.GetValues<Civilization>().Length);
            Assert.True(game.SetCivilization(ibo, theirs));
            Assert.True(game.SetCivilization(mine, other));
        }
        else
        {
            Assert.True(game.SetCivilizationMode(CivilizationMode.Random));
        }

        game.SetDifficulty(ibo, difficulty);
        game.SetVariants(variants ?? new Variants());
        game.SetLimitedPieces(limited);
        game.Cards = cards.For("game", shuffle);
        game.IboDice = dice;
        game.TileDraw = dice;
        game.Lots = dice;
        Assert.True(game.AcceptMap(dice));
        if (civilization is not null)
        {
            var city = game.Hexes.First(hex => hex.CityOwner == ibo).Coord;
            Put(game, city, ibo, UnitType.Leader);
            Assert.True(game.ChooseLeader(ibo, leader));
        }

        for (var move = 0; move < 6000 && game.Stage != GameStage.Over; move++)
        {
            // now and then as after a restart
            if (move % 97 == 96)
            {
                game = GameSave.TryDeserialize(GameSave.Serialize(game))!;
                game.Cards = cards.For("game", shuffle);
                game.IboDice = dice;
                game.TileDraw = dice;
                game.Lots = dice;
            }

            Assert.True(Move(game, dice),
                $"stuck at age {game.Turn.Age}.{game.Turn.Round} {game.Stage} {game.CurrentPlayer}: {game.IboWaits} "
                + $"raid {game.Raid?.Step} chore {game.Chore?.Kind} battle {game.Battle?.Stage} "
                + $"gifts {game.Gifts.Count}; "
                + string.Join(" | ", game.Log.TakeLast(5).Select(line => line.Text)));
        }

        Assert.Equal(GameStage.Over, game.Stage);
        Assert.Contains(game.Log, line => line.Text.StartsWith("Rozwija") && line.Player == ibo);
        return game;
    }

    // one thing that the table waits for, or else the next step of whoever plays
    private static bool Move(GameState game, Random dice)
    {
        if (game.IboAsk is not null)
        {
            return game.AnswerIboCard(null);
        }

        if (game.Battle is { } battle)
        {
            if (game.CanIboStep)
            {
                return game.TakeIboStep();
            }

            foreach (var attacker in new[] { true, false })
            {
                foreach (var type in Enum.GetValues<UnitType>())
                {
                    if (game.CanLose(attacker, type))
                    {
                        return game.Lose(attacker, type, dice);
                    }
                }
            }

            return battle.Stage == BattleStage.Decide ? game.FightOn() : game.ThrowDice(dice);
        }

        if (game.Aftermath is { } open)
        {
            return game.AftermathCities().Count > 0 ? game.SettleAftermath(game.AftermathCities()[0])
                : game.SkipAftermath() || game.TakePirateToken(Resource.MoodToken)
                                       || Enum.GetValues<UnitType>().Any(game.DropCargo);
        }

        if (game.Chore is not null)
        {
            return game.DoChore(0);
        }

        if (game.Raid is not null)
        {
            return game.SullaDue is not null ? game.AnswerSulla(true)
                : game.BarbarianSites().Count > 0 ? game.BarbariansSettle(game.BarbarianSites()[0])
                : game.BarrenSites().Count > 0 ? game.LayWaste(game.BarrenSites()[0])
                : game.MarchingArmies().Count > 0
                    ? game.March(game.MarchingArmies()[0], game.MarchTargets(game.MarchingArmies()[0])[0])
                : game.Raid.Fields.Any(city => game.BarbarianRecruits(city).Count > 0)
                  && game.Raid.Fields.Where(city => game.BarbarianRecruits(city).Count > 0)
                      .Any(city => game.Reinforce(city, game.BarbarianRecruits(city)[0])) ? true
                : game.PirateSeas().Count > 0 ? game.PlacePirates(game.PirateSeas()[0])
                : game.PirateFields().Any(game.RecallPirates) || Tribute(game);
        }

        // something the player takes or loses one way or another: the IBO waits for it, as the end of a turn does
        if (game.PersonOwesChoice)
        {
            return game.TakeGift(0);
        }

        if (game.IsIboTurn)
        {
            return game.TakeIboStep();
        }

        if (game.Turn.EventDue is not null)
        {
            return game.DismissEvent();
        }

        if (game.Stage == GameStage.Summary)
        {
            return game.ChooseFirstPlayer(game.CurrentPlayer)
                   || game.ContinueSummary()
                   || Enum.GetValues<Advance>().Any(game.TakeFreeAdvance)
                   || game.SkipSummaryStep();
        }

        return game.EndTurn();
    }

    private static bool Tribute(GameState game)
    {
        foreach (var resource in Enum.GetValues<Resource>())
        {
            if (game.PayTribute(resource))
            {
                return true;
            }
        }

        return game.TributeCities().Any(game.PayTributeInMood);
    }
}
