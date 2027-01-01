using CoC.Game;

namespace CoC.Tests;

/// <summary>The player's rules of play, which the strategic bot goes by.</summary>
public class BotRulesTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;
    private static readonly HexCoord Home = new(2, 2);
    private static readonly HexCoord Away = new(8, 2);

    // all plain and explored, with Blue's happy city of size one at Home and Red's far off
    private static GameState Start()
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(Home, Blue));
        Assert.True(game.ToggleStartField(Away, Red));
        Assert.True(game.SetBot(Blue, BotKind.Strategic));
        Assert.True(game.AcceptMap());
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        return game;
    }

    private static HexCoord[] Around(GameState game, HexCoord field) =>
        [.. field.Neighbours().Where(game.Contains)];

    private static void City(GameState game, HexCoord field, PlayerColor color) =>
        Assert.True(game.ToggleCityElement(field, CityElement.Settlement, color));

    private static int Infantry(GameState game, HexCoord field, PlayerColor color) =>
        game[field].Units.GetValueOrDefault((color, UnitType.Infantry));

    // Blue's turn played by the strategic bot from where the table stands
    private static List<BotMove> Play(GameState game)
    {
        var brain = new HeuristicBrain4();
        var random = new Random(3);
        List<BotMove> made = [];
        for (var i = 0; i < 40 && game.CurrentPlayer == Blue && game.Stage == GameStage.Turns; i++)
        {
            made.Add(Bot.Step(game, brain, random) ?? throw new InvalidOperationException("stuck"));
        }

        return made;
    }

    private static BotMove First(GameState game) =>
        new HeuristicBrain4().Order(game, Blue, BotMoves.For(game, Blue, new Random(3)), new Random(3)).First();

    // ----- the turn is not passed -----

    // on a slow machine the thinking runs out of time before any plan but ending the turn is finished
    [Fact]
    public void A_search_cut_short_does_not_pass_the_turn()
    {
        var game = Start();
        City(game, new HexCoord(4, 2), Blue);
        var brain = new HeuristicBrain4 { Patience = -1 };
        var random = new Random(3);

        var first = Bot.Step(game, brain, random);
        var second = Bot.Step(game, brain, random);

        Assert.IsNotType<EndTurnMove>(first);
        Assert.IsNotType<EndTurnMove>(second);
        Assert.Equal(Blue, game.CurrentPlayer);
    }

    [Fact]
    public void A_planning_bot_cut_short_does_not_pass_the_turn_either()
    {
        var game = Start();
        City(game, new HexCoord(4, 2), Blue);
        var brain = new HeuristicBrain3 { Patience = -1 };
        var random = new Random(3);

        var first = Bot.Step(game, brain, random);
        var second = Bot.Step(game, brain, random);

        Assert.IsNotType<EndTurnMove>(first);
        Assert.IsNotType<EndTurnMove>(second);
        Assert.Equal(Blue, game.CurrentPlayer);
    }

    // ----- one unit more -----

    [Fact]
    public void A_threatened_city_is_given_one_defender_more_than_come()
    {
        var game = Start();
        Learn(game, Red, Advance.Tactics);
        var army = new HexCoord(4, 2);
        Assert.Equal(2, army.Apart(Home));
        Put(game, army, Red, UnitType.Infantry, 2);
        Put(game, Home, Blue, UnitType.Infantry);
        Set(game, Resource.Food, 2);
        Set(game, Resource.Ore, 5);
        Set(game, Resource.Wood, 5);
        Assert.Equal(2, HeuristicBrain4.Short(game, Blue, Home));

        Play(game);

        Assert.Equal(3, Infantry(game, Home, Blue));
    }

    [Fact]
    public void An_attack_is_made_with_everyone_that_can_be_spared()
    {
        var game = Start();
        Learn(game, Advance.Tactics);
        var field = Around(game, Away)[0];
        Put(game, field, Blue, UnitType.Infantry, 3);
        Put(game, Away, Red, UnitType.Infantry);
        // with one action left, so that the attack is not put off for something else
        game.Turn.Actions = 2;

        var attack = Assert.Single(Play(game).OfType<MarchMove>(), march => march.To == Away);

        Assert.Equal(3, attack.Group[UnitType.Infantry]);
    }

    [Fact]
    public void An_attack_with_fewer_than_can_be_spared_is_not_even_weighed()
    {
        var game = Start();
        Learn(game, Advance.Tactics);
        var field = Around(game, Away)[0];
        Put(game, field, Blue, UnitType.Infantry, 3);
        Put(game, Away, Red, UnitType.Infantry);

        var attacks = HeuristicBrain4.Reinforced(game, Blue, BotMoves.For(game, Blue, new Random(1)))
            .OfType<MarchMove>().Where(march => march.To == Away).ToList();

        Assert.NotEmpty(attacks);
        Assert.All(attacks, march => Assert.Equal(3, march.Group[UnitType.Infantry]));
    }

    [Fact]
    public void A_city_with_an_enemy_next_to_it_is_not_left_short_for_an_attack()
    {
        var game = Start();
        Learn(game, Advance.Tactics);
        Learn(game, Red, Advance.Tactics);
        // Red's city next to Blue's, and another army of Red on the other side of Blue's
        var target = Around(game, Home).First(next => next.Column > Home.Column);
        var other = Around(game, Home).First(next => next.Column < Home.Column);
        City(game, target, Red);
        Put(game, target, Red, UnitType.Infantry);
        Put(game, other, Red, UnitType.Infantry);
        Put(game, Home, Blue, UnitType.Infantry, 2);

        Play(game);

        Assert.True(Infantry(game, Home, Blue) >= 2, $"{Infantry(game, Home, Blue)} left at home");
    }

    // ----- exploring and founding -----

    // two cities of Blue on its starting ground, a settler two fields off both, and the far end of the map face down
    private static (GameState Game, HexCoord Site) ThirdCity()
    {
        var game = Start();
        City(game, new HexCoord(0, 2), Blue);
        var site = new HexCoord(4, 2);
        Put(game, site, Blue, UnitType.Settler);
        foreach (var hex in game.Hexes)
        {
            hex.IsStartTile = true;
            hex.IsHidden = hex.Coord.Column >= 7 && hex.CityOwner is null;
        }

        return (game, site);
    }

    [Fact]
    public void A_third_city_on_old_ground_is_worth_nothing()
    {
        var (game, site) = ThirdCity();

        Assert.True(HeuristicBrain4.Barren(game, Blue, site));
        Play(game);

        Assert.Equal(2, game.Cities(Blue).Count);
    }

    [Fact]
    public void A_third_city_is_founded_where_it_reaches_ground_turned_over()
    {
        var (game, site) = ThirdCity();
        // the field beyond the site was turned over in the game
        var found = Around(game, site).First(next => next.Column > site.Column);
        game[found].IsStartTile = false;

        Assert.False(HeuristicBrain4.Barren(game, Blue, site));
        Play(game);

        Assert.Contains(site, game.Cities(Blue));
    }

    [Fact]
    public void A_settler_by_the_unknown_goes_to_turn_it_over()
    {
        // two cities already, and nothing new for a third to reach: the settler is for looking further
        var (game, _) = ThirdCity();
        foreach (var hex in game.Hexes)
        {
            hex.IsHidden = hex.Coord.Column is 5 or 6;
        }

        Play(game);

        Assert.Contains(game.Hexes, hex => hex.Coord.Column is 5 or 6 && !hex.IsHidden);
    }

    [Fact]
    public void The_biggest_city_keeps_two_fields_beside_it_to_collect_from()
    {
        var game = Start();
        var around = Around(game, Home);
        // only two of the fields beside the city give anything
        foreach (var field in around.Skip(2))
        {
            game[field].IsBarren = true;
        }

        var site = around[0];
        Put(game, site, Blue, UnitType.Settler);

        Assert.True(HeuristicBrain4.Crowds(game, Blue, site));
        Play(game);
        Assert.DoesNotContain(site, game.Cities(Blue));

        // with a third field there, one of them can be built on
        game[around[2]].IsBarren = false;
        Assert.False(HeuristicBrain4.Crowds(game, Blue, site));
    }

    // ----- the mood of the biggest city -----

    [Fact]
    public void The_biggest_city_is_not_made_angrier_for_another_building()
    {
        var game = Start();
        City(game, new HexCoord(0, 2), Blue);
        // a third city, for the biggest to have room to grow
        City(game, new HexCoord(0, 4), Blue);
        Learn(game, CityElement.Obelisk.Requirement()!.Value, CityElement.Academy.Requirement()!.Value);
        Assert.True(game.ToggleCityElement(Home, CityElement.Obelisk, Blue));
        game[Around(game, Home)[0]].Terrain = Terrain.Forest;
        foreach (var resource in new[] { Resource.Wood, Resource.Ore, Resource.Gold })
        {
            Set(game, resource, 6);
        }

        Set(game, Resource.Food, 0);
        // the city has worked once this turn: a second time would spoil its mood
        Assert.True(game.Collect(Home, [new Harvest(Home, Resource.Food)]));
        var again = BotMoves.For(game, Blue, new Random(1))
            .First(move => move is BuildMove build && build.City == Home);

        Assert.True(HeuristicBrain4.Sours(game, Blue, again));
        Play(game);

        Assert.Equal(Mood.Happy, game[Home].Mood);
    }

    // raising a wonder works a city too
    [Fact]
    public void A_wonder_is_not_raised_at_the_cost_of_the_mood_of_the_biggest_city()
    {
        var game = Start();
        Set(game, Resource.Food, 0);
        var wonder = new WonderMove(Home, new Card("W1", CardKind.Wonder, "Cud"));
        Assert.False(HeuristicBrain4.Sours(game, Blue, wonder));

        Assert.True(game.Collect(Home, [new Harvest(Home, Resource.Food)]));

        Assert.True(HeuristicBrain4.Sours(game, Blue, wonder));
    }

    [Fact]
    public void The_biggest_city_may_grow_angrier_to_be_held()
    {
        var game = Start();
        Learn(game, Red, Advance.Tactics);
        Put(game, Around(game, Home)[0], Red, UnitType.Infantry, 2);
        Set(game, Resource.Food, 1);
        Set(game, Resource.Ore, 5);
        Assert.True(game.Collect(Home, [new Harvest(Home, Resource.Food)]));
        var recruit = BotMoves.For(game, Blue, new Random(1))
            .First(move => move is RecruitMove raise && raise.City == Home
                           && raise.Order.Units.Keys.All(type => type == UnitType.Infantry));

        Assert.False(HeuristicBrain4.Sours(game, Blue, recruit));
    }

    // ----- what one collecting brings -----

    [Fact]
    public void What_one_collecting_brings_counts_the_mood_and_the_free_fields()
    {
        var game = Start();
        Assert.Equal(2, HeuristicBrain4.Potential(game, Blue));

        Assert.True(game.SetMood(Home, Mood.Angry));
        Assert.Equal(1, HeuristicBrain4.Potential(game, Blue));
        var angry = HeuristicBrain4.Rules(game, Blue);

        Assert.True(game.SetMood(Home, Mood.Happy));
        Assert.True(HeuristicBrain4.Rules(game, Blue) > angry);

        // enemies on every field beside it leave the city its own field alone
        foreach (var field in Around(game, Home))
        {
            Put(game, field, Red, UnitType.Infantry);
            if (Around(game, Home).Count(at => game[at].Units.Count > 0) == 4)
            {
                break;
            }
        }

        foreach (var field in Around(game, Home).Where(at => game[at].Units.Count == 0))
        {
            game[field].IsBarren = true;
        }

        Assert.Equal(1, HeuristicBrain4.Potential(game, Blue));
    }

    [Fact]
    public void The_bot_raises_what_its_city_can_collect()
    {
        var game = Start();
        Assert.True(game.SetMood(Home, Mood.Angry));
        Set(game, Resource.MoodToken, 3);
        var before = HeuristicBrain4.Potential(game, Blue);

        Play(game);

        Assert.True(HeuristicBrain4.Potential(game, Blue) > before);
    }

    // ----- who starts the next age -----

    private static GameState Choosing(int age)
    {
        var game = Start();
        Set(game, Resource.CultureToken, 4);
        game.Turn.Age = age;
        game.Turn.Stage = GameStage.Summary;
        game.Turn.Step = SummaryStep.FirstPlayer;
        game.Turn.Current = Blue;
        return game;
    }

    private static PlayerColor Named(GameState game)
    {
        var move = First(game);
        Assert.True(move.Run(game, new Random(1)));
        return game.FirstPlayer;
    }

    [Theory]
    [InlineData(1, Blue)]
    [InlineData(4, Blue)]
    [InlineData(5, Red)]
    public void The_bot_names_itself_first_in_every_age_but_the_last(int age, PlayerColor first)
    {
        Assert.Equal(first, Named(Choosing(age)));
    }

    // with nothing an event brings to fear, the say safe and something to do, it waits for six actions in a row
    [Theory]
    [InlineData(2, Red)]
    [InlineData(4, Blue)]
    public void A_shielded_bot_sometimes_goes_last_to_move_twice_running_later(int age, PlayerColor first)
    {
        var game = Choosing(age);
        Learn(game, Advance.Irrigation, Advance.Sanitation, Advance.Myths);
        Set(game, Resource.CultureToken, 6);

        Assert.Equal(first, Named(game));
    }

    [Fact]
    public void Tokens_that_give_the_say_are_worth_more_as_the_age_ends()
    {
        var game = Start();
        Set(game, Resource.CultureToken, 3);

        var early = HeuristicBrain4.Rules(game, Blue);
        game.Turn.Round = 3;

        Assert.True(HeuristicBrain4.Rules(game, Blue) > early);
    }
}
