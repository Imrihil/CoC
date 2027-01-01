namespace CoC.Game;

/// <summary>What the app can tell of itself that an objective has been met.</summary>
public enum ObjectiveGoal
{
    // met in the first step of the status phase

    /// <summary>Three food, three ore and three wood.</summary>
    WellSupplied,

    /// <summary>All four advances of economy.</summary>
    Merchant,

    /// <summary>Three trade routes.</summary>
    Trader,

    /// <summary>Two trade routes with ships.</summary>
    SeaRoutes,

    /// <summary>Three settlers far from one another and from the player's cities.</summary>
    Migration,

    /// <summary>More obelisks of one's own color on the map than any other player has.</summary>
    Legacy,

    /// <summary>Elephants in three armies.</summary>
    Ivory,

    /// <summary>Six cities.</summary>
    Civilisation,

    /// <summary>More cities with an academy than any other player has.</summary>
    Educated,

    /// <summary>More cities with a port than any other player has.</summary>
    CoastalCulture,

    /// <summary>Six advances or more, and more of them than any other player has.</summary>
    Developed,

    /// <summary>More cities with a temple than any other player has.</summary>
    Religious,

    /// <summary>All four advances of construction.</summary>
    CityArchitect,

    /// <summary>Four happy cities.</summary>
    Happy,

    /// <summary>All four advances of education.</summary>
    Enlightened,

    /// <summary>Two ships on the sea an enemy port leads to.</summary>
    Blockade,

    /// <summary>Four ships, or two more than any other player has.</summary>
    GreatFleet,

    /// <summary>Four military units more than any other player has.</summary>
    GreatArmy,

    /// <summary>More cities with a fortress than any other player has.</summary>
    Fortified,

    /// <summary>Military units in four cities.</summary>
    ArmyInReadiness,

    /// <summary>Buildings of four kinds, one's own in one's own cities.</summary>
    Diverse,

    /// <summary>All four advances of warfare.</summary>
    Militarized,

    /// <summary>More groups of advances held whole than any other player has.</summary>
    Focused,

    /// <summary>A city five fields or more from where the player started.</summary>
    Colony,

    /// <summary>Four military units on land next to cities of other players.</summary>
    Threat,

    /// <summary>All four advances of tradition.</summary>
    Culture,

    /// <summary>Cultural influence in two enemy cities.</summary>
    Consulates,

    /// <summary>All four advances of science.</summary>
    Science,

    /// <summary>A city of five elements.</summary>
    Citadel,

    /// <summary>All four advances of seafaring.</summary>
    Sailor,

    /// <summary>All four advances of one form of government; once a game.</summary>
    Government,

    /// <summary>Four cities with no other city next to them.</summary>
    Dominion,

    /// <summary>Twelve military units and ships.</summary>
    MilitaryMight,

    /// <summary>An advance in nine groups.</summary>
    Balanced,

    /// <summary>More buildings in enemy cities under one's influence than any other player has.</summary>
    Influential,

    /// <summary>Armies on three fields of land, away from one another's reach of one's cities.</summary>
    Outposts,

    /// <summary>More cities with an observatory than any other player has.</summary>
    Scientists,

    /// <summary>Cavalry in three armies.</summary>
    Horsemen,

    /// <summary>More cities with a market than any other player has.</summary>
    Commercial,

    /// <summary>A ship, an infantry, a cavalry, an elephant, a leader and a settler on the map.</summary>
    TacticalVariety,

    /// <summary>All four advances of the civilization, and a second leader.</summary>
    LongLived,

    /// <summary>The only one to have raised a wonder: in the game at once, or in the age at its end.</summary>
    Marvellous,

    // met in the status phase and paid for

    /// <summary>Five ideas, two of which are paid.</summary>
    Ideas,

    /// <summary>Five gold, two of which are paid.</summary>
    Rich,

    /// <summary>Five ore, two of which are paid.</summary>
    OreDeposits,

    /// <summary>Five wood, two of which are paid.</summary>
    Timber,

    /// <summary>Five food, two of which are paid.</summary>
    Granary,

    // met at once

    /// <summary>A player's city taken by an army that landed.</summary>
    SeaLanding,

    /// <summary>A settler or a ship of a player with trade routes beaten in a battle.</summary>
    Marauder,

    /// <summary>Two military units beaten in a battle somebody else started.</summary>
    Revolt,

    /// <summary>Four angry cities.</summary>
    Despotic,

    /// <summary>A battle the player started against an army, won with cavalry or elephants left.</summary>
    Trample,

    /// <summary>Two recruit actions in a turn, with the draft paying twice.</summary>
    Levy,

    /// <summary>A defended city of another player taken.</summary>
    Conqueror,

    /// <summary>Two battles in one's turn, one of them won at least.</summary>
    Warmonger,

    /// <summary>Three military units beaten in one battle.</summary>
    Warlord,

    /// <summary>A battle of six military units or more, won.</summary>
    GreatBattle,

