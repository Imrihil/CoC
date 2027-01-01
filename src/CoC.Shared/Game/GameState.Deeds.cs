namespace CoC.Game;

/// <summary>What a civilization or a leader lets a player do at the press of a button.</summary>
public enum Deed
{
    CaptiveForMood,
    CaptiveForCulture,
    Sacrifice,
    Calendar,
    Offering,
    Spawn,
    DrawCards,
    Proconsul,
    Claim,
    Inspire,
}

/// <summary>
/// The buttons of the civilizations: what is done at once, and what the leader in a city can do there. What asks for
/// a field to be pointed out is an <see cref="Errand"/>.
/// </summary>
public sealed partial class GameState
{
    /// <summary>The city of their own that this leader of the current player's stands in.</summary>
    public HexCoord? SeatOf(Leader leader) =>
        Phase == GamePhase.Play && LeaderOnMap(Turn.Current) == leader && FindLeader(Turn.Current) is { } at
        && IsOwnCity(at)
            ? at
            : null;

    /// <summary>Whether the button can be pressed only once a turn.</summary>
    public static bool OncePerTurn(Deed deed) => deed is Deed.Offering or Deed.Spawn;

    /// <summary>Whether what is done by pointing out a field can be done only once a turn.</summary>
    public static bool OncePerTurn(Errand errand) => errand is Errand.Push or Errand.Fleet;

    /// <summary>What the current player has a button for, whether or not it can be pressed now.</summary>
    public IReadOnlyList<Deed> Deeds =>
        Phase != GamePhase.Play || (Turn.Stage != GameStage.Turns && !EventInSummary)
            ? []
            : [.. Enum.GetValues<Deed>().Where(deed => Offers(deed) && (!EventInSummary || AnswersEvent(deed)))];

    // the free advance of the status phase can bring an event, which is answered there and then
    private bool EventInSummary => Turn.Stage == GameStage.Summary && Turn.EventDue == Turn.Current;

    // the sacrifice answers a drawn event, and a captive gives the token that keeps one
    private static bool AnswersEvent(Deed deed) =>
        deed is Deed.Sacrifice or Deed.CaptiveForMood or Deed.CaptiveForCulture;

    private bool Offers(Deed deed) => deed switch
    {
        Deed.CaptiveForMood or Deed.CaptiveForCulture =>
            Has(Turn.Current, CivPower.HumanSacrifice) && Amount(Turn.Current, Resource.Captive) > 0,
        // once the barbarians or pirates of the card are under way it is too late to call it off
        Deed.Sacrifice => Has(Turn.Current, CivPower.HumanSacrifice) && Turn.EventDue == Turn.Current && !Turn.Raided,
        Deed.Calendar => Has(Turn.Current, CivPower.Calendar),
        Deed.Offering => SeatOf(Leader.Cleopatra) is not null,
        Deed.Spawn => Has(Turn.Current, CivPower.TribalAllies),
        Deed.DrawCards => SeatOf(Leader.Augustus) is not null,
        // Caesar has just taken the city he is in
        Deed.Proconsul => Turn.Conquest is { } taken && SeatOf(Leader.Caesar) == taken,
        // Eric claims from a ship
        Deed.Claim => LeaderOnMap(Turn.Current) == Leader.Eric && FindLeader(Turn.Current) is { } at
                      && !this[at].IsLand,
        Deed.Inspire => SeatOf(Leader.Alexander) is not null,
        _ => false,
    };

