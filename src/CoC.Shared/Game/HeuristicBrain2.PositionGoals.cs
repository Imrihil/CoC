namespace CoC.Game;

// Objectives of place and battle in the position: how much of the way there the table already stands, counted
// from the fields, armies and routes as they are, so that a plan which marches a settler out, puts a second
// ship off an enemy port or brings an army within reach of a city it can take is worth more than one that
// does not. Goals the bot can count actions for are left to that counting; these are the ones it could not.
public sealed partial class HeuristicBrain2
{
    // of the two points of such a goal, the part counted for standing part of the way there
    internal static double PosGoals = 0.5;

    private sealed partial class View
    {
        /// <summary>
        /// What the objective cards in hand are worth beyond the flat chance the card value gives the goals
        /// of place and battle: the nearer of a card's two goals, by how much of it is already on the table.
        /// </summary>
        public double GoalProgress()
        {
            if (Game.Cards is not { } cards)
            {
                return 0;
            }

            double total = 0;
            foreach (var card in Game.InHand(Color, cards.Hand(Color))
                         .Where(card => card.Kind == CardKind.Objective))
            {
                var best = new[] { card.Goal, card.BottomGoal }
                    .OfType<ObjectiveGoal>()
                    .Where(goal => (ActionsFor(Game, Color, goal) is null
                                 || (PosArmy > 0 && goal is ObjectiveGoal.MilitaryMight
                                     or ObjectiveGoal.TacticalVariety))
                                && !Game.Meets(Color, goal))
                    .Select(Progress)
                    .DefaultIfEmpty(0)
                    .Max();
                // standing there is not having it: the last step still has to be taken and held
                total += GoalPoints * 0.7 * best * best * Fade;
            }

            return total;
        }

        // how much of the goal is already on the table, none of it to all but the last step
        private double Progress(ObjectiveGoal goal)
        {
            var cities = Game.Cities(Color);
            double Clamp(double value) => Math.Clamp(value, 0, 0.95);
            return goal switch
            {
                ObjectiveGoal.Trader => Clamp(Game.Routes(Color).All / 3.0
                                              * (Game.Uses(Color, Advance.TradeRoutes) ? 1 : 0.6)),
                ObjectiveGoal.SeaRoutes => Clamp(Game.Hexes.Count(hex =>
                                                      hex.Units.ContainsKey((Color, UnitType.Ship))
                                                      && Game.TradeCitiesWithin(Color, hex.Coord) > 0) / 2.0
                                                  * (Game.Uses(Color, Advance.TradeRoutes) ? 1 : 0.6)),
                ObjectiveGoal.Migration => Clamp(Migrated() / 3.0),
                ObjectiveGoal.Blockade => Clamp(Game.Hexes
                    .Where(hex => hex.CityOwner is { } owner && owner != Color
                                  && owner != PlayerColor.Barbarians
                                  && hex.CityElements.ContainsKey(CityElement.Port))
                    .Select(hex => Game.PortSea(hex.Coord) is { } sea
                        ? Game[sea].Units.GetValueOrDefault((Color, UnitType.Ship))
                        : 0)
                    .DefaultIfEmpty(0).Max() / 2.0),
                ObjectiveGoal.Colony => Game.Turn.Homes.TryGetValue(Color, out var home)
                    ? Clamp(Math.Max(
                        cities.Select(city => city.Apart(home)).DefaultIfEmpty(0).Max(),
                        Game.Hexes.Where(hex => hex.Units.ContainsKey((Color, UnitType.Settler)))
                            .Select(hex => hex.Coord.Apart(home) * 0.8).DefaultIfEmpty(0).Max()) / 5.0)
                    : 0,
                ObjectiveGoal.Threat => Clamp(Game.Hexes
                    .Where(hex => hex.IsLand && hex.Coord.Neighbours().Any(next =>
                        Game.Contains(next) && Game[next].CityOwner is { } owner && owner != Color
                        && owner != PlayerColor.Barbarians))
                    .Sum(hex => hex.Units.Where(u => u.Key.Color == Color && u.Key.Type.IsMilitary())
                        .Sum(u => u.Value)) / 4.0),
                ObjectiveGoal.Consulates => Clamp(Game.Hexes.Count(hex =>
                    hex.CityOwner is { } owner && owner != Color
                    && hex.CityElements.Any(e => e.Key != CityElement.Settlement && e.Value == Color)) / 2.0),
                ObjectiveGoal.Dominion => Clamp(cities.Count(city =>
                    !city.Neighbours().Any(next => Game.Contains(next) && Game[next].HasSettlement)) / 4.0),
                ObjectiveGoal.Influential => Clamp((Influenced(Color)
                    - Game.Players.Where(other => other != Color)
                        .Select(Influenced).DefaultIfEmpty(0).Max() + 1) / 2.0),
                ObjectiveGoal.Outposts => Clamp(Game.Hexes.Count(hex =>
                    hex.IsLand
                    && hex.Units.Any(u => u.Key.Color == Color && u.Key.Type.IsMilitary())
                    && cities.All(city => hex.Coord.Apart(city) >= 2)) / 3.0),
                ObjectiveGoal.MilitaryMight => Clamp(Game.Hexes.SelectMany(hex => hex.Units)
                    .Where(u => u.Key.Color == Color
                                && (u.Key.Type.IsMilitary() || u.Key.Type == UnitType.Ship))
                    .Sum(u => u.Value) / 12.0),
                ObjectiveGoal.TacticalVariety => Clamp(new[]
                    {
                        UnitType.Ship, UnitType.Infantry, UnitType.Cavalry, UnitType.Elephant,
                        UnitType.Leader, UnitType.Settler,
                    }.Count(type => Game.Hexes.Any(hex => hex.Units.ContainsKey((Color, type)))) / 6.0),
                ObjectiveGoal.Despotic => Clamp(cities.Count(city => Game[city].Mood == Mood.Angry) / 4.0),
                ObjectiveGoal.LongLived => Clamp(
                    (Game.CivilizationOf(Color) is { } civilization
                        ? civilization.Advances().Count(a => Game.Has(Color, a.Power))
                          / (double)Math.Max(1, civilization.Advances().Count()) * 0.7
                        : 0)
                    + Math.Min(2, Game.Turn.Leaders.GetValueOrDefault(Color)?.Count ?? 0) / 2.0 * 0.3),
                ObjectiveGoal.Marvellous => Game.Hexes.SelectMany(hex => hex.Wonders)
                    .Any(wonder => (wonder.Builder ?? wonder.Color) == Color)
                    ? 0.6
                    : 0.1,
                // a goal a battle settles: as likely as the best battle the armies could start from where
                // they stand, which is what marching them into place buys
                _ => Clamp(0.8 * BestBattle()),
            };
        }

