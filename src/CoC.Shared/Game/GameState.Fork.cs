namespace CoC.Game;

// A copy of the game made field by field, for a bot that looks ahead: many times quicker than writing the game down
// and reading it back. Whatever can change is copied; records and texts, which never change, are shared. A new list or
// dictionary among the state has to be copied here too, which ForkTests keeps an eye on.
public sealed partial class GameState
{
    // a fork is thrown away, not taken back: it keeps no steps, which would write the game down at every change
    private bool _forked;

    /// <summary>How the ids of the cards dealt on a sight begin: stand-ins for what nobody knows yet.</summary>
    internal const string Unseen = "unseen-";

    /// <summary>
    /// The table as the color may know it, to look ahead on: the same as <see cref="BotView(PlayerColor, Random)"/>,
    /// hidden fields shuffled and of another's hand only the backs, made many times quicker. Unlike a view it deals
    /// cards, blank ones, so that what a move draws can be counted.
    /// </summary>
    internal GameState Sight(PlayerColor color, Random dice)
    {
        var sight = Fork(Cards is null ? null : new BotCards(this, color, held: true) { Deals = true }, dice);
        (sight.Cards as BotCards)?.Lay(Cards?.OnTable);
        sight.Reshuffle(dice);
        return sight;
    }

    /// <summary>Lays what is under the fog of a sight another way it may lie.</summary>
    internal void Reshuffle(Random dice)
    {
        var hidden = _hexes.Where(hex => hex.IsHidden).ToList();
        var terrains = hidden.Select(hex => hex.Terrain).ToArray();
        dice.Shuffle(terrains);
        for (var at = 0; at < hidden.Count; at++)
        {
            hidden[at].Terrain = terrains[at];
        }
    }

    /// <summary>Lets go of an event due: what its card would be is not known, so a sight cannot see to it.</summary>
    internal void ForgetEvent() => Turn.EventDue = null;

    /// <summary>A copy of a sight, its cards copied with it, to try one way on from it.</summary>
    internal GameState Twin(Random dice) => Fork((Cards as BotCards)?.Copy(), dice);

    /// <summary>
    /// A copy of the table that nothing done on it touches this one. It holds the cards given, keeps no way back and
    /// lets nothing watch it. The dice, the box of tiles and the lots are those given.
    /// </summary>
    internal GameState Fork(ICardSource? cards, Random dice)
    {
        var fork = new GameState(MinSize, MinSize)
        {
            _forked = true,
            Width = Width,
            Height = Height,
            Phase = Phase,
            Turns = Turns,
            StartingSet = StartingSet,
            Scenario = Scenario,
            LimitedPieces = LimitedPieces,
            CivilizationMode = CivilizationMode,
            Variants = Variants,
            ArtsForMood = ArtsForMood,
            CnutTaxes = CnutTaxes,
            Cards = cards,
            IboDice = dice,
            TileDraw = dice,
            Lots = dice,
        };

        var hexes = new Hex[_hexes.Length];
        for (var at = 0; at < hexes.Length; at++)
        {
            hexes[at] = _hexes[at].Copy();
        }

        fork._hexes = hexes;
        fork._division = _division;
        fork._players.Clear();
        fork._players.UnionWith(_players);
        fork._seating.Clear();
        fork._seating.AddRange(_seating);
        foreach (var (key, amount) in _stock)
        {
            fork._stock[key] = amount;
        }

        fork._advances.UnionWith(_advances);
        foreach (var (color, civilization) in _civilizations)
        {
            fork._civilizations[color] = civilization;
        }

        foreach (var (color, kind) in _bots)
        {
            fork._bots[color] = kind;
        }

        fork._ibos.UnionWith(_ibos);
        foreach (var (color, level) in _levels)
        {
            fork._levels[color] = level;
        }

        foreach (var (coord, color) in _starts)
        {
            fork._starts[coord] = color;
        }

        fork.Turn = Turn.Copy();
        return fork;
    }
}

public sealed partial class Hex
{
    internal Hex Copy()
    {
        var copy = new Hex(Coord)
        {
            Terrain = Terrain,
            Mood = Mood,
            IsBarren = IsBarren,
            PortSide = PortSide,
            CityNumber = CityNumber,
            CityFounder = CityFounder,
            IsStartTile = IsStartTile,
            IsHidden = IsHidden,
            Version = Version,
        };

        foreach (var (element, color) in MutableCityElements)
        {
            copy.MutableCityElements.Add(element, color);
        }

        foreach (var (unit, count) in MutableUnits)
        {
            copy.MutableUnits.Add(unit, count);
        }

        copy.MutableWonders.AddRange(MutableWonders);
        return copy;
    }
}

