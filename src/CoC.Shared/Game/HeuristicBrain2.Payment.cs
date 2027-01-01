namespace CoC.Game;

// how a move is paid for: not always with what is asked for first, but with what costs least to give up, so that
// gold goes where the resource asked for is the one a goal or a building is waiting for, and a mood token a main
// city needs stays where it is
public sealed partial class HeuristicBrain2
{
    // the move with the cheapest way of paying for it said on it; as it was where there is nothing to choose
    private static BotMove Paid(View view, BotMove move)
    {
        if (Cost(view, move) is not { } price || price.Total == 0)
        {
            return move;
        }

        var payment = Cheapest(view, move, price);
        return payment is null
            ? move
            : move switch
            {
                AdvanceMove advance => advance with { Payment = payment },
                HappinessMove happy => happy with { Payment = payment },
                BuildMove build => build with { Payment = payment },
                RecruitMove recruit => recruit with { Payment = payment },
                _ => move,
            };
    }

    // what the move says it pays, where it says so
    private static IReadOnlyDictionary<Resource, int>? PaymentOf(BotMove move) => move switch
    {
        AdvanceMove advance => advance.Payment,
        HappinessMove happy => happy.Payment,
        BuildMove build => build.Payment,
        WonderMove wonder => wonder.Payment,
        RecruitMove recruit => recruit.Payment,
        _ => null,
    };

    // every way of paying the price out of what there is, the cheapest of them by what giving it up costs;
    // the obvious way where there are too many ways to look through
    private static Dictionary<Resource, int>? Cheapest(View view, BotMove move, Price price)
    {
        var kinds = price.Accepted.Where(resource => view.Game.Amount(view.Color, resource) > 0).ToList();
        var ways = 1.0;
        foreach (var kind in kinds)
        {
            ways *= Math.Min(view.Game.Amount(view.Color, kind), price.Total) + 1;
        }

        if (kinds.Count < 2 || ways > 20000)
        {
            return null;
        }

        Dictionary<Resource, int>? best = null;
        var bestCost = double.MaxValue;
        var payment = new Dictionary<Resource, int>();

        void Try(int at, int put)
        {
            if (at == kinds.Count)
            {
                if (put > 0 && price.IsPaidBy(payment))
                {
                    var cost = view.Outlay(payment) + view.Reserved(move, payment);
                    if (cost < bestCost - 1e-9)
                    {
                        bestCost = cost;
                        best = new Dictionary<Resource, int>(payment);
                    }
                }

                return;
            }

            var most = Math.Min(view.Game.Amount(view.Color, kinds[at]), price.Total - put);
            for (var amount = 0; amount <= most; amount++)
            {
                if (amount == 0)
                {
                    payment.Remove(kinds[at]);
                }
                else
                {
                    payment[kinds[at]] = amount;
                }

                Try(at + 1, put + amount);
            }

            payment.Remove(kinds[at]);
        }

        Try(0, 0);
        return best;
    }
}
