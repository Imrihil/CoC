namespace CoC.Game;

/// <summary>What an activated city does.</summary>
public enum CityTask
{
    Collect,
    Build,
    Recruit,
}

/// <summary>A resource or token collected from a field.</summary>
public sealed record Harvest(HexCoord Field, Resource Resource);

/// <summary>The units to recruit in one go, and which of the cheaper ways of paying that advances open are taken.</summary>
/// <param name="Brought">For a unit the box has no figure left for: the field one of its kind is brought from.</param>
public sealed record RecruitOrder(
    IReadOnlyDictionary<UnitType, int> Units,
    bool SettlerForMood = false,
    bool InfantryForMood = false,
    bool ShipForMood = false,
    bool Card = false,
    IReadOnlyList<(UnitType Type, HexCoord From)>? Brought = null,
    int? Leader = null);

/// <summary>How a city is activated where a civilization gives a say in it.</summary>
/// <param name="Enlarged">With the ballcourts: a mood token makes the city count one size bigger.</param>
/// <param name="StandIn">With polis: the city that counts as activated in its place.</param>
/// <param name="Royal">With a leader that lets the city work for no action, for a fee of its own.</param>
public sealed record Activation(bool Enlarged = false, HexCoord? StandIn = null, bool Royal = false);

// activating a city: whether it may be and how much it manages; collecting, building and recruiting, which it
// is activated for, have a file each
public sealed partial class GameState
{
    /// <summary>With free economy a city can be activated to collect on top of the three actions.</summary>
    public TurnRefusal CheckActivate(HexCoord city, bool freeEconomy = false, bool free = false)
    {
        if ((freeEconomy ? CheckUse(Ability.FreeEconomy) : CheckAct(extra: free)) is var act && act != TurnRefusal.None)
        {
            return act;
        }

        if (!IsOwnCity(city))
        {
            return TurnRefusal.NotYourCity;
        }

        // what let Bleda's city work as a happy one lets it work but once
        if (UseOf(city) is not null && this[city].Mood != Mood.Happy && IsWith(city, Turn.Current, Leader.Bleda))
        {
            return TurnRefusal.CityTired;
        }

        // an angry city works once a turn; one that has only just turned angry still has that once
        return this[city].Mood == Mood.Angry && UseOf(city) is { Angry: true }
            ? TurnRefusal.CityTired
            : TurnRefusal.None;
    }

    /// <summary>How often the city was activated this turn.</summary>
    public int TimesActivated(HexCoord city) => UseOf(city)?.Times ?? 0;

    private CityUse? UseOf(HexCoord city) => Turn.Cities.FirstOrDefault(use => use.City == city);

    /// <summary>How many resources the city collects, or units it recruits, in one activation.</summary>
    public int Capacity(HexCoord city, Activation? how = null)
    {
        var size = this[city].CitySize + (how?.Enlarged == true ? 1 : 0);
        var mood = WorkingMood(city);
        // Attila makes two of a village, unless it is angry
        if (this[city].CitySize == 1 && mood != Mood.Angry && IsWith(city, Turn.Current, Leader.Attila))
        {
            size++;
        }

        return mood switch
        {
            Mood.Angry => 1,
            Mood.Happy => size + 1,
            _ => size,
        };
    }

    private int Cheerfulness(HexCoord city) => RankOf(this[city].Mood);

    // moods from the worst to the best
    private static int RankOf(Mood mood) => mood switch { Mood.Happy => 2, Mood.Angry => 0, _ => 1 };

    /// <summary>
    /// With polis a city about to be activated again can have another one counted instead: one at least as big and
    /// in no worse a mood.
    /// </summary>
    public IReadOnlyList<HexCoord> PolisChoices(HexCoord city) =>
        !Has(Turn.Current, CivPower.Polis) || Turn.Used.Contains(TurnPerk.Polis) || !IsOwnCity(city)
                                                  || TimesActivated(city) != 1
            ? []
            :
            [
                .. Cities(Turn.Current).Where(other => other != city && this[other].CitySize >= this[city].CitySize
                                                                     && Cheerfulness(other) >= Cheerfulness(city)),
            ];

    // whether what is asked of the activation is there to be had
    private TurnRefusal CheckWay(HexCoord city, Activation? how) =>
        how is { Enlarged: true } && !Has(Turn.Current, CivPower.Ballcourts) ? TurnRefusal.NeedsAdvance
        : how is { Enlarged: true } && Spendable(Turn.Current, Resource.MoodToken) < 1 ? TurnRefusal.CannotAfford
        : how?.StandIn is { } other && !PolisChoices(city).Contains(other) ? TurnRefusal.WrongField
        : TurnRefusal.None;

    // after what the city did: a second activation in a turn, and each one after it, spoils its mood by one level
    private void Use(HexCoord city)
    {
        var hex = this[city];
        var use = UseOf(city) ?? new CityUse(city, 0, false);
        Turn.Cities.RemoveAll(u => u.City == city);
        Turn.Cities.Add(use with { Times = use.Times + 1, Angry = use.Angry || hex.Mood == Mood.Angry });
        if (use.Times > 0)
        {
            hex.Mood = hex.Mood == Mood.Happy ? Mood.None : Mood.Angry;
            hex.Version++;
        }
    }

    // a city activated without an action of its own: its lighthouse answers all the same
    private void Activate(HexCoord city)
    {
        Use(city);
        if (HoldsWonder(city, Wonder.Lighthouse))
        {
            Turn.Lighthouse++;
        }
    }

    private void ActInCity(HexCoord city, LogText text, Func<LogText?> change, Ability? with = null,
        Activation? how = null, bool free = false, bool within = false) =>
        Act(new(LogCode.Dots, StoredCityName(city), text), () =>
        {
            var counted = how?.StandIn ?? city;
            // the lighthouse answers for a city that has it when activated, not one that has only just raised it
            var lit = HoldsWonder(counted, Wonder.Lighthouse);
            var follow = change();
            // the ballcourts take their token from what the action has left
            if (how is { Enlarged: true })
            {
                Spend(Turn.Current, Resource.MoodToken);
            }

            Use(counted);
            if (how?.StandIn is not null)
            {
                Mark(TurnPerk.Polis);
            }

            if (lit)
            {
                Turn.Lighthouse++;
            }

            return follow;
        }, with, free, within);
}
