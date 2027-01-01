namespace CoC.Game;

// The abstract horizon beyond the end of the turn: no real actions are searched, only what the state
// the turn ends in can standardly do next. In the first and second turn of an age the horizon runs to
// the Summary phase, in the third through the Summary to the end of the first turn of the next age.
// The economy of the horizon is a plain reckoning: what the cities collect each turn without souring
// their mood, what the store already holds, and a queue of planned spending (a wonder, buildings,
// advances, growing the main city) filled greedily against the goods and the actions there will be.
public sealed partial class HeuristicBrain4
{
    // of the abstract horizon's projected gain, the part counted beside where the plan leaves the
    // color: the projection is rough, and the position already counts the store and the cities
    internal static double HorizonWeight = 0.3;

    // of the objectives' progress, the part counted again in the horizon, where the Summary they are
    // achieved in is what the horizon runs to: lightly in the first half of the game, in full after
    internal static double GoalWeight = 0.5;

    // what a plan's ending state is worth beside its position: the target state reached, and where
    // the abstract horizon leads from there
    private double LeafBonus(GameState game, PlayerColor color) =>
        TargetBonusOf(game) + HorizonWeight * Horizon(game, color);

    // own turns still to come before the horizon: to the Summary in the first two turns of an age,
    // through it to the end of the next age's first turn in the third; nothing past the last age
    private static int HorizonTurns(GameState game) =>
        game.Age >= game.LastAge && game.Round >= 3 ? 0 : game.Round == 1 ? 2 : 1;

    // what one activation of a city brings, as the new bot reckons it
    private static int Output(GameState game, HexCoord city)
    {
        var hex = game[city];
        return hex.Mood switch
        {
            Mood.Angry => 1,
            Mood.Happy => hex.CitySize + 1,
            _ => hex.CitySize,
        };
    }

    /// <summary>
    /// The projected gain of the horizon from this state, in points: the planned spending the goods
    /// and actions of the coming turns can cover, and a little for what is left over. A state that
    /// ends the turn with a bigger happy city, goods in the store and culture towards a wonder
    /// projects further than one that spent everything on a gain the position already counted.
    /// </summary>
    private static double Horizon(GameState game, PlayerColor color)
    {
        var turns = HorizonTurns(game);
        if (turns == 0)
        {
            return 0;
        }

        var cities = game.Cities(color);
        var outputs = cities.Select(city => Output(game, city)).OrderByDescending(one => one).ToList();

        // standard collecting without losing mood: the best city every turn, a second one too where
        // there are cities enough that the actions are not all wanted elsewhere
        var collectsPerTurn = outputs.Count >= 3 ? 2 : 1;
        var income = outputs.Take(collectsPerTurn).Sum();
        var goods = new[] { Resource.Food, Resource.Wood, Resource.Ore, Resource.Gold, Resource.Ideas }
            .Sum(resource => game.Amount(color, resource)) + income * turns;
        var actions = 3 * turns - collectsPerTurn * turns;

        // the queue of planned spending: what is wanted, what it costs in goods and in actions
        var queue = new List<(double Value, int Goods)>();
        var culture = game.Amount(color, Resource.CultureToken);
        if (culture >= 3 && game.Age >= 2 && cities.Count >= 2)
        {
            // a wonder, the nearer the culture is to paying for it the more surely it is planned
            queue.Add((4.0 * Math.Min(1, culture / 5.0), 8));
        }

        var room = cities.Sum(city => Math.Max(0, game[city].CitySize + 1
            - game[city].CityElements.Count(element => element.Value == color
                && element.Key != CityElement.Settlement)));
        for (var i = 0; i < Math.Min(room, turns + 1); i++)
        {
            queue.Add((1.2, 3)); // a building
        }

        for (var i = 0; i < turns; i++)
        {
            queue.Add((1.0, 4)); // an advance
        }

        var main = cities.Select(city => game[city].CitySize).DefaultIfEmpty(0).Max();
        if (main is > 0 and < 5)
        {
            queue.Add((1.0, 2)); // growing the main city
        }

        var gain = 0.0;
        // each takes an action besides its goods
        foreach (var (value, cost) in queue.OrderByDescending(item => item.Value))
        {
            if (goods >= cost && actions >= 1)
            {
                goods -= cost;
                actions--;
                gain += value;
            }
        }

        // what is left over still counts a little: goods towards the turn after, actions unspent
        return gain + Math.Min(1, goods * 0.1) + actions * 0.25
               + MilitaryWeight * Military(game, color, turns)
               + GoalWeight * (game.Age <= 3 ? 0.3 : 1) * HeuristicBrain2.PositionParts(game, color)[8];
    }

