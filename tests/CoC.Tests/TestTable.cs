global using static CoC.Tests.TestTable;

using CoC.Game;

namespace CoC.Tests;

/// <summary>
/// Putting the pieces of a test on the table. What the rules refuse here fails the test at once, and the colour is
/// blue's where none is named.
/// </summary>
internal static class TestTable
{
    // the tables of most tests count with a unit of infantry beside the settler, which a new game no longer has
    public static bool AcceptWithInfantry(GameState game)
    {
        if (game.StartingSet == new StartingSet())
        {
            game.SetStartingSet(new StartingSet(Infantry: 1));
        }

        return game.AcceptMap();
    }

    public static void Learn(GameState game, PlayerColor color, params Advance[] advances)
    {
        foreach (var advance in advances)
        {
            Assert.True(game.ToggleAdvance(color, advance), $"{advance} was refused");
        }
    }

    public static void Learn(GameState game, params Advance[] advances) => Learn(game, PlayerColor.Blue, advances);

    public static void Put(GameState game, HexCoord field, PlayerColor color, UnitType type, int count = 1)
    {
        for (var i = 0; i < count; i++)
        {
            // a figure put by hand draws a leader; a table here says itself who it is
            var had = game.LeadersDrawn(color).ToList();
            Assert.True(game.AddUnit(field, color, type), $"{type} of {color} was refused");
            if (type == UnitType.Leader)
            {
                game.Turn.Leaders[color] = had;
            }
        }
    }

    public static void Set(GameState game, PlayerColor color, Resource resource, int amount)
    {
        var by = amount - game.Amount(color, resource);
        if (by != 0)
        {
            Assert.True(game.ChangeAmount(color, resource, by));
        }
    }

    public static void Set(GameState game, Resource resource, int amount) =>
        Set(game, PlayerColor.Blue, resource, amount);

    /// <summary>Puts blue's leader on the field, as the one in that place of the civilization.</summary>
    public static void Lead(GameState game, HexCoord field, int place)
    {
        Put(game, field, PlayerColor.Blue, UnitType.Leader);
        game.Turn.Leaders[PlayerColor.Blue] = [place];
    }
}
