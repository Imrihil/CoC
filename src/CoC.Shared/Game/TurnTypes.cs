using System.Text.Json.Serialization;

namespace CoC.Game;

/// <summary>Where a game being played is: in the turns of an age, between two ages, or finished.</summary>
public enum GameStage
{
    Turns,
    Summary,
    Over,
}

/// <summary>What victory points are for: the kinds the rules list, in their order, and what some players add.</summary>
public enum ScoreKind
{
    Settlements,
    Advances,
    Objectives,
    Wonders,
    Events,

    /// <summary>Enemy leaders killed.</summary>
    Leaders,

    Runestones,
    Captives,
    Druids,

    /// <summary>What a player's own leader is worth: fields claimed, a city far from home, seas sailed.</summary>
    Abilities,
}

/// <summary>The steps of the summary between ages that ask something of a player, in their order.</summary>
public enum SummaryStep
{
    /// <summary>Choosing between objectives that exclude each other; the step is there only when somebody has to.</summary>
    Objectives,

    FreeAdvance,

    /// <summary>The second free advance of the short game.</summary>
    SecondAdvance,
    RazeCity,
    Government,
    FirstPlayer,
}

/// <summary>What a turn allows only once.</summary>
public enum TurnPerk
{
    Husbandry,
    PublicEducation,
    StateReligion,
    Priesthood,
    FreeEducation,

    /// <summary>Some city has collected this turn.</summary>
    Collected,
    FreeEconomy,
    Taxes,
    Arts,
    Theatre,
    Bartering,
    AbsolutePower,
    ForcedLabor,
    Statue,
    AztecGold,
    Poetry,
    Ballcourts,
    Ashoka,
    Offering,
    Spawn,
    Push,
    Fleet,
    Royal,
    Shogunate,
    Boxers,

    /// <summary>A card played on the side thanks to the shogunate.</summary>
    ShogunateCard,
    Pottery,
    Polis,
}

/// <summary>Why something cannot be done in a turn.</summary>
public enum TurnRefusal
{
    None,
    NotNow,

    // a rival may cancel the card, so it is announced before it is played
    Unannounced,
    NoActionsLeft,

    // an exchange offered waits for its answer
    OfferPending,
    RollPending,
    AlreadyOwned,
    GovernmentChange,
    AdvanceClosed,
    CannotAfford,
    WrongPayment,
    NotYourCity,
    CityTired,
    AngryCity,
    NothingChosen,
    PickPiece,

    /// <summary>A leader is ordered and the player has yet to say which.</summary>
    PickLeader,
    TooMany,
    WrongField,
    NoSettler,
    BadSite,
    CityThere,
    EnemyThere,
    NoPieceLeft,
    CannotBuild,
    NoSea,
    NeedsPort,
    NeedsMarket,
    NeedsAdvance,
    ArmyFull,
    SettlersFull,
    NoLeaderLeft,
    NoRoomOnShips,
    NoUnits,
    NeedsTactics,
    BattlePending,
    RaidPending,
    Plague,
    OtherField,
    NeedsArmy,
    Wooded,
    GardensShield,
    TooFar,
    AlreadySucceeded,
    OwnCityOnly,
    NoTarget,
    Guarded,
    AlreadyUsed,
    RegionClaimed,
    OnlyCollect,
    OverLimit,
    NoAngryCity,
    NoRoads,
    CityCrowded,
    TradePending,
    NoEnemyCards,
    CityStays,
    Harried,
    NoVictory,
    AllHappy,
    NoAcademy,
    NoCard,
    CardsNeedTactics,
    CardsBarred,
    CardSpent,
    AttackerOnly,
    DefenderOnly,
    CityOnly,
    Truce,
    NotAtStart,
    NoOneToChoose,
    NoConquest,
    AlreadyAnswered,
    CardFoiled,
    NothingToCopy,
    NowhereToRetreat,
    LandOnly,
    NotHappy,
    WonderBuilt,
    ReservedForIbo,
    NothingThere,
    CityTooBig,
    LighthouseNeedsPort,
    NoSecondStudy,
    NotLent,
    NotDogma,
    NotYourTurn,
    NotYourBattle,
    CardsRevealed,
    NoActionCards,
    DefenderDecided,
    CardAlreadyPlayed,
    NoOreLeft,
    NoWoodLeft,
    BarbariansStand,
    NowhereBack,
    OreWontFit,
    GoldWontFit,
    NothingToInfluence,
    NothingToCheer,
}

