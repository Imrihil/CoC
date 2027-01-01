namespace CoC.Game;

/// <summary>What the app carries out of an event card's text once the sign in its corner has been seen to.</summary>
public enum EventEffect
{
    GoodYear,
    GoodYearForAll,
    SharedYear,
    Famine,
    StorageFamine,
    Drought,
    Plague,
    Epidemic,
    BlackDeath,
    BabyBoom,
    Migration,
    CivilWar,
    LocalFlood,
    GreatFlood,
    Fire,
    Scholars,
    TradeRevival,
    Balance,
    ProsperousYear,
    Uprising,
    Anarchy,
    Revolution,
    Brutus,
    Reformation,
    Pandemic,
    Emissaries,
    Volcano,
    Earthquake,
    GreatEarthquake,
    Eclipse,
    TrojanHorse,
}

/// <summary>What an event asks somebody to point out.</summary>
public enum ChoreKind
{
    Boarding,
    GiveFood,
    Anger,
    LowerMood,
    LoseUnit,
    PlaceSettler,
    ChooseSettler,
    Tokens,
    ChooseCulture,
    Uprising,
    CivilWar,
    Fire,
    Volcano,
    Quake,
    RevolutionAction,
    RevolutionGovernment,
    Brutus,
    PassReform,
    ReformPlayer,
    ReformTemple,
    Pandemic,
    Explore,

    /// <summary>A region the explorers of a card may discover; no city comes with it.</summary>
    Expedition,
    ExploreCity,
    MakeHappy,
    RaiseTemple,
    RaiseBuilding,
    Exchange,
    Pact,
    OpenWonder,
    Foretell,
    Counter,
    Peek,
    Restore,
    Discards,
    DiscardedEvent,
    Recover,
    Lay,

    /// <summary>Whether to call off the free action of an IBO with a card.</summary>
    DenyIbo,
}

/// <summary>A choice an event card still waits for, and whose it is.</summary>
public sealed partial class Chore
{
    public PlayerColor Player { get; set; }
    public ChoreKind Kind { get; set; }

    /// <summary>The id of the card that asks; none where the choice comes from something else.</summary>
    public string Card { get; set; } = "";

    /// <summary>What asks, as the history names it: the card, a leader, a wonder or a rule.</summary>
    public LogText Source { get; set; } = LogText.Verbatim("");

    public int Left { get; set; } = 1;
    public int Done { get; set; }
    public int Amount { get; set; }

    /// <summary>Only cities next to the sea.</summary>
    public bool Coast { get; set; }

    /// <summary>The one city this is about.</summary>
    public HexCoord? Target { get; set; }

    public PlayerColor? Other { get; set; }

    /// <summary>The cities that have had theirs, and the players.</summary>
    public List<HexCoord> Fields { get; set; } = [];

    public List<PlayerColor> Given { get; set; } = [];

    /// <summary>The tile to be laid.</summary>
    public Laying? Laying { get; set; }
}

/// <summary>A card that lies in front of a player and is worth points at the end.</summary>
/// <param name="AsObjective">A card that says it counts as an objective, which a tie looks at.</param>
public sealed record Trophy(PlayerColor Player, string Id, decimal Points, bool AsObjective = false);

public sealed record Buried(PlayerColor Color, CityElement Element);

/// <summary>
/// The events. What a card does by itself is done at once; where somebody has to choose, the choices wait in a queue,
/// in the order the rules go round the table, and nothing else is done until they are made.
/// </summary>
public sealed partial class GameState
{
    private const int DriestYear = 3;
    private const int RichestTrade = 3;
    private const int PointsAnElement = 2;

    public Chore? Chore => Turn.Chores.FirstOrDefault();

    public IReadOnlyList<Trophy> Trophies => Turn.Trophies;

    /// <summary>Whose plague keeps those without sanitation from building.</summary>
    public PlayerColor? PlagueBy => Turn.Plague;

    /// <summary>Whether what the sign in the card's corner calls for on the map has been started.</summary>
    public bool SignSeenTo(Card card) =>
        card.Icon is not (EventSign.Barbarians or EventSign.March or EventSign.Pirates or EventSign.Barren)
        || Turn.Raided;

    /// <summary>Whether the card drawn may leave the table: its sign seen to, and nothing of it left to answer.</summary>
    public bool CanPutAway(Card drawn) => SignSeenTo(drawn) && !IsBusy;