    public TurnRefusal CheckDeed(Deed deed)
    {
        if (!Offers(deed))
        {
            return TurnRefusal.NeedsAdvance;
        }

        var takesAction = deed is Deed.Spawn or Deed.DrawCards or Deed.Claim;
        if (CheckAct(extra: !takesAction, atEvent: AnswersEvent(deed)) is var act && act != TurnRefusal.None)
        {
            return act;
        }

        var culture = CultureToSpend > 0 ? TurnRefusal.None : TurnRefusal.CannotAfford;
        if (deed == Deed.Inspire)
        {
            return Turn.Inspired ? TurnRefusal.AlreadyUsed
                : CheckActivate(SeatOf(Leader.Alexander)!.Value, free: true) is var seat && seat != TurnRefusal.None
                    ? seat
                : !HoldsActionCard() ? TurnRefusal.NoCard
                : culture;
        }

        // to look costs nothing
        if (deed == Deed.Calendar && Cards is not null)
        {
            return TurnRefusal.None;
        }

        return deed switch
        {
            Deed.Sacrifice when Amount(Turn.Current, Resource.Captive) < 1 => TurnRefusal.CannotAfford,
            Deed.Calendar => culture,
            // one marker to a region
            Deed.Claim when Turn.ClaimSites.Any(site => RegionOf(site) == RegionOf(FindLeader(Turn.Current)!.Value)) =>
                TurnRefusal.RegionClaimed,
            Deed.Claim => culture,
            Deed.Offering => Turn.Used.Contains(TurnPerk.Offering) ? TurnRefusal.AlreadyUsed : culture,
            Deed.Spawn when Turn.Used.Contains(TurnPerk.Spawn) => TurnRefusal.AlreadyUsed,
            Deed.Spawn when SitesFor(Turn.Current).Count == 0 && Cities(PlayerColor.Barbarians).Count == 0 =>
                TurnRefusal.NoPieceLeft,
            Deed.DrawCards => CheckActivate(SeatOf(Leader.Augustus)!.Value) is var city && city != TurnRefusal.None
                ? city
                : culture,
            Deed.Proconsul when Amount(Turn.Current, Resource.Gold) < 1 => TurnRefusal.CannotAfford,
            Deed.Proconsul when !HasPieceLeft(Turn.Current, UnitType.Infantry) => TurnRefusal.NoPieceLeft,
            Deed.Proconsul when !HasRoom(Turn.Conquest!.Value, Turn.Current, UnitType.Infantry) => TurnRefusal.ArmyFull,
            _ => TurnRefusal.None,
        };
    }

    // something done on the side: no action, and what is being moved stays in hand
    private void Aside(LogText text, Action change) =>
        Keep(() =>
        {
            var player = Turn.Current;
            var stock = StockOf(player);
            change();
            Write(player, null, text, Changes(player, stock), extra: true);
        });

    public bool Perform(Deed deed)
    {
        if (CheckDeed(deed) != TurnRefusal.None)
        {
            return false;
        }

        var player = Turn.Current;
        var captive = new Dictionary<Resource, int> { [Resource.Captive] = 1 };
        switch (deed)
        {
            case Deed.CaptiveForMood or Deed.CaptiveForCulture:
                Aside(new(LogCode.CaptiveExchanged), () =>
                {
                    Pay(player, captive);
                    Gain(player, deed == Deed.CaptiveForMood ? Resource.MoodToken : Resource.CultureToken);
                });
                break;

            case Deed.Sacrifice:
                // the event stays due, and another card is drawn for it, recorded after what called the first off
                Keep(() =>
                {
                    var stock = StockOf(player);
                    Pay(player, captive);
                    if (Math.Min(Turn.EventGold, Amount(player, Resource.Gold)) is var back and > 0)
                    {
                        Spend(player, Resource.Gold, back);
                    }

                    Write(player, null, new(LogCode.HumanSacrifice), Changes(player, stock), extra: true);
                    stock = StockOf(player);
                    var drawn = DrawEvent(player);
                    Write(player, null, drawn, Changes(player, stock));
                });
                break;

            case Deed.Calendar:
                return LookAhead();

            case Deed.Inspire:
                ActInCity(SeatOf(Leader.Alexander)!.Value, new(LogCode.AlexanderCard), () =>
                {
                    PayCulture(1);
                    Turn.Inspired = true;
                    return null;
                }, free: true);
                break;

            case Deed.Offering:
                Aside(new(LogCode.CleopatraOffering, StoredCityName(SeatOf(Leader.Cleopatra)!.Value)), () =>
                {
                    PayCulture(1);
                    Mark(TurnPerk.Offering);
                    Turn.Offerings.Add(SeatOf(Leader.Cleopatra)!.Value);
                });
                break;

            case Deed.Spawn:
                Act(new(LogCode.TribalSpawn), () =>
                {
                    Mark(TurnPerk.Spawn);
                    Turn.Raid = new Raid { Player = player, Step = RaidStep.Settle };
                    MoveOnRaid();
                    return null;
                });
                break;

            case Deed.DrawCards:
                ActInCity(SeatOf(Leader.Augustus)!.Value, new(LogCode.AugustusCards), () =>
                {
                    PayCulture(1);
                    CardKind[] kinds = [CardKind.Action, CardKind.Objective];
                    var drawn = LogText.List(LogCode.Semicolons,
                        kinds.Select(kind => Drawn(player, new LogText(LogCode.Augustus), kind)));
                    Turn.Discards.AddRange(kinds);
                    return new(LogCode.DiscardOneOfEach, drawn);
                });
                break;

            case Deed.Proconsul:
                var city = Turn.Conquest!.Value;
                Aside(new(LogCode.CaesarInfantry, StoredCityName(city)), () =>
                {
                    Pay(player, Resource.Gold);
                    PutUnits(this[city], player, UnitType.Infantry, 1);
                    Turn.Conquest = null;
                });
                break;

            case Deed.Claim:
                Act(new(LogCode.EricClaim), () =>
                {
                    PayCulture(1);
                    Turn.Claims.Add(player);
                    Turn.ClaimSites.Add(FindLeader(player)!.Value);
                    return null;
                });
                break;
        }

        return true;
    }

