using CoC.Game;

namespace CoC.Tests;

/// <summary>What the game refuses by itself, whatever the screen offers.</summary>
public class RuleGuardTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;

    private static readonly HexCoord BlueCity = new(1, 2);
    private static readonly HexCoord RedCity = new(7, 2);

    private static GameState Table(bool redIbo = false)
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        if (redIbo)
        {
            Assert.True(game.SetIbo(Red, true));
        }

        Assert.True(game.AcceptMap());
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        return game;
    }

    private sealed class Held : ICardSource
    {
        public Card? Lying { get; set; }

        public List<Card> Cards { get; } = [];

        public Card? OnTable => Lying;

        public IReadOnlyList<Card> Deck => Lying is null ? Cards : [.. Cards, Lying];

        public IReadOnlyList<Card> Hand(PlayerColor color) => color == PlayerColor.Blue ? Cards : [];

        public bool Breaks { get; set; }

        public Card? Draw(PlayerColor color, CardKind kind, IReadOnlyCollection<string> held) =>
            Breaks ? throw new InvalidOperationException("the card cannot be drawn") : null;

        public bool Pass(PlayerColor from, PlayerColor to, string id) => false;
    }

    private static Card Event(EventSign sign, EventEffect? effect = EventEffect.Famine) =>
        new("E1", CardKind.Event, "Wydarzenie") { Happens = effect, Amount = 1, Icon = sign, Keepable = false };

    [Fact]
    public void Only_the_sign_of_the_card_on_the_table_is_carried_out_and_only_once()
    {
        var game = Table();
        game.Cards = new Held { Lying = Event(EventSign.Pirates) };
        game.Turn.EventDue = Blue;

        Assert.True(game.CanRaid(EventSign.Pirates));
        Assert.False(game.CanRaid(EventSign.Barbarians));
        Assert.False(game.BarbariansArrive());
        Assert.False(game.BarbariansMove());
        Assert.False(game.LandTurnsBarren());

        game.Turn.Raided = true;
        Assert.False(game.CanRaid(EventSign.Pirates));
        Assert.False(game.PiratesArrive());
    }

    [Fact]
    public void A_card_the_app_carries_out_is_not_put_away_by_hand_nor_kept_unless_it_can_be()
    {
        var game = Table();
        var card = Event(EventSign.Gold);
        game.Cards = new Held { Lying = card };
        game.Turn.EventDue = Blue;
        Assert.True(game.ChangeAmount(Blue, Resource.CultureToken, 3));

        game.SkipEvent(card);
        Assert.Equal(Blue, game.Turn.EventDue);
        Assert.False(game.PayToKeep(Blue, card));
        Assert.Empty(game.KeepOffer(card));
    }

    [Fact]
    public void Nothing_is_drawn_by_hand_for_an_IBO()
    {
        var game = Table(redIbo: true);
        game.Cards = new Held();
        game.Turn.EventDue = Red;

        Assert.False(game.CanDrawEvent);
        Assert.False(game.DrawEventCard());
        Assert.False(game.CanRaid(EventSign.Pirates));
    }

    [Fact]
    public void A_hand_shows_its_backs_out_of_turn_unless_turned_over_and_always_that_of_an_IBO()
    {
        var game = Table();

        Assert.False(game.HandHidden(Blue, turnedOver: false));
        Assert.True(game.HandHidden(Red, turnedOver: false));
        Assert.False(game.HandHidden(Red, turnedOver: true));
        Assert.False(game.MayTurnOver(Red));

        var against = Table(redIbo: true);
        Assert.True(against.HandHidden(Red, turnedOver: true));
    }

    [Fact]
    public void A_card_is_refused_to_whoever_is_not_on_turn()
    {
        var game = Table();
        var card = new Card("A1", CardKind.Action, "Akcja") { Effect = CardEffect.Militia };

        Assert.Equal(TurnRefusal.NotYourTurn, game.CheckPlayFromHand(Red, card));
        Assert.Equal(TurnRefusal.NotYourBattle, game.CheckBattleFromHand(Red, card));
    }

    [Fact]
    public void A_resource_or_a_token_of_somebody_elses_bar_takes_up_nothing()
    {
        var game = Table();
        var flow = new ActionFlow(game);

        Assert.False(flow.ChooseByToken(Red, Resource.MoodToken));
        Assert.False(flow.CollectOne(Red, Resource.Food));
        Assert.Null(flow.AdvanceOffer(Red));
        Assert.Null(flow.AdvanceCosts(Red));
        Assert.Null(flow.Action);
    }

    [Fact]
    public void The_flow_drops_what_was_put_together_when_the_turn_moves_on()
    {
        var game = Table();
        var flow = new ActionFlow(game);
        flow.Choose(TurnAction.Advance);

        Assert.False(flow.Follow());
        Assert.Equal(TurnAction.Advance, flow.Action);

        game.EndTurn();
        Assert.True(flow.Follow());
        Assert.Null(flow.Action);
    }

    [Fact]
    public void An_action_that_breaks_off_half_way_leaves_nothing_behind()
    {
        var game = Table();
        var cards = new Held { Breaks = true };
        game.Cards = cards;
        var food = game.Amount(Blue, Resource.Food);
        var payment = new Dictionary<Resource, int> { [Resource.Food] = 2 };
        var lines = game.Log.Count;
        var told = 0;
        game.Changed += () => told++;

        // writing is paid for and taken, and then the drawing of its cards fails
        Assert.Throws<InvalidOperationException>(() => game.BuyAdvance(Advance.Writing, payment));

        Assert.Equal(1, told);
        Assert.Equal(food, game.Amount(Blue, Resource.Food));
        Assert.False(game.HasAdvance(Blue, Advance.Writing));
        Assert.Equal(0, game.ActionsTaken);
        Assert.Equal(lines, game.Log.Count);
        Assert.False(game.CanUndo);

        cards.Breaks = false;
        Assert.True(game.BuyAdvance(Advance.Writing, payment));
        Assert.True(game.HasAdvance(Blue, Advance.Writing));
        Assert.True(game.CanUndo);
    }

    [Fact]
    public void Taking_a_step_back_puts_back_the_line_it_added_to()
    {
        var game = Table();
        Assert.True(game.AddUnit(BlueCity, Blue, UnitType.Settler));
        Assert.True(game.AddUnit(BlueCity, Blue, UnitType.Settler));
        var settler = new Dictionary<UnitType, int> { [UnitType.Settler] = 1 };
        var targets = BlueCity.Neighbours()
            .Where(field => game.Contains(field) && game.CheckMove(BlueCity, field, settler) == TurnRefusal.None)
            .ToList();

        // two groups of one move action share one line of the history
        Assert.True(game.Move(BlueCity, targets[0], settler));
        var (lines, first) = (game.Log.Count, game.Log[^1].Text);
        Assert.True(game.Move(BlueCity, targets[1], settler));
        Assert.Equal(lines, game.Log.Count);
        Assert.NotEqual(first, game.Log[^1].Text);

        Assert.True(game.Undo());
        Assert.Equal((lines, first), (game.Log.Count, game.Log[^1].Text));
    }
}
