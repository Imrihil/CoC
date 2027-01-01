using CoC.Game;

namespace CoC.Tests;

// the bot that weighs its moves
public sealed partial class BotTests
{
    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 3)]
    [InlineData(3, 4)]
    public void A_game_between_heuristic_bots_goes_to_the_end(int seed, int players)
    {
        var brain = new HeuristicBrain();

        Play(seed, players, brains: _ => brain);
    }

    [Fact]
    public void The_planning_bots_play_a_short_game_to_its_end()
    {
        var strategic = new HeuristicBrain4();
        var planning = new HeuristicBrain3();

        Play(7, 2, new Variants(Length: GameLength.Short),
            brains: color => color == Blue ? strategic : planning);
    }

    [Fact]
    public void A_heuristic_bot_beats_a_random_one()
    {
        var wins = 0;
        for (var seed = 1; seed <= 8; seed++)
        {
            var heuristic = new HeuristicBrain();
            var random = new Anything();
            // the seat of each changes from game to game
            var mine = seed % 2 == 0 ? Blue : Red;
            Play(seed, 2, brains: color => color == mine ? heuristic : random);
            var other = _last!.Players.Single(color => color != mine && color != PlayerColor.Barbarians);
            wins += _last.Points(mine) > _last.Points(other) ? 1 : 0;
        }

        Assert.True(wins >= 7, $"the heuristic bot won {wins} of 8");
    }

    // the cards as a player sees them: their own hand, and of the others only the backs, so how many of which kind
    private sealed class OwnHandOnly(ICardSource real, PlayerColor own) : ICardSource
    {
        public IReadOnlyList<Card> Hand(PlayerColor color) =>
            color == own ? real.Hand(color) : [.. real.Hand(color).Select(card => new Card(card.Id, card.Kind, "?"))];

        public Card? Draw(PlayerColor color, CardKind kind, IReadOnlyCollection<string> held) =>
            throw new InvalidOperationException("a bot choosing a move draws nothing");

        public IReadOnlyList<Card> Deck => real.Deck;

        public Card? OnTable => real.OnTable;

        public IReadOnlyList<Card> DiscardedEvents => real.DiscardedEvents;
    }

    [Fact]
    public void What_a_heuristic_bot_does_does_not_depend_on_the_cards_of_the_others()
    {
        var brain = new HeuristicBrain();
        var at = 0;
        var looked = 0;
        Play(3, 3, brains: _ => brain, watch: game =>
        {
            // at the choices of a turn, where nobody else has anything to say; spies may of course look
            if (at++ % 7 != 0 || game.Waiting.Any() || game.Stage != GameStage.Turns || game.Spying is not null)
            {
                return;
            }

            var color = game.BotDue!.Value;
            var real = game.Cards!;
            var all = Choices(game, color, at);
            game.Cards = new OwnHandOnly(real, color);
            var own = Choices(game, color, at);
            game.Cards = real;
            Assert.Equal(all, own);
            looked++;
        });

        Assert.True(looked > 10, $"only {looked} positions were looked at");
    }

    // the moves in the order the bot would try them
    private static List<string> Choices(GameState game, PlayerColor color, int seed) =>
        new HeuristicBrain()
            .Order(game, color, BotMoves.For(game, color, new Random(seed)), new Random(seed))
            .Select(Told)
            .ToList();

    private static string Told(BotMove move) => move switch
    {
        MarchMove march => $"march {march.From} {march.To} {march.Roads} {march.Into} {march.City} {march.Pirates} "
                           + string.Join(',', march.Group.Select(unit => $"{unit.Key}{unit.Value}")),
        CollectMove collect => $"collect {collect.City} {collect.FreeEconomy} {collect.Smelt} {collect.How} "
                               + $"{collect.Card?.Id} " + string.Join(',', collect.Picks),
        RecruitMove recruit => $"recruit {recruit.City} {recruit.Nationalism} "
                               + string.Join(',', recruit.Order.Units.Select(unit => $"{unit.Key}{unit.Value}")),
        HappinessMove happy => $"happy {happy.Voting} "
                               + string.Join(',', happy.Levels.Select(city => $"{city.Key}{city.Value}")),
        OtherMove other => $"{other.Kind} {other.About}",
        _ => move.ToString()!,
    };
}
