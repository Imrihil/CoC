using CoC.Game;
using Microsoft.Extensions.Logging.Abstractions;

namespace CoC.Tests;

/// <summary>
/// Tables with no person at them, bots against IBOs: whatever the cards leave to be chosen, somebody has to choose it,
/// or the game stops with nothing to press.
/// </summary>
public sealed class BotIboTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("coc-bot-ibo").FullName;
    private readonly CardStore _cards;

    public BotIboTests()
    {
        var at = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(at.FullName, "src", "CoC.Web", "Decks")))
        {
            at = at.Parent!;
        }

        _cards = new CardStore(Path.Combine(at.FullName, "src", "CoC.Web", "Decks"), _folder,
            NullLogger<CardStore>.Instance);
    }

    public void Dispose()
    {
        _cards.Dispose();
        Directory.Delete(_folder, true);
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(2, 2)]
    [InlineData(2, 3)]
    [InlineData(2, 4)]
    [InlineData(2, 5)]
    [InlineData(2, 6)]
    [InlineData(3, 7)]
    [InlineData(3, 8)]
    public void A_game_of_bots_against_IBOs_goes_on_to_its_end(int players, int seed)
    {
        var dice = new Random(seed);
        var game = new GameState(2, 2);
        Assert.True(game.UseStandardMap(players));
        var seated = game.Seating.Where(c => game.StartFields(c).Count > 0).ToList();
        var bot = seated[seed % seated.Count];
        var brains = seated.ToDictionary(color => color, _ => (IBotBrain)new HeuristicBrain());
        foreach (var color in seated)
        {
            Assert.True(color == bot ? game.SetBot(color, true) : game.SetIbo(color, true));
        }

        game.SetCivilizationMode(CivilizationMode.Random);
        game.Cards = _cards.For($"ibo{seed}", dice);
        game.IboDice = dice;
        game.TileDraw = dice;
        game.Lots = dice;
        Assert.True(game.AcceptMap(dice));

        for (var step = 0; step < 4000 && game.Stage != GameStage.Over; step++)
        {
            var moved = game.BotDue is { } due ? Bot.Step(game, brains[due], dice) is not null : game.TakeIboStep();
            Assert.True(moved, $"nobody moves at {game.Age}.{game.Round} {game.Stage}: "
                               + string.Join(", ", game.Waiting.Select(w => $"{w.Kind}:{w.Player}")));
        }

        Assert.Equal(GameStage.Over, game.Stage);
    }
}
