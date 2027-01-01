using System.Text.RegularExpressions;

namespace CoC.Game;

public enum CardMark
{
    Plain,

    /// <summary>A word the rules give a meaning to.</summary>
    Keyword,

    /// <summary>When a card's part can be used, as far as its text opens with it.</summary>
    Condition,

    /// <summary>What kind of action playing the card is, as far as its text opens with it.</summary>
    ActionKind,

    /// <summary>The name of a card, spoken of on another.</summary>
    Name,

    /// <summary>A sign in place of a word, or next to it: a resource, the combat value, a unit or a building.</summary>
    Icon,
}

/// <summary>
/// A run of one kind. An icon also carries what touches it, a number or a bracket, which stays on its line.
/// </summary>
public readonly record struct CardPiece(CardMark Mark, string Text, string Before = "", string After = "");

/// <summary>
/// What the card texts in the decks are written in: <c>**keyword**</c>, <c>*name of a card*</c> and <c>{icon}</c>, the
/// icon being <c>CV</c>, <c>Barbarians</c> or the English name of a resource, a unit, a building, a city's mood or a
/// terrain.
/// </summary>
public static partial class CardMarkup
{
    /// <summary>The icon of the combat value: a sword, point up.</summary>
    public const string CombatValue = "CV";

    /// <summary>The icon of the barbarians: a helmet with horns.</summary>
    public const string Barbarians = "Barbarians";

    /// <summary>The icon of a wonder.</summary>
    public const string Wonder = "Wonder";

    /// <summary>The icon of victory points: a shield.</summary>
    public const string Points = "Points";

    // where a line can end: an icon keeps only what touches it, so these stay with the text around it
    private static readonly char[] Breaks = [' ', '\n'];

    public static bool IsIcon(string name) =>
        name is CombatValue or Barbarians or Wonder or Points || Enum.TryParse<Resource>(name, out _)
        || Enum.TryParse<UnitType>(name, out _) || Enum.TryParse<CityElement>(name, out _)
        || Enum.TryParse<Mood>(name, out _) || Enum.TryParse<Terrain>(name, out _);

    /// <summary>What both halves of the card do, as a tooltip says it.</summary>
    public static string About(Card card) => Spoken($"{card.Top}\n{card.Bottom}".Trim());

    /// <summary>The text without its marks and with its icons said in words, as a tooltip can show it.</summary>
    public static string Spoken(string text) => Marks().Replace(text, match =>
        match.Groups["keyword"] is { Success: true } keyword ? Spoken(keyword.Value)
        : match.Groups["name"] is { Success: true } name ? name.Value
        : IsIcon(match.Groups["icon"].Value) ? Labels.OfSign(match.Groups["icon"].Value)
        : match.Value);

    /// <summary>
    /// A tactic's text may open with who can use it, like "(**Armia**/**Statek**)". That stands beside the tactic's
    /// name, so it is taken apart from the rest, without the marks of keywords.
    /// </summary>
    public static (string? Users, string Text) SplitUsers(string text)
    {
        var match = CardPhrases.Current.Users.Match(text);
        return match.Success ? (match.Groups[1].Value.Replace("**", ""), text[match.Length..]) : (null, text);
    }

    /// <summary>
    /// An action card's text may open with what it takes to play it: a cost, "Zapłać …, aby zagrać", or a moment,
    /// "Zagraj w swojej Turze po …". The card shows that as a sentence of its own, apart from what the card does.
    /// </summary>
    public static (string? Terms, string Text) SplitTerms(string text)
    {
        var match = CardPhrases.Current.Terms.Match(text);
        return match.Success ? ($"{match.Groups[1].Value}.", text[match.Length..]) : (null, text);
    }

