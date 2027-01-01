namespace CoC.Game;

// The player's rules of play, laid over what the new bot weighs and the planning finds. Everything here is read off
// the table as a player sees it, and only this bot goes by it.
//
// 1. A threatened city is held by one unit more than the army that threatens it, a fortress standing for one; and an
//    attack is made with one unit more than it faces, with more where more can be spared.
// 2. Exploring weighs more. A third city, and any after it, is founded only where it reaches ground turned over in
//    the game, and the biggest city keeps at least two fields beside it that it can collect from.
// 3. The mood of the biggest city is not given up, but to keep that city from being lost.
// 4. What one collecting can bring is counted as a measure of strength of its own.
// 5. The most mood and culture tokens name the first player: the bot names itself in every age but the last, where
//    it goes last, and sometimes earlier too, to take the last turn of one age and the first of the next.
public sealed partial class HeuristicBrain4
{
    // rule 4: a resource more in one collecting of the best city, in points
    internal static double EconomyWeight = 0.5;

    // rule 1: a defender short of the margin, in points, for a city of size one with the enemy next to it
    internal static double MarginWeight = 1.2;

    // rule 1: an attacker short of one more than it faces, in points
    internal static double AttackShort = 0.8;

    // rule 2: what turning a new tile over is worth beside what the new bot gives it
    internal static double ExploreWeight = 0.7;

    // rule 2: a settler next to the unknown, a step from turning it over
    internal static double FrontierWeight = 0.15;

    // rule 2: with no explored field two steps from a city the barbarians settle right next to one
    internal static double BarbarianRoom = 0.4;

    // rule 5: the say over who starts the next age, in points, as the age ends
    internal static double ChooserWeight = 0.6;

    // free fields the biggest city keeps beside it
    private const int FieldsLeft = 2;

    // the lead in tokens that lets the bot count on the say an age later
    private const int SafeLead = 2;

    private static int TurnsLeft(GameState game) =>
        Math.Max(0, (game.LastAge - game.Age) * 3 + 3 - game.Round);

    private static double Fade(GameState game) => Math.Min(1, TurnsLeft(game) / 6.0);

    /// <summary>What the rules add to the position, beside what the new bot counts.</summary>
    internal static double Rules(GameState game, PlayerColor color) =>
        EconomyWeight * Fade(game) * Potential(game, color)
        - Shortfall(game, color)
        - (BarbariansAtTheGate(game, color) ? BarbarianRoom : 0)
        + FrontierWeight * Fade(game) * Math.Min(2, Frontier(game, color))
        + Say(game, color);

    private static double Standing(GameState game, PlayerColor color) =>
        HeuristicBrain2.Position(game, color) + Rules(game, color);

    // ----- rule 4: what one collecting brings -----

    /// <summary>The most resources a single collecting of one of the color's cities can bring as the table stands.</summary>
    internal static int Potential(GameState game, PlayerColor color) =>
        game.Cities(color).Select(city => Harvest(game, color, city)).DefaultIfEmpty(0).Max();

    private static int Harvest(GameState game, PlayerColor color, HexCoord city)
    {
        var range = game.Uses(color, Advance.Husbandry) ? 2 : 1;
        var far = range < 2 ? 0 : game.Uses(color, Advance.Roads) ? 2 : 1;
        int near = 0, sea = 0, beyond = 0;
        foreach (var hex in game.Hexes)
        {
            var apart = hex.Coord.Apart(city);
            if (apart > range || !Gives(game, color, city, hex))
            {
                continue;
            }

            if (apart == 2)
            {
                beyond += hex.IsLand ? 1 : 0;
            }
            else if (hex.IsLand)
            {
                near++;
            }
            else
            {
                sea = 1;
            }
        }

        return Math.Min(game.Capacity(city), near + sea + Math.Min(far, beyond));
    }

    // whether the city could collect something from the field: explored, not barren, nobody else's and without another
    // city on it
    private static bool Gives(GameState game, PlayerColor color, HexCoord city, Hex hex)
    {
        if (!hex.IsField || hex.IsFaceDown || hex.IsBarren || (hex.Coord != city && hex.HasSettlement)
            || hex.Units.Keys.Any(unit => unit.Color != color))
        {
            return false;
        }

        return hex.Terrain switch
        {
            Terrain.Plain or Terrain.Forest or Terrain.Mountains => true,
            Terrain.Wasteland => game.Uses(color, Advance.Irrigation) || game.Has(color, CivPower.FloodPlains),
            Terrain.Water => game.Uses(color, Advance.Fishing)
                             || game[city].CityElements.ContainsKey(CityElement.Port),
            _ => false,
        };
    }