        private int Influenced(PlayerColor player) => Game.Hexes
            .Where(hex => hex.CityOwner is { } owner && owner != player)
            .Sum(hex => hex.CityElements.Count(e => e.Key != CityElement.Settlement && e.Value == player));

        // the most settlers that already stand far from the cities and from one another
        private int Migrated()
        {
            var cities = Game.Cities(Color);
            var far = Game.Hexes
                .Where(hex => hex.Units.ContainsKey((Color, UnitType.Settler))
                              && cities.All(city => hex.Coord.Apart(city) >= 2))
                .Select(hex => hex.Coord)
                .ToList();
            var best = 0;
            for (var mask = 0; mask < 1 << far.Count; mask++)
            {
                var chosen = far.Where((_, at) => (mask & 1 << at) != 0).ToList();
                if (chosen.Count > best
                    && chosen.All(a => chosen.All(b => a == b || a.Apart(b) >= 2)))
                {
                    best = chosen.Count;
                }
            }

            return best;
        }

        // the likeliest battle to be won of those an army could start with one march from where it stands
        private double BestBattle()
        {
            double best = 0;
            foreach (var hex in Game.Hexes.Where(hex => hex.IsLand))
            {
                var army = BattleOdds.Force.Of(hex.Units
                    .Where(u => u.Key.Color == Color && u.Key.Type.IsMilitary())
                    .Select(u => KeyValuePair.Create(u.Key.Type, u.Value)));
                if (army.Count == 0)
                {
                    continue;
                }

                foreach (var next in hex.Coord.Neighbours().Where(Game.Contains))
                {
                    var there = Game[next];
                    if (!there.IsLand || there.CityOwner == Color)
                    {
                        continue;
                    }

                    var defenders = BattleOdds.Force.Of(there.Units
                        .Where(u => u.Key.Color != Color && u.Key.Type.IsMilitary())
                        .Select(u => KeyValuePair.Create(u.Key.Type, u.Value)));
                    if (defenders.Count == 0 && there.CityOwner is null)
                    {
                        continue;
                    }

                    var fortress = there.CityOwner is not null
                                   && there.CityElements.ContainsKey(CityElement.Fortress);
                    best = Math.Max(best, BattleOdds.Of(army, defenders, fortress).Win);
                }
            }

            return best;
        }
    }
}
