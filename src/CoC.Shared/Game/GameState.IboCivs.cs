namespace CoC.Game;

/// <summary>
/// A row of the overlay of an IBO: an advance of its civilization, or its leader on the map.
/// </summary>
/// <param name="Needs">What it takes to have it.</param>
/// <param name="Gist">What it does, in the few words and signs of an advance's tile.</param>
/// <param name="Group">The category of advances that brings it; none for a government, and for the leader.</param>
public sealed record IboAbility(
    string Name, string Needs, bool Active, string Text, string Gist, AdvanceGroup? Group, bool Leader = false);

/// <summary>
/// What the civilization and the leader of an IBO do, as the overlays of the solo rules have it. An IBO has none of
/// the powers the players' boards and cards give, only these.
/// </summary>
public sealed partial class GameState
{
    private static readonly CivPower[] IboObjectivePowers =
    [
        CivPower.AztecGold, CivPower.Tribute, CivPower.Canals, CivPower.TribalTrade, CivPower.RicePaddies,
        CivPower.FloodPlains, CivPower.Training, CivPower.Poetry, CivPower.Pottery, CivPower.Shogunate,
        CivPower.Terracing, CivPower.Banking, CivPower.Alphabet, CivPower.Cedars, CivPower.Marauders,
    ];

    // ----- who has what -----

    /// <summary>Whether the IBO has this advance of its civilization.</summary>
    public bool IboHas(PlayerColor color, CivPower power) =>
        IsIbo(color)
        && CivilizationOf(color)?.Advances().Any(a => a.Power == power) == true
        && IboBoards.Powers[power] is var need
        && (need.Group is { } group ? AdvanceCount(color, group) >= need.Count : Government(color) is not null);

    /// <summary>The leader of an IBO while their figure is on the map: the power holds wherever it stands.</summary>
    public Leader? IboLeader(PlayerColor color) => IsIbo(color) ? LeaderAt(color)?.Leader : null;

    /// <summary>
    /// The overlay of the IBO as it stands: every advance of its civilization with what it takes, and its leader
    /// while they are on the map.
    /// </summary>
    public IReadOnlyList<IboAbility> IboOverlay(PlayerColor color)
    {
        if (CivilizationOf(color) is not { } civilization)
        {
            return [];
        }

        List<IboAbility> rows =
        [
            .. civilization.Advances().Select(advance =>
            {
                var need = IboBoards.Powers[advance.Power];
                return new IboAbility(advance.Name, IboBoards.Needs(need), IboHas(color, advance.Power), need.Text,
                    Gists.OfIbo(advance.Power), need.Group);
            }),
        ];
        if (IboLeader(color) is { } leader)
        {
            rows.Add(new(NameOfLeader(color), Tr("przywódca", "leader"), true, IboBoards.Leaders[leader],
                Gists.OfIbo(leader), null,
                Leader: true));
        }

        return rows;
    }

    private bool AnyIbo(Leader leader) => _ibos.Any(color => IboLeader(color) == leader);

    private HashSet<CivPower> IboActive(PlayerColor color) =>
        [.. CivilizationOf(color)?.Advances().Select(a => a.Power).Where(power => IboHas(color, power)) ?? []];

    // ----- what it keeps besides culture: mood and captives, for the powers that use them -----

    private void IboMood(PlayerColor color, int by) =>
        _stock[(color, Resource.MoodToken)] = Amount(color, Resource.MoodToken) + by;

    private int IboCulture(PlayerColor color) =>
        Amount(color, Resource.CultureToken)
        + (IboHas(color, CivPower.HumanSacrifice) ? Amount(color, Resource.Captive) : 0);

    // culture first, then captives for those who sacrifice them
    private void IboPay(PlayerColor color, int culture)
    {
        var tokens = Math.Min(culture, Amount(color, Resource.CultureToken));
        Pay(color, Resource.CultureToken, tokens);
        Pay(color, Resource.Captive, culture - tokens);
    }

    // ----- the advance -----

    // what an advance just learnt sets off; "had" is what the civilization gave before it
    private List<IboStep> IboAfterAdvance(PlayerColor color, AdvanceGroup group, HashSet<CivPower> had)
    {
        List<IboStep> follow = [];
        if (had.Contains(CivPower.Pottery))
        {
            IboMood(color, 1);
        }

        foreach (var power in IboActive(color).Except(had))
        {
            var stock = StockOf(color);
            if (power == CivPower.Ziggurats)
            {
                Gain(color, Resource.CultureToken);
            }

            Tell(new(LogCode.IboCivilization, power), new(LogCode.PowerText, power), stock);
            follow.AddRange(IboAcquired(color, power));
        }

        var count = AdvanceCount(color, group);
        if (group.IsGovernment() && count <= 2 && had.Contains(CivPower.ManGod))
        {
            follow.Add(new IboStep(IboStepKind.Card));
        }

        var again = IboLeader(color) switch
        {
            Leader.WuZetian => group == AdvanceGroup.Agriculture,
            Leader.SunTzu => group == AdvanceGroup.Warfare,
            Leader.Pericles => group == AdvanceGroup.Education,
            Leader.Hiram => group == AdvanceGroup.Construction,
            Leader.Gupta => count == 1,
            _ => false,
        };
        if (again)
        {
            follow.Add(new IboStep(IboStepKind.LeaderAdvance));
        }

        return follow;
    }

