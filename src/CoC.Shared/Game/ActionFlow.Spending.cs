namespace CoC.Game;

public sealed partial class ActionFlow
{
    /// <summary>
    /// What the action being put together takes from the supplies once it goes through, as the panel has it set: the
    /// payment of its price, and what is paid besides it. Empty while nothing of the kind is under way.
    /// </summary>
    public IReadOnlyDictionary<Resource, int> Spending()
    {
        var spent = new Dictionary<Resource, int>();
        if (Game.Phase != GamePhase.Play || Game.Stage != GameStage.Turns || Game.IsBusy || Game.PendingRoll is not null)
        {
            return spent;
        }

        var player = Game.CurrentPlayer;
        void Add(Resource resource, int count) => spent[resource] = spent.GetValueOrDefault(resource) + count;

        // paid besides the price, out of what that leaves, the obvious way
        void Pay(Price fee)
        {
            foreach (var (resource, count) in
                     fee.Suggest(r => Game.Amount(player, r) - spent.GetValueOrDefault(r)) ?? [])
            {
                Add(resource, count);
            }
        }

        if (PendingPrice() is { } price)
        {
            var payment = PaymentFor(price);
            foreach (var (resource, count) in payment)
            {
                Add(resource, count);
            }

            // medicine hands one of the resources of a recruiting back
            if (Action == TurnAction.ActivateCity && Task == CityTask.Recruit && MedicineBack(price) is { } back)
            {
                Add(back, -1);
            }

            // free education takes an idea or a gold for its token
            if (Action == TurnAction.Advance && ChosenAdvance is { } advance && Educate is { } token
                && Game.CanEducate(advance, payment) && Game.EducationPrices(advance, payment).Contains(token))
            {
                Add(token, 1);
            }
        }

        // the mood the taxes are asked for with, unless Cnut has a city work for them instead
        if (Open == Ability.Taxes)
        {
            Pay(Game.Fee(Ability.Taxes));
        }

        // the price of happiness has the fee of the voting in it already
        if (Extra is { } extra && extra != Ability.Voting)
        {
            Pay(Game.Fee(extra));
        }

        if (Royal && CardInPlay is null && City is { } city && Task is { } task && Game.RoyalFee(city, task) is { } fee)
        {
            Pay(fee);
        }

        if (Action == TurnAction.Move && Roads)
        {
            Pay(GameState.RoadsPrice);
        }

        // the culture that lengthens the reach goes with the die
        if (Action == TurnAction.Influence && City is { } from && Field is { } target
            && (Element is not null || WinOver is not null) && Game.ReachCost(from, target) is > 0 and var reach)
        {
            Add(Resource.CultureToken, reach);
        }

        return spent;
    }

    // the price the panel asks a payment for, so that the two never ask about different ones
    private Price? PendingPrice() => Action switch
    {
        TurnAction.Advance when ChosenAdvance is { } advance => AdvanceCost(advance),
        TurnAction.Happiness when Levels.Count > 0 => Game.HappinessPrice(Levels, Extra is not null),
        TurnAction.ActivateCity when City is { } city => Task switch
        {
            CityTask.Build when WonderCard is { } card => Game.WonderPrice(city, card),
            CityTask.Build when Element is { } element => Game.BuildPrice(city, element, CardInPlay),
            CityTask.Recruit when Order() is var order && (order.Units.Count > 0 || order.Card) =>
                Game.RecruitPrice(city, order),
            _ => null,
        },
        _ => null,
    };
}
