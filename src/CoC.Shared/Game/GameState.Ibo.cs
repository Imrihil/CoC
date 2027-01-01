namespace CoC.Game;

/// <summary>
/// The Intelligent Barbarian Opponent of the solo rules: a color the table plays by itself. Its turn is a queue of
/// steps, one for a press of the button, each told in the history with what the rules say about it. Where a human has
/// something to decide, the queue waits.
/// </summary>
public sealed partial class GameState
{
    public const int ScaleSlots = 8;

    // the places of the city track: the tokens of food, wood, ore, gold and ideas, then culture, then none
    private const int CultureRank = 5;
    private const int NoRank = 6;

    // the event cards a turn takes, by difficulty and age
    private static readonly int[][] IboCardsByAge =
    [
        [1, 1, 1, 2, 2, 3], [1, 1, 2, 2, 2, 3], [1, 1, 2, 2, 3, 3], [1, 2, 2, 2, 3, 3], [1, 2, 2, 3, 3, 3],
    ];

    private readonly HashSet<PlayerColor> _ibos = [];

    // the level chosen for a color, kept while a player takes it over
    private readonly SortedDictionary<PlayerColor, IboDifficulty> _levels = [];

    // what the IBO rolls its dice with; a test puts its own in
    internal Random IboDice { get; set; } = Random.Shared;

    public IReadOnlyCollection<PlayerColor> Ibos => _ibos;

    internal IReadOnlyDictionary<PlayerColor, IboDifficulty> Levels => _levels;

    /// <summary>How hard the color plays when the table plays it.</summary>
    public IboDifficulty DifficultyOf(PlayerColor color) => _levels.GetValueOrDefault(color, IboDifficulty.Normal);

    public bool IsIbo(PlayerColor color) => _ibos.Contains(color);

    /// <summary>
    /// Whether an IBO is at the table: while the map is drawn, one with a field to start on. It plays with the
    /// wonders lying open, so that variant is then on whatever was said.
    /// </summary>
    public bool HasIbo => Phase == GamePhase.MapSetup ? _starts.Values.Any(IsIbo) : _ibos.Count > 0;

    private bool IsHuman(PlayerColor color) => color != PlayerColor.Barbarians && !IsIbo(color);

    private IEnumerable<PlayerColor> Humans => TurnOrder.Where(player => !IsIbo(player));

    /// <summary>Said with the map: whether a color is played by the players or by the table.</summary>
    public bool SetIbo(PlayerColor color, bool ibo)
    {
        if (Phase != GamePhase.MapSetup || color == PlayerColor.Barbarians
            || !(ibo ? _ibos.Add(color) : _ibos.Remove(color)))
        {
            return false;
        }

        // one or the other
        if (ibo)
        {
            _bots.Remove(color);
        }

        Notify();
        return true;
    }

    public bool SetDifficulty(PlayerColor color, IboDifficulty difficulty)
    {
        if (Phase != GamePhase.MapSetup || color == PlayerColor.Barbarians || DifficultyOf(color) == difficulty
            || !Enum.IsDefined(difficulty))
        {
            return false;
        }

        _levels[color] = difficulty;
        Notify();
        return true;
    }

    // a save from before each color had a level of its own has one for all of them
    internal void RestoreIbos(IEnumerable<PlayerColor>? ibos, IReadOnlyDictionary<PlayerColor, IboDifficulty>? levels,
        IboDifficulty? common)
    {
        _ibos.Clear();
        _ibos.UnionWith(ibos ?? []);
        _levels.Clear();
        foreach (var color in _ibos.Where(_ => common is not null))
        {
            _levels[color] = common!.Value;
        }

        foreach (var (color, level) in levels ?? new Dictionary<PlayerColor, IboDifficulty>())
        {
            _levels[color] = level;
        }
    }

    /// <summary>The event cards the IBO whose turn it is turns over in a turn of this age.</summary>
    public int IboCards => IboCardsIn(Turn.Current, Turn.Age);

    /// <summary>The event cards, each of them an action, the IBO of this color turns over in a turn of that age.</summary>
    public int IboCardsIn(PlayerColor color, int age)
    {
        var cards = IboCardTable(DifficultyOf(color), Variants.Length);
        return cards[Math.Clamp(age, 1, cards.Count) - 1];
    }

    /// <summary>The actions the IBO whose turn it is has had: one for every card turned over.</summary>
    public int IboActionsTaken => Turn.IboActions;

    /// <summary>
    /// How many actions it has this turn: the cards it has turned over and those still to come, which a leader or a
    /// civilization may add to.
    /// </summary>
    public int IboActionLimit => Turn.IboKey == IboTurnKey
        ? Turn.IboActions + Turn.IboSteps.Count(step => step.Kind == IboStepKind.Card)
        : CardsLeftToIt;

    // an assassination takes one of them, as it takes an action of a player
    private int CardsLeftToIt => Math.Max(0, IboCards - ActionsLost);