    private IEnumerable<IboStep> IboAcquired(PlayerColor color, CivPower power) => power switch
    {
        CivPower.Ziggurats => [new(IboStepKind.Advance), new(IboStepKind.Construct)],
        CivPower.Sprawl => CanFound() ? [new(IboStepKind.Found), new(IboStepKind.SprawlShift)] : [],
        CivPower.Architecture => [new(IboStepKind.Construct)],
        CivPower.ManGod => Enumerable.Repeat(new IboStep(IboStepKind.Card),
            Government(color) is { } government ? Math.Min(2, AdvanceCount(color, government)) : 0),
        CivPower.Aqueducts => [new(IboStepKind.Advance, Group: AdvanceGroup.Agriculture)],
        CivPower.Longships => [new(IboStepKind.BuildShip)],
        _ => [],
    };

    private bool LeaderAdvance()
    {
        var color = Turn.Current;
        if (IboLeader(color) is not { } leader || IboCulture(color) < 1 || !CanLearn(color))
        {
            return false;
        }

        var stock = StockOf(color);
        IboPay(color, 1);
        Tell(new(LogCode.IboLeaderAdvance, LeaderTag(color)), new(LogCode.LeaderText, leader), stock);
        Then(new IboStep(IboStepKind.Advance));
        return true;
    }

    // ----- recruiting -----

    // what stays where the leader of the IBO moves away from
    private UnitType IboLeftBehind(PlayerColor color)
    {
        var type =
            IboHas(color, CivPower.Warbeasts) || IboHas(color, CivPower.IndianElephants)
                                              || IboHas(color, CivPower.Elephants) ? UnitType.Elephant
            : IboHas(color, CivPower.MountedArchers) || IboHas(color, CivPower.Horsemanship)
                                                     || IboHas(color, CivPower.Provinces) ? UnitType.Cavalry
            : UnitType.Infantry;
        return HasPieceLeft(color, type) ? type : UnitType.Infantry;
    }

    // what a leader brings the moment they come
    private void IboLeaderCame(PlayerColor color)
    {
        if (IboLeader(color) is not { } leader)
        {
            return;
        }

        Tell(new(LogCode.IboLeaderPower, LeaderTag(color)), new(LogCode.LeaderText, leader), by: color);
        switch (leader)
        {
            case Leader.Hammurabi:
                PutOnScale(color, CityElement.Fortress, new(LogCode.LeaderText, leader));
                break;
            case Leader.Eric:
                PutOnScale(color, CityElement.Port, new(LogCode.LeaderText, leader));
                break;
            case Leader.Nebuchadnezzar:
                ReserveWonder(color, Wonder.Gardens);
                break;
            case Leader.Qin:
                ReserveWonder(color, Wonder.Wall);
                break;
        }
    }

    // the wonder of the builder is laid on the table, where nobody else may raise it
    private void ReserveWonder(PlayerColor color, Wonder wonder)
    {
        if (Cards is not { } source || FindWonder(wonder) is not null || Turn.GoneWonders.Contains(wonder)
            || source.Deck.FirstOrDefault(card => card.Raises == wonder) is not { } card
            || Turn.SharedWonders.Any(one => one.Card == card.Id) || !source.Take(color, card.Id))
        {
            return;
        }

        Turn.SharedWonders.Add(new OpenWonder(color, card.Id));
        Seal();
        Tell(new(LogCode.IboWonderReserved, CardText(card.Id, card.Name)), new(LogCode.IboWonderReservedNote),
            by: color);
    }

    // a recruit action is over
    private bool IboAfterRecruit()
    {
        var color = Turn.Current;
        var did = false;
        if (IboHas(color, CivPower.Training) && Academies(color) is var academies and > 0)
        {
            var stock = StockOf(color);
            IboMood(color, academies);
            Tell(new(LogCode.IboTraining), new(LogCode.PowerText, CivPower.Training), stock);
            did = true;
        }

        if (IboHas(color, CivPower.Ballcourts)
            && ReverseTrackOrder(color).Where(CanRecruitIn).Cast<HexCoord?>().FirstOrDefault() is { } city)
        {
            did |= RecruitIn(color, city);
        }

        if (IboLeader(color) == Leader.Imhotep)
        {
            ImhotepToken(color);
            did = true;
        }

        if (IboHas(color, CivPower.Mercenaries) && Turn.Raid is null && Humans.Any())
        {
            BarbariansMarchOn(Lot<PlayerColor>([.. Humans]), new(LogCode.IboMercenaries),
                new(LogCode.PowerText, CivPower.Mercenaries));
            did = true;
        }

        return did;
    }

