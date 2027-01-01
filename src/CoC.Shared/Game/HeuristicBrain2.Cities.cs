namespace CoC.Game;

// the cities of the bot. Two of them are grown and kept happy before anything else: a happy city does one more at every
// activation, an angry one does one however big it is, and raising a mood takes a token for each of its size. And
// barbarians next door are met with a city that can hold them
public sealed partial class HeuristicBrain2
{
    // of what a city does more or less for its mood, how much counts: for the two main cities and for the rest
    private const double CoreShare = 1.5;
    private const double OutlyingShare = 0.3;

    // what a step of mood is worth beside what the city does: an angry city trades with nobody
    private const double Calm = 0.1;

    // the size the main cities are grown to ahead of other things, and the points that puts on doing it
    private const int CoreSize = 3;
    private const double CorePush = 1;

    // how far raising the mood of a city is put ahead of building it up, where both fit in the turn
    private const double CheerLead = 1.2;

    // what a mood token kept for a main city is worth beside what it always is
    private const double TokenKept = 0.6;

    // the chance left to an attacker at which a city counts as holding, and the points of a barbarian army next door
    // met so
    private const double Repelled = 0.45;
    private const double Covered = 2.5;

    // of that, what an army of a player next door is: a player picks which city to take and may leave it be
    private const double Rivalry = 0.5;

    private sealed partial class View
    {
        private IReadOnlyList<HexCoord>? _core;

        /// <summary>The two cities everything rests on: the biggest, a happy one before another of its size.</summary>
        public IReadOnlyList<HexCoord> CoreCities => _core ??=
        [
            .. _cities.OrderByDescending(city => Game[city].CitySize * 2 + (Game[city].Mood == Mood.Happy ? 1 : 0))
                .Take(2),
        ];

        // what a city does in one activation
        private static int Output(int size, Mood mood) => mood switch
        {
            Mood.Angry => 1,
            Mood.Happy => size + 1,
            _ => size,
        };

        private static int Rank(Mood mood) => mood switch { Mood.Happy => 2, Mood.Angry => 0, _ => 1 };

        /// <summary>The points of the mood of a city going from one to another: below nothing for a worse one.</summary>
        public double MoodGain(HexCoord city, Mood from, Mood to)
        {
            var size = Game[city].CitySize;
            var share = CoreCities.Contains(city) ? CoreShare : OutlyingShare;
            return (Output(size, to) - Output(size, from)) * Yield * share + (Rank(to) - Rank(from)) * Calm * Fade;
        }

        /// <summary>The mood tokens it would take to make the main cities happy.</summary>
        public int TokensWanted => CoreCities.Sum(city => Game[city].CitySize * Game.MoodSteps(city));

        /// <summary>Whether a main city has something to put up with the advances in use.</summary>
        public bool CanBuildCore => CoreCities.Any(city => Buildable(city).Any());

        /// <summary>
        /// Whether the city is to be made happy now, before it is built up: it takes fewer tokens while it is smaller,
        /// and an action is left for the building after.
        /// </summary>
        public bool CheerFirst(HexCoord city) =>
            CoreCities.Contains(city) && Game.MoodSteps(city) > 0
            && Game.ActionLimit - Game.Turn.Actions >= 2
            && Game.Amount(Color, Resource.MoodToken) >= Game[city].CitySize * Game.MoodSteps(city)
            && Growable(city)
            && Buildable(city).Any(element =>
                Game.BuildPrice(city, element).Suggest(resource => Game.Amount(Color, resource)) is not null);

        /// <summary>What it costs to spend mood tokens a main city is going to need.</summary>
        public double Reserved(BotMove move, Price? price)
        {
            if (move is HappinessMove happy && happy.Levels.Keys.All(CoreCities.Contains))
            {
                return 0;
            }

            return price?.Suggest(resource => Game.Amount(Color, resource)) is { } payment
                ? Reserved(move, payment)
                : 0;
        }

        /// <summary>What it costs to spend mood tokens a main city is going to need, paid this way.</summary>
        public double Reserved(BotMove move, IReadOnlyDictionary<Resource, int> payment)
        {
            if (move is HappinessMove happy && happy.Levels.Keys.All(CoreCities.Contains))
            {
                return 0;
            }

            var spent = payment.GetValueOrDefault(Resource.MoodToken);
            var left = Game.Amount(Color, Resource.MoodToken) - spent;
            return TokenKept * Fade * Math.Clamp(TokensWanted - left, 0, spent);
        }

