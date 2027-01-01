namespace CoC.Game;

public sealed partial class HeuristicBrain2
{
    // cities a bot means to have before it stops raising settlers
    private const int WantedCities = 5;

    // as far as a settler looks ahead for a place to settle
    private const int Ahead = 3;

    // the start of the game, when settlers are for founding cities and never share a field
    private const int StartAges = 2;

    /// <summary>What the bot makes of the table as it stands, worked out as it is asked for.</summary>
    private sealed partial class View
    {
        private readonly Dictionary<HexCoord, double> _spots = [];
        private readonly IReadOnlyList<HexCoord> _cities;
        private readonly List<HexCoord> _enemies;
        private readonly Lazy<List<HexCoord>> _targets;
        private readonly Lazy<Aims> _aims;

        public View(GameState game, PlayerColor color)
        {
            Game = game;
            Color = color;
            _aims = new(() => AimsOf(game, color));
            _cities = game.Cities(color);
            _enemies =
            [
                .. game.Hexes
                    .Where(hex => hex.Units.Any(u => u.Key.Color != color && u.Key.Type.IsMilitary()))
                    .Select(hex => hex.Coord),
            ];
            _targets = new(() =>
            [
                .. game.Hexes
                    .Where(hex => hex.HasSettlement && hex.CityOwner != color)
                    .Select(hex => hex.Coord),
            ]);
            var mine = game.Hexes.SelectMany(hex => hex.Units).Where(u => u.Key.Color == color).ToList();
            SettlersWanted = Math.Max(0, WantedCities - _cities.Count
                                                      - mine.Where(u => u.Key.Type == UnitType.Settler).Sum(u => u.Value));
            Armies = mine.Where(u => u.Key.Type.IsMilitary()).Sum(u => u.Value);
            HasLeader = mine.Any(u => u.Key.Type == UnitType.Leader);
            HasShip = mine.Any(u => u.Key.Type == UnitType.Ship);
            Undefended = _cities.Count(city => Threatened(city) && game[city].ArmySize == 0);
        }

        public GameState Game { get; }
        public PlayerColor Color { get; }
        public int SettlersWanted { get; }
        public int Armies { get; }
        public bool HasLeader { get; }
        public bool HasShip { get; }
        public int Undefended { get; }
        public Aims Aims => _aims.Value;

        // nothing left after the game is over is worth anything
        private bool LastTurns => Game.Age >= 6 && Game.Round >= 3;

        /// <summary>Whether an enemy army could get at the field in two moves.</summary>
        public bool Threatened(HexCoord field) => _enemies.Any(enemy => enemy.Apart(field) <= 2);

        public bool Danger(HexCoord field) => _enemies.Any(enemy => enemy.Apart(field) <= 1);

        /// <summary>
        /// Settlers walk apart: together they see the same ground and found one city between them. Past the start of
        /// the game two may share a field all the same, escorted where there is danger, or to carry goods.
        /// </summary>
        public bool Bunches(MarchMove move)
        {
            var settlers = move.Group.GetValueOrDefault(UnitType.Settler);
            if (settlers == 0)
            {
                return false;
            }

            var there = Game[move.To].CityOwner == Color
                ? 0
                : Game[move.To].Units.GetValueOrDefault((Color, UnitType.Settler));
            return settlers + there > 1 && (Game.Age <= StartAges || !(Escorted(move) || Trading(move.To)));
        }

        private bool Escorted(MarchMove move) =>
            (Threatened(move.From) || Threatened(move.To))
            && (move.Group.Keys.Any(type => type.IsMilitary())
                || Game[move.To].Units.Keys.Any(unit => unit.Color == Color && unit.Type.IsMilitary()));

        // two settlers on one field carry goods to two cities
        private bool Trading(HexCoord at) =>
            Game.Uses(Color, Advance.TradeRoutes) && Game.TradeCitiesWithin(Color, at) > 1;

        public bool OnCoast(HexCoord field) =>
            field.Neighbours().Any(next => Game.Contains(next) && Game[next].Terrain == Terrain.Water);

