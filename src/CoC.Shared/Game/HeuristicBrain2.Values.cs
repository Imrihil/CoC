namespace CoC.Game;

// Ordinary moves in points: what they add to the score now and later, less what they pay out, counted as the actions it
// takes to get it back. Actions are what there is least of; goods and tokens are worth the part of one that brings them.
public sealed partial class HeuristicBrain2
{
    // the score of one point
    private const double PerPoint = 14;

    // the points one action brings
    private const double PerAction = 0.4;

    // what is collected, ahead of the points it is collected for
    private const double Later = 1.2;

    // what a city brings over a whole game beside its own point, for each unit of how good its place is
    private const double CityLasting = 0.15;

    // one more in the size of a city, for each turn still to come: one more resource at every collecting and one
    // more unit at every recruiting there, to the end of the game
    private const double YieldPerTurn = 0.08;

    // a settlement counts for less while a city that could be built up waits
    private const double Spare = 0.3;

    // what a new city takes from the collecting of the biggest one only tips the scales between places otherwise
    // alike, as measured it wins no games: in points at founding, and in the worth of a place
    private const double Crowded = 0.03;
    private const double CrowdedSpot = 0.2;

    // what is collected towards a building that is missing it
    private const double TowardsBuilding = 0.2;

    // the points of a move that pays nothing, or before what it pays is taken off
    private static double Gained(View view, BotMove move) => move switch
    {
        FoundMove found => Founding(view, found),
        AdvanceMove advance => Advancing(view, advance),
        HappinessMove happy => Cheering(view, happy),
        CollectMove collect => Collecting(view, collect),
        BuildMove build => Building(view, build),
        RecruitMove recruit => Recruiting(view, recruit),
        MarchMove march => Marching(view, march),
        InfluenceMove influence => Influencing(view, influence),
        _ => -0.1,
    };

    // a move that takes none of the three actions spares one for something else
    private static double Spared(View view, BotMove move) => move switch
    {
        HappinessMove { Voting: true } or CollectMove { FreeEconomy: true } or InfluenceMove { Arts: true }
            => PerAction,
        InfluenceMove influence when view.Game.FreeInfluence == influence.From => PerAction,
        AdvanceMove { Study: Study.NewField or Study.Aqueducts or Study.Second } => PerAction,
        AdvanceMove { Card: null } when view.Game.FreeDevelopment => PerAction,
        AdvanceMove { Card: { } card } when view.Game.CardIsExtra(card) => PerAction,
        _ => 0,
    };

    // the share of an action an advance spares in a turn to come, as far as tokens let it be used
    private static double FreeActions(Advance advance) => advance switch
    {
        Advance.FreeEconomy or Advance.Arts => 0.2,
        Advance.AbsolutePower => 0.15,
        Advance.Voting => 0.1,
        Advance.Theatre or Advance.Bartering or Advance.ForcedLabor => 0.05,
        _ => 0,
    };

    private static double Founding(View view, FoundMove move)
    {
        var spot = view.Spot(move.Field);
        // a far better place within a few steps is worth the walk
        if (spot < view.Reach(move.Field, view.OtherSettlers(move.Field)) - 1.5)
        {
            return 0.2;
        }

        var lasting = view.Fade * spot * CityLasting;
        // a city close by is easier held, but takes a field from the biggest one's collecting
        var close = view.Game.Cities(view.Color).Any(city => city.Apart(move.Field) <= 1) && view.Threatened(move.Field);
        var room = (close ? 0.1 : 0) - view.Crowding(move.Field) * Crowded;

        // more cities let each grow further
        var growth = view.HeldBack ? view.Yield * 0.5 : view.CanBuildUp ? -Spare : 0;
        // the second of the two main cities
        var second = view.Game.Cities(view.Color).Count < 2 ? CorePush * view.Fade : 0;
        return 1 + lasting + growth + room + second - view.Peril(move.Field, view.Guard(move.Field)) * (1 + lasting);
    }