    // ----- Caesar: a civic improvement in his city, on the side -----

    public TurnRefusal CheckDecree(int levels)
    {
        if (SeatOf(Leader.Caesar) is not { } city)
        {
            return TurnRefusal.NeedsAdvance;
        }

        if (CheckActivate(city, free: true) is var activate && activate != TurnRefusal.None)
        {
            return activate;
        }

        return levels < 1 || levels > MoodSteps(city) ? TurnRefusal.TooMany
            : CanPay(Turn.Current, HappinessPrice(new Dictionary<HexCoord, int> { [city] = levels }))
                ? TurnRefusal.None
                : TurnRefusal.CannotAfford;
    }

    public bool Decree(int levels)
    {
        if (CheckDecree(levels) != TurnRefusal.None)
        {
            return false;
        }

        var player = Turn.Current;
        var city = SeatOf(Leader.Caesar)!.Value;
        var price = HappinessPrice(new Dictionary<HexCoord, int> { [city] = levels });
        ActFree(new(LogCode.CaesarDecree, StoredCityName(city)), () =>
        {
            Pay(player, price);
            Activate(city);
            Cheer(city, levels);
        });
        return true;
    }

    // ----- Cyrus: tokens for the regions with cities -----

    /// <summary>
    /// How many tokens Cyrus would gather: one for each region with a city of his, at most the size of the city he
    /// is in; none when he is in none.
    /// </summary>
    public int CyrusReach => SeatOf(Leader.Cyrus) is { } city
        ? Math.Min(this[city].CitySize, CityRegions(Turn.Current).Count)
        : 0;

    public TurnRefusal CheckGather() =>
        SeatOf(Leader.Cyrus) is { } city ? CheckActivate(city) : TurnRefusal.NeedsAdvance;

    public bool Gather(Resource token)
    {
        if (!token.IsToken() || CheckGather() != TurnRefusal.None)
        {
            return false;
        }

        var player = Turn.Current;
        var tokens = CyrusReach;
        ActInCity(SeatOf(Leader.Cyrus)!.Value, new(LogCode.Cyrus, tokens, token), () =>
        {
            Gain(player, token, tokens);
            return null;
        });
        return true;
    }

    // ----- Suiko: what was won over in her city comes back -----

    /// <summary>The pieces in her city that are under somebody else's influence; obelisks are not to be reverted.</summary>
    public IReadOnlyList<CityElement> Reversions =>
        SeatOf(Leader.Suiko) is not { } city
            ? []
            :
            [
                .. this[city].CityElements
                    .Where(e => e.Value != Turn.Current
                                && e.Key is not (CityElement.Obelisk or CityElement.Settlement)
                                && !(e.Key == CityElement.Port && Has(e.Value, CivPower.CityIndependence)))
                    .Select(e => e.Key)
                    .Order(),
            ];

    // with a state religion it takes no action
    private bool RevertsFreely => Uses(Turn.Current, Advance.StateReligion);

    public TurnRefusal CheckRevert(CityElement element) =>
        !Reversions.Contains(element) ? TurnRefusal.NoTarget
        : CheckAct(extra: RevertsFreely) is var act && act != TurnRefusal.None ? act
        : CultureToSpend < 1 ? TurnRefusal.CannotAfford
        : HasPieceLeft(Turn.Current, element) ? TurnRefusal.None
        : TurnRefusal.NoPieceLeft;

