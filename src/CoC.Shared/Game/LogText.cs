using System.Text.Json;
using System.Text.Json.Serialization;

namespace CoC.Game;

/// <summary>
/// What the history says, kept as a code with its parameters; the sentence is put together where it is shown, by
/// <see cref="LogPolish"/>. A parameter is a name written as it is (of a city, a card or a leader), a number, a value
/// of one of the game's lists, or another such text. Codes and lists are saved by name: none is renamed once a game
/// may have been saved with it.
/// </summary>
[JsonConverter(typeof(LogTextConverter))]
public sealed class LogText
{
    public LogText(LogCode code, params object[] args)
    {
        foreach (var arg in args)
        {
            if (arg is not (string or int or decimal or LogText) && !LogTextConverter.IsSaved(arg.GetType()))
            {
                throw new ArgumentException($"{arg.GetType().Name} cannot be kept in the history", nameof(args));
            }
        }

        (Code, Args) = (code, args);
    }

    public LogCode Code { get; }

    public IReadOnlyList<object> Args { get; }

    /// <summary>A sentence as it stands, as games saved before the codes have them.</summary>
    public static LogText Verbatim(string sentence) => new(LogCode.Verbatim, sentence);

    public static LogText Nothing { get; } = new(LogCode.Concat);

    // one after another, with nothing between; kept flat, so that a line added to many times does not nest ever deeper
    public static LogText Concat(params LogText[] parts)
    {
        object[] flat = [.. parts.SelectMany(part => part.Code == LogCode.Concat ? part.Args : new object[] { part })];
        return flat is [LogText only] ? only : new(LogCode.Concat, flat);
    }

    // the items with the separator of the code between them
    public static LogText List(LogCode separator, IEnumerable<object> items) => new(separator, [.. items]);

    /// <summary>The ids of the cards the line names, however deep in it.</summary>
    public IEnumerable<string> CardIds() =>
        Code == LogCode.Card && Args is [string id, ..] ? [id] : Args.OfType<LogText>().SelectMany(part => part.CardIds());
}

/// <summary>Which way one field lies from another, as the map is drawn; anticlockwise from the east.</summary>
public enum Heading
{
    East,
    NorthEast,
    North,
    NorthWest,
    West,
    SouthWest,
    South,
    SouthEast,
}

/// <summary>The sentences of the history, and the pieces they are put together of.</summary>
public enum LogCode
{
    // a sentence kept as it was written, and ways of joining texts
    Verbatim,
    Just,
    Concat,
    Commas,
    Semicolons,
    Ands,
    Dots,
    Plus,
    Spaces,
    Colon,

    // a saved line that could not be told, kept as it was saved
    Unreadable,

    // what asks for a choice, where it is no card
    OfSubterfuge,
    OfExploration,
    OfCalendar,
    OfPirateAlliance,
    OfEmissaries,

    // pieces
    Card,
    Starred,
    CardTag,
    Sign,
    Units,
    Field,
    PirateShips,
    NewLeader,
    Settlers,
    Augustus,
    GameStart,
    Aqueducts,
    TechSynergy,
    Emissaries,

    // a turn and its actions
    FirstDrawn,
    Advances,
    AstrologyBeforeEvent,
    Happiness,
    FoundsCity,
    DiscardsFor,
    Cnut,
    Collects,
    Raises,
    RaisesWonder,
    RamsesObelisk,
    StelaeObelisk,
    Recruits,
    ActionCard,
    BroughtFrom,
    Moves,
    MovesNext,
    CityMoves,
    AndPirates,
    By,
    NewTile,
    Refitted,
    TollPaid,
    AttackOnPirates,

    // cards drawn, played and thrown away
    AskDraw,
    TheCard,
    NothingToDraw,
    WonderLands,
    WonderToChoose,
    ActionToChoose,
    Draws,
    DrawsByHand,
    Keeps,
    Discards,
    Announces,
    NotCancelled,
    Subterfuge,
    CardFoiled,
    LooksAtHand,
    TruceWith,
    OneActionLess,
    NoAdvance,
    TwoGoals,
    HireBarbarians,
    ExtraAction,
    Ideas,
    FreeSettler,
    Explores,
    BetterMood,
    AcademyIdeas,
    FreeInfantry,
    PutsAway,
    GoalsForAll,
    InBattle,
    PlusCv,
    ExtraDie,
    Retreats,
    Strategist,
    CancelsHit,
    Siege,
    NoConflict,
    Provoked,
    PeltastsRoll,
    PushAfterwards,
    Volley,
    TakesEnemyCard,
    OneEachSide,