    /// <summary>A battle against a player won with fewer units than theirs.</summary>
    AgainstTheOdds,

    /// <summary>A battle on land won against a stronger army or a player further in warfare.</summary>
    Bold,

    /// <summary>Two military units of a player beaten in a battle one started.</summary>
    Aggressor,

    /// <summary>A city of the barbarians with two units taken.</summary>
    Assimilator,

    /// <summary>A city founded five fields or more from where the player started.</summary>
    NewFounder,

    /// <summary>An army of three attacking a city of size five or with a wonder.</summary>
    Legend,

    /// <summary>A leader and two more units beaten, in a battle that was won.</summary>
    Regicide,

    /// <summary>A battle on land won by the leader's army, which had no more units than the enemy's.</summary>
    Commander,

    /// <summary>Two battles against pirates won in one turn.</summary>
    ClearTheSeas,
}

/// <summary>An objective met: whose it is, on which card, and which of the card's two.</summary>
public sealed record Achieved(PlayerColor Player, string Id, ObjectiveGoal Goal);

/// <summary>
/// The objectives, which the app settles by itself. Those of the status phase are settled in its first step, the
/// others as soon as they are met. In the status phase the player is asked where only one of two cards can be used:
/// two goals that exclude each other, or one goal two of their cards ask for. A card that has been used lies in front
/// of its owner: it is no longer in the hand and is never drawn again. The administration can give it back, or use
/// one by hand.
/// </summary>
public sealed partial class GameState
{
    public const int ObjectivePoints = 2;

    private const int AngryCities = 4;

    // how far from home a colony, or a new founder's city, lies
    private const int FarFromHome = 5;

    // what is paid comes last, so that a card with another goal met as well takes that one
    private static readonly ObjectiveGoal[] StandingGoals =
    [
        .. Enum.GetValues<ObjectiveGoal>().Where(goal => goal < ObjectiveGoal.SeaLanding),
    ];

    // only one of each pair in one status phase
    private static readonly ObjectiveGoal[][] Rivalries =
    [
        [ObjectiveGoal.Trader, ObjectiveGoal.SeaRoutes],
        [ObjectiveGoal.ArmyInReadiness, ObjectiveGoal.MilitaryMight],
    ];

    private static readonly Dictionary<ObjectiveGoal, Resource> PaidGoals = new()
    {
        [ObjectiveGoal.Ideas] = Resource.Ideas,
        [ObjectiveGoal.Rich] = Resource.Gold,
        [ObjectiveGoal.OreDeposits] = Resource.Ore,
        [ObjectiveGoal.Timber] = Resource.Wood,
        [ObjectiveGoal.Granary] = Resource.Food,
    };

    // what such a goal takes from the stores
    private const int GoalPrice = 2;

    public IReadOnlyList<Achieved> Achieved => Turn.Achieved;

    /// <summary>The ids no card can be drawn of: those in the hands and those lying in front of their owners.</summary>
    public IReadOnlyList<string> Held(Func<PlayerColor, IReadOnlyList<Card>> drawn) =>
    [
        .. Players.SelectMany(player => InHand(player, drawn(player))).Select(card => card.Id),
        .. Turn.Achieved.Select(done => done.Id),
        // nor are the event cards that still lie in front of somebody or on the table
        .. Turn.Trophies.Select(trophy => trophy.Id),
        .. Omens,
        // nor the wonders laid on the table for everybody, or the goals still being chosen from
        .. Turn.SharedWonders.Select(one => one.Card),
        .. Turn.Offered,
        // nor is the card of a wonder that stands, or of one that fell
        .. (Cards?.Deck ?? []).Where(card => card.Raises is { } wonder
                                             && (FindWonder(wonder) is not null || Turn.GoneWonders.Contains(wonder)))
            .Select(card => card.Id),
    ];

    /// <summary>The cards the current player has to choose between in the first step of the status phase.</summary>
    public IReadOnlyList<Card> ObjectiveChoices() =>
        InSummary(SummaryStep.Objectives) ? Contested(Turn.Current) : [];

    /// <summary>Whether the choice is of the card to use for a goal that two of them ask for.</summary>
    public bool ChoosesCard => ObjectiveChoices().Count > 0 && Rivalry(Turn.Current).Length == 1;

    // the goal of a choice card that taking it would complete
    private ObjectiveGoal ChoiceGoal(Card card) =>
        Rivalry(Turn.Current).First(rival => Has(card, rival) && Meets(Turn.Current, rival));

    /// <summary>The name of the half of a choice card that taking it would complete.</summary>
    public string ChoiceName(Card card) => HalfName(card, ChoiceGoal(card));

    /// <summary>Whether that half is the lower one.</summary>
    public bool ChoosesLower(Card card) => card.Goal != ChoiceGoal(card);

    private static string HalfName(Card card, ObjectiveGoal goal) =>
        card.Goal == goal ? card.Name : card.BottomName ?? card.Name;