    private static double Advancing(View view, AdvanceMove move)
    {
        var points = 0.5 + view.Effect(move.Advance) + view.TokenOf(move.Advance) + view.Spares(move.Advance)
                     + view.Yield * 0.5 * Math.Min(view.Opens(move.Advance), 2);
        if (move.Study != Study.Usual || move.Card is not null)
        {
            points += 0.15;
        }

        // the first building that can go up at all is what the main cities wait for
        if (view.Opens(move.Advance) > 0 && !view.CanBuildCore)
        {
            points += CorePush * 0.5 * view.Fade;
        }

        // rituals let any resource do for a mood
        if (move.Advance == Advance.Rituals && view.Game.Amount(view.Color, Resource.MoodToken) < view.TokensWanted)
        {
            points += CorePush * 0.5 * view.Fade;
        }

        if (move.Advance.Token() == Resource.MoodToken
            && view.Game.Amount(view.Color, Resource.MoodToken) < view.TokensWanted)
        {
            points += TokenKept * view.Fade;
        }

        // a token paid for schooling is kept for happiness where it can be
        return points - (move.Educate is null ? 0 : 0.03);
    }

    private static double Cheering(View view, HappinessMove move)
    {
        double points = 0;
        foreach (var (city, levels) in move.Levels)
        {
            var from = view.Game[city].Mood;
            var to = from == Mood.Angry && levels == 1 ? Mood.None : Mood.Happy;
            points += view.MoodGain(city, from, to)
                      + (to == Mood.Happy && view.CheerFirst(city) ? CheerLead : 0);
        }

        return points;
    }

    private static double Collecting(View view, CollectMove move)
    {
        // in the last turn of all there is next to nothing left to spend it on
        var gain = view.Gain(move.Picks.Select(pick => pick.Resource)) * (view.Turns == 0 ? 0.1 : Later);
        if (gain <= 0)
        {
            return -0.1;
        }

        var towards = move.Picks.Select(pick => pick.Resource).Distinct().Count(view.WantedForBuilding);
        return gain + towards * TowardsBuilding - (move.Smelt ? 0.05 : 0);
    }

    private static double Building(View view, BuildMove move)
    {
        // ideas come with the building and go nowhere with it
        var use = move.Element switch
        {
            CityElement.Academy => view.Gain([Resource.Ideas, Resource.Ideas]) * Later,
            CityElement.Temple => view.ValueOfOne(move.Token) + view.Use(move.City, move.Element),
            _ => view.Use(move.City, move.Element),
        };

        // a building in a city about to fall is a point for who takes it
        var doomed = view.Peril(move.City, view.Guard(move.City), view.Walled(move.City));
        var core = view.CoreCities.Contains(move.City) && view.Game[move.City].CitySize < CoreSize
            ? CorePush * view.Fade
            : 0;
        return 1 + view.Yield + core + use - doomed * (2 + view.Yield) - (view.CheerFirst(move.City) ? CheerLead : 0);
    }

    private static double Recruiting(View view, RecruitMove move)
    {
        double points = 0;
        var wanted = view.SettlersWanted;
        var armies = view.Armies;
        foreach (var (type, count) in move.Order.Units)
        {
            for (var unit = 0; unit < count; unit++)
            {
                points += type switch
                {
                    // a city to come, which still takes the walk and the founding
                    UnitType.Settler => wanted > 0
                        ? (wanted-- == view.SettlersWanted ? 1.0 : 0.6) * view.Fade
                        : 0.05,
                    UnitType.Leader => view.HasLeader ? 0.05 : 0.7,
                    UnitType.Ship => !view.HasShip && view.OnCoast(move.City) ? 0.25 : 0.05,
                    _ => armies++ < 3 ? 0.2 : 0.05,
                };
            }
        }

        // what the new units keep from being lost
        var saves = view.Game[move.City].IsLand
            ? view.Risk(move.City, view.Guard(move.City))
              - view.Risk(move.City, view.Guard(move.City, move.Order.Units))
            : 0;
        return points + saves;
    }

