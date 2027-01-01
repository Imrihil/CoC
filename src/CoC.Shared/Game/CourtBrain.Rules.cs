using System.Collections.Concurrent;

namespace CoC.Game;

// The player's rules of play, held here as they were given:
//
// 1. A threatened city is held by one unit more than the army that threatens it, a fortress standing for one; and an
//    attack is made with one unit more than it faces, with more where more can be spared.
// 2. Exploring weighs more. A third city, and any after it, is founded only where it reaches ground turned over in
//    the game, and the biggest city keeps at least two fields beside it that it can collect from.
// 3. The mood of a city is not given up, but to keep that city from being lost; a wonder may cost a lesser city that.
// 4. What one collecting can bring is a measure of strength of its own.
// 5. The most mood and culture tokens name the first player: the bot names itself in every age but the last, where
//    it goes last, and sometimes earlier too, to take the last turn of one age and the first of the next.
public sealed partial class CourtBrain
{
    // free fields the biggest city keeps beside it
    private const int FieldsLeft = 2;

    // the lead in tokens that lets the bot count on the say an age later
    private const int SafeLead = 2;

    // ----- rule 4: what one collecting brings -----

    private static int Harvest(GameState game, PlayerColor color, HexCoord city)
    {
        var range = game.Uses(color, Advance.Husbandry) ? 2 : 1;
        var far = range < 2 ? 0 : game.Uses(color, Advance.Roads) ? 2 : 1;
        int near = 0, sea = 0, beyond = 0;
        for (var apart = 0; apart <= range; apart++)
        {
            foreach (var coord in Ring(city, apart))
            {
                if (!game.Contains(coord) || game[coord] is var hex && !Gives(game, color, city, hex))
                {
                    continue;
                }

                var land = game[coord].IsLand;
                if (apart == 2)
                {
                    beyond += land ? 1 : 0;
                }
                else if (land)
                {
                    near++;
                }
                else
                {
                    sea = 1;
                }
            }
        }

        return Math.Min(game.Capacity(city), near + sea + Math.Min(far, beyond));
    }

    // the fields so many steps from one, worked out once
    private static readonly ConcurrentDictionary<(HexCoord, int), HexCoord[]> Rings = new();

    private static HexCoord[] Ring(HexCoord center, int apart) => Rings.GetOrAdd((center, apart), static key =>
    {
        var (at, steps) = key;
        return steps switch
        {
            0 => [at],
            1 => [.. at.Neighbours()],
            _ => [.. Ring(at, steps - 1).SelectMany(next => next.Neighbours())
                .Where(next => next.Apart(at) == steps).Distinct()],
        };
    });