    public bool Revert(CityElement element)
    {
        if (CheckRevert(element) != TurnRefusal.None)
        {
            return false;
        }

        var player = Turn.Current;
        var city = SeatOf(Leader.Suiko)!.Value;
        LogText text = new(LogCode.SuikoReverts, element, StoredCityName(city));

        void Return()
        {
            PayCulture(1);
            this[city].MutableCityElements[element] = player;
            this[city].Version++;
        }

        if (RevertsFreely)
        {
            ActFree(text, Return);
        }
        else
        {
            Act(text, () =>
            {
                Return();
                return null;
            });
        }

        return true;
    }

    // ----- Wak Chanil: a building of a captured city for another -----

    /// <summary>The city just taken where Wak Chanil may put one building up in place of another.</summary>
    public HexCoord? Rebuildable =>
        Turn.Conquest is { } city && IsOwnCity(city) && IsWith(city, Turn.Current, Leader.WakChanil) ? city : null;

    public IReadOnlyList<CityElement> RebuildRemovals =>
        Rebuildable is not { } city
            ? []
            :
            [
                .. this[city].CityElements
                    .Where(e => e.Value == Turn.Current && e.Key != CityElement.Settlement)
                    .Select(e => e.Key)
                    .Order(),
            ];

    public IReadOnlyList<CityElement> RebuildAdditions(CityElement removed) =>
        Rebuildable is not { } city || !RebuildRemovals.Contains(removed)
        || (Turn.Plague is not null && !Uses(Turn.Current, Advance.Sanitation))
            ? []
            :
            [
                .. Enum.GetValues<CityElement>()
                    .Where(e => e != removed && e != CityElement.Settlement && !this[city].CityElements.ContainsKey(e)
                                && (e != CityElement.Port || SeasNextTo(city).Count > 0)
                                && (e.Requirement() is not { } needed || Uses(Turn.Current, needed))
                                && HasPieceLeft(Turn.Current, e)),
            ];

    public bool Rebuild(CityElement removed, CityElement added, Resource templeToken = Resource.MoodToken)
    {
        if (!RebuildAdditions(removed).Contains(added) || !templeToken.IsToken()
            || CheckAct(extra: true) != TurnRefusal.None)
        {
            return false;
        }

        var player = Turn.Current;
        var city = Rebuildable!.Value;
        ActFree(new(LogCode.WakChanil, removed, added, StoredCityName(city)), () =>
        {
            var hex = this[city];
            hex.MutableCityElements.Remove(removed);
            if (Raised(city, added, templeToken, null) is { } note)
            {
                Write(player, null, note, []);
            }

            Turn.Conquest = null;
        });
        return true;
    }

    // ----- what a leader lets a city do for no action -----

    /// <summary>
    /// What the leader in the city asks for letting it build for no action: tokens of Darius, captives of Ahuitzotl.
    /// Null when nobody there does.
    /// </summary>
    public Price? RoyalFee(HexCoord city, CityTask task) =>
        !IsOwnCity(city) ? null
        : task switch
        {
            CityTask.Build when IsWith(city, Turn.Current, Leader.Darius) => TokenPrice(Resource.CultureToken, 2),
            CityTask.Build when IsWith(city, Turn.Current, Leader.Ahuitzotl) => Price.Of(2, Resource.Captive),
            // the daniny of Acamapichtli, from a city that is not too big
            CityTask.Collect when IsWith(city, Turn.Current, Leader.Acamapichtli) && this[city].CitySize <= TributeSize =>
                TokenPrice(Resource.MoodToken, 2),
            _ => null,
        };

    private const int TributeSize = 3;

    // whether the fee can be had besides what the thing itself costs, and whether it was not had already
    private TurnRefusal CheckRoyal(HexCoord city, CityTask task, IReadOnlyDictionary<Resource, int> spent) =>
        RoyalFee(city, task) is not { } fee ? TurnRefusal.NeedsAdvance
        : Turn.Used.Contains(TurnPerk.Royal) ? TurnRefusal.AlreadyUsed
        : fee.Suggest(r => Amount(Turn.Current, r) - spent.GetValueOrDefault(r)) is null ? TurnRefusal.CannotAfford
        : TurnRefusal.None;

    private void PayRoyal(Price fee)
    {
        Pay(Turn.Current, fee);
        Mark(TurnPerk.Royal);
    }

    // ----- Chinese boxers: settlers into infantry and back, once a turn -----

