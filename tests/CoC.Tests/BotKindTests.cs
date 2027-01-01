using System.Text.Json.Nodes;
using CoC.Game;

namespace CoC.Tests;

/// <summary>
/// Which bot plays a color: the classic one, the new copy being improved against it, or the planning one. The
/// kind is said with the map, kept in the save, and each color is played by a brain of its own.
/// </summary>
public sealed class BotKindTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;

    [Fact]
    public void A_color_is_given_a_bot_of_a_kind_and_can_change_it()
    {
        var game = GameState.Standard();

        Assert.Null(game.BotKindOf(Red));
        Assert.True(game.SetBot(Red, BotKind.New));
        Assert.True(game.IsBot(Red));
        Assert.Equal(BotKind.New, game.BotKindOf(Red));

        // saying so again changes nothing, and the plain yes keeps the kind
        Assert.False(game.SetBot(Red, BotKind.New));
        Assert.False(game.SetBot(Red, true));
        Assert.Equal(BotKind.New, game.BotKindOf(Red));

        Assert.True(game.SetBot(Red, BotKind.Classic));
        Assert.Equal(BotKind.Classic, game.BotKindOf(Red));

        // a bot and an IBO are still one or the other, whichever kind
        Assert.True(game.SetBot(Red, BotKind.New));
        Assert.True(game.SetIbo(Red, true));
        Assert.False(game.IsBot(Red));
        Assert.Null(game.BotKindOf(Red));
        Assert.True(game.SetBot(Red, BotKind.New));
        Assert.False(game.IsIbo(Red));

        Assert.False(game.SetBot(PlayerColor.Barbarians, BotKind.New));
        Assert.True(game.SetBot(Red, false));
        Assert.False(game.IsBot(Red));
    }

    [Fact]
    public void A_save_keeps_which_bot_plays_a_color()
    {
        var game = GameState.Standard();
        Assert.True(game.SetBot(Blue, BotKind.Classic));
        Assert.True(game.SetBot(Red, BotKind.New));

        var loaded = GameSave.TryDeserialize(GameSave.Serialize(game))!;

        Assert.Equal(BotKind.Classic, loaded.BotKindOf(Blue));
        Assert.Equal(BotKind.New, loaded.BotKindOf(Red));
    }

    [Fact]
    public void A_save_from_before_kinds_loads_as_the_classic_bot()
    {
        var game = GameState.Standard();
        Assert.True(game.SetBot(Red, BotKind.New));
        var saved = JsonNode.Parse(GameSave.Serialize(game))!.AsObject();
        Assert.True(saved.Remove("botKinds"));

        var loaded = GameSave.TryDeserialize(saved.ToJsonString())!;

        Assert.True(loaded.IsBot(Red));
        Assert.Equal(BotKind.Classic, loaded.BotKindOf(Red));
    }

    [Fact]
    public void A_classic_bot_needs_no_kind_in_the_save()
    {
        var game = GameState.Standard();
        Assert.True(game.SetBot(Red, true));

        Assert.Contains("\"botKinds\":null", GameSave.Serialize(game));
    }

    // Blue is a bot of the kind and begins, Red is a player
    private static GameState Start(BotKind kind)
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(new HexCoord(1, 2), Blue));
        Assert.True(game.ToggleStartField(new HexCoord(7, 2), Red));
        Assert.True(game.SetBot(Blue, kind));
        Assert.True(game.AcceptMap());
        return game;
    }

    [Theory]
    [InlineData(BotKind.Classic)]
    [InlineData(BotKind.New)]
    [InlineData(BotKind.Planning)]
    [InlineData(BotKind.Strategic)]
    [InlineData(BotKind.Master)]
    public void A_bot_of_each_kind_moves_and_says_what_its_moves_are_worth(BotKind kind)
    {
        var game = Start(kind);
        Assert.Equal(Blue, game.BotDue);

        var appraisal = game.BotPlay.Appraisal();
        Assert.NotNull(appraisal);
        Assert.NotNull(appraisal.Of(move => move is EndTurnMove));

        Assert.True(game.BotPlay.Step());
    }

    // a host with a single thread thinks in pieces between other work, and must come to the same move
    [Theory]
    [InlineData(BotKind.Planning)]
    [InlineData(BotKind.Strategic)]
    [InlineData(BotKind.Master)]
    public void A_plan_thought_out_in_pieces_is_the_one_thought_out_at_once(BotKind kind)
    {
        var game = Start(kind);
        var moves = BotMoves.For(game, Blue, new Random(7));

        var atOnce = BotBrains.Create(kind).Order(game, Blue, moves, new Random(7)).First();

        var inPieces = BotBrains.Create(kind);
        var pieces = inPieces.Think(game, Blue, moves, new Random(7)).Count();
        Assert.True(pieces > 1);
        // nothing is left to think about
        Assert.Empty(inPieces.Think(game, Blue, moves, new Random(7)));
        var after = inPieces.Order(game, Blue, moves, new Random(7)).First();

        Assert.Equal(atOnce.ToString(), after.ToString());
    }
}

/// <summary>The new bot against the classic one, on whole games.</summary>
public sealed partial class BotTests
{
    [Fact]
    public void A_game_between_the_classic_and_the_new_bot_goes_to_the_end()
    {
        Play(5, 2, brains: color => BotBrains.Create(color == Blue ? BotKind.Classic : BotKind.New));
    }
}
