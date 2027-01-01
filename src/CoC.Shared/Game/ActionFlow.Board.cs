namespace CoC.Game;

// what a click on the map means, and what the map points out in return
public sealed partial class ActionFlow
{
    /// <summary>
    /// A click on a field of the map. Where the action under way makes nothing of it, or there is none, what was
    /// clicked chooses one: a city to activate, a settler to found with, a unit to move, a mood to raise.
    /// </summary>
    /// <returns>Whether anything came of it: where nothing did, the field can be looked into instead.</returns>
    public bool Click(HexCoord coord, FieldPiece? piece = null, PieceHit? unit = null, CityElement? building = null)
    {
        _problem = null;
        // while the table waits for a bot, or for the other device, the map is there to be looked at only
        if ((Game.BotDue is not null || !Game.MovesHere) && !Browsing)
        {
            return false;
        }

        // while a new tile is being laid, the map is only for putting the ship on one of its seas
        if (Game.Laying is not null)
        {
            return Game.PointOutHarbour(coord);
        }

        // a unit pointed at where one is to be given up is the one given up
        if (unit is { } hit && Game.PickUnit(new UnitPick(coord, hit.Color, hit.Type)))
        {
            _narrowed = null;
            return true;
        }

        switch (Game.Unfinished)
        {
            // while a battle waits, the map is only for pointing out the city asked for after it
            case PendingKind.Battle or PendingKind.Aftermath:
                return Game.SettleAftermath(coord);
            case PendingKind.Raid:
                var asked = Marks().Any(mark => mark.Field == coord);
                ClickRaid(coord);
                return asked;
            // what a card or a discovery asks is answered on the map too; any other field is left to be looked into
            case PendingKind.Chore when ClickChore(coord):
                return true;
        }

        if (Game.Stage == GameStage.Summary)
        {
            if (!Game.RazableCities().Contains(coord))
            {
                return false;
            }

            Field = coord;
            return true;
        }

        if (Game.Stage != GameStage.Turns || (Game.IsBotTurn && !Browsing))
        {
            return false;
        }

        if (Errand is not null)
        {
            ClickErrand(coord);
            return Problem is null;
        }

        if (Boxing)
        {
            if (!Game.BoxerFields.Contains(coord))
            {
                Refuse(TurnRefusal.WrongField);
                return false;
            }

            BoxerField = coord;
            return true;
        }

        // with nothing else under way, a marked sea takes the ship of the great lighthouse
        if (Action is null && Game.PlaceLighthouseShip(coord))
        {
            return true;
        }

        // the city already chosen, pressed again: from building on to recruiting
        if (Action == TurnAction.ActivateCity && City == coord && piece is null && Task != CityTask.Collect)
        {
            PressCityAgain();
            return true;
        }

        // pressed again, what chose the action lets go of it
        if (Untouched && Action == TurnAction.FoundCity && Field == coord && ActionFor(coord, piece) == Action)
        {
            Reset();
            return true;
        }

        var used = Action switch
        {
            TurnAction.FoundCity => ClickFounding(coord),
            TurnAction.Happiness => ClickHappiness(coord),
            TurnAction.ActivateCity => ClickActivating(coord, piece),
            TurnAction.Move => ClickMoving(coord, piece, unit),
            TurnAction.Influence => ClickInfluencing(coord, building, unit),
            _ => false,
        };

        if (!used && Untouched)
        {
            return Shortcut(coord, piece);
        }

        // taken up, and yet with nothing to do there: a city that can do nothing, a mood that can rise no further
        return used && !(Action == TurnAction.ActivateCity && City == coord && Task is null)
                    && !(Action == TurnAction.Happiness && Game.MoodSteps(coord) == 0);
    }

    /// <summary>An advance clicked on the board, which takes up its action when that is not the one under way.</summary>
    public void PickAdvance(Advance advance)
    {
        if (Game.Stage == GameStage.Turns && Action != TurnAction.Advance)
        {
            if (!IsOpen(TurnAction.Advance))
            {
                return;
            }

            Reset();
            Action = TurnAction.Advance;
        }

        ChooseAdvance(advance);
    }

    // the action what was clicked stands for: the piece itself if one was hit, else whatever of the player's is there
    private TurnAction? ActionFor(HexCoord coord, FieldPiece? piece)
    {
        var player = Game.CurrentPlayer;
        var units = Game[coord].Units.Keys.Where(u => u.Color == player).Select(u => u.Type).ToList();
        var city = IsOwnCity(coord);
        var settler = units.Contains(UnitType.Settler);
        var others = units.Any(type => type != UnitType.Settler);

        // a settler founds where it can; in a city, on wasteland or at sea it can only move on
        TurnAction Settling() =>
            Game.CheckFoundCity(coord) == TurnRefusal.None ? TurnAction.FoundCity : TurnAction.Move;

        return piece switch
        {
            FieldPiece.Mood when city => TurnAction.Happiness,
            FieldPiece.Settler when settler => Settling(),
            FieldPiece.Unit when others => TurnAction.Move,
            _ when city => TurnAction.ActivateCity,
            _ when others => TurnAction.Move,
            _ when settler => Settling(),
            _ => null,
        };
    }

