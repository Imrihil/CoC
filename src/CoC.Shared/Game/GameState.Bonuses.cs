namespace CoC.Game;

/// <summary>Something an action brings on its own, besides what is asked of it: a resource, or a card drawn.</summary>
/// <param name="From">What gives it, by name.</param>
/// <param name="Lost">How much of it there is no room for.</param>
/// <param name="When">What still has to happen for it to come, when something.</param>
/// <param name="Once">The mark of the turn it uses up, for what is given once a turn.</param>
public sealed record Bonus(
    string From, int Amount = 1, Resource? Resource = null, CardKind? Card = null, int Lost = 0, string? When = null,
    TurnPerk? Once = null);

// what the actions bring on their own: said before they are confirmed, and given when they are
public sealed partial class GameState
{
    private const int AcademyIdeas = 2;

    /// <summary>What comes on top of what a city takes from the fields.</summary>
    public IReadOnlyList<Bonus> CollectBonuses(HexCoord city, IReadOnlyList<Harvest> picks)
    {
        var player = Turn.Current;
        List<Bonus> bonuses = [];
        var rice = RiceBonus(city, picks);
        if (rice > 0)
        {
            bonuses.Add(new Bonus(PowerName(player, CivPower.RicePaddies), rice, Resource.Food));
        }

        var food = picks.Count(p => p.Resource == Resource.Food) + rice;
        // canals: one food alone brings another
        if (food == 1 && Has(player, CivPower.Canals))
        {
            bonuses.Add(new Bonus(PowerName(player, CivPower.Canals), Resource: Resource.Food));
        }

        if (food >= 3 && Has(player, CivPower.Pottery) && !Turn.Used.Contains(TurnPerk.Pottery))
        {
            bonuses.Add(new Bonus(PowerName(player, CivPower.Pottery), Resource: Resource.CultureToken,
                Once: TurnPerk.Pottery));
        }

        if (Uses(player, Advance.PublicEducation) && !Turn.Used.Contains(TurnPerk.PublicEducation)
            && this[city].CityElements.ContainsKey(CityElement.Academy))
        {
            bonuses.Add(new Bonus(Labels.Of(Advance.PublicEducation), Resource: Resource.Ideas,
                Once: TurnPerk.PublicEducation));
        }

        return bonuses;
    }

    /// <summary>What comes with raising the building, besides the token a temple is asked for.</summary>
    public IReadOnlyList<Bonus> BuildBonuses(HexCoord city, CityElement element) =>
    [
        .. Honoured(city),
        .. element switch
        {
            CityElement.Academy => [new Bonus(Labels.Of(element), AcademyIdeas, Resource.Ideas)],
            CityElement.Observatory => [new Bonus(Labels.Of(element), Card: CardKind.Action)],
            _ => (Bonus[])[],
        },
    ];

    /// <summary>What comes with raising the wonder.</summary>
    public IReadOnlyList<Bonus> WonderBonuses(HexCoord city, Wonder wonder) =>
        wonder == Wonder.Statue
            ? [.. Honoured(city), new Bonus(Labels.Of(wonder), Card: CardKind.Objective)]
            : Honoured(city);

    // what Imhotep makes of anything raised where he is
    private IReadOnlyList<Bonus> Honoured(HexCoord city) =>
        IsWith(city, Turn.Current, Leader.Imhotep)
            ? [new Bonus(LeaderName(Turn.Current, Leader.Imhotep), Resource: Resource.Ideas)]
            : [];

    /// <summary>What recruiting in the city brings besides the units and what is chosen with them.</summary>
    public IReadOnlyList<Bonus> RecruitBonuses(HexCoord city, RecruitOrder order)
    {
        var player = Turn.Current;
        var units = order.Units.Where(u => u.Value > 0).Select(u => u.Key).ToList();
        var leading = units.Contains(UnitType.Leader);
        List<Bonus> bonuses = [];
        // the leader whose place a new one takes is mourned first
        if (leading && FindLeader(player) is not null && Has(player, CivPower.Embalming))
        {
            bonuses.Add(new Bonus(PowerName(player, CivPower.Embalming), Resource: Resource.CultureToken));
        }

        var drafted = (order.InfantryForMood && units.Contains(UnitType.Infantry))
                      || (order.ShipForMood && units.Contains(UnitType.Ship));
        bonuses.AddRange(Reaped(city, drafted, leading ? LeaderArriving(player) : LeaderIn(city, player)));
        return bonuses;
    }

    private Leader? LeaderIn(HexCoord city, PlayerColor player) =>
        this[city].Units.ContainsKey((player, UnitType.Leader)) ? LeaderOnMap(player) : null;

    // who a new figure is before a leader is drawn or picked for it: nobody, unless a card was waiting for one
    private Leader? LeaderArriving(PlayerColor player) =>
        FindLeader(player) is null && LeadersDrawn(player) is [.., var waiting]
                                   && StateOf(player, waiting) == LeaderState.Chosen
            ? LeadersOf(player)[waiting].Leader
            : null;

    // what recruiting in this city brings, with that leader there
    private List<Bonus> Reaped(HexCoord city, bool drafted, Leader? leader)
    {
        var player = Turn.Current;
        List<Bonus> bonuses = [];
        if (drafted && leader == Leader.Leonidas)
        {
            bonuses.Add(new Bonus(LeaderName(player, Leader.Leonidas), Resource: Resource.CultureToken));
        }

        if (Has(player, CivPower.Training) && this[city].CityElements.ContainsKey(CityElement.Academy))
        {
            bonuses.Add(new Bonus(PowerName(player, CivPower.Training), Resource: Resource.Ideas));
        }

        if (leader == Leader.Imhotep)
        {
            bonuses.Add(new Bonus(LeaderName(player, Leader.Imhotep), Resource: Resource.Ideas));
        }

        return bonuses;
    }

