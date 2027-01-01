namespace CoC.Game;

// the regions, the tiles of four fields a map is made of, as far as abilities count them
public sealed partial class GameState
{
    // the division last made; it holds for as long as the map has those fields and no others
    private IReadOnlyDictionary<HexCoord, int>? _division;

    /// <summary>Whether the map as it stands has been divided into tiles.</summary>
    public bool IsDivided => _division is { Count: > 0 } regions && Covers(regions);

    /// <summary>
    /// The region each field of the map belongs to. A map still to be divided is divided on the first asking, so
    /// while it is drawn it is not to be asked before <see cref="Divide"/>: every stroke would cut it anew.
    /// </summary>
    public IReadOnlyDictionary<HexCoord, int> FieldRegions =>
        _division is { } regions && Covers(regions) ? regions : _division = Tiling.Divide(_hexes);

    public bool CanDivide => Phase == GamePhase.MapSetup && !IsDivided && _hexes.Any(h => h.IsField);

    /// <summary>Divides the drawn map into tiles of four fields.</summary>
    public bool Divide()
    {
        if (!CanDivide)
        {
            return false;
        }

        _division = Tiling.Divide(_hexes);
        Notify();
        return true;
    }

    private bool Covers(IReadOnlyDictionary<HexCoord, int> regions)
    {
        var fields = 0;
        foreach (var hex in _hexes)
        {
            if (!hex.IsField)
            {
                continue;
            }

            if (!regions.ContainsKey(hex.Coord))
            {
                return false;
            }

            fields++;
        }

        return fields == regions.Count;
    }

    public int RegionOf(HexCoord field) => FieldRegions.GetValueOrDefault(field);

    /// <summary>The regions the player has a city on.</summary>
    private HashSet<int> CityRegions(PlayerColor color)
    {
        var regions = FieldRegions;
        return [.. Cities(color).Select(city => regions.GetValueOrDefault(city))];
    }

    /// <summary>The same without the region the player started on.</summary>
    private int CityRegionsAway(PlayerColor color)
    {
        var regions = CityRegions(color);
        if (Turn.Homes.TryGetValue(color, out var home))
        {
            regions.Remove(RegionOf(home));
        }

        return regions.Count;
    }

    /// <summary>Whether the player has no city on the region of the field.</summary>
    private bool IsAbroad(PlayerColor color, HexCoord field) => !CityRegions(color).Contains(RegionOf(field));
}