    public bool CanResolveEvent(Card card) =>
        Phase == GamePhase.Play && card.Happens is not null && !SignOnly && Turn.EventDue is not null
        && Turn.Attempt is null && !IsBusy && SignSeenTo(card);

    /// <summary>Carries the card out for whoever drew it; the card leaves the table, so there is no way back.</summary>
    public bool ResolveEvent(Card card)
    {
        if (!CanResolveEvent(card))
        {
            return false;
        }

        var drawer = Turn.EventDue!.Value;
        Keep(() =>
        {
            EndMoving();
            Turn.EventDue = null;
            Write(drawer, null, new(LogCode.ResolvesEvent, CardText(card.Id, card.Name)), []);
            BeforeTheStorm();
            Happen(card, drawer);
            MoveOnChores();
            AfterTheStorm();
        });
        Seal();
        return true;
    }

    // as the rules have it for what touches everybody: from whoever drew the card on round the table
    /// <summary>The players in the order of turns, going round from the one named.</summary>
    public IEnumerable<PlayerColor> Clockwise(PlayerColor first)
    {
        var order = TurnOrder.ToList();
        var from = Math.Max(order.IndexOf(first), 0);
        return [.. order.Select((_, i) => order[(from + i) % order.Count])];
    }

    private void Happen(Card card, PlayerColor drawer)
    {
        var everybody = Clockwise(drawer).Where(player => !IsIbo(player)).ToList();
        if (IsIbo(drawer) && HappensOfAnIbos(card, drawer, everybody))
        {
            return;
        }

        switch (card.Happens)
        {
            case EventEffect.GoodYear:
                Grant(InStars(card), drawer, Resource.Food, card.Amount);
                break;

            case EventEffect.GoodYearForAll:
                foreach (var player in everybody)
                {
                    Grant(InStars(card), player, Resource.Food, card.Amount);
                }

                break;

            case EventEffect.SharedYear:
                Grant(InStars(card), drawer, Resource.Food, card.Amount);
                Ask(card, drawer, ChoreKind.GiveFood, card.Amount).Amount = card.Amount;
                break;

            case EventEffect.Famine:
                Starve(card, drawer, card.Amount);
                break;

            case EventEffect.StorageFamine:
                foreach (var player in everybody.Where(p => HasAdvance(p, Advance.Storage)))
                {
                    Starve(card, player, 1);
                }

                break;

            case EventEffect.Drought:
                Starve(card, drawer, Math.Min(DryFields(drawer), DriestYear), DryCities(drawer));
                break;

            case EventEffect.Plague:
                Turn.Plague = drawer;
                foreach (var player in everybody.Where(p => !Uses(p, Advance.Sanitation) && Cities(p).Count >= 2))
                {
                    Ask(card, player, ChoreKind.LowerMood, CatchesWorse(player) ? 2 : 1);
                }

                break;

            case EventEffect.Epidemic:
                foreach (var player in everybody.Where(p => !Uses(p, Advance.Sanitation) && UnitCount(p) >= 2))
                {
                    Ask(card, player, ChoreKind.LoseUnit, CatchesWorse(player) ? 2 : 1);
                }

                break;

            case EventEffect.BlackDeath:
                foreach (var player in everybody.Where(p => UnitCount(p, pirates: false) >= 4))
                {
                    // a cube on the card, and a point, for every unit lost
                    var lost = UnitCount(player, pirates: false) / 4 + (CatchesWorse(player) ? 1 : 0);
                    Ask(card, player, ChoreKind.LoseUnit, lost).Amount = 1;
                }

                break;

            case EventEffect.BabyBoom:
                Ask(card, drawer, ChoreKind.PlaceSettler);
                Ask(card, drawer, ChoreKind.ChooseSettler);
                break;

            case EventEffect.Migration:
                Ask(card, drawer, ChoreKind.ChooseSettler);
                Ask(card, drawer, ChoreKind.LowerMood);
                break;

            case EventEffect.CivilWar:
                Ask(card, drawer, ChoreKind.CivilWar);
                break;

            case EventEffect.LocalFlood:
                Ask(card, drawer, ChoreKind.LowerMood).Coast = true;
                break;

            case EventEffect.GreatFlood:
                foreach (var player in everybody)
                {
                    Ask(card, player, ChoreKind.LowerMood).Coast = true;
                }

                break;

            case EventEffect.Fire:
                if (CityHexes(drawer).Any(IsWoodland))
                {
                    Ask(card, drawer, ChoreKind.Fire);
                }
                else if (Amount(drawer, Resource.Wood) > 0)
                {
                    var stock = StockOf(drawer);
                    Pay(drawer, Resource.Wood);
                    Write(drawer, null, CardText(card.Id, card.Name), Changes(drawer, stock));
                }

                break;

            case EventEffect.Scholars:
                foreach (var player in everybody)
                {
                    var schools = CitiesWith(player, CityElement.Academy, CityElement.Observatory);
                    Grant(InStars(card), player, Resource.Ideas, player == drawer ? Math.Max(schools, 2) : schools);
                }

                break;

            case EventEffect.TradeRevival:
                foreach (var player in everybody)
                {
                    var markets = Math.Min(CitiesWith(player, CityElement.Port, CityElement.Market), RichestTrade);
                    Grant(InStars(card), player, Resource.Gold, player == drawer ? Math.Max(markets, 1) : markets);
                }

                break;

            case EventEffect.Balance:
                foreach (var player in everybody)
                {
                    var shrines = Math.Min(CitiesWith(player, CityElement.Temple, CityElement.Obelisk), 3);
                    var tokens = player == drawer ? Math.Max(shrines, 1) : shrines;
                    if (tokens > 0)
                    {
                        Ask(card, player, ChoreKind.Tokens, tokens);
                    }
                }

                break;

            case EventEffect.ProsperousYear:
                // the cities of an IBO are on the board to be counted against, though nothing comes to it
                var sizes = TurnOrder.ToDictionary(p => p, p => Cities(p).Count);
                var (most, fewest) = (sizes.Values.Max(), sizes.Values.Min());
                foreach (var player in everybody.Where(p => sizes[p] == fewest))
                {
                    Grant(InStars(card), player, Resource.Food, most == fewest ? 1 : most - fewest);
                }

                break;

            case EventEffect.Uprising:
                if (Tokens(drawer) > 0)
                {
                    Ask(card, drawer, ChoreKind.Uprising, 4);
                }

                break;

            case EventEffect.Anarchy:
                Anarchy(card, drawer);
                break;

            case EventEffect.Revolution:
                Ask(card, drawer, ChoreKind.RevolutionAction);
                if (Government(drawer) is not null)
                {
                    Ask(card, drawer, ChoreKind.RevolutionGovernment);
                }

                break;

            case EventEffect.Brutus:
                if (FindLeader(drawer) is { } at)
                {
                    TakeUnits(this[at], drawer, UnitType.Leader, 1);
                    Write(drawer, null, new(LogCode.LeaderDies, CardText(card.Id, card.Name)), []);
                    MournLeader(drawer);
                    if (LeadersOf(drawer).Count == 0 || LeadersDrawn(drawer).Count < Civilizations.LeadersEach)
                    {
                        Ask(card, drawer, ChoreKind.Brutus);
                    }
                }

                break;

            case EventEffect.Reformation:
                Ask(card, drawer, TemplesOf(drawer).Count > 0 ? ChoreKind.ReformPlayer : ChoreKind.PassReform);
                break;

            case EventEffect.Pandemic:
                foreach (var player in everybody.Where(p => !Uses(p, Advance.Sanitation) && Cities(p).Count >= 2))
                {
                    Ask(card, player, ChoreKind.Pandemic, Cities(player).Count / 2);
                }

                break;

            case EventEffect.Emissaries:
                Grant(InStars(card), drawer, Resource.Ideas, 1);
                Grant(InStars(card), drawer, Resource.CultureToken, 1);
                Ask(card, drawer, ChoreKind.ChooseCulture);
                LayWonder(drawer, CardText(card.Id, card.Name));
                break;

            case EventEffect.Eclipse:
                Turn.Eclipse = card.Id;
                Write(drawer, null, new(LogCode.WaitsForBattle, CardText(card.Id, card.Name)), []);
                break;

            case EventEffect.TrojanHorse:
                Turn.Trojan = card.Id;
                Write(drawer, null, new(LogCode.WaitsForAssault, CardText(card.Id, card.Name)), []);
                break;

            case EventEffect.Volcano:
                if (Cities(drawer).Count >= 4)
                {
                    Ask(card, drawer, ChoreKind.Volcano);
                }

                break;

            case EventEffect.Earthquake:
                if (Cities(drawer).Count >= 3)
                {
                    Ask(card, drawer, ChoreKind.Quake, 3);
                }

                break;

            case EventEffect.GreatEarthquake:
                foreach (var player in everybody.Where(p => Cities(p).Count >= 3))
                {
                    Ask(card, player, ChoreKind.Quake, 3);
                }

                break;
        }
    }