    // of the military reckoning of the horizon, the part counted: taking a city and holding one's
    // own are already in the position's pressure and safety, this counts whether the actions of the
    // coming turns can actually be spared for them
    internal static double MilitaryWeight = 0.4;

    // the military side of the horizon, reckoned abstractly: the best city that could be taken with
    // the recruiting and marching the coming turns allow, less what must be held back to defend
    private static double Military(GameState game, PlayerColor color, int turns)
    {
        var cities = game.Cities(color);
        if (cities.Count == 0)
        {
            return 0;
        }

        var army = game.Hexes.SelectMany(hex => hex.Units)
            .Where(u => u.Key.Color == color && u.Key.Type.IsMilitary()).Sum(u => u.Value);
        var actions = 3 * turns;

        // taking a city: the force wanted is the garrison beaten with something to spare, the
        // recruiting to raise what is missing and the marching to get there are actions of the
        // horizon, and the chance is the battle odds of that force against the garrison
        var best = 0.0;
        foreach (var hex in game.Hexes.Where(hex => hex.CityOwner is { } owner && owner != color))
        {
            var owner = hex.CityOwner!.Value;
            var garrison = hex.Units.Where(u => u.Key.Color == owner && u.Key.Type.IsMilitary())
                .Sum(u => u.Value);
            var wanted = garrison + 2;
            var recruit = Math.Max(0, (wanted - army + 2) / 3);
            var distance = cities.Min(city => GameState.Steps(city, hex.Coord));
            var march = distance <= 3 ? 1 : distance <= 6 ? 2 : 3;
            if (recruit + march > actions)
            {
                continue;
            }

            var fortress = hex.CityElements.ContainsKey(CityElement.Fortress);
            var odds = BattleOdds.Of(new BattleOdds.Force(wanted, 0, 0, 0),
                new BattleOdds.Force(Math.Max(1, garrison), 0, 0, 0), fortress).Win;
            var worth = owner == PlayerColor.Barbarians ? 2.5 : 3.5;
            best = Math.Max(best, worth * odds - 0.4 * (recruit + march));
        }

        // holding one's own: a rival army near a city stronger than its garrison wants actions held
        // back for recruiting or a fortress, and where the horizon cannot spare them the city stands
        // to be lost
        var reserve = 0.0;
        foreach (var city in cities)
        {
            var garrison = game[city].Units
                .Where(u => u.Key.Color == color && u.Key.Type.IsMilitary()).Sum(u => u.Value);
            var threat = game.Hexes
                .Where(hex => GameState.Steps(city, hex.Coord) <= 3)
                .SelectMany(hex => hex.Units)
                .Where(u => u.Key.Color != color && u.Key.Color != PlayerColor.Barbarians
                            && u.Key.Type.IsMilitary())
                .GroupBy(u => u.Key.Color)
                .Select(group => group.Sum(u => u.Value))
                .DefaultIfEmpty(0).Max();
            if (threat > garrison + 1)
            {
                reserve += Math.Min(1.6, 0.4 * (threat - garrison));
            }
        }

        return Math.Max(0, best) - reserve;
    }
}
