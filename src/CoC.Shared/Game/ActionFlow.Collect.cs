namespace CoC.Game;

// collecting: which field gives what, on the map or on the supply bar
public sealed partial class ActionFlow
{
    public Dictionary<HexCoord, Resource> Picks { get; } = [];

    // the player wants the ore, although one of them could be had as gold
    private bool _keepOre;

    // the field whose ore is the gold of metallurgy
    private HexCoord? _smelted;

    // what the field gives, one thing after another, and then nothing again; what cannot be taken is passed over. An
    // ore taken as gold is ore first
    private void Pick(HexCoord city, HexCoord field, IReadOnlyList<Resource> yields)
    {
        if (SmeltField == field)
        {
            _keepOre = true;
            if (!Smelt)
            {
                return;
            }

            // there is nowhere to keep the ore: on to what comes after it
            _keepOre = false;
        }

        var had = Picks.TryGetValue(field, out var previous);
        // a field that gives something else now gives it once
        Again.RemoveAll(again => again.Field == field);
        var at = had ? yields.ToList().IndexOf(previous) : -1;
        (TurnRefusal Why, Resource Resource)? refused = null;
        for (var next = at + 1; next < yields.Count; next++)
        {
            Picks[field] = yields[next];
            var refusal = CheckPicks(city);
            if (refusal == TurnRefusal.None)
            {
                Settle(field);
                return;
            }

            refused ??= (refusal, yields[next]);
        }

        Picks.Remove(field);
        Settle();
        if (!had && refused is var (why, resource))
        {
            var limit = Game.Limit(Game.CurrentPlayer, resource);
            Refuse(() => why == TurnRefusal.OverLimit
                ? Tr($"Nie zmieści się: {Labels.Of(resource)} (limit {limit})",
                    $"Will not fit: {Labels.Of(resource)} (limit {limit})")
                : Labels.Of(why));
        }
    }

    // the picks as they stand, with what metallurgy makes of the ores among them
    private TurnRefusal CheckPicks(HexCoord city)
    {
        var picks = Harvests();
        return Game.CheckCollect(city, picks, Extra is not null, How, Game.Smelts(picks, _keepOre), CardInPlay);
    }

    // once metallurgy is out of the question the ore asked for is forgotten; the gold stays on its field while that one
    // still gives ore, and else goes to the one just picked
    private void Settle(HexCoord? picked = null)
    {
        var harvests = Harvests();
        if (!Game.CanSmelt(harvests))
        {
            (_keepOre, _smelted) = (false, null);
            return;
        }

        bool Ore(HexCoord? field) => field is { } at && harvests.Contains(new Harvest(at, Resource.Ore));
        _smelted = Ore(_smelted) ? _smelted
            : Ore(picked) ? picked
            : harvests.Last(harvest => harvest.Resource == Resource.Ore).Field;
    }

    public List<Harvest> Harvests() => [.. Picks.Select(p => new Harvest(p.Key, p.Value)), .. Again];

    // ----- the same collecting, put together on the supply bar -----

    /// <summary>Whether a collecting is being put together.</summary>
    public bool Collecting => Action == TurnAction.ActivateCity && Task == CityTask.Collect;

    /// <summary>What comes on its own with the collecting as it stands.</summary>
    public IReadOnlyList<Bonus> CollectBonuses()
    {
        if (!Collecting || City is not { } city)
        {
            return [];
        }

        var picks = Harvests();
        return Game.Fitted(Game.CollectBonuses(city, picks), Game.Taken(picks, Smelt));
    }

    /// <summary>How many of the resource are taken so far, as they will reach the supply.</summary>
    public int Taking(Resource resource) => Game.Taken(Harvests(), Smelt).GetValueOrDefault(resource);

    /// <summary>
    /// Takes one more of the resource: from a field that gives nothing yet, or by having fields that do give something
    /// else. Nothing can be taken before a city is pointed out.
    /// </summary>
    public bool Take(Resource resource)
    {
        if (!Collecting || City is not { } city)
        {
            return false;
        }

        _problem = null;
        var had = Picks.Keys.ToHashSet();
        var taken = Shift(city, resource, []) || TakeAgain(city, resource);
        if (taken)
        {
            Settle(Picks.Keys.Where(field => !had.Contains(field)).Select(field => (HexCoord?)field).FirstOrDefault());
        }

        return taken;
    }

