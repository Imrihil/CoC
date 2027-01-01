using System.Collections.Concurrent;
using System.Globalization;
using CoC.Game;

// The master bot with some of it changed, as written in brackets after its name.
static class Variant
{
    private static readonly ConcurrentDictionary<string, Func<HeuristicBrain5>> Made = new();

    public static HeuristicBrain5 Of(string changes) => Made.GetOrAdd(changes, Parsed)();

    private static Func<HeuristicBrain5> Parsed(string changes)
    {
        var standard = HeuristicBrain5.Weights.Standard;
        var (early, late, action) = ((double[])standard.Early.Clone(), (double[])standard.Late.Clone(),
            standard.ActionLeft);
        var search = new Dictionary<string, int>
        {
            ["Budget"] = HeuristicBrain5.StandardBudget,
            ["Patience"] = HeuristicBrain5.StandardPatience,
            ["Width"] = 14,
            ["AlikeKept"] = 5,
            ["Samples"] = 4,
            ["Chancers"] = 3,
            ["Rollouts"] = 0,
            ["Horizon"] = 1,
        };

        var foresight = 0.5;
        var spoil = 1.5;
        static double Number(string text) => double.Parse(text, CultureInfo.InvariantCulture);
        foreach (var change in changes.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var at = change.IndexOfAny(['*', '=']);
            var (name, sign, value) = (change[..at].Trim(), change[at], change[(at + 1)..].Trim());
            if (name == "file")
            {
                var (flat, _) = Tuner.Read(value);
                var read = Tuner.Of(flat);
                (early, late, action) = (read.Early, read.Late, read.ActionLeft);
            }
            else if (name == "ActionLeft")
            {
                action = sign == '*' ? action * Number(value) : Number(value);
            }
            else if (name == "SpoilToll")
            {
                spoil = Number(value);
            }
            else if (name == "Foresight")
            {
                foresight = Number(value);
            }
            else if (search.ContainsKey(name))
            {
                search[name] = int.Parse(value);
            }
            else if (Enum.TryParse<HeuristicBrain5.Feature>(name, out var feature))
            {
                var two = value.Split('/');
                var i = (int)feature;
                (early[i], late[i]) = sign == '*'
                    ? (early[i] * Number(two[0]), late[i] * Number(two[^1]))
                    : (Number(two[0]), Number(two[^1]));
            }
            else
            {
                throw new ArgumentException($"no feature or setting {name}");
            }
        }

        var weights = new HeuristicBrain5.Weights(early, late, action);
        return () => new HeuristicBrain5
        {
            Held = weights,
            Budget = search["Budget"],
            Patience = search["Patience"],
            Width = search["Width"],
            AlikeKept = search["AlikeKept"],
            Samples = search["Samples"],
            Chancers = search["Chancers"],
            Rollouts = search["Rollouts"],
            Foresight = foresight,
            SpoilToll = spoil,
            Horizon = search["Horizon"],
        };
    }
}