    /// <summary>
    /// What to say of a half of the player's objective card that the status phase would find met, were it to come with
    /// nothing else changing. Null of one it would not, of one a battle or a turn gives at once, and outside the turns.
    /// </summary>
    public string? Awaiting(PlayerColor player, Card card, bool lower)
    {
        if (Phase != GamePhase.Play || Turn.Stage != GameStage.Turns || IsIbo(player) || card.Kind != CardKind.Objective
            || (lower ? card.BottomGoal : card.Goal) is not { } goal || !WouldStand(player, goal))
        {
            return null;
        }

        var said = PaidGoals.TryGetValue(goal, out var cost)
            ? Tr($"Spełnione teraz – w Fazie Podsumowania za {GoalPrice} × {Labels.Of(cost)}",
                $"Met now – in the Status Phase for {GoalPrice} × {Labels.Of(cost)}")
            : Tr("Spełnione teraz – czeka na Fazę Podsumowania", "Met now – waits for the Status Phase");
        if (Rivalries.FirstOrDefault(pair => pair.Contains(goal))?.First(other => other != goal) is { } rival
            && WouldStand(player, rival)
            && Objectives(player).FirstOrDefault(other => Has(other, rival)) is { } held)
        {
            said += Tr($"\nWyklucza się z celem „{HalfName(held, rival)}”: zaliczy się tylko jeden",
                $"\nRules out the objective “{HalfName(held, rival)}”: only one will count");
        }

        return said;
    }

    private bool WouldStand(PlayerColor player, ObjectiveGoal goal) =>
        StandingGoals.Contains(goal)
        // at once the whole game counts, in the status phase only the age
        && (goal == ObjectiveGoal.Marvellous ? OnlyBuilder(player, Turn.Age) : Meets(player, goal));

    /// <summary>
    /// The goals the current player meets that cost resources, asked about before they are paid for. A choice between
    /// two that exclude each other comes first.
    /// </summary>
    public IReadOnlyList<(Card Card, string Name, Resource Cost)> PaidOffers() =>
        InSummary(SummaryStep.Objectives) && Contested(Turn.Current).Count == 0
            ? [.. Offers(Turn.Current).Select(o => (o.Card, HalfName(o.Card, o.Goal), PaidGoals[o.Goal]))]
            : [];

    /// <summary>Takes the goal of the card for its price, or leaves it for a later status phase.</summary>
    public bool AnswerPaidGoal(string id, Resource cost, bool take)
    {
        if (!InSummary(SummaryStep.Objectives) || Contested(Turn.Current).Count > 0)
        {
            return false;
        }

        var player = Turn.Current;
        var offer = Offers(player).FirstOrDefault(o => o.Card.Id == id && PaidGoals[o.Goal] == cost);
        if (offer.Card is null)
        {
            return false;
        }

        Keep(() =>
        {
            if (take)
            {
                Record(player, offer.Card, offer.Goal);
            }
            else
            {
                Turn.Declined.Add(new Achieved(player, offer.Card.Id, offer.Goal));
            }

            if (!HasSummaryChoice())
            {
                NextInSummary();
            }
        });
        return true;
    }

    // the paid goals the player holds a card for, meets and has not turned down in this status phase
    private List<(Card Card, ObjectiveGoal Goal)> Offers(PlayerColor player) =>
    [
        .. from goal in PaidGoals.Keys
           where Meets(player, goal) && !RivalTaken(player, goal)
                 && !Turn.Declined.Any(no => no.Player == player && no.Goal == goal)
           let card = CardFor(player, goal)
           where card is not null && !KeptForRival(player, card, goal)
           select (card, goal),
    ];

    /// <summary>Which of the two that exclude each other the current player takes.</summary>
    public bool ChooseObjective(string id)
    {
        if (ObjectiveChoices().FirstOrDefault(card => card.Id == id) is not { } card)
        {
            return false;
        }

        var player = Turn.Current;
        var goal = ChoiceGoal(card);
        Keep(() =>
        {
            Record(player, card, goal);
            if (!HasSummaryChoice())
            {
                NextInSummary();
            }
        });
        return true;
    }

    // the first step of the status phase: whatever is met is taken, except where there is a choice to make or a price
    // to pay, which are left to the player unless the game is over and it no longer matters
    private void SettleStanding(bool last)
    {
        Turn.SummaryFrom = Turn.Achieved.Count;
        Turn.Declined.Clear();
        foreach (var player in TurnOrder.ToList())
        {
            // those with a choice in them come last: another goal may use up a card of one, and so decide it
            var choices = Choosable(player).ToList();
            var choosy = choices.Where(goals => goals.Length > 1 || Contest(player, goals).Count > 0)
                .SelectMany(goals => goals).ToHashSet();
            Achieve(player,
                [.. StandingGoals.Where(goal => !choosy.Contains(goal) && (last || !PaidGoals.ContainsKey(goal)))]);
            var open = last
                ? []
                : choices.Where(goals => Contest(player, goals).Count > 0).SelectMany(goals => goals).ToList();
            Achieve(player, [.. StandingGoals.Where(goal => choosy.Contains(goal) && !open.Contains(goal))]);
        }
    }

