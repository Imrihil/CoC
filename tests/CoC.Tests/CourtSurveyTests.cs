using CoC.Game;

namespace CoC.Tests;

/// <summary>The stock the court bot takes of a color.</summary>
public class CourtSurveyTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;
    private static readonly HexCoord BlueCity = new(2, 2);
    private static readonly HexCoord RedCity = new(8, 2);

    private sealed class Hands : ICardSource
    {
        private readonly Dictionary<PlayerColor, List<Card>> _cards = [];

        public void Give(PlayerColor color, params Card[] cards) => _cards[color] = [.. cards];

        public IReadOnlyList<Card> Hand(PlayerColor color) => _cards.GetValueOrDefault(color) ?? [];

        public Card? Draw(PlayerColor color, CardKind kind, IReadOnlyCollection<string> held) => null;
    }

    // all plain and explored, but for a strait along the second row where asked for, with Blue's happy city of size one and Red's far off, both with nobody in them and the
    // stocks of Blue empty
    private static (GameState Game, Hands Hands) Table(bool strait = false)
    {
        var game = new GameState(11, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, strait && hex.Coord.Row == 1 ? Terrain.Water : Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        Assert.True(game.AcceptMap());
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        game.RemoveUnit(BlueCity, Blue, UnitType.Settler);
        game.RemoveUnit(RedCity, Red, UnitType.Settler);
        foreach (var resource in Enum.GetValues<Resource>())
        {
            if (game.Amount(Blue, resource) > 0)
            {
                Assert.True(game.ChangeAmount(Blue, resource, -game.Amount(Blue, resource)));
            }
        }

        var hands = new Hands();
        game.Cards = hands;
        return (game, hands);
    }

    private static CourtBrain.Survey Read(GameState game, bool cards = true) => CourtBrain.Read(game, Blue, cards);

    private static CourtBrain.Aim Aim(CourtBrain.Survey survey, ObjectiveGoal goal) =>
        Assert.Single(survey.Aims!, aim => aim.Goal == goal);

    private static Card Objective(ObjectiveGoal goal, string id = "O1") =>
        new(id, CardKind.Objective, goal.ToString()) { Goal = goal };

    [Fact]
    public void A_collecting_brings_what_the_city_may_work_of_what_lies_by_it()
    {
        var (game, _) = Table();
        var one = Read(game).Economy;

        Assert.True(game.ToggleCityElement(new HexCoord(4, 2), CityElement.Settlement, Blue));
        var two = Read(game).Economy;

        Assert.Equal(one.Action, one.Best[Resource.Food]);
        Assert.Equal(0, one.Best[Resource.Wood]);
        Assert.Equal(one.Action, one.Turn);
        Assert.True(two.Turn > one.Turn);
    }

    [Fact]
    public void An_equal_force_is_told_by_the_moves_it_has_to_make_with_one_more_for_tactics()
    {
        var (game, _) = Table();
        var camp = new HexCoord(4, 2);
        Assert.True(game.AddUnit(camp, Red, UnitType.Infantry));
        var apart = camp.Apart(BlueCity);

        var untaught = Assert.Single(Read(game).Perils);
        Assert.True(game.ToggleAdvance(Red, Advance.Tactics));
        var taught = Assert.Single(Read(game).Perils);

        Assert.Equal((Red, 1, apart + 1), (untaught.Enemy, untaught.Army, untaught.Actions));
        Assert.Equal(apart, taught.Actions);
    }

    [Fact]
    public void A_force_weaker_than_the_defence_threatens_nothing()
    {
        var (game, _) = Table();
        Assert.True(game.AddUnit(new HexCoord(4, 2), Red, UnitType.Infantry));
        Assert.True(game.AddUnit(BlueCity, Blue, UnitType.Infantry));
        Assert.True(game.AddUnit(BlueCity, Blue, UnitType.Infantry));

        Assert.Null(Assert.Single(Read(game).Perils).Enemy);
    }

    [Fact]
    public void A_goal_of_goods_takes_the_collecting_that_brings_them()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Objective(ObjectiveGoal.Timber));

        // no wood is to be had
        Assert.Null(Aim(Read(game), ObjectiveGoal.Timber).Actions);

        Assert.True(game.ChangeAmount(Blue, Resource.Wood, 5));
        Assert.Equal(0, Aim(Read(game), ObjectiveGoal.Timber).Actions);
    }

    [Fact]
    public void A_goal_of_a_group_takes_its_advances_and_what_pays_for_them()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Objective(ObjectiveGoal.Militarized));
        // ideas for three advances and a half: the fourth asks for a collecting
        Assert.True(game.ChangeAmount(Blue, Resource.Ideas, 7));
        var none = Aim(Read(game), ObjectiveGoal.Militarized).Actions!.Value;

        Assert.True(game.ToggleAdvance(Blue, Advance.Tactics));

        Assert.Equal(Advances.PerGroup + 1, none);
        Assert.Equal(Advances.PerGroup - 1, Aim(Read(game), ObjectiveGoal.Militarized).Actions);
    }

    [Fact]
    public void Angry_cities_are_told_by_the_uses_that_anger_them()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Objective(ObjectiveGoal.Despotic));
        HexCoord[] others = [new(2, 0), new(4, 2), new(4, 4)];
        foreach (var field in others)
        {
            Assert.True(game.ToggleCityElement(field, CityElement.Settlement, Blue));
        }

        foreach (var field in others.Append(BlueCity))
        {
            game.SetMood(field, Mood.Happy);
        }

        var happy = Aim(Read(game), ObjectiveGoal.Despotic).Actions;
        Assert.True(game.SetMood(BlueCity, Mood.Angry));

        Assert.Equal((12, 9), (happy, Aim(Read(game), ObjectiveGoal.Despotic).Actions));
    }

    [Fact]
    public void An_army_aboard_sails_up_and_lands_in_one_action()
    {
        var (game, _) = Table(strait: true);
        var far = new HexCoord(7, 1);
        Assert.True(game.AddUnit(far, Red, UnitType.Ship));
        Assert.True(game.AddUnit(far, Red, UnitType.Infantry));

        var peril = Assert.Single(Read(game).Perils);

        // one action to sail and land, one more to buy the tactics it has yet to learn
        Assert.Equal((Red, 1, 2, true), (peril.Enemy, peril.Army, peril.Actions, peril.Sea));
    }

    [Fact]
    public void An_army_ashore_takes_a_ship_where_that_is_sooner_than_the_walk()
    {
        var (game, _) = Table(strait: true);
        var camp = new HexCoord(7, 2);
        Assert.True(game.AddUnit(new HexCoord(0, 1), Red, UnitType.Ship));
        Assert.True(game.AddUnit(camp, Red, UnitType.Infantry));
        Assert.True(game.ToggleAdvance(Red, Advance.Tactics));

        var peril = Assert.Single(Read(game).Perils);

        Assert.True(camp.Apart(BlueCity) > 2);
        Assert.Equal((2, true), (peril.Actions, peril.Sea));
    }

    [Fact]
    public void No_more_land_than_the_ships_hold()
    {
        var (game, _) = Table(strait: true);
        var far = new HexCoord(7, 1);
        Assert.True(game.AddUnit(far, Red, UnitType.Ship));
        var camp = new HexCoord(7, 2);
        for (var i = 0; i < 4; i++)
        {
            Assert.True(game.AddUnit(camp, Red, UnitType.Infantry));
        }

        for (var i = 0; i < 3; i++)
        {
            Assert.True(game.AddUnit(BlueCity, Blue, UnitType.Infantry));
        }

        var peril = Assert.Single(Read(game).Perils);

        // two by sea would not do against three: the whole army walks
        Assert.Equal((4, false), (peril.Army, peril.Sea));
    }

    [Fact]
    public void A_conquest_across_the_water_is_told_by_the_voyage()
    {
        var (game, _) = Table(strait: true);
        Assert.True(game.AddUnit(new HexCoord(3, 1), Blue, UnitType.Ship));
        Assert.True(game.AddUnit(new HexCoord(3, 2), Blue, UnitType.Infantry));
        Assert.True(game.ToggleAdvance(Blue, Advance.Tactics));

        var target = Read(game).Conquest!;

        Assert.Equal((2, 0, true), (target.Actions, target.Recruits, target.Sea));
    }

    [Fact]
    public void Cards_the_asker_may_not_see_are_not_looked_at()
    {
        var (game, hands) = Table();
        hands.Give(Blue, Objective(ObjectiveGoal.Timber));

        Assert.Null(Read(game, cards: false).Aims);
    }

    [Fact]
    public void The_city_of_another_is_told_as_a_conquest_with_what_it_takes()
    {
        var (game, _) = Table();
        for (var i = 0; i < 2; i++)
        {
            Assert.True(game.AddUnit(new HexCoord(6, 2), Blue, UnitType.Infantry));
        }

        Assert.True(game.ToggleAdvance(Blue, Advance.Tactics));

        var target = Read(game).Conquest!;

        Assert.Equal((RedCity, Red, 0), (target.City, target.Owner, target.Recruits));
        Assert.Equal(new HexCoord(6, 2).Apart(RedCity), target.Actions);
        Assert.Equal((1d, 1), (target.Win, target.Points));
    }

    [Fact]
    public void A_standard_table_of_every_color_can_be_read_without_changing_it()
    {
        var game = GameState.Standard();
        var before = GameSave.Serialize(game);

        foreach (var color in game.Players)
        {
            _ = CourtBrain.Read(game, color, cards: true);
        }

        Assert.Equal(before, GameSave.Serialize(game));
    }
}
