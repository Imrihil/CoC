namespace CoC.Game;

// what may stand on a field, and putting it there: units, cities, wonders, moods
public sealed partial class GameState
{
    public bool CanBuild(HexCoord coord) => Phase == GamePhase.Play && this[coord] is { IsLand: true, IsHidden: false };

    /// <summary>Why one more unit cannot be put on the field, or <see cref="UnitRefusal.None"/> when it can.</summary>
    public UnitRefusal CheckAddUnit(HexCoord coord, PlayerColor color, UnitType type)
    {
        var hex = this[coord];

        if (Phase != GamePhase.Play)
        {
            return UnitRefusal.NotPlaying;
        }

        if (hex.IsHidden)
        {
            return UnitRefusal.FieldHidden;
        }

        if (!Plays(color))
        {
            return UnitRefusal.NotInGame;
        }

        if (!hex.IsField)
        {
            return UnitRefusal.NoField;
        }

        if (color == PlayerColor.Barbarians && type is UnitType.Settler or UnitType.Leader)
        {
            return UnitRefusal.NotForBarbarians;
        }

        if (type == UnitType.Ship && hex.IsLand)
        {
            return UnitRefusal.ShipOnLand;
        }

        // a field is one color's, save for the pirates and their ally
        if (hex.Units.Keys.Any(unit => unit.Color != color && !ShareSea(unit, (color, type))))
        {
            return UnitRefusal.OtherPlayer;
        }

        if (type == UnitType.Leader && FindLeader(color) is not null)
        {
            return UnitRefusal.LeaderAlreadyOnMap;
        }

        if (type == UnitType.Leader && AllLeadersLost(color))
        {
            return UnitRefusal.NoLeaderLeft;
        }

        if (!HasPieceLeft(color, type))
        {
            return UnitRefusal.NoPieceLeft;
        }

        // with pieces without number too, a field takes no more than these
        if (type == UnitType.Settler && hex.Units.GetValueOrDefault((color, type)) >= SettlerLimit)
        {
            return UnitRefusal.SettlersFull;
        }

        if (type == UnitType.Ship)
        {
            return UnitRefusal.None;
        }

        // At sea the army limit does not apply, only the room on the ships (settlers take room too).
        if (!hex.IsLand)
        {
            var room = RoomOnShips(hex.Coord, color);
            return hex.LandUnitCount < room ? UnitRefusal.None : UnitRefusal.NoRoomOnShips;
        }

        // a leader put back on the map is the one chosen and waiting
        var xerxes = type == UnitType.Leader && LeadersDrawn(color) is [.., var drawn]
                     && StateOf(color, drawn) == LeaderState.Chosen
                     && LeadersOf(color) is { Count: > 0 } leaders && leaders[drawn].Leader == Leader.Xerxes;
        var limit = xerxes ? XerxesArmyLimit : ArmyLimitOn(hex);
        return !type.IsMilitary() || hex.ArmySize < limit ? UnitRefusal.None : UnitRefusal.ArmyFull;
    }

    /// <summary>False also for a ship that is needed by the units it carries.</summary>
    public bool CanRemoveUnit(HexCoord coord, PlayerColor color, UnitType type)
    {
        var hex = this[coord];
        if (Phase != GamePhase.Play || !hex.Units.TryGetValue((color, type), out var count))
        {
            return false;
        }

        if (type != UnitType.Ship)
        {
            return true;
        }

        var carried = hex.Units.Where(u => u.Key.Color == color && u.Key.Type != UnitType.Ship).Sum(u => u.Value);
        return carried <= ShipRoom(color) * (count - 1);
    }

    public HexCoord? FindLeader(PlayerColor color) =>
        _hexes.FirstOrDefault(h => h.Units.ContainsKey((color, UnitType.Leader)))?.Coord;

    public bool CanPlaceWonder(HexCoord coord, Wonder wonder) =>
        CanBuild(coord) && (FindWonder(wonder) is not { } taken || taken == coord);

    public HexCoord? FindWonder(Wonder wonder) =>
        _hexes.FirstOrDefault(h => h.Wonders.Any(placed => placed.Type == wonder))?.Coord;