    /// <summary>
    /// The cards an IBO of the level takes in a turn, one number for each age: of six, past which a longer game goes on
    /// as in the sixth. The shorter game has the first four of them.
    /// </summary>
    public static IReadOnlyList<int> IboCardTable(IboDifficulty difficulty, GameLength length = GameLength.Standard) =>
        length == GameLength.Short ? IboCardsByAge[(int)difficulty][..ShortAges] : IboCardsByAge[(int)difficulty];

    /// <summary>The objectives an IBO of the level counts as completed when the game ends.</summary>
    public int IboObjectivesAt(IboDifficulty difficulty) =>
        2 + (int)difficulty - (Variants.Length == GameLength.Short ? 1 : 0);

    /// <summary>The objectives the IBO of this color counts as completed when the game ends.</summary>
    public int IboObjectives(PlayerColor color) => IboObjectivesAt(DifficultyOf(color));

    /// <summary>
    /// The objectives the IBO of this color has met so far. It draws no objective cards: what its level gives it is
    /// spread evenly over the ages, the share of each met in its status phase, and whatever is left when the game is
    /// over, however early.
    /// </summary>
    public int IboObjectivesMet(PlayerColor color) =>
        !IsIbo(color) || Phase != GamePhase.Play ? 0
        : Turn.Stage == GameStage.Over ? IboObjectives(color)
        : IboShare(IboObjectives(color), Turn.Stage == GameStage.Summary ? Turn.Age : Turn.Age - 1);

    /// <summary>The ages in whose status phase an IBO of the level meets an objective, an age once for each.</summary>
    public IEnumerable<int> IboObjectiveAges(IboDifficulty difficulty)
    {
        var all = IboObjectivesAt(difficulty);
        return Enumerable.Range(1, LastAge)
            .SelectMany(age => Enumerable.Repeat(age, IboShare(all, age) - IboShare(all, age - 1)));
    }

    // how many of them are due once so many ages are over
    private int IboShare(int objectives, int ages) => Math.Min(objectives, objectives * ages / LastAge);

    // what the IBOs have just come to meet, for the history
    private void TellIboObjectives()
    {
        foreach (var color in TurnOrder.Where(IsIbo))
        {
            var (met, all) = (IboObjectivesMet(color), IboObjectives(color));
            var gained = met - IboShare(all, Turn.Age - 1);
            if (gained <= 0)
            {
                continue;
            }

            Write(color, null, new(LogCode.IboGoalsMet, gained, met, all, gained * ObjectivePoints), [],
                note: new(LogCode.IboGoalsNote));
        }
    }

    /// <summary>The city pieces on the scale of an IBO, from the left.</summary>
    public IReadOnlyList<ScalePiece?> IboScale(PlayerColor color) =>
        Turn.Ibos.TryGetValue(color, out var ibo) ? ibo.Scale : [];

    private IboState Ibo(PlayerColor color)
    {
        if (!Turn.Ibos.TryGetValue(color, out var ibo))
        {
            Turn.Ibos[color] = ibo = new IboState { Scale = [.. Enumerable.Repeat<ScalePiece?>(null, ScaleSlots)] };
        }

        return ibo;
    }

    private static Resource? TokenOfRank(int rank) => rank switch
    {
        0 => Resource.Food,
        1 => Resource.Wood,
        2 => Resource.Ore,
        3 => Resource.Gold,
        4 => Resource.Ideas,
        CultureRank => Resource.CultureToken,
        _ => null,
    };

    private static int RankOfToken(Resource? token) => token switch
    {
        Resource.Food => 0,
        Resource.Wood => 1,
        Resource.Ore => 2,
        Resource.Gold => 3,
        Resource.Ideas => 4,
        Resource.CultureToken => CultureRank,
        _ => NoRank,
    };

    private int IboRank(PlayerColor color, HexCoord city) =>
        Ibo(color).Cities.FirstOrDefault(c => c.Field == city)?.Rank ?? NoRank;

    private void SetRank(PlayerColor color, HexCoord city, int rank)
    {
        var cities = Ibo(color).Cities;
        cities.RemoveAll(c => c.Field == city);
        cities.Add(new IboCity(city, rank));
    }

    // the cities in the order of the city track
    private List<HexCoord> TrackOrder(PlayerColor color) =>
        [.. Cities(color).OrderBy(city => IboRank(color, city)).ThenBy(city => this[city].CityNumber)];

    // the other way round, but for the city with no token, which is always the last
    private List<HexCoord> ReverseTrackOrder(PlayerColor color) =>
        [.. TrackOrder(color).OrderBy(city => IboRank(color, city) == NoRank ? int.MaxValue : -IboRank(color, city))];