    // ----- rule 1: one unit more -----

    private static int Soldiers(Hex hex, PlayerColor color) =>
        hex.Units.Where(u => u.Key.Color == color && u.Key.Type.IsMilitary()).Sum(u => u.Value);

    /// <summary>
    /// The strongest army that could attack the field before the color moves again: of a player with tactics two
    /// steps off, over land, or of the barbarians next to it. None where there is no such army.
    /// </summary>
    internal static (int Army, int Apart, PlayerColor Color) Threat(GameState game, PlayerColor color, HexCoord field)
    {
        (int Army, int Apart, PlayerColor Color) worst = (0, 0, PlayerColor.Barbarians);
        var order = game.TurnOrder.ToList();
        var mine = order.IndexOf(color);
        foreach (var hex in game.Hexes.Where(hex => hex.IsLand))
        {
            var apart = hex.Coord.Apart(field);
            if (apart is 0 or > 2)
            {
                continue;
            }

            foreach (var enemy in hex.Units.Keys.Where(u => u.Color != color).Select(u => u.Color).Distinct())
            {
                var army = Soldiers(hex, enemy);
                if (army <= worst.Army)
                {
                    continue;
                }

                if (enemy == PlayerColor.Barbarians)
                {
                    // they move by an event card only, and a field at a time
                    if (apart > 1)
                    {
                        continue;
                    }
                }
                else if (!(game.IsIbo(enemy) || game.Uses(enemy, Advance.Tactics))
                         // in the last round of the game who has had their turn gets no other
                         || game.Age >= game.LastAge && game.Round >= 3 && order.IndexOf(enemy) < mine
                         || apart == 2 && !hex.Coord.Neighbours().Any(mid => mid.Apart(field) == 1
                             && game.Contains(mid) && (game[mid].IsLand || game[mid].IsFaceDown)))
                {
                    continue;
                }

                worst = (army, apart, enemy);
            }
        }

        return worst;
    }

    // the defenders a threatened field should have: one more than come, as far as there is room
    private static int Wanted(GameState game, PlayerColor color, HexCoord field, int army) =>
        army == 0
            ? 0
            : Math.Min(army + 1, game.ArmyCap(color, game[field].Units.ContainsKey((color, UnitType.Leader))));

    private static int Walls(GameState game, PlayerColor color, HexCoord field) =>
        game[field].CityOwner == color && game[field].CityElements.ContainsKey(CityElement.Fortress) ? 1 : 0;

    /// <summary>How many defenders the city is short of its margin, with so many of them gone.</summary>
    internal static int Short(GameState game, PlayerColor color, HexCoord city, int gone = 0)
    {
        var threat = Threat(game, color, city);
        return Math.Max(0, Wanted(game, color, city, threat.Army)
                           - (Soldiers(game[city], color) - gone) - Walls(game, color, city));
    }

    // the recruit among the moves that brings the most defenders a city short of its margin still wants, the first
    // of those that bring as many
    private static BotMove? Reinforcement(GameState game, PlayerColor color, IReadOnlyList<BotMove> moves) => moves
        .OfType<RecruitMove>()
        .Select(recruit => (Move: recruit, Brings: Math.Min(Short(game, color, recruit.City),
            recruit.Order.Units.Where(u => u.Key.IsMilitary()).Sum(u => u.Value))))
        .Where(one => one.Brings > 0)
        .OrderByDescending(one => one.Brings)
        .Select(one => one.Move)
        .FirstOrDefault();

    // what the cities short of their margin weigh: more for a greater city and for a nearer enemy
    private static double Shortfall(GameState game, PlayerColor color, HexCoord? left = null, int gone = 0)
    {
        double total = 0;
        foreach (var city in game.Cities(color))
        {
            var threat = Threat(game, color, city);
            var missing = Wanted(game, color, city, threat.Army)
                          - (Soldiers(game[city], color) - (city == left ? gone : 0)) - Walls(game, color, city);
            if (missing <= 0)
            {
                continue;
            }

            var near = (threat.Apart <= 1 ? 1 : 0.75) * (threat.Color == PlayerColor.Barbarians ? 0.6 : 1);
            var stake = 1 + 0.25 * (game[city].CitySize - 1) + game[city].Wonders.Count;
            total += MarginWeight * Math.Min(missing, 3) * near * stake;
        }

        return total;
    }

