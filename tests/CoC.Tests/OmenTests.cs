using CoC.Game;

namespace CoC.Tests;

/// <summary>The eclipse, the Trojan horse, the great commander, Cyrus, Viriatus and the aqueducts.</summary>
public class OmenTests
{
    private const PlayerColor Blue = PlayerColor.Blue;
    private const PlayerColor Red = PlayerColor.Red;

    private static readonly HexCoord BlueCity = new(1, 2);
    private static readonly HexCoord RedCity = new(7, 2);
    private static readonly HexCoord East = new(2, 2);
    private static readonly HexCoord FurtherEast = new(3, 2);

    // the faces of the die, by their place on it
    private const int Leader1 = 0;
    private const int Infantry6 = 10;

    private sealed class Dice(params int[] faces) : Random
    {
        private int _next;

        public override int Next(int minValue, int maxValue) => faces[Math.Min(_next++, faces.Length - 1)];
    }

    private static GameState Table(Civilization? civilization = null)
    {
        var game = new GameState(9, 5);
        foreach (var hex in game.Hexes)
        {
            game.Paint(hex.Coord, Terrain.Plain);
        }

        Assert.True(game.ToggleStartField(BlueCity, Blue));
        Assert.True(game.ToggleStartField(RedCity, Red));
        if (civilization is { } civ)
        {
            Assert.True(game.SetCivilization(Blue, civ));
        }

        Assert.True(AcceptWithInfantry(game));
        foreach (var hex in game.Hexes)
        {
            game.Reveal(hex.Coord);
        }

        Assert.True(game.ToggleAdvance(Blue, Advance.Tactics));
        Assert.True(game.RemoveUnit(BlueCity, Blue, UnitType.Settler));
        Assert.True(game.RemoveUnit(BlueCity, Blue, UnitType.Infantry));
        return game;
    }

    private static int Count(GameState game, HexCoord field, PlayerColor color) =>
        game[field].Units.GetValueOrDefault((color, UnitType.Infantry));

    private static void Happen(GameState game, EventEffect effect, int amount = 0)
    {
        game.Turn.EventDue = Blue;
        Assert.True(game.ResolveEvent(new Card($"E-{effect}", CardKind.Event, "Wydarzenie") { Happens = effect, Amount = amount }));
    }

    private static void Attack(GameState game, HexCoord to, int count) =>
        Assert.True(game.Move(BlueCity, to, new Dictionary<UnitType, int> { [UnitType.Infantry] = count }));

    private static GameState Skirmish(int attackers, int defenders, Action<GameState>? before = null)
    {
        var game = Table();
        Put(game, BlueCity, Blue, UnitType.Infantry, attackers);
        Put(game, East, Red, UnitType.Infantry, defenders);
        before?.Invoke(game);
        Attack(game, East, attackers);
        return game;
    }

    // a round: the throw, and whoever has to lose a unit says which
    private static void Round(GameState game, params int[] faces)
    {
        Assert.True(game.ThrowDice(new Dice(faces)));
        while (game.Battle is { Stage: BattleStage.Casualties })
        {
            var attacking = game.CanLose(true, UnitType.Infantry);
            Assert.True(game.Lose(attacking, UnitType.Infantry));
        }
    }

    [Fact]
    public void Under_the_eclipse_a_battle_lasts_one_round_and_the_attacker_draws_back()
    {
        var game = Skirmish(4, 4, before: g => Happen(g, EventEffect.Eclipse));
        Assert.Equal("E-Eclipse", game.Battle!.Eclipse);

        Round(game, Leader1);

        Assert.Null(game.Battle);
        Assert.Equal((4, 4), (Count(game, BlueCity, Blue), Count(game, East, Red)));
        var card = Assert.Single(game.Trophies);
        Assert.Equal((Red, "E-Eclipse", 1m), (card.Player, card.Id, card.Points));
        Assert.Empty(game.Omens);
    }

    [Fact]
    public void Who_wins_the_one_round_of_the_eclipse_keeps_the_card()
    {
        var game = Skirmish(4, 1, before: g => Happen(g, EventEffect.Eclipse));

        Round(game, Infantry6);

        Assert.Null(game.Battle);
        Assert.Equal(Blue, Assert.Single(game.Trophies).Player);
    }