    /// <summary>
    /// Why the element cannot be toggled. Everything else in a city stands around its settlement, so the
    /// settlement comes first, and takes the rest with it when it goes. Taking a piece off is always possible.
    /// </summary>
    public CityRefusal CheckToggleCityElement(HexCoord coord, CityElement element, PlayerColor color)
    {
        if (!CanBuild(coord))
        {
            return CityRefusal.NotHere;
        }

        var hex = this[coord];
        var present = hex.CityElements.TryGetValue(element, out var current);

        if (present && current == color)
        {
            return element == CityElement.Settlement && Phase == GamePhase.Play && IsOnlyCity(coord)
                ? CityRefusal.LastCity
                : CityRefusal.None;
        }

        if (!Plays(color))
        {
            return CityRefusal.NotInGame;
        }

        if (element == CityElement.Settlement)
        {
            // a settlement can always be built, only barbarians cannot take over a city that was built up
            if (color == PlayerColor.Barbarians && hex.SlotsTaken > 0)
            {
                return CityRefusal.SettlementInUse;
            }
        }
        else
        {
            if (color == PlayerColor.Barbarians)
            {
                return CityRefusal.NotForBarbarians;
            }

            if (!hex.HasSettlement)
            {
                return CityRefusal.NeedsSettlement;
            }

            // Repainting a building is not building one: that is how cultural influence is recorded, which takes no
            // advance and does not make the city bigger.
            if (!present)
            {
                // an IBO builds what its scale holds, whatever it has researched
                if (element.Requirement() is { } needed && !IsIbo(color) && !Uses(color, needed))
                {
                    return CityRefusal.NeedsAdvance;
                }

                if (element == CityElement.Port && SeasNextTo(coord).Count == 0)
                {
                    return CityRefusal.NoSea;
                }

                if (CheckCityGrowth(hex) is var refusal && refusal != CityRefusal.None)
                {
                    return refusal;
                }
            }
        }

        return HasPieceLeft(color, element) ? CityRefusal.None : CityRefusal.NoPieceLeft;
    }

    /// <summary>The sea fields next to the field that are in sight.</summary>
    public IReadOnlyList<HexCoord> SeasNextTo(HexCoord coord) =>
        [.. coord.Neighbours().Where(n => Contains(n) && this[n] is { Terrain: Terrain.Water, IsHidden: false })];

    private static HexSide SideTowards(HexCoord from, HexCoord to) =>
        Enum.GetValues<HexSide>().First(side => from.Neighbour(side) == to);

    /// <summary>
    /// The sea the port of the city leads to; none without a port. A port saved before it had a side takes the
    /// first sea there is, and one that has none by it, from before that was asked for, leads nowhere.
    /// </summary>
    public HexCoord? PortSea(HexCoord city)
    {
        var hex = this[city];
        if (!hex.CityElements.ContainsKey(CityElement.Port))
        {
            return null;
        }

        var seas = SeasNextTo(city);
        if (hex.PortSide is { } side && seas.Contains(city.Neighbour(side)))
        {
            return city.Neighbour(side);
        }

        return seas.Count > 0 ? seas[0] : null;
    }

    /// <summary>Turns the port of the city to another of the seas next to it: a correction, not a move of the game.</summary>
    public bool SetPortSea(HexCoord city, HexCoord sea)
    {
        if (PortSea(city) is not { } now || now == sea || !SeasNextTo(city).Contains(sea))
        {
            return false;
        }

        var hex = this[city];
        hex.PortSide = SideTowards(city, sea);
        return Touch(hex);
    }

    public int SettlementCount(PlayerColor color) =>
        _hexes.Count(h => h.CityOwner == color);

    /// <summary>The biggest a city of this color may grow: one per settlement, and no more than there are places.</summary>
    public int CitySizeLimit(PlayerColor color) => Math.Min(1 + CitySlots, SettlementCount(color));

    /// <summary>
    /// Why the city cannot take one more building or a wonder. It may not grow past the number of settlements
    /// its owner has on the map; a city that lost that support later keeps what it has.
    /// </summary>
    private CityRefusal CheckCityGrowth(Hex hex)
    {
        if (hex.CityOwner is not { } owner)
        {
            return CityRefusal.NeedsSettlement;
        }

        if (owner == PlayerColor.Barbarians)
        {
            return CityRefusal.BarbarianCity;
        }

        if (hex.SlotsTaken >= CitySlots)
        {
            return CityRefusal.CityFull;
        }

        return hex.CitySize < SettlementCount(owner) ? CityRefusal.None : CityRefusal.CityTooBig;
    }

