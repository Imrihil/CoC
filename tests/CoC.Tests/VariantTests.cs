using System.Text.Json.Nodes;
using CoC.Game;

namespace CoC.Tests;

public class VariantTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;

    private static readonly HexCoord BlueCity = new(1, 2);
    private static readonly HexCoord SecondCity = new(4, 2);
    private static readonly HexCoord RedCity = new(7, 2);

    // the die shows the value, whatever it is thrown for
    private sealed class Die(int value) : Random
    {
        public override int Next(int minValue, int maxValue) => (value - 1) * 2;
    }

    // wonder cards and events, drawn in their order into the hands
    private sealed class Pile : ICardSource
    {
        private readonly Dictionary<PlayerColor, List<Card>> _hands = [];

        public List<CardKind> Drawn { get; } = [];

        public IReadOnlyList<Card> Deck { get; } =
        [
            .. new[] { Wonder.Gardens, Wonder.Statue }.Select(wonder => new Card($"W-{wonder}", CardKind.Wonder, $"{wonder}")
            {
                Raises = wonder,
                Cost = new() { [Resource.Ore] = 2, [Resource.Wood] = 2, [Resource.CultureToken] = 2 },
            }),
            new Card("E-1", CardKind.Event, "Wydarzenie") { Happens = EventEffect.Famine, Amount = 1 },
        ];

        public IReadOnlyList<Card> Hand(PlayerColor color) => _hands.GetValueOrDefault(color) ?? [];

        public Card? Draw(PlayerColor color, CardKind kind, IReadOnlyCollection<string> held)
        {
            Drawn.Add(kind);
            var card = Deck.FirstOrDefault(one => one.Kind == kind && !held.Contains(one.Id));
            if (card is not null)
            {
                Take(color, card.Id);
            }

            return card;
        }

        public bool Take(PlayerColor color, string id)
        {
            if (_hands.Values.Any(hand => hand.Any(card => card.Id == id)))
            {
                return false;
            }

            if (!_hands.TryGetValue(color, out var hand))
            {
                _hands[color] = hand = [];
            }

            hand.Add(Deck.Single(card => card.Id == id));
            return true;
        }
    }

    private static GameState Table(Variants variants, Civilization? blue = null)
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        if (blue is not null)
        {
            Assert.True(game.SetCivilization(Blue, blue));
        }

        game.SetVariants(variants);
        Assert.Equal(variants, game.Variants);
        Assert.True(game.AcceptMap());
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        return game;
    }

    private static void Round(GameState game)
    {
        Assert.True(game.EndTurn());
        Assert.True(game.EndTurn());
    }

    private static Advance FreeAdvance(GameState game) =>
        Enum.GetValues<Advance>().First(advance => game.CheckFreeAdvance(advance) == TurnRefusal.None);

    // one thing of the summary: an advance taken, an event let go, or a step left out
    private static void Summarize(GameState game)
    {
        if (game.SummaryHeld)
        {
            Assert.True(game.DismissEvent());
            Assert.True(game.ContinueSummary());
        }
        else if (game.InFreeAdvance)
        {
            Assert.True(game.TakeFreeAdvance(FreeAdvance(game)));
        }
        else if (game.Step == SummaryStep.FirstPlayer)
        {
            Assert.True(game.ChooseFirstPlayer(game.TurnOrder.First()));
        }
        else
        {
            Assert.True(game.SkipSummaryStep());
        }
    }

    // to the start of the round, or to the end of the game if that comes first
    private static void PlayTo(GameState game, int age, int round)
    {
        while (game.Stage != GameStage.Over && (game.Age, game.Round, game.Stage) != (age, round, GameStage.Turns))
        {
            if (game.Stage == GameStage.Summary)
            {
                Summarize(game);
            }
            else
            {
                Assert.True(game.EndTurn());
            }
        }
    }

    private static void Give(GameState game, PlayerColor color, Resource resource, int amount)
    {
        var by = amount - game.Amount(color, resource);
        if (by != 0)
        {
            Assert.True(game.ChangeAmount(color, resource, by));
        }
    }

    private static readonly RecruitOrder ALeader = new(new Dictionary<UnitType, int> { [UnitType.Leader] = 1 });

    private static readonly Dictionary<Resource, int> LeaderPrice =
        new() { [Resource.MoodToken] = 1, [Resource.CultureToken] = 1 };

    private static void GiveTokens(GameState game)
    {
        Give(game, Blue, Resource.MoodToken, 1);
        Give(game, Blue, Resource.CultureToken, 1);
    }

    [Fact]
    public void A_game_starts_with_no_variant_and_one_saved_before_them_had_leaders_by_lot()
    {
        var game = Table(new Variants());
        var saved = JsonNode.Parse(GameSave.Serialize(game))!.AsObject();
        Assert.True(saved.Remove("variants"));

        var old = GameSave.TryDeserialize(saved.ToJsonString());

        Assert.Equal(new Variants(), new GameState(9, 5).Variants);
        Assert.Equal(new Variants(RandomLeaders: true), old!.Variants);
    }

    [Fact]
    public void Variants_are_chosen_while_the_map_is_drawn_and_kept_with_the_game()
    {
        var all = new Variants(EventRule.Choice, GameLength.Short, true, true, true);
        var game = Table(all);

        var loaded = GameSave.TryDeserialize(GameSave.Serialize(game))!;

        Assert.Equal(all, loaded.Variants);
        Assert.Equal(game.LeadersOf(Red).Select(l => l.Leader), loaded.LeadersOf(Red).Select(l => l.Leader));
        Assert.False(game.SetVariants(new Variants()));
    }

    [Fact]
    public void A_leader_is_picked_where_leaders_are_not_drawn()
    {
        var game = Table(new Variants(), Civilization.Persia);
        GiveTokens(game);

        Assert.Equal(TurnRefusal.PickLeader, game.CheckRecruit(BlueCity, ALeader));
        Assert.True(game.Recruit(BlueCity, ALeader with { Leader = 2 }, LeaderPrice));

        Assert.Equal(2, game.CurrentLeader(Blue));
        Assert.Equal([0, 1], game.LeadersLeft(Blue));
        // nothing was drawn, so it can be taken back
        Assert.True(game.CanUndo);
    }

    [Fact]
    public void Xerxes_picked_takes_a_larger_army_with_him()
    {
        var game = Table(new Variants(), Civilization.Persia);
        var places = game.LeadersOf(Blue).Select(card => card.Leader).ToList();
        for (var i = 0; i < GameState.ArmyLimit; i++)
        {
            Assert.True(game.AddUnit(BlueCity, Blue, UnitType.Infantry));
        }

        GiveTokens(game);
        var xerxes = places.IndexOf(Leader.Xerxes);
        var other = places.FindIndex(leader => leader != Leader.Xerxes);

        Assert.Equal(TurnRefusal.ArmyFull, game.CheckRecruit(BlueCity, ALeader with { Leader = other }));
        Assert.Equal(TurnRefusal.None, game.CheckRecruit(BlueCity, ALeader with { Leader = xerxes }));
    }

    [Fact]
    public void The_short_game_has_a_settler_more_two_free_advances_and_four_ages()
    {
        var game = Table(new Variants(Length: GameLength.Short));
        Assert.Equal(2, game[BlueCity].Units[(Blue, UnitType.Settler)]);

        Round(game);
        Round(game);
        Round(game);
        Assert.Equal((GameStage.Summary, SummaryStep.FreeAdvance), (game.Stage, game.Step));
        Summarize(game);
        Summarize(game);
        Assert.Equal((SummaryStep.SecondAdvance, Blue), (game.Step, game.CurrentPlayer));

        var cubes = game.EventCubesLeft(Blue);
        Summarize(game);
        // the cube of the second one does not come off the event track
        Assert.Equal(cubes, game.EventCubesLeft(Blue));

        PlayTo(game, GameState.Ages, 1);
        Assert.Equal((GameStage.Over, GameState.ShortAges), (game.Stage, game.Age));
    }

    [Fact]
    public void A_high_enough_throw_ends_the_long_game_at_once()
    {
        var game = Table(new Variants(Length: GameLength.DieRoll));
        game.Lots = new Die(6);

        PlayTo(game, 8, 1);

        // the first throw is the one of the second round of the sixth age
        Assert.Equal((GameStage.Over, 6, 2), (game.Stage, game.Age, game.Round));
        Assert.Contains(game.Log, entry => entry.Text.StartsWith("Rzut na Zakończenie: 6"));
    }

    [Fact]
    public void Throws_too_low_leave_the_long_game_to_its_seventh_age()
    {
        var game = Table(new Variants(Length: GameLength.DieRoll));
        game.Lots = new Die(1);

        PlayTo(game, 7, 3);
        Assert.Equal((GameStage.Turns, 7, 3), (game.Stage, game.Age, game.Round));

        PlayTo(game, 8, 1);
        Assert.Equal((GameStage.Over, 7), (game.Stage, game.Age));
    }

    [Theory]
    [InlineData(6, 1, false)]
    [InlineData(6, 2, true)]
    public void A_wonder_raised_in_the_last_five_rounds_ends_the_game_with_its_round(int age, int round, bool ends)
    {
        var game = Table(new Variants(Length: GameLength.Wonder));
        PlayTo(game, age, round);
        game.Cards = new Pile();
        var gardens = game.Cards.Deck[0];
        Assert.True(game.ToggleCityElement(SecondCity, CityElement.Settlement, Blue));
        Assert.True(game.Cards.Take(Blue, gardens.Id));
        foreach (var advance in (Advance[])[Advances.WonderBuilding, Wonder.Gardens.Requirement()])
        {
            foreach (var needed in (Advance[])[advance.Group().Top(), advance])
            {
                if (!game.HasAdvance(Blue, needed))
                {
                    Assert.True(game.ToggleAdvance(Blue, needed));
                }
            }
        }

        foreach (var resource in (Resource[])[Resource.Ore, Resource.Wood, Resource.CultureToken])
        {
            Give(game, Blue, resource, 2);
        }

        var price = game.WonderPrice(BlueCity, gardens).Suggest(r => game.Amount(Blue, r))!;
        Assert.True(game.BuildWonder(BlueCity, gardens, price));
        // the others still have their turn of the round
        Assert.True(game.EndTurn());
        Assert.Equal(GameStage.Turns, game.Stage);
        Assert.True(game.EndTurn());

        Assert.Equal(ends, game.Stage == GameStage.Over);
    }

    [Fact]
    public void With_no_events_only_the_sign_of_the_card_counts()
    {
        var game = Table(new Variants(Events: EventRule.SignOnly));
        game.Cards = new Pile();
        game.Turn.EventDue = Blue;

        Assert.False(game.CanResolveEvent(game.Cards.Deck[^1]));
        Assert.False(game.CanKeepEvent(Blue));
    }

    [Fact]
    public void With_events_by_choice_the_drawer_decides_before_the_card_is_seen()
    {
        var game = Table(new Variants(Events: EventRule.Choice));
        var pile = new Pile();
        game.Cards = pile;
        Give(game, Blue, Resource.Food, 2);
        Give(game, Blue, Resource.Ideas, 4);
        for (var cube = 0; cube < GameState.EventCubes; cube++)
        {
            var advance = Enum.GetValues<Advance>().First(one => game.CheckBuyAdvance(one) == TurnRefusal.None);
            var price = game.PriceOf(advance).Suggest(r => game.Amount(Blue, r))!;
            Assert.True(game.BuyAdvance(advance, price), $"{advance} was refused");
        }

        Assert.True(game.AwaitsEventChoice);
        Assert.DoesNotContain(CardKind.Event, pile.Drawn);

        Assert.True(game.DrawEventCard(signOnly: true));
        Assert.Contains(CardKind.Event, pile.Drawn);
        Assert.False(game.AwaitsEventChoice);
        Assert.True(game.SignOnly);
    }

    [Fact]
    public void A_shared_wonder_lies_on_the_table_for_anybody_to_raise()
    {
        var game = Table(new Variants(SharedWonders: true));
        var pile = new Pile();
        game.Cards = pile;

        Assert.True(game.DrawByHand(Red, CardKind.Wonder));

        var card = Assert.Single(game.SharedWonders);
        Assert.Empty(game.InHand(Red, pile.Hand(Red)));
        // Blue's turn, and Red's card is as good as theirs
        Assert.Contains(game.WonderCards(), one => one.Id == card.Id);

        Assert.True(game.ToggleCityElement(SecondCity, CityElement.Settlement, Blue));
        foreach (var advance in (Advance[])[Advances.WonderBuilding, card.Raises!.Value.Requirement()])
        {
            foreach (var needed in (Advance[])[advance.Group().Top(), advance])
            {
                if (!game.HasAdvance(Blue, needed))
                {
                    Assert.True(game.ToggleAdvance(Blue, needed));
                }
            }
        }

        foreach (var resource in (Resource[])[Resource.Ore, Resource.Wood, Resource.CultureToken])
        {
            Give(game, Blue, resource, 2);
        }

        var price = game.WonderPrice(BlueCity, card).Suggest(r => game.Amount(Blue, r))!;
        Assert.True(game.BuildWonder(BlueCity, card, price));

        Assert.Empty(game.SharedWonders);
        Assert.Empty(game.InHand(Red, pile.Hand(Red)));
    }

    [Fact]
    public void Alternative_history_deals_three_leaders_of_any_civilization_to_everybody()
    {
        var game = Table(new Variants(AlternativeHistory: true));

        var blue = game.LeadersOf(Blue).Select(card => card.Leader).ToList();
        var red = game.LeadersOf(Red).Select(card => card.Leader).ToList();
        Assert.Equal((3, 3), (blue.Count, red.Count));
        Assert.Empty(blue.Intersect(red));

        // no civilization is needed for them
        GiveTokens(game);
        Assert.True(game.Recruit(BlueCity, ALeader with { Leader = 1 }, LeaderPrice));
        Assert.Equal(blue[1], game.LeaderOnMap(Blue));
    }
}