    private void ImhotepToken(PlayerColor color)
    {
        var ibo = Ibo(color);
        if (++ibo.Tokens < 2)
        {
            return;
        }

        ibo.Tokens -= 2;
        Tell(new(LogCode.IboImhotep), new(LogCode.LeaderText, Leader.Imhotep));
        Then(new IboStep(IboStepKind.Advance));
    }

    // ----- building and founding -----

    // the first building of the scale that can stand in the city
    private int BuildingFor(PlayerColor color, HexCoord city) =>
        Ibo(color).Scale.FindIndex(p => p is not null && p.Element != CityElement.Settlement
                                                      && CanStand(city, p.Element));

    // what a construct sets off: what comes before the settler moves is returned first, the rest after it
    private (List<IboStep> Before, List<IboStep> After) IboAfterConstruct(HexCoord city, bool founded)
    {
        var color = Turn.Current;
        List<IboStep> before = [];
        List<IboStep> after = [];
        if (IboHas(color, CivPower.Stelae))
        {
            var stock = StockOf(color);
            Gain(color, Resource.CultureToken);
            Tell(new(LogCode.IboStelae), new(LogCode.PowerText, CivPower.Stelae), stock);
        }

        if (!founded && IboHas(color, CivPower.SlaveEconomy))
        {
            IboMood(color, 1);
            if (Amount(color, Resource.MoodToken) >= 3 && this[city].Mood != Mood.Angry && BuildingFor(color, city) >= 0)
            {
                before.Add(new IboStep(IboStepKind.ConstructAgain, Field: city));
            }
        }

        switch (IboLeader(color))
        {
            case Leader.Hammurabi:
                if (ShiftOnScale(color, CityElement.Fortress, 1))
                {
                    Tell(new(LogCode.IboHammurabi), new(LogCode.LeaderText, Leader.Hammurabi));
                }

                break;
            case Leader.Imhotep:
                ImhotepToken(color);
                break;
            case Leader.SiyajKak:
                after.Add(new IboStep(IboStepKind.Influence, Field: city));
                break;
            case Leader.Darius when IboCulture(color) >= 1:
                var paid = StockOf(color);
                IboPay(color, 1);
                var ibo = Ibo(color);
                if (++ibo.Tokens >= 2)
                {
                    ibo.Tokens -= 2;
                    after.Add(new IboStep(IboStepKind.Construct));
                }

                Tell(new(LogCode.IboDarius), new(LogCode.LeaderText, Leader.Darius), paid);
                break;
            case Leader.Acamapichtli when Amount(color, Resource.Captive) >= 2 && BuildPlan() is not null:
                var held = StockOf(color);
                Pay(color, Resource.Captive, 2);
                Tell(new(LogCode.IboAcamapichtli), new(LogCode.LeaderText, Leader.Acamapichtli), held);
                after.Add(new IboStep(IboStepKind.Construct));
                break;
        }

        return (before, after);
    }

    // the city that has just built builds once more, and is angry for it
    private bool ConstructAgain(HexCoord city)
    {
        var color = Turn.Current;
        if (this[city].CityOwner != color || Amount(color, Resource.MoodToken) < 3 || BuildingFor(color, city) < 0)
        {
            return false;
        }

        var stock = StockOf(color);
        IboMood(color, -3);
        this[city].Mood = Mood.Angry;
        this[city].Version++;
        Tell(new(LogCode.IboAngryBuilds, StoredCityName(city)), new(LogCode.PowerText, CivPower.SlaveEconomy), stock);
        return Construct(city);
    }

    private bool PutOnScale(PlayerColor color, CityElement element, LogText why)
    {
        var scale = Ibo(color).Scale;
        var slot = scale.IndexOf(null);
        if (slot < 0 || !HasPieceLeft(color, element))
        {
            return false;
        }

        scale[slot] = new ScalePiece(element);
        Tell(new(LogCode.IboToScale, element, slot + 1), why, by: color);
        return true;
    }

    // pieces of a kind move to the left, changing places with what they run into
    private bool ShiftOnScale(PlayerColor color, CityElement element, int by, bool firstOnly = false)
    {
        var scale = Ibo(color).Scale;
        var moved = false;
        for (var i = 0; i < scale.Count; i++)
        {
            if (scale[i]?.Element != element)
            {
                continue;
            }

            for (int at = i, k = 0; k < by && at > 0 && scale[at - 1]?.Element != element; k++, at--)
            {
                (scale[at - 1], scale[at]) = (scale[at], scale[at - 1]);
                moved = true;
            }

            if (firstOnly)
            {
                break;
            }
        }

        return moved;
    }

    private bool SprawlShift()
    {
        if (!ShiftOnScale(Turn.Current, CityElement.Settlement, 1))
        {
            return false;
        }

        Tell(new(LogCode.IboSettlementsShift), new(LogCode.PowerText, CivPower.Sprawl));
        return true;
    }