    private sealed partial class View
    {
        /// <summary>Turns the bot still has after this one.</summary>
        public int Turns => Math.Max(0, (Game.LastAge - Game.Age) * 3 + 3 - Game.Round);

        /// <summary>How much of what lasts is still to come: less and less near the end.</summary>
        public double Fade => Math.Min(1, Turns / 6.0);

        /// <summary>What the building does of itself for as long as it stands.</summary>
        public double Use(HexCoord city, CityElement element) => element switch
        {
            CityElement.Fortress => 0.1 * Fade + FortressSaves(city),
            CityElement.Port => 0.25 * Fade,
            CityElement.Observatory => 0.35 * Fade,
            CityElement.Market => 0.15 * Fade,
            _ => 0.1 * Fade,
        };

        // a part of a city: its point, what a city one larger brings to the end of the game, and what it does; the point
        // of a building under a rival's influence is theirs already, so it is not lost with it
        private double Part(HexCoord city, CityElement element) => element == CityElement.Settlement
            // the city itself: its place, a city more to act with and room for the others to grow
            ? 1 + Fade * Math.Max(0, Spot(city)) * CityLasting + Yield * 1.5
            : (Game[city].CityElements.TryGetValue(element, out var owner) && owner != Color ? 0 : 1)
              + Yield + Use(city, element);

        /// <summary>
        /// The points a card pays for what it takes. Each element of a city is paid to whose it is: for one under a
        /// rival's influence the rival is paid, and what they gain over the point it was already worth to them counts
        /// against the color.
        /// </summary>
        public double Paid(Forfeit forfeit)
        {
            if (forfeit.City is not { } city || forfeit.Wonder is not null || forfeit.Points == 0)
            {
                return (double)forfeit.Points;
            }

            PlayerColor[] owners = forfeit.Element is { } element
                ? [Game[city].CityElements[element]]
                : [.. Game[city].CityElements.Values];
            var each = (double)forfeit.Points / owners.Length;
            return owners.Sum(owner => owner == Color ? each : -Weight(owner) * (each - 1));
        }

        /// <summary>The points that what a card takes would still have brought, its own with them.</summary>
        public double Loss(Forfeit forfeit)
        {
            if (forfeit.Action)
            {
                return PerAction;
            }

            if (forfeit.Leaders)
            {
                return 0.5 * Fade + Yield * 2;
            }

            if (forfeit.Resource is { } resource)
            {
                var needed = resource == Resource.MoodToken && Game.Amount(Color, resource) <= TokensWanted
                    ? TokenKept
                    : 0;
                return (ValueOfOne(resource, Math.Max(0, Game.Amount(Color, resource) - 1)) + needed) * Fade;
            }

            if (forfeit.Unit is { } unit)
            {
                return unit == UnitType.Settler ? 0.5 + Fade : UnitWorth(unit) * Fade;
            }

            if (forfeit.City is not { } city)
            {
                return 0;
            }

            // a wonder keeps its points, but not what it does, which is a lot
            if (forfeit.Wonder is not null)
            {
                return 4 * Fade + Yield;
            }

            return forfeit.Element is { } element
                ? Part(city, element)
                : Game[city].CityElements.Keys.Sum(part => Part(city, part)) + Game[city].Wonders.Count * 4 * Fade;
        }

        /// <summary>The points of one more in the size of a city, over the turns still to come.</summary>
        public double Yield => YieldPerTurn * Turns;

        private static readonly CityElement[] Buildings =
            [.. Enum.GetValues<CityElement>().Where(element => element.Requirement() is not null)];

        // what the city could put up with the advances in use
        private IEnumerable<CityElement> Buildable(HexCoord city) => Buildings.Where(element =>
            !Game[city].CityElements.ContainsKey(element) && Game.Uses(Color, element.Requirement()!.Value)
            && (element != CityElement.Port || OnCoast(city)));

        // below both the slots it has and the number of cities
        private bool Growable(HexCoord city) =>
            Game[city].SlotsTaken < GameState.CitySlots && Game[city].CitySize < _cities.Count;