    private static bool Fights(GameState game, HexCoord to, UnitType type) =>
        game[to].IsLand ? type.IsMilitary() : type == UnitType.Ship;

    private static int Strength(GameState game, MarchMove march) =>
        march.Group.Where(u => Fights(game, march.To, u.Key)).Sum(u => u.Value) + march.Pirates;

    // one more than stands on the field, and one more again for the fortress of its city
    private static int Needed(GameState game, PlayerColor color, HexCoord field)
    {
        var hex = game[field];
        var faced = hex.Units.Where(u => u.Key.Color != color && Fights(game, field, u.Key.Type)).Sum(u => u.Value);
        var walls = hex.IsLand && hex.CityOwner is { } owner && owner != color
                    && hex.CityElements.ContainsKey(CityElement.Fortress)
            ? 1
            : 0;
        return Math.Min(faced + 1 + walls, GameState.ArmyLimit);
    }

    // what an attack short of its margin weighs, and a march that leaves a threatened city short
    private static double Exposed(GameState game, PlayerColor color, BotMove move)
    {
        if (move is not MarchMove march || !game.IsAttack(march.To))
        {
            return 0;
        }

        var missing = Strength(game, march) is > 0 and var strength
            ? Math.Max(0, Needed(game, color, march.To) - strength)
            : 0;
        var gone = march.Group.Where(u => u.Key.IsMilitary()).Sum(u => u.Value);
        var bared = game[march.From].CityOwner == color && gone > 0
            ? Shortfall(game, color, march.From, gone) - Shortfall(game, color)
            : 0;
        return AttackShort * missing + bared;
    }

    // whether the field still has its margin with the group gone
    private static bool Spares(GameState game, PlayerColor color, MarchMove march) =>
        game[march.From].CityOwner != color
        || Short(game, color, march.From, march.Group.Where(u => u.Key.IsMilitary()).Sum(u => u.Value)) == 0;

    /// <summary>
    /// The attacks without those that another, with more of the same units and more, makes needless: one unit more
    /// goes wherever it can be spared.
    /// </summary>
    internal static List<BotMove> Reinforced(GameState game, PlayerColor color, IReadOnlyList<BotMove> moves)
    {
        var attacks = moves.OfType<MarchMove>().Where(march => game.IsAttack(march.To)).ToList();

        static int Count(MarchMove march, UnitType type) => march.Group.GetValueOrDefault(type);
        static bool SameWay(MarchMove a, MarchMove b) =>
            a.From == b.From && a.To == b.To && a.Roads == b.Roads && a.City == b.City;

        bool Outdone(MarchMove march) => attacks.Any(other =>
            SameWay(march, other) && other.Pirates >= march.Pirates && other.Into == march.Into
            && Enum.GetValues<UnitType>().All(type => Count(other, type) >= Count(march, type))
            && Strength(game, other) > Strength(game, march)
            && Spares(game, color, other));

        return [.. moves.Where(move => move is not MarchMove march || !attacks.Contains(march) || !Outdone(march))];
    }

    /// <summary>
    /// Attacks of the whole army that can be spared, which the moves offered need not hold: all of it but the
    /// defenders its city needs, the infantry staying behind first.
    /// </summary>
    private static List<BotMove> Strongest(GameState game, PlayerColor color)
    {
        List<BotMove> found = [];
        if (game.CurrentPlayer != color || game.Stage != GameStage.Turns || game.GroupsLeft == 0)
        {
            return found;
        }

        foreach (var hex in game.Hexes.Where(hex => hex.IsLand && Soldiers(hex, color) > 0))
        {
            var targets = hex.Coord.Neighbours().Where(game.IsAttack).ToList();
            if (targets.Count == 0)
            {
                continue;
            }

            var staying = hex.CityOwner == color
                ? Math.Max(0, Wanted(game, color, hex.Coord, Threat(game, color, hex.Coord).Army)
                              - Walls(game, color, hex.Coord))
                : 0;
            var group = new Dictionary<UnitType, int>();
            foreach (var type in new[] { UnitType.Infantry, UnitType.Cavalry, UnitType.Elephant, UnitType.Leader })
            {
                var there = game.Pickable(hex.Coord, type);
                var kept = Math.Min(there, staying);
                staying -= kept;
                if (there > kept)
                {
                    group[type] = there - kept;
                }
            }

            if (group.Count == 0)
            {
                continue;
            }

            found.AddRange(targets
                .Where(to => game.CheckMove(hex.Coord, to, group) == TurnRefusal.None)
                .Select(to => new MarchMove(hex.Coord, to, group)));
        }

        return found;
    }