    [Fact]
    public void The_eclipse_waits_for_two_armies()
    {
        var game = Table();
        Put(game, BlueCity, Blue, UnitType.Infantry, 2);
        Put(game, East, PlayerColor.Barbarians, UnitType.Infantry);
        Happen(game, EventEffect.Eclipse);

        Attack(game, East, 2);

        Assert.Null(game.Battle!.Eclipse);
        Assert.Contains("E-Eclipse", game.Omens);
        Assert.Contains("E-Eclipse", game.Held(_ => []));
    }

    [Fact]
    public void The_Trojan_horse_keeps_the_defender_from_a_card_in_the_first_round()
    {
        var game = Table();
        Assert.True(game.ToggleCityElement(FurtherEast, CityElement.Settlement, Red));
        Assert.True(game.ToggleAdvance(Red, Advance.Tactics));
        Put(game, East, Blue, UnitType.Infantry, 3);
        Put(game, FurtherEast, Red, UnitType.Infantry, 3);
        Set(game, Blue, Resource.CultureToken, 1);
        Set(game, Blue, Resource.Wood, 1);
        Happen(game, EventEffect.TrojanHorse);
        Assert.True(game.Move(East, FurtherEast, new Dictionary<UnitType, int> { [UnitType.Infantry] = 3 }));
        Assert.True(game.CanPlayCards(false));

        Assert.True(game.UseTrojanHorse());

        Assert.False(game.CanPlayCards(false));
        Assert.Equal((0, 0), (game.Amount(Blue, Resource.CultureToken), game.Amount(Blue, Resource.Wood)));
        Assert.Equal((Blue, "E-TrojanHorse"), (game.Trophies[0].Player, game.Trophies[0].Id));
        Assert.Empty(game.Omens);
    }

    [Fact]
    public void There_is_no_horse_against_an_army_in_the_open()
    {
        var game = Skirmish(2, 2, before: g => Happen(g, EventEffect.TrojanHorse));

        Assert.False(game.TrojanOffered);
    }

    [Fact]
    public void The_march_of_the_great_commander_fights_with_two_more()
    {
        var plain = Skirmish(2, 2);
        Round(plain, Leader1);
        var bare = plain.Battle!.Attacker.Last!.Value;

        var game = Table();
        Put(game, BlueCity, Blue, UnitType.Infantry, 2);
        Put(game, East, Red, UnitType.Infantry, 2);
        game.Turn.FreeMarch = true;
        Attack(game, East, 2);

        Assert.True(game.Battle!.Commander);
        Round(game, Leader1);
        Assert.Equal(bare + GameState.CommanderValue, game.Battle!.Attacker.Last!.Value);
        Assert.Equal(bare, game.Battle!.Defender.Last!.Value);
    }

    [Fact]
    public void Every_group_of_a_march_is_told_in_the_line_of_the_march()
    {
        var game = Table();
        var (first, second, third) = (new HexCoord(0, 0), new HexCoord(3, 0), new HexCoord(5, 0));
        Put(game, first, Blue, UnitType.Infantry);
        Put(game, second, Blue, UnitType.Infantry);
        Put(game, third, Blue, UnitType.Infantry);
        var one = new Dictionary<UnitType, int> { [UnitType.Infantry] = 1 };
        Assert.True(game.Move(first, new HexCoord(1, 0), one));
        Assert.True(game.EndMove());
        var walked = game.Log[^1].Text;

        game.Turn.FreeMarch = true;
        Assert.True(game.Move(second, new HexCoord(4, 0), one));
        var opened = game.Log[^1].Text;
        Assert.True(game.Move(third, new HexCoord(6, 0), one));

        Assert.Equal(walked, game.Log[^2].Text);
        Assert.StartsWith(opened + "; ", game.Log[^1].Text);
    }

