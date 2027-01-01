using CoC.Game;

namespace CoC.Tests;

public class CardPlayTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;

    private static readonly HexCoord BlueCity = new(1, 2);
    private static readonly HexCoord SecondCity = new(1, 4);
    private static readonly HexCoord RedCity = new(7, 2);
    private static readonly HexCoord East = new(2, 2);
    private static readonly HexCoord FurtherEast = new(3, 2);

    private static readonly Card General = new("A6", CardKind.Action, "Bohaterski Generał")
    {
        Effect = CardEffect.HeroicGeneral,
        Battle = BattleCard.HighMorale,
    };

    private static readonly Card Development = new("A17", CardKind.Action, "Rozwój Miasta")
    {
        AsAction = true,
        Cost = new() { [Resource.CultureToken] = 1 },
        Effect = CardEffect.CityDevelopment,
        Battle = BattleCard.TacticalRetreat,
    };

    private static readonly Card Synergy = new("A42", CardKind.Action, "Synergia Pomysłów")
    {
        AsAction = true,
        Effect = CardEffect.IdeaSynergy,
        Battle = BattleCard.Flanking,
    };

    private static readonly Card Growth = new("A10", CardKind.Action, "Gwałtowny Rozwój")
    {
        Effect = CardEffect.AcademyIdeas,
        Battle = BattleCard.TacticalManeuver,
    };

    private static readonly Card Militia = new("A37", CardKind.Action, "Milicja")
    {
        Cost = new() { [Resource.CultureToken] = 1 },
        Effect = CardEffect.Militia,
        Battle = BattleCard.WedgeFormation,
    };

    [Fact]
    public void A_militia_puts_a_free_infantry_in_a_city_without_an_action_or_activating_it()
    {
        var game = Table();
        game.ChangeAmount(Blue, Resource.CultureToken, -game.Amount(Blue, Resource.CultureToken));
        Assert.Equal(TurnRefusal.CannotAfford, game.CheckPlayCard(Militia));
        game.ChangeAmount(Blue, Resource.CultureToken, 1);
        var before = Infantry(game, BlueCity, Blue);
        var actions = game.ActionsTaken;

        Assert.True(game.PlayMilitia(Militia, BlueCity));

        Assert.Equal(before + 1, Infantry(game, BlueCity, Blue));
        Assert.Equal(actions, game.ActionsTaken);
        Assert.Equal(0, game.TimesActivated(BlueCity));
        Assert.Equal(0, game.Amount(Blue, Resource.CultureToken));
        Assert.Empty(game.InHand(Blue, [Militia]));
        Assert.Contains(game.Log, entry => entry.Text.StartsWith("Karta *Milicja*: stawia darmową {Infantry}"));
    }

    [Fact]
    public void A_wedge_is_worth_one_for_every_military_unit_it_is_driven_into()
    {
        var game = Skirmish(2, 2);
        Learn(game, Red, Advance.Tactics);
        Assert.Equal(TurnRefusal.AttackerOnly, game.CheckPlayInBattle(Militia, false));

        Assert.True(game.PlayInBattle(Militia, attacker: true));

        Assert.Equal(2, game.Battle!.Attacker.CardValue);
    }

    // the infantry's six, thrown every time
    private sealed class Sixes : Random
    {
        public override int Next(int minValue, int maxValue) => 10;
    }

    // a deck that never runs out and remembers who drew what
    private sealed class Endless : ICardSource
    {
        public bool Discard(PlayerColor color, string id) => true;

        public List<(PlayerColor Color, CardKind Kind)> Drawn { get; } = [];

        public IReadOnlyList<Card> Hand(PlayerColor color) => [];

        public Card? Draw(PlayerColor color, CardKind kind, IReadOnlyCollection<string> held)
        {
            Drawn.Add((color, kind));
            return new Card($"{kind}{Drawn.Count}", kind);
        }
    }

    [Fact]
    public void A_card_drawn_by_hand_is_written_down_by_its_kind()
    {
        var game = Table();
        var deck = new Endless();
        game.Cards = deck;

        Assert.True(game.DrawByHand(Blue, CardKind.Wonder));

        Assert.Equal([(Blue, CardKind.Wonder)], deck.Drawn);
        Assert.Equal("Dobiera kartę cudu", game.Log[^1].Text);
        Assert.False(game.CanUndo);
    }

    [Theory]
    [InlineData(CardKind.Action)]
    [InlineData(CardKind.Event)]
    public void Nothing_is_taken_back_past_a_card_put_away(CardKind kind)
    {
        var game = Table();
        game.Cards = new Endless();
        game.ChangeAmount(Blue, Resource.Food, 2 - game.Amount(Blue, Resource.Food));
        Assert.True(game.BuyAdvance(Advance.Storage, Paying(Resource.Food, 2)));
        Assert.True(game.CanUndo);

        if (kind == CardKind.Event)
        {
            game.Turn.EventDue = Blue;
            game.SkipEvent(new Card("E1", kind, "Wydarzenie"));
            Assert.Null(game.EventDue);
        }
        else
        {
            Assert.True(game.DiscardByHand(Blue, new Card("A1", kind, "Karta")));
        }

        Assert.False(game.CanUndo);
    }

    [Fact]
    public void Writing_draws_both_cards_at_once_and_there_is_no_way_back()
    {
        var game = Table();
        var deck = new Endless();
        game.Cards = deck;
        game.ChangeAmount(Blue, Resource.Food, 2 - game.Amount(Blue, Resource.Food));

        Assert.True(game.BuyAdvance(Advance.Writing, Paying(Resource.Food, 2)));

        Assert.Equal([(Blue, CardKind.Action), (Blue, CardKind.Objective)], deck.Drawn);
        Assert.False(game.CanUndo);
        Assert.Contains(game.Log, entry => entry.Text == "Pismo: dobiera kartę akcji, dobiera kartę celu");
    }

    [Fact]
    public void Without_a_deck_writing_only_says_what_to_draw()
    {
        var game = Table();
        game.ChangeAmount(Blue, Resource.Food, 2 - game.Amount(Blue, Resource.Food));

        Assert.True(game.BuyAdvance(Advance.Writing, Paying(Resource.Food, 2)));

        Assert.True(game.CanUndo);
        Assert.Contains(game.Log, entry => entry.Text == "Pismo: dobierz kartę akcji i kartę celu");
    }

    [Fact]
    public void Every_player_is_dealt_a_card_of_each_kind_as_the_game_starts()
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        var deck = new Endless();
        game.Cards = deck;

        Assert.True(AcceptWithInfantry(game));

        Assert.Equal(2, deck.Drawn.Count(card => card.Color == Blue));
        Assert.Equal(2, deck.Drawn.Count(card => card.Kind == CardKind.Objective));
        Assert.Equal(4, deck.Drawn.Count);
    }

    [Fact]
    public void The_summary_deals_once_the_free_advances_are_taken()
    {
        var game = Table();
        var deck = new Endless();
        game.Cards = deck;
        for (var turn = 0; turn < 6; turn++)
        {
            Assert.True(game.EndTurn());
        }

        Assert.Equal(SummaryStep.FreeAdvance, game.Step);
        Assert.True(game.TakeFreeAdvance(Advance.Storage));
        Assert.Empty(deck.Drawn);

        Assert.True(game.TakeFreeAdvance(Advance.Storage));

        Assert.Equal(4, deck.Drawn.Count);
        Assert.False(game.CanUndo);
    }

    // Blue to move, with tactics, a second settlement and nothing around its city
    private static GameState Table()
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        Assert.True(AcceptWithInfantry(game));
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        Learn(game, Blue, Advance.Tactics);
        Assert.True(game.RemoveUnit(BlueCity, Blue, UnitType.Settler));
        Assert.True(game.RemoveUnit(BlueCity, Blue, UnitType.Infantry));
        Assert.True(game.ToggleCityElement(SecondCity, CityElement.Settlement, Blue));
        return game;
    }

    private static void Learn(GameState game, PlayerColor color, Advance advance) =>
        Assert.True(game.ToggleAdvance(color, advance), $"{advance} was refused");

    private static void Put(GameState game, HexCoord field, PlayerColor color, int infantry)
    {
        for (var i = 0; i < infantry; i++)
        {
            Assert.True(game.AddUnit(field, color, UnitType.Infantry));
        }
    }

    private static Dictionary<Resource, int> Paying(Resource resource, int amount) => new() { [resource] = amount };

    private static int Infantry(GameState game, HexCoord field, PlayerColor color) =>
        game[field].Units.GetValueOrDefault((color, UnitType.Infantry));

    // Blue's infantry attacks Red's on the field east of Blue's city
    private static GameState Skirmish(int attackers, int defenders)
    {
        var game = Table();
        Put(game, BlueCity, Blue, attackers);
        Put(game, East, Red, defenders);
        Assert.True(game.Move(BlueCity, East, new Dictionary<UnitType, int> { [UnitType.Infantry] = attackers }));
        return game;
    }

    [Fact]
    public void A_card_played_leaves_the_hand_once_and_comes_back_with_the_move_taken_back()
    {
        var game = Table();
        Card[] drawn = [Development, Growth, Development];

        Assert.True(game.Build(BlueCity, CityElement.Fortress, Paying(Resource.CultureToken, 1), card: Development));

        Assert.Equal(["A10", "A17"], game.InHand(Blue, drawn).Select(card => card.Id));
        Assert.Equal(3, game.InHand(Red, drawn).Count);
        Assert.True(game.Undo());
        Assert.Equal(3, game.InHand(Blue, drawn).Count);
    }

    [Fact]
    public void A_city_development_builds_for_a_culture_token_and_no_resources()
    {
        var game = Table();
        var culture = game.Amount(Blue, Resource.CultureToken);
        var food = game.Amount(Blue, Resource.Food);

        Assert.True(game.Build(BlueCity, CityElement.Fortress, Paying(Resource.CultureToken, 1), card: Development));

        Assert.True(game[BlueCity].CityElements.ContainsKey(CityElement.Fortress));
        Assert.Equal(culture - 1, game.Amount(Blue, Resource.CultureToken));
        Assert.Equal(food, game.Amount(Blue, Resource.Food));
        Assert.Equal(1, game.ActionsTaken);
    }

    [Fact]
    public void A_synergy_takes_no_cube_and_gives_two_ideas()
    {
        var game = Table();
        game.ChangeAmount(Blue, Resource.Food, 2 - game.Amount(Blue, Resource.Food));
        var ideas = game.Amount(Blue, Resource.Ideas);
        var cubes = game.EventCubesLeft(Blue);

        Assert.True(game.BuyAdvance(Advance.Storage, Paying(Resource.Food, 2), card: Synergy));

        Assert.True(game.HasAdvance(Blue, Advance.Storage));
        Assert.Equal(cubes, game.EventCubesLeft(Blue));
        Assert.Equal(ideas + 2, game.Amount(Blue, Resource.Ideas));
        Assert.Equal(1, game.ActionsTaken);
        Assert.Empty(game.InHand(Blue, [Synergy]));
    }

    [Fact]
    public void Academies_give_ideas_for_no_action()
    {
        var game = Table();
        Assert.Equal(TurnRefusal.NoAcademy, game.CheckPlayCard(Growth));

        Learn(game, Blue, Advance.Writing);
        Assert.True(game.ToggleCityElement(BlueCity, CityElement.Academy, Blue));
        var ideas = game.Amount(Blue, Resource.Ideas);

        Assert.True(game.PlayAcademyIdeas(Growth));

        Assert.Equal(ideas + 1, game.Amount(Blue, Resource.Ideas));
        Assert.Equal(0, game.ActionsTaken);
    }

    [Fact]
    public void A_heroic_general_waits_for_a_victory_and_then_calms_a_city_twice()
    {
        var game = Skirmish(2, 1);
        Assert.Equal(TurnRefusal.BattlePending, game.CheckPlayCard(General));
        Assert.True(game.ThrowDice(new Sixes()));
        Assert.True(game.WonBattle);
        Assert.True(game.SetMood(BlueCity, Mood.Angry));
        game.ChangeAmount(Blue, Resource.MoodToken, 1);
        var mood = game.Amount(Blue, Resource.MoodToken);

        Assert.True(game.PlayHeroicGeneral(General, BlueCity, BlueCity));

        Assert.Equal(Mood.Happy, game[BlueCity].Mood);
        Assert.Equal(mood - 1, game.Amount(Blue, Resource.MoodToken));
        Assert.Empty(game.InHand(Blue, [General]));
        Assert.True(game.Undo());
        Assert.Equal(Mood.Angry, game[BlueCity].Mood);
        Assert.Single(game.InHand(Blue, [General]));
    }

    [Fact]
    public void A_general_has_no_say_before_a_battle_is_won()
    {
        var game = Table();
        Assert.True(game.SetMood(BlueCity, Mood.Angry));

        Assert.Equal(TurnRefusal.NoVictory, game.CheckPlayCard(General));
        Assert.False(game.PlayHeroicGeneral(General, BlueCity));
    }

    [Fact]
    public void Morale_and_flanking_add_to_the_round_and_one_card_is_played_in_it()
    {
        var game = Skirmish(2, 2);

        Assert.True(game.PlayInBattle(Synergy, attacker: true));
        Assert.Equal(3, game.DiceCount(true));
        Assert.Equal(TurnRefusal.CardSpent, game.CheckPlayInBattle(General, true));
        Assert.Equal(TurnRefusal.CardsNeedTactics, game.CheckPlayInBattle(General, false));
        Learn(game, Red, Advance.Tactics);
        // learning by hand forgets the way back, and leaves the battle as it was
        Assert.Equal(TurnRefusal.AttackerOnly, game.CheckPlayInBattle(Synergy, false));
        Assert.True(game.PlayInBattle(General, attacker: false));

        Assert.Equal(2, game.Battle!.Defender.CardValue);
    }

    [Fact]
    public void A_retreating_army_leaves_the_field_and_the_battle_to_the_attacker()
    {
        var game = Skirmish(2, 2);
        Learn(game, Red, Advance.Tactics);
        Assert.Equal(TurnRefusal.DefenderOnly, game.CheckPlayInBattle(Development, true));
        Assert.Contains(FurtherEast, game.RetreatFields());
        Assert.DoesNotContain(RedCity, game.RetreatFields());
        Assert.False(game.PlayInBattle(Development, attacker: false));

        Assert.True(game.PlayInBattle(Development, attacker: false, FurtherEast));
        // the retreat waits for the cards to be revealed
        Assert.NotNull(game.Battle);
        Assert.True(game.SayReady());
        Assert.True(game.ThrowDice(new Sixes()));

        Assert.Null(game.Battle);
        Assert.True(game.WonBattle);
        Assert.Equal(2, Infantry(game, FurtherEast, Red));
        Assert.Equal(2, Infantry(game, East, Blue));
        Assert.Empty(game.InHand(Red, [Development]));
    }

    [Fact]
    public void A_retreat_onto_enemy_settlers_takes_them()
    {
        var game = Skirmish(2, 2);
        Learn(game, Red, Advance.Tactics);
        Assert.True(game.AddUnit(FurtherEast, Blue, UnitType.Settler));
        Assert.Contains(FurtherEast, game.RetreatFields());

        Assert.True(game.PlayInBattle(Development, attacker: false, FurtherEast));
        Assert.True(game.SayReady());
        Assert.True(game.ThrowDice(new Sixes()));

        Assert.Equal(2, Infantry(game, FurtherEast, Red));
        Assert.Equal(0, game[FurtherEast].Units.GetValueOrDefault((Blue, UnitType.Settler)));
    }

    [Fact]
    public void A_manoeuvre_that_costs_the_enemy_a_unit_is_worth_a_card()
    {
        var game = Skirmish(2, 1);

        Assert.True(game.PlayInBattle(Growth, attacker: true));
        Assert.Equal(1, game.Battle!.Attacker.CardValue);
        Assert.True(game.ThrowDice(new Sixes()));

        Assert.Contains(game.Log, entry => entry.Text == "Manewr Taktyczny: możesz dobrać kartę akcji");
    }
}