    // ----- rule 2: exploring, and where to found -----

    private static bool Explores(GameState game, BotMove move) =>
        move is MarchMove march && game[march.To].IsFaceDown;

    // what turning over the tile is worth: most early, and most of all before the first new one
    private static double Discovering(GameState game, BotMove move)
    {
        if (!Explores(game, move) || TurnsLeft(game) == 0)
        {
            return 0;
        }

        var early = game.Age <= 3 ? 1 : 0.6;
        var first = game.Turn.Laid.Count == 0 ? 1.3 : 1;
        var who = ((MarchMove)move).Group.ContainsKey(UnitType.Settler) ? 1 : 0.7;
        return ExploreWeight * early * first * who * Fade(game);
    }

    // settlers out of the cities with the unknown beside them
    private static int Frontier(GameState game, PlayerColor color) => game.Hexes
        .Where(hex => hex.CityOwner != color && hex.Units.ContainsKey((color, UnitType.Settler))
                      && hex.Coord.Neighbours().Any(next => game.Contains(next) && game[next].IsFaceDown))
        .Sum(hex => hex.Units[(color, UnitType.Settler)]);

    // barbarians settle two fields from a city where there is such a field, and only otherwise next to one
    private static bool BarbariansAtTheGate(GameState game, PlayerColor color)
    {
        var mine = game.Cities(color);
        if (mine.Count == 0 || TurnsLeft(game) == 0)
        {
            return false;
        }

        return !game.Hexes.Any(hex => hex is { IsLand: true, IsFaceDown: false, IsBarren: false }
                                      && hex.Terrain != Terrain.Wasteland && hex.CityElements.Count == 0
                                      && hex.Units.Count == 0
                                      && mine.Min(city => city.Apart(hex.Coord)) == 2
                                      && !hex.Coord.Neighbours().Any(next => game.Contains(next)
                                          && game[next].CityOwner is { } owner && owner != color));
    }

    /// <summary>
    /// Whether founding a city on the field would bring nothing: the third city and any after it has to reach ground
    /// turned over in the game, beside no city there is. On a map with nothing to turn over the question is not asked,
    /// nor in the last turn, when a settlement is a point and nothing else.
    /// </summary>
    internal static bool Barren(GameState game, PlayerColor color, HexCoord field)
    {
        var cities = game.Cities(color);
        if (cities.Count < 2 || TurnsLeft(game) == 0
            || game.Turn.Laid.Count == 0 && !game.Hexes.Any(hex => hex.IsFaceDown))
        {
            return false;
        }

        return !field.Neighbours().Append(field).Where(game.Contains).Any(at =>
            game[at] is { IsLand: true, IsFaceDown: false, IsStartTile: false }
            && cities.All(city => city.Apart(at) > 1));
    }

    /// <summary>The biggest city of the color, the first founded of those of one size.</summary>
    internal static HexCoord? Capital(GameState game, PlayerColor color) =>
        game.Cities(color)
            .OrderByDescending(city => game[city].CitySize)
            .ThenBy(city => game[city].CityNumber)
            .Select(city => (HexCoord?)city)
            .FirstOrDefault();

    /// <summary>Whether founding a city on the field would leave the biggest one short of fields to collect from.</summary>
    internal static bool Crowds(GameState game, PlayerColor color, HexCoord field)
    {
        if (Capital(game, color) is not { } capital || TurnsLeft(game) == 0 || field.Apart(capital) != 1)
        {
            return false;
        }

        var free = capital.Neighbours()
            .Where(next => game.Contains(next) && Gives(game, color, capital, game[next]))
            .ToList();
        return free.Contains(field) && free.Count - 1 < FieldsLeft;
    }

    // ----- rule 3: the mood of the biggest city -----

    private static bool Biggest(GameState game, PlayerColor color, HexCoord city) =>
        game[city].CityOwner == color
        && game[city].CitySize == game.Cities(color).Max(one => game[one].CitySize);