    [Fact]
    public void Cyrus_may_trade_a_card_for_two_more()
    {
        var game = Table(Civilization.Persia);
        var place = Civilization.Persia.Leaders().ToList().FindIndex(l => l.Leader == Leader.Cyrus);
        Put(game, BlueCity, Blue, UnitType.Infantry, 2);
        Put(game, BlueCity, Blue, UnitType.Leader);
        game.Turn.Leaders[Blue] = [place];
        Put(game, East, Red, UnitType.Infantry, 2);
        Assert.True(game.Move(BlueCity, East,
            new Dictionary<UnitType, int> { [UnitType.Infantry] = 2, [UnitType.Leader] = 1 }));
        var card = new Card("A-1", CardKind.Action, "Karta") { Battle = BattleCard.PreparedDefense };

        // a card that does an attacker no good can still be set aside
        Assert.Equal(TurnRefusal.None, game.CheckStrategist(card, true));
        Assert.True(game.PlayStrategist(card, true));

        Assert.True(game.Battle!.Attacker.Strategy);
        Assert.Equal(TurnRefusal.CardSpent, game.CheckStrategist(card, true));
        Assert.Contains(game.Turn.Played, played => played.Id == "A-1");

        // set aside, it goes back to the hand like any card not yet revealed
        Assert.True(game.TakeBackCard(true));
        Assert.False(game.Battle!.Attacker.Strategy);
        Assert.DoesNotContain(game.Turn.Played, played => played.Id == "A-1");
        Assert.DoesNotContain(game.Log, entry => entry.Card == "A-1");
        Assert.Equal(TurnRefusal.None, game.CheckStrategist(card, true));
    }

    [Fact]
    public void Viriatus_plays_nothing_for_pirates()
    {
        var game = Table(Civilization.Celts);
        var place = Civilization.Celts.Leaders().ToList().FindIndex(l => l.Leader == Leader.Viriatus);
        Put(game, BlueCity, Blue, UnitType.Leader);
        game.Turn.Leaders[Blue] = [place];
        game[East].Terrain = Terrain.Water;
        game[FurtherEast].Terrain = Terrain.Water;
        Put(game, East, PlayerColor.Barbarians, UnitType.Ship);
        Put(game, FurtherEast, Red, UnitType.Ship);
        Assert.True(game.ToggleAdvance(Red, Advance.Tactics));
        Assert.True(game.EndTurn());

        Assert.True(game.Move(FurtherEast, East, new Dictionary<UnitType, int> { [UnitType.Ship] = 1 }));

        Assert.True(game.Battle?.Naval);
        Assert.Null(game.BarbariansAdvocate);
    }

    [Fact]
    public void Viriatus_plays_cards_for_the_barbarians_nearby()
    {
        var game = Table(Civilization.Celts);
        var place = Civilization.Celts.Leaders().ToList().FindIndex(l => l.Leader == Leader.Viriatus);
        // Viriatus stays at home, two fields from the fight Red has with the barbarians
        Put(game, BlueCity, Blue, UnitType.Leader);
        game.Turn.Leaders[Blue] = [place];
        Put(game, East, PlayerColor.Barbarians, UnitType.Infantry, 2);
        Put(game, FurtherEast, Red, UnitType.Infantry, 2);
        Assert.True(game.ToggleAdvance(Red, Advance.Tactics));
        Assert.True(game.EndTurn());
        Assert.True(game.Move(FurtherEast, East, new Dictionary<UnitType, int> { [UnitType.Infantry] = 2 }));
        var card = new Card("A-1", CardKind.Action, "Karta") { Battle = BattleCard.HighMorale };

        Assert.Equal(Blue, game.BarbariansAdvocate);
        Assert.Equal(TurnRefusal.None, game.CheckPlayInBattle(card, false));
        Assert.True(game.PlayInBattle(card, false));
        Assert.Contains(game.Turn.Played, played => played.Player == Blue && played.Id == "A-1");
    }

    [Fact]
    public void Aqueducts_keep_the_famine_away()
    {
        var game = Table(Civilization.Rome);
        Assert.True(game.ToggleAdvance(Blue, Advance.Engineering));
        Assert.True(game.Has(Blue, CivPower.Aqueducts));
        Set(game, Blue, Resource.Food, 2);
        Set(game, Red, Resource.Food, 2);

        Happen(game, EventEffect.Famine, 1);

        Assert.Equal(2, game.Amount(Blue, Resource.Food));
        Assert.Contains(game.Log, e => e.Text.Contains("Akwedukty chronią"));
    }
}
