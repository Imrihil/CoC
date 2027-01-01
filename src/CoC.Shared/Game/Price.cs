namespace CoC.Game;

/// <summary>
/// What something costs: a slot for every unit to be paid, each saying what may go into it, the thing asked for first
/// and then what may stand in for it. Gold stands in for any resource, never for a token.
/// </summary>
public sealed class Price
{
    private readonly List<Resource[]> _slots;

    // one unit of this can fill two slots
    private readonly Resource? _twofold;

    // so many slots stay empty, whichever the payer chooses
    private readonly int _waived;

    private readonly Discount? _once;

    // what a suggested payment takes before anything else
    private readonly Resource? _first;

    // one of the tokens, given once, pays for up to two units of what is named
    private sealed record Discount(Resource[] Tokens, Resource[] For);

    private Price(IEnumerable<Resource[]> slots, Resource? twofold = null, int waived = 0, Discount? once = null,
        Resource? first = null) =>
        (_slots, _twofold, _waived, _once, _first) = ([.. slots], twofold, waived, once, first);

    public static Price Free { get; } = new([]);

    /// <summary>How many units are to be paid.</summary>
    public int Total => _slots.Count - _waived;

    /// <summary>What is asked for, kind by kind, in the order of the supplies.</summary>
    public IReadOnlyList<(Resource Resource, int Count)> Asked =>
        [.. _slots.GroupBy(s => s[0]).OrderBy(g => g.Key).Select(g => (g.Key, g.Count()))];

    /// <summary>How many of the units asked for are not to be paid, whichever the payer chooses.</summary>
    public int Waived => _waived;

    /// <summary>Everything that can go into some slot, in the order of the supplies.</summary>
    public IReadOnlyList<Resource> Accepted =>
        [.. _slots.SelectMany(s => s).Concat(_once?.Tokens ?? []).Distinct().Order()];

    public static Price Of(int count, Resource asked, params Resource[] standIns) =>
        new(Enumerable.Range(0, count).Select(_ => (Resource[])[asked, .. standIns]));

    /// <summary>Resources, each of which gold may stand in for.</summary>
    public static Price Resources(int food = 0, int wood = 0, int ore = 0) =>
        Of(food, Resource.Food, Resource.Gold)
        + Of(wood, Resource.Wood, Resource.Gold)
        + Of(ore, Resource.Ore, Resource.Gold);

    public static Price operator +(Price a, Price b) =>
        new(a._slots.Concat(b._slots), a._twofold ?? b._twofold, a._waived + b._waived, a._once ?? b._once,
            a._first ?? b._first);

    /// <summary>
    /// The same price, suggested to be paid with this before anything else it accepts. What may be paid stays as it
    /// was.
    /// </summary>
    public Price SpendingFirst(Resource resource) => new(_slots, _twofold, _waived, _once, resource);

    /// <summary>The same price with so many units fewer to pay, the payer choosing which.</summary>
    public Price Less(int count) => new(_slots, _twofold, Math.Min(_waived + count, _slots.Count), _once, _first);

    /// <summary>How many units of the price ask for this.</summary>
    public int Asking(Resource asked) => _slots.Count(slot => slot[0] == asked);

    /// <summary>The same price with up to so many units of what asks for this paid already.</summary>
    public Price Without(Resource asked, int count)
    {
        List<Resource[]> slots = [];
        foreach (var slot in _slots)
        {
            if (count > 0 && slot[0] == asked)
            {
                count--;
            }
            else
            {
                slots.Add(slot);
            }
        }

        return new(slots, _twofold, Math.Min(_waived, slots.Count), _once, _first);
    }

    /// <summary>The same price with one more thing allowed to stand in wherever one of those is asked for.</summary>
    public Price Also(Resource standIn, params Resource[] askedFor) => new(_slots.Select(slot =>
        askedFor.Contains(slot[0]) && !slot.Contains(standIn) ? [.. slot, standIn] : slot), _twofold, _waived, _once,
        _first);

    /// <summary>As <see cref="Also"/>, with one of the stand-in going for up to two units.</summary>
    public Price Twofold(Resource standIn, params Resource[] askedFor) =>
        new(Also(standIn, askedFor)._slots, standIn, _waived, _once, _first);

