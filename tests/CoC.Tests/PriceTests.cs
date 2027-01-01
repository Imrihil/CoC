using CoC.Game;

namespace CoC.Tests;

public class PriceTests
{
    [Fact]
    public void A_token_given_once_pays_for_two_units_and_no_more()
    {
        var price = Price.Resources(food: 2, ore: 2).OnceForTwo(Resource.CultureToken, Resource.Food, Resource.Ore);
        Dictionary<Resource, int> Paying(int culture, int food, int ore) => new()
        {
            [Resource.CultureToken] = culture, [Resource.Food] = food, [Resource.Ore] = ore,
        };

        Assert.True(price.IsPaidBy(Paying(0, 2, 2)));
        Assert.False(price.Discounted(Paying(0, 2, 2)));
        Assert.True(price.IsPaidBy(Paying(1, 0, 2)));
        Assert.True(price.Discounted(Paying(1, 1, 1)));
        Assert.False(price.IsPaidBy(Paying(2, 0, 0)));
        Assert.False(price.IsPaidBy(Paying(1, 2, 1)));
        // only where there is not enough without it
        Assert.False(price.Suggest(_ => 3)!.ContainsKey(Resource.CultureToken));
        Assert.Equal(2, price.Suggest(r => r == Resource.Food ? 0 : 3)!.GetValueOrDefault(Resource.Ore));

        // with the arena mood does for the culture, still once
        var alike = price.WithTokensAlike();
        Assert.True(alike.IsPaidBy(new Dictionary<Resource, int> { [Resource.MoodToken] = 1, [Resource.Ore] = 2 }));
        Assert.False(alike.IsPaidBy(new Dictionary<Resource, int>
        {
            [Resource.MoodToken] = 1, [Resource.CultureToken] = 1,
        }));
    }

    [Fact]
    public void A_price_has_a_choice_only_when_what_there_is_pays_it_in_two_ways()
    {
        var price = Price.Resources(food: 1, ore: 1);
        static Func<Resource, int> Holding(int food = 0, int ore = 0, int gold = 0) => resource => resource switch
        {
            Resource.Food => food,
            Resource.Ore => ore,
            Resource.Gold => gold,
            _ => 0,
        };

        // however much there is of what is asked for, it goes one way; gold to spare opens another
        Assert.False(price.HasChoice(Holding(food: 5, ore: 5)));
        Assert.True(price.HasChoice(Holding(food: 5, ore: 5, gold: 1)));
        // gold that has to go in is no choice, nor is a price that cannot be paid
        Assert.False(price.HasChoice(Holding(food: 1, gold: 1)));
        Assert.True(price.HasChoice(Holding(food: 1, gold: 2)));
        Assert.False(price.HasChoice(Holding(food: 1)));
        // with a unit waived, which one is left out is a choice
        Assert.True(price.Less(1).HasChoice(Holding(food: 1, ore: 1)));
        Assert.False(price.Less(1).HasChoice(Holding(food: 1)));
        // ideas go for food, and the token given once for two units where it is held
        Assert.True(Price.Of(2, Resource.Food, Resource.Ideas).HasChoice(_ => 2));
        Assert.False(price.OnceForTwo(Resource.CultureToken, Resource.Food, Resource.Ore).HasChoice(Holding(1, 1)));
        Assert.True(price.OnceForTwo(Resource.CultureToken, Resource.Food, Resource.Ore).HasChoice(_ => 1));
        Assert.False(Price.Free.HasChoice(_ => 3));
    }

    [Theory]
    [InlineData(2, 2, 0, 2, 0)]
    [InlineData(2, 1, 1, 1, 0)]
    [InlineData(2, 0, 2, 0, 0)]
    [InlineData(1, 0, 1, 0, 1)]
    public void An_advance_is_offered_to_be_paid_in_ideas_before_food(
        int food, int ideas, int foodPaid, int ideasPaid, int goldPaid)
    {
        var payment = GameState.AdvancePrice.Suggest(r => r switch
        {
            Resource.Food => food,
            Resource.Ideas => ideas,
            Resource.Gold => 5,
            _ => 0,
        })!;

        Assert.Equal((foodPaid, ideasPaid, goldPaid),
            (payment.GetValueOrDefault(Resource.Food), payment.GetValueOrDefault(Resource.Ideas),
                payment.GetValueOrDefault(Resource.Gold)));
    }

    [Fact]
    public void Spending_one_thing_first_leaves_the_rest_of_a_price_payable()
    {
        // the second part can only be the idea, so the first has to do without it
        var price = Price.Of(1, Resource.Food, Resource.Ideas).SpendingFirst(Resource.Ideas)
                    + Price.Of(1, Resource.Wood, Resource.Ideas);

        var payment = price.Suggest(r => r is Resource.Food or Resource.Ideas ? 1 : 0)!;

        Assert.Equal((1, 1), (payment[Resource.Food], payment[Resource.Ideas]));
    }

    [Fact]
    public void A_price_says_what_it_asks_for_kind_by_kind_and_how_much_of_it_is_waived()
    {
        var price = Price.Resources(wood: 2, food: 1) + Price.Of(1, Resource.CultureToken);

        Assert.Equal([(Resource.Food, 1), (Resource.Wood, 2), (Resource.CultureToken, 1)], price.Asked);
        Assert.Equal(0, price.Waived);
        // what may stand in is not asked for, and what is waived stays in the count: the payer picks it
        Assert.Equal(price.Asked, price.Less(1).Asked);
        Assert.Equal(1, price.Less(1).Waived);
        Assert.Empty(Price.Free.Asked);
    }

    [Fact]
    public void A_price_is_written_in_signs_for_the_panels_and_in_words_for_a_tooltip()
    {
        var price = Price.Resources(food: 2, ore: 1);

        Assert.Equal("2 {Food}, 1 {Ore}", price.Signs);
        Assert.Equal("2 × Żywność, 1 × Ruda", price.ToString());
        Assert.Equal("za darmo", Price.Free.ToString());
        Assert.Equal("", Price.Free.Signs);
    }
}