    public CityRefusal CheckToggleWonder(HexCoord coord, Wonder wonder, PlayerColor color)
    {
        if (!CanBuild(coord))
        {
            return CityRefusal.NotHere;
        }

        var hex = this[coord];
        if (hex.Wonders.Any(there => there.Type == wonder && there.Color == color))
        {
            return CityRefusal.None;
        }

        if (!Plays(color))
        {
            return CityRefusal.NotInGame;
        }

        if (color == PlayerColor.Barbarians)
        {
            return CityRefusal.NotForBarbarians;
        }

        if (!CanPlaceWonder(coord, wonder))
        {
            return CityRefusal.WonderTaken;
        }

        if (!hex.HasSettlement)
        {
            return CityRefusal.NeedsSettlement;
        }

        // Repainting the wonder is not raising it: the city has been taken over, which asks for nothing.
        if (hex.Wonders.Any(there => there.Type == wonder))
        {
            return CityRefusal.None;
        }

        if (CheckRaiseWonder(coord, color) is var refusal && refusal != CityRefusal.None)
        {
            return refusal;
        }

        return HasAdvance(color, wonder.Requirement()) ? CityRefusal.None : CityRefusal.NeedsAdvance;
    }

    /// <summary>
    /// Why the player can raise no wonder in this city, whichever it is: what every wonder asks for besides the
    /// advance of its own.
    /// </summary>
    public CityRefusal CheckRaiseWonder(HexCoord coord, PlayerColor color)
    {
        if (!CanBuild(coord))
        {
            return CityRefusal.NotHere;
        }

        if (!Plays(color))
        {
            return CityRefusal.NotInGame;
        }

        if (color == PlayerColor.Barbarians)
        {
            return CityRefusal.NotForBarbarians;
        }

        var hex = this[coord];
        if (hex.CityOwner is not { } owner)
        {
            return CityRefusal.NeedsSettlement;
        }

        if (owner == PlayerColor.Barbarians)
        {
            return CityRefusal.BarbarianCity;
        }

        if (!HasAdvance(color, Advances.WonderBuilding))
        {
            return CityRefusal.NeedsAdvance;
        }

        if (hex.Mood != Mood.Happy)
        {
            return CityRefusal.NotHappy;
        }

        return CheckCityGrowth(hex);
    }

    /// <summary>
    /// The advance without which the player cannot build the element on the field, whatever else keeps it off too;
    /// null when no advance is in the way.
    /// </summary>
    public Advance? MissingAdvance(HexCoord coord, CityElement element, PlayerColor color) =>
        BuildingRefusals(coord, element, color).Contains(CityRefusal.NeedsAdvance) ? element.Requirement() : null;

    /// <summary>
    /// Everything that keeps the player from building the element on the field. A missing advance, the city's size
    /// and an empty box can stand in the way together; any other refusal is told alone.
    /// </summary>
    public IReadOnlyList<CityRefusal> BuildingRefusals(HexCoord coord, CityElement element, PlayerColor color)
    {
        var first = CheckToggleCityElement(coord, element, color);
        if (first is not (CityRefusal.NeedsAdvance or CityRefusal.NoSea
            or CityRefusal.CityFull or CityRefusal.CityTooBig))
        {
            return first == CityRefusal.None ? [] : [first];
        }

        var growth = CheckCityGrowth(this[coord]);
        if (growth == CityRefusal.BarbarianCity)
        {
            return [growth];
        }

        List<CityRefusal> all = [];
        if (element.Requirement() is { } needed && !Uses(color, needed))
        {
            all.Add(CityRefusal.NeedsAdvance);
        }

        if (element == CityElement.Port && SeasNextTo(coord).Count == 0)
        {
            all.Add(CityRefusal.NoSea);
        }

        if (growth != CityRefusal.None)
        {
            all.Add(growth);
        }

        if (!HasPieceLeft(color, element))
        {
            all.Add(CityRefusal.NoPieceLeft);
        }

        return all;
    }

    /// <summary>
    /// Everything that keeps the player from raising the wonder here, or without one, any wonder at all. Missing
    /// advances, the mood and the city's size can stand in the way together; any other refusal is told alone.
    /// </summary>
    public IReadOnlyList<CityRefusal> WonderRefusals(HexCoord coord, Wonder? wonder, PlayerColor color)
    {
        var first = wonder is { } chosen
            ? CheckToggleWonder(coord, chosen, color)
            : CheckRaiseWonder(coord, color);
        if (first is not (CityRefusal.NeedsAdvance or CityRefusal.NotHappy
            or CityRefusal.CityFull or CityRefusal.CityTooBig))
        {
            return first == CityRefusal.None ? [] : [first];
        }

        var hex = this[coord];
        List<CityRefusal> all = [];
        if (!HasAdvance(color, Advances.WonderBuilding)
            || (wonder is { } own && !HasAdvance(color, own.Requirement())))
        {
            all.Add(CityRefusal.NeedsAdvance);
        }

        if (hex.Mood != Mood.Happy)
        {
            all.Add(CityRefusal.NotHappy);
        }

        // one that stands here already needs no more room
        if (!hex.Wonders.Any(there => there.Type == wonder)
            && CheckCityGrowth(hex) is var growth && growth != CityRefusal.None)
        {
            all.Add(growth);
        }

        return all;
    }

