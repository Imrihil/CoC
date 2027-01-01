namespace CoC.Game;

// What a position is worth in points, for a bot that plans a whole turn and compares where its plans leave it.
// The points on the table, what is held beside them, and what stands to be lost before the color moves again:
// a plan that ends with a city open to an army that can take it is worth that much less, however much it gained.
// Each part is weighed on its own: the weights were fitted to sixty self-play games, by how much of the final
// margin a part held at the start of a turn went on to explain, then shrunk halfway back to one, as the fitted
// weights alone played worse than the shrunk ones. The store was worth nearly twice its face, cards in hand
// less than theirs. With the position calibrated, a wider beam search helps where it overfitted before.
public sealed partial class HeuristicBrain2
{
    // the parts of a position, in the order PositionParts returns them
    internal static double PosStore = 1.86;
    internal static double PosAdvances = 0.85;
    internal static double PosCities = 1.09;
    internal static double PosUnits = 1.20;
    internal static double PosCards = 0.65;
    internal static double PosRivals = 0.46;

    // an expected loss counts in full at the end of a turn: the points, and the turn spent taking the city back
    internal static double Safety = 0.70;
    internal static double PosEvent = 1;
    internal static double PosDiversity = 0.5;
    internal static double PosPressure = 0.3;
    internal static double PosMood = 1;
    internal static double PosArmy = 0.5;
    internal static double PosIncome = 0.4;

    /// <summary>What the position is worth to the color, in points, safety of its cities counted in.</summary>
    internal static double Position(GameState game, PlayerColor color)
    {
        var parts = PositionParts(game, color);
        return parts[0]
               + PosStore * parts[1]
               + PosAdvances * parts[2]
               + PosCities * parts[3]
               + PosUnits * parts[4]
               + PosCards * parts[5]
               + PosRivals * parts[6]
               + Safety * parts[7]
               + PosGoals * parts[8]
               + PosEvent * parts[9]
               + PosDiversity * parts[10]
               + PosPressure * parts[11]
               + PosMood * parts[12]
               + PosArmy * parts[13]
               + PosIncome * parts[14];
    }

    /// <summary>
    /// The parts of a position before their weights: points, store, advances, cities, units, cards,
    /// rivals' points and what stands to be lost, the last two already against the color.
    /// </summary>
    internal static double[] PositionParts(GameState game, PlayerColor color)
    {
        var view = new View(game, color);
        double store = 0, advances = 0, cities = 0, units = 0, cards = 0, rivals = 0, risk = 0;

        // what is in the store, each piece worth less than the one before; at the very end there is no
        // turn left to spend it in
        var spendable = view.Turns == 0 ? 0.25 : 1;
        foreach (var resource in Enum.GetValues<Resource>())
        {
            if (resource != Resource.Captive)
            {
                store += view.Gain(Enumerable.Repeat(resource, game.Amount(color, resource))) * spendable;
            }
        }

        // what the advances do beside their half points
        foreach (var advance in Enum.GetValues<Advance>().Where(advance => game.HasAdvance(color, advance)))
        {
            advances += view.Effect(advance) + view.Spares(advance);
        }

        // the cities: their place, their size, their mood and what their buildings do
        foreach (var city in game.Cities(color))
        {
            var hex = game[city];
            cities += view.Fade * Math.Max(0, view.Spot(city)) * CityLasting
                      + hex.CitySize * view.Yield * 0.5
                      + hex.Mood switch { Mood.Happy => 0.2 * view.Fade, Mood.Angry => -0.2, _ => 0 }
                      + hex.CityElements
                          .Where(element => element.Value == color && element.Key != CityElement.Settlement)
                          .Sum(element => view.Use(city, element.Key));
        }

        // the units, and where the armies stand for what they could go for
        foreach (var hex in game.Hexes)
        {
            foreach (var (unit, count) in hex.Units.Where(u => u.Key.Color == color))
            {
                units += count * unit.Type switch
                {
                    UnitType.Settler => (view.SettlersWanted > 0 ? 0.55 : 0.15) * view.Fade
                                        + Math.Max(0, view.Spot(hex.Coord)) * 0.03 * view.Fade,
                    UnitType.Ship => 0.25 * view.Fade,
                    _ => view.UnitWorth(unit.Type) * view.Fade,
                };
            }
        }

        // the cards in hand, objectives for the points they may still come to
        if (game.Cards is { } hand)
        {
            cards += game.InHand(color, hand.Hand(color)).Sum(view.Held);
        }

        // a point a rival has counts against, by how much that rival matters
        foreach (var rival in game.Players.Where(other => other != color && other != PlayerColor.Barbarians))
        {
            rivals -= view.Weight(rival) * (double)game.Points(rival);
        }

        // safety: what the cities and the settlers stand to lose before the color moves again
        foreach (var city in game.Cities(color))
        {
            risk -= view.RiskAhead(city, view.Guard(city));
        }

        foreach (var hex in game.Hexes.Where(
                     hex => hex.CityOwner != color && hex.Units.ContainsKey((color, UnitType.Settler))))
        {
            risk -= view.RiskAhead(hex.Coord, view.Guard(hex.Coord));
        }

        return [(double)game.Points(color), store, advances, cities, units, cards, rivals, risk,
            view.GoalProgress(), view.EventExposure(), view.Diversity(), view.Pressure(), view.MoodPremium(), view.ArmyAndIncome(), view.IncomeCapacity()];
    }
}