    // whether the pair of the goal has had its one in this status phase
    private bool RivalTaken(PlayerColor player, ObjectiveGoal goal) =>
        Rivalries.FirstOrDefault(pair => pair.Contains(goal)) is { } pair
        && Turn.Achieved.Skip(Turn.SummaryFrom).Any(done => done.Player == player && pair.Contains(done.Goal));

    // what only one card can take in a status phase: two goals that exclude each other, or one that two of the
    // player's cards ask for
    private IEnumerable<ObjectiveGoal[]> Choosable(PlayerColor player) =>
        Rivalries.Concat(Objectives(player)
            .SelectMany(card => new[] { card.Goal, card.BottomGoal }.OfType<ObjectiveGoal>().Distinct())
            .GroupBy(goal => goal)
            .Where(held => held.Count() > 1 && StandingGoals.Contains(held.Key) && !PaidGoals.ContainsKey(held.Key)
                           && !Rivalries.Any(pair => pair.Contains(held.Key)))
            .Select(held => new[] { held.Key }));

    // the first of them the player still has a choice within
    private ObjectiveGoal[] Rivalry(PlayerColor player) =>
        Choosable(player).First(goals => Contest(player, goals).Count > 0);

    // the cards to choose between: those of both rivals, when the player holds and meets both, or those of the one
    // goal that would each give up something else
    private List<Card> Contest(PlayerColor player, ObjectiveGoal[] goals)
    {
        if (Turn.Achieved.Skip(Turn.SummaryFrom).Any(done => done.Player == player && goals.Contains(done.Goal)))
        {
            return [];
        }

        var cards = Objectives(player)
            .Where(card => goals.Any(goal => Has(card, goal) && Meets(player, goal)))
            .ToList();
        if (goals is [var one])
        {
            // a card whose other half is met as well is left for that one
            var spare = cards.Where(card => !(Other(card, one) is { } other && StandingGoals.Contains(other)
                                              && Meets(player, other))).ToList();
            var open = spare.Count > 0 ? spare : cards;
            return open.Select(card => Other(card, one)).Distinct().Count() > 1 ? open : [];
        }

        var met = goals.Count(goal => cards.Any(card => Has(card, goal) && Meets(player, goal)));
        return cards.Count > 1 && met > 1 ? cards : [];
    }

    private List<Card> Contested(PlayerColor player) =>
        Choosable(player).Select(goals => Contest(player, goals)).FirstOrDefault(cards => cards.Count > 0) ?? [];

    private static ObjectiveGoal? Other(Card card, ObjectiveGoal goal) =>
        card.Goal == goal ? card.BottomGoal : card.Goal;

    // takes the goals that are met and have a card for them, one card to a goal
    private void Achieve(PlayerColor player, IReadOnlyList<ObjectiveGoal> goals)
    {
        foreach (var goal in goals)
        {
            if (RivalTaken(player, goal)
                || CardFor(player, goal) is not { } card
                || !Meets(player, goal)
                || (PaidGoals.ContainsKey(goal) && KeptForRival(player, card, goal)))
            {
                continue;
            }

            Record(player, card, goal);
        }
    }

    // of the cards with the goal, one whose other half is not met goes first: that half stays for a card to take
    private Card? CardFor(PlayerColor player, ObjectiveGoal goal) =>
        Objectives(player)
            .Where(card => Has(card, goal))
            .OrderBy(card => (card.Goal == goal ? card.BottomGoal : card.Goal) is { } other
                             && StandingGoals.Contains(other) && Meets(player, other))
            .FirstOrDefault();

    // a card whose other half is met too, and costs nothing, is kept for that one, unless another card of the
    // player's answers its rival: then both can be had
    private bool KeptForRival(PlayerColor player, Card card, ObjectiveGoal paid) =>
        (card.Goal == paid ? card.BottomGoal : card.Goal) is { } free
        && Rivalries.FirstOrDefault(pair => pair.Contains(free)) is { } pair
        && !RivalTaken(player, free) && Meets(player, free)
        && !pair.Any(rival => rival != free && Meets(player, rival)
                              && Objectives(player).Any(other => other.Id != card.Id && Has(other, rival)));