    /// <summary>
    /// The same for a wonder: its own advance is named before the one every wonder asks for. Without a wonder, the
    /// latter.
    /// </summary>
    public Advance? MissingAdvance(HexCoord coord, Wonder? wonder, PlayerColor color) =>
        !WonderRefusals(coord, wonder, color).Contains(CityRefusal.NeedsAdvance) ? null
        : wonder is { } chosen && !HasAdvance(color, chosen.Requirement()) ? chosen.Requirement()
        : Advances.WonderBuilding;

    /// <summary>Only a city has a mood.</summary>
    public bool CanSetMood(HexCoord coord, Mood mood) =>
        CanBuild(coord) && (mood == Mood.None || this[coord].HasSettlement);

    /// <summary>Adds the element, repaints it when it has another color, or removes it when it has this color.</summary>
    public bool ToggleCityElement(HexCoord coord, CityElement element, PlayerColor color)
    {
        if (CheckToggleCityElement(coord, element, color) != CityRefusal.None)
        {
            return false;
        }

        var hex = this[coord];
        if (hex.CityElements.TryGetValue(element, out var current) && current == color)
        {
            if (element == CityElement.Settlement)
            {
                // nothing of a city stands without its settlement
                hex.Raze();
            }
            else
            {
                hex.MutableCityElements.Remove(element);
            }
        }
        else
        {
            // a new port looks at the first sea there is; one taken over stays where it is
            if (element == CityElement.Port && !hex.CityElements.ContainsKey(element))
            {
                hex.PortSide = SideTowards(coord, SeasNextTo(coord)[0]);
            }

            hex.MutableCityElements[element] = color;
        }

        if (element == CityElement.Settlement)
        {
            // a new city gets a name among its owner's; one painted over keeps its own, as a conquered one does
            NameTakenVillage(hex);
        }

        return Touch(hex);
    }

    // a village of the barbarians never had a name to keep: whoever takes it names it
    private void NameTakenVillage(Hex hex)
    {
        if (hex.CityFounder == PlayerColor.Barbarians && hex.CityOwner != PlayerColor.Barbarians)
        {
            hex.CityNumber = 0;
        }

        NumberCities();
    }

    /// <summary>Puts the wonder in the city, repaints it when it has another color, or removes it when it has this one.</summary>
    public bool ToggleWonder(HexCoord coord, Wonder wonder, PlayerColor color)
    {
        if (CheckToggleWonder(coord, wonder, color) != CityRefusal.None)
        {
            return false;
        }

        var hex = this[coord];
        // the same wonder in another color has been taken over, and remembers who built it
        var at = hex.MutableWonders.FindIndex(there => there.Type == wonder);
        if (at >= 0 && hex.MutableWonders[at].Color == color)
        {
            hex.MutableWonders.RemoveAt(at);
        }
        else
        {
            if (at < 0)
            {
                hex.MutableWonders.Add(new PlacedWonder(wonder, color));
            }
            else
            {
                var old = hex.MutableWonders[at];
                hex.MutableWonders[at] = old with { Color = color, Builder = old.Builder ?? old.Color };
            }
        }

        return Touch(hex);
    }

    /// <summary>
    /// By hand. The figure of a leader stands for the one chosen and waiting; with nobody chosen one is drawn by lot
    /// where leaders are random, and otherwise left to be picked on the leader card.
    /// </summary>
    public bool AddUnit(HexCoord coord, PlayerColor color, UnitType type, Random? draw = null)
    {
        if (CheckAddUnit(coord, color, type) != UnitRefusal.None)
        {
            return false;
        }

        var hex = this[coord];
        hex.MutableUnits[(color, type)] = hex.Units.GetValueOrDefault((color, type)) + 1;
        if (type == UnitType.Leader && Variants.RandomLeaders && CurrentLeader(color) is null
            && DrawLeader(color, draw ?? Random.Shared) is not null)
        {
            // a draw is not to be taken back
            ForgetUndo();
        }

        return Touch(hex);
    }