    // whether the action the click stands for was taken up and has something to do on the field
    private bool Shortcut(HexCoord coord, FieldPiece? piece)
    {
        if (ActionFor(coord, piece) is not { } action)
        {
            return false;
        }

        if (Closed(action) is not null)
        {
            // said only where nothing else is under way, so that it does not read as being about that
            if (Action is null)
            {
                Refuse(() => $"{Labels.Of(action)}: {Closed(action)}");
            }

            return false;
        }

        Reset();
        Action = action;
        switch (action)
        {
            case TurnAction.Happiness:
                Raise(coord, 1);
                return Game.MoodSteps(coord) > 0;

            case TurnAction.ActivateCity:
                City = coord;
                Task = FirstTask(coord, CityTask.Build);
                return Task is not null;

            case TurnAction.FoundCity:
                Field = coord;
                return true;

            case TurnAction.Move when CanSetOut(coord):
                SelectGroup(coord);
                return true;

            case TurnAction.Move:
                var armed = Game[coord].Units.Keys.Any(u => u.Color == Game.CurrentPlayer && u.Type.IsMilitary());
                Refuse(armed && !Game.Uses(Game.CurrentPlayer, Advance.Tactics)
                    ? TurnRefusal.NeedsTactics
                    : TurnRefusal.NoUnits);
                return false;

            default:
                return true;
        }
    }

    // a field pointed out for a question that has more than one answer there, until one of them is given
    private (Chore Chore, HexCoord Field)? _narrowed;

    /// <summary>The field the answers to the question are narrowed to, or null while all of them are offered.</summary>
    public HexCoord? NarrowedTo => _narrowed is { } at && at.Chore == Game.Chore ? at.Field : null;

    /// <summary>All the answers to the question again.</summary>
    public void Widen() => _narrowed = null;

    /// <summary>Gives one of the answers to what a card or a discovery asks.</summary>
    public void Answer(int at)
    {
        _narrowed = null;
        Game.DoChore(at);
    }

    // a field one answer is about gives it; with several there, the panel is left with those to pick from
    private bool ClickChore(HexCoord coord)
    {
        var about = Game.ChoreFields().Index().Where(f => f.Item.Contains(coord)).Select(f => f.Index).ToList();
        if (about.Count == 1)
        {
            Answer(about[0]);
        }
        else if (about.Count > 1)
        {
            _narrowed = NarrowedTo == coord ? null : (Game.Chore!, coord);
        }

        return about.Count > 0;
    }

    private bool ClickFounding(HexCoord coord)
    {
        var found = Game.CheckFoundCity(coord);
        Field = found == TurnRefusal.None ? coord : null;
        _settlerAsked = null;
        Refuse(found);
        return found == TurnRefusal.None;
    }

    private bool ClickHappiness(HexCoord coord)
    {
        if (!IsOwnCity(coord))
        {
            return false;
        }

        // one level more with every click, and after the last one none
        Raise(coord, Levels.GetValueOrDefault(coord) < Game.MoodSteps(coord) ? 1 : -Game.MoodSteps(coord));
        return true;
    }

    public void Raise(HexCoord city, int by)
    {
        var level = Math.Clamp(Levels.GetValueOrDefault(city) + by, 0, Game.MoodSteps(city));
        if (level == 0)
        {
            Levels.Remove(city);
        }
        else
        {
            Levels[city] = level;
        }
    }

    // building, then recruiting, then, with nothing chosen there either, neither; what the city cannot do is passed over
    private void PressCityAgain()
    {
        var onward = Task == CityTask.Build && CardInPlay is null && Extra is null;
        if (onward && City is { } city && TaskProblem(city, CityTask.Recruit) == TurnRefusal.None)
        {
            ChooseTask(CityTask.Recruit);
        }
        else if (Task is null || ((onward || Task == CityTask.Recruit) && NothingPicked))
        {
            Reset();
        }
    }