/// <summary>How much of something an entry of the log gave or took.</summary>
public sealed record ResourceChange(Resource Resource, int By);

/// <summary>
/// A line of the game's log. A main action has its number in the turn; what only happens, as an event, has none.
/// </summary>
public sealed record LogEntry(
    int Age,
    int Round,
    PlayerColor Player,
    int? Number,
    // saved under the name the sentence had when it was saved whole
    [property: JsonPropertyName("text")] LogText Says,
    List<ResourceChange> Changes,
    bool Summary = false,
    bool Extra = false,
    // the event card a line of its drawing names: several cards go by one name and say different things
    string? Card = null,
    // what the history says when the line is pointed at: how the steps of an IBO came about
    [property: JsonPropertyName("note")] LogText? Why = null)
{
    [JsonIgnore]
    public string Text => LogPolish.Of(Says);

    [JsonIgnore]
    public string? Note => Why is null ? null : LogPolish.Of(Why);
}

/// <summary>How often a city was activated this turn, and whether once while angry.</summary>
public sealed record CityUse(HexCoord City, int Times, bool Angry);

/// <summary>How many settlers of a field the boxers arm, and how many of its infantry settle down.</summary>
public sealed record Exchange(HexCoord Field, int Settlers, int Infantry);

/// <summary>Some units of one type on one field.</summary>
public sealed record UnitsAt(HexCoord Field, UnitType Type, int Count);

/// <summary>A way some settlers have taken, one group of those that step out of the cities.</summary>
public sealed record Trek(HexCoord From, HexCoord To);

/// <summary>A die thrown for cultural influence, short of success and waiting to be paid up or let go.</summary>
public sealed record InfluenceAttempt(
    HexCoord From, HexCoord Target, CityElement Element, int Roll, int? Entry = null, bool Reroll = false,
    UnitType? Unit = null, PlayerColor Owner = PlayerColor.Barbarians, bool Delight = false);

/// <summary>A battle of the turn: where, whether against pirates, and whether it was won.</summary>
public sealed record Fight(HexCoord Field, bool Pirates, bool Won);

/// <summary>A city as it stood before an event, so that what the event took can be given back.</summary>
public sealed record Storm(PlayerColor Player, HexCoord City, Mood Mood, List<UnitsAt> Units);

/// <summary>Something a player did, in an age.</summary>
public sealed record AgeMark(PlayerColor Player, int Age);

/// <summary>The great architect lying in front of a player, with the culture left on his card.</summary>
public sealed record Architect(PlayerColor Player, string Card, int Tokens);

/// <summary>The great diplomat in front of a player: whoever of the two attacks the other pays for it.</summary>
public sealed record Pact(PlayerColor Player, PlayerColor With, string Card);

/// <summary>The wonder card the emissaries put on the table, kept out of the hand it was drawn into.</summary>
public sealed record OpenWonder(PlayerColor Holder, string Card);

/// <summary>An objective card the oracle dealt, waiting for its player's next draw of one.</summary>
public sealed record Foretold(PlayerColor Holder, PlayerColor? For, string Card);

/// <summary>A culture token the druids left under a settlement of the barbarians, worth a point to whom it is.</summary>
public sealed record DruidToken(HexCoord Field, PlayerColor Color);

/// <summary>What a raid of barbarians or pirates is waiting for.</summary>
public enum RaidStep
{
    /// <summary>A field for a new settlement of the barbarians.</summary>
    Settle,

    /// <summary>Cities of the barbarians that get one more unit.</summary>
    Reinforce,

    /// <summary>Barbarian armies that have yet to march.</summary>
    March,

    /// <summary>Pirate ships to take off the map, for there are not enough left to place.</summary>
    Recall,

