namespace CoC.Game;

// putting a move together: who goes, where from and where to
public sealed partial class ActionFlow
{
    // which of the units on the field a group is taken from are in it, so that the board can show them one by one
    private readonly HashSet<PieceHit> _going = [];

    /// <summary>The units pointed out to be moved, standing on <see cref="Field"/>.</summary>
    public IReadOnlyList<PieceHit> Going =>
        Action == TurnAction.Move ? [.. _going.OrderBy(u => u.Type).ThenBy(u => u.Index)] : [];

    /// <summary>What the player could move off the field: everything that can move, military only with tactics.</summary>
    public Dictionary<UnitType, int> MovableAt(HexCoord from) =>
        Enum.GetValues<UnitType>()
            .Where(type => !type.IsMilitary() || Game.Uses(Game.CurrentPlayer, Advance.Tactics))
            .Select(type => (Type: type, Count: Game.Pickable(from, type)))
            .Where(u => u.Count > 0)
            .ToDictionary(u => u.Type, u => u.Count);

    /// <summary>Whether a drag started on the field could move something.</summary>
    public bool CanDragFrom(HexCoord from) =>
        Game.Stage == GameStage.Turns && (Action == TurnAction.Move || Untouched) && Game.GroupsLeft > 0
        && CanSetOut(from) && ((!Game.IsBotTurn && Game.MovesHere) || Browsing);

    // whether anything on the field can be moved: a unit, or a city of nomads
    private bool CanSetOut(HexCoord from) => MovableAt(from).Count > 0 || Game.CanMoveCity(from);

    /// <summary>Whether the city of nomads goes along with the group.</summary>
    public bool WithCity { get; private set; }

    public void ToggleCity() => WithCity = !WithCity && Field is { } from && Game.CanMoveCity(from);

    // a city goes where it was said to, and by a drag only when there is nobody else to take
    private bool Carries(HexCoord from) =>
        Field == from ? WithCity : MovableAt(from).Count == 0 && Game.CanMoveCity(from);

    // how many pirate ships are wanted in the group; all there are until said otherwise
    private int _pirates = int.MaxValue;

    /// <summary>The pirate ships that sail with a group picked on the field.</summary>
    public int PiratesGoing(HexCoord from) => Math.Min(_pirates, Game.MovablePirates(from));

    public void CountPirates(int by)
    {
        if (Field is { } from)
        {
            _pirates = Math.Clamp(PiratesGoing(from) + by, 0, Game.MovablePirates(from));
        }
    }

    public bool BoardPirates(HexCoord sea) => Done(Game.BoardPirates(sea));

    // the pirates go with a group that sails: none ashore, by road, into a refit or with nobody of the player's
    private int PiratesFor(HexCoord from, HexCoord to, Dictionary<UnitType, int> group) =>
        group.Values.All(count => count == 0) || Into is not null || Roads || !Game.Contains(to) || Game[to].IsLand
        || Game[from].IsLand || (Game[to].IsHidden && group.GetValueOrDefault(UnitType.Ship) == 0)
            ? 0
            : Field == from ? PiratesGoing(from) : Game.MovablePirates(from);

    // the ships go over water with what they carry; ashore only the units go
    private Dictionary<UnitType, int> GroupFor(HexCoord from, HexCoord to)
    {
        var chosen = Field == from && Units.Count > 0;
        var group = chosen ? new Dictionary<UnitType, int>(Units) : MovableAt(from);
        // only settlers and infantry turn into ships
        if (Into == UnitType.Ship)
        {
            return group.Where(u => u.Key is UnitType.Settler or UnitType.Infantry).ToDictionary();
        }

        if (Into is not null)
        {
            return group;
        }

        if (Game.IsAttack(to))
        {
            // a drag takes the army into a battle and leaves the settlers, who could only be lost there
            if (!chosen && Game[to].IsLand && group.Keys.Any(type => type.IsMilitary()))
            {
                group.Remove(UnitType.Settler);
            }

            // who cannot attack stays behind, unless that left nobody to do it: then the move says why
            var able = group
                .Select(u => (u.Key, Value: Math.Min(u.Value, Game.ReadyToAttack(from, to, u.Key))))
                .Where(u => u.Value > 0)
                .ToDictionary(u => u.Key, u => u.Value);
            if (able.Keys.Any(type => Game[to].IsLand ? type.IsMilitary() : type == UnitType.Ship))
            {
                group = able;
            }
        }

        if ((Game[to].IsLand || Game[to].IsHidden)
            && Game.CheckMove(from, to, group, Roads, city: Carries(from), pirates: PiratesFor(from, to, group))
            != TurnRefusal.None)
        {
            group.Remove(UnitType.Ship);
            // who boarded in this action cannot land again in it, and stays aboard
            var landing = group
                .Select(u => (u.Key, Value: Math.Min(u.Value, Game.Movable(from, u.Key))))
                .Where(u => u.Value > 0)
                .ToDictionary(u => u.Key, u => u.Value);
            if (landing.Count > 0)
            {
                group = landing;
            }
        }

        return group;
    }

    /// <summary>Where the units picked up can go, all of them or without their ships.</summary>
    private IEnumerable<HexCoord> Reachable(HexCoord from)
    {
        using var routes = Game.KeepRoutes();
        return [.. Game.Hexes.Where(h => h.IsField && CanMove(from, h.Coord)).Select(h => h.Coord)];
    }

    private bool CanMove(HexCoord from, HexCoord to) => CheckGroup(from, to) == TurnRefusal.None;

