namespace CoC.Game;

/// <summary>
/// The summary between ages. Every step is taken by all players in turn order before the next one: the objectives met
/// (by themselves, but for a choice of which card to use), a free advance, razing a city of size one,
/// changing government, and then choosing who starts the next age. Once the free advances are taken, every player
/// draws an action and an objective card. After the sixth age, or once a player has no city left, the game is over
/// once the objectives are settled.
/// </summary>
public sealed partial class GameState
{
    private void StartSummary(bool forced = false)
    {
        ResetTurn();
        var last = forced || Turn.Age >= LastAge || Players.Any(player => !CityHexes(player).Any());
        // set before the objectives are looked at: some ask about the age in its status phase only
        Turn.Stage = GameStage.Summary;
        SettleStanding(last);
        if (last)
        {
            Turn.Stage = GameStage.Over;
        }

        TellIboObjectives();
        if (last)
        {
            Write(Turn.First, null, new(LogCode.GameOver, Ruling()), []);
            return;
        }

        Turn.Step = TurnOrder.Any(player => Contested(player).Count > 0 || Offers(player).Count > 0
                                            || HasIboObjectives(player))
            ? SummaryStep.Objectives
            : SummaryStep.FreeAdvance;
        Turn.Current = Turn.First;
        if (!HasSummaryChoice())
        {
            NextInSummary();
        }
    }

    private bool InSummary(SummaryStep step) =>
        Phase == GamePhase.Play && Turn.Stage == GameStage.Summary && Turn.Step == step;

    // on to the next player, or after the last one to the next step; nobody is asked when there is nothing to choose
    private void NextInSummary()
    {
        var order = TurnOrder.ToList();
        do
        {
            var next = order.IndexOf(Turn.Current) + 1;
            if (next < order.Count)
            {
                Turn.Current = order[next];
            }
            else
            {
                Turn.Step++;
                if (Turn.Step == SummaryStep.RazeCity)
                {
                    DealToAll(new(LogCode.SummaryCards));
                }

                Turn.Current = Turn.Step == SummaryStep.FirstPlayer ? Chooser : Turn.First;
            }
        }
        while (!HasSummaryChoice());
    }

    private bool HasSummaryChoice() => IsIbo(Turn.Current) ? HasIboSummaryStep() : Turn.Step switch
    {
        SummaryStep.Objectives => Contested(Turn.Current).Count > 0 || Offers(Turn.Current).Count > 0,
        SummaryStep.FreeAdvance => HasNewAdvance(),
        // the short game gives everybody a second one, once all have had their first
        SummaryStep.SecondAdvance => Variants.Length == GameLength.Short && HasNewAdvance(),
        SummaryStep.RazeCity => RazableCities().Count > 0,
        SummaryStep.Government => GovernmentChoices().Count > 0,
        _ => true,
    };

    // what stands in for the steps of the summary with an IBO
    private bool HasIboSummaryStep() => Turn.Step switch
    {
        SummaryStep.Objectives => HasIboObjectives(Turn.Current),
        SummaryStep.FreeAdvance => CanLearn(Turn.Current),
        SummaryStep.SecondAdvance => Variants.Length == GameLength.Short && CanLearn(Turn.Current),
        SummaryStep.RazeCity => Cities(Turn.Current).Count > 0,
        SummaryStep.Government => AdvanceCount(Turn.Current, AdvanceGroup.Culture) >= 2,
        _ => true,
    };

    private bool HasNewAdvance() =>
        Enum.GetValues<Advance>().Any(a => CheckNewAdvance(Turn.Current, a) == TurnRefusal.None);

    /// <summary>Whether the step under way gives the current player an advance for nothing.</summary>
    public bool InFreeAdvance => InSummary(SummaryStep.FreeAdvance) || InSummary(SummaryStep.SecondAdvance);

    /// <summary>Whether what the step offers can be left out: a free advance has to be taken.</summary>
    public bool CanSkipSummaryStep =>
        Phase == GamePhase.Play && Turn.Stage == GameStage.Summary && !Turn.SummaryHeld && !IsIbo(Turn.Current)
        && Turn.Step is not (SummaryStep.FreeAdvance or SummaryStep.SecondAdvance or SummaryStep.FirstPlayer);

    /// <summary>Leaves out what the step offers the current player.</summary>
    public bool SkipSummaryStep()
    {
        if (!CanSkipSummaryStep)
        {
            return false;
        }

        Keep(NextInSummary);
        return true;
    }