    private bool ClickActivating(HexCoord coord, FieldPiece? piece)
    {
        if (IsOwnCity(coord) && City != coord)
        {
            // collecting stands when it was asked for; anything else starts with building
            var task = Task == CityTask.Collect ? CityTask.Collect : CityTask.Build;
            Clear();
            City = coord;
            // a card being played has its own task; without one it is the first thing the city can do
            Task = CardInPlay is null && WonderCard is null ? FirstTask(coord, task) : task;
            return true;
        }

        if (City is not { } city)
        {
            return false;
        }

        if (Task == CityTask.Collect && Game.Yields(city, coord) is { Count: > 0 } yields)
        {
            Pick(city, coord, yields);
            return true;
        }

        if (Task == CityTask.Build && Element == CityElement.Port && Game.SeasNextTo(city).Contains(coord))
        {
            Sea = coord;
            return true;
        }

        // with nothing to build or recruit chosen, a field with something to take turns to collecting from it
        if (piece is null && Task != CityTask.Collect && NothingPicked && Game.Yields(city, coord) is { Count: > 0 } taken
            && taken.Any(resource => Game.HasRoomFor([new Harvest(coord, resource)])))
        {
            ChooseTask(CityTask.Collect);
            Pick(city, coord, taken);
            return true;
        }

        return false;
    }

    private bool ClickInfluencing(HexCoord coord, CityElement? building, PieceHit? unit)
    {
        var arts = Extra is not null;
        if (City is { } from && Game.CanBeInfluenced(coord))
        {
            // the very building or unit pointed at
            if (building is { } element && Game.InfluenceableBuildings(coord).Contains(element))
            {
                Aim(coord, element, null, Game.CheckInfluence(from, coord, element, arts));
                return true;
            }

            if (unit is { } hit && Game.InfluenceableUnits(coord).Contains((hit.Color, hit.Type)))
            {
                Aim(coord, null, hit, Game.CheckWinOver(from, coord, hit.Color, hit.Type, arts));
                return true;
            }

            // the field alone: the first that can be had there
            if (from != coord || Field != coord)
            {
                Field = coord;
                var buildings = Game.InfluenceableBuildings(coord);
                var units = Game.InfluenceableUnits(coord);
                var open = buildings.Where(e => Game.CheckInfluence(from, coord, e, arts) == TurnRefusal.None)
                    .ToList();
                var won = units.Where(u => Game.CheckWinOver(from, coord, u.Owner, u.Type, arts) == TurnRefusal.None)
                    .ToList();
                Element = open.Count > 0 ? open[0] : null;
                WinOver = open.Count == 0 && won.Count > 0 ? won[0] : null;
                _wonIndex = 0;
                if (open.Count > 0 || won.Count > 0)
                {
                    _problem = null;
                }
                else
                {
                    Refuse(buildings.Count > 0
                        ? Game.CheckInfluence(from, coord, buildings[0], arts)
                        : Game.CheckWinOver(from, coord, units[0].Owner, units[0].Type, arts));
                }

                return true;
            }
        }

        if (!Game.IsInfluenceSource(coord))
        {
            return false;
        }

        ClearChoices();
        City = coord;
        return true;
    }

    // what is aimed at, where it can be; else the field and why not
    private void Aim(HexCoord target, CityElement? building, PieceHit? unit, TurnRefusal refusal)
    {
        Field = target;
        var open = refusal == TurnRefusal.None;
        Element = open ? building : null;
        WinOver = open && unit is { } hit ? (hit.Color, hit.Type) : null;
        _wonIndex = unit?.Index ?? 0;
        Refuse(open ? TurnRefusal.None : refusal);
    }

    /// <summary>What the board should point out for where the action stands.</summary>
    public IReadOnlyList<FieldMark> Marks()
    {
        // on the other device's move only the battle is pointed out: what may be pressed is not this one's
        if (!Game.MovesHere && !Browsing)
        {
            return Game.Battle is null ? [] : BattleMarks();
        }

        // the tile being laid, with where its explorers are
        if (Game.Laying is { } laying)
        {
            return
            [
                .. laying.Fields.Select(field =>
                    new FieldMark(field, field == laying.Stands ? MarkKind.Chosen : MarkKind.Option)),
            ];
        }

        switch (Game.Unfinished)
        {
            case PendingKind.Raid:
                return RaidMarks();
            // barbarians an event of the status phase set on a city fight there too
            case PendingKind.Battle or PendingKind.Aftermath:
                return BattleMarks();
            // the fields a card or a discovery asks about
            case PendingKind.Chore when Game.ChoreFields().SelectMany(f => f).Distinct().ToList() is { Count: > 0 } asked:
                return [.. asked.Select(f => new FieldMark(f, f == NarrowedTo ? MarkKind.Chosen : MarkKind.Option))];
        }

        if (Game.Stage == GameStage.Summary)
        {
            return [.. Game.RazableCities().Select(c => new FieldMark(c, c == Field ? MarkKind.Chosen : MarkKind.Option))];
        }

        if (Game.Stage != GameStage.Turns || (Game.IsBotTurn && !Browsing))
        {
            return [];
        }

        if (Errand is not null)
        {
            return ErrandMarks();
        }

        if (Boxing)
        {
            return
            [
                .. Game.BoxerFields.Select(c => new FieldMark(c,
                    c == BoxerField || _exchanges.ContainsKey(c) ? MarkKind.Source : MarkKind.Option)),
            ];
        }

        return Action switch
        {
            null => Options(Game.LighthouseSeas()),
            TurnAction.FoundCity =>
            [
                .. Game.Hexes.Where(h => Game.CheckFoundCity(h.Coord) == TurnRefusal.None)
                    .Select(h => new FieldMark(h.Coord, h.Coord == Field ? MarkKind.Chosen : MarkKind.Option)),
            ],
            TurnAction.Happiness =>
            [
                .. Game.CheerableCities()
                    .Select(c => Levels.TryGetValue(c, out var level)
                        ? new FieldMark(c, MarkKind.Chosen, $"+{level}")
                        : new FieldMark(c, MarkKind.Option)),
            ],
            TurnAction.ActivateCity => City is { } city ? CityMarks(city) : ActivationMarks(),
            TurnAction.Move => MoveMarks(),
            TurnAction.Influence => InfluenceMarks(),
            _ => [],
        };
    }