    /// <summary>What comes with the advance when it is taken, and with the card it is taken by.</summary>
    public IReadOnlyList<Bonus> AdvanceBonuses(Advance advance, Card? card = null)
    {
        var player = Turn.Current;
        List<Bonus> bonuses = [];
        if (advance.Token() is { } token)
        {
            bonuses.Add(new Bonus(Tr("Rozwinięcie", "Advance"), Resource: token));
        }

        if (IdeasWith(player, advance) is > 0 and var ideas)
        {
            bonuses.Add(new Bonus(Labels.Of(Advance.Philosophy), ideas, Resource.Ideas));
        }

        if (advance == Advance.Writing)
        {
            bonuses.Add(new Bonus(Labels.Of(advance), Card: CardKind.Action));
            bonuses.Add(new Bonus(Labels.Of(advance), Card: CardKind.Objective));
        }
        else if (advance is Advance.Engineering or Advance.Monuments)
        {
            bonuses.Add(new Bonus(Labels.Of(advance), Card: CardKind.Wonder));
        }

        if (card is not null)
        {
            bonuses.AddRange(card.Effect switch
            {
                CardEffect.IdeaSynergy => [new Bonus(card.Name, SynergyIdeas, Resource.Ideas)],
                CardEffect.GreatPhilosopher => [new Bonus(card.Name, 2, Resource.Ideas)],
                CardEffect.GreatScientist =>
                    [new Bonus(card.Name, Resource: Resource.Ideas), new Bonus(card.Name, Card: CardKind.Action)],
                CardEffect.GreatPolitician => [new Bonus(card.Name, 2, Card: CardKind.Action)],
                _ => (Bonus[])[],
            });
        }

        return bonuses;
    }

    /// <summary>What a new city brings at once.</summary>
    public IReadOnlyList<Bonus> FoundBonuses() =>
        Has(Turn.Current, CivPower.AztecGold)
            ? [new Bonus(PowerName(Turn.Current, CivPower.AztecGold), Resource: Resource.Gold)]
            : [];

    /// <summary>What a successful attempt of cultural influence brings to the one who made it.</summary>
    public IReadOnlyList<Bonus> InfluenceBonuses(HexCoord from)
    {
        var player = Turn.Current;
        List<Bonus> bonuses = [];
        if (Uses(player, Advance.Conversion))
        {
            bonuses.Add(new Bonus(Labels.Of(Advance.Conversion), Resource: Resource.CultureToken));
        }

        if (IsWith(from, player, Leader.Darius))
        {
            bonuses.Add(new Bonus(LeaderName(player, Leader.Darius), Resource: Resource.MoodToken));
        }

        if (Has(player, CivPower.Codex) && (Cards is null || FewActionCards(player)))
        {
            bonuses.Add(new Bonus(PowerName(player, CivPower.Codex), Card: CardKind.Action));
        }

        return bonuses;
    }

    /// <summary>What a group may bring on its way, each only when what is said with it happens.</summary>
    public IReadOnlyList<Bonus> MoveBonuses(bool sailing, bool leading)
    {
        var player = Turn.Current;
        List<Bonus> bonuses = [];
        if (sailing && Uses(player, Advance.Cartography))
        {
            if (!Turn.Sailed)
            {
                bonuses.Add(new Bonus(Labels.Of(Advance.Cartography), Resource: Resource.Ideas,
                    When: Tr("gdy statki popłyną", "when ships sail")));
            }

            if (!Turn.Navigated && Uses(player, Advance.Navigation))
            {
                bonuses.Add(new Bonus(Labels.Of(Advance.Navigation), Resource: Resource.CultureToken,
                    When: Tr("gdy statki popłyną brzegiem mapy", "when ships sail by the map edge")));
            }
        }

        if (leading && LeaderOnMap(player) == Leader.Akbar)
        {
            bonuses.Add(new Bonus(LeaderName(player, Leader.Akbar), Resource: Resource.Gold,
                When: Tr("gdy wejdzie do własnego miasta", "when entering your own city")));
        }

        return bonuses;
    }

    /// <summary>The bonuses with what there is no room for marked, once the action itself has changed the stock.</summary>
    public IReadOnlyList<Bonus> Fitted(IReadOnlyList<Bonus> bonuses, IReadOnlyDictionary<Resource, int>? change = null)
    {
        var player = Turn.Current;
        var stock = new Dictionary<Resource, int>();
        List<Bonus> fitted = [];
        foreach (var bonus in bonuses)
        {
            if (bonus.Resource is not { } resource)
            {
                fitted.Add(bonus);
                continue;
            }

            var had = stock.TryGetValue(resource, out var held)
                ? held
                : Amount(player, resource) + (change?.GetValueOrDefault(resource) ?? 0);
            stock[resource] = Topped(player, resource, had, bonus.Amount);
            fitted.Add(bonus with { Lost = bonus.Amount - (stock[resource] - had) });
        }

        return fitted;
    }

    private string PowerName(PlayerColor color, CivPower power) =>
        CivilizationOf(color)!.Value.Advances().First(a => a.Power == power).Name;

    private string LeaderName(PlayerColor color, Leader leader) =>
        LeadersOf(color).First(l => l.Leader == leader).Name;
}