    // the fields with what going there as the group stands now is worth to the bot watched
    private IEnumerable<FieldMark> Weighed(HexCoord from, IReadOnlyList<FieldMark> targets)
    {
        using var routes = Game.KeepRoutes();
        var marches = targets.Select(target =>
        {
            var group = GroupFor(from, target.Field);
            return new MarchMove(
                from, target.Field, group.Where(u => u.Value > 0).ToDictionary(), Roads, Into, Carries(from),
                PiratesFor(from, target.Field, group));
        }).ToList();
        return Game.BotPlay.Worths(marches) is { } worths
            ? targets.Select((target, i) => target with { Worth = worths[i] })
            : targets;
    }

    // what stands in the way of the group as it would go now
    private TurnRefusal CheckGroup(HexCoord from, HexCoord to)
    {
        var group = GroupFor(from, to);
        return Game.CheckMove(from, to, group, Roads, Into, Carries(from), PiratesFor(from, to, group));
    }

    /// <summary>Whether the next group goes by road, which is paid for.</summary>
    public bool Roads { get; private set; }

    public void ToggleRoads() => Roads = !Roads && Game.CanUseRoads;

    /// <summary>What the next group is refitted into, with shipcraft; none for an ordinary move.</summary>
    public UnitType? Into { get; private set; }

    public void Refit(UnitType? into) => Into = into;

    // every unit that can move is in the group to begin with
    private void SelectGroup(HexCoord from)
    {
        Field = from;
        Units.Clear();
        _going.Clear();
        _pirates = int.MaxValue;
        foreach (var (type, count) in MovableAt(from))
        {
            Units[type] = count;
            Match(type, count, from);
        }

        WithCity = Units.Count == 0 && Game.CanMoveCity(from);
    }

    // the board shows the group as counted: the first units not in it join, the last ones in it drop out
    private void Match(UnitType type, int count, HexCoord from)
    {
        var player = Game.CurrentPlayer;
        var there = Game[from].Units.GetValueOrDefault((player, type));
        for (var i = 0; i < there && Picked(type) < count; i++)
        {
            _going.Add(new PieceHit(player, type, i));
        }

        while (Picked(type) > count)
        {
            DropLast(type);
        }
    }

    private int Picked(UnitType type) => _going.Count(u => u.Type == type);

    private void DropLast(UnitType type) =>
        _going.Remove(_going.Where(u => u.Type == type).MaxBy(u => u.Index));

    // one unit, clicked, joins the group or leaves it
    private void Toggle(PieceHit unit)
    {
        var most = MovableAt(Field!.Value).GetValueOrDefault(unit.Type);
        if (most == 0)
        {
            Refuse(unit.Type.IsMilitary() && !Game.Uses(Game.CurrentPlayer, Advance.Tactics)
                ? TurnRefusal.NeedsTactics
                : TurnRefusal.NoUnits);
            return;
        }

        if (!_going.Remove(unit))
        {
            // where not all of a kind can go, another one of them gives up its place
            while (Picked(unit.Type) >= most)
            {
                DropLast(unit.Type);
            }

            _going.Add(unit);
        }

        Units[unit.Type] = Picked(unit.Type);
    }

    private bool NobodyGoing => Units.Values.All(count => count == 0);

    public bool Drag(HexCoord from, HexCoord to)
    {
        if (!CanDragFrom(from))
        {
            return false;
        }

        if (Action != TurnAction.Move)
        {
            Reset();
            Action = TurnAction.Move;
        }

        return MoveTo(from, to);
    }

    private bool MoveTo(HexCoord from, HexCoord to)
    {
        // every unit taken out of the group leaves nobody to move
        var city = Carries(from);
        if (Field == from && Units.Count > 0 && NobodyGoing && !city)
        {
            Refuse(TurnRefusal.NothingChosen);
            return false;
        }

        var group = GroupFor(from, to);
        var pirates = PiratesFor(from, to, group);
        if (Game.CheckMove(from, to, group, Roads, Into, city, pirates) is var refusal && refusal != TurnRefusal.None)
        {
            Refuse(refusal);
            return false;
        }

        // the units of a bot do not go anywhere for being pointed; what was chosen stays
        if (Game.Watching || !Game.Move(from, to, group, Roads, Into, city, pirates))
        {
            return false;
        }

        // a road is paid for one group at a time, so it is asked for each time
        Roads = false;
        Into = null;

        ClearChoices();
        if (!Game.IsMoving)
        {
            Reset();
        }

        return true;
    }

    private bool ClickMoving(HexCoord coord, FieldPiece? piece, PieceHit? unit)
    {
        if (Field == coord)
        {
            if (unit is { } hit && hit.Color == Game.CurrentPlayer)
            {
                Toggle(hit);
            }
            else if (IsOwnCity(coord))
            {
                // the city they stand in, clicked, acts instead; its mood mask still stands for the mood
                if (ActionFor(coord, piece) is { } instead && instead != TurnAction.Move)
                {
                    if (IsOpen(instead))
                    {
                        Shortcut(coord, piece);
                    }
                    else
                    {
                        Refuse(() => Closed(instead));
                    }
                }
            }
            else
            {
                // the field itself, clicked again: the units are put down, and the action with them
                Reset();
            }
        }
        else if (Field is { } from && CanMove(from, coord))
        {
            MoveTo(from, coord);
        }
        else if (CanSetOut(coord))
        {
            ClearChoices();
            SelectGroup(coord);
        }
        else if (Field is { } source)
        {
            Refuse(CheckGroup(source, coord));
        }
        else
        {
            return false;
        }

        return true;
    }
}