        /// <summary>Fields of the unknown next to the one given.</summary>
        public int Unexplored(HexCoord field) =>
            field.Neighbours().Append(field).Count(next => Game.Contains(next) && Game[next].IsFaceDown);

        /// <summary>The first of the two main cities.</summary>
        public HexCoord? MainCity => CoreCities.Count > 0 ? CoreCities[0] : null;

        // how far a city of the bot collects: husbandry reaches a step further
        private int CollectRange => Game.Uses(Color, Advance.Husbandry) ? 2 : 1;

        // what the field gives at a collecting, as far as its terrain goes
        private Resource? Grows(HexCoord field) => Game[field] switch
        {
            { IsFaceDown: true } or { IsBarren: true } => null,
            { Terrain: Terrain.Plain } => Resource.Food,
            { Terrain: Terrain.Mountains } => Resource.Ore,
            { Terrain: Terrain.Forest } => Resource.Wood,
            { Terrain: Terrain.Water } when Game.Uses(Color, Advance.Fishing) => Resource.Food,
            { Terrain: Terrain.Wasteland } when Game.Uses(Color, Advance.Irrigation) => Resource.Food,
            _ => null,
        };

        // the fields a city collects from: its own, and those in reach with no other city on them, only land
        // two steps off
        private List<(HexCoord At, Resource Gives)> Collectable(HexCoord city) =>
        [
            .. Game.Hexes
                .Where(hex => hex.Coord.Apart(city) <= CollectRange && (hex.Coord == city || !hex.HasSettlement)
                              && (hex.Coord.Apart(city) < 2 || hex.IsLand))
                .Select(hex => (hex.Coord, Gives: Grows(hex.Coord)))
                .Where(field => field.Gives is not null)
                .Select(field => (field.Coord, field.Gives!.Value)),
        ];

        /// <summary>
        /// What a city on the field would take from the collecting of the biggest one: a field it can spare less the
        /// fewer it has left of the four to six it wants, and worse the kind of resource it is cut off from, food most
        /// of all. A grown city needs its fields more the later it gets.
        /// </summary>
        public double Crowding(HexCoord field)
        {
            if (MainCity is not { } main || field == main || field.Apart(main) > CollectRange)
            {
                return 0;
            }

            var fields = Collectable(main);
            if (!fields.Any(one => one.At == field))
            {
                return 0;
            }

            var left = fields.Where(one => one.At != field).ToList();
            var lost = fields.Select(one => one.Gives).Except(left.Select(one => one.Gives)).ToList();
            var cost = (left.Count < 4 ? 2.5 : left.Count < 6 ? 1.2 : 0.4)
                       + (lost.Contains(Resource.Food) ? 3 : lost.Count * 1.5);
            // what lies two steps off is collected only one or two a turn
            var near = field.Apart(main) < 2 ? 1 : 0.5;
            return cost * near * (0.5 + 0.1 * (Game.Age - 1));
        }

        /// <summary>
        /// What turning over the tile under the field is likely to bring: new ground to settle, and more to collect
        /// for the cities next to it, the biggest one most of all.
        /// </summary>
        public double Discovery(HexCoord field)
        {
            if (!Game[field].IsFaceDown)
            {
                return 0;
            }

            var tile = Game.RegionOf(field);
            var hidden = Game.Hexes.Where(hex => hex.IsFaceDown && Game.RegionOf(hex.Coord) == tile)
                .Select(hex => hex.Coord)
                .ToList();
            var near = hidden.Count(at => _cities.Any(city => city.Apart(at) <= CollectRange));
            var main = MainCity is { } biggest ? hidden.Count(at => at.Apart(biggest) <= CollectRange) : 0;
            return 0.35 + 0.05 * near + 0.1 * main;
        }

