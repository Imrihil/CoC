namespace CoC.Game;

/// <summary>How the players get their civilizations when the map is accepted.</summary>
public enum CivilizationMode
{
    None,
    Chosen,
    Random,
}

public sealed partial class GameState
{
    private readonly SortedDictionary<PlayerColor, Civilization> _civilizations = [];

    /// <summary>
    /// Chosen means that each player has one from the start, drawn for them as they join until another is picked;
    /// random, that everybody gets one by lot as the map is accepted. The picks are kept while the mode is another,
    /// until the chosen ones are asked for again.
    /// </summary>
    public CivilizationMode CivilizationMode { get; private set; }

    /// <summary>What the proposed civilizations are drawn with.</summary>
    internal Random Lots { get; set; } = Random.Shared;

    /// <summary>
    /// Only while the map is drawn. Asking for the chosen ones draws them anew, also when they are chosen already.
    /// </summary>
    public bool SetCivilizationMode(CivilizationMode mode)
    {
        var redraw = mode == CivilizationMode.Chosen;
        if (Phase != GamePhase.MapSetup || (CivilizationMode == mode && !redraw) || !Enum.IsDefined(mode))
        {
            return false;
        }

        if (redraw)
        {
            foreach (var color in _civilizations.Keys)
            {
                ForgetLeaders(color);
            }

            _civilizations.Clear();
        }

        CivilizationMode = mode;
        ProposeCivilizations();
        Notify();
        return true;
    }

    // when the players are to choose, whoever is at the table without one is offered one by lot
    internal void ProposeCivilizations()
    {
        if (Phase != GamePhase.MapSetup)
        {
            return;
        }

        foreach (var color in Seating.Where(color =>
                     CivilizationMode == CivilizationMode.Chosen && Players.Contains(color)))
        {
            // one who left the table and is back keeps what they had, unless somebody has taken it since
            if (_civilizations.TryGetValue(color, out var had) && !IsTaken(had, color))
            {
                continue;
            }

            var free = Enum.GetValues<Civilization>().Except(_civilizations.Values).ToList();
            _civilizations[color] = free[Lots.Next(0, free.Count)];
        }

        ShapeStartTiles();
    }

    // Some civilizations start on a tile of their own, as their boards draw it. Every starting tile has a plain,
    // where the player starts, and mountains at one end; the field across from the plain and the other end are what
    // differs: here as (across, end).
    private static readonly (Terrain Across, Terrain End) CommonStart = (Terrain.Wasteland, Terrain.Forest);

    private static readonly Dictionary<Civilization, (Terrain Across, Terrain End)> OwnStarts = new()
    {
        [Civilization.Carthage] = (Terrain.Water, Terrain.Forest),
        [Civilization.Egypt] = (Terrain.Wasteland, Terrain.Wasteland),
        [Civilization.Maya] = (Terrain.Mountains, Terrain.Forest),
        [Civilization.Phoenicians] = (Terrain.Water, Terrain.Forest),
        [Civilization.Vikings] = (Terrain.Water, Terrain.Forest),
    };

    // Only a tile that is one of the boards' is changed, so what was painted by hand stays. Dealt says that the
    // civilizations are the ones to be played, however they were chosen.
    private void ShapeStartTiles(bool dealt = false)
    {
        // a scenario map has its terrain given, starting tiles and all
        if (Phase != GamePhase.MapSetup || Scenario is not null)
        {
            return;
        }

        foreach (var tile in Tiling.Groups(_hexes.Where(h => h.IsStartTile).Select(h => h.Coord)))
        {
            if (RegionTiles.Order(tile.ToList()) is not { } order)
            {
                continue;
            }

            // the ends of the tile are the first and the last of the order, the long side lies between the other two
            var (plain, across) = this[order[1]].Terrain == Terrain.Plain ? (order[1], order[2]) : (order[2], order[1]);
            var (peaks, end) = this[order[0]].Terrain == Terrain.Mountains ? (order[0], order[3]) : (order[3], order[0]);
            var has = (this[across].Terrain, this[end].Terrain);
            if (this[plain].Terrain != Terrain.Plain || this[peaks].Terrain != Terrain.Mountains
                || (has != CommonStart && !OwnStarts.ContainsValue(has)))
            {
                continue;
            }

            // whoever starts on the plain of the tile, or failing that anywhere on it
            var color = order.Prepend(plain).Where(_starts.ContainsKey).Select(at => (PlayerColor?)_starts[at])
                .FirstOrDefault();
            var shape = (dealt || CivilizationMode == CivilizationMode.Chosen)
                        && color is { } player && CivilizationOf(player) is { } civilization
                        && OwnStarts.TryGetValue(civilization, out var own)
                ? own
                : CommonStart;
            foreach (var (at, terrain) in new[] { (across, shape.Across), (end, shape.End) })
            {
                if (this[at].Terrain != terrain && !_starts.ContainsKey(at))
                {
                    this[at].Terrain = terrain;
                    this[at].Version++;
                }
            }
        }
    }