    // what a city just founded sets off, ahead of the settler's move
    private List<IboStep> IboAfterFound(HexCoord site)
    {
        var color = Turn.Current;
        List<IboStep> follow = [];
        if (IboHas(color, CivPower.Boxers))
        {
            this[site].Mood = Mood.Happy;
            this[site].Version++;
            Tell(new(LogCode.IboHappyRecruits, StoredCityName(site)), new(LogCode.PowerText, CivPower.Boxers));
            follow.Add(new IboStep(IboStepKind.Recruit, Field: site));
        }

        if (IboHas(color, CivPower.Hegemony) && DropShip(color))
        {
            Tell(new(LogCode.IboHegemony), new(LogCode.PowerText, CivPower.Hegemony));
            follow.Add(new IboStep(IboStepKind.Card));
        }

        if (IboLeader(color) == Leader.Dido)
        {
            Tell(new(LogCode.IboDido), new(LogCode.LeaderText, Leader.Dido));
            follow.Add(new IboStep(IboStepKind.Card));
        }

        if (IboLeader(color) == Leader.Boudica && ShiftOnScale(color, CityElement.Settlement, 2, firstOnly: true))
        {
            Tell(new(LogCode.IboBoudica), new(LogCode.LeaderText, Leader.Boudica));
        }

        var (before, after) = IboAfterConstruct(site, founded: true);
        follow.AddRange(before);
        follow.Add(new IboStep(IboStepKind.MoveSettler));
        follow.AddRange(after);
        return follow;
    }

    // one ship out of the largest fleet, the pirates' too while they serve
    private bool DropShip(PlayerColor color)
    {
        var fleet = _hexes.Where(h => Hulls(h, color) > 0 && h.Units.ContainsKey((color, UnitType.Ship)))
            .OrderByDescending(h => Hulls(h, color)).FirstOrDefault();
        if (fleet is null)
        {
            return false;
        }

        TakeUnits(fleet, color, UnitType.Ship, 1);
        return true;
    }

    // forest before mountains for those who like it high
    private int Liking(Terrain terrain) =>
        (IboHas(Turn.Current, CivPower.AztecGold) || IboHas(Turn.Current, CivPower.Terracing))
        && Preference(terrain) < 3
            ? 2 - Preference(terrain)
            : Preference(terrain);

    // the raiders of a player keep the IBO from settling by their cities, unless in its own reach
    private bool HeldByRaiders(HexCoord at) =>
        Humans.Any(player => Has(player, CivPower.Raiders) && Cities(player).Any(city => Steps(city, at) <= 2))
        && !Cities(Turn.Current).Any(city => Steps(city, at) <= LandRange(Turn.Current));

    // and the raiders of an IBO hold back the settlers of the players
    private bool IsHarriedByAnIbo(HexCoord coord) =>
        _ibos.Any(ibo => IboHas(ibo, CivPower.Raiders)
                         && _hexes.Any(h => Steps(h.Coord, coord) <= LandRange(ibo)
                                            && (h.CityOwner == ibo || h.Units.Keys.Any(u => u.Color == ibo
                                                                                          && u.Type.IsMilitary()))));

    // ----- the events -----

    private bool BarbariansMarchOn(PlayerColor target, LogText title, LogText why)
    {
        var raid = MarchRaid(target);
        Tell(title, why);
        Turn.Raid = raid;
        MoveOnRaid();
        return true;
    }

    // the powers that do away with the sign of an event, or turn it on the players
    private bool IboMeetsSign(Card card)
    {
        var color = Turn.Current;
        if (card.Icon == EventSign.March && IboHas(color, CivPower.TribalAllies))
        {
            Tell(new(LogCode.IboTribalAllies), new(LogCode.PowerText, CivPower.TribalAllies));
            return true;
        }

        if (card.Icon == EventSign.Barren && IboHas(color, CivPower.Aqueducts))
        {
            Tell(new(LogCode.IboAqueducts), new(LogCode.PowerText, CivPower.Aqueducts));
            return true;
        }

        var harms = card.Icon is EventSign.March or EventSign.Barbarians or EventSign.Pirates or EventSign.Barren;
        if (harms && IboHas(color, CivPower.Calendar) && IboCulture(color) >= 1)
        {
            var stock = StockOf(color);
            IboPay(color, 1);
            Tell(new(LogCode.IboCalendar), new(LogCode.PowerText, CivPower.Calendar), stock);
            return true;
        }

        if (card.Icon == EventSign.March && IboHas(color, CivPower.HunTribes) && IboCulture(color) >= 1
            && Humans.Any())
        {
            var stock = StockOf(color);
            IboPay(color, 1);
            Tell(new(LogCode.IboHuns), new(LogCode.PowerText, CivPower.HunTribes), stock);
            Turn.Raided = true;
            return BarbariansMarchOn(Lot<PlayerColor>([.. Humans]), new(LogCode.IboBarbariansRedirected),
                new(LogCode.IboRedirectedNote));
        }

        return false;
    }

