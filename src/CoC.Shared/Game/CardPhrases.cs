using System.Text.RegularExpressions;

namespace CoC.Game;

/// <summary>
/// The words by which the parts of a card's text are told apart, and the few the app adds to a card itself. Nothing
/// else reads a card's words, so the decks in another language need another set of these and no more.
/// </summary>
public sealed partial class CardPhrases
{
    /// <summary>A tactic's opening that says who can use it; the first group is what is in the brackets.</summary>
    public required Regex Users { get; init; }

    /// <summary>What it takes to play an action card; the first group is the sentence.</summary>
    public required Regex Terms { get; init; }

    /// <summary>The kind of action a card opens with.</summary>
    public required Regex ActionKind { get; init; }

    /// <summary>When a part of a card can be used.</summary>
    public required Regex Condition { get; init; }

    /// <summary>Whether the line offers to keep an event card for a price.</summary>
    public required Func<string, bool> OffersKeeping { get; init; }

    /// <summary>The words by which a text says itself that it is an action.</summary>
    public required string ActionWords { get; init; }

    /// <summary>What is put before the text of an action card that does not say so.</summary>
    public required string AsAction { get; init; }

    /// <summary>What a great person kept as a card says over the list of what it does.</summary>
    public required string InOrder { get; init; }

    public static CardPhrases Polish { get; } = new()
    {
        Users = PolishUsers(),
        Terms = PolishTerms(),
        ActionKind = PolishActionKind(),
        Condition = PolishCondition(),
        OffersKeeping = line => line.StartsWith("Możesz zapłacić", StringComparison.Ordinal)
                                && line.Contains("zatrzymać tę kartę", StringComparison.Ordinal),
        ActionWords = "Jako Akcj",
        AsAction = "**Jako Akcja**: ",
        InOrder = "w podanej kolejności:",
    };

    public static CardPhrases InEnglish { get; } = new()
    {
        Users = EnglishUsers(),
        Terms = EnglishTerms(),
        ActionKind = EnglishActionKind(),
        Condition = EnglishCondition(),
        OffersKeeping = line => line.StartsWith("You may pay", StringComparison.Ordinal)
                                && line.Contains("keep this card", StringComparison.Ordinal),
        ActionWords = "As an Action",
        AsAction = "**As an Action**: ",
        InOrder = "in the order given:",
    };

    /// <summary>Those of the language the cards are read in.</summary>
    public static CardPhrases Current => English ? InEnglish : Polish;

    [GeneratedRegex(@"^(\((?:\*\*(?:Army|Ship|Fortress)\*\*/?)+\))\s*")]
    private static partial Regex EnglishUsers();

    [GeneratedRegex(@"^(Pay [^:.]*? to play|Play (?:in|on|this card) [^:.]*|After declaring [^:.]*)[:.]\s*")]
    private static partial Regex EnglishTerms();

    // "As an Action:", "As a Free Action:", "Free Action:"
    [GeneratedRegex(@"^(?:\*\*)?(?:As (?:an? )?(?:\*\*)?(?:Free )?|Free )Action(?:\*\*)?(?::|(?= \*[^*:]+\*:))")]
    private static partial Regex EnglishActionKind();

    // "Status Phase:", "Immediately:", "After …:", "As the Attacker:", with whatever of it is marked as keywords
    [GeneratedRegex(@"^(?:\*\*)?(?:Immediately|Status Phase|After [^:.]*?|Combat Roll|If (?:defending|attacking)[^:.]*?|If you (?:defend|attack) [^:.]*?|As (?:the )?(?:\*\*)?(?:Attacker|Defender))(?:\*\*)?" +
        @"(?:, as (?:the )?(?:\*\*)?(?:Attacker|Defender)(?:\*\*)?)?:")]
    private static partial Regex EnglishCondition();

    [GeneratedRegex(@"^(\((?:\*\*(?:Armia|Statek|Forteca)\*\*/?)+\))\s*")]
    private static partial Regex PolishUsers();

    [GeneratedRegex(@"^(Zapłać [^:.]*?, aby zagrać|Zagraj (?:w|tę) [^:.]*|Po zadeklarowaniu [^:.]*)[:.]\s*")]
    private static partial Regex PolishTerms();

    // "Jako Akcja:", "Jako Darmowa Akcja:", "Dodatkowa Akcja:"
    [GeneratedRegex(@"^(?:\*\*)?(?:Jako (?:\*\*)?(?:Darmowa )?|(?:Darmowa|Dodatkowa) )Akcja(?:\*\*)?(?::|(?= \*[^*:]+\*:))")]
    private static partial Regex PolishActionKind();

    // "Faza Podsumowania:", "Natychmiast:", "Po …:", "Jako Atakujący:", with whatever of it is marked as keywords
    [GeneratedRegex(@"^(?:\*\*)?(?:Natychmiast|Faza Podsumowania|Po [^:.]*?|Rzut na Walkę|Jeśli (?:bronisz|atakujesz) [^:.]*?|Jako (?:\*\*)?(?:Atakujący|Obrońca))(?:\*\*)?" +
        @"(?:, jako (?:\*\*)?(?:Atakujący|Obrońca)(?:\*\*)?)?:")]
    private static partial Regex PolishCondition();
}
