using System.Text.Json.Serialization;

namespace CoC.Game;

/// <summary>Something a civilization gives in one of several ways, waiting for the player to say which.</summary>
public sealed record Gift(
    PlayerColor Player,
    // saved under the name the sentence had when it was saved whole
    [property: JsonPropertyName("why")] LogText Says,
    List<ResourceChange> Options)
{
    [JsonIgnore]
    public string Why => LogPolish.Of(Says);
}

/// <summary>
/// The abilities of civilizations and their leaders that are not tied to one action: who has what, and what is given
/// for the player to choose.
/// </summary>
public sealed partial class GameState
{
    public const int CaptiveLimit = 4;

    // what may stand in for any resource stands in for these
    private static readonly Resource[] Goods = [Resource.Food, Resource.Wood, Resource.Ore];

    /// <summary>Whether the player has this advance of their civilization.</summary>
    public bool Has(PlayerColor color, CivPower power) =>
        !IsIbo(color)
        && CivilizationOf(color)?.Advances().FirstOrDefault(a => a.Power == power) is { } advance
        && HasCivAdvance(color, advance);

    /// <summary>The player's leader that is on the map, when there is a civilization and one was drawn.</summary>
    public Leader? LeaderOnMap(PlayerColor color) => IsIbo(color) ? null : LeaderAt(color)?.Leader;

    /// <summary>Whether that leader of the player stands on the field, which makes its city theirs.</summary>
    public bool IsWith(HexCoord field, PlayerColor color, Leader leader) =>
        this[field].Units.ContainsKey((color, UnitType.Leader)) && LeaderOnMap(color) == leader;

    /// <summary>Whether the captives are to be shown: only the Aztecs ever have any.</summary>
    public bool CountsCaptives(PlayerColor color) =>
        CivilizationOf(color) == Civilization.Aztecs || Amount(color, Resource.Captive) > 0;

    /// <summary>What is waiting to be taken one way or another, the oldest first.</summary>
    public IReadOnlyList<Gift> Gifts => Turn.Gifts;

    /// <summary>Whether a person, not a bot or an IBO, still has to say what they take or lose.</summary>
    public bool PersonOwesChoice => Turn.Gifts.Any(gift => !IsIbo(gift.Player) && !IsBot(gift.Player));

    private void Offer(PlayerColor player, LogText why, params ResourceChange[] options) =>
        Turn.Gifts.Add(new Gift(player, why, [.. options]));

    // one of the goods the player has is taken, as they say; a person with one kind only is not asked
    private void OfferLoss(PlayerColor player, LogText why)
    {
        Resource[] goods = [Resource.Food, Resource.Wood, Resource.Ore, Resource.Gold, Resource.Ideas];
        ResourceChange[] losses = [.. goods.Where(r => Amount(player, r) > 0).Select(r => new ResourceChange(r, -1))];
        if (losses is [_] && !IsBot(player))
        {
            Receive(new Gift(player, why, [.. losses]), 0);
        }
        else if (losses.Length > 0)
        {
            Offer(player, why, losses);
        }
    }

    public bool TakeGift(int option)
    {
        if (Turn.Gifts is not [var gift, ..] || option < 0 || option >= gift.Options.Count)
        {
            return false;
        }

        Keep(() =>
        {
            Turn.Gifts.RemoveAt(0);
            Receive(gift, option);
            TrimGifts();
        });
        return true;
    }

    private void Receive(Gift gift, int option)
    {
        var stock = StockOf(gift.Player);
        var (resource, by) = gift.Options[option];
        if (by < 0)
        {
            var lost = Math.Min(-by, Amount(gift.Player, resource));
            Pay(gift.Player, resource, lost);
        }
        else
        {
            Gain(gift.Player, resource, by);
        }

        Write(gift.Player, null, gift.Says, Changes(gift.Player, stock), extra: true);
    }

    // the turn waits for a person's choice; what a bot or an IBO left unchosen comes the first way
    private void SettleGifts()
    {
        while (Turn.Gifts is [var gift, ..])
        {
            Turn.Gifts.RemoveAt(0);
            Receive(gift, 0);
            TrimGifts();
        }
    }

    // several losses may be offered before any is taken: what has gone since is offered no more, and a person with one
    // kind left is not asked
    private void TrimGifts()
    {
        while (Turn.Gifts is [var gift, ..])
        {
            List<ResourceChange> left = [.. gift.Options.Where(o => o.By > 0 || Amount(gift.Player, o.Resource) > 0)];
            if (left.Count == gift.Options.Count)
            {
                return;
            }

            if (left.Count > 1 || (left.Count == 1 && IsBot(gift.Player)))
            {
                Turn.Gifts[0] = gift with { Options = left };
                return;
            }

            Turn.Gifts.RemoveAt(0);
            if (left.Count == 1)
            {
                Receive(gift with { Options = left }, 0);
            }
        }
    }
}