    // ----- the completion of objectives -----

    private bool HasIboObjectives(PlayerColor color) =>
        IboObjectivePowers.Any(power => IboHas(color, power)) || IboLeader(color) == Leader.Pygmalion;

    private bool IboCompleteObjectives()
    {
        var color = Turn.Current;
        var cities = Cities(color);
        List<HexCoord> around = [.. cities.SelectMany(c => c.Neighbours().Append(c)).Where(Contains).Distinct()];
        var humans = Humans.ToList();
        var barbarians = _hexes.Where(h => h.CityOwner == PlayerColor.Barbarians
                                           && cities.Any(c => Steps(c, h.Coord) <= 2)).ToList();
        var stock = StockOf(color);
        List<LogText> said = [];
        List<IboStep> follow = [];
        bool Owns(CivPower power) => IboHas(color, power);

        var culture = 0;
        var mood = 0;
        if (Owns(CivPower.AztecGold))
        {
            culture += around.Count(c => this[c].Terrain == Terrain.Mountains) / 3;
        }

        if (Owns(CivPower.Tribute))
        {
            foreach (var hex in barbarians.Where(h =>
                         h.Units.ContainsKey((PlayerColor.Barbarians, UnitType.Infantry))))
            {
                TakeUnits(hex, PlayerColor.Barbarians, UnitType.Infantry, 1);
                Gain(color, Resource.Captive);
            }
        }

        if (Owns(CivPower.Canals))
        {
            mood += cities.Count(c => this[c].CitySize >= 2);
        }

        if (Owns(CivPower.TribalTrade))
        {
            mood += barbarians.Count;
        }

        if (Owns(CivPower.RicePaddies))
        {
            mood += around.Count(c => this[c].Terrain == Terrain.Plain && !this[c].IsBarren);
        }

        if (Owns(CivPower.FloodPlains))
        {
            mood += around.Count(c => this[c].IsBarren);
        }

        if (Owns(CivPower.Terracing))
        {
            mood += around.Count(c => this[c].Terrain == Terrain.Mountains);
        }

        if (Owns(CivPower.Poetry))
        {
            mood += cities.Count(c => this[c].Mood == Mood.Happy);
        }

        if (Owns(CivPower.Alphabet))
        {
            mood += humans.SelectMany(Cities).Count(theirs => cities.Any(c => Steps(c, theirs) <= 2));
        }

        if (Owns(CivPower.Cedars) && Ports(color).Any(port =>
                humans.SelectMany(Ports).Any(theirs => Steps(port, theirs) <= 3)))
        {
            culture += 2;
        }

        if (Owns(CivPower.Banking) && Amount(color, Resource.CultureToken) + culture > 0)
        {
            culture++;
        }

        if (IboLeader(color) == Leader.Pygmalion)
        {
            var mine = _hexes.Where(h => h.CityOwner == color || h.Units.ContainsKey((color, UnitType.Ship)));
            if (mine.Any(h => humans.SelectMany(Cities).Any(theirs => Steps(h.Coord, theirs) <= 2)))
            {
                culture++;
            }
        }

        if (mood > 0)
        {
            IboMood(color, mood);
        }

        if (Owns(CivPower.Pottery) && Amount(color, Resource.MoodToken) >= 3)
        {
            IboMood(color, -3);
            culture += 2;
        }

        Gain(color, Resource.CultureToken, culture);

        (CivPower Power, int Mood, IboStepKind Action)[] buys =
        [
            (CivPower.Canals, 6, IboStepKind.Construct), (CivPower.FloodPlains, 6, IboStepKind.Construct),
            (CivPower.Terracing, 6, IboStepKind.Construct), (CivPower.TribalTrade, 3, IboStepKind.Advance),
            (CivPower.RicePaddies, 4, IboStepKind.Advance), (CivPower.Training, 4, IboStepKind.Advance),
            (CivPower.Poetry, 4, IboStepKind.Advance), (CivPower.Alphabet, 4, IboStepKind.Advance),
        ];
        foreach (var (power, price, action) in buys)
        {
            if (!Owns(power) || Amount(color, Resource.MoodToken) < price)
            {
                continue;
            }

            IboMood(color, -price);
            follow.Add(new IboStep(action));
            said.Add(new(action == IboStepKind.Advance ? LogCode.IboBoughtAdvance : LogCode.IboBoughtBuilding, price));
            if (power == CivPower.Alphabet)
            {
                Gain(color, Resource.CultureToken);
            }
        }

        if (Owns(CivPower.Shogunate))
        {
            said.Add(Drawn(color, CivPower.Shogunate, CardKind.Action));
        }

        if (Owns(CivPower.Marauders))
        {
            IboMaraud(color);
        }

        Tell(said.Count == 0
                ? new(LogCode.IboGoals)
                : new(LogCode.IboGoalsGot, LogText.List(LogCode.Commas, said)),
            LogText.List(LogCode.Spaces,
                IboObjectivePowers.Where(Owns).Select(power => new LogText(LogCode.PowerText, power))),
            stock);
        Then([.. follow]);
        return true;
    }