    // what the solo rules give an IBO in place of the starting set: a happy city with a settler and an infantry, the
    // settlements of its scale with their tokens, and nothing in its supply
    private void SetUpIbos()
    {
        foreach (var color in TurnOrder.Where(IsIbo).ToList())
        {
            var cities = Cities(color);
            if (cities.Count == 0)
            {
                continue;
            }

            var home = cities[0];
            foreach (var hex in _hexes)
            {
                foreach (var key in hex.Units.Keys.Where(unit => unit.Color == color).ToList())
                {
                    TakeUnits(hex, color, key.Type, hex.Units[key]);
                }

                if (hex.CityOwner == color && hex.Coord != home)
                {
                    hex.Raze();
                }
            }

            var city = this[home];
            city.MutableCityElements.Clear();
            city.MutableCityElements[CityElement.Settlement] = color;
            city.Mood = Mood.Happy;
            city.Version++;
            PutUnits(city, color, UnitType.Settler, 1);
            PutUnits(city, color, UnitType.Infantry, 1);
            foreach (var resource in Enum.GetValues<Resource>())
            {
                _stock[(color, resource)] = 0;
            }

            var ibo = Ibo(color);
            // the nomads of the Huns have their settlements nearer the left end
            int[] slots = IboHas(color, CivPower.Nomads) || CivilizationOf(color) == Civilization.Huns
                ? [0, 1, 3, 5]
                : [0, 3, 5, 7];
            Resource[] tokens = [Resource.Wood, Resource.Ore, Resource.Gold, Resource.Ideas];
            for (var i = 0; i < slots.Length; i++)
            {
                ibo.Scale[slots[i]] = new ScalePiece(CityElement.Settlement, tokens[i]);
            }

            SetRank(color, home, RankOfToken(Resource.Food));
        }

        if (IsIbo(Turn.First) && Humans.Any())
        {
            Turn.First = Turn.Current = Humans.First();
        }
    }

    // ----- the engine -----

    public bool IsIboTurn => Phase == GamePhase.Play && Turn.Stage != GameStage.Over && IsIbo(Turn.Current);

    /// <summary>What a human has to decide before the IBO goes on; null while its next step can be taken.</summary>
    public string? IboWaits =>
        !IsIboTurn ? null
        : Turn.IboAsk is not null
            ? Tr("Zdecydujcie, czy ktoś zatrzymuje kartę.", "Decide whether anyone keeps the card.")
        : Turn.Raid is not null ? Tr("Rozstawcie to, co przynosi najazd.", "Place what the raid brings.")
        : Turn.Chores.Count > 0 ? Tr("Dokończcie wybór z wydarzenia.", "Finish the choice of the event.")
        : Turn.Aftermath.Count > 0
            ? Tr("Dokończcie to, co zostało po bitwie.", "Finish what is left after the battle.")
        : Turn.Attempt is not null ? Tr("Dokończcie rzut.", "Finish the roll.")
        : Turn.Battle is { } battle && !MovesBattle(battle)
            ? Tr("Wasza decyzja w bitwie – w panelu bitwy.", "Your decision in the battle – in the battle panel.")
        : PersonOwesChoice ? Tr("Wybierzcie, co bierzecie albo tracicie.", "Choose what you take or lose.")
        : null;

    private bool MovesBattle(Battle battle)
    {
        var (attacker, defender) = (battle.Attacker.Color, battle.Defender.Color);
        return battle.Stage switch
        {
            BattleStage.Throw => !IsHuman(attacker) && !IsHuman(defender),
            BattleStage.Decide => IsIbo(attacker) || (!IsHuman(attacker) && !IsHuman(defender)),
            _ => false,
        };
    }

    public bool CanIboStep => IsIboTurn && IboWaits is null;

    /// <summary>One step of the turn of the IBO.</summary>
    // the IBO is the app's own player, so its step goes through where a page only looks on
    public bool TakeIboStep() => ByTheApp(StepIbo);

    private bool StepIbo()
    {
        if (!CanIboStep)
        {
            return false;
        }

        Act(() =>
        {
            Turn.Fought = null;
            if (Turn.Battle is { } battle)
            {
                BattleStep(battle);
            }
            else
            {
                NextStep();
            }

            SettleAfterIboStep();
        });
        // dice are behind it
        Seal();
        return true;
    }

    private void SettleAfterIboStep()
    {
        foreach (var color in Players.Where(IsIbo).ToList())
        {
            KeepSettler(color);
        }

        SettleAtOnce();
    }

    private void BattleStep(Battle battle)
    {
        if (battle.Stage == BattleStage.Throw)
        {
            ThrowDice(IboDice);
        }
        else if (IsIbo(battle.Attacker.Color) && UnitAdvantage(battle, true) <= -1 && CanWithdraw)
        {
            Withdraw();
        }
        else
        {
            FightOn();
        }
    }

    private string IboTurnKey => $"{Turn.Age}.{Turn.Round}.{Turn.Stage}.{Turn.Step}.{Turn.Current}";

    // for a test: these steps and no others, in the turn under way
    internal void Queue(params IboStep[] steps)
    {
        Turn.IboKey = IboTurnKey;
        Turn.IboSteps = [.. steps];
    }