    // whether the city could collect something from the field: explored, not barren, nobody else's and without another
    // city on it
    private static bool Gives(GameState game, PlayerColor color, HexCoord city, Hex hex)
    {
        if (!hex.IsField || hex.IsFaceDown || hex.IsBarren || (hex.Coord != city && hex.HasSettlement))
        {
            return false;
        }

        foreach (var unit in hex.Units.Keys)
        {
            if (unit.Color != color)
            {
                return false;
            }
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

    private static int Soldiers(Hex hex, PlayerColor color)
    {
        var found = 0;
        foreach (var (unit, count) in hex.Units)
        {
            if (unit.Color == color && unit.Type.IsMilitary())
            {
                found += count;
            }
        }

        return found;
    }

    /// <summary>
    /// The strongest army that could attack the field before the color moves again: of a player with tactics two
    /// steps off, over land, or one a ship can set down by it, or of the barbarians next to it. None where there is no
    /// such army.
    /// </summary>
    internal static (int Army, int Apart, PlayerColor Color) Threat(GameState game, PlayerColor color, HexCoord field)
    {
        (int Army, int Apart, PlayerColor Color) worst = (0, 0, PlayerColor.Barbarians);
        foreach (var coord in Ring(field, 1).Concat(Ring(field, 2)))
        {
            if (!game.Contains(coord) || game[coord] is var hex && (hex.Units.Count == 0 || !hex.IsLand))
            {
                continue;
            }

            var apart = hex.Coord.Apart(field);

            foreach (var (enemy, _) in hex.Units.Keys)
            {
                if (enemy == color)
                {
                    continue;
                }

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
                         || game.Age >= game.LastAge && game.Round >= 3 && Before(game, enemy, color)
                         || apart == 2 && !hex.Coord.Neighbours().Any(mid => mid.Apart(field) == 1
                             && game.Contains(mid) && (game[mid].IsLand || game[mid].IsFaceDown)))
                {
                    continue;
                }

                worst = (army, apart, enemy);
            }
        }

        var (sailing, from) = Afloat(game, color, field);
        return sailing > worst.Army ? (sailing, 2, from) : worst;
    }

    // the strongest army a ship could set down by the field within a turn: one aboard already, or one ashore by a sea
    // its color has ships on, as many of it as they hold
    private static (int Army, PlayerColor Color) Afloat(GameState game, PlayerColor color, HexCoord field)
    {
        (int Army, PlayerColor Color) worst = (0, PlayerColor.Barbarians);
        List<PlayerColor>? sailors = null;
        foreach (var hex in game.Hexes)
        {
            foreach (var (enemy, type) in hex.Units.Keys)
            {
                if (type == UnitType.Ship && enemy != color && !(sailors ??= []).Contains(enemy))
                {
                    sailors.Add(enemy);
                }
            }
        }

        foreach (var enemy in sailors ?? [])
        {
            if (!(game.IsIbo(enemy) || game.Uses(enemy, Advance.Tactics))
                || game.Age >= game.LastAge && game.Round >= 3 && Before(game, enemy, color))
            {
                continue;
            }

            foreach (var sea in Seas(game, game.Uses(enemy, Advance.Navigation)))
            {
                if (!field.Neighbours().Any(sea.Contains))
                {
                    continue;
                }

                var ships = sea.Sum(at => game[at].Units.GetValueOrDefault((enemy, UnitType.Ship)));
                if (ships == 0)
                {
                    continue;
                }

                var army = sea.Concat(sea.SelectMany(at => at.Neighbours())
                        .Where(at => game.Contains(at) && game[at].IsLand))
                    .Max(at => Soldiers(game[at], enemy));
                army = Math.Min(army, ships * game.ShipRoom(enemy));
                if (army > worst.Army)
                {
                    worst = (army, enemy);
                }
            }
        }

        return worst;
    }

    private static bool Before(GameState game, PlayerColor one, PlayerColor other)
    {
        foreach (var color in game.TurnOrder)
        {
            if (color == one || color == other)
            {
                return color == one;
            }
        }

        return false;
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

    // what the cities short of their margin weigh: more for a greater city and for a nearer enemy
    private static double Shortfall(GameState game, PlayerColor color, HexCoord? left = null, int gone = 0)
    {
        double total = 0;
        if (!game.Hexes.Any(hex => hex.Units.Keys.Any(unit => unit.Color != color && unit.Type.IsMilitary())))
        {
            return 0;
        }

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
            total += Math.Min(missing, 3) * near * stake;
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

    // whether the field still has its margin with the group gone
    private static bool Spares(GameState game, PlayerColor color, MarchMove march) =>
        game[march.From].CityOwner != color
        || Short(game, color, march.From, march.Group.Where(u => u.Key.IsMilitary()).Sum(u => u.Value)) == 0;

    /// <summary>
    /// The attacks without those that another, with more of the same units and more, makes needless: one unit more
    /// goes wherever it can be spared.
    /// </summary>
    internal static List<BotMove> Reinforced(GameState game, PlayerColor color, List<BotMove> moves)
    {
        var attacks = moves.OfType<MarchMove>().Where(march => game.IsAttack(march.To)).ToList();
        if (attacks.Count == 0)
        {
            return moves;
        }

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

        foreach (var hex in game.Hexes)
        {
            if (hex.Units.Count == 0 || !hex.IsLand || Soldiers(hex, color) == 0)
            {
                continue;
            }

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

    // ----- rule 2: where to found -----

    // barbarians settle two fields from a city where there is such a field, and only otherwise next to one
    private static bool BarbariansAtTheGate(Table table)
    {
        var (game, color) = (table.Game, table.Color);
        if (table.Cities.Count == 0 || TurnsLeft(game) == 0)
        {
            return false;
        }

        foreach (var city in table.Cities)
        {
            foreach (var coord in Ring(city.Coord, 2))
            {
                if (game.Contains(coord)
                    && game[coord] is { IsLand: true, IsFaceDown: false, IsBarren: false } hex
                    && hex.Terrain != Terrain.Wasteland && hex.CityElements.Count == 0 && hex.Units.Count == 0
                    && table.Cities.All(other => other.Coord.Apart(coord) >= 2)
                    && !Ring(coord, 1).Any(next => game.Contains(next)
                                                   && game[next].CityOwner is { } owner && owner != color))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>
    /// Whether founding a city on the field would bring nothing: the third city and any after it has to reach ground
    /// turned over in the game, beside no city there is. On a map with nothing to turn over the question is not asked,
    /// nor in the last turn, when a settlement is a point and nothing else.
    /// </summary>
    internal static bool Barren(GameState game, PlayerColor color, HexCoord field, HexCoord? planned = null)
    {
        // a place another settler is counted for stands for a city there
        var cities = planned is { } one ? [.. game.Cities(color), one] : game.Cities(color).ToList();
        if (cities.Count < 2 || TurnsLeft(game) == 0
            || game.Turn.Laid.Count == 0 && !game.Hexes.Any(hex => hex.IsFaceDown))
        {
            return false;
        }

        return !field.Neighbours().Append(field).Where(game.Contains).Any(at =>
            game[at] is { IsLand: true, IsFaceDown: false, IsStartTile: false }
            && cities.All(city => city.Apart(at) > 1));
    }

    // a choice for the dice already made is not made over: taken back and made again, the dice would never be thrown
    private static bool Remade(GameState game, BotMove move) =>
        move is OtherMove { Kind: Choice.Battle, About: BattlePress press } && game.Turn.Battle is { } battle
        && press.What switch
        {
            "immortals" => battle.Side(press.Attacker).Immortals > 0,
            "siege" => battle.NoFortressDie || battle.NoFortressCancel,
            "steel" => battle.Side(press.Attacker).SteelWeapons,
            "akbar" => battle.Side(press.Attacker).Akbar,
            "gotoba" => battle.Side(press.Attacker).GoToba,
            "breaksiege" => battle.Side(press.Attacker).BreakSiege,
            _ => false,
        };

    // ----- no turn is let pass whole -----

    /// <summary>Whether the move is of a kind that takes one of the turn's actions.</summary>
    internal static bool Acts(BotMove move) => Work(move) || move is MarchMove or InfluenceMove;

    /// <summary>Whether the move takes an action: one of those kinds, or a card or an ability that does.</summary>
    internal static bool Takes(GameState game, BotMove move)
    {
        if (Acts(move))
        {
            return true;
        }

        if (move is not OtherMove)
        {
            return false;
        }

        var after = game.Twin(new Random(1));
        return move.Run(after, new Random(1)) && after.ActionsTaken > game.ActionsTaken;
    }

    /// <summary>An attack without its margin: not made even where there is nothing else to do.</summary>
    internal static bool Rash(GameState game, PlayerColor color, BotMove move) =>
        move is MarchMove march && game.IsAttack(march.To) && Strength(game, march) < Needed(game, color, march.To);

    // the color's turn with no action taken in it yet: it is not ended while anything can take one
    private static bool Untouched(GameState game, PlayerColor color) =>
        game.CurrentPlayer == color && game.Stage == GameStage.Turns && game.ActionsTaken == 0 && game.ActionLimit > 0;

    /// <summary>The biggest city of the color, the first founded of those of one size.</summary>
    private static HexCoord? Capital(GameState game, PlayerColor color) =>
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

    // ----- rule 3: the mood of the cities -----

    private static bool Biggest(GameState game, PlayerColor color, HexCoord city) =>
        game[city].CityOwner == color
        && game[city].CitySize == game.Cities(color).Max(one => game[one].CitySize);

    // the city whose mood the move would take a step off, being activated a second time in the turn
    private static HexCoord? Soured(GameState game, PlayerColor color, BotMove move)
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
            || game[city].Mood == Mood.Angry || game[city].CityOwner != color)
        {
            return null;
        }

        // an army about to take it, and the move helps to hold it off
        var holds = move is RecruitMove raised && raised.City == city
                    && raised.Order.Units.Any(unit => unit.Value > 0 && unit.Key.IsMilitary())
                    || move is BuildMove { Element: CityElement.Fortress } wall && wall.City == city;
        return holds && Short(game, color, city) > 0 ? null : city;
    }

    /// <summary>
    /// Whether the move costs a city a step of its mood, with no army about to take it that the move would help to
    /// hold off. A wonder is worth the mood of a city that is not the biggest.
    /// </summary>
    internal static bool Sours(GameState game, PlayerColor color, BotMove move) =>
        Soured(game, color, move) is { } city && (move is not WonderMove || Biggest(game, color, city));

    /// <summary>
    /// Whether the move is one the turn must not be ended without: it brings something and the rules have nothing
    /// against it.
    /// </summary>
    internal static bool Due(GameState game, PlayerColor color, BotMove move) =>
        Work(move) && !Forbidden(game, color, move);

    // an answer to a card that takes a step of mood off a city of one's own
    private static bool Angers(GameState game, PlayerColor color, BotMove move) =>
        Angered(game, color, move) is not null;

    private static HexCoord? Angered(GameState game, PlayerColor color, BotMove move) =>
        move is OtherMove { About: ChoreAnswer { Fields: [var city] } answer }
        && game.Contains(city) && game[city].CityOwner == color && game[city].Mood != Mood.Angry
        && (answer.Kind is ChoreKind.Anger or ChoreKind.LowerMood
            || answer.Kind == ChoreKind.CivilWar
            && !game[city].Units.ContainsKey((color, UnitType.Infantry)))
            ? city
            : null;

    // leaves out the answers that anger a city where there are others: first those that anger the biggest
    private static void SpareMood(GameState game, PlayerColor color, List<BotMove> moves)
    {
        Spare(move => Angered(game, color, move) is { } city && Biggest(game, color, city));
        Spare(move => Angers(game, color, move));

        void Spare(Predicate<BotMove> angering)
        {
            if (!moves.TrueForAll(angering))
            {
                moves.RemoveAll(angering);
            }
        }
    }

    // settlers walk apart: together they see the same ground and found one city between them. Past the start of the
    // game two may share a field all the same, with soldiers along
    private static bool Bunches(GameState game, PlayerColor color, MarchMove march)
    {
        var settlers = march.Group.GetValueOrDefault(UnitType.Settler);
        if (settlers == 0)
        {
            return false;
        }

        var there = game[march.To].CityOwner == color
            ? 0
            : game[march.To].Units.GetValueOrDefault((color, UnitType.Settler));
        return settlers + there > 1
               && (game.Age <= 3 || !march.Group.Keys.Any(type => type.IsMilitary()) && Soldiers(game[march.To], color) == 0);
    }

    /// <summary>Whether the rules tell the bot to leave the move be.</summary>
    internal static bool Forbidden(GameState game, PlayerColor color, BotMove move) => move switch
    {
        FoundMove found => Barren(game, color, found.Field) || Crowds(game, color, found.Field),
        MarchMove march => Bunches(game, color, march)
                           || game.IsAttack(march.To) && Strength(game, march) < Needed(game, color, march.To),
        // a city is never given up for a gold: weighed, one under threat looked better gone than defended
        OtherMove { Kind: Choice.Summary, About: HexCoord } => true,
        _ => Remade(game, move) || Sours(game, color, move),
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
        return urgency * held;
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
}