    private IEnumerable<HexCoord> Ports(PlayerColor color) =>
        _hexes.Where(h => h.CityElements.TryGetValue(CityElement.Port, out var owner) && owner == color)
            .Select(h => h.Coord);

    // a resource gone for every city of a player by the ships of the Vikings
    private void IboMaraud(PlayerColor ibo)
    {
        var ships = _hexes.Where(h => h.Units.ContainsKey((ibo, UnitType.Ship))).Select(h => h.Coord).ToList();
        foreach (var player in Humans.ToList())
        {
            foreach (var _ in Cities(player).Where(city => ships.Any(ship => Steps(ship, city) <= 2)))
            {
                OfferLoss(player, new(LogCode.IboMaraudersLose));
            }
        }
    }

    // prosperity: every city happy instead of a step, and culture for every city of a player it has a building in
    private bool IboProsper()
    {
        var color = Turn.Current;
        var stock = StockOf(color);
        foreach (var city in Cities(color))
        {
            this[city].Mood = Mood.Happy;
            this[city].Version++;
        }

        Gain(color, Resource.CultureToken, _hexes.Count(h =>
            h.CityOwner is { } owner && IsHuman(owner) && h.CityElements.Values.Contains(color)));
        Tell(new(LogCode.IboProsperity), new(LogCode.PowerText, CivPower.Prosperity), stock);
        return true;
    }

    // ----- battle -----

    private IEnumerable<(string Why, int Value)> IboBonuses(Battle battle, bool attacker)
    {
        var side = battle.Side(attacker);
        var color = side.Color;
        var field = battle.Field;
        var hex = this[field];
        var land = !battle.Naval;
        var city = land && hex.HasSettlement;
        var own = Fighters(battle, attacker).Values.Sum();
        var theirs = Fighters(battle, !attacker).Values.Sum();
        var found = new List<(string, int)>();

        void Add(string why, int value)
        {
            if (value != 0)
            {
                found.Add((why, value));
            }
        }

        if (land && IboHas(color, CivPower.TribalWars))
        {
            Add(Tr("Wojny Plemienne", "Tribal Warfare"), _hexes.Where(h => Steps(field, h.Coord) <= 2)
                .Sum(h => h.Units.Where(u => u.Key.Color == PlayerColor.Barbarians && u.Key.Type != UnitType.Ship)
                    .Sum(u => u.Value)) / 2);
        }

        if (battle.Naval && IboHas(color, CivPower.Biremes))
        {
            Add(Tr("Biremy", "Biremes"), 2);
        }

        Add(Tr("Nieśmiertelni", "Immortals"), side.Immortals);

        var value = IboLeader(color) switch
        {
            Leader.Jimmu when !attacker && city && hex.CityOwner == color
                                                && hex.CityElements.ContainsKey(CityElement.Fortress) => 2,
            Leader.Akbar => Fighters(battle, attacker).GetValueOrDefault(UnitType.Elephant),
            Leader.Ramses when attacker && city && SeasNextTo(field).Count > 0 => 2,
            Leader.Alexander => Math.Max(0, Cities(color).Count - 1),
            Leader.Leonidas when theirs > own => 2 * (theirs - own),
            Leader.Hanno when battle.Naval => 2,
            Leader.WakChanil or Leader.Augustus when attacker => 2,
            Leader.Ithobaal => Cities(color).Count(c => this[c].CityElements.ContainsKey(CityElement.Temple)),
            Leader.Ragnar when land && SeasNextTo(field)
                .Any(sea => Waters(sea).Any(w => this[w].Units.ContainsKey((color, UnitType.Ship)))) => 2,
            _ => 0,
        };
        Add(NameOfLeader(color), value);
        return found;
    }

    // whom the IBO leaves without cards in the first round
    private bool IboDeniesCards(Battle battle, bool attacker)
    {
        var enemy = battle.Side(!attacker).Color;
        return battle is { Round: 1, Naval: false }
               && (IboHas(enemy, CivPower.Spartans)
                   || (!attacker && this[battle.Field].HasSettlement && IboLeader(enemy) == Leader.Bleda));
    }

    // the hits an IBO cancels by its powers
    private int IboShields(Battle battle, bool attacker)
    {
        var side = battle.Side(attacker);
        var color = side.Color;
        if (!IsIbo(color) || battle is not { Round: 1, Naval: false })
        {
            return 0;
        }

        var leader = IboLeader(color);
        var shields = 0;
        if (!attacker && IboHas(color, CivPower.Fireworks))
        {
            shields++;
        }

        if (!attacker && leader == Leader.Pakal)
        {
            shields++;
        }

        if (attacker && leader == Leader.Ahuitzotl && this[battle.Field].HasSettlement
            && Cities(color).All(c => Steps(c, battle.Field) >= 3))
        {
            shields++;
        }

        if (leader == Leader.Attila)
        {
            shields += side.Last?.Dice.Count(d => d.Used && !d.Blocks && d.Face.Icon == UnitType.Cavalry) ?? 0;
        }

        return shields;
    }