    /// <summary>The fields where the current player's boxers have somebody to exchange.</summary>
    public IReadOnlyList<HexCoord> BoxerFields =>
        Phase != GamePhase.Play || Turn.Stage != GameStage.Turns || !Has(Turn.Current, CivPower.Boxers)
            ? []
            :
            [
                .. _hexes.Where(h => h.Units.ContainsKey((Turn.Current, UnitType.Settler))
                                     || h.Units.ContainsKey((Turn.Current, UnitType.Infantry)))
                    .Select(h => h.Coord),
            ];

    public TurnRefusal CheckExchange(IReadOnlyList<Exchange> exchanges)
    {
        var player = Turn.Current;
        if (!Has(player, CivPower.Boxers))
        {
            return TurnRefusal.NeedsAdvance;
        }

        if (CheckAct() is var act && act != TurnRefusal.None)
        {
            return act;
        }

        if (Turn.Used.Contains(TurnPerk.Boxers))
        {
            return TurnRefusal.AlreadyUsed;
        }

        if (exchanges.Count == 0 || exchanges.All(e => e is { Settlers: 0, Infantry: 0 }))
        {
            return TurnRefusal.NothingChosen;
        }

        if (exchanges.Select(e => e.Field).Distinct().Count() != exchanges.Count)
        {
            return TurnRefusal.NoUnits;
        }

        foreach (var (field, turned, back) in exchanges)
        {
            if (!Contains(field))
            {
                return TurnRefusal.NoUnits;
            }

            var hex = this[field];
            var settlers = hex.Units.GetValueOrDefault((player, UnitType.Settler));
            var infantry = hex.Units.GetValueOrDefault((player, UnitType.Infantry));
            if (turned < 0 || back < 0 || turned > settlers || back > infantry)
            {
                return TurnRefusal.NoUnits;
            }

            if (settlers - turned + back > SettlerLimit)
            {
                return TurnRefusal.SettlersFull;
            }

            var limit = ArmyCap(player, hex.Units.ContainsKey((player, UnitType.Leader)));
            // a field takes no larger army with pieces without number either
            if (Army(hex, player) - back + turned > limit)
            {
                return TurnRefusal.ArmyFull;
            }
        }

        // one settler to arms and one infantryman to settle, wherever they stand
        if (exchanges.Sum(e => e.Settlers) > 1 || exchanges.Sum(e => e.Infantry) > 1)
        {
            return TurnRefusal.TooMany;
        }

        var more = exchanges.Sum(e => e.Settlers - e.Infantry);
        return (more > 0 && BoxLacks(player, UnitType.Infantry, more))
               || (more < 0 && BoxLacks(player, UnitType.Settler, -more))
            ? TurnRefusal.NoPieceLeft
            : TurnRefusal.None;
    }

    public bool Exchange(IReadOnlyList<Exchange> exchanges)
    {
        if (CheckExchange(exchanges) != TurnRefusal.None)
        {
            return false;
        }

        var player = Turn.Current;
        var made = exchanges.Where(e => e is not { Settlers: 0, Infantry: 0 }).ToList();
        var (armed, disarmed) = (made.Sum(e => e.Settlers), made.Sum(e => e.Infantry));
        var parts = new[]
        {
            armed > 0 ? new LogText(LogCode.BoxersArmed, armed) : null,
            disarmed > 0 ? new LogText(LogCode.BoxersDisarmed, disarmed) : null,
        };
        Act(new(LogCode.Boxers, LogText.List(LogCode.Commas, parts.OfType<LogText>())), () =>
        {
            Mark(TurnPerk.Boxers);
            foreach (var (field, turned, back) in made)
            {
                var hex = this[field];
                TakeUnits(hex, player, UnitType.Settler, turned);
                TakeUnits(hex, player, UnitType.Infantry, back);
                PutUnits(hex, player, UnitType.Infantry, turned);
                PutUnits(hex, player, UnitType.Settler, back);

                // what held them back holds them still
                foreach (var held in new[] { Turn.Tired, Turn.Wooded, Turn.OnPlains })
                {
                    var armedNow = Math.Min(turned, CountAt(held, field, UnitType.Settler));
                    var freedNow = Math.Min(back, CountAt(held, field, UnitType.Infantry));
                    Drop(held, field, UnitType.Settler, armedNow);
                    Drop(held, field, UnitType.Infantry, freedNow);
                    if (armedNow > 0)
                    {
                        held.Add(new UnitsAt(field, UnitType.Infantry, armedNow));
                    }

                    if (freedNow > 0)
                    {
                        held.Add(new UnitsAt(field, UnitType.Settler, freedNow));
                    }
                }
            }

            return null;
        });
        return true;
    }
}