public sealed partial class TurnState
{
    internal TurnState Copy()
    {
        var copy = (TurnState)MemberwiseClone();
        copy.GoneWonders = [.. GoneWonders];
        copy.Discards = [.. Discards];
        copy.Passed = [.. Passed];
        copy.Cubes = new(Cubes);
        copy.Cities = [.. Cities];
        copy.Used = [.. Used];
        copy.Moved = [.. Moved];
        copy.Corsairs = [.. Corsairs];
        copy.Tired = [.. Tired];
        copy.Voyaged = [.. Voyaged];
        copy.Fights = [.. Fights];
        copy.Raised = [.. Raised];
        copy.Founders = [.. Founders];
        copy.Declined = [.. Declined];
        copy.Leaders = Leaders.ToDictionary(one => one.Key, one => one.Value.ToList());
        copy.Dealt = Dealt.ToDictionary(one => one.Key, one => one.Value.ToList());
        copy.LostLeaders = LostLeaders.ToDictionary(one => one.Key, one => one.Value.ToList());
        copy.Wooded = [.. Wooded];
        copy.OnPlains = [.. OnPlains];
        copy.Trade = Trade is null ? null : Trade with { Paid = [.. Trade.Paid] };
        copy.Raid = Raid?.Copy();
        copy.Battle = Battle?.Copy();
        copy.Fought = Fought?.Copy();
        copy.Aftermath = [.. Aftermath];
        copy.Druids = [.. Druids];
        copy.Homes = new(Homes);
        copy.Sprawled = [.. Sprawled];
        copy.Strayed = [.. Strayed];
        copy.Deploying = [.. Deploying];
        copy.Galloping = [.. Galloping];
        copy.Laid = [.. Laid];
        copy.Shifted = [.. Shifted];
        copy.Camped = [.. Camped];
        copy.Claims = [.. Claims];
        copy.Achieved = [.. Achieved];
        copy.ClaimSites = [.. ClaimSites];
        copy.Offerings = [.. Offerings];
        copy.Runestones = [.. Runestones];
        copy.Gifts = [.. Gifts.Select(gift => gift with { Options = [.. gift.Options] })];
        copy.Slain = [.. Slain];
        copy.Played = [.. Played];
        copy.Plundered = [.. Plundered];
        copy.Truces = [.. Truces];
        copy.Lost = [.. Lost];
        copy.Assassinated = [.. Assassinated];
        copy.Chores = [.. Chores.Select(chore => chore.Copy())];
        copy.Trophies = [.. Trophies];
        copy.Buried = [.. Buried];
        copy.Anarchy = new(Anarchy);
        copy.Overthrown = Overthrown.ToDictionary(one => one.Key, one => one.Value.ToList());
        copy.SharedWonders = [.. SharedWonders];
        copy.Ibos = Ibos.ToDictionary(one => one.Key, one => one.Value.Copy());
        copy.IboSteps = [.. IboSteps];
        copy.IboOwed = [.. IboOwed];
        copy.Foretold = [.. Foretold];
        copy.Cleared = [.. Cleared];
        copy.Storm = Storm is null ? null : Storm with { Units = [.. Storm.Units] };
        copy.Owing = [.. Owing];
        copy.Leaderless = [.. Leaderless];
        copy.Barter = Barter is null
            ? null
            : Barter with
            {
                Give = new(Barter.Give), Ask = new(Barter.Ask),
                GiveCards = [.. Barter.GiveCards], AskCards = new(Barter.AskCards),
            };
        copy.Offered = [.. Offered];
        copy.Swap = Swap is null ? null : Swap with { Partners = [.. Swap.Partners] };
        copy.Answered = [.. Answered];
        copy.FoiledCards = [.. FoiledCards];
        copy.Log = [.. Log];
        return copy;
    }
}

public sealed partial class Raid
{
    internal Raid Copy()
    {
        var copy = (Raid)MemberwiseClone();
        copy.Fields = [.. Fields];
        copy.Payers = [.. Payers];
        copy.Arrived = [.. Arrived];
        copy.Left = [.. Left];
        return copy;
    }
}

public sealed partial class Battle
{
    internal Battle Copy()
    {
        var copy = (Battle)MemberwiseClone();
        copy.Attacker = Attacker.Copy();
        copy.Defender = Defender.Copy();
        return copy;
    }
}

public sealed partial class BattleSide
{
    internal BattleSide Copy()
    {
        var copy = (BattleSide)MemberwiseClone();
        copy.Used = [.. Used];
        copy.Withdrawn = Withdrawn is null ? null : [.. Withdrawn];
        copy.Struck = [.. Struck];
        copy.Last = Last?.Copy();
        return copy;
    }
}

public sealed partial class SideThrow
{
    internal SideThrow Copy()
    {
        var copy = (SideThrow)MemberwiseClone();
        copy.Dice = [.. Dice];
        copy.Lost = [.. Lost];
        return copy;
    }
}

public sealed partial class Chore
{
    internal Chore Copy()
    {
        var copy = (Chore)MemberwiseClone();
        copy.Fields = [.. Fields];
        copy.Given = [.. Given];
        copy.Laying = Laying?.Copy();
        return copy;
    }
}

public sealed partial class Laying
{
    internal Laying Copy()
    {
        var copy = (Laying)MemberwiseClone();
        copy.Fields = [.. Fields];
        copy.Ways = [.. Ways.Select(way => way.ToList())];
        copy.Units = new(Units);
        copy.Sea = [.. Sea];
        return copy;
    }
}

public sealed partial class IboState
{
    internal IboState Copy()
    {
        var copy = (IboState)MemberwiseClone();
        copy.Scale = [.. Scale];
        copy.Cities = [.. Cities];
        copy.Blockaded = [.. Blockaded];
        return copy;
    }
}
