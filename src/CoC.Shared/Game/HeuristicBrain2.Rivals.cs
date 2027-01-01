namespace CoC.Game;

// Who is worth taking points from. A point a rival loses counts in full against a single one; with more of them only the
// one likely to win matters as much, as the others do not lose by it. How likely is judged by what the table shows: the
// points, the number of objective cards held, and how near the rival is to what the cards not yet seen ask.
public sealed partial class HeuristicBrain2
{
    private sealed partial class View
    {
        private Dictionary<PlayerColor, double>? _weights;

        /// <summary>How much a point taken from the color counts beside one gained; nothing for the barbarians.</summary>
        public double Weight(PlayerColor rival) =>
            (_weights ??= Weigh()).GetValueOrDefault(rival);

        private Dictionary<PlayerColor, double> Weigh()
        {
            var rivals = Game.Players.Where(other => other != Color && other != PlayerColor.Barbarians).ToList();
            if (rivals.Count <= 1)
            {
                return rivals.ToDictionary(rival => rival, _ => 1.0);
            }

            var likely = rivals.ToDictionary(rival => rival, rival => Math.Exp(Promise(rival) / 2));
            var all = likely.Values.Sum();
            return rivals.ToDictionary(rival => rival, rival => Math.Min(1, 0.25 + likely[rival] / all));
        }

        // the points the rival has, and those the cards in their hand may still bring
        private double Promise(PlayerColor rival)
        {
            var now = (double)Game.Points(rival);
            if (Game.Cards is not { } cards)
            {
                return now;
            }

            // of another's hand only the backs are looked at: how many objective cards there are
            var held = Game.InHand(rival, cards.Hand(rival)).Count(card => card.Kind == CardKind.Objective);
            var time = Math.Min(1, (Game.LastAge - Game.Age + 1) / 3.0);
            return now + GoalPoints * held * Chance(rival) * time;
        }

        // the chance of an unknown objective card: the mean over those that neither lie in front of anybody nor are in
        // the bot's own hand
        private double Chance(PlayerColor rival)
        {
            var cards = Game.Cards!;
            var seen = Game.Achieved.Select(done => done.Id)
                .Concat(cards.Hand(Color).Select(card => card.Id))
                .ToHashSet();
            var holdings = Holdings.Of(Game, rival);
            var unseen = cards.Deck.Where(card => card.Kind == CardKind.Objective && !seen.Contains(card.Id)).ToList();
            return unseen.Count == 0
                ? 0
                : unseen.Average(card => new[] { card.Goal, card.BottomGoal }
                    .OfType<ObjectiveGoal>()
                    .Select(goal => ActionsFor(Game, rival, goal) is { } actions
                        ? 1 / (1 + actions(holdings) / 3)
                        // what takes a battle or a place on the map is met now and then
                        : 0.2)
                    .DefaultIfEmpty(0)
                    .Max());
        }
    }
}
