using CoC.Game;
using Microsoft.Extensions.Logging.Abstractions;

namespace CoC.Tests;

public sealed class CardStoreTests : IDisposable
{
    private const string Deck = """
        {
          "cards": [
            { "id": "zbiory", "kind": "Action", "name": "Wielkie Zbiory", "top": "Zbierz", "asAction": true },
            // written by hand, so a comment and a trailing comma are fine
            { "id": "ogrody", "kind": "Wonder", "name": "Wielkie Ogrody", "cost": { "Food": 3, "CultureToken": 2 } },
          ]
        }
        """;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "coc-cards-" + Guid.NewGuid().ToString("N"));
    private readonly CardStore _cards;

    public CardStoreTests() =>
        _cards = new CardStore(Path.Combine(_folder, "decks"), _folder, NullLogger<CardStore>.Instance);

    public void Dispose()
    {
        _cards.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    private void Write(string file, string json) => File.WriteAllText(Path.Combine(_folder, file), json);

    [Fact]
    public void A_card_written_into_the_files_is_in_the_hand()
    {
        Write("decks/deck.json", Deck);
        Write("hands/game.json", """{ "hands": { "Red": ["zbiory", "ogrody", "zbiory", "nic"] } }""");

        var hand = _cards.Hand("game", PlayerColor.Red);

        Assert.Equal(["Wielkie Zbiory", "Wielkie Ogrody", "Wielkie Zbiory", "Nieznana karta: nic"],
            hand.Select(card => card.Name));
        Assert.True(hand[0].AsAction);
        Assert.Equal(2, hand[1].Cost?[Resource.CultureToken]);
        Assert.Empty(_cards.Hand("game", PlayerColor.Blue));
        Assert.Empty(_cards.Hand("another", PlayerColor.Red));
    }

    [Fact]
    public void A_deck_changed_by_hand_is_read_again()
    {
        Write("decks/deck.json", Deck);
        Assert.Contains(_cards.Deck, card => card.Name == "Wielkie Zbiory");

        Write("decks/deck.json", Deck.Replace("Wielkie Zbiory", "Jeszcze Większe Zbiory"));

        Assert.Contains(_cards.Deck, card => card.Name == "Jeszcze Większe Zbiory");
        File.Delete(Path.Combine(_folder, "decks/deck.json"));
        Assert.Empty(_cards.Deck);
    }

    [Fact]
    public void The_cards_can_be_laid_back_as_they_were()
    {
        Write("decks/deck.json", Deck);
        var none = _cards.Snapshot("game")!;
        Write("hands/game.json", """{ "hands": { "Red": ["zbiory"] } }""");
        var one = _cards.Snapshot("game")!;
        Assert.True(_cards.Take("game", PlayerColor.Red, "ogrody"));
        Assert.Equal(2, _cards.Hand("game", PlayerColor.Red).Count);

        _cards.Restore("game", one);
        Assert.Single(_cards.Hand("game", PlayerColor.Red));

        _cards.Restore("game", none);
        Assert.Empty(_cards.Hand("game", PlayerColor.Red));
    }

    [Fact]
    public void A_hand_changed_by_the_game_or_by_somebody_else_is_read_again()
    {
        Write("decks/deck.json", Deck);
        Write("hands/game.json", """{ "hands": { "Red": ["zbiory"] } }""");
        Assert.Single(_cards.Hand("game", PlayerColor.Red));

        Assert.True(_cards.Take("game", PlayerColor.Red, "ogrody"));
        Assert.Equal(2, _cards.Hand("game", PlayerColor.Red).Count);

        Write("hands/game.json", """{ "hands": { "Red": [] } }""");
        Assert.Empty(_cards.Hand("game", PlayerColor.Red));
        _cards.Forget("game");
        Assert.Empty(_cards.Hand("game", PlayerColor.Red));
    }

    [Fact]
    public void Discarding_takes_one_copy_out_and_the_event_goes_once_seen_to()
    {
        Write("decks/deck.json", Deck);
        Write("hands/game.json", """{ "hands": { "Red": ["zbiory", "zbiory"] }, "event": "ogrody" }""");

        Assert.True(_cards.Discard("game", PlayerColor.Red, "zbiory"));
        Assert.Single(_cards.Hand("game", PlayerColor.Red));
        Assert.False(_cards.Discard("game", PlayerColor.Blue, "zbiory"));

        Assert.Equal("Wielkie Ogrody", _cards.Event("game")?.Name);
        Assert.True(_cards.SeeToEvent("game"));
        Assert.Null(_cards.Event("game"));
        Assert.False(_cards.SeeToEvent("game"));
    }

    [Fact]
    public void A_broken_file_is_said_to_be_so_and_left_alone()
    {
        Write("decks/deck.json", Deck);
        Write("hands/game.json", """{ "hands": { "Red": ["zbiory" }""");

        Assert.False(_cards.CanRead("game"));
        Assert.Empty(_cards.Hand("game", PlayerColor.Red));
        Assert.False(_cards.Discard("game", PlayerColor.Red, "zbiory"));
        Assert.Contains("zbiory", File.ReadAllText(Path.Combine(_folder, "hands/game.json")));
    }

    private sealed class First : Random
    {
        public override int Next(int maxValue) => 0;
    }

    [Fact]
    public void A_blank_card_has_its_number_for_a_name()
    {
        Write("decks/actions.json", """{ "cards": [ { "id": "A1", "kind": "Action" } ] }""");
        Write("hands/game.json", """{ "hands": { "Red": ["A1"] } }""");

        var card = Assert.Single(_cards.Hand("game", PlayerColor.Red));

        Assert.True(card.IsBlank);
        Assert.Equal("Karta A1", card.Title);
    }

    [Fact]
    public void A_card_is_drawn_from_those_nobody_has_had_and_then_from_those_no_hand_holds()
    {
        Write("decks/actions.json", """
            { "cards": [ { "id": "A1", "kind": "Action" }, { "id": "A2", "kind": "Action" },
                         { "id": "A3", "kind": "Action" } ] }
            """);
        Write("decks/objectives.json", """{ "cards": [ { "id": "O1", "kind": "Objective" } ] }""");
        Write("hands/game.json", """{ "hands": { "Red": ["A1"] } }""");

        Assert.Equal("A2", _cards.Draw("game", PlayerColor.Blue, CardKind.Action, ["A1"], new First())?.Id);
        Assert.Equal("O1", _cards.Draw("game", PlayerColor.Blue, CardKind.Objective, [], new First())?.Id);
        Assert.True(_cards.Discard("game", PlayerColor.Blue, "A2"));
        Assert.Equal(["A3"], _cards.Pile("game", CardKind.Action, ["A1"]).Select(card => card.Id));
        Assert.Equal("A3", _cards.Draw("game", PlayerColor.Red, CardKind.Action, ["A1"], new First())?.Id);

        // all had: what was let go comes back, what is held does not
        Assert.Equal("A2", _cards.Draw("game", PlayerColor.Red, CardKind.Action, ["A1", "A3"], new First())?.Id);
        Assert.Null(_cards.Draw("game", PlayerColor.Red, CardKind.Action, ["A1", "A2", "A3"], new First()));
        Assert.Equal(["A1", "A3", "A2"], _cards.Hand("game", PlayerColor.Red).Select(card => card.Id));
    }

    [Fact]
    public void A_game_draws_into_its_own_hands()
    {
        Write("decks/actions.json", """{ "cards": [ { "id": "A1", "kind": "Action" } ] }""");
        var source = _cards.For("game");

        Assert.Equal("A1", source.Draw(PlayerColor.Red, CardKind.Action, [])?.Id);

        Assert.Equal("A1", Assert.Single(source.Hand(PlayerColor.Red)).Id);
        Assert.Null(source.Draw(PlayerColor.Blue, CardKind.Objective, []));
    }

    // the files of the project, found from the folder the tests run in
    private static string Decks()
    {
        var at = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(at.FullName, "CoC.sln")))
        {
            at = at.Parent!;
        }

        return Path.Combine(at.FullName, "src", "CoC.Web", "Decks");
    }

    [Fact]
    public void An_event_is_drawn_onto_the_table_and_one_that_is_kept_is_an_action_card()
    {
        Write("decks/deck.json", """
            { "cards": [ { "id": "E1", "kind": "Event", "name": "Wielki Artysta", "top": "-", "keepable": true } ] }
            """);

        var drawn = _cards.Draw("game", PlayerColor.Red, CardKind.Event, [], new Random(1));

        Assert.True(drawn?.Keepable);
        Assert.Equal("Wielki Artysta", _cards.Event("game")?.Name);
        Assert.Empty(_cards.Hand("game", PlayerColor.Red));

        Assert.True(_cards.KeepEvent("game", PlayerColor.Blue));

        Assert.Null(_cards.Event("game"));
        Assert.Equal(CardKind.Action, Assert.Single(_cards.Hand("game", PlayerColor.Blue)).Kind);
    }

    [Fact]
    public void The_decks_of_the_game_are_whole()
    {
        using var store = new CardStore(Decks(), _folder, NullLogger<CardStore>.Instance);

        var deck = store.Deck;

        Assert.Equal(Enumerable.Range(1, 42).Select(i => $"A{i}"),
            deck.Where(card => card.Kind == CardKind.Action).Select(card => card.Id));
        Assert.Equal(Enumerable.Range(1, 38).Select(i => $"O{i}"),
            deck.Where(card => card.Kind == CardKind.Objective).Select(card => card.Id));
        Assert.All(deck, card => Assert.Equal(card.IsBlank, card.Top is null));
        // each part under its own name, and the number only where the hint shows it
        Assert.All(deck, card => Assert.Equal(card.Bottom is null, card.BottomName is null));
        Assert.DoesNotContain(deck, card => !card.IsBlank && card.Name.Contains(card.Id));
        // the app settles by itself every objective whose text is known
        Assert.All(deck.Where(card => !card.IsBlank && card.Kind == CardKind.Objective),
            card => Assert.True(card.Goal is not null && card.BottomGoal is not null, card.Id));
        // every mark is read, and the combat value is its sign
        var plain = deck.SelectMany(card => new[] { card.Top, card.Bottom })
            .OfType<string>()
            .SelectMany(CardMarkup.Read)
            .SelectMany(piece => new[] { piece.Before, piece.Mark == CardMark.Plain ? piece.Text : "", piece.After });
        Assert.DoesNotContain(plain, run => run.IndexOfAny(['*', '{', '}']) >= 0 || run.Contains("CV"));
    }

    [Fact]
    public void Who_can_use_a_tactic_is_told_apart_from_its_text()
    {
        Assert.Equal(("(Armia/Statek)", "Dodaj 1 **Kość**."), CardMarkup.SplitUsers("(**Armia**/**Statek**) Dodaj 1 **Kość**."));
        Assert.Equal((null, "(w tym {Barbarians}) **Armia**"), CardMarkup.SplitUsers("(w tym {Barbarians}) **Armia**"));
    }

    [Fact]
    public void A_condition_a_text_opens_with_is_set_apart_from_its_keywords()
    {
        Assert.Equal(
        [
            new CardPiece(CardMark.Condition, "Po odkryciu, jako Obrońca:"),
            new(CardMark.Plain, " dodaj "),
            new(CardMark.Keyword, "Kość"),
            new(CardMark.Plain, "."),
        ], CardMarkup.Read("**Po odkryciu**, jako **Obrońca**: dodaj **Kość**."));
        Assert.Equal(CardMark.Condition, CardMarkup.Read("Jako **Atakujący**: dodaj.")[0].Mark);
        Assert.Equal(CardMark.Condition, CardMarkup.Read("**Natychmiast**: dodaj.")[0].Mark);
        Assert.Equal(new(CardMark.Condition, "Faza Podsumowania:"), CardMarkup.Read("**Faza Podsumowania**: dodaj.")[0]);
        Assert.Equal(new(CardMark.Condition, "Po wygraniu Bitwy:"), CardMarkup.Read("Po wygraniu **Bitwy**: dodaj.")[0]);
        // a sign named in the condition stands as a sign, with what touches it
        Assert.Equal(new(CardMark.Icon, "Wonder", After: ":"), CardMarkup.Read("Po **Wzniesieniu** tego {Wonder}: dobierz.")[1]);
        Assert.Equal(CardMark.Plain, CardMarkup.Read("Po Bitwie dodaj. Potem: nic.")[0].Mark);
    }

    [Theory]
    [InlineData("**Jako Akcja**: dodaj.", "Jako Akcja:")]
    [InlineData("**Jako Darmowa Akcja**: dodaj.", "Jako Darmowa Akcja:")]
    [InlineData("**Dodatkowa Akcja**: dodaj.", "Dodatkowa Akcja:")]
    public void The_kind_of_action_a_text_opens_with_is_set_apart(string text, string kind) =>
        Assert.Equal([new CardPiece(CardMark.ActionKind, kind), new(CardMark.Plain, " dodaj.")], CardMarkup.Read(text));

    [Fact]
    public void What_it_takes_to_play_a_card_is_told_apart_from_what_it_does()
    {
        Assert.Equal(("Zapłać 1 {CultureToken}, aby zagrać.", "Możesz **budować**."),
            CardMarkup.SplitTerms("Zapłać 1 {CultureToken}, aby zagrać: Możesz **budować**."));
        Assert.Equal(("Zagraj w swojej **Turze** po **Bitwie** (w tym {Barbarians}).", "Popraw **Nastrój**."),
            CardMarkup.SplitTerms("Zagraj w swojej **Turze** po **Bitwie** (w tym {Barbarians}): Popraw **Nastrój**."));
        Assert.Equal((null, "Możesz zapłacić 1 {Food}."), CardMarkup.SplitTerms("Możesz zapłacić 1 {Food}."));
    }

    [Fact]
    public void The_line_of_an_event_that_has_a_color_of_its_own_is_told_apart()
    {
        Assert.Equal(("*Irygacja*: Gracze ignorują.", Advance.Irrigation, "Tracisz 1 {Food}."),
            CardMarkup.SplitBand("*Irygacja*: Gracze ignorują.\nTracisz 1 {Food}."));
        Assert.Equal(("*Higiena*: Gracze ignorują.", Advance.Sanitation, null),
            CardMarkup.SplitBand("*Higiena*: Gracze ignorują."));
        Assert.Equal(("Możesz zapłacić 1 {CultureToken}, aby zatrzymać tę kartę.", null, "Zagraj ją."),
            CardMarkup.SplitBand("Możesz zapłacić 1 {CultureToken}, aby zatrzymać tę kartę.\nZagraj ją."));
        Assert.Equal((null, null, "Możesz zapłacić 1 {Food}.\n*Irygacja*: za późno"),
            CardMarkup.SplitBand("Możesz zapłacić 1 {Food}.\n*Irygacja*: za późno"));
    }

    [Fact]
    public void An_icon_leaves_a_line_end_to_the_text_around_it()
    {
        Assert.Equal(
        [
            new(CardMark.Plain, "tak:\n"),
            new CardPiece(CardMark.Icon, CardMarkup.Wonder, "", "."),
            new(CardMark.Plain, "\nPo rzucie."),
        ], CardMarkup.Read("tak:\n{Wonder}.\nPo rzucie.", openings: false));
    }

    [Fact]
    public void A_card_text_is_read_into_its_marks()
    {
        var pieces = CardMarkup.Read("Zyskaj 2 {Ideas} za {Ship} **Statek** i *Handlarz*, +1{CV} {nic}.");

        Assert.Equal(
        [
            new(CardMark.Plain, "Zyskaj "),
            new(CardMark.Icon, "Ideas", "2\u00a0"),
            new(CardMark.Plain, " za "),
            new(CardMark.Icon, "Ship"),
            new(CardMark.Plain, " "),
            new(CardMark.Keyword, "Statek"),
            new(CardMark.Plain, " i "),
            new(CardMark.Name, "Handlarz"),
            new(CardMark.Plain, ", "),
            new(CardMark.Icon, CardMarkup.CombatValue, "+1"),
            new CardPiece(CardMark.Plain, " {nic}."),
        ], pieces);
        // an icon keeps to the brackets around it
        Assert.Equal(
        [
            new(CardMark.Plain, "(w tym "),
            new CardPiece(CardMark.Icon, CardMarkup.Barbarians, "(", ")."),
        ], CardMarkup.Read("(w tym ({Barbarians})."));
    }

    [Fact]
    public void The_hands_follow_the_game_to_a_new_name_and_are_forgotten_with_it()
    {
        Write("decks/deck.json", Deck);
        Write("hands/game.json", """{ "hands": { "Red": ["ogrody"] } }""");

        _cards.Copy("game", "copy");
        _cards.Forget("game");

        Assert.Empty(_cards.Hand("game", PlayerColor.Red));
        Assert.Single(_cards.Hand("copy", PlayerColor.Red));
    }
}