    // Of a card an IBO has turned over, what it tells the drawer to do is not done; what it gives to another player or
    // has a chosen one do comes to the players, who are those others. True where nothing else of the card is left.
    private bool HappensOfAnIbos(Card card, PlayerColor ibo, List<PlayerColor> players)
    {
        switch (card.Happens)
        {
            case EventEffect.SharedYear:
                for (var i = 0; i < players.Count; i++)
                {
                    var share = card.Amount / players.Count + (i < card.Amount % players.Count ? 1 : 0);
                    Grant(InStars(card), players[i], Resource.Food, share);
                }

                return true;

            case EventEffect.BabyBoom or EventEffect.Migration:
                foreach (var player in players.Where(CanTakeSettler).Take(1))
                {
                    Ask(card, player, ChoreKind.PlaceSettler);
                }

                return true;

            case EventEffect.Emissaries:
                foreach (var player in players.Take(1))
                {
                    Grant(InStars(card), player, Resource.CultureToken, 1);
                }

                // the wonder it lays on the table is there for anybody
                LayWonder(ibo, CardText(card.Id, card.Name));
                return true;

            case EventEffect.Reformation:
                if (TemplesOf(ibo).Count > 0)
                {
                    // the player it names takes one of its temples
                    foreach (var player in players.Take(1))
                    {
                        Ask(card, player, ChoreKind.ReformTemple).Other = ibo;
                    }
                }
                else
                {
                    // without one it hands the card to a player with temples, to be seen to as their own
                    foreach (var player in players.Where(p => TemplesOf(p).Count > 0).Take(1))
                    {
                        Ask(card, player, ChoreKind.ReformPlayer);
                    }
                }

                return true;

            case EventEffect.Fire:
                // the fire starts in one of its cities and spreads to the players' from there
                var woods = CityHexes(ibo).Where(IsWoodland).ToList();
                if (woods.Count > 0)
                {
                    Burn(Ask(card, ibo, ChoreKind.Fire), woods[IboDice.Next(woods.Count)].Coord);
                    _drew = true;
                }

                return true;

            case EventEffect.Anarchy or EventEffect.Brutus or EventEffect.Revolution:
                return true;

            default:
                return false;
        }
    }