    // events
    EventDecide,
    EventToChoose,
    EventByHand,
    Event,
    EventWithGold,
    SignOnlyToo,
    ResolvesEvent,
    LeaderDies,
    WaitsForBattle,
    WaitsForAssault,
    Commander,
    TitleWhatWhere,
    ShieldsFrom,
    AqueductsShield,
    Anarchy,
    LosesMood,
    CityDestroyed,
    LostFromCity,
    PactWith,
    PlacesSettler,
    LosesAction,
    Changes,
    TakesCardForLeader,
    LeaderDrawn,
    TempleTaken,
    DiscardsKind,
    ExploresRegion,
    CityOfExplorer,
    MadeHappy,
    Dies,
    PirateDies,
    CalendarBury,
    CalendarPeek,
    CalendarBack,
    RestoreBoth,
    RestoreMood,
    RestoreUnits,
    Recovers,
    TakesDiscarded,

    // leaders and civilizations
    CaptiveExchanged,
    HumanSacrifice,
    AlexanderCard,
    CleopatraOffering,
    TribalSpawn,
    AugustusCards,
    DiscardOneOfEach,
    CaesarInfantry,
    EricClaim,
    CaesarDecree,
    Cyrus,
    SuikoReverts,
    WakChanil,
    Boxers,
    BoxersArmed,
    BoxersDisarmed,
    HegemonyCity,
    Marqzen,
    EricLands,
    HannoSails,
    SprawlSettler,
    HorseArchers,
    Vercingetorix,
    AztecGold,
    Nabopolassar,
    Province,
    Embalming,
    Runestone,
    StelaeConquest,
    StelaeFounding,
    HunsSteer,
    Fireworks,
    DidoSacrifice,
    Viriatus,
    Blocks,

    // culture
    Towards,
    Influences,
    InfluencesUnit,
    Rolled,
    RolledPlusOne,
    Succeeded,
    Failed,
    PaidUp,
    Rerolled,
    Codex,

    // battles
    Battle,
    NavalBattle,
    BattleForCity,
    WallWins,
    Wins,
    NoWinner,
    BeatsBarbarians,
    Loses,
    SinksPirates,
    LosesNoRoom,
    DestroysCity,
    TakesCity,
    NowCalled,
    ArrivesIn,
    PirateToken,
    Withdraws,
    Prepares,
    PlusOneCvFrom,
    CombatRound,
    AlsoLoses,
    MayDrawForManeuver,
    AfterBattle,
    Spoils,
    ShotsHit,
    ShotsMissed,
    ScoutsCancelBarbarians,
    ScoutsCancel,
    ScoutsKeep,
    CardTakes,
    EclipseOneRound,
    EclipseThrown,
    EclipsePoint,
    TrojanHorse,

    // barbarians and pirates
    ArmyStays,
    RaidArrival,
    RaidMarch,
    PirateArrival,
    BarrenLand,
    BarrenAt,
    BarbariansSettle,
    BarbariansGrow,
    SullaLets,
    SullaHolds,
    BarbariansMarch,
    Mercenaries,
    BarbariansDestroy,
    BarbariansTake,
    PirateSails,
    PaysTribute,
    PiratesAnger,
    NoBarrenSite,
    NoSettlementSite,
    GivesCulture,
    NothingToTake,

    // trade, objectives and the end of an age or a game
    TradeRoutes,
    ForTradeRoute,
    PygmalionRoute,
    MaraudersLose,
    Banking,
    BackInHand,
    Realizes,
    FreeAdvance,
    Razes,
    Government,
    FirstPlayer,
    GameOver,
    WinsGame,
    DrawnGame,
    SummaryCards,
    AlternativeLeaders,
    GameEndsByThrow,
    GameGoesOnByThrow,
    Between,
    SpySwap,
    Barter,
    BarterAcross,
    // written no more, but in the histories saved before
    BarterRefused,
    GoalsReturned,
    GoalSwapped,
    TechExchange,
    TechExchangeIbo,
    CulturalDelight,
    PactPaid,
    PutWonderOnTable,
    WonderOnTable,
    TakesTableWonder,
    LighthouseShip,
    LibraryOverflow,
    LibraryLends,