    // One press takes a card with all that it brings. The next card and the end of the turn wait for a press of their
    // own, and so does what follows a battle or a decision of a player. Steps with nothing to do go by unseen.
    private void NextStep()
    {
        if (Turn.IboKey != IboTurnKey)
        {
            Turn.IboKey = IboTurnKey;
            PlanSteps();
        }

        var done = false;
        while (Turn.IboSteps.Count > 0
               && !(done && Turn.IboSteps[0].Kind is IboStepKind.Card or IboStepKind.EndTurn))
        {
            var step = Turn.IboSteps[0];
            Turn.IboSteps.RemoveAt(0);
            if (!Run(step))
            {
                continue;
            }

            done = true;
            SettleAfterIboStep();
            if (Turn.IboKey != IboTurnKey || Turn.Battle is not null || IboWaits is not null)
            {
                return;
            }
        }
    }

    // the shorter game starts with a building: every IBO puts one up once the table is set, before anybody's turn.
    // Nobody has anything to say to it, as an IBO has no leader and no advance of its civilization yet
    private void ConstructAtSetup()
    {
        if (Variants.Length != GameLength.Short)
        {
            return;
        }

        var first = Turn.Current;
        foreach (var color in TurnOrder.Where(IsIbo).ToList())
        {
            Turn.Current = color;
            Tell(new(LogCode.IboSetupBuild), new(LogCode.IboSetupBuildNote));
            Turn.IboSteps = [new IboStep(IboStepKind.Construct)];
            while (Turn.IboSteps.Count > 0)
            {
                var step = Turn.IboSteps[0];
                Turn.IboSteps.RemoveAt(0);
                Run(step);
            }

            SettleAfterIboStep();
        }

        Turn.Current = first;
    }

    private void PlanSteps()
    {
        Turn.IboSteps.Clear();
        if (Turn.Stage == GameStage.Summary)
        {
            IboStepKind? kind = Turn.Step switch
            {
                SummaryStep.Objectives => IboStepKind.Objectives,
                SummaryStep.FreeAdvance or SummaryStep.SecondAdvance => IboStepKind.Advance,
                SummaryStep.RazeCity => IboStepKind.CalmCities,
                SummaryStep.Government => IboStepKind.Traditions,
                SummaryStep.FirstPlayer => IboStepKind.ChooseFirst,
                _ => null,
            };
            if (kind is { } first)
            {
                // the second free advance of the short game takes its cube from the supply
                Turn.IboSteps.Add(new IboStep(first, Supply: Turn.Step == SummaryStep.SecondAdvance));
            }

            if (Turn.Step != SummaryStep.FirstPlayer)
            {
                Turn.IboSteps.Add(new IboStep(IboStepKind.SummaryDone));
            }

            return;
        }

        while (Turn.IboOwed.Remove(Turn.Current))
        {
            Turn.IboSteps.Add(new IboStep(IboStepKind.Advance));
        }

        Turn.IboSteps.AddRange(Enumerable.Repeat(new IboStep(IboStepKind.Card), CardsLeftToIt));
        Turn.IboSteps.Add(new IboStep(IboStepKind.EndTurn));
    }

    // what follows from a step comes before what was planned
    private void Then(params IboStep[] steps) => Turn.IboSteps.InsertRange(0, steps);

    private bool Run(IboStep step) => step.Kind switch
    {
        IboStepKind.Card => TurnOverCard(),
        IboStepKind.Advance => Learn(step.Group, step.Supply),
        IboStepKind.LeaderAdvance => LeaderAdvance(),
        IboStepKind.AfterRecruit => IboAfterRecruit(),
        IboStepKind.SprawlShift => SprawlShift(),
        IboStepKind.Objectives => IboCompleteObjectives(),
        IboStepKind.ConstructAgain => ConstructAgain(step.Field!.Value),
        IboStepKind.ScalePiece => PutOnScale(step.Element!.Value),
        IboStepKind.Bonus => Bonus(step.Action),
        IboStepKind.RevealWonder => RevealWonder(),
        IboStepKind.WonderCheck => RaiseWonder(),
        IboStepKind.EventDraw => DrawIboEvent(),
        IboStepKind.EventSign => SeeToSign(),
        IboStepKind.EventText => CarryOutText(),
        IboStepKind.EventEnd => CloseEvent(),
        IboStepKind.Recruit => RecruitIn(Turn.Current, step.Field!.Value),
        IboStepKind.BuildShip => BuildShip(),
        IboStepKind.Settlers => RemoveSettlers(),
        IboStepKind.Attack => Attack(),
        IboStepKind.Navy => SailAndFight(),
        IboStepKind.Construct => Construct(),
        IboStepKind.Found => FoundCity(),
        IboStepKind.MoveSettler => MoveSettler(),
        IboStepKind.Influence => Influence(step.Field),
        IboStepKind.CalmCities => IboHas(Turn.Current, CivPower.Prosperity) ? IboProsper() : CalmCities(),
        IboStepKind.Traditions => Traditions(),
        IboStepKind.ChooseFirst => ChooseFirst(),
        IboStepKind.SummaryDone => Run(NextInSummary),
        IboStepKind.EndTurn => Run(EndIboTurn),
        _ => false,
    };