        /// <summary>
        /// What mood tokens held are worth beyond their face where a form of government turns them into
        /// actions of their own: a token spent on a discount saves a good, a token kept buys most of an
        /// action, and only early in the game, when the good saved weighs more, is the discount close.
        /// The planning bot ends its turn on this, so it keeps tokens for the actions they will buy.
        /// </summary>
        public double MoodPremium()
        {
            var government = new[]
            {
                Advance.FreeEconomy, Advance.Arts, Advance.Voting, Advance.AbsolutePower,
                Advance.Theatre, Advance.Bartering, Advance.ForcedLabor,
            }.Any(advance => Game.Uses(Color, advance));
            if (!government)
            {
                return 0;
            }

            var rate = Game.Age <= 2 ? 0.1 : 0.25;
            return Math.Min(3, Game.Amount(Color, Resource.MoodToken)) * rate * Fade;
        }

        /// <summary>
        /// What the best city's output is worth: a happy city of size one already collects two, and grown
        /// to two it collects three at every collecting for the rest of the game, where a building in a
        /// new neutral city leaves the best collecting where it was. The planning bot ends its turn on
        /// this, so early on it grows the happy city before it builds in the new one.
        /// </summary>
        public double IncomeCapacity()
        {
            var best = Game.Cities(Color)
                .Select(city => Output(Game[city].CitySize, Game[city].Mood))
                .DefaultIfEmpty(0).Max();
            var rate = Game.Age <= 2 ? 0.9 : Game.Age == 3 ? 0.5 : 0.25;
            return best * rate * Fade;
        }

        /// <summary>How much a token of the kind is wanted as an answer to a card.</summary>
        public double Wants(Resource token)
        {
            var short_ = Game.Amount(Color, Resource.MoodToken) < TokensWanted;
            return token == Resource.MoodToken ? short_ ? 3 : 1
                : short_ ? 0.5 : 2;
        }

        /// <summary>
        /// The points of what an answer does to the mood of a city of one's own; null when it is about something else.
        /// </summary>
        public double? MoodAnswer(ChoreAnswer answer)
        {
            if (answer.Fields is not [var city] || !Game.Contains(city) || Game[city].CityOwner != Color)
            {
                return null;
            }

            var mood = Game[city].Mood;
            var lower = mood == Mood.Happy ? Mood.None : Mood.Angry;
            Mood? to = answer.Kind switch
            {
                ChoreKind.Anger => Mood.Angry,
                ChoreKind.LowerMood => lower,
                // with infantry there, one of them is lost instead
                ChoreKind.CivilWar when Game[city].Units.GetValueOrDefault((Color, UnitType.Infantry)) == 0 => lower,
                ChoreKind.MakeHappy => Mood.Happy,
                _ => null,
            };
            return to is { } next ? MoodGain(city, mood, next) : null;
        }

        /// <summary>
        /// A second activation in a turn spoils the mood of a city. The bot does that for nothing but to hold a city
        /// that would likely be lost; in the last turn of all there is nothing left to spoil.
        /// </summary>
        public bool Sours(BotMove move)
        {
            HexCoord? city = move switch
            {
                CollectMove collect => collect.How?.StandIn ?? collect.City,
                BuildMove build => build.How?.StandIn ?? build.City,
                RecruitMove recruit => recruit.How?.StandIn ?? recruit.City,
                AdvanceMove { Study: Study.NewField } => Game.SeatOf(Leader.Gupta),
                OtherMove { Kind: Choice.Deed, About: Deed.DrawCards } => Game.SeatOf(Leader.Augustus),
                OtherMove { Kind: Choice.Deed, About: Deed.Inspire } => Game.SeatOf(Leader.Alexander),
                OtherMove { Kind: Choice.Deed, About: Gathered } => Game.SeatOf(Leader.Cyrus),
                OtherMove { Kind: Choice.Deed, About: Decreed } => Game.SeatOf(Leader.Caesar),
                OtherMove { Kind: Choice.Ability, About: Ability.Taxes } => Game.CnutSeat,
                _ => null,
            };
            return Turns > 0 && city is { } at && Game.TimesActivated(at) > 0 && Game[at].Mood != Mood.Angry
                   && !Defends(move, at);
        }

        // whether the move makes a city that would likely fall to an army next to it one that would likely hold, and,
        // of barbarians, one that no other city holds off already
        private bool Defends(BotMove move, HexCoord city)
        {
            var (guard, walled) = move switch
            {
                RecruitMove recruit when recruit.City == city => (Guard(city, recruit.Order.Units), Walled(city)),
                BuildMove { Element: CityElement.Fortress } build when build.City == city => (Guard(city), true),
                _ => (Guard(city), Walled(city)),
            };
            return NextDoor.Any(enemy =>
                enemy.At.Apart(city) == 1
                && BattleOdds.Of(enemy.Army, Guard(city), Walled(city)).Win > Repelled
                && BattleOdds.Of(enemy.Army, guard, walled).Win <= Repelled
                && (enemy.Color != PlayerColor.Barbarians || Elsewhere(city, enemy.At, enemy.Army) > Repelled));
        }