    // an IBO: what it does
    IboGoalsMet,
    IboMarket,
    IboTurnEnds,
    IboCardNothing,
    IboCard,
    ByDie,
    IboNothingToLearn,
    IboWantsExtra,
    IboExtraCard,
    IboExtraAction,
    IboAstrology,
    IboBarbariansSettle,
    IboBarbariansMarch,
    IboPirates,
    IboNothingBarren,
    IboScaleBarren,
    IboEventText,
    IboAnyoneKeeps,
    IboCalms,
    IboTraditions,
    IboChoosesFirst,
    IboRecruits,
    IboLeaderMoves,
    IboBuildsShip,
    AndSailsOut,
    IboShipWaits,
    IboFleetSailsOut,
    LosesAt,
    IboNoLandTarget,
    IboAttacks,
    IboRetreats,
    IboReturns,
    IboFleetAttacks,
    IboRazes,
    IboTakes,
    IboCaesar,
    IboSettlementBack,
    IboCityLossRecruit,
    IboSettlerMoves,
    IboNothingToBuild,
    IboSetupBuild,
    IboBuilds,
    IboBarrenBack,
    IboDiscovers,
    IboNoRoomForCity,
    IboNothingToInfluence,
    IboInfluenceWon,
    IboInfluenceLost,
    IboRaisesWonder,
    IboCivilization,
    IboLeaderAdvance,
    IboLeaderPower,
    IboWonderReserved,
    IboTraining,
    IboMercenaries,
    IboImhotep,
    IboStelae,
    IboHammurabi,
    IboDarius,
    IboAcamapichtli,
    IboAngryBuilds,
    IboToScale,
    IboSettlementsShift,
    IboHappyRecruits,
    IboHegemony,
    IboDido,
    IboBoudica,
    IboTribalAllies,
    IboAqueducts,
    IboCalendar,
    IboHuns,
    IboBarbariansRedirected,
    IboGoals,
    IboGoalsGot,
    IboBoughtAdvance,
    IboBoughtBuilding,
    IboMaraudersLose,
    IboProsperity,
    IboImmortals,
    IboShogunate,
    IboCyrus,
    IboRunestones,
    IboRoads,
    IboVercingetorix,
    IboSuiko,
    IboDenied,
    IboNotDenied,
    IboMarauded,
    IboMaraudedBuilding,

    // an IBO: how that came about, told when the line is pointed at
    IboGoalsNote,
    IboMarketNote,
    IboTurnEndsNote,
    IboCardNote,
    IboCivCardNote,
    IboNextActionNote,
    IboFromCategory,
    IboDiceCategory,
    IboFirstInCategory,
    IboThirdDie,
    IboCategoryFull,
    IboGovernmentByDie,
    IboGovernmentFull,
    IboGovernmentDie,
    IboScaleNote,
    IboCanDeny,
    IboBonusNote,
    IboEventNote,
    IboEventDie,
    IboEventSignOnly,
    IboEventWhole,
    IboBarbariansSettleNote,
    IboBarbariansMarchNote,
    IboPiratesNote,
    IboNothingBarrenNote,
    IboScaleBarrenNote,
    IboEventTextNote,
    IboKeepNote,
    IboCalmsNote,
    IboTraditionsNote,
    IboChoosesFirstNote,
    IboDrawsFirstNote,
    IboEmptyCityNote,
    IboCombatDie,
    IboNoMarketNote,
    IboNoLeaderNote,
    IboNoFigureNote,
    IboLeaderOnMapNote,
    IboLeaderDealtNote,
    IboLeaderCivilizationNote,
    IboShipNote,
    IboBlockadeNote,
    IboFleetSailsNote,
    IboRemovesSettlersNote,
    IboNoLandTargetNote,
    IboAttackNote,
    IboRetreatsNote,
    IboReturnsNote,
    IboFleetAttacksNote,
    IboConquerNote,
    IboSettlementBackNote,
    IboCityLossNote,
    IboSettlerMovesNote,
    IboNothingToBuildNote,
    IboSetupBuildNote,
    IboBuildsNote,
    IboTempleNote,
    IboAcademyNote,
    IboBarrenBackNote,
    IboDiscoversNearNote,
    IboDiscoversHiddenNote,
    IboNoRoomNote,
    IboFoundNote,
    IboNothingToInfluenceNote,
    IboReachCost,
    IboRethrown,
    IboBoosted,
    IboNeeded,
    CodexLaw,
    ThirdAdvance,
    IboWonderRevealNote,
    IboRaisesWonderNote,
    IboWonderReservedNote,
    IboRedirectedNote,
    IboPiratesPayNote,
    IboBarbariansGrowNote,
    PowerText,
    LeaderText,
}

