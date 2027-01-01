namespace CoC.Game;

// the historical tables: a known map with its terrain given, its civilizations chosen and everybody
// starting as far along as the opening of the third age, with no second city yet
public sealed partial class GameState
{
    /// <summary>The scenario being played or drawn, if the table is one of them.</summary>
    public Scenario? Scenario { get; private set; }

    /// <summary>
    /// Replaces the map with a scenario: its fields and terrain, its players by their seats, going clockwise,
    /// their civilizations and what each of them starts with. The map can still be drawn on afterwards;
    /// the scenario and its starting packages stay until a standard table or an empty map replaces them.
    /// </summary>
    public bool UseScenario(Scenario scenario)
    {
        if (Phase != GamePhase.MapSetup || !Enum.IsDefined(scenario))
        {
            return false;
        }

        LayScenario(scenario);
        Notify();
        return true;
    }

    private void LayScenario(Scenario scenario)
    {
        var table = Scenarios.For(scenario);
        Scenario = scenario;
        _starts.Clear();
        Build(table.Width, table.Height);
        foreach (var field in table.Fields)
        {
            var hex = this[field.Coord];
            hex.Terrain = field.Terrain;
            hex.IsStartTile = field.IsStartTile;
        }

        CivilizationMode = CivilizationMode.Chosen;
        foreach (var (seat, color) in table.Seats.Zip(StandardMap.SeatOrder))
        {
            _starts[new HexCoord(seat.Column, seat.Row)] = color;
            _civilizations[color] = seat.Start.Civilization;
            ForgetLeaders(color);
        }

        StartingSet = new StartingSet();
        _division = table.Fields.ToDictionary(field => field.Coord, field => field.Region);
        SeatClockwise();
        DrawStartingPieces();
    }

    // the scenario once more, with the civilizations the players had where they were not the ones it names
    private void LayScenarioAgain(Scenario scenario)
    {
        var (mode, chosen) = (CivilizationMode, new Dictionary<PlayerColor, Civilization>(_civilizations));
        LayScenario(scenario);
        CivilizationMode = mode;
        var seated = _starts.Values.ToList();
        if (seated.All(chosen.ContainsKey) && seated.Select(color => chosen[color]).Distinct().Count() == seated.Count)
        {
            foreach (var color in seated)
            {
                _civilizations[color] = chosen[color];
            }
        }
    }

    // for a save, which keeps the name so that a map being drawn gets its packages back
    internal void RestoreScenario(Scenario? scenario) =>
        Scenario = scenario is { } known && Enum.IsDefined(known) ? known : null;

    /// <summary>What the color starts with in the scenario, by its seat; none outside one.</summary>
    internal ScenarioStart? ScenarioStartOf(PlayerColor color)
    {
        if (Scenario is not { } scenario)
        {
            return null;
        }

        var seat = Array.IndexOf(StandardMap.SeatOrder, color);
        var seats = Scenarios.For(scenario).Seats;
        return seat >= 0 && seat < seats.Length ? seats[seat].Start : null;
    }

    // the map as the scenario lays it, wherever it lies: the same fields and the same seats taken
    internal bool IsLikeScenario()
    {
        if (Scenario is not { } scenario)
        {
            return false;
        }

        var table = Scenarios.For(scenario);
        return _starts.Count == table.Seats.Length
               && table.Seats.Zip(StandardMap.SeatOrder)
                   .All(seat => _starts.TryGetValue(new HexCoord(seat.First.Column, seat.First.Row), out var owner)
                                && owner == seat.Second)
               && _hexes.Where(h => h.IsField).Select(h => h.Coord).ToHashSet()
                   .SetEquals(table.Fields.Select(field => field.Coord));
    }
}
