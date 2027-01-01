namespace CoC.Game;

/// <summary>The gold of the Aztecs: a piece for every city founded, and more for the mountains around it.</summary>
public sealed partial class GameState
{
    /// <summary>What may be changed into a piece of gold.</summary>
    private static readonly Resource[] Meltable =
    [
        Resource.Food, Resource.Wood, Resource.Ore, Resource.Ideas, Resource.MoodToken, Resource.CultureToken,
    ];

    private void FoundInGold(PlayerColor player, HexCoord city)
    {
        if (!Has(player, CivPower.AztecGold))
        {
            return;
        }

        Gain(player, Resource.Gold);
        Turn.GoldSwaps += city.Neighbours()
            .Count(next => Contains(next) && this[next] is { IsHidden: false, IsBarren: false, Terrain: Terrain.Mountains });
    }

    /// <summary>How many things the current player may still change into gold.</summary>
    public int GoldSwaps => Turn.GoldSwaps;

    /// <summary>What the current player has that can be changed into gold now.</summary>
    public IReadOnlyList<Resource> GoldSources() =>
        Turn.GoldSwaps == 0 || Amount(Turn.Current, Resource.Gold) >= (Limit(Turn.Current, Resource.Gold) ?? int.MaxValue)
            ? []
            : [.. Meltable.Where(resource => Amount(Turn.Current, resource) > 0)];

    public bool SwapForGold(Resource resource)
    {
        if (!GoldSources().Contains(resource))
        {
            return false;
        }

        var player = Turn.Current;
        Keep(() =>
        {
            var stock = StockOf(player);
            Pay(player, resource);
            Gain(player, Resource.Gold);
            Turn.GoldSwaps--;
            Write(player, null, new(LogCode.AztecGold), Changes(player, stock), extra: true);
        });
        return true;
    }

    /// <summary>No more is changed.</summary>
    public void EndGoldSwaps()
    {
        if (Turn.GoldSwaps > 0)
        {
            Keep(() => Turn.GoldSwaps = 0);
        }
    }
}