    // what stands on the table is looked at when a goal is; what happens in a battle is given by the battle
    internal bool Meets(PlayerColor player, ObjectiveGoal goal) => goal switch
    {
        ObjectiveGoal.WellSupplied => Amount(player, Resource.Food) >= 3 && Amount(player, Resource.Ore) >= 3
                                      && Amount(player, Resource.Wood) >= 3,
        ObjectiveGoal.Merchant => HasGroup(player, AdvanceGroup.Economy),
        ObjectiveGoal.Trader => Uses(player, Advance.TradeRoutes) && Routes(player).All >= 3,
        ObjectiveGoal.SeaRoutes => Uses(player, Advance.TradeRoutes) && ShipRoutes(player) >= 2,
        ObjectiveGoal.Migration => HasMigrated(player),
        ObjectiveGoal.Legacy => Players.All(other => other == player || Obelisks(player) > Obelisks(other)),
        // an army stands on land; elephants aboard ships are being carried
        ObjectiveGoal.Ivory => ArmiesWith(player, UnitType.Elephant) >= 3,
        ObjectiveGoal.Civilisation => CityHexes(player).Count() >= 6,
        ObjectiveGoal.Educated => Most(player, other => CitiesWith(other, CityElement.Academy)),
        ObjectiveGoal.CoastalCulture => Most(player, other => CitiesWith(other, CityElement.Port)),
        ObjectiveGoal.Developed => AdvanceCount(player) >= 6 && Most(player, AdvanceCount),
        ObjectiveGoal.Religious => Most(player, other => CitiesWith(other, CityElement.Temple)),
        ObjectiveGoal.CityArchitect => HasGroup(player, AdvanceGroup.Construction),
        ObjectiveGoal.Happy => CityHexes(player).Count(city => city.Mood == Mood.Happy) >= 4,
        ObjectiveGoal.Enlightened => HasGroup(player, AdvanceGroup.Education),
        ObjectiveGoal.Blockade => Blockades(player),
        ObjectiveGoal.GreatFleet => OnMap(player, UnitType.Ship) >= 4
                                    || Ahead(player, other => OnMap(other, UnitType.Ship), 2),
        ObjectiveGoal.GreatArmy => Ahead(player, MilitaryOnMap, 4),
        ObjectiveGoal.Fortified => Most(player, other => CitiesWith(other, CityElement.Fortress)),
        ObjectiveGoal.ArmyInReadiness => CityHexes(player).Count(city => Army(city, player) > 0) >= 4,
        ObjectiveGoal.Diverse => CityHexes(player)
            .SelectMany(city => city.CityElements.Where(e => e.Key != CityElement.Settlement && e.Value == player))
            .Select(e => e.Key).Distinct().Count() >= 4,
        ObjectiveGoal.Militarized => HasGroup(player, AdvanceGroup.Warfare),
        ObjectiveGoal.Focused => Most(player, WholeGroups),
        ObjectiveGoal.Colony => Turn.Homes.TryGetValue(player, out var home)
                                && CityHexes(player).Any(city => Steps(home, city.Coord) >= FarFromHome)
                                && !Turn.Founders.Contains(new AgeMark(player, Turn.Age)),
        ObjectiveGoal.Threat => Threatening(player) >= 4,
        ObjectiveGoal.Culture => HasGroup(player, AdvanceGroup.Culture),
        ObjectiveGoal.Consulates => _hexes.Count(hex => IsEnemyCity(hex, player) && InfluencedBuildings(hex, player) > 0)
                                    >= 2,
        ObjectiveGoal.Science => HasGroup(player, AdvanceGroup.Science),
        ObjectiveGoal.Citadel => CityHexes(player).Any(city => city.SlotsTaken >= 4),
        ObjectiveGoal.Sailor => HasGroup(player, AdvanceGroup.Seafaring),
        ObjectiveGoal.Government =>
            (HasGroup(player, AdvanceGroup.Democracy) || HasGroup(player, AdvanceGroup.Autocracy)
                                                      || HasGroup(player, AdvanceGroup.Theocracy))
            && !Turn.Achieved.Any(done => done.Player == player && done.Goal == ObjectiveGoal.Government),
        ObjectiveGoal.Dominion => CityHexes(player)
            .Count(city => !city.Coord.Neighbours().Any(next => Contains(next) && this[next].HasSettlement)) >= 4,
        ObjectiveGoal.MilitaryMight => MilitaryOnMap(player) + OnMap(player, UnitType.Ship) >= 12,
        ObjectiveGoal.Balanced =>
            Enum.GetValues<AdvanceGroup>().Count(group => group.All().Any(a => HasAdvance(player, a))) >= 9,
        ObjectiveGoal.Influential => Most(player, other => _hexes
            .Where(hex => IsEnemyCity(hex, other)).Sum(hex => InfluencedBuildings(hex, other))),
        ObjectiveGoal.Outposts => HasOutposts(player),
        ObjectiveGoal.Scientists => Most(player, other => CitiesWith(other, CityElement.Observatory)),
        ObjectiveGoal.Horsemen => ArmiesWith(player, UnitType.Cavalry) >= 3,
        ObjectiveGoal.Commercial => Most(player, other => CitiesWith(other, CityElement.Market)),
        ObjectiveGoal.TacticalVariety => Enum.GetValues<UnitType>().All(type => OnMap(player, type) > 0),
        ObjectiveGoal.LongLived => CivilizationOf(player) is { } civilization
                                   && civilization.Advances().All(a => Has(player, a.Power))
                                   && Turn.Leaders.TryGetValue(player, out var leaders) && leaders.Count >= 2,
        // in the status phase the age counts, at once the whole game
        ObjectiveGoal.Marvellous => OnlyBuilder(player, Turn.Stage == GameStage.Turns ? null : Turn.Age),
        ObjectiveGoal.Ideas or ObjectiveGoal.Rich or ObjectiveGoal.OreDeposits or ObjectiveGoal.Timber
            or ObjectiveGoal.Granary => Amount(player, PaidGoals[goal]) >= 5,
        ObjectiveGoal.Despotic => CityHexes(player).Count(city => city.Mood == Mood.Angry) >= AngryCities,
        ObjectiveGoal.Levy => player == Turn.Current && Turn.Recruits >= 2 && Turn.Drafts >= 2,
        ObjectiveGoal.Warmonger => player == Turn.Current
                                   && Turn.Fights.Where(f => !f.Pirates).Select(f => f.Field).Distinct().Count() >= 2
                                   && Turn.Fights.Any(f => !f.Pirates && f.Won),
        ObjectiveGoal.ClearTheSeas => player == Turn.Current && Turn.Fights.Count(f => f.Pirates && f.Won) >= 2,
        _ => true,
    };