    private static bool Run(Action change)
    {
        change();
        return true;
    }

    // a player with a market within two fields of a city of an IBO with a market gains a gold
    private void MarketsByTheIbo(PlayerColor ibo)
    {
        var theirs = Cities(ibo);
        if (!theirs.Any(city => this[city].CityElements.TryGetValue(CityElement.Market, out var its) && its == ibo))
        {
            return;
        }

        foreach (var player in Humans.Where(player => Cities(player).Any(market =>
                     this[market].CityElements.TryGetValue(CityElement.Market, out var owner) && owner == player
                     && theirs.Any(city => Steps(market, city) <= 2))).ToList())
        {
            var stock = StockOf(player);
            Gain(player, Resource.Gold);
            Tell(new(LogCode.IboMarket), new(LogCode.IboMarketNote), stock, player);
        }
    }

    private void EndIboTurn()
    {
        // the end of the turn is not one of its actions
        Turn.IboActions = 0;
        Tell(new(LogCode.IboTurnEnds), new(LogCode.IboTurnEndsNote));
        PassTurn();
    }

    private void Tell(LogText text, LogText why, Dictionary<Resource, int>? stock = null, PlayerColor? by = null)
    {
        var color = by ?? Turn.Current;
        Write(color, null, text, stock is null ? [] : Changes(color, stock), note: why);
    }

    private int Die() => IboDice.Next(1, 7);

    private T Lot<T>(IReadOnlyList<T> among) => among[IboDice.Next(0, among.Count)];

    // ----- the card of a turn -----

    private static readonly IboAction[] ActionOrder =
        [IboAction.Advance, IboAction.Recruit, IboAction.Attack, IboAction.Construct, IboAction.Influence];

    // without the deck or a civilization a die says which: one and two an advance, then one of each
    private IboAction ActionByDie(int die) => die <= 2 ? IboAction.Advance : ActionOrder[die - 2];

    private static IboAction CivAction(Civilization civilization) => civilization switch
    {
        Civilization.Babylonians or Civilization.Maya or Civilization.Phoenicians => IboAction.Advance,
        Civilization.Carthage or Civilization.Greece or Civilization.Vikings => IboAction.Recruit,
        Civilization.Aztecs or Civilization.Celts or Civilization.Japan => IboAction.Attack,
        Civilization.China or Civilization.Huns or Civilization.Rome => IboAction.Construct,
        _ => IboAction.Influence,
    };

    private bool TurnOverCard()
    {
        Turn.IboActions++;
        var card = Cards?.TurnOver(Held(Cards.Hand));
        var action = card is null ? ActionByDie(Die()) : card.Icon switch
        {
            EventSign.March => IboAction.Advance,
            EventSign.Barbarians => IboAction.Recruit,
            EventSign.Pirates => IboAction.Attack,
            EventSign.Barren => IboAction.Influence,
            EventSign.Gold => IboAction.Civ,
            _ => IboAction.Construct,
        };
        LogText why = new(LogCode.IboCardNote);
        if (action == IboAction.Civ)
        {
            action = CivilizationOf(Turn.Current) is { } civilization ? CivAction(civilization) : ActionByDie(Die());
            why = LogText.Concat(why, new(LogCode.IboCivCardNote, action));
        }

        var at = Array.IndexOf(ActionOrder, action);
        var chosen = Enumerable.Range(0, ActionOrder.Length)
            .Select(i => (IboAction?)ActionOrder[(at + i) % ActionOrder.Length])
            .FirstOrDefault(a => IboCan(a!.Value));
        LogText drawn = card is null
            ? new(LogCode.ByDie)
            : new(LogCode.Starred, CardText(card.Id, card.Name));
        if (chosen is not { } able)
        {
            Tell(new(LogCode.IboCardNothing, drawn), why);
            return true;
        }

        if (able != action)
        {
            why = LogText.Concat(why, new(LogCode.IboNextActionNote, action, able));
        }

        Tell(new(LogCode.IboCard, drawn, able), why);
        Then(StepsFor(able));
        return true;
    }

    private bool IboCan(IboAction action) => action switch
    {
        IboAction.Advance => CanLearn(Turn.Current),
        IboAction.Recruit => ReverseTrackOrder(Turn.Current).Any(CanRecruitIn) || ShipCity() is not null,
        IboAction.Attack => LoneSettlers(Turn.Current).Count > 0 || AttackPlan() is not null || NavalPlan() is not null,
        IboAction.Construct => BuildPlan() is not null || InfluencePlan() is not null,
        IboAction.Influence => InfluencePlan() is not null,
        // one more card, which needs something for some action to do
        IboAction.Civ => ActionOrder.Any(IboCan),
        _ => false,
    };

