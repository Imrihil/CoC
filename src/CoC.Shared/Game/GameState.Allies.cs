namespace CoC.Game;

/// <summary>
/// The alliance with the pirates: their ships are nobody's enemy to the ally, and where they share a field they serve
/// as the ally's own.
/// </summary>
public sealed partial class GameState
{
    private bool AlliedWithPirates(PlayerColor player) =>
        // an IBO has the pirates for its own in its own turn only
        player != PlayerColor.Barbarians
        && (Has(player, CivPower.PirateAllies) || (Turn.Current == player && IboHas(player, CivPower.PirateAllies)));

    private static int PirateShips(Hex hex) =>
        hex.Units.GetValueOrDefault((PlayerColor.Barbarians, UnitType.Ship));

    // whether units of two colors may lie on a field together: the pirates' ships and those of their ally
    private bool ShareSea((PlayerColor Color, UnitType Type) there, (PlayerColor Color, UnitType Type) coming) =>
        (there == (PlayerColor.Barbarians, UnitType.Ship) && AlliedWithPirates(coming.Color))
        || (coming == (PlayerColor.Barbarians, UnitType.Ship) && AlliedWithPirates(there.Color));

    // the pirates that serve the player on the field: those sharing it with a unit of theirs
    private int Followers(Hex hex, PlayerColor player) =>
        AlliedWithPirates(player) && hex.Units.Keys.Any(unit => unit.Color == player) ? PirateShips(hex) : 0;

    // pirates an ally's units share a field with are no pirates to the rules that speak of pirates
    private bool Tamed(Hex hex) => hex.Units.Keys.Any(unit => AlliedWithPirates(unit.Color));

    // the ships the player can count on there
    private int Hulls(Hex hex, PlayerColor player) =>
        hex.Units.GetValueOrDefault((player, UnitType.Ship)) + (AlliedWithPirates(player) ? PirateShips(hex) : 0);

    /// <summary>How many land units the ships of the field can carry for the color, those of its allies among them.</summary>
    public int RoomOnShips(HexCoord field, PlayerColor color) => ShipRoom(color) * Hulls(this[field], color);

    // the pirates that fight for a side: those sharing a field of its own at sea, unless the battle is against them
    private int PiratesOn(Battle battle, PlayerColor side) =>
        battle.Naval && battle.Defender.Color != PlayerColor.Barbarians ? Followers(this[battle.Field], side) : 0;

    // takes a fallen unit off the field; of an ally's ships the pirates go first, and nothing of it is remembered
    private void Sunken(Battle battle, BattleSide side, UnitType type)
    {
        if (type == UnitType.Ship && PiratesOn(battle, side.Color) > 0)
        {
            TakeUnits(this[battle.Field], PlayerColor.Barbarians, type, 1);
            side.Pirates++;
            return;
        }

        TakeUnits(this[battle.Field], side.Color, type, 1);
        if (side.Color == Turn.Current)
        {
            Forget(battle.Field, type, 1);
        }
    }

    // ----- moving them along, and turning on them -----

    /// <summary>
    /// How many pirate ships of the field can go with a group of the current player: they move as the player's own,
    /// while a unit of the player's goes with them.
    /// </summary>
    public int MovablePirates(HexCoord from) =>
        Math.Max(0, Followers(this[from], Turn.Current) - CountAt(Turn.Corsairs, from, UnitType.Ship));

    // those sailing along change fields with the group, and are on record as having moved even when the group ends up
    // where it set out from
    private void Tow(HexCoord from, HexCoord to, int pirates)
    {
        if (pirates <= 0)
        {
            return;
        }

        if (from != to)
        {
            MoveUnits(this[from], this[to], PlayerColor.Barbarians, UnitType.Ship, pirates);
        }

        Turn.Corsairs.Add(new UnitsAt(to, UnitType.Ship, pirates));
    }

    // ships that have come to pirates may stay with them or turn on them
    private void OfferBoarding(HexCoord sea, HexCoord? from, int came)
    {
        var player = Turn.Current;
        if (!AlliedWithPirates(player) || this[sea].IsLand || PirateShips(this[sea]) <= came)
        {
            return;
        }

        Turn.Chores.Add(new Chore
        {
            Player = player, Kind = ChoreKind.Boarding, Source = new(LogCode.OfPirateAlliance), Target = sea,
            Fields = from is { } back ? [back] : [],
        });
    }

    private void BoardingOptions(Chore chore, Action<string, Action> choose)
    {
        choose(Tr("Dziel pole z Piratami", "Share the space with the Pirates"), () => Turn.Chores.Remove(chore));
        choose(Tr("Zaatakuj Piratów", "Attack the Pirates"), () =>
        {
            Turn.Chores.Remove(chore);
            Engage(chore.Target!.Value, chore.Fields.Count > 0 ? chore.Fields[0] : null, chore.Player);
        });
    }

    /// <summary>
    /// Whether the ships of the current player can turn on the pirates they share the field with, as a move;
    /// <see cref="TurnRefusal.WrongField"/> where there is nobody to turn on.
    /// </summary>
    public TurnRefusal CheckBoard(HexCoord sea)
    {
        var player = Turn.Current;
        if (!AlliedWithPirates(player) || !Contains(sea) || this[sea].IsLand || PirateShips(this[sea]) == 0
            || !this[sea].Units.ContainsKey((player, UnitType.Ship)))
        {
            return TurnRefusal.WrongField;
        }

        return CheckGroup(sea, new Dictionary<UnitType, int> { [UnitType.Ship] = 1 }, city: false, sailing: false);
    }

    /// <summary>The ships stay where they are and attack; it is one of the groups of a move action.</summary>
    public bool BoardPirates(HexCoord sea)
    {
        if (CheckBoard(sea) != TurnRefusal.None)
        {
            return false;
        }

        var player = Turn.Current;
        Keep(() =>
        {
            var stock = StockOf(player);
            OpenGroup(player, new(LogCode.AttackOnPirates));
            Turn.Moved.Add(new UnitsAt(sea, UnitType.Ship, Movable(sea, UnitType.Ship)));
            Note(player, LogText.Nothing, stock);
            if (++Turn.Moves == GroupsPerMove)
            {
                EndMoving();
            }

            Engage(sea, sea);
        });
        return true;
    }
}