    // strictly more than every other player, and something at all
    private bool Most(PlayerColor player, Func<PlayerColor, int> count) => Ahead(player, count, 1);

    private bool Ahead(PlayerColor player, Func<PlayerColor, int> count, int by) =>
        Players.Where(other => other != player).Select(count).DefaultIfEmpty(0).Max() + by <= count(player);

    private int CitiesWith(PlayerColor player, CityElement element) =>
        CityHexes(player).Count(city => city.CityElements.ContainsKey(element));

    private int AdvanceCount(PlayerColor player) =>
        Enum.GetValues<Advance>().Count(advance => HasAdvance(player, advance));

    private bool HasGroup(PlayerColor player, AdvanceGroup group) =>
        group.All().All(advance => HasAdvance(player, advance));

    private int WholeGroups(PlayerColor player) =>
        Enum.GetValues<AdvanceGroup>().Count(group => HasGroup(player, group));

    private int MilitaryOnMap(PlayerColor player) => _hexes.Sum(hex => Army(hex, player));

    private int ArmiesWith(PlayerColor player, UnitType type) =>
        _hexes.Count(hex => hex.IsLand && hex.Units.ContainsKey((player, type)));

    private bool IsEnemyCity(Hex hex, PlayerColor player) =>
        hex.CityOwner is { } owner && owner != player;

    // the buildings of the color in somebody else's city are there by its cultural influence
    private static int InfluencedBuildings(Hex hex, PlayerColor player) =>
        hex.CityElements.Count(e => e.Key != CityElement.Settlement && e.Value == player);

    private bool Blockades(PlayerColor player) =>
        _hexes.Where(hex => IsEnemyCity(hex, player) && hex.CityElements.ContainsKey(CityElement.Port)
                            && hex.CityOwner != PlayerColor.Barbarians)
            .Any(hex => PortSea(hex.Coord) is { } sea
                        && this[sea].Units.GetValueOrDefault((player, UnitType.Ship)) >= 2);

    // military units on land next to a city of another player
    private int Threatening(PlayerColor player) =>
        _hexes.Where(hex => hex.IsLand && hex.Coord.Neighbours().Any(next =>
                Contains(next) && IsEnemyCity(this[next], player)
                               && this[next].CityOwner != PlayerColor.Barbarians))
            .Sum(hex => Army(hex, player));

    // armies on three fields that neither lie next to a city of one's own nor hold one
    private bool HasOutposts(PlayerColor player)
    {
        var cities = CityHexes(player).Select(city => city.Coord).ToList();
        return _hexes.Count(hex => hex.IsLand && Army(hex, player) > 0
                                   && cities.All(city => Steps(hex.Coord, city) >= 2)) >= 3;
    }

    private bool OnlyBuilder(PlayerColor player, int? age)
    {
        var raised = Turn.Raised.Where(mark => age is null || mark.Age == age).ToList();
        return raised.Count > 0 && raised.All(mark => mark.Player == player)
               && (age is not null || _hexes.SelectMany(hex => hex.Wonders)
                   .All(wonder => (wonder.Builder ?? wonder.Color) == player));
    }

    private int Obelisks(PlayerColor player) =>
        _hexes.Count(hex => hex.CityElements.TryGetValue(CityElement.Obelisk, out var owner) && owner == player);

    // three settlers, each two fields or more from the other two and from every city of their own
    private bool HasMigrated(PlayerColor player)
    {
        var cities = CityHexes(player).Select(city => city.Coord).ToList();
        var far = _hexes
            .Where(hex => hex.Units.ContainsKey((player, UnitType.Settler))
                          && cities.All(city => Steps(hex.Coord, city) >= 2))
            .Select(hex => hex.Coord)
            .ToList();
        return far.Any(a => far.Any(b => Steps(a, b) >= 2 && far.Any(c => Steps(a, c) >= 2 && Steps(b, c) >= 2)));
    }