    /// <summary>Sea fields for the pirate ships.</summary>
    Sail,

    /// <summary>Players next to pirates who have yet to give them something.</summary>
    Tribute,

    /// <summary>A field next to a city of whoever drew the card, to lie waste from now on.</summary>
    Barren,
}

/// <summary>What an event card has set going; saved with the turn.</summary>
public sealed record Marched(HexCoord Field, UnitType Type, int Count);

public sealed partial class Raid
{
    /// <summary>Who drew the card: the barbarians and pirates come for their cities.</summary>
    public PlayerColor Player { get; set; }

    public RaidStep Step { get; set; }

    /// <summary>Armies still to march, or cities still to get a unit.</summary>
    public List<HexCoord> Fields { get; set; } = [];

    /// <summary>Units or pirate ships still to be placed.</summary>
    public int Count { get; set; }

    /// <summary>The settlement is all there is: it came of a march with no army to march.</summary>
    public bool SettleOnly { get; set; }

    /// <summary>Sulla's player has said whether the armies near him may march.</summary>
    public bool SullaAsked { get; set; }

    public List<PlayerColor> Payers { get; set; } = [];

    /// <summary>The one who drew the card has paid to say where the barbarians march.</summary>
    public bool Steered { get; set; }

    /// <summary>They will not, where only steering could move any army.</summary>
    public bool Declined { get; set; }

    /// <summary>A march the player pays for with the card of mercenaries, army by army.</summary>
    public bool Hired { get; set; }

    /// <summary>Hired units that came to an army still to march: they stay where they are.</summary>
    public List<Marched> Arrived { get; set; } = [];

    /// <summary>The barbarian cities hired armies have left.</summary>
    public List<HexCoord> Left { get; set; } = [];
}

/// <summary>Everything about whose turn it is and what has happened in it; saved with the game as it stands.</summary>
public sealed partial class TurnState
{
    public int Age { get; set; } = 1;
    public int Round { get; set; } = 1;
    public GameStage Stage { get; set; }
    public PlayerColor First { get; set; }

    /// <summary>Whose turn it is, or in the summary whose step.</summary>
    public PlayerColor Current { get; set; }

    public SummaryStep Step { get; set; }

    /// <summary>The summary waits for an event before it goes to the next player.</summary>
    public bool SummaryHeld { get; set; }

    /// <summary>Wonders that fell: their cards are out of the game.</summary>
    public List<Wonder> GoneWonders { get; set; } = [];

    /// <summary>Who built the great pyramids an event brought down.</summary>
    public PlayerColor? FallenPyramid { get; set; }

    /// <summary>The kinds of cards the current player still has to throw one of away, for what was drawn.</summary>
    public List<CardKind> Discards { get; set; } = [];
    public int Actions { get; set; }

    /// <summary>Actions the player has this turn on top of the three.</summary>
    public int ExtraActions { get; set; }

    /// <summary>Who has an event card to draw and resolve.</summary>
    public PlayerColor? EventDue { get; set; }

    /// <summary>
    /// Who has said they will not keep the card of the event, as "color/card": asked for only where two devices play
    /// the game, as at one screen it is said aloud.
    /// </summary>
    public List<string> Passed { get; set; } = [];

    /// <summary>The cubes left on each player's event track; a player not listed has all of them.</summary>
    public Dictionary<PlayerColor, int> Cubes { get; set; } = [];

    public List<CityUse> Cities { get; set; } = [];
    public List<TurnPerk> Used { get; set; } = [];

    /// <summary>Groups moved in the move action under way; none when there is no such action.</summary>
    public int Moves { get; set; }

    /// <summary>The line of the history the move action under way is told in: a march has no number to find it by.</summary>
    public int? MoveEntry { get; set; }

    /// <summary>Units that have moved in the move action under way.</summary>
    public List<UnitsAt> Moved { get; set; } = [];

    /// <summary>The pirate ships that have sailed with a group of the move action under way.</summary>
    public List<UnitsAt> Corsairs { get; set; } = [];