    /// <summary>
    /// The same price with one token, given once, allowed to pay for up to two units of what is named.
    /// </summary>
    public Price OnceForTwo(Resource token, params Resource[] askedFor) =>
        new(_slots, _twofold, _waived, new Discount([token], askedFor), _first);

    /// <summary>The same price with mood and culture tokens standing in for one another.</summary>
    public Price WithTokensAlike()
    {
        Resource[] both = [Resource.MoodToken, Resource.CultureToken];
        return new(_slots.Select(slot =>
                slot.Intersect(both).Count() == 1 ? [.. slot, both.Except(slot).Single()] : slot),
            _twofold, _waived, _once is { } once && once.Tokens.Intersect(both).Any() ? once with { Tokens = both } : _once,
            _first);
    }

    /// <summary>The same for two prices that take the same payments in the same order.</summary>
    public string Key => string.Join(';', _slots.Select(slot => string.Join(',', slot))) + _twofold + _waived
                         + (_once is { } once ? $"|{string.Join(',', once.Tokens)}>{string.Join(',', once.For)}" : "")
                         + (_first is { } first ? $"^{first}" : "");

    /// <summary>What the price asks for, marked up as the panels show it: "2 {Food}".</summary>
    public string Signs => Written(asked => $" {{{asked}}}", "");

    /// <summary>The same in words, for a tooltip: "2 × Żywność".</summary>
    public override string ToString() => Written(asked => $" × {Labels.Of(asked)}", Tr("za darmo", "free"));

    private string Written(Func<Resource, string> name, string nothing) =>
        _slots.Count == 0
            ? nothing
            : string.Join(", ", Asked.Select(part => part.Count + name(part.Resource)))
              + (_waived > 0
                 ? Tr($" – o {_waived} mniej, które wybierasz", $" – {_waived} fewer, your choice")
                 : "");

    /// <summary>Whether the payment makes up the whole price, with nothing over.</summary>
    public bool IsPaidBy(IReadOnlyDictionary<Resource, int> payment)
    {
        if (payment.Values.Any(amount => amount < 0))
        {
            return false;
        }

        return Matches(payment)
               || (_once is { } once && once.Tokens.Any(token => payment.GetValueOrDefault(token) > 0
                   && Reduced(once).Any(price => price.Matches(Without(payment, token)))));
    }

    /// <summary>Whether what there is pays the price in more than one way, so that there is something to set.</summary>
    public bool HasChoice(Func<Resource, int> stock)
    {
        var kinds = Accepted.Where(resource => stock(resource) > 0).ToList();
        var payment = new Dictionary<Resource, int>();
        var ways = 0;

        // every amount of every kind in turn, never more units altogether than the price has; two ways are enough
        void Try(int at, int put)
        {
            if (at == kinds.Count)
            {
                ways += IsPaidBy(payment) ? 1 : 0;
                return;
            }

            var most = Math.Min(stock(kinds[at]), Total - put);
            for (var amount = 0; ways < 2 && amount <= most; amount++)
            {
                payment[kinds[at]] = amount;
                Try(at + 1, put + amount);
            }

            payment.Remove(kinds[at]);
        }

        Try(0, 0);
        return ways > 1;
    }

    /// <summary>Whether the payment is one only the token given once makes enough.</summary>
    public bool Discounted(IReadOnlyDictionary<Resource, int> payment) => !Matches(payment) && IsPaidBy(payment);

    private static Dictionary<Resource, int> Without(IReadOnlyDictionary<Resource, int> payment, Resource token) =>
        payment.ToDictionary(p => p.Key, p => p.Key == token ? p.Value - 1 : p.Value);

    // the price with the units the token pays for taken out, in every way they can be
    private IEnumerable<Price> Reduced(Discount once)
    {
        var open = Enumerable.Range(0, _slots.Count).Where(i => once.For.Contains(_slots[i][0])).ToList();
        if (open.Count == 1)
        {
            yield return Dropping(open[0]);
        }

        for (var first = 0; first < open.Count; first++)
        {
            for (var second = first + 1; second < open.Count; second++)
            {
                yield return Dropping(open[first], open[second]);
            }
        }
    }