    // what is met at once, whenever something on the table has changed
    private void SettleAtOnce()
    {
        if (Phase != GamePhase.Play || Cards is null)
        {
            return;
        }

        foreach (var player in TurnOrder.ToList())
        {
            // once: a second card of the same name asks for something else
            if (Meets(player, ObjectiveGoal.Despotic)
                && !Turn.Achieved.Any(done => done.Player == player && done.Goal == ObjectiveGoal.Despotic))
            {
                Achieve(player, [ObjectiveGoal.Despotic]);
            }
        }

        if (Turn.Stage == GameStage.Turns && Turn.Raised.Count > 0)
        {
            Achieve(Turn.Current, [ObjectiveGoal.Marvellous]);
        }
    }

    /// <summary>Why a half of a card in the player's hand cannot be taken by hand; null when it can.</summary>
    public string? WhyNotComplete(PlayerColor player, Card card, bool lower) =>
        (lower ? card.BottomGoal : card.Goal) is { } goal && PaidGoals.TryGetValue(goal, out var cost)
            && Amount(player, cost) < GoalPrice
                ? Tr($"Za mało: kosztuje {GoalPrice} × {Labels.Of(cost)}",
                    $"Not enough: it costs {GoalPrice} × {Labels.Of(cost)}")
                : null;

    /// <summary>
    /// From the administration: the player has met that half of a card in their hand, whatever the table says.
    /// </summary>
    public bool CompleteObjective(PlayerColor player, string id, bool lower)
    {
        if (Phase != GamePhase.Play || Objectives(player).FirstOrDefault(card => card.Id == id) is not { } card
            || (lower ? card.BottomGoal : card.Goal) is not { } goal || WhyNotComplete(player, card, lower) is not null)
        {
            return false;
        }

        Correct(() => Record(player, card, goal));
        return true;
    }

    /// <summary>
    /// From the administration: a used objective card goes back into the hand, and its points and its price with it.
    /// </summary>
    public bool ReturnObjective(PlayerColor player, string id)
    {
        var at = Turn.Achieved.FindIndex(done => done.Player == player && done.Id == id);
        if (Phase != GamePhase.Play || at < 0)
        {
            return false;
        }

        Correct(() =>
        {
            var done = Turn.Achieved[at];
            var stock = StockOf(player);
            Turn.Achieved.RemoveAt(at);
            if (at < Turn.SummaryFrom)
            {
                Turn.SummaryFrom--;
            }

            if (PaidGoals.TryGetValue(done.Goal, out var cost))
            {
                Gain(player, cost, GoalPrice);
            }

            var name = HandOf(player).FirstOrDefault(card => card.Id == id) is { } card
                ? HalfName(card, done.Goal)
                : id;
            Write(player, null, new(LogCode.BackInHand, CardText(id, name), ObjectivePoints), Changes(player, stock));
        });
        return true;
    }

    // a correction can be taken back, and nothing is settled on top of it but a status phase left with no question
    private void Correct(Action change)
    {
        var step = Now();
        Act(() =>
        {
            _drew = false;
            change();
            if (InSummary(SummaryStep.Objectives) && !HasSummaryChoice())
            {
                NextInSummary();
            }

            Remember(step, gaveAway: _drew);
        }, step);
    }

    // what a new city brings, however it came to be founded
    private void Founded(PlayerColor player, HexCoord city)
    {
        FoundInGold(player, city);
        if (Has(player, CivPower.Stelae))
        {
            Offer(player, new(LogCode.StelaeFounding), new ResourceChange(Resource.CultureToken, 1),
                new ResourceChange(Resource.Ideas, 1));
        }

        SettleFounding(player, city);
    }

    // a city the player has just founded
    private void SettleFounding(PlayerColor player, HexCoord city)
    {
        if (Turn.Homes.TryGetValue(player, out var home) && Steps(home, city) >= FarFromHome
            && Objectives(player).Any(card => Has(card, ObjectiveGoal.NewFounder)))
        {
            Turn.Founders.Add(new AgeMark(player, Turn.Age));
            Achieve(player, [ObjectiveGoal.NewFounder]);
        }
    }

