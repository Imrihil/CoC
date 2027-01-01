using CoC.Game;

namespace CoC.Tests;

/// <summary>The bot plays a card, takes the taxes or presses a button for what it brings, not because it may.</summary>
public class BotCardTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;
    private static readonly HexCoord BlueCity = new(2, 2);
    private static readonly HexCoord RedCity = new(8, 2);

    private static GameState Start()
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        Assert.True(game.AcceptMap());
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        return game;
    }

    private static List<BotMove> Order(GameState game, params BotMove[] moves) =>
        [.. new HeuristicBrain().Order(game, Blue, moves, new Random(1))];

    private static BotMove Play(CardEffect effect, bool asAction = false, PlayerColor? on = null) =>
        new OtherMove(Choice.Card, (_, _) => true, new CardUse(
            new Card(effect.ToString(), CardKind.Action, effect.ToString()) { Effect = effect, AsAction = asAction },
            On: on));

    private static BotMove Press(Deed deed) => new OtherMove(Choice.Deed, (_, _) => true, deed);

    [Fact]
    public void A_card_that_brings_something_is_played_and_one_that_brings_nothing_is_kept()
    {
        var game = Start();
        var ideas = Play(CardEffect.GoodIdeas);
        var spies = Play(CardEffect.Spies, on: Red);

        var order = Order(game, spies, ideas, new EndTurnMove());

        Assert.DoesNotContain(spies, order);
        Assert.Equal(ideas, order[0]);

        // with no room for ideas left, two more are nothing
        var limit = game.Limit(Blue, Resource.Ideas);
        Assert.NotNull(limit);
        Assert.True(game.ChangeAmount(Blue, Resource.Ideas, limit.Value - game.Amount(Blue, Resource.Ideas)));
        Assert.DoesNotContain(ideas, Order(game, ideas, new EndTurnMove()));
    }

    [Fact]
    public void Leadership_is_of_use_only_when_it_takes_no_action_itself()
    {
        var game = Start();
        var extra = Play(CardEffect.Leadership);
        var costly = Play(CardEffect.Leadership, asAction: true);

        var order = Order(game, costly, extra, new EndTurnMove());

        Assert.Contains(extra, order);
        Assert.DoesNotContain(costly, order);
    }

    [Fact]
    public void A_look_the_bot_makes_nothing_of_is_not_taken()
    {
        var game = Start();
        var look = Press(Deed.Calendar);

        Assert.DoesNotContain(look, Order(game, look, new EndTurnMove()));
    }

    [Fact]
    public void Taxes_are_taken_in_what_there_is_least_of()
    {
        var game = Start();
        Assert.True(game.ToggleAdvance(Blue, Advance.Bartering));
        Assert.True(game.ToggleAdvance(Blue, Advance.Taxes));
        game.ChangeAmount(Blue, Resource.Food, 2 - game.Amount(Blue, Resource.Food));
        game.ChangeAmount(Blue, Resource.MoodToken, 1);
        var food = game.Amount(Blue, Resource.Food);
        var goods = game.Amount(Blue, Resource.Wood) + game.Amount(Blue, Resource.Ore);
        var taxes = BotMoves.For(game, Blue, new Random(1)).OfType<OtherMove>()
            .Single(move => move.About is Ability.Taxes);

        Assert.True(taxes.Run(game, new Random(1)));

        Assert.Equal(food, game.Amount(Blue, Resource.Food));
        Assert.Equal(goods + 1, game.Amount(Blue, Resource.Wood) + game.Amount(Blue, Resource.Ore));
    }

    [Fact]
    public void The_great_statue_is_not_given_an_objective_met_or_nearly_so()
    {
        var game = Start();
        var merchant = new Card("O21", CardKind.Objective, "Kupiec") { Goal = ObjectiveGoal.Merchant };
        BotMove give = new OtherMove(Choice.Ability, (_, _) => true, new StatueGift(merchant));
        var economy = AdvanceGroup.Economy.All().ToList();

        // the whole group to learn: far enough off to be let go for an action
        Assert.Contains(give, Order(game, give, new EndTurnMove()));

        // one advance short of it
        foreach (var advance in economy.SkipLast(1))
        {
            Assert.True(game.ToggleAdvance(Blue, advance));
        }

        Assert.DoesNotContain(give, Order(game, give, new EndTurnMove()));

        // met
        Assert.True(game.ToggleAdvance(Blue, economy[^1]));
        Assert.DoesNotContain(give, Order(game, give, new EndTurnMove()));
    }

    // blue infantry attacking a red one next door, in a city or in the open
    private static GameState Attack(int attackers, bool city)
    {
        var game = Start();
        Assert.True(game.ToggleAdvance(Blue, Advance.Tactics));
        var target = new HexCoord(3, 2);
        if (city)
        {
            Assert.True(game.ToggleCityElement(target, CityElement.Settlement, Red));
        }

        for (var i = 0; i < attackers; i++)
        {
            Assert.True(game.AddUnit(BlueCity, Blue, UnitType.Infantry));
        }

        Assert.True(game.AddUnit(target, Red, UnitType.Infantry));
        Assert.True(game.Move(BlueCity, target, new Dictionary<UnitType, int> { [UnitType.Infantry] = attackers }));
        Assert.NotNull(game.Battle);
        return game;
    }

    [Fact]
    public void A_card_is_laid_in_a_battle_only_where_it_changes_enough()
    {
        var morale = new Card("A6", CardKind.Action, "Morale") { Battle = BattleCard.HighMorale };
        BotMove lay = new OtherMove(Choice.Card, (_, _) => true, new BattleUse(morale, Attacker: true));
        BotMove toss = new OtherMove(Choice.Battle, (_, _) => true, new BattlePress("throw", true));

        // a city to be had, and an even enough fight for it
        Assert.Equal(lay, Order(Attack(1, city: true), toss, lay)[0]);

        // four against one in the open: won as good as surely, and nothing to take
        Assert.Equal([toss], Order(Attack(4, city: false), toss, lay));
    }

    [Fact]
    public void A_round_with_more_in_it_goes_better_and_a_plain_one_as_ever()
    {
        var one = new BattleOdds.Force(1, 0, 0, 0);
        var plain = BattleOdds.Of(one, one).Win;

        Assert.Equal(plain, BattleOdds.Round(one, one, default, default).Win, 6);
        // two more on the value: a hit twice as likely, for that round alone
        Assert.Equal(4.0 / 9 + 2.0 / 9 * plain, BattleOdds.Round(one, one, new(Value: 2), default).Win, 6);
        Assert.True(BattleOdds.Round(one, one, default, new(Mute: true)).Win > plain);
        Assert.True(BattleOdds.Round(one, one, default, new(Cancels: 1)).Win < plain);
    }
}