    // the immortals spend culture once the dice are down, where it buys a hit that counts
    private void IboImmortals(Battle battle)
    {
        if (battle.Naval)
        {
            return;
        }

        foreach (var attacker in new[] { true, false })
        {
            var side = battle.Side(attacker);
            var color = side.Color;
            if (side.Immortals > 0 || !IboHas(color, CivPower.Immortals))
            {
                continue;
            }

            var thrown = side.Last!;
            var need = 5 - thrown.Value % 5;
            if (need > Math.Min(MostImmortals, IboCulture(color))
                || thrown.Hits + 1 <= battle.Side(!attacker).Last!.Cancels
                // held back by Hannibal or elephants, what is bought would not count in full
                || (IsHeldBack(battle, attacker) && Gains(battle, attacker) + need > MostWhenHeldBack))
            {
                continue;
            }

            var stock = StockOf(color);
            IboPay(color, need);
            side.Immortals = need;
            thrown.Value += need;
            Tell(new(LogCode.IboImmortals, need), new(LogCode.PowerText, CivPower.Immortals), stock, color);
        }
    }

    // who turns up a card for a side: the IBO for its own, and with Viriatus for the barbarians too
    private PlayerColor? IboCardPlayer(Battle battle, bool attacker)
    {
        var color = battle.Side(attacker).Color;
        return IsIbo(color) ? color
            : color == PlayerColor.Barbarians && IsHuman(battle.Side(!attacker).Color)
                ? _ibos.Where(ibo => IboLeader(ibo) == Leader.Viriatus).Cast<PlayerColor?>().FirstOrDefault()
                : null;
    }

    // a card that does not fit the fight goes under the pile; some turn it into something
    private void IboWastes(Battle battle, bool attacker, PlayerColor holder, Card card)
    {
        var side = battle.Side(attacker);
        // it has been turned up all the same, so it is there to be seen until the round is over
        side.WastedId = card.Id;
        if (IboHas(holder, CivPower.Shogunate) && side.Color == holder)
        {
            Cards!.Discard(holder, card.Id);
            side.CardDice += 1;
            Tell(new(LogCode.IboShogunate), new(LogCode.PowerText, CivPower.Shogunate), by: holder);
        }
        else if (IboLeader(holder) == Leader.Cyrus && side.Color == holder)
        {
            Cards!.Discard(holder, card.Id);
            side.CardValue += 2;
            Tell(new(LogCode.IboCyrus), new(LogCode.LeaderText, Leader.Cyrus), by: holder);
        }
        else
        {
            // it goes under the pile, and this round goes without one
            Cards!.ToBottom(holder, card.Id);
        }
    }

    // what a battle leaves an IBO, won or not
    private void IboAfterBattle(Battle battle, bool attacker)
    {
        var side = battle.Side(attacker);
        var color = side.Color;
        var enemy = battle.Side(!attacker);
        var stock = StockOf(color);
        if (IboHas(color, CivPower.Embalming))
        {
            Gain(color, Resource.CultureToken);
        }

        if (!battle.Naval && enemy.Taken > 0 && IboHas(color, CivPower.Captives))
        {
            Gain(color, Resource.Captive, enemy.Taken);
        }

        if (side.Fallen >= 2 && IboHas(color, CivPower.Runestones))
        {
            Turn.Runestones.Add(color);
            Write(color, null, new(LogCode.IboRunestones), [],
                note: new(LogCode.PowerText, CivPower.Runestones));
        }

        if (Changes(color, stock) is { Count: > 0 } gained)
        {
            Write(color, null, new(LogCode.AfterBattle), gained);
        }
    }

    // imperial roads: somebody comes from the nearest city before the attacked one has to defend itself
    private void IboRoads(HexCoord field, PlayerColor defender)
    {
        var hex = this[field];
        // the attackers stand on the field already; the limit is of the defender's own army
        if (!IboHas(defender, CivPower.ImperialRoads) || hex.CityOwner != defender || Army(hex, defender) >= ArmyLimit)
        {
            return;
        }

        var from = Cities(defender)
            .Where(c => c != field && this[c].Units.Keys.Any(u => u.Color == defender && Soldier(u.Type)))
            .OrderBy(c => Steps(c, field))
            .Cast<HexCoord?>()
            .FirstOrDefault();
        if (from is not { } home)
        {
            return;
        }

        var type = this[home].Units.Keys.First(u => u.Color == defender && Soldier(u.Type)).Type;
        MoveUnits(this[home], hex, defender, type, 1);
        Tell(new(LogCode.IboRoads, type, StoredCityName(home), StoredCityName(field)),
            new(LogCode.PowerText, CivPower.ImperialRoads), by: defender);
    }