    // what a battle that is over has met; settlersLost tells whose settlers went with their army
    private void SettleBattle(Battle battle, bool? attackerWon, IReadOnlyCollection<PlayerColor> settlersLost,
        Outcome outcome)
    {
        foreach (var attacking in new[] { true, false })
        {
            var (side, other) = (battle.Side(attacking), battle.Side(!attacking));
            if (side.Color == PlayerColor.Barbarians)
            {
                continue;
            }

            var won = attackerWon == attacking;
            var rival = other.Color != PlayerColor.Barbarians;
            var land = !battle.Naval;
            var here = Army(this[battle.Field], side.Color);

            // two battles of one's turn are looked at together
            if (side.Color == Turn.Current && (land || (!rival && won)))
            {
                Turn.Fights.Add(new Fight(battle.Field, Pirates: !land, won));
            }

            List<ObjectiveGoal> met = [];
            var beaten = battle.Naval ? other.Fallen > 0 : settlersLost.Contains(other.Color);
            if (beaten && rival && HasAdvance(other.Color, Advance.TradeRoutes))
            {
                met.Add(ObjectiveGoal.Marauder);
            }

            // on land only military units fall; at sea it is ships, which are not
            if (!attacking && land && other.Fallen >= 2)
            {
                met.Add(ObjectiveGoal.Revolt);
            }

            if (attacking && outcome.TakenFromSea)
            {
                met.Add(ObjectiveGoal.SeaLanding);
            }

            if (attacking && won && land && battle.Defended
                && (this[battle.Field].Units.ContainsKey((side.Color, UnitType.Cavalry))
                    || this[battle.Field].Units.ContainsKey((side.Color, UnitType.Elephant))))
            {
                met.Add(ObjectiveGoal.Trample);
            }

            if (attacking && outcome.Conquered)
            {
                met.Add(ObjectiveGoal.Conqueror);
            }

            if (attacking && outcome.Assimilated)
            {
                met.Add(ObjectiveGoal.Assimilator);
            }

            if (attacking && land && outcome.GreatTarget && side.Strength >= 3)
            {
                met.Add(ObjectiveGoal.Legend);
            }

            if (land && other.Fallen >= 3)
            {
                met.Add(ObjectiveGoal.Warlord);
            }

            if (won && land && side.Strength + other.Strength >= 6)
            {
                met.Add(ObjectiveGoal.GreatBattle);
            }

            if (won && rival && side.Strength < other.Strength)
            {
                met.Add(ObjectiveGoal.AgainstTheOdds);
            }

            if (won && land && (other.Strength > side.Strength || (rival && Warfare(other.Color) > Warfare(side.Color))))
            {
                met.Add(ObjectiveGoal.Bold);
            }

            if (attacking && land && rival && other.Fallen >= 2)
            {
                met.Add(ObjectiveGoal.Aggressor);
            }

            // the leader is one of the fallen on land; at sea it went down with a ship
            if (won && other.Led && FindLeader(other.Color) is null && other.Fallen >= (land ? 3 : 2))
            {
                met.Add(ObjectiveGoal.Regicide);
            }

            if (won && land && side.Led && side.Strength <= other.Strength && here > 0)
            {
                met.Add(ObjectiveGoal.Commander);
            }

            if (met.Count > 0)
            {
                Achieve(side.Color, met);
            }

            if (side.Color == Turn.Current)
            {
                Achieve(side.Color, [ObjectiveGoal.Warmonger, ObjectiveGoal.ClearTheSeas]);
            }
        }

        int Warfare(PlayerColor color) => AdvanceGroup.Warfare.All().Count(a => HasAdvance(color, a));
    }

    // an army that came off its ships into another player's city and holds it now
    private bool IsTakenFromSea(Battle battle, bool? attackerWon) =>
        attackerWon == true && !battle.Naval && battle.From is { } from && !this[from].IsLand
        && battle.Attacker.Color != PlayerColor.Barbarians
        && this[battle.Field].CityOwner is { } owner
        && owner != battle.Attacker.Color && owner != PlayerColor.Barbarians;

    // what the battle means for the city it was fought at, told before the city changes hands
    private Outcome Judge(Battle battle, bool? attackerWon)
    {
        var hex = this[battle.Field];
        if (battle.Naval || hex.CityOwner is not { } owner
            || owner == battle.Attacker.Color)
        {
            return new Outcome(false, false, false, false);
        }

        var captured = attackerWon == true && battle.Attacker.Color != PlayerColor.Barbarians;
        var defended = battle.Defended || hex.CityElements.ContainsKey(CityElement.Fortress);
        return new Outcome(
            IsTakenFromSea(battle, attackerWon),
            captured && owner != PlayerColor.Barbarians && defended,
            captured && owner == PlayerColor.Barbarians && battle.Defender.Strength >= 2,
            hex.SlotsTaken >= 4 || hex.Wonders.Count > 0);
    }

    private sealed record Outcome(bool TakenFromSea, bool Conquered, bool Assimilated, bool GreatTarget);

    private IEnumerable<Card> Objectives(PlayerColor player) =>
        HandOf(player).Where(card => card.Kind == CardKind.Objective);

    private static bool Has(Card card, ObjectiveGoal goal) => card.Goal == goal || card.BottomGoal == goal;

    private void Record(PlayerColor player, Card card, ObjectiveGoal goal)
    {
        var stock = StockOf(player);
        if (PaidGoals.TryGetValue(goal, out var cost))
        {
            _stock[(player, cost)] = Amount(player, cost) - GoalPrice;
        }

        Turn.Achieved.Add(new Achieved(player, card.Id, goal));
        // two cards have this one: the second needs two battles of its own
        if (goal == ObjectiveGoal.Warmonger)
        {
            Turn.Fights.RemoveAll(fight => !fight.Pirates);
        }

        Write(player, null, new(LogCode.Realizes, CardText(card.Id, HalfName(card, goal)), ObjectivePoints),
            Changes(player, stock));
    }
}