    private IboStep[] StepsFor(IboAction action) => action switch
    {
        IboAction.Advance => [new(IboStepKind.Advance)],
        IboAction.Recruit =>
        [
            .. ReverseTrackOrder(Turn.Current).Select(city => new IboStep(IboStepKind.Recruit, Field: city)),
            new(IboStepKind.BuildShip),
            new(IboStepKind.AfterRecruit),
        ],
        IboAction.Attack => [new(IboStepKind.Settlers), new(IboStepKind.Attack), new(IboStepKind.Navy)],
        IboAction.Construct => [new(IboStepKind.Construct)],
        _ => [new(IboStepKind.Influence)],
    };

    // ----- the advance -----

    private static readonly AdvanceGroup[][] IboGroups =
    [
        [AdvanceGroup.Agriculture, AdvanceGroup.Construction, AdvanceGroup.Seafaring],
        [AdvanceGroup.Education, AdvanceGroup.Warfare, AdvanceGroup.Spirituality],
        [AdvanceGroup.Economy, AdvanceGroup.Culture, AdvanceGroup.Science],
    ];

    private static readonly AdvanceGroup[] Governments =
        [AdvanceGroup.Democracy, AdvanceGroup.Autocracy, AdvanceGroup.Theocracy];

    private bool CanLearn(PlayerColor color) =>
        Enum.GetValues<AdvanceGroup>().Where(g => !g.IsGovernment()).Any(g => AdvanceCount(color, g) < Advances.PerGroup)
        || Government(color) is not { } government || AdvanceCount(color, government) < Advances.PerGroup;

    // two dice give the group and a third one the advance in it; a full group gives one of the government instead
    private (Advance? Advance, LogText Why) PickAdvance(PlayerColor color, AdvanceGroup? only = null)
    {
        AdvanceGroup group;
        LogText why;
        if (only is { } given)
        {
            (group, why) = (given, new(LogCode.IboFromCategory, given));
        }
        else
        {
            var (first, second) = (Die(), Die());
            group = IboGroups[(first - 1) / 2][(second - 1) / 2];
            why = new(LogCode.IboDiceCategory, first, second, group);
        }

        var open = group.All().Where(a => !HasAdvance(color, a)).ToList();
        if (open.Count > 0)
        {
            if (AdvanceCount(color, group) == 0)
            {
                return (group.Top(), LogText.Concat(why, new(LogCode.IboFirstInCategory)));
            }

            var third = Die();
            return (open[(third - 1) % open.Count],
                LogText.Concat(why, new(LogCode.IboThirdDie, third, open.Count)));
        }

        why = LogText.Concat(why, new(LogCode.IboCategoryFull));
        if (Government(color) is not { } government)
        {
            var roll = Die();
            var taken = Governments[(roll - 1) / 2];
            return (taken.Top(), LogText.Concat(why, new(LogCode.IboGovernmentByDie, roll, taken)));
        }

        open = government.All().Where(a => !HasAdvance(color, a)).ToList();
        if (open.Count == 0)
        {
            return (null, LogText.Concat(why, new(LogCode.IboGovernmentFull)));
        }

        var die = Die();
        return (open[(die - 1) % open.Count], LogText.Concat(why, new(LogCode.IboGovernmentDie, government, die)));
    }

    private static CityElement? PieceOf(AdvanceGroup group) => group switch
    {
        AdvanceGroup.Seafaring => CityElement.Port,
        AdvanceGroup.Education => CityElement.Academy,
        AdvanceGroup.Warfare => CityElement.Fortress,
        AdvanceGroup.Spirituality => CityElement.Temple,
        AdvanceGroup.Economy => CityElement.Market,
        AdvanceGroup.Culture => CityElement.Obelisk,
        AdvanceGroup.Science => CityElement.Observatory,
        _ => null,
    };

    // what the third and fourth advance of a group lets the IBO do for an action card thrown away
    private static IboAction? BonusOf(AdvanceGroup group) => group switch
    {
        AdvanceGroup.Education => IboAction.Advance,
        AdvanceGroup.Spirituality => IboAction.Influence,
        AdvanceGroup.Economy => IboAction.Construct,
        AdvanceGroup.Science => IboAction.Recruit,
        _ when group.IsGovernment() => IboAction.Civ,
        _ => null,
    };