        /// <summary>Whether a city could be built up as things stand.</summary>
        public bool CanBuildUp => _cities.Any(city => Growable(city) && Buildable(city).Any());

        /// <summary>Whether no city can grow before another is founded.</summary>
        public bool HeldBack => !_cities.Any(Growable)
                                && _cities.Any(city => Game[city].SlotsTaken < GameState.CitySlots);

        /// <summary>Whether a building that could be paid for now waits for one more city to be founded.</summary>
        public bool Pressed => HeldBack && Color == Game.CurrentPlayer && _cities.Any(city =>
            Game[city].SlotsTaken < GameState.CitySlots && Buildable(city).Any(element =>
                Game.BuildPrice(city, element).Suggest(resource => Game.Amount(Color, resource)) is not null));

        /// <summary>How many cities have something to put up only with the advance.</summary>
        public int Opens(Advance advance) =>
            !Buildings.Any(element => element.Requirement() == advance) || Game.Uses(Color, advance)
                ? 0
                : _cities.Count(city => Game[city].SlotsTaken < GameState.CitySlots && !Buildable(city).Any()
                                        && (advance != Advance.Fishing || OnCoast(city)));

        /// <summary>Whether a building that could go up waits for the resource.</summary>
        public bool WantedForBuilding(Resource resource) =>
            resource is Resource.Food or Resource.Wood or Resource.Ore
            && Game.Amount(Color, resource) == 0 && CanBuildUp;

        // what a collecting brings, from the city that brings the most
        private int Capacity => Math.Max(2, _cities
            .Select(city => Game[city].CitySize + (Game[city].Mood == Mood.Happy ? 1 : 0))
            .DefaultIfEmpty(0).Max());

        // the points of having one more of a resource with so many kept: the first are what the next thing waits for
        private double ValueOfOne(Resource resource, int have)
        {
            var (actions, scarcity) = resource switch
            {
                Resource.MoodToken => (0.3, have < 3 ? 1 : 0.5),
                Resource.CultureToken => (0.5, have < 4 ? 1 : 0.6),
                _ => ((resource == Resource.Gold ? 1.2 : 1.0) / Capacity, have < 2 ? 1.3 : have < 4 ? 1 : 0.6),
            };
            return PerAction * actions * scarcity;
        }

        /// <summary>The points of one more of the resource; nothing where there is no room for it.</summary>
        public double ValueOfOne(Resource resource) => Gain([resource]);

        /// <summary>The points of taking these in, with what there is no room for left out.</summary>
        public double Gain(IEnumerable<Resource> goods)
        {
            var have = new Dictionary<Resource, int>();
            double total = 0;
            foreach (var resource in goods)
            {
                var kept = have.GetValueOrDefault(resource, Game.Amount(Color, resource));
                if (kept >= (Game.Limit(Color, resource) ?? int.MaxValue))
                {
                    continue;
                }

                total += ValueOfOne(resource, kept);
                have[resource] = kept + 1;
            }

            return total;
        }

        /// <summary>The points it takes to get back what paying the price takes away.</summary>
        public double Outlay(Price? price) =>
            price?.Suggest(resource => Game.Amount(Color, resource)) is { } payment ? Outlay(payment) : 0;

        /// <summary>The points it takes to get back what this payment takes away.</summary>
        public double Outlay(IReadOnlyDictionary<Resource, int> payment)
        {
            double total = 0;
            foreach (var (resource, count) in payment)
            {
                for (var i = 1; i <= count; i++)
                {
                    total += ValueOfOne(resource, Game.Amount(Color, resource) - i);
                }
            }

            return total;
        }

        /// <summary>What the advance does beside its half point, in points.</summary>
        public double Effect(Advance advance) => (Use(advance) - 1) * 0.25 * Fade;

        public double TokenOf(Advance advance) => advance.Token() is { } token ? ValueOfOne(token) : 0;

        /// <summary>The points of the actions the advance is likely to spare in the turns to come.</summary>
        public double Spares(Advance advance) => FreeActions(advance) * PerAction * Math.Min(Turns, 10) * 0.25;
    }
}