// a text is saved as its code and parameters, and a sentence kept as written as that sentence alone, which is also
// how games saved before the codes had every line
internal sealed class LogTextConverter : JsonConverter<LogText>
{
    // the lists whose values may be parameters, by the name they are saved under
    private static readonly Dictionary<string, Type> Lists = new[]
    {
        typeof(PlayerColor), typeof(Advance), typeof(AdvanceGroup), typeof(CityElement), typeof(Wonder),
        typeof(UnitType), typeof(Resource), typeof(Ability), typeof(BattleCard), typeof(IboAction), typeof(CardKind),
        typeof(CivPower), typeof(Leader), typeof(Terrain), typeof(Heading),
    }.ToDictionary(type => type.Name);

    public static bool IsSaved(Type type) => Lists.ContainsValue(type);

    public override LogText Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        var element = document.RootElement;
        try
        {
            var text = element.ValueKind == JsonValueKind.String
                ? LogText.Verbatim(element.GetString()!)
                : Parse(element);

            // parameters that do not fit their code are found here, not when the history is drawn
            _ = LogPolish.Of(text);
            return text;
        }
        catch (Exception)
        {
            // the history only tells of the game: a line of it that cannot be told must not take the game with it
            return new LogText(LogCode.Unreadable, element.GetRawText());
        }
    }

    private static LogText Parse(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object
            || !element.TryGetProperty("code", out var named) || named.ValueKind != JsonValueKind.String
            || !Enum.TryParse<LogCode>(named.GetString(), out var code) || code.ToString() != named.GetString())
        {
            throw new JsonException("not a line of the history");
        }

        if (!element.TryGetProperty("args", out var args))
        {
            return new LogText(code);
        }

        return args.ValueKind == JsonValueKind.Array
            ? new LogText(code, [.. args.EnumerateArray().Select(Argument)])
            : throw new JsonException("the parameters of a line are not a list");
    }

    private static object Argument(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.String:
                return element.GetString()!;
            case JsonValueKind.Number:
                return element.TryGetInt32(out var whole) ? whole : element.GetDecimal();
            case JsonValueKind.Object when element.TryGetProperty("code", out _):
                return Parse(element);
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    var name = property.Value.ValueKind == JsonValueKind.String ? property.Value.GetString() : null;
                    if (Lists.TryGetValue(property.Name, out var list) && Enum.TryParse(list, name, out var value)
                        && value!.ToString() == name)
                    {
                        return value;
                    }
                }

                break;
        }

        throw new JsonException("an unknown parameter in a line of the history");
    }

    public override void Write(Utf8JsonWriter writer, LogText value, JsonSerializerOptions options)
    {
        // a whole line that is only a sentence is saved as games saved it before the codes
        if (value is { Code: LogCode.Verbatim, Args: [string sentence] })
        {
            writer.WriteStringValue(sentence);
            return;
        }

        // and one that could not be told as it came, so that a version which can tell it finds it there
        if (value is { Code: LogCode.Unreadable, Args: [string saved] })
        {
            writer.WriteRawValue(saved);
            return;
        }

        WriteCoded(writer, value);
    }

    private static void WriteCoded(Utf8JsonWriter writer, LogText value)
    {
        writer.WriteStartObject();
        writer.WriteString("code", value.Code.ToString());
        if (value.Args.Count > 0)
        {
            writer.WriteStartArray("args");
            foreach (var arg in value.Args)
            {
                switch (arg)
                {
                    case string name:
                        writer.WriteStringValue(name);
                        break;
                    case int number:
                        writer.WriteNumberValue(number);
                        break;
                    case decimal number:
                        writer.WriteNumberValue(number);
                        break;
                    case LogText inner:
                        WriteCoded(writer, inner);
                        break;
                    default:
                        writer.WriteStartObject();
                        writer.WriteString(arg.GetType().Name, arg.ToString());
                        writer.WriteEndObject();
                        break;
                }
            }

            writer.WriteEndArray();
        }

        writer.WriteEndObject();
    }
}