    // what a great person does besides teaching
    private void GreatFollows(Card card, PlayerColor player)
    {
        switch (card.Effect)
        {
            case CardEffect.GreatExplorer:
                Ask(card, player, ChoreKind.Explore);
                break;
            case CardEffect.GreatArtist:
                Ask(card, player, ChoreKind.MakeHappy);
                break;
            case CardEffect.GreatProphet:
                Ask(card, player, ChoreKind.RaiseTemple);
                break;
            case CardEffect.GreatPhilosopher:
                Grant(InStars(card), player, Resource.Ideas, 2);
                break;
            case CardEffect.GreatScientist:
                Grant(InStars(card), player, Resource.Ideas, 1);
                Write(player, null, Drawn(player, CardText(card.Id, card.Name), CardKind.Action), []);
                break;
            case CardEffect.GreatPolitician:
                Write(player, null,
                    Drawn(player, CardText(card.Id, card.Name), CardKind.Action, CardKind.Action), []);
                break;
            case CardEffect.GreatCommander:
                Turn.FreeMarch = true;
                Write(player, null,
                    new(LogCode.Commander, CardText(card.Id, card.Name), CommanderValue), []);
                break;
            case CardEffect.GreatMerchant when Uses(player, Advance.TradeRoutes):
                UseTradeRoutes();
                break;
            case CardEffect.GreatEngineer:
                Ask(card, player, ChoreKind.RaiseBuilding);
                break;
            case CardEffect.GreatAthlete:
                Ask(card, player, ChoreKind.Exchange);
                break;
        }

        MoveOnChores();
    }