    private bool Learn(AdvanceGroup? only = null, bool supply = false)
    {
        var color = Turn.Current;
        var had = IboActive(color);
        var (picked, why) = PickAdvance(color, only);
        if (picked is not { } advance)
        {
            Tell(new(LogCode.IboNothingToLearn), why);
            Then(StepsFor(IboAction.Recruit));
            return true;
        }

        var stock = StockOf(color);
        var group = advance.Group();
        _advances.Add((color, advance));
        if (advance.Token() == Resource.CultureToken)
        {
            Gain(color, Resource.CultureToken);
        }

        List<IboStep> follow = [];
        var cubes = EventCubesLeft(color) - (supply ? 0 : 1);
        Turn.Cubes[color] = cubes > 0 ? cubes : EventCubes;
        if (cubes <= 0)
        {
            Turn.EventDue = color;
            Turn.Passed.Clear();
            follow.AddRange(new IboStepKind[]
                    { IboStepKind.EventDraw, IboStepKind.EventSign, IboStepKind.EventText, IboStepKind.EventEnd }
                .Select(kind => new IboStep(kind)));
        }

        Tell(new(LogCode.Advances, advance), why, stock);

        if (PieceOf(group) is { } piece)
        {
            follow.Add(new IboStep(IboStepKind.ScalePiece, Element: piece));
        }

        var count = AdvanceCount(color, group);
        if (group is AdvanceGroup.Agriculture or AdvanceGroup.Construction && count == 3)
        {
            follow.Add(new IboStep(IboStepKind.RevealWonder));
        }

        if (group is AdvanceGroup.Agriculture or AdvanceGroup.Construction || group.IsGovernment())
        {
            follow.Add(new IboStep(IboStepKind.WonderCheck));
        }

        if (count >= 3 && BonusOf(group) is { } bonus)
        {
            follow.Add(new IboStep(IboStepKind.Bonus, bonus));
        }

        follow.AddRange(IboAfterAdvance(color, group, had));
        Then([.. follow]);
        return true;
    }

    private bool PutOnScale(CityElement element) =>
        PutOnScale(Turn.Current, element, new(LogCode.IboScaleNote));

    private bool Bonus(IboAction? action)
    {
        var color = Turn.Current;
        // a card is not thrown away for an action that would find nothing to do
        if (action is not { } what || !IboCan(what) || Pile(color).FirstOrDefault() is not { } card)
        {
            Turn.IboDenyAsked = false;
            return false;
        }

        // the Japanese get to call it off first
        if (!Turn.IboDenyAsked && DenierOfIbo(color) is { } rival)
        {
            Turn.IboDenyAsked = true;
            Turn.Chores.Add(new Chore { Player = rival, Kind = ChoreKind.DenyIbo, Source = new(LogCode.OfSubterfuge), Other = color });
            Tell(new(LogCode.IboWantsExtra), new(LogCode.IboCanDeny, rival));
            Then(new IboStep(IboStepKind.Bonus, action));
            return true;
        }

        Turn.IboDenyAsked = false;
        Cards!.Discard(color, card.Id);
        Seal();
        Tell(what == IboAction.Civ ? new(LogCode.IboExtraCard) : new(LogCode.IboExtraAction, what),
            new(LogCode.IboBonusNote));
        Then(what == IboAction.Civ ? [new IboStep(IboStepKind.Card)] : StepsFor(what));
        return true;
    }

    // the action cards of an IBO, the top of its pile first
    private IEnumerable<Card> Pile(PlayerColor color) =>
        Cards?.Hand(color).Where(card => card.Kind == CardKind.Action && !Turn.Played.Any(p => p.Id == card.Id)) ?? [];

    // ----- the events its advances set off -----

    private Card? IboEventCard() => Turn.IboCard is { } id ? CardOf(id) : null;

    private bool DrawIboEvent()
    {
        var color = Turn.Current;
        var stock = StockOf(color);
        NewEvent(color);
        // where the drawer may take the sign alone, a die chooses for an IBO
        var die = Variants.Events == EventRule.Choice ? Die() : 0;
        Turn.SignOnly = die is >= 1 and <= 3;
        var said = TakeEvent(color);
        Turn.IboCard = _revealed?.Id;
        if (Turn.IboCard is null)
        {
            Turn.EventDue = null;
            return false;
        }

        LogText why = new(SignOnly ? LogCode.IboEventSignOnly : LogCode.IboEventWhole);
        if (die > 0)
        {
            why = LogText.Concat(new(LogCode.IboEventDie, die), why);
        }

        Tell(die > 0 && SignOnly ? LogText.Concat(said, new(LogCode.SignOnlyToo)) : said,
            LogText.Concat(new(LogCode.IboEventNote), why), stock);
        if (IboHas(color, CivPower.Astrology))
        {
            var had = StockOf(color);
            Gain(color, Resource.CultureToken);
            Tell(new(LogCode.IboAstrology), new(LogCode.PowerText, CivPower.Astrology), had);
        }

        return true;
    }

