namespace CoC.Game;

// A plan that reaches past the turn under way: a wonder. It is counted in the actions it takes, and one that those left
// in this turn and the next can see through is worth something on the table already, the more the fewer they are, so
// that its first steps are not looked at as steps that bring nothing. Plans of the same kind for a city farther than a
// field away and for an objective were tried and brought nothing: see Bots.md.
public sealed partial class CourtBrain
{
    // what an action yet to be spent takes off the worth of a plan
    private const double Delay = 0.85;

    // the actions the color may still count on: those in hand now and those of its next turn
    private static int Reach(GameState game, PlayerColor color)
    {
        var next = TurnsLeft(game) > 0 ? 3 : 0;
        return game.Stage == GameStage.Turns && game.CurrentPlayer == color
            ? Math.Max(0, game.ActionLimit - game.ActionsTaken) + next
            : next;
    }

    private static void Plans(Table table, Span<double> parts)
    {
        var (game, color) = (table.Game, table.Color);
        // a wonder raised is a plan seen through: it goes on counting, or building it would look like a loss
        var raised = game.Hexes.Sum(hex => hex.Wonders.Count(wonder => wonder.Color == color));
        parts[(int)Feature.WonderInReach] = raised + WonderInReach(table, Reach(game, color));
        parts[(int)Feature.WonderProgress] = WonderProgress(table);
    }

    // what an advance and a happy city count for, beside the goods and culture a wonder costs
    private const int AdvanceShare = 2;
    private const int MoodShare = 2;

    // how far along the nearest wonder of a card held is, from 0 to 1: its goods and culture gathered, its advances
    // bought and a happy city that may take it. Cubed, so that the last of them are worth the most, and what is put by
    // for a wonder is not spent on something smaller
    private static double WonderProgress(Table table)
    {
        var (game, color) = (table.Game, table.Color);
        if (table.Cities.Count < 2 || game.Cards is not { } cards)
        {
            return 0;
        }

        double best = 0;
        foreach (var card in game.InHand(color, cards.Hand(color)).Concat(game.SharedWonders))
        {
            if (card is not { Kind: CardKind.Wonder, Raises: { } wonder, Cost: { } cost }
                || game.Hexes.Any(hex => hex.Wonders.Any(standing => standing.Type == wonder)))
            {
                continue;
            }

            var (need, have, goods) = (0, 0, 0);
            foreach (var (resource, amount) in cost)
            {
                var held = Math.Min(amount, game.Amount(color, resource));
                need += amount;
                have += held;
                goods += resource == Resource.CultureToken ? 0 : amount - held;
            }

            have += Math.Min(goods, game.Amount(color, Resource.Gold));
            var missing = Missing(game, color, wonder.Requirement()) + Missing(game, color, Advances.WonderBuilding);
            need += 2 * AdvanceShare + MoodShare;
            have += AdvanceShare * Math.Max(0, 2 - missing);
            var roomy = table.Cities.Where(city => city.CitySize < table.Cities.Count).ToList();
            have += roomy.Any(city => city.Mood == Mood.Happy) ? MoodShare : roomy.Count > 0 ? 1 : 0;
            var share = (double)have / need;
            best = Math.Max(best, share * share * share);
        }

        return best;
    }

    // the worth of the nearest wonder that can be raised in the actions left, from 0 to 1
    private static double WonderInReach(Table table, int actions)
    {
        var (game, color) = (table.Game, table.Color);
        if (actions < 1 || game.Cards is not { } cards)
        {
            return 0;
        }

        double best = 0;
        foreach (var card in game.InHand(color, cards.Hand(color)).Concat(game.SharedWonders))
        {
            if (card is not { Kind: CardKind.Wonder, Raises: { } wonder, Cost: { } cost }
                || game.Hexes.Any(hex => hex.Wonders.Any(standing => standing.Type == wonder)))
            {
                continue;
            }

            // the building itself
            var takes = 1;
            var ideas = 0;
            foreach (var advance in (ReadOnlySpan<Advance>)[wonder.Requirement(), Advances.WonderBuilding])
            {
                var missing = Missing(game, color, advance);
                takes += missing;
                ideas += 2 * missing;
            }

            // a happy city of a size that may still grow
            var mood = int.MaxValue;
            foreach (var city in table.Cities)
            {
                if (city.CitySize < table.Cities.Count
                    && (wonder != Wonder.Lighthouse || city.CityElements.ContainsKey(CityElement.Port)))
                {
                    mood = Math.Min(mood, city.Mood == Mood.Happy ? 0 : city.Mood == Mood.Angry ? 2 : 1);
                }
            }

            if (mood == int.MaxValue)
            {
                continue;
            }

            var goods = 0;
            var culture = 0;
            var food = 0;
            foreach (var (resource, amount) in cost)
            {
                var missing = Math.Max(0, amount - game.Amount(color, resource));
                if (resource == Resource.CultureToken)
                {
                    culture = missing;
                }
                else
                {
                    goods += missing;
                    food = resource == Resource.Food ? amount : food;
                }
            }

            // culture is not collected: without it the wonder waits
            if (culture > 0)
            {
                continue;
            }

            var gold = game.Amount(color, Resource.Gold);
            goods = Math.Max(0, goods - gold) + Math.Max(0, ideas - game.Amount(color, Resource.Ideas));
            // without storage no more than two food is kept
            if (food - gold > 2 && !game.HasAdvance(color, Advance.Storage))
            {
                takes++;
            }

            takes += mood + Collects(table, goods);
            if (takes <= actions)
            {
                best = Math.Max(best, Math.Pow(Delay, takes));
            }
        }

        return best;
    }

    // the advances still to be bought for one to be had: itself, and the first of its group before it
    private static int Missing(GameState game, PlayerColor color, Advance advance) =>
        game.HasAdvance(color, advance) ? 0
        : advance == advance.Group().Top() || game.HasAdvance(color, advance.Group().Top()) ? 1
        : 2;

    // the actions of collecting that would bring so much
    private static int Collects(Table table, int amount)
    {
        if (amount <= 0)
        {
            return 0;
        }

        var most = 1;
        foreach (var city in table.Cities)
        {
            most = Math.Max(most, Harvest(table.Game, table.Color, city.Coord));
        }

        return (amount + most - 1) / most;
    }
}