    // the regions next to one with a city of the player's that still hold fields nobody has seen
    private IEnumerable<(int Region, HexCoord City)> Unexplored(PlayerColor player)
    {
        var regions = FieldRegions;
        var cities = Cities(player);
        return _hexes
            .Where(hex => hex.IsField && hex.IsHidden)
            .Select(hex => regions.GetValueOrDefault(hex.Coord))
            .Distinct()
            .Select(region =>
            {
                var near = cities.Where(city => regions
                    .Where(r => r.Value == regions.GetValueOrDefault(city))
                    .Any(mine => mine.Key.Neighbours().Any(n => regions.GetValueOrDefault(n, -1) == region)))
                    .ToList();
                return (Region: region, Near: near);
            })
            .Where(found => found.Near.Count > 0)
            .Select(found => (found.Region, found.Near[0]));
    }

    // which way from one field another lies, as the map is drawn
    private static Heading Way(HexCoord from, IReadOnlyList<HexCoord> to)
    {
        static (double X, double Y) At(HexCoord c) => (c.Column + 0.5 * (c.Row % 2), c.Row * 0.866);

        var (x, y) = At(from);
        var dx = to.Average(c => At(c).X) - x;
        var dy = y - to.Average(c => At(c).Y);
        var turn = (int)Math.Round(Math.Atan2(dy, dx) / (Math.PI / 4));
        return (Heading)((turn + 8) % 8);
    }

    // puts the building up for its price without the city being activated
    private void RaiseByCard(Chore chore, HexCoord city, CityElement element, Resource token, Price price)
    {
        var player = chore.Player;
        var stock = StockOf(player);
        Pay(player, price);
        // a temple raised by a card uses the state religion up as one built does
        if (element == CityElement.Temple && player == Turn.Current && SparesTemple)
        {
            Turn.Used.Add(TurnPerk.StateReligion);
        }

        var note = Raised(city, element, token, null);
        Write(player, null, new(LogCode.TitleWhatWhere, TitleOf(chore), element, StoredCityName(city)),
            Changes(player, stock));
        if (note is not null)
        {
            Write(player, null, note, []);
        }
    }

    private Chore Ask(Card card, PlayerColor player, ChoreKind kind, int left = 1)

    {
        var chore = new Chore
        {
            Player = player, Kind = kind, Card = card.Id, Source = CardText(card.Id, card.Name), Left = left,
        };
        // nothing a card says is asked of an IBO
        if (!IsIbo(player))
        {
            Turn.Chores.Add(chore);
        }

        return chore;
    }

    // what follows from a choice comes before those still waiting
    private void Next(Chore from, PlayerColor player, ChoreKind kind, Action<Chore>? with = null)
    {
        var chore = new Chore { Player = player, Kind = kind, Card = from.Card, Source = from.Source };
        with?.Invoke(chore);
        Turn.Chores.Insert(0, chore);
    }

    private void Tick(Chore chore, int by = 1)
    {
        chore.Left -= by;
        chore.Done += by;
        if (chore.Left <= 0)
        {
            Turn.Chores.Remove(chore);
        }
    }

    // a card's name in italics, which is how the history finds the card to show
    private LogText InStars(Card card) => new(LogCode.Starred, CardText(card.Id, card.Name));

    // what asks for the choice, as the history names it: a card's in italics
    private static LogText TitleOf(Chore chore) =>
        chore.Card.Length == 0 ? chore.Source : new(LogCode.Starred, chore.Source);

    private void Grant(LogText why, PlayerColor player, Resource resource, int amount)
    {
        if (amount <= 0 || IsIbo(player))
        {
            return;
        }

        var stock = StockOf(player);
        Gain(player, resource, amount);
        ShedIdeas(player);
        Write(player, null, why, Changes(player, stock));
    }

    // food lost; who has not enough loses what there is and angers a city, and gold does not stand in for it
    private void Starve(Card card, PlayerColor player, int food, List<HexCoord>? only = null)
    {
        if (food <= 0 || IsIbo(player))
        {
            return;
        }

        if (Uses(player, Advance.Irrigation))
        {
            Write(player, null,
                new(LogCode.ShieldsFrom, CardText(card.Id, card.Name), Advance.Irrigation), []);
            return;
        }

        if (Has(player, CivPower.Aqueducts))
        {
            Write(player, null, new(LogCode.AqueductsShield, CardText(card.Id, card.Name)), []);
            return;
        }

        var lost = Math.Min(Amount(player, Resource.Food), food);
        var stock = StockOf(player);
        Pay(player, Resource.Food, lost);
        Write(player, null, CardText(card.Id, card.Name), Changes(player, stock));
        if (lost < food)
        {
            var anger = Ask(card, player, ChoreKind.Anger);
            anger.Fields.AddRange(only ?? []);
        }
    }

