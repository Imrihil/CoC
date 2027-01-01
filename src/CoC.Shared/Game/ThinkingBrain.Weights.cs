namespace CoC.Game;

// The weights of the features: what one of each is worth, in victory points, at the start of a game and at its end.
public sealed partial class ThinkingBrain
{
    /// <summary>
    /// What each feature weighs at the start and at the end of a game, and what an action still in hand is taken to
    /// be worth where a plan has to stop short of the end of the turn.
    /// </summary>
    internal sealed record Weights(double[] Early, double[] Late, double ActionLeft)
    {
        public static Weights Standard { get; } = Of(0.8,
        [
            (Feature.Harvest1, 0.6, 0.35),
            (Feature.Harvest2, 0.35, 0.2),
            (Feature.HarvestRest, 0.15, 0.08),
            (Feature.FoodFields, 0.15, 0.08),
            (Feature.Kinds, 0.15, 0.08),
            (Feature.Cities, 2.5, 1.25),
            (Feature.MoreCities, 1.25, 0.75),
            (Feature.Sizes, 0.3, 0.2),
            (Feature.CapitalSize, 0.2, 0.1),
            (Feature.Happy, 0.25, 0.15),
            (Feature.Angry, -0.35, -0.2),
            (Feature.CapitalHappy, 0.3, 0.2),
            (Feature.Room, 0.15, 0.08),
            (Feature.Food, 0.45, 0.35),
            (Feature.MoreFood, 0.2, 0.12),
            (Feature.Wood, 0.35, 0.25),
            (Feature.Ore, 0.35, 0.25),
            (Feature.MoreMaterials, 0.1, 0.06),
            (Feature.Gold, 0.45, 0.35),
            (Feature.MoreGold, 0.2, 0.12),
            (Feature.Ideas, 0.3, 0.2),
            (Feature.MoreIdeas, 0.1, 0.05),
            (Feature.Mood, 0.25, 0.18),
            (Feature.MoreMood, 0.1, 0.06),
            (Feature.Culture, 0.3, 0.2),
            (Feature.MoreCulture, 0.15, 0.08),
            (Feature.Advances, 0.3, 0.1),
            (Feature.AdvanceWorth, 0.25, 0.08),
            (Feature.Groups, 0.1, 0.05),
            (Feature.GroupsTwo, 0.15, 0.1),
            (Feature.Government, 0.5, 0.3),
            (Feature.Buildable, 0.15, 0.08),
            (Feature.Academy, 0.3, 0.15),
            (Feature.Port, 0.2, 0.1),
            (Feature.Temple, 0.2, 0.1),
            (Feature.Market, 0.15, 0.08),
            (Feature.Obelisk, 0.15, 0.1),
            (Feature.Observatory, 0.2, 0.1),
            (Feature.Fortress, 0.2, 0.15),
            (Feature.Settlers, 0.6, 0.3),
            (Feature.SettlerSpot, 0.8, 0.5),
            (Feature.Army, 0.15, 0.1),
            (Feature.ArmyNear, 0.1, 0.08),
            (Feature.Ships, 0.15, 0.08),
            (Feature.Leader, 0.8, 0.5),
            (Feature.Explored, 0.25, 0.1),
            (Feature.Frontier, 0.3, 0.1),
            (Feature.ActionCards, 0.35, 0.2),
            (Feature.WonderCards, 0.5, 0.3),
            (Feature.WonderNear, 1.0, 0.8),
            // what a wonder raised goes on giving, beside its points: without it the goods it takes look dearer than it
            (Feature.Wonders, 3.0, 2.0),
            (Feature.ObjectiveCards, 0.5, 0.3),
            (Feature.ObjectiveMet, 1.4, 1.7),
            (Feature.ObjectiveNear, 0.4, 0.3),
            (Feature.ObjectiveOpen, 0.6, 0.4),
            (Feature.Chooser, 0.5, 0.4),
            (Feature.Prey, 0.4, 0.4),
            (Feature.Rivals, 0.35, 0.5),
            (Feature.RivalCities, 0.1, 0.15),
            (Feature.BarbarianRoom, 0.4, 0.2),
            (Feature.ExposedSettlers, -0.6, -0.4),
            (Feature.Shortfall, 2.5, 2.5),
            (Feature.WonderInReach, 0.5, 0.5),
        ]);

        public static Weights Of(double actionLeft, ReadOnlySpan<(Feature Feature, double Early, double Late)> given)
        {
            var (early, late) = (new double[Features], new double[Features]);
            foreach (var (feature, first, last) in given)
            {
                early[(int)feature] = first;
                late[(int)feature] = last;
            }

            return new(early, late, actionLeft);
        }
    }
}