    // as the map is accepted; with nothing to draw with, only the picked ones are dealt
    private void DealCivilizations(Random? draw)
    {
        var picked = CivilizationMode == CivilizationMode.Chosen
            ? _civilizations.Where(pick => IsSeated(pick.Key)).ToList()
            : [];
        _civilizations.Clear();
        foreach (var (color, civilization) in picked)
        {
            _civilizations[color] = civilization;
        }

        if (CivilizationMode == CivilizationMode.None || draw is null)
        {
            return;
        }

        foreach (var color in Seating.Where(color => Players.Contains(color) && !_civilizations.ContainsKey(color)))
        {
            var free = Enum.GetValues<Civilization>().Except(_civilizations.Values).ToList();
            _civilizations[color] = free[draw.Next(0, free.Count)];
        }
    }

    internal IReadOnlyDictionary<PlayerColor, Civilization> ChosenCivilizations => _civilizations;

    public Civilization? CivilizationOf(PlayerColor color) =>
        _civilizations.TryGetValue(color, out var civilization) ? civilization : null;

    /// <summary>
    /// Whether another player of this game holds the civilization; there is one board of each.
    /// </summary>
    public bool IsTaken(Civilization civilization, PlayerColor color) =>
        _civilizations.Any(chosen => chosen.Value == civilization && chosen.Key != color && IsSeated(chosen.Key));

    // while the map is drawn, those with a field to start on are the players
    private bool IsSeated(PlayerColor color) =>
        Phase == GamePhase.Play ? Plays(color) : _starts.Count == 0 || _starts.Values.Contains(color);

    /// <summary>Gives the player a civilization, or takes it away. Its leaders start over.</summary>
    public bool SetCivilization(PlayerColor color, Civilization? civilization)
    {
        if (color == PlayerColor.Barbarians || CivilizationOf(color) == civilization
            || (civilization is { } wanted && (!Enum.IsDefined(wanted) || IsTaken(wanted, color))))
        {
            return false;
        }

        if (civilization is { } chosen)
        {
            // somebody who no longer plays gives it up
            foreach (var other in _civilizations.Where(c => c.Value == chosen).Select(c => c.Key).ToList())
            {
                _civilizations.Remove(other);
                ForgetLeaders(other);
            }

            _civilizations[color] = chosen;
            // picking one for a player says how they are to be had
            if (Phase == GamePhase.MapSetup)
            {
                CivilizationMode = CivilizationMode.Chosen;
            }
        }
        else
        {
            _civilizations.Remove(color);
        }

        ForgetLeaders(color);
        ShapeStartTiles();
        ForgetUndo();
        Notify();
        return true;
    }

    /// <summary>Whether the player's advances have brought this one of their civilization.</summary>
    public bool HasCivAdvance(PlayerColor color, CivAdvance advance) =>
        advance.With is { } with
            ? HasAdvance(color, with) || Turn.Overthrown.GetValueOrDefault(color)?.Contains(with) == true
            // anarchy takes the government, not what the civilization learnt of it
            : Government(color) is not null || Turn.Anarchy.ContainsKey(color);

    private int CivAdvanceCount(PlayerColor color) =>
        CivilizationOf(color)?.Advances().Count(advance => HasCivAdvance(color, advance)) ?? 0;

    /// <summary>
    /// The three leaders the player can have in this game: those of their civilization, or with alternative history
    /// those dealt to them; none without either.
    /// </summary>
    public IReadOnlyList<CivLeader> LeadersOf(PlayerColor color) =>
        Turn.Dealt.TryGetValue(color, out var dealt) ? [.. dealt.Select(leader => leader.LeaderCard())]
        : CivilizationOf(color)?.Leaders() ?? [];

    // what was had of the civilization goes with it; leaders dealt do not come from there
    private void ForgetLeaders(PlayerColor color)
    {
        if (!Turn.Dealt.ContainsKey(color))
        {
            Turn.Leaders.Remove(color);
            Turn.LostLeaders.Remove(color);
        }
    }

    // alternative history: all the leaders shuffled into one deck, three of them to each player
    private void DealLeaders(Random draw)
    {
        var deck = Enum.GetValues<Leader>();
        draw.Shuffle(deck);
        var at = 0;
        foreach (var color in TurnOrder)
        {
            Turn.Dealt[color] = [.. deck.Skip(at).Take(Civilizations.LeadersEach)];
            at += Civilizations.LeadersEach;
        }
    }

    /// <summary>The leaders the player has had, in the order they came; a discarded one does not come back.</summary>
    public IReadOnlyList<int> LeadersDrawn(PlayerColor color) =>
        Turn.Leaders.TryGetValue(color, out var drawn) ? drawn : [];

    /// <summary>Which leader is on the map: the one had last, while their figure stands there.</summary>
    public int? CurrentLeader(PlayerColor color) =>
        LeadersDrawn(color) is [.., var last] && StateOf(color, last) == LeaderState.OnMap ? last : null;

    public LeaderState StateOf(PlayerColor color, int leader)
    {
        var drawn = LeadersDrawn(color);
        if (!drawn.Contains(leader))
        {
            return LeaderState.Pool;
        }

        // only the one had last can still lead, unless they have fallen or were given up
        return drawn[^1] != leader || Turn.LostLeaders.GetValueOrDefault(color)?.Contains(leader) == true
            ? LeaderState.Lost
            : FindLeader(color) is null ? LeaderState.Chosen : LeaderState.OnMap;
    }