    private Price Dropping(params int[] dropped)
    {
        var left = _slots.Where((_, i) => !dropped.Contains(i)).ToList();
        return new(left, _twofold, Math.Min(_waived, left.Count), first: _first);
    }

    private bool Matches(IReadOnlyDictionary<Resource, int> payment)
    {
        // what counts double fills whatever the others leave, one or two slots each
        var doubled = _twofold is { } twofold ? payment.GetValueOrDefault(twofold) : 0;
        var left = Total - (payment.Values.Sum() - doubled);
        if (left < doubled || left > 2 * doubled)
        {
            return false;
        }

        var units = payment.SelectMany(p => Enumerable.Repeat(p.Key, p.Key == _twofold ? left : p.Value)).ToList();
        var taken = Enumerable.Repeat(-1, _slots.Count).ToArray();

        bool Place(int unit, bool[] seen)
        {
            for (var slot = 0; slot < _slots.Count; slot++)
            {
                if (seen[slot] || !_slots[slot].Contains(units[unit]))
                {
                    continue;
                }

                seen[slot] = true;
                if (taken[slot] < 0 || Place(taken[slot], seen))
                {
                    taken[slot] = unit;
                    return true;
                }
            }

            return false;
        }

        return Enumerable.Range(0, units.Count).All(unit => Place(unit, new bool[_slots.Count]));
    }

    /// <summary>
    /// The obvious way to pay out of what there is: what is to be spent first, then what is asked for as long as it
    /// lasts, then the stand-ins in their order. Null when it cannot be paid.
    /// </summary>
    public Dictionary<Resource, int>? Suggest(Func<Resource, int> stock)
    {
        if (Pick(stock) is { } plain)
        {
            return plain;
        }

        // the token given once comes in only where there is not enough without it
        foreach (var token in _once?.Tokens.Where(token => stock(token) > 0) ?? [])
        {
            foreach (var price in Reduced(_once!))
            {
                if (price.Pick(resource => resource == token ? stock(resource) - 1 : stock(resource)) is { } rest)
                {
                    rest[token] = rest.GetValueOrDefault(token) + 1;
                    return rest;
                }
            }
        }

        return null;
    }

    // what goes first may leave another part of the price with nothing: then it is paid in the plain order
    private Dictionary<Resource, int>? Pick(Func<Resource, int> stock) =>
        _first is null ? Pick(stock, null) : Pick(stock, _first) ?? Pick(stock, null);

    private Dictionary<Resource, int>? Pick(Func<Resource, int> stock, Resource? ahead)
    {
        var payment = new Dictionary<Resource, int>();
        var taken = new List<Resource>();
        bool Take(Resource resource)
        {
            if (payment.GetValueOrDefault(resource) >= stock(resource))
            {
                return false;
            }

            payment[resource] = payment.GetValueOrDefault(resource) + 1;
            taken.Add(resource);
            return true;
        }

        List<Resource[]> open = _slots;
        if (ahead is { } first)
        {
            // where it is asked for outright, then wherever it may stand in
            open = [.. open.Where(slot => !(slot[0] == first && Take(first)))];
            open = [.. open.Where(slot => !(slot.Contains(first) && Take(first)))];
        }

        open = [.. open.Where(slot => !Take(slot[0]))];
        // what may be left out goes first where there is the least else to pay with
        var spared = Math.Min(_waived, open.Count);
        if (spared > 0)
        {
            open = [.. open.OrderBy(slot => slot.Length).Skip(spared)];
        }

        for (var i = 0; i < open.Count; i++)
        {
            var standIn = open[i].Skip(1).Cast<Resource?>().FirstOrDefault(r => Take(r!.Value));
            if (standIn is null)
            {
                return null;
            }

            // what counts double covers the next open slot too
            if (standIn == _twofold && i + 1 < open.Count && open[i + 1].Contains(standIn.Value))
            {
                i++;
            }
        }

        // the rest of the discount comes off what was to be paid, the last asked for first
        foreach (var resource in Enumerable.Reverse(taken).Take(_waived - spared).ToList())
        {
            if (--payment[resource] == 0)
            {
                payment.Remove(resource);
            }
        }

        return payment;
    }
}