    /// <summary>The summary waits for the event a free advance brought to be seen to.</summary>
    public bool SummaryHeld => Turn.Stage == GameStage.Summary && Turn.SummaryHeld;

    public bool CanContinueSummary => SummaryHeld && Phase == GamePhase.Play && Turn.EventDue is null && !IsBusy;

    public bool ContinueSummary()
    {
        if (!CanContinueSummary)
        {
            return false;
        }

        Keep(() =>
        {
            Turn.SummaryHeld = false;
            NextInSummary();
        });
        return true;
    }

    public TurnRefusal CheckFreeAdvance(Advance advance) =>
        !InFreeAdvance || IsIbo(Turn.Current) || (Turn.SummaryHeld && Turn.EventDue is null) ? TurnRefusal.NotNow
        // the event an earlier free advance brought is seen to first
        : Turn.EventDue is not null ? TurnRefusal.RaidPending
        : CheckNewAdvance(Turn.Current, advance);

    public bool TakeFreeAdvance(Advance advance)
    {
        if (CheckFreeAdvance(advance) != TurnRefusal.None)
        {
            return false;
        }

        var player = Turn.Current;
        Keep(() =>
        {
            var stock = StockOf(player);
            // the cube of the second one comes from the supply, not off the event track
            var follow = GainAdvance(player, advance, cube: Turn.Step != SummaryStep.SecondAdvance);
            Write(player, null, new(LogCode.FreeAdvance, advance), Changes(player, stock));
            if (follow is not null)
            {
                Write(player, null, follow, []);
            }

            if (Turn.EventDue is not null || IsBusy)
            {
                Turn.SummaryHeld = true;
            }
            else
            {
                NextInSummary();
            }
        });
        return true;
    }

    /// <summary>The player's cities that are nothing but a settlement; a player's only city is never burned.</summary>
    public IReadOnlyList<HexCoord> RazableCities() =>
        !InSummary(SummaryStep.RazeCity) || IsIbo(Turn.Current) || CityHexes(Turn.Current).Count() < 2
            ? []
            : [.. CityHexes(Turn.Current).Where(h => h.CitySize == 1).Select(h => h.Coord)];

    /// <summary>A city of size one goes for one gold.</summary>
    public bool Raze(HexCoord city)
    {
        if (!RazableCities().Contains(city))
        {
            return false;
        }

        var player = Turn.Current;
        var name = StoredCityName(city);
        Keep(() =>
        {
            var stock = StockOf(player);
            var hex = this[city];
            hex.Raze();
            Gain(player, Resource.Gold);
            Write(player, null, new(LogCode.Razes, name), Changes(player, stock));
            NextInSummary();
        });
        return true;
    }

    /// <summary>The current government of the player, when they have one.</summary>
    public AdvanceGroup? Government(PlayerColor player) =>
        Enum.GetValues<AdvanceGroup>()
            .Where(g => g.IsGovernment() && AdvanceCount(player, g) > 0)
            .Select(g => (AdvanceGroup?)g)
            .FirstOrDefault();

    /// <summary>The forms of government the current player could move their advances to.</summary>
    public IReadOnlyList<AdvanceGroup> GovernmentChoices()
    {
        var player = Turn.Current;
        return !InSummary(SummaryStep.Government) || IsIbo(player) || Government(player) is not { } now
            ? []
            : [.. OtherGovernments(player, now)];
    }

    // the forms besides the present one that the player's advances could be moved to
    private IEnumerable<AdvanceGroup> OtherGovernments(PlayerColor player, AdvanceGroup now) =>
        Enum.GetValues<AdvanceGroup>()
            .Where(g => g.IsGovernment() && g != now && HasAdvance(player, g.Requirement()!.Value));

    // the cubes of the old form go to the first advance of the new one and to the others named
    private void MoveGovernment(PlayerColor player, AdvanceGroup from, AdvanceGroup to, IEnumerable<Advance> others)
    {
        foreach (var old in from.All())
        {
            _advances.Remove((player, old));
        }

        foreach (var advance in others.Prepend(to.Top()))
        {
            _advances.Add((player, advance));
        }
    }