        /// <summary>How good a place for a city the field is.</summary>
        public double Spot(HexCoord field)
        {
            if (_spots.TryGetValue(field, out var known))
            {
                return known;
            }

            var kinds = new HashSet<Terrain>();
            double total = 0;
            foreach (var at in field.Neighbours().Append(field).Where(Game.Contains))
            {
                var hex = Game[at];
                var yields = hex.IsFaceDown ? 0.5
                    : hex.IsBarren ? 0
                    : hex.Terrain switch
                    {
                        Terrain.Plain => 1.0,
                        Terrain.Forest or Terrain.Mountains => 0.9,
                        Terrain.Water => 0.6,
                        _ => 0,
                    };
                // the field of a city yields to that city alone, and what lies next to one's own is shared
                if (at != field && hex.HasSettlement)
                {
                    continue;
                }

                if (at != field && _cities.Any(city => city.Apart(at) <= 1))
                {
                    yields *= 0.3;
                }

                if (yields > 0.5 && kinds.Add(hex.Terrain))
                {
                    total += 0.5;
                }

                total += yields;
            }

            total -= (Danger(field) ? 3 : Threatened(field) ? 1.5 : 0) + Crowding(field) * CrowdedSpot;
            return _spots[field] = total;
        }

        /// <summary>
        /// The bot's settlers outside its cities, but for so many that are leaving the field: the ground around them is
        /// as good as taken.
        /// </summary>
        public IReadOnlyList<HexCoord> OtherSettlers(HexCoord from, int leaving = int.MaxValue) =>
        [
            .. Game.Hexes
                .Where(hex => hex.CityOwner != Color
                              && hex.Units.GetValueOrDefault((Color, UnitType.Settler))
                              > (hex.Coord == from ? leaving : 0))
                .Select(hex => hex.Coord),
        ];

        /// <summary>The best place to settle within a few steps, less the way there.</summary>
        public double Reach(HexCoord from, IReadOnlyList<HexCoord> taken)
        {
            var best = 0.0;
            var seen = new HashSet<HexCoord> { from };
            List<HexCoord> front = [from];
            for (var step = 0; step <= Ahead; step++)
            {
                foreach (var at in front)
                {
                    var hex = Game[at];
                    if (hex.IsLand && !hex.IsFaceDown && !hex.HasSettlement && !taken.Any(other => other.Apart(at) <= 1))
                    {
                        best = Math.Max(best, Spot(at) - step * 1.2);
                    }
                }

                front =
                [
                    .. front.SelectMany(at => at.Neighbours())
                        .Where(next => Game.Contains(next) && Game[next].IsLand && seen.Add(next)),
                ];
            }

            return best;
        }

        // ----- advances -----

        /// <summary>What an advance is worth to have, beside the half point of it, for a choice made with no price.</summary>
        public double Worth(Advance advance) =>
            Use(advance) + (advance.Token() is null ? 0 : 0.5) + (LastTurns ? 3 : 0) + (Opens(advance) > 0 ? 1.5 : 0);

        // how much it changes what can be done, from 1 to 4
        private double Use(Advance advance) => advance switch
        {
            Advance.Tactics => Undefended > 0 || _enemies.Any(e => _cities.Any(c => c.Apart(e) <= 3)) ? 4 : 2.5,
            Advance.Sanitation => SettlersWanted > 0 ? 3 : 1.5,
            Advance.Storage or Advance.PublicEducation => 3,
            Advance.Writing => 2.8,
            Advance.Fishing => _cities.Any(OnCoast) ? 2.5 : 0.8,
            Advance.Math or Advance.TradeRoutes or Advance.FreeEconomy => 2.5,
            Advance.Engineering or Advance.Roads or Advance.FreeEducation or Advance.Draft
                or Advance.SteelWeapons or Advance.Taxes or Advance.Arts or Advance.Myths or Advance.Voting
                or Advance.Metallurgy or Advance.AbsolutePower => 2,
            Advance.Irrigation or Advance.Philosophy or Advance.Rituals or Advance.Priesthood
                or Advance.StateReligion or Advance.Bartering or Advance.Sports or Advance.Theatre
                or Advance.Currency or Advance.Astronomy or Advance.Medicine or Advance.Nationalism
                or Advance.Totalitarianism or Advance.ForcedLabor or Advance.Dogma => 1.5,
            _ => 1,
        };
    }
}
