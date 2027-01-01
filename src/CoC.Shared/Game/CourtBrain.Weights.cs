namespace CoC.Game;

// The weights of the features: what one of each is worth, in victory points, at the start of a game and at its end.
public sealed partial class CourtBrain
{
    /// <summary>
    /// What each feature weighs at the start and at the end of a game, and what an action still in hand is taken to
    /// be worth where a plan has to stop short of the end of the turn.
    /// </summary>
    internal sealed record Weights(double[] Early, double[] Late, double ActionLeft)
    {
        public static Weights Standard { get; } = Of(0.71,
        [
            (Feature.Harvest1, 0.787, 0.459),
            (Feature.Harvest2, 0.459, 0.262),
            (Feature.HarvestRest, 0.197, 0.105),
            (Feature.FoodFields, 0.197, 0.105),
            (Feature.Kinds, 0.197, 0.105),
            (Feature.Cities, 4.543, 2.271),
            (Feature.MoreCities, 2.271, 1.363),
            (Feature.Sizes, 0.202, 0.134),
            (Feature.CapitalSize, 0.134, 0.067),
            (Feature.Happy, 0.21, 0.126),
            (Feature.Angry, -0.294, -0.168),
            (Feature.CapitalHappy, 0.252, 0.168),
            (Feature.Room, 0.101, 0.054),
            (Feature.Food, 0.325, 0.253),
            (Feature.MoreFood, 0.145, 0.087),
            (Feature.Wood, 0.253, 0.181),
            (Feature.Ore, 0.253, 0.181),
            (Feature.MoreMaterials, 0.072, 0.043),
            (Feature.Gold, 0.325, 0.253),
            (Feature.MoreGold, 0.145, 0.087),
            (Feature.Ideas, 0.217, 0.145),
            (Feature.MoreIdeas, 0.072, 0.036),
            (Feature.Mood, 0.302, 0.217),
            (Feature.MoreMood, 0.121, 0.072),
            (Feature.Culture, 0.362, 0.241),
            (Feature.MoreCulture, 0.181, 0.097),
            (Feature.Advances, 0.389, 0.13),
            (Feature.AdvanceWorth, 0.324, 0.104),
            (Feature.Groups, 0.13, 0.065),
            (Feature.GroupsTwo, 0.194, 0.13),
            (Feature.Government, 0.648, 0.389),
            (Feature.Buildable, 0.194, 0.104),
            (Feature.Academy, 0.63, 0.315),
            (Feature.Port, 0.42, 0.21),
            (Feature.Temple, 0.42, 0.21),
            (Feature.Market, 0.315, 0.168),
            (Feature.Obelisk, 0.315, 0.21),
            (Feature.Observatory, 0.42, 0.21),
            (Feature.Fortress, 0.42, 0.315),
            (Feature.Settlers, 0.628, 0.314),
            (Feature.SettlerSpot, 0.838, 0.524),
            (Feature.Army, 0.112, 0.075),
            (Feature.ArmyNear, 0.075, 0.06),
            (Feature.Ships, 0.112, 0.06),
            (Feature.Leader, 0.597, 0.373),
            (Feature.Explored, 0.262, 0.105),
            (Feature.Frontier, 0.314, 0.105),
            (Feature.ActionCards, 0.309, 0.176),
            (Feature.WonderCards, 0.539, 0.323),
            (Feature.WonderNear, 1.078, 0.862),
            // what a wonder raised goes on giving, beside its points: without it the goods it takes look dearer than it
            (Feature.Wonders, 3.233, 2.155),
            (Feature.ObjectiveCards, 0.521, 0.312),
            (Feature.ObjectiveMet, 1.894, 2.3),
            (Feature.ObjectiveNear, 0.475, 0.357),
            (Feature.ObjectiveOpen, 0.713, 0.475),
            (Feature.Routes, 1.0, 0.5),
            (Feature.WonderProgress, 3.128, 2.346),
            (Feature.Chooser, 0.793, 0.634),
            (Feature.Prey, 0.298, 0.298),
            (Feature.Rivals, 0.276, 0.394),
            (Feature.RivalCities, 0.079, 0.118),
            (Feature.BarbarianRoom, 0.421, 0.21),
            (Feature.ExposedSettlers, -0.631, -0.421),
            (Feature.Shortfall, 2.629, 2.629),
            (Feature.WonderInReach, 0.539, 0.539),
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