    // Vercingetorix: one more for the army that has just set upon the enemy
    private void IboReinforceAttack(HexCoord field)
    {
        var color = Turn.Current;
        if (IboLeader(color) != Leader.Vercingetorix || Turn.Battle is null || Army(this[field], color) >= ArmyLimit
            || !HasPieceLeft(color, UnitType.Infantry))
        {
            return;
        }

        PutUnits(this[field], color, UnitType.Infantry, 1);
        Tell(new(LogCode.IboVercingetorix), new(LogCode.LeaderText, Leader.Vercingetorix));
    }

    // ----- cultural influence -----

    private int IboReachBonus(PlayerColor color) =>
        (IboHas(color, CivPower.Proselytism) ? 1 : 0) + (IboLeader(color) == Leader.Cleopatra ? 1 : 0);

    // Suiko takes one of her own buildings back before she tries for another's
    private void SuikoTakesBack()
    {
        var color = Turn.Current;
        if (IboLeader(color) != Leader.Suiko)
        {
            return;
        }

        foreach (var city in TrackOrder(color))
        {
            foreach (var (element, holder) in this[city].CityElements)
            {
                if (holder == color || element is CityElement.Settlement || !IsHuman(holder)
                    || !HasPieceLeft(color, element))
                {
                    continue;
                }

                this[city].MutableCityElements[element] = color;
                this[city].Version++;
                Tell(new(LogCode.IboSuiko, element, StoredCityName(city)), new(LogCode.LeaderText, Leader.Suiko));
                return;
            }
        }
    }

    // ----- against the players' cards and leaders -----

    // the subterfuge of an IBO on a card a player plays near its cities
    private bool IboFoils(PlayerColor player, Card card) =>
        card.Kind == CardKind.Action && IsHuman(player)
        && _ibos.Any(ibo => IboHas(ibo, CivPower.Subterfuge) && NearIboCity(ibo, player));

    private bool NearIboCity(PlayerColor ibo, PlayerColor player) =>
        Cities(ibo).Any(city => _hexes.Any(h => Steps(h.Coord, city) <= 2
                                                && (h.CityOwner == player
                                                    || h.Units.Keys.Any(u => u.Color == player
                                                                             && u.Type.IsMilitary()))));

    // where a unit of the IBO goes that a player sends out of one of its cities
    private HexCoord? IboShelter(PlayerColor ibo, HexCoord from, UnitType type)
    {
        var order = ReverseTrackOrder(ibo);
        var start = order.IndexOf(from);
        return Enumerable.Range(1, Math.Max(0, order.Count - 1))
            .Select(i => (HexCoord?)order[(start + i) % order.Count])
            .FirstOrDefault(city => city != from && HasRoom(city!.Value, ibo, type));
    }

    // the Japanese of the players may call off what a card of the IBO buys, for a card of their own
    private PlayerColor? DenierOfIbo(PlayerColor ibo) =>
        Humans.Where(player => Has(player, CivPower.Subterfuge) && SpareActionCards(player).Count > 0
                                                                && NearIboCity(ibo, player))
            .Cast<PlayerColor?>()
            .FirstOrDefault();

    private void DenyIboOptions(Chore chore, Choices choices)
    {
        foreach (var own in SpareActionCards(chore.Player))
        {
            choices.AddNaming(Tr($"Anuluj, odrzucając *{own.Name}*", $"Cancel, discarding *{own.Name}*"), () =>
            {
                Turn.Chores.Remove(chore);
                Turn.Played.Add(new PlayedCard(chore.Player, own.Id));
                if (Turn.IboSteps is [{ Kind: IboStepKind.Bonus }, ..])
                {
                    Turn.IboSteps.RemoveAt(0);
                }

                Turn.IboDenyAsked = false;
                Write(chore.Player, null, new(LogCode.IboDenied), []);
            });
        }

        choices.Add(Tr("Nie anuluj", "Do not cancel"), () =>
        {
            Turn.Chores.Remove(chore);
            Write(chore.Player, null, new(LogCode.IboNotDenied), []);
        });
    }

    // the marauders of a player take from an IBO's scale what they would take from somebody's stock
    private void MaraudedIbo(PlayerColor ibo)
    {
        var state = Ibo(ibo);
        if (++state.Marauded < 3)
        {
            Write(ibo, null, new(LogCode.IboMarauded, state.Marauded), []);
            return;
        }

        state.Marauded = 0;
        var slot = state.Scale.FindLastIndex(p => p is not null && p.Element != CityElement.Settlement);
        if (slot >= 0)
        {
            TakeFromScale(ibo, slot);
        }

        Write(ibo, null, new(LogCode.IboMaraudedBuilding), []);
    }
}