    /// <summary>Units that cannot move again this turn.</summary>
    public List<UnitsAt> Tired { get; set; } = [];

    /// <summary>The fields ships have moved to this turn.</summary>
    public List<HexCoord> Voyaged { get; set; } = [];

    /// <summary>Recruit actions of the turn, and how often the draft paid for a unit in them.</summary>
    public int Recruits { get; set; }

    public int Drafts { get; set; }

    /// <summary>The battles of the turn the current player fought.</summary>
    public List<Fight> Fights { get; set; } = [];

    /// <summary>Every wonder raised, and in which age.</summary>
    public List<AgeMark> Raised { get; set; } = [];

    /// <summary>The cities that met the goal of a new founder, and in which age.</summary>
    public List<AgeMark> Founders { get; set; } = [];

    /// <summary>How many objectives had been met when the last status phase began.</summary>
    public int SummaryFrom { get; set; }

    /// <summary>The paid objectives turned down in this status phase.</summary>
    public List<Achieved> Declined { get; set; } = [];

    /// <summary>
    /// The leaders each player has had, by their place on the civilization board, or among the three dealt.
    /// </summary>
    public Dictionary<PlayerColor, List<int>> Leaders { get; set; } = [];

    /// <summary>With alternative history: the three leaders dealt to each player.</summary>
    public Dictionary<PlayerColor, List<Leader>> Dealt { get; set; } = [];

    /// <summary>Which of them have fallen or were given up.</summary>
    public Dictionary<PlayerColor, List<int>> LostLeaders { get; set; } = [];

    public bool Influenced { get; set; }
    public InfluenceAttempt? Attempt { get; set; }

    /// <summary>Units that went into a forest this turn: they may move on, but not into a battle.</summary>
    public List<UnitsAt> Wooded { get; set; } = [];

    /// <summary>Units that moved on to a plain, which keeps them off a city with the great gardens.</summary>
    public List<UnitsAt> OnPlains { get; set; } = [];

    /// <summary>Whether cartography has paid for the ships of the move action under way, and for navigation in it.</summary>
    public bool Sailed { get; set; }

    public bool Navigated { get; set; }

    /// <summary>Free ships still to be placed for activating the city with the great lighthouse.</summary>
    public int Lighthouse { get; set; }

    /// <summary>The advance borrowed with the great library until the turn ends.</summary>
    public Advance? Borrowed { get; set; }

    /// <summary>Advances of theocracy that new temples still offer, with dogma.</summary>
    public int Dogma { get; set; }

    /// <summary>Trade routes of the turn waiting for the choice of whom to pay.</summary>
    public TradeOffer? Trade { get; set; }

    /// <summary>How many more times the routes are to be used once that choice is made.</summary>
    public int TradesAgain { get; set; }

    /// <summary>Barbarians or pirates that are waiting for somebody.</summary>
    public Raid? Raid { get; set; }

    /// <summary>The battle under way; nothing else happens until it is over.</summary>
    public Battle? Battle { get; set; }

    /// <summary>The battle fought last, shown until it has been seen or something else is done.</summary>
    public Battle? Fought { get; set; }

    /// <summary>What battles have left to be said.</summary>
    public List<Aftermath> Aftermath { get; set; } = [];

    public List<DruidToken> Druids { get; set; } = [];

    /// <summary>Where each player started, for what is counted from there.</summary>
    public Dictionary<PlayerColor, HexCoord> Homes { get; set; } = [];

    /// <summary>The city that may try its influence once for no action, after Siyaj K'ak' saw it grow.</summary>
    public HexCoord? FreeInfluence { get; set; }

    /// <summary>Whether the next advance takes no action, as after Go-Toba's academy.</summary>
    public bool FreeDevelopment { get; set; }

    // ----- what civilizations leave to be done -----

    /// <summary>Whether settlers in cities may still step out, after some were recruited.</summary>
    public bool Sprawling { get; set; }

    public List<Trek> Sprawled { get; set; } = [];

    /// <summary>Settlers that stepped out, and are not to step on.</summary>
    public List<UnitsAt> Strayed { get; set; } = [];