    // the seasonal harvest takes from a field over and over
    private bool TakeAgain(HexCoord city, Resource resource)
    {
        if (CardInPlay?.Effect != CardEffect.SeasonalHarvest)
        {
            return false;
        }

        foreach (var field in Picks.Where(p => p.Value == resource && Game[p.Key].IsLand).Select(p => p.Key).ToList())
        {
            Again.Add(new Harvest(field, resource));
            if (CheckPicks(city) == TurnRefusal.None)
            {
                return true;
            }

            Again.RemoveAt(Again.Count - 1);
        }

        return false;
    }

    // a field for the resource: a free one, or a taken one whose resource then finds another field the same way
    private bool Shift(HexCoord city, Resource resource, HashSet<HexCoord> seen)
    {
        var fields = Game.Sources(city)
            .Where(field => Game.Yields(city, field).Contains(resource))
            .OrderBy(Picks.ContainsKey)
            // food that brings more of it with it comes first
            .ThenBy(field => !(resource == Resource.Food && Game.IsPaddy(city, field)))
            .ThenBy(field => !Game[field].IsLand)
            .ThenBy(field => GameState.Steps(city, field))
            .ThenBy(field => Game.Yields(city, field).Count)
            .ToList();
        foreach (var field in fields)
        {
            if (!seen.Add(field))
            {
                continue;
            }

            if (!Picks.TryGetValue(field, out var had))
            {
                Picks[field] = resource;
                if (CheckPicks(city) == TurnRefusal.None)
                {
                    return true;
                }

                Picks.Remove(field);
            }
            else if (had != resource && Again.All(again => again.Field != field))
            {
                Picks[field] = resource;
                if (Shift(city, had, seen))
                {
                    return true;
                }

                Picks[field] = had;
            }
        }

        return false;
    }

    /// <summary>Whether one more of the resource can be had: by the city pointed out, or by any while none is.</summary>
    public bool CanTake(Resource resource)
    {
        if (!Collecting)
        {
            return false;
        }

        if (City is null)
        {
            return Game.Cities(Game.CurrentPlayer).Any(city => Game.Sources(city).Any(field =>
                Game.Yields(city, field).Contains(resource)
                && Game.CheckCollect(city, [new Harvest(field, resource)], Extra is not null) == TurnRefusal.None));
        }

        // tried out, and everything put back as it was
        var (picks, again, keep, gold, problem) = (Picks.ToList(), Again.ToList(), _keepOre, _smelted, _problem);
        var can = Take(resource);
        Picks.Clear();
        foreach (var (field, taken) in picks)
        {
            Picks.Add(field, taken);
        }

        Again.Clear();
        Again.AddRange(again);
        (_keepOre, _smelted, _problem) = (keep, gold, problem);
        return can;
    }

    /// <summary>Puts one of the resource back.</summary>
    public void Give(Resource resource)
    {
        _problem = null;
        var gold = SmeltField;
        // the gold of metallurgy goes back with its ore, and the other ores stay as they are
        var smelted = resource == Resource.Gold && gold is not null
                      && Harvests().All(harvest => harvest.Resource != Resource.Gold);
        var from = smelted ? Resource.Ore : resource;
        var repeated = Again.FindLastIndex(again => again.Resource == from);
        if (repeated >= 0)
        {
            Again.RemoveAt(repeated);
        }
        else
        {
            // of the ores the one taken as gold goes only when it is the gold that is given back
            var fields = Picks.Where(pick => pick.Value == from).Select(pick => pick.Key).Reverse()
                .OrderBy(field => from == Resource.Ore && (field == gold) != smelted)
                .ToList();
            if (fields.Count == 0)
            {
                return;
            }

            Picks.Remove(fields[0]);
        }

        _keepOre |= smelted;
        Settle();
    }

    /// <summary>What a seasonal harvest takes from a field once more.</summary>
    public List<Harvest> Again { get; } = [];

    public void Repeat(HexCoord field)
    {
        if (City is not { } city || !Picks.TryGetValue(field, out var resource))
        {
            return;
        }

        Again.Add(new Harvest(field, resource));
        if (CheckPicks(city) is var refusal && refusal != TurnRefusal.None)
        {
            Again.RemoveAt(Again.Count - 1);
            Refuse(refusal);
        }

        Settle(field);
    }

    public bool Collect() =>
        City is { } city
        && Done(Game.Collect(city, Harvests(), Extra is not null, Smelt, How, CardInPlay));

    /// <summary>
    /// Whether metallurgy turns one of the ores collected into gold: it does by itself, unless the ore is wanted and
    /// there is room for it.
    /// </summary>
    public bool Smelt
    {
        get => Game.Smelts(Harvests(), _keepOre);
        set => _keepOre = !value;
    }

    /// <summary>The field whose ore is taken as gold; null where none is.</summary>
    public HexCoord? SmeltField => Smelt ? _smelted : null;
}