    // whoever fell is remembered, so that no figure put on the map afterwards is taken for theirs
    private void RememberLost(PlayerColor color)
    {
        if (LeadersDrawn(color) is [.., var leader])
        {
            Turn.LostLeaders[color] = [.. (Turn.LostLeaders.GetValueOrDefault(color) ?? []).Union([leader])];
        }
    }

    private bool AllLeadersLost(PlayerColor color) =>
        Enumerable.Range(0, Civilizations.LeadersEach).All(leader => StateOf(color, leader) == LeaderState.Lost);

    private bool HasNoLeaderLeft(PlayerColor color) =>
        Turn.Leaderless.Contains(color)
        || (LeadersOf(color).Count > 0 && LeadersDrawn(color).Count >= Civilizations.LeadersEach);

    /// <summary>The places of the leaders the player has not had yet.</summary>
    public IReadOnlyList<int> LeadersLeft(PlayerColor color) =>
        LeadersOf(color).Count == 0
            ? []
            : [.. Enumerable.Range(0, Civilizations.LeadersEach).Except(LeadersDrawn(color))];

    // one of those the player has not had yet, by lot
    private LogText? DrawLeader(PlayerColor color, Random random)
    {
        var left = LeadersLeft(color);
        return left.Count == 0 ? null : TakeLeader(color, left[random.Next(0, left.Count)]);
    }

    private LogText TakeLeader(PlayerColor color, int leader)
    {
        Turn.Leaders[color] = [.. LeadersDrawn(color), leader];
        return new(LogCode.LeaderDrawn, LeadersOf(color)[leader].Leader);
    }

    /// <summary>
    /// Whether the figure on the map can be said by hand to be this leader: one still to be had, while there is a
    /// figure at all.
    /// </summary>
    public bool CanChooseLeader(PlayerColor color, int leader) =>
        Phase == GamePhase.Play && LeadersOf(color).Count > 0 && leader is >= 0 and < Civilizations.LeadersEach
        && StateOf(color, leader) == LeaderState.Pool && FindLeader(color) is not null;

    /// <summary>To put right a table that was not played here; whoever the figure stood for until now is gone.</summary>
    public bool ChooseLeader(PlayerColor color, int leader)
    {
        if (!CanChooseLeader(color, leader))
        {
            return false;
        }

        Turn.Leaders[color] = [.. LeadersDrawn(color), leader];
        ForgetUndo();
        Notify();
        return true;
    }

    /// <summary>By hand too: gives up the leader chosen, whose figure is not on the map.</summary>
    public bool DiscardLeader(PlayerColor color, int leader)
    {
        if (Phase != GamePhase.Play || StateOf(color, leader) != LeaderState.Chosen)
        {
            return false;
        }

        RememberLost(color);
        ForgetUndo();
        Notify();
        return true;
    }

    /// <summary>By hand too: puts one who is gone back among those to be had.</summary>
    public bool ReturnLeader(PlayerColor color, int leader)
    {
        if (Phase != GamePhase.Play || StateOf(color, leader) != LeaderState.Lost)
        {
            return false;
        }

        var drawn = LeadersDrawn(color);
        // whoever was replaced stays gone, though no longer followed by the one who replaced them
        var lost = drawn.SkipLast(1).Union(Turn.LostLeaders.GetValueOrDefault(color) ?? []);
        Turn.LostLeaders[color] = [.. lost.Where(had => had != leader)];
        Turn.Leaders[color] = [.. drawn.Where(had => had != leader)];
        ForgetUndo();
        Notify();
        return true;
    }

    // for a save; one from before there were modes had civilizations only where they were picked
    internal void RestoreCivilizationMode(CivilizationMode? mode) =>
        CivilizationMode = mode is { } saved && Enum.IsDefined(saved) ? saved
            : _civilizations.Count > 0 ? CivilizationMode.Chosen
            : CivilizationMode.None;

    // for a save: whatever cannot be is left out
    internal bool TryRestoreCivilizations(IReadOnlyDictionary<PlayerColor, Civilization> chosen)
    {
        _civilizations.Clear();
        foreach (var (color, civilization) in chosen)
        {
            if (color == PlayerColor.Barbarians || !Enum.IsDefined(color) || !Enum.IsDefined(civilization))
            {
                return false;
            }

            _civilizations[color] = civilization;
        }

        return true;
    }
}

// how players are spoken of: by their civilizations, where the game has them
public sealed partial class GameState
{
    public string Called(PlayerColor color) => Labels.Named(this, color);

    /// <summary>The line of the history, with its players named as this game names them.</summary>
    public string TextOf(LogEntry entry) => LogPolish.Of(entry.Says, this);

    /// <summary>What the history says when the line is pointed at, if anything.</summary>
    public string? NoteOf(LogEntry entry) => entry.Why is null ? null : LogPolish.Of(entry.Why, this);
}