    /// <summary>
    /// An event card may open with a line the printed card sets on a color of its own: who may ignore the event for an
    /// advance, or what it takes to keep the card. Gives that line, the advance it names (none for the keeping) and
    /// what follows it; a text with no such line comes back whole.
    /// </summary>
    public static (string? Line, Advance? Spares, string? After) SplitBand(string text)
    {
        var end = text.IndexOf('\n');
        var line = end < 0 ? text : text[..end];
        var spares = Enum.GetValues<Advance>().Cast<Advance?>()
            .FirstOrDefault(advance => line.StartsWith($"*{Labels.Of(advance!.Value)}*:", StringComparison.Ordinal));
        var keeping = CardPhrases.Current.OffersKeeping(line);
        return spares is null && !keeping ? (null, null, text) : (line, spares, end < 0 ? null : text[(end + 1)..]);
    }

    public static IReadOnlyList<CardPiece> Read(string text) => Read(text, openings: true);

    /// <summary>As the other one; without the openings, the start of the text is read like the rest of it.</summary>
    public static IReadOnlyList<CardPiece> Read(string text, bool openings)
    {
        // a number and its sign stay on one line
        text = NumberBeforeIcon().Replace(text, "$1\u00a0{");

        var pieces = new List<CardPiece>();
        var from = 0;
        var (opening, opens) = CardPhrases.Current.ActionKind.Match(text) is { Success: true } kind ? (kind, CardMark.ActionKind)
            : (CardPhrases.Current.Condition.Match(text), CardMark.Condition);
        if (openings && opening.Success)
        {
            Open(opening.Value.Replace("**", ""));
            from = opening.Length;
        }

        foreach (Match match in Marks().Matches(text, from))
        {
            var (mark, inside) = match.Groups["keyword"] is { Success: true } keyword ? (CardMark.Keyword, keyword.Value)
                : match.Groups["name"] is { Success: true } name ? (CardMark.Name, name.Value)
                : (CardMark.Icon, match.Groups["icon"].Value);
            if (mark == CardMark.Icon && !IsIcon(inside))
            {
                continue;
            }

            Plain(match.Index);
            pieces.Add(new(mark, inside, mark == CardMark.Icon ? Clinging() : ""));
            from = match.Index + match.Length;
        }

        Plain(text.Length);
        return pieces;

        // an opening keeps its look as a whole, but a sign named in it stands as a sign all the same
        void Open(string said)
        {
            var sign = Marks().Match(said);
            if (sign.Groups["icon"] is not { Success: true } icon || !IsIcon(icon.Value))
            {
                pieces.Add(new(opens, said));
                return;
            }

            var rest = said[(sign.Index + sign.Length)..];
            var space = rest.IndexOfAny(Breaks);
            var after = space < 0 ? rest : rest[..space];
            pieces.Add(new(opens, said[..sign.Index]));
            pieces.Add(new(CardMark.Icon, icon.Value, After: after));
            if (rest.Length > after.Length)
            {
                pieces.Add(new(opens, rest[after.Length..]));
            }
        }

        // the plain text up to the mark; what of it follows an icon without a space goes to that icon
        void Plain(int to)
        {
            if (to <= from)
            {
                return;
            }

            var plain = text[from..to];
            if (pieces is [.., { Mark: CardMark.Icon } icon])
            {
                var space = plain.IndexOfAny(Breaks);
                var after = space < 0 ? plain : plain[..space];
                pieces[^1] = icon with { After = icon.After + after };
                plain = plain[after.Length..];
            }

            if (plain.Length > 0)
            {
                pieces.Add(new(CardMark.Plain, plain));
            }
        }

        // takes off the end of the text so far what an icon coming now would touch
        string Clinging()
        {
            if (pieces is not [.., { Mark: CardMark.Plain } last])
            {
                return "";
            }

            var start = last.Text.LastIndexOfAny(Breaks) + 1;
            if (start == 0)
            {
                pieces.RemoveAt(pieces.Count - 1);
            }
            else
            {
                pieces[^1] = last with { Text = last.Text[..start] };
            }

            return last.Text[start..];
        }
    }

    [GeneratedRegex(@"\*\*(?<keyword>.+?)\*\*|\*(?<name>.+?)\*|\{(?<icon>\w+)\}")]
    private static partial Regex Marks();

    [GeneratedRegex(@"(\d) \{")]
    private static partial Regex NumberBeforeIcon();
}