    private void Anarchy(Card card, PlayerColor player)
    {
        var taken = Enum.GetValues<Advance>()
            .Where(a => a.Group().IsGovernment() && HasAdvance(player, a))
            .ToList();
        if (taken.Count == 0)
        {
            return;
        }

        foreach (var advance in taken)
        {
            _advances.Remove((player, advance));
        }

        Turn.Anarchy[player] = card.Id;
        Turn.Overthrown[player] = [.. Turn.Overthrown.GetValueOrDefault(player, []), .. taken];
        AddTrophy(player, card.Id, taken.Count);
        ShedIdeas(player);
        Write(player, null, new(LogCode.Anarchy, CardText(card.Id, card.Name), taken.Count), []);
    }

    // trade and travel carry a sickness further
    private bool CatchesWorse(PlayerColor player) =>
        HasAdvance(player, Advance.Roads) || HasAdvance(player, Advance.Navigation)
        || HasAdvance(player, Advance.TradeRoutes);

    private int UnitCount(PlayerColor player, bool pirates = true) =>
        _hexes.Sum(h => h.Units.Where(u => u.Key.Color == player).Sum(u => u.Value)
                        + (pirates ? Followers(h, player) : 0));

    private int CitiesWith(PlayerColor player, CityElement one, CityElement other) =>
        CityHexes(player).Count(h => h.CityElements.ContainsKey(one) || h.CityElements.ContainsKey(other));

    private static bool IsWoodland(Hex hex) => hex.Terrain == Terrain.Forest && !hex.IsBarren;

    private bool IsCoastal(HexCoord field) =>
        field.Neighbours().Any(next => Contains(next) && this[next] is { Terrain: Terrain.Water, IsHidden: false });

    private int DryFields(PlayerColor player) =>
        _hexes.Count(hex => IsDry(hex) && hex.Coord.Neighbours().Where(Contains).Append(hex.Coord)
            .Any(c => this[c].CityOwner == player));

    private static bool IsDry(Hex hex) => hex.Terrain == Terrain.Wasteland || hex.IsBarren;

    // the cities standing on dry land or beside it
    private List<HexCoord> DryCities(PlayerColor player) =>
    [
        .. Cities(player).Where(city => city.Neighbours().Where(Contains).Append(city).Any(c => IsDry(this[c]))),
    ];

    private List<HexCoord> TemplesOf(PlayerColor player) =>
    [
        .. _hexes.Where(h => h.CityElements.TryGetValue(CityElement.Temple, out var owner) && owner == player)
            .Select(h => h.Coord),
    ];

    // the same as the history keeps it
    private object PlaceTag(HexCoord field) =>
        this[field].HasSettlement
            ? StoredCityName(field)
            : new LogText(LogCode.Field, this[field].Terrain, field.Column + 1, field.Row + 1);

    // a city by its name, any other field by where it lies
    public string Place(HexCoord field) =>
        this[field].HasSettlement
            ? CityName(field)
            : $"{Labels.Of(this[field].Terrain)} ({field.Column + 1}, {field.Row + 1})";

    private void AddTrophy(PlayerColor player, string id, decimal points, bool asObjective = false)
    {
        if (player == PlayerColor.Barbarians)
        {
            return;
        }

        var at = Turn.Trophies.FindIndex(t => t.Player == player && t.Id == id);
        if (at < 0)
        {
            Turn.Trophies.Add(new Trophy(player, id, points, asObjective));
        }
        else
        {
            Turn.Trophies[at] = Turn.Trophies[at] with { Points = Turn.Trophies[at].Points + points };
        }
    }

    // an action of this turn if one is left of it, else one of the next
    private void LoseAction(PlayerColor player)
    {
        if (player == Turn.Current && Turn.Stage == GameStage.Turns && Turn.Actions < ActionLimit)
        {
            Turn.Lost.Add(player);
        }
        else
        {
            Turn.Owing.Add(player);
        }
    }

    private void LowerCity(Chore chore, HexCoord city, Mood? to = null)
    {
        var hex = this[city];
        hex.Mood = to ?? (hex.Mood == Mood.Happy ? Mood.None : Mood.Angry);
        hex.Version++;
        var owner = hex.CityOwner ?? chore.Player;
        Write(owner, null, new(LogCode.LosesMood, TitleOf(chore), StoredCityName(city)), []);
    }