    /// <summary>What was recruited under Vercingetorix and may still be sent out around the city.</summary>
    public List<UnitsAt> Deploying { get; set; } = [];

    /// <summary>The cavalry just recruited by the Huns, each of which may still move.</summary>
    public List<UnitsAt> Galloping { get; set; } = [];

    /// <summary>The city last taken, until the next action.</summary>
    public HexCoord? Conquest { get; set; }

    /// <summary>The tiles of the box that have been turned over.</summary>
    public List<LaidTile> Laid { get; set; } = [];

    /// <summary>Cities that have moved in the move under way.</summary>
    public List<HexCoord> Shifted { get; set; } = [];

    /// <summary>Cities that moved on to mountains and stay there for the turn.</summary>
    public List<HexCoord> Camped { get; set; } = [];

    /// <summary>A region Eric the Red claimed for each entry, worth a point.</summary>
    public List<PlayerColor> Claims { get; set; } = [];

    /// <summary>Drawn once a game: which city of a civilization goes by which number.</summary>
    public int CityLot { get; set; }

    /// <summary>The objectives met in the game, the cards lying in front of their owners.</summary>
    public List<Achieved> Achieved { get; set; } = [];

    /// <summary>Where Eric the Red stood when he claimed, which tells the regions that have a marker.</summary>
    public List<HexCoord> ClaimSites { get; set; } = [];

    /// <summary>A culture token Cleopatra laid in a city, for each entry.</summary>
    public List<HexCoord> Offerings { get; set; } = [];

    /// <summary>A rune stone of the Vikings for each entry, worth a point.</summary>
    public List<PlayerColor> Runestones { get; set; } = [];

    /// <summary>What civilizations give that waits for a choice.</summary>
    public List<Gift> Gifts { get; set; } = [];

    /// <summary>Who has killed an enemy leader, once for every one.</summary>
    public List<PlayerColor> Slain { get; set; } = [];

    /// <summary>The cards played from the hands, once for every time; kept for the whole game.</summary>
    public List<PlayedCard> Played { get; set; } = [];

    /// <summary>Whom cities have been taken from in this turn.</summary>
    public List<PlayerColor> Plundered { get; set; } = [];

    /// <summary>Battles ruled out by negotiations, each until the turn of who may not start it is over.</summary>
    public List<Truce> Truces { get; set; } = [];

    /// <summary>The actions events took from this turn, one entry each.</summary>
    public List<PlayerColor> Lost { get; set; } = [];

    /// <summary>Who has an action less in their next turn.</summary>
    public List<PlayerColor> Assassinated { get; set; } = [];

    /// <summary>The group a second advance can be had from, after the first was taken with its card.</summary>
    public AdvanceGroup? SecondStudy { get; set; }

    /// <summary>What may still be changed into gold after founding a city, for the Aztecs.</summary>
    public int GoldSwaps { get; set; }

    /// <summary>The choices events still wait for, the first of them first.</summary>
    public List<Chore> Chores { get; set; } = [];

    /// <summary>The cards that lie in front of players and are worth points.</summary>
    public List<Trophy> Trophies { get; set; } = [];

    /// <summary>The city elements lying on the cards of the disasters, out of the game.</summary>
    public List<Buried> Buried { get; set; } = [];

    /// <summary>Who drew the plague that still keeps others from building.</summary>
    public PlayerColor? Plague { get; set; }

    /// <summary>Whose government anarchy took, and the card the cubes lie on.</summary>
    public Dictionary<PlayerColor, string> Anarchy { get; set; } = [];

    /// <summary>The government advances anarchy took: what a civilization learnt with them stays.</summary>
    public Dictionary<PlayerColor, List<Advance>> Overthrown { get; set; } = [];

    /// <summary>A movement action that costs none, given by the great commander.</summary>
    public bool FreeMarch { get; set; }

    /// <summary>That march is under way and no battle has come of it yet.</summary>
    public bool Marching { get; set; }

    /// <summary>The id of the eclipse card lying on the table for the next battle of two armies.</summary>
    public string? Eclipse { get; set; }