    private static List<FieldMark> Options(IEnumerable<HexCoord> fields) =>
        [.. fields.Select(f => new FieldMark(f, MarkKind.Option))];

    private List<FieldMark> BattleMarks()
    {
        if (Game.Battle is not { } battle)
        {
            return Options(Game.AftermathCities());
        }

        var marks = new List<FieldMark>();
        if (battle.From is { } back)
        {
            marks.Add(new FieldMark(back, MarkKind.Source));
        }

        marks.Add(new FieldMark(battle.Field, MarkKind.Battle));
        return marks;
    }

    // the cities that can be activated, for an action or for what spares one
    private List<FieldMark> ActivationMarks() =>
        Options(Game.Cities(Game.CurrentPlayer)
            .Where(c => Game.CheckActivate(c, Extra is not null) == TurnRefusal.None
                        || ((SparesAction(c) || Game.HasRoyalFee(c))
                            && Game.CheckActivate(c, free: true) == TurnRefusal.None)));

    // the city picked, with the fields what it does is chosen from
    private List<FieldMark> CityMarks(HexCoord city)
    {
        var marks = new List<FieldMark>();
        if (Task == CityTask.Collect)
        {
            // a field with nothing there is room for is not offered
            marks.AddRange(Game.Sources(city)
                .Where(f => Picks.ContainsKey(f) || Game.Yields(city, f)
                    .Any(r => Game.HasRoomFor([.. Harvests(), new Harvest(f, r)])))
                .Select(f => Picks.TryGetValue(f, out var taken)
                    ? new FieldMark(f, MarkKind.Chosen, Resource: f == SmeltField ? Resource.Gold : taken)
                    : new FieldMark(f, MarkKind.Option)));
        }
        else if (Task == CityTask.Recruit && Units.GetValueOrDefault(UnitType.Ship) > 0
                                          && Game.PortSea(city) is { } harbour)
        {
            marks.Add(new FieldMark(harbour, MarkKind.Chosen));
        }
        else if (Task == CityTask.Build && Element == CityElement.Port
                                        && !Game[city].CityElements.ContainsKey(CityElement.Port))
        {
            var sea = PortChoice;
            marks.AddRange(Game.SeasNextTo(city)
                .Select(f => new FieldMark(f, f == sea ? MarkKind.Chosen : MarkKind.Option)));
        }

        marks.Add(new FieldMark(city, MarkKind.Source));
        return marks;
    }

    // where the group picked can go, or else the fields a group can set out from
    private List<FieldMark> MoveMarks()
    {
        if (Field is { } from)
        {
            List<FieldMark> targets =
            [
                .. Reachable(from).Select(f => new FieldMark(f, Game.IsAttack(f) ? MarkKind.Attack : MarkKind.Option)),
            ];
            return [new FieldMark(from, MarkKind.Source), .. Game.Watching ? Weighed(from, targets) : targets];
        }

        return Game.GroupsLeft > 0
            ? Options(Game.Hexes.Where(h => h.IsField && CanSetOut(h.Coord)).Select(h => h.Coord))
            : [];
    }

    private List<FieldMark> InfluenceMarks()
    {
        if (City is not { } source)
        {
            return Options(Game.InfluenceSources());
        }

        var marks = Options(Game.InfluenceTargets(source, Extra is not null).Where(t => t != Field));
        marks.Add(new FieldMark(source, MarkKind.Source));
        if (Field is { } target)
        {
            // what is aimed at is marked by itself, not the whole field
            marks.Add(new FieldMark(target, MarkKind.Chosen, Building: Element,
                Unit: WinOver is { } won ? new PieceHit(won.Owner, won.Type, _wonIndex) : null));
        }

        return marks;
    }
}