    /// <summary>
    /// Moves all the government cubes over to another form: its first advance and as many others as asked for, which
    /// has to make up the number there was.
    /// </summary>
    public bool ChangeGovernment(AdvanceGroup to, IReadOnlyList<Advance> others)
    {
        var player = Turn.Current;
        if (!GovernmentChoices().Contains(to) || Government(player) is not { } now
            || others.Count != AdvanceCount(player, now) - 1 || others.Distinct().Count() != others.Count
            || others.Any(a => a.Group() != to || a == to.Top()))
        {
            return false;
        }

        Keep(() =>
        {
            MoveGovernment(player, now, to, others);
            var stock = StockOf(player);
            ShedIdeas(player);
            Write(player, null, new(LogCode.Government, now, to), Changes(player, stock));
            NextInSummary();
        });
        return true;
    }

    /// <summary>The mood and culture tokens together, which decide who names the first player.</summary>
    public int Tokens(PlayerColor player) =>
        Amount(player, Resource.MoodToken) + Amount(player, Resource.CultureToken);

    /// <summary>What the color puts up for that say: its tokens, of which an IBO counts the culture alone.</summary>
    public int Bid(PlayerColor player) => IsIbo(player) ? Amount(player, Resource.CultureToken) : Tokens(player);

    /// <summary>
    /// Who says who starts the next age: the most mood and culture tokens; a tie goes to the present first player if
    /// among them, else to the first of them after that one.
    /// </summary>
    public PlayerColor Chooser => LighthouseKeeper is { } keeper && Players.Contains(keeper)
        ? keeper
        : TurnOrder.MaxBy(Bid);

    /// <summary>Whether the great lighthouse, not the tokens, gives that say.</summary>
    public bool ChooserByLighthouse => Chooser != TurnOrder.MaxBy(Bid);

    /// <summary>Names the first player of the next age, which then begins.</summary>
    public bool ChooseFirstPlayer(PlayerColor first)
    {
        if (!InSummary(SummaryStep.FirstPlayer) || !Players.Contains(first) || IsIbo(Turn.Current))
        {
            return false;
        }

        Keep(() =>
        {
            Write(Turn.Current, null, new(LogCode.FirstPlayer, first), []);
            StartAge(first);
        });
        return true;
    }

    private void StartAge(PlayerColor first)
    {
        Turn.Age++;
        Turn.Round = 1;
        Turn.Stage = GameStage.Turns;
        Turn.First = first;
        Turn.Current = first;
        // a battle of a free advance's raid was not fought in this turn
        ResetTurn();
        if (EndsByThrow())
        {
            StartSummary(forced: true);
        }
        else
        {
            BeginTurn();
        }
    }

    /// <summary>
    /// Victory points as far as the table shows them: one for a settlement or building of the player's color, half
    /// for an advance (one of the civilization too), what the wonders are worth, two for an enemy leader killed, one
    /// for a rune stone, half for a captive and two for an objective met. Events add what their cards are worth.
    /// </summary>
    public decimal Points(PlayerColor player) => Score(player).Sum(part => part.Points);

    /// <summary>
    /// The points of a player by what brought them: first the six kinds the rules list, in their order, then what a
    /// civilization or a leader adds.
    /// </summary>
    public IReadOnlyList<(ScoreKind Kind, decimal Points)> Score(PlayerColor player) =>
    [
        (ScoreKind.Settlements, SettlementPoints(player)),
        (ScoreKind.Advances, AdvancePoints(player)),
        (ScoreKind.Objectives, CardPoints(player, CardKind.Objective) + TrophyPoints(player, asObjective: true)),
        (ScoreKind.Wonders, CardPoints(player, CardKind.Wonder)),
        (ScoreKind.Events, TrophyPoints(player, asObjective: false)),
        (ScoreKind.Leaders, 2 * Turn.Slain.Count(color => color == player)),
        (ScoreKind.Runestones, Turn.Runestones.Count(color => color == player)),
        (ScoreKind.Captives, 0.5m * Amount(player, Resource.Captive)),
        (ScoreKind.Druids, Turn.Druids.Count(token => token.Color == player)),
        (ScoreKind.Abilities, Turn.Claims.Count(color => color == player) + CivPoints(player)),
    ];

    private decimal TrophyPoints(PlayerColor player, bool asObjective) =>
        Turn.Trophies.Where(trophy => trophy.Player == player && trophy.AsObjective == asObjective)
            .Sum(trophy => trophy.Points);

    /// <summary>
    /// The points the cards of a kind have brought: objectives met, what the wonders are worth, what event cards have
    /// left in front of the player.
    /// </summary>
    public decimal CardPoints(PlayerColor player, CardKind kind) => kind switch
    {
        CardKind.Objective => ObjectivePoints * ObjectivesMet(player),
        CardKind.Wonder => WonderPoints(player),
        CardKind.Event => Turn.Trophies.Where(trophy => trophy.Player == player).Sum(trophy => trophy.Points),
        _ => 0,
    };