    /// <summary>
    /// Whether the move costs the biggest city a step of its mood, with no army about to take it that the move would
    /// help to hold off.
    /// </summary>
    internal static bool Sours(GameState game, PlayerColor color, BotMove move)
    {
        HexCoord? worked = move switch
        {
            CollectMove collect => collect.How?.StandIn ?? collect.City,
            BuildMove build => build.How?.StandIn ?? build.City,
            RecruitMove recruit => recruit.How?.StandIn ?? recruit.City,
            WonderMove wonder => wonder.How?.StandIn ?? wonder.City,
            AdvanceMove { Study: Study.NewField } => game.SeatOf(Leader.Gupta),
            OtherMove { Kind: Choice.Deed, About: Deed.DrawCards } => game.SeatOf(Leader.Augustus),
            OtherMove { Kind: Choice.Deed, About: Deed.Inspire } => game.SeatOf(Leader.Alexander),
            OtherMove { Kind: Choice.Deed, About: Gathered } => game.SeatOf(Leader.Cyrus),
            OtherMove { Kind: Choice.Deed, About: Decreed } => game.SeatOf(Leader.Caesar),
            OtherMove { Kind: Choice.Ability, About: Ability.Taxes } => game.CnutSeat,
            _ => null,
        };
        if (worked is not { } city || TurnsLeft(game) == 0 || game.TimesActivated(city) == 0
            || game[city].Mood == Mood.Angry || !Biggest(game, color, city))
        {
            return false;
        }

        var holds = move is RecruitMove raised && raised.City == city
                    || move is BuildMove { Element: CityElement.Fortress } wall && wall.City == city;
        return !(holds && Short(game, color, city) > 0);
    }

    // an answer to a card that takes a step of mood off the biggest city
    private static bool Angers(GameState game, PlayerColor color, BotMove move) =>
        move is OtherMove { About: ChoreAnswer { Fields: [var city] } answer }
        && game.Contains(city) && game[city].CityOwner == color && Biggest(game, color, city)
        && game[city].Mood != Mood.Angry
        && (answer.Kind is ChoreKind.Anger or ChoreKind.LowerMood
            || answer.Kind == ChoreKind.CivilWar
            && !game[city].Units.ContainsKey((color, UnitType.Infantry)));

    /// <summary>Whether the rules tell the bot to leave the move be.</summary>
    private static bool Forbidden(GameState game, PlayerColor color, BotMove move) => move switch
    {
        FoundMove found => Barren(game, color, found.Field) || Crowds(game, color, found.Field),
        _ => Sours(game, color, move),
    };

    // ----- rule 5: who starts the next age -----

    // the most tokens another has put up for that say
    private static int TopRival(GameState game, PlayerColor color) =>
        game.Players.Where(other => other != color).Select(game.Bid).DefaultIfEmpty(0).Max();

    // worth the more the nearer the end of the age, and nothing in the last one, after which nobody is asked
    private static double Say(GameState game, PlayerColor color)
    {
        if (game.Age >= game.LastAge || game.Stage != GameStage.Turns)
        {
            return 0;
        }

        var urgency = game.Round switch { >= 3 => 1, 2 => 0.5, _ => 0.2 };
        var held = game.Chooser == color ? 1
            : game.Bid(color) >= TopRival(game, color) - 1 ? 0.3
            : 0;
        return ChooserWeight * urgency * held;
    }

    /// <summary>
    /// Whom the bot names to start the next age: itself, but for the last age, where it goes last. It goes last too,
    /// now and then, when nothing an event brings can hurt it much, the say is safely its own and there is something
    /// to strike at: the turn after that it takes the end of one age and the start of the next, six actions in a row.
    /// </summary>
    internal static PlayerColor Starter(GameState game, PlayerColor color)
    {
        var seated = game.Seating.Where(game.Players.Contains).ToList();
        var after = seated[(seated.IndexOf(color) + 1) % seated.Count];
        var next = game.Age + 1;
        if (next >= game.LastAge)
        {
            return after;
        }

        var shielded = game.Uses(color, Advance.Irrigation) && game.Uses(color, Advance.Sanitation)
                                                            && game.Uses(color, Advance.Myths);
        var lead = game.Bid(color) - TopRival(game, color);
        // the say of the age after next has to be able to name the bot first
        return shielded && next + 1 < game.LastAge && lead >= SafeLead && Poised(game, color) ? after : color;
    }

    // an army that could march on a city of another with its margin, or the culture for a wonder
    private static bool Poised(GameState game, PlayerColor color) =>
        game.Amount(color, Resource.CultureToken) >= 5
        || game.Uses(color, Advance.Tactics) && game.Hexes.Any(hex =>
            hex.CityOwner is { } owner && owner != color && game.Hexes.Any(from =>
                from.Coord.Apart(hex.Coord) <= 2 && Soldiers(from, color) >= Needed(game, color, hex.Coord)));

    // the answers naming the first player, the chosen one ahead
    private static bool Names(BotMove move, PlayerColor first) =>
        move is OtherMove { Kind: Choice.Summary, About: PlayerColor named } && named == first;
}
