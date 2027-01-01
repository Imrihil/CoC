namespace CoC.Game;

// what a player has: resources, tokens and advances
public sealed partial class GameState
{
    internal IReadOnlyDictionary<(PlayerColor Color, Resource Resource), int> Stock => _stock;

    public int Amount(PlayerColor color, Resource resource) =>
        _stock.TryGetValue((color, resource), out var amount) ? amount : resource == Resource.Food ? StartingFood : 0;

    /// <summary>The most the player can keep of it; null when there is no limit.</summary>
    public int? Limit(PlayerColor color, Resource resource) =>
        !LimitedPieces || resource.IsToken() ? null
        : resource == Resource.Captive ? CaptiveLimit
        : resource == Resource.Food && !Uses(color, Advance.Storage) ? FoodWithoutStorage
        : resource == Resource.Ideas && HasAdvance(color, Advance.Dogma) && !Has(color, CivPower.Ziggurats)
            ? IdeasWithDogma
        : ResourceLimit;

    /// <summary>The advance that alone keeps the player from taking one more of it, if that is so.</summary>
    public Advance? OnlyAdvanceMissing(PlayerColor color, Resource resource) =>
        Limit(color, resource) == FoodWithoutStorage
        && Amount(color, resource) is >= FoodWithoutStorage and < ResourceLimit
            ? Advance.Storage
            : null;

    /// <summary>Whether a player's amount can go up (or, for a negative number, down) by that much.</summary>
    public bool CanChangeAmount(PlayerColor color, Resource resource, int by)
    {
        if (Phase != GamePhase.Play || color == PlayerColor.Barbarians || !Plays(color) || by == 0)
        {
            return false;
        }

        var amount = (long)Amount(color, resource) + by;

        // taking away is fine even from more than the limit, as an edited save may hold
        return amount >= 0 && (by < 0 || amount <= (Limit(color, resource) ?? int.MaxValue));
    }

    public bool ChangeAmount(PlayerColor color, Resource resource, int by)
    {
        if (!CanChangeAmount(color, resource, by))
        {
            return false;
        }

        _stock[(color, resource)] = Amount(color, resource) + by;
        Notify();
        return true;
    }

    // for a save, which like the pieces is not held to the limit
    internal bool TryRestoreAmount(PlayerColor color, Resource resource, int amount) =>
        Phase == GamePhase.Play && color != PlayerColor.Barbarians && amount >= 0
        && _stock.TryAdd((color, resource), amount);

    internal IReadOnlyCollection<(PlayerColor Color, Advance Advance)> Owned => _advances;

    public bool HasAdvance(PlayerColor color, Advance advance) => _advances.Contains((color, advance));

    public int AdvanceCount(PlayerColor color, AdvanceGroup group) =>
        group.All().Count(advance => HasAdvance(color, advance));

    /// <summary>Why the player's advance cannot be marked, or unmarked when they have it.</summary>
    public AdvanceRefusal CheckToggleAdvance(PlayerColor color, Advance advance)
    {
        if (Phase != GamePhase.Play || color == PlayerColor.Barbarians || !Plays(color))
        {
            return AdvanceRefusal.NotHere;
        }

        var group = advance.Group();
        var governments = Enum.GetValues<AdvanceGroup>().Where(g => g.IsGovernment());

        // nothing is taken away from under what stands on it
        if (HasAdvance(color, advance))
        {
            if (advance == group.Top() && AdvanceCount(color, group) > 1)
            {
                return AdvanceRefusal.GroupInUse;
            }

            return governments.Any(g => g.Requirement() == advance && HasAdvance(color, g.Top()))
                ? AdvanceRefusal.GovernmentInUse
                : AdvanceRefusal.None;
        }

        // another form of government than the present one is allowed: it takes the place of the old, and takes it
        // over from any of its advances when the old one is held whole
        if (advance != group.Top() && !TradesWholeGovernment(color, advance))
        {
            return HasAdvance(color, group.Top()) ? AdvanceRefusal.None : AdvanceRefusal.NeedsTopAdvance;
        }

        return group.Requirement() is { } needed && !HasAdvance(color, needed)
            ? AdvanceRefusal.NeedsRequirement
            : AdvanceRefusal.None;
    }

    public bool ToggleAdvance(PlayerColor color, Advance advance)
    {
        if (CheckToggleAdvance(color, advance) != AdvanceRefusal.None)
        {
            return false;
        }

        if (_advances.Remove((color, advance)))
        {
            MoveToken(color, advance, -1);
        }
        else
        {
            var whole = TradesWholeGovernment(color, advance);
            foreach (var old in GivenUpFor(color, advance))
            {
                _advances.Remove((color, old));
            }

            foreach (var taken in whole ? advance.Group().All() : [advance])
            {
                _advances.Add((color, taken));
                MoveToken(color, taken, 1);
            }
        }

        Notify();
        return true;
    }

    // What comes with an advance comes and goes with its mark. A token spent already cannot be taken back.
    private void MoveToken(PlayerColor color, Advance advance, int by)
    {
        if (advance.Token() is { } token && Amount(color, token) + by >= 0)
        {
            _stock[(color, token)] = Amount(color, token) + by;
        }
    }

    /// <summary>
    /// What the player would lose by marking the advance: there is one form of government at a time, so taking up
    /// another drops everything of the old one. Nothing for any other advance.
    /// </summary>
    public IReadOnlyList<Advance> GivenUpFor(PlayerColor color, Advance advance)
    {
        var group = advance.Group();
        if (!group.IsGovernment() || HasAdvance(color, advance))
        {
            return [];
        }

        return Enum.GetValues<Advance>()
            .Where(other => other.Group().IsGovernment() && other.Group() != group && HasAdvance(color, other))
            .ToList();
    }

    /// <summary>
    /// Whether marking the advance moves a government over whole: the player has all of another form's advances, and
    /// gets all of this one's for them.
    /// </summary>
    public bool TradesWholeGovernment(PlayerColor color, Advance advance) =>
        GivenUpFor(color, advance).Count == Advances.PerGroup;

    // for a save: what it lists replaces what one starts with; the rules above are not asked
    internal bool TryRestoreAdvances(IEnumerable<(PlayerColor Color, Advance Advance)> advances)
    {
        _advances.Clear();
        return advances.All(owned => Phase == GamePhase.Play && owned.Color != PlayerColor.Barbarians
                                     && Enum.IsDefined(owned.Advance) && _advances.Add(owned));
    }

    // for a save too: everybody who plays gets what a game starts with, in a scenario also the
    // advances their civilization board points to
    internal void GiveStartingAdvances()
    {
        _advances.Clear();
        foreach (var color in _players)
        {
            _advances.UnionWith(Advances.Starting.Select(advance => (color, advance)));
            if (ScenarioStartOf(color) is { } start)
            {
                _advances.UnionWith(start.Advances.Select(advance => (color, advance)));
            }
        }
    }
}