    // the fire spreads through the woods to other players' cities joined to this one by them
    private void Burn(Chore chore, HexCoord city)
    {
        var woods = new HashSet<HexCoord> { city };
        var open = new Queue<HexCoord>();
        open.Enqueue(city);
        while (open.TryDequeue(out var from))
        {
            foreach (var next in from.Neighbours().Where(n => Contains(n) && IsWoodland(this[n]) && woods.Add(n)))
            {
                open.Enqueue(next);
            }
        }

        foreach (var field in woods.Where(f => f != city))
        {
            var hex = this[field];
            if (hex.CityOwner is not { } owner || owner == chore.Player
                || owner == PlayerColor.Barbarians || IsIbo(owner))
            {
                continue;
            }

            Dishearten(chore, owner, field);
        }

        // last, so that whoever drew the card is asked first
        if (!IsIbo(chore.Player))
        {
            Dishearten(chore, chore.Player, city);
        }
    }

    // a city loses a level of its mood, unless its owner would rather pay with myths: then that is asked
    private void Dishearten(Chore chore, PlayerColor owner, HexCoord city)
    {
        if (this[city].Mood == Mood.Angry)
        {
            return;
        }

        if (Uses(owner, Advance.Myths) && Spendable(owner, Resource.MoodToken) > 0)
        {
            Next(chore, owner, ChoreKind.LowerMood, next => next.Target = city);
        }
        else
        {
            LowerCity(chore, city);
        }
    }

    // the city is gone with all that stands on its field; what stood there is worth points to whose it was
    private void Erupt(Chore chore, HexCoord city)
    {
        var hex = this[city];
        var name = StoredCityName(city);
        var before = Players.ToDictionary(p => p, WonderPoints);
        foreach (var (element, color) in hex.CityElements.ToList())
        {
            Turn.Buried.Add(new Buried(color, element));
            AddTrophy(color, chore.Card, PointsAnElement);
        }

        foreach (var (color, _) in hex.Units.Keys.Where(u => u.Type == UnitType.Leader).ToList())
        {
            MournLeader(color);
        }

        hex.MutableUnits.Clear();
        Perish(hex.Wonders);
        RememberPyramid(hex.Wonders);
        hex.Raze();
        KeepWonderPoints(chore, before);
        Write(chore.Player, null, new(LogCode.CityDestroyed, TitleOf(chore), name), []);
    }

    private void Shake(Chore chore, HexCoord city, CityElement? element, PlacedWonder? wonder)
    {
        var hex = this[city];
        var name = StoredCityName(city);
        var before = Players.ToDictionary(p => p, WonderPoints);
        if (element is { } gone)
        {
            Turn.Buried.Add(new Buried(hex.CityElements[gone], gone));
            AddTrophy(hex.CityElements[gone], chore.Card, PointsAnElement);
            hex.MutableCityElements.Remove(gone);
        }
        else
        {
            Perish([wonder!]);
            RememberPyramid([wonder!]);
            hex.MutableWonders.Remove(wonder!);
        }

        hex.Version++;
        KeepWonderPoints(chore, before);
        Write(chore.Player, null,
            new(LogCode.LostFromCity, TitleOf(chore), name, element is { } e ? e : wonder!.Type), []);
        if (!hex.HasSettlement)
        {
            hex.Mood = Mood.None;
            (hex.CityNumber, hex.CityFounder) = (0, null);
        }
        // a city made smaller loses a level of its mood, once however much it lost
        else if (!chore.Fields.Contains(city))
        {
            chore.Fields.Add(city);
            Dishearten(chore, chore.Player, city);
        }
    }

    // a wonder that is gone still counts as it did
    private void KeepWonderPoints(Chore chore, IReadOnlyDictionary<PlayerColor, int> before)
    {
        foreach (var player in Players)
        {
            if (before[player] - WonderPoints(player) is var lost and > 0)
            {
                AddTrophy(player, chore.Card, lost);
            }
        }
    }

    // every way of taking that many of them
    private static IEnumerable<List<Advance>> Picks(List<Advance> from, int count)
    {
        if (count <= 0)
        {
            yield return [];
            yield break;
        }

        for (var i = 0; i <= from.Count - count; i++)
        {
            foreach (var rest in Picks(from[(i + 1)..], count - 1))
            {
                yield return [from[i], .. rest];
            }
        }
    }
}