    // those on the cards of a player, and those an IBO is taken to have met
    private int ObjectivesMet(PlayerColor player) =>
        Turn.Achieved.Count(done => done.Player == player) + IboObjectivesMet(player);

    /// <summary>
    /// Who has won, as the rules break a tie: the great pyramids first, then the points for settlements and buildings,
    /// for advances, for objectives, for wonders, for event cards and for leaders slain. Those still level share.
    /// </summary>
    public IReadOnlyList<PlayerColor> Winners
    {
        get
        {
            var best = Players.Max(Points);
            List<PlayerColor> level = [.. TurnOrder.Where(player => Points(player) == best)];
            if (level.Count > 1
                && level.Where(player => Turn.FallenPyramid == player
                                         || WonderWorths(player).Any(w => w.Wonder == Wonder.Pyramid)).ToList()
                    is { Count: 1 } builder)
            {
                return builder;
            }

            // rune stones are counted with the objectives
            ScoreKind[][] list =
            [
                [ScoreKind.Settlements], [ScoreKind.Advances], [ScoreKind.Objectives, ScoreKind.Runestones],
                [ScoreKind.Wonders], [ScoreKind.Events], [ScoreKind.Leaders],
            ];
            var scores = level.ToDictionary(player => player, Score);
            foreach (var kinds in list)
            {
                decimal Part(PlayerColor player) =>
                    scores[player].Where(part => kinds.Contains(part.Kind)).Sum(part => part.Points);

                var most = level.Max(Part);
                level = [.. level.Where(player => Part(player) == most)];
            }

            return level;
        }
    }

    /// <summary>The players from the winner down: by points, and among those level whoever wins the tie first.</summary>
    public IReadOnlyList<PlayerColor> Standings
    {
        get
        {
            var winners = Winners;
            return [.. TurnOrder.OrderByDescending(Points).ThenByDescending(player => winners.Contains(player))];
        }
    }

    public string Verdict => LogPolish.Of(Ruling(), this);

    // who has won, or who shares the first place
    private LogText Ruling() =>
        Winners is { Count: 1 } one
            ? new(LogCode.WinsGame, one[0], Points(one[0]))
            : new(LogCode.DrawnGame, LogText.List(LogCode.Ands, Winners.Select(winner => (object)winner)),
                Points(Winners[0]));

    private decimal SettlementPoints(PlayerColor player) =>
        _hexes.Sum(h => h.CityElements.Values.Count(color => color == player))
        // with city independence a port is worth a point and a half
        + (Has(player, CivPower.CityIndependence) || IboHas(player, CivPower.CityIndependence)
            ? 0.5m * _hexes.Count(h => h.CityElements.TryGetValue(CityElement.Port, out var owner) && owner == player)
            : 0);

    // and a government advance nothing
    private decimal AdvancePoints(PlayerColor player) =>
        0.5m * (_advances.Count(a => a.Color == player
                                     && !(Has(player, CivPower.CityIndependence) && a.Advance.Group().IsGovernment()))
                + CivAdvanceCount(player));

    // what leaders change about the score
    private decimal CivPoints(PlayerColor player)
    {
        var points = 0m;

        // Cnut's city is worth half a point for every field between it and where its people started
        if (LeaderOnMap(player) == Leader.Cnut && FindLeader(player) is { } at
            && this[at].CityOwner == player
            && Turn.Homes.TryGetValue(player, out var home))
        {
            points += 0.5m * Steps(home, at);
        }

        // the leaders of an IBO count at the end of the game, wherever they stand
        if (Turn.Stage == GameStage.Over && IboLeader(player) == Leader.Cnut
            && Turn.Homes.TryGetValue(player, out var from))
        {
            points += 0.5m * Cities(player).Select(city => Steps(from, city)).DefaultIfEmpty(0).Max();
        }

        if (Turn.Stage == GameStage.Over && IboLeader(player) == Leader.Eric)
        {
            var sailed = new HashSet<HexCoord>();
            foreach (var fleet in _hexes.Where(h => h.Units.ContainsKey((player, UnitType.Ship))))
            {
                if (!sailed.Contains(fleet.Coord))
                {
                    points++;
                    sailed.UnionWith(Waters(fleet.Coord));
                    sailed.Add(fleet.Coord);
                }
            }
        }

        return points;
    }
}
