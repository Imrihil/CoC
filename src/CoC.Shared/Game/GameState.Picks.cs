namespace CoC.Game;

/// <summary>Units of one color and kind on a field, pointed at on the map.</summary>
public sealed record UnitPick(HexCoord Field, PlayerColor Color, UnitType Type);

// the units that are given up by pointing at them on the map, as their buttons in the panels do
public sealed partial class GameState
{
    /// <summary>
    /// The units a click on the map gives up now: the fallen of a battle or of a card played in it, the cargo there is
    /// no room for after one, or what an event takes.
    /// </summary>
    public IReadOnlyList<UnitPick> UnitPicks()
    {
        var picks = new List<UnitPick>();
        if (Phase != GamePhase.Play)
        {
            return picks;
        }

        if (Turn.Battle is { } battle)
        {
            foreach (var attacker in new[] { true, false })
            {
                var color = battle.Side(attacker).Color;
                foreach (var type in Enum.GetValues<UnitType>().Where(t => CanLose(attacker, t)))
                {
                    picks.Add(new UnitPick(battle.Field, color, type));
                    // the pirates fighting for the side are ships of its own too
                    if (type == UnitType.Ship && PiratesOn(battle, color) > 0)
                    {
                        picks.Add(new UnitPick(battle.Field, PlayerColor.Barbarians, type));
                    }
                }
            }
        }
        else if (Aftermath is { Kind: AftermathKind.Cargo, Field: { } field } open)
        {
            picks.AddRange(Enum.GetValues<UnitType>().Where(CanDrop)
                .Select(type => new UnitPick(field, open.Player, type)));
        }
        else if (Raid is null && !IsFighting && Chore is { } chore)
        {
            picks.AddRange(Options(chore).Where(answer => answer.Unit is not null)
                .Select(answer => new UnitPick(answer.Fields[0], answer.Unit!.Value.Color, answer.Unit.Value.Type)));
        }

        return picks;
    }

    /// <summary>Gives up the unit pointed at; false where pointing at it asks for nothing.</summary>
    public bool PickUnit(UnitPick unit, Random? random = null)
    {
        if (!UnitPicks().Contains(unit))
        {
            return false;
        }

        if (Turn.Battle is { } battle)
        {
            var attacker = new[] { true, false }.First(a =>
                CanLose(a, unit.Type)
                && (battle.Side(a).Color == unit.Color
                    || (unit.Color == PlayerColor.Barbarians && PiratesOn(battle, battle.Side(a).Color) > 0)));
            return Lose(attacker, unit.Type, random);
        }

        if (Aftermath is { Kind: AftermathKind.Cargo })
        {
            return DropCargo(unit.Type);
        }

        return DoChore(Options(Chore!).FindIndex(answer =>
            answer.Unit == (unit.Color, unit.Type) && answer.Fields[0] == unit.Field));
    }
}
