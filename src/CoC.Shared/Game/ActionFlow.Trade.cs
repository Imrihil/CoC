namespace CoC.Game;

/// <summary>The trade routes of a turn while the player says what they are to bring and whom to pay.</summary>
public sealed partial class ActionFlow
{
    private (PlayerColor Player, TradeChoice Choice)? _trade;

    /// <summary>What the routes on offer are to bring, as put together so far.</summary>
    public TradeChoice Trading =>
        _trade is { } put && put.Player == Game.CurrentPlayer ? put.Choice : Game.SuggestTrade();

    /// <summary>The routes to draw on the map, only while they are being chosen.</summary>
    public IReadOnlyList<TradeRoute> TradeArrows => Game.TradePending ? Game.TradeRoutesOf(Trading) : [];

    public void CountTrade(Resource good, int by)
    {
        var goods = Trading.Goods.ToDictionary();
        goods[good] = Math.Max(0, goods.GetValueOrDefault(good) + by);
        _trade = (Game.CurrentPlayer, Trading with { Goods = goods });
    }

    /// <summary>Whether one more of the resource can go into the payment: it is had, and the price is not covered yet.</summary>
    public bool CanPayMore(Price price, Resource resource)
    {
        var payment = PaymentFor(price);
        return payment.GetValueOrDefault(resource) < Game.Amount(Game.CurrentPlayer, resource)
               && payment.Values.Sum() < price.Total;
    }

    /// <summary>Whether gold can be put on the rival: one with a market the routes reach, not paid yet.</summary>
    public bool CanPayForTrade(PlayerColor owner) => !Trading.Paid.Contains(owner) && Game.TradeMarkets.Contains(owner);

    public void PayForTrade(PlayerColor owner, bool pay)
    {
        List<PlayerColor> paid = [.. Trading.Paid.Where(other => other != owner)];
        if (pay)
        {
            paid.Add(owner);
        }

        _trade = (Game.CurrentPlayer, Trading with { Paid = paid });
    }

    public bool TakeTrade()
    {
        if (!Game.TakeTrade(Trading))
        {
            return false;
        }

        _trade = null;
        return true;
    }
}