    public bool RemoveUnit(HexCoord coord, PlayerColor color, UnitType type)
    {
        if (!CanRemoveUnit(coord, color, type))
        {
            return false;
        }

        var hex = this[coord];
        var count = hex.Units[(color, type)];
        if (count > 1)
        {
            hex.MutableUnits[(color, type)] = count - 1;
        }
        else
        {
            hex.MutableUnits.Remove((color, type));
        }

        return Touch(hex);
    }

    public bool SetMood(HexCoord coord, Mood mood)
    {
        if (!CanSetMood(coord, mood))
        {
            return false;
        }

        var hex = this[coord];
        hex.Mood = mood;
        return Touch(hex);
    }

    /// <summary>
    /// The marker never goes on wasteland; taking it off is always possible. There are as many markers as needed:
    /// when the box runs out, anything stands in for them.
    /// </summary>
    public bool CanSetBarren(HexCoord coord, bool barren) =>
        CanBuild(coord) && (!barren || this[coord].Terrain != Terrain.Wasteland);

    public bool SetBarren(HexCoord coord, bool barren)
    {
        if (!CanSetBarren(coord, barren))
        {
            return false;
        }

        var hex = this[coord];
        hex.IsBarren = barren;
        return Touch(hex);
    }

    public bool ClearHex(HexCoord coord)
    {
        var hex = this[coord];
        if (Phase != GamePhase.Play || hex.IsEmpty || IsOnlyCity(coord))
        {
            return false;
        }

        hex.Raze();
        hex.MutableUnits.Clear();
        hex.IsBarren = false;
        return Touch(hex);
    }

    /// <summary>
    /// How the city on the field is called: by a name of the civilization of the player who founded it, or M1, M2 and
    /// so on among that player's without one. A city keeps its name when it changes hands. In the language being read;
    /// what is written down takes <see cref="StoredCityName"/>.
    /// </summary>
    public string CityName(HexCoord coord) => Civilizations.Shown(StoredCityName(coord));

    // as saved games and the history keep it: Polish, or M and the number, and shown in the language being read later
    private string StoredCityName(HexCoord coord) =>
        NameOf(this[coord].CityFounder ?? this[coord].CityOwner ?? PlayerColor.Barbarians, this[coord].CityNumber);

    // the first city of a civilization is its capital and the next ones are drawn from the rest of its cities; with no
    // civilization, or past the last name, a city goes by its number
    private string NameOf(PlayerColor founder, int number)
    {
        if (CivilizationOf(founder) is not { } civilization || number < 1 || number > civilization.CityNames().Count)
        {
            return $"M{number}";
        }

        var names = civilization.CityNames();
        if (number == 1)
        {
            return names[0];
        }

        // the names added later are drawn on their own and come last, so that a game under way keeps those it had
        var drawn = names.Skip(1).ToArray();
        var before = drawn.Length - civilization.LaterCityNames();
        var lot = new Random(unchecked(Turn.CityLot + (int)founder));
        lot.Shuffle(drawn.AsSpan(0, before));
        lot.Shuffle(drawn.AsSpan(before));
        return drawn[number - 2];
    }

    // the lowest number no city going by the player's names has: only a city destroyed gives its name back, the
    // capital's too, one taken over keeps it
    private int NextCityNumber(PlayerColor founder)
    {
        var taken = _hexes.Where(h => h.HasSettlement && (h.CityFounder ?? h.CityOwner) == founder)
            .Select(h => h.CityNumber)
            .ToHashSet();
        var number = 1;
        while (taken.Contains(number))
        {
            number++;
        }

        return number;
    }

    /// <summary>
    /// Whether the field holds the only city its owner has. Nobody undoes themselves: another may take it, and
    /// nothing else removes it.
    /// </summary>
    public bool IsOnlyCity(HexCoord coord) =>
        this[coord].CityOwner is { } owner && owner != PlayerColor.Barbarians && CityHexes(owner).Count() == 1;

    /// <summary>The fields of the player's cities: those under the player's own names first, in their order.</summary>
    public IReadOnlyList<HexCoord> Cities(PlayerColor owner) =>
        [.. CityHexes(owner).OrderBy(h => h.CityFounder != owner).ThenBy(h => h.CityNumber).Select(h => h.Coord)];

    // every new city gets a name of its own among its owner's, and keeps it
    private void NumberCities()
    {
        foreach (var hex in _hexes.Where(h => h.HasSettlement && h.CityNumber == 0))
        {
            hex.CityFounder = hex.CityOwner;
            hex.CityNumber = NextCityNumber(hex.CityOwner!.Value);
            hex.Version++;
        }
    }

    private IEnumerable<Hex> CityHexes(PlayerColor owner) =>
        _hexes.Where(h => h.CityOwner == owner);
}