    /// <summary>The id of the Trojan horse card lying on the table for whoever assaults a city with it.</summary>
    public string? Trojan { get; set; }

    public Architect? Architect { get; set; }

    public Pact? Pact { get; set; }

    public OpenWonder? OpenWonder { get; set; }

    /// <summary>With shared wonders, the cards on the table and whose draw brought each.</summary>
    public List<OpenWonder> SharedWonders { get; set; } = [];

    /// <summary>The scale and the city track of every IBO.</summary>
    public Dictionary<PlayerColor, IboState> Ibos { get; set; } = [];

    /// <summary>The cards an IBO has turned over this turn: what each brings is numbered by it in the history.</summary>
    public int IboActions { get; set; }

    /// <summary>The steps of the turn of the IBO still to be taken, and which turn they were planned for.</summary>
    public List<IboStep> IboSteps { get; set; } = [];

    /// <summary>The advances owed to IBOs by the technology exchanges of the players, one for each entry.</summary>
    public List<PlayerColor> IboOwed { get; set; } = [];

    public string IboKey { get; set; } = "";

    /// <summary>The event card an IBO has drawn for its advance.</summary>
    public string? IboCard { get; set; }

    public IboQuestion? IboAsk { get; set; }

    /// <summary>Whether the Japanese have been asked about the free action the IBO is about to take.</summary>
    public bool IboDenyAsked { get; set; }

    /// <summary>A wonder has been raised in one of the closing rounds: the game ends with this one.</summary>
    public bool Ending { get; set; }

    /// <summary>With events by choice: whether the sign alone was chosen for the one now due.</summary>
    public bool? SignOnly { get; set; }

    public List<Foretold> Foretold { get; set; } = [];

    /// <summary>The cards announced and let through by the rivals who could have cancelled them.</summary>
    public List<string> Cleared { get; set; } = [];

    /// <summary>Alexander has had his city work so that the next action card costs no action.</summary>
    public bool Inspired { get; set; }

    /// <summary>What Marqzen's city was before the event now being carried out.</summary>
    public Storm? Storm { get; set; }

    /// <summary>Who owes an action of their next turn.</summary>
    public List<PlayerColor> Owing { get; set; } = [];

    /// <summary>Who kept a card instead of having any more leaders.</summary>
    public List<PlayerColor> Leaderless { get; set; } = [];

    /// <summary>The gold the corner of the event card on the table has brought, given back if it is called off.</summary>
    public int EventGold { get; set; }

    /// <summary>The sign in the corner of the event card on the table has been started.</summary>
    public bool Raided { get; set; }

    /// <summary>Whose cards spies are looking through.</summary>
    public PlayerColor? Spying { get; set; }

    /// <summary>The offer of an exchange that waits for its answer.</summary>
    public BarterOffer? Barter { get; set; }

    /// <summary>The objective cards drawn with new goals, until one is chosen or none.</summary>
    public List<string> Offered { get; set; } = [];

    /// <summary>An exchange of technology waiting for the one copied from.</summary>
    public TechSwap? Swap { get; set; }

    /// <summary>The village won by cultural delight where a barbarian may still stay on.</summary>
    public HexCoord? Delighted { get; set; }

    /// <summary>Whether the current player has beaten an army this turn.</summary>
    public bool Victory { get; set; }

    /// <summary>A city was taken over this turn, a village of the barbarians too.</summary>
    public bool TookCity { get; set; }

    /// <summary>A city has just been taken, and nothing has been moved or done since.</summary>
    public bool FreshConquest { get; set; }

    /// <summary>The battles against armies won this turn, and the cities taken over without one.</summary>
    public int Wins { get; set; }

    public int Walkovers { get; set; }

    /// <summary>The effects of the cards played at a victory or a capture: one name once at each of them.</summary>
    public List<CardEffect> Answered { get; set; } = [];

    /// <summary>The cards the subterfuge of an IBO has cancelled: they are not to be played again this turn.</summary>
    public HashSet<string> FoiledCards { get; set; } = [];
    public List<LogEntry> Log { get; set; } = [];
}