        // the best chance the army has of holding out against the other cities of the bot next to it
        private double Elsewhere(HexCoord city, HexCoord at, BattleOdds.Force army) =>
            _cities.Where(other => other != city && other.Apart(at) == 1)
                .Select(other => BattleOdds.Of(army, Guard(other), Walled(other)).Win)
                .DefaultIfEmpty(1)
                .Min();

        // the armies of others that stand next to a city of the bot
        private IEnumerable<(PlayerColor Color, HexCoord At, BattleOdds.Force Army)> NextDoor =>
            Hosts.Where(host => _cities.Any(city => city.Apart(host.At) == 1));

        // how well an army next door is met: fully where the city would as likely as not hold, else by up to half as
        // far as there are units for that
        private static double Held(double win, BattleOdds.Force guard, BattleOdds.Force army) =>
            win <= Repelled ? 1 : 0.5 * Math.Min(1, (double)guard.Count / Math.Max(1, army.Count));

        /// <summary>
        /// What that guard on the city does against the armies next to it: up to one for each barbarian army it holds
        /// that no other city of the bot holds already, half as much for one of a player, and below nothing for each it
        /// no longer does.
        /// </summary>
        public double Cover(HexCoord city, BattleOdds.Force guard, bool walled)
        {
            if (Game[city].CityOwner != Color)
            {
                return 0;
            }

            double sum = 0;
            foreach (var (color, at, army) in NextDoor.Where(enemy => enemy.At.Apart(city) == 1))
            {
                // the bot says where barbarians go among its cities, a player says so himself
                var barbarians = color == PlayerColor.Barbarians;
                var elsewhere = barbarians ? Elsewhere(city, at, army) : 1;
                sum += (barbarians ? 1 : Rivalry)
                       * (Held(Math.Min(elsewhere, BattleOdds.Of(army, guard, walled).Win), guard, army)
                          - Held(Math.Min(elsewhere, BattleOdds.Of(army, Guard(city), Walled(city)).Win), Guard(city), army));
            }

            return sum;
        }

        // a step of an army towards a city with barbarians next door and nothing near that holds them
        private bool Nears(MarchMove march) =>
            march.Group.Keys.Any(type => type.IsMilitary()) && Game[march.From].CityOwner != Color
            && NextDoor.Where(enemy => enemy.Color == PlayerColor.Barbarians).Any(enemy =>
            {
                var beside = _cities.Where(city => city.Apart(enemy.At) == 1).ToList();
                return beside.All(city => BattleOdds.Of(enemy.Army, Guard(city), Walled(city)).Win > Repelled)
                       && beside.Any(city => march.To.Apart(city) < march.From.Apart(city)
                                             && march.From.Apart(city) <= 3);
            });

        /// <summary>The points of what the move does against the armies next door.</summary>
        public double Defence(BotMove move) => Covered * move switch
        {
            RecruitMove recruit => Cover(recruit.City, Guard(recruit.City, recruit.Order.Units), Walled(recruit.City)),
            BuildMove { Element: CityElement.Fortress } build => Cover(build.City, Guard(build.City), true),
            MarchMove march => Cover(march.To, Guard(march.To, march.Group), Walled(march.To))
                               + Cover(march.From, Guard(march.From, march.Group, leaving: true), Walled(march.From))
                               + (Nears(march) ? 0.3 : 0),
            _ => 0,
        };

        /// <summary>
        /// Where to send a barbarian army: against a city of the bot that will hold it, and against another where it
        /// is likely to win. On the way, away from the cities that would not hold.
        /// </summary>
        public double Steering(BarbarianStep step)
        {
            var army = BattleOdds.Force.Of(Game[step.From].Units
                .Where(u => u.Key.Color == PlayerColor.Barbarians && u.Key.Type.IsMilitary())
                .Select(u => KeyValuePair.Create(u.Key.Type, u.Value)));
            var hex = Game[step.To];
            var mine = hex.CityOwner == Color || hex.Units.Keys.Any(u => u.Color == Color);
            if (mine)
            {
                return 5 - BattleOdds.Of(army, Guard(step.To), Walled(step.To)).Win * (2 + Stake(step.To));
            }

            if (hex.CityOwner is { } owner && owner != PlayerColor.Barbarians
                || hex.Units.Keys.Any(u => u.Color != PlayerColor.Barbarians))
            {
                return 7;
            }

            var beside = _cities.Where(city => city.Apart(step.To) == 1).ToList();
            var open = beside.Count > 0
                       && beside.All(city => BattleOdds.Of(army, Guard(city), Walled(city)).Win > Repelled);
            return open ? 3 : 4;
        }
    }
}