    private bool SeeToSign()
    {
        if (IboEventCard() is not { } card || Turn.EventDue is null)
        {
            return false;
        }

        var color = Turn.Current;
        if (IboMeetsSign(card))
        {
            Turn.Raided = true;
            return true;
        }

        switch (card.Icon)
        {
            case EventSign.Barbarians:
                Tell(new(LogCode.IboBarbariansSettle), new(LogCode.IboBarbariansSettleNote));
                Turn.Raid = new Raid { Player = color, Step = RaidStep.Settle };
                break;

            case EventSign.March:
                Tell(new(LogCode.IboBarbariansMarch), new(LogCode.IboBarbariansMarchNote));
                Turn.Raid = MarchRaid(color);
                break;

            case EventSign.Pirates:
                Tell(new(LogCode.IboPirates), new(LogCode.IboPiratesNote));
                Turn.Raid = new Raid { Player = color, Step = RaidStep.Recall, Count = PiratesPerRaid };
                break;

            case EventSign.Barren:
                return ExhaustScale();

            default:
                return false;
        }

        Turn.Raided = true;
        MoveOnRaid();
        return true;
    }

    // jałowa ziemia: the first building on the scale is spoilt, to show when it comes to be built
    private bool ExhaustScale()
    {
        var scale = Ibo(Turn.Current).Scale;
        var slot = scale.FindIndex(p => p is { Exhausted: false } && p.Element != CityElement.Settlement);
        if (slot < 0)
        {
            Tell(new(LogCode.IboNothingBarren), new(LogCode.IboNothingBarrenNote));
            return true;
        }

        var piece = scale[slot]!;
        scale[slot] = piece with { Exhausted = true };
        Tell(new(LogCode.IboScaleBarren, piece.Element), new(LogCode.IboScaleBarrenNote));
        return true;
    }

    private bool CarryOutText()
    {
        if (SignOnly || IboEventCard() is not { Happens: not null } card || Turn.EventDue is null)
        {
            return false;
        }

        var color = Turn.Current;
        Turn.Raided = true;
        Tell(new(LogCode.IboEventText, CardText(card.Id, card.Name)), new(LogCode.IboEventTextNote));
        BeforeTheStorm();
        Happen(card, color);
        MoveOnChores();
        AfterTheStorm();
        return true;
    }

    private bool CloseEvent()
    {
        var card = IboEventCard();
        if (card is null || Turn.EventDue is null)
        {
            Turn.IboCard = null;
            Turn.EventDue = null;
            return false;
        }

        if (card.Keepable && Humans.Any(CanKeepEvent))
        {
            Turn.IboAsk = new IboQuestion(card.Id);
            Tell(new(LogCode.IboAnyoneKeeps, CardText(card.Id, card.Name)), new(LogCode.IboKeepNote));
            return true;
        }

        PutEventAway();
        return false;
    }

    private void PutEventAway()
    {
        Turn.EventDue = null;
        Turn.IboCard = null;
        Cards?.SeeToEvent(false);
    }

    /// <summary>The players who could keep the card the IBO is asking about.</summary>
    public IReadOnlyList<PlayerColor> IboKeepers => Turn.IboAsk is null ? [] : [.. Humans.Where(CanKeepEvent)];

    public IboQuestion? IboAsk => Turn.IboAsk;

    public bool AnswerIboCard(PlayerColor? keeper)
    {
        if (Turn.IboAsk is null || (keeper is { } who && !IboKeepers.Contains(who)) || IboEventCard() is not { } card)
        {
            return false;
        }

        Act(() =>
        {
            Turn.IboAsk = null;
            if (keeper is { } player && PayToKeep(player, card))
            {
                Cards?.KeepEvent(player);
                Turn.EventDue = null;
                Turn.IboCard = null;
            }
            else
            {
                PutEventAway();
            }
        });
        Seal();
        return true;
    }

    // ----- the summary -----

    private bool CalmCities()
    {
        foreach (var city in Cities(Turn.Current))
        {
            var hex = this[city];
            hex.Mood = hex.Mood == Mood.Angry ? Mood.None : Mood.Happy;
            hex.Version++;
        }

        Tell(new(LogCode.IboCalms), new(LogCode.IboCalmsNote));
        return true;
    }

    private bool Traditions()
    {
        var color = Turn.Current;
        var culture = AdvanceCount(color, AdvanceGroup.Culture) / 2;
        if (culture == 0)
        {
            return false;
        }

        var stock = StockOf(color);
        Gain(color, Resource.CultureToken, culture);
        Tell(new(LogCode.IboTraditions), new(LogCode.IboTraditionsNote), stock);
        return true;
    }

    // every player has the same chance to begin. Of two that is the die of the solo rules, 1–3 the player and 4–6 the
    // IBO; of more, the same die would favor the IBO, so a lot is drawn among them all
    private bool ChooseFirst()
    {
        PlayerColor first;
        LogText note;
        if (TurnOrder.Count == 2)
        {
            var die = Die();
            first = die <= 3 ? TurnOrder.First(player => player != Turn.Current) : Turn.Current;
            note = new(LogCode.IboChoosesFirstNote, die);
        }
        else
        {
            first = Lot<PlayerColor>([.. TurnOrder]);
            note = new(LogCode.IboDrawsFirstNote);
        }

        Tell(new(LogCode.IboChoosesFirst, first), note);
        StartAge(first);
        return true;
    }
}
