using System.Text;
using System.Text.RegularExpressions;
using CoC.Game;
using Microsoft.Extensions.Logging.Abstractions;

namespace CoC.Tests;

/// <summary>
/// Nothing a player reads may be left in Polish only: every Polish word in the sources stands in a <c>Tr</c> or a
/// <c>Both</c> with its English beside it, and every card of the decks has its English words.
/// </summary>
public partial class TranslationTests
{
    private const string PolishLetters = "ąćęłńóśźżĄĆĘŁŃÓŚŹŻ";

    // files whose Polish is not shown to anyone: the patterns that read the Polish decks and texts
    private static readonly string[] Patterns = ["CardPhrases.cs", "GameTerms.cs"];

    // said the same in both languages, a name of its own, or a name the code of a page goes by
    private static readonly HashSet<string> Same = new(StringComparer.OrdinalIgnoreCase)
    {
        "PL", "EN", "CV", "IBO", "Clash", "of", "Cultures", "Port", "Obelisk", "Bot", "Admin", "English", "Sport",
        // Google's own names
        "Drive", "Client", "ID",
    };

    [Fact]
    public void No_Polish_letter_stands_outside_a_translation()
    {
        var found = new List<string>();
        foreach (var source in Sources())
        {
            found.AddRange(source.Words.Where(word => word.Side != Side.Polish && word.Text.Any(PolishLetters.Contains))
                .Select(word => $"{source.Name}:{word.Line}: {word.Text.Trim()}"));
        }

        Assert.True(found.Count == 0, "Polish without its English:\n" + string.Join('\n', found));
    }

    [Fact]
    public void A_Polish_word_without_marks_does_not_stand_outside_a_translation_either()
    {
        var sources = Sources();
        var english = WordsOf(sources, Side.English);
        var polish = WordsOf(sources, Side.Polish);
        polish.ExceptWith(english);
        polish.ExceptWith(Same);

        var found = new List<string>();
        foreach (var source in sources)
        {
            // the code of a razor file is in English, so what is Polish there is a word of the page
            var suspects = source.Words.Where(word => word.Side == Side.None);
            found.AddRange(
                from word in suspects
                from Match match in Word().Matches(word.Text)
                where polish.Contains(match.Value)
                select $"{source.Name}:{word.Line}: {match.Value} in „{word.Text.Trim()}”");
        }

        Assert.True(found.Count == 0, "Words known as Polish without their English:\n" + string.Join('\n', found));
    }

    [Fact]
    public void A_page_has_no_words_of_its_own()
    {
        var found = new List<string>();
        foreach (var source in Sources().Where(source => source.Name.EndsWith(".razor", StringComparison.Ordinal)))
        {
            found.AddRange(
                from Match match in Attribute().Matches(source.Markup)
                where !IsSame(match.Groups["words"].Value)
                select $"{source.Name}:{source.LineOf(match.Index)}: {match.Value.Trim()}");
            found.AddRange(
                from Match match in TextNode().Matches(source.Markup)
                where !IsSame(match.Groups["words"].Value)
                select $"{source.Name}:{source.LineOf(match.Index)}: {match.Groups["words"].Value.Trim()}");
        }

        Assert.True(found.Count == 0, "Words written straight into a page:\n" + string.Join('\n', found));
    }

    [Fact]
    public void The_English_side_of_a_translation_has_no_Polish_letters()
    {
        var found = new List<string>();
        foreach (var source in Sources())
        {
            found.AddRange(source.Words.Where(word => word.Side == Side.English && word.Text.Any(PolishLetters.Contains))
                .Select(word => $"{source.Name}:{word.Line}: {word.Text.Trim()}"));
        }

        Assert.True(found.Count == 0, "Polish where the English should be:\n" + string.Join('\n', found));
    }

    [Fact]
    public void No_translation_is_picked_once_for_everybody()
    {
        var found = new List<string>();
        foreach (var source in Sources())
        {
            found.AddRange(source.FrozenLines().Select(line => $"{source.Name}:{line}"));
        }

        Assert.True(found.Count == 0,
            "Tr in something made once, which keeps the first reader's language:\n" + string.Join('\n', found));
    }

    [Fact]
    public void Every_card_has_its_English_words()
    {
        var found = new List<string>();
        foreach (var card in Deck(Language.Polish).Where(card => !card.IsBlank))
        {
            var said = card.En;
            if (said?.Name is null || (card.BottomName is null) != (said.BottomName is null)
                || (card.Top is null) != (said.Top is null) || (card.Bottom is null) != (said.Bottom is null))
            {
                found.Add($"{card.Id}: a name or a text without its English");
                continue;
            }

            foreach (var (what, polish, english) in new[]
                     {
                         ("name", card.Name, said.Name), ("bottom name", card.BottomName, said.BottomName),
                         ("top", card.Top, said.Top), ("bottom", card.Bottom, said.Bottom),
                     })
            {
                if (english is null)
                {
                    continue;
                }

                if (english.Any(PolishLetters.Contains))
                {
                    found.Add($"{card.Id} {what}: Polish letters in „{english}”");
                }

                if (Signs(polish!) != Signs(english))
                {
                    found.Add($"{card.Id} {what}: signs {Signs(polish!)} / {Signs(english)}");
                }

                if (Numbers(polish!) != Numbers(english))
                {
                    found.Add($"{card.Id} {what}: numbers {Numbers(polish!)} / {Numbers(english)}");
                }
            }
        }

        Assert.True(found.Count == 0, string.Join('\n', found));
    }

    [Fact]
    public void An_English_card_is_laid_out_like_the_Polish_one()
    {
        var polish = Deck(Language.Polish);
        var english = Deck(Language.English).ToDictionary(card => card.Id);
        var found = new List<string>();
        foreach (var card in polish.Where(card => !card.IsBlank))
        {
            var (was, now) = (Shape(card, Language.Polish), Shape(english[card.Id], Language.English));
            if (was != now)
            {
                found.Add($"{card.Id} {card.Name}:\n  pl {was}\n  en {now}");
            }
        }

        Assert.True(found.Count == 0, string.Join('\n', found));
    }

    [Fact]
    public void A_battle_card_or_a_wonder_goes_by_one_name_on_the_card_and_in_the_panels()
    {
        var deck = Deck(Language.English);
        using var english = Lang.Use(Language.English);
        var found = deck
            .Where(card => card.Battle is not null && !card.IsBlank && card.BottomName != Labels.Of(card.Battle.Value))
            .Select(card => $"{card.Id}: {card.BottomName} / {Labels.Of(card.Battle!.Value)}")
            .Concat(deck
                .Where(card => card.Raises is not null && !card.IsBlank && card.Name != Labels.Of(card.Raises.Value))
                .Select(card => $"{card.Id}: {card.Name} / {Labels.Of(card.Raises!.Value)}"))
            .ToList();

        Assert.True(found.Count == 0, string.Join('\n', found));
    }

    [Fact]
    public void The_short_lines_of_the_advances_fit_in_English_too()
    {
        using var english = Lang.Use(Language.English);
        var found = new List<string>();
        foreach (var gist in Enum.GetValues<Advance>().Select(Gists.Of)
                     .Concat(Enum.GetValues<CivPower>().Select(Gists.Of))
                     .Concat(Enum.GetValues<CivPower>().Select(Gists.OfIbo))
                     .Concat(Enum.GetValues<Leader>().Select(Gists.OfIbo)))
        {
            var width = CardMarkup.Read(gist, openings: false).Sum(piece =>
                piece.Mark == CardMark.Icon ? piece.Before.Length + 2 + piece.After.Length : piece.Text.Length);
            if (width > 34 || gist.Any(PolishLetters.Contains))
            {
                found.Add($"{width}: {gist}");
            }
        }

        Assert.True(found.Count == 0, string.Join('\n', found));
    }

    private static string Signs(string text) =>
        string.Join(' ', Sign().Matches(text).Select(match => match.Value).Order(StringComparer.Ordinal));

    private static string Numbers(string text) =>
        string.Join(' ', Number().Matches(text).Select(match => match.Value).Order(StringComparer.Ordinal));

    // what the panels make of a card's words: the parts told apart and the marks of each
    private static string Shape(Card card, Language language)
    {
        using var reading = Lang.Use(language);
        var shape = new StringBuilder();
        var top = card.Top ?? "";
        if (card.Kind == CardKind.Action)
        {
            (var terms, top) = CardMarkup.SplitTerms(top);
            shape.Append(terms is null ? "" : "terms ");
            shape.Append(card.AsAction && !top.Contains(CardPhrases.Current.ActionWords) ? "unsaid " : "");
        }

        if (card.Kind == CardKind.Event)
        {
            var (band, spares, after) = CardMarkup.SplitBand(top);
            shape.Append(band is null ? "" : $"band:{spares} ");
            top = after ?? "";
        }

        shape.Append("top[").Append(Marks(top)).Append("] ");
        var bottom = card.Bottom ?? "";
        if (card.Kind != CardKind.Objective)
        {
            (var users, bottom) = CardMarkup.SplitUsers(bottom);
            shape.Append(users is null ? "" : $"users:{users.Count(c => c == '/')} ");
        }

        shape.Append("bottom[").Append(Marks(bottom)).Append(']');
        return shape.ToString();
    }

    private static string Marks(string text)
    {
        var pieces = CardMarkup.Read(text);
        var opening = pieces.Count > 0 && pieces[0].Mark is CardMark.Condition or CardMark.ActionKind
            ? pieces[0].Mark.ToString()
            : "";
        return $"{opening} names:{pieces.Count(p => p.Mark == CardMark.Name)} "
               + $"icons:{string.Join(',', pieces.Where(p => p.Mark == CardMark.Icon).Select(p => p.Text).Order())} "
               + $"lines:{text.Split('\n').Length}";
    }

    private static IReadOnlyList<Card> Deck(Language language)
    {
        using var reading = Lang.Use(language);
        var folder = Path.Combine(Path.GetTempPath(), "coc-translation-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var store = new CardStore(Path.Combine(Root(), "src", "CoC.Web", "Decks"), folder,
                NullLogger<CardStore>.Instance);
            return [.. store.Deck];
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static string Root()
    {
        var at = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(at.FullName, "src", "CoC.Web", "Decks")))
        {
            at = at.Parent!;
        }

        return at.FullName;
    }

    private static List<Source> Sources()
    {
        var root = Path.Combine(Root(), "src");
        var sep = Path.DirectorySeparatorChar;
        return
        [
            .. Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories)
                .Where(path => path.EndsWith(".cs", StringComparison.Ordinal)
                               || path.EndsWith(".razor", StringComparison.Ordinal))
                .Where(path => !path.Contains($"{sep}obj{sep}") && !path.Contains($"{sep}bin{sep}")
                                                                && !Patterns.Contains(Path.GetFileName(path)))
                .Order(StringComparer.Ordinal)
                .Select(path => new Source(Path.GetRelativePath(root, path).Replace(sep, '/'),
                    File.ReadAllText(path).Replace("\r\n", "\n"))),
        ];
    }

    private static HashSet<string> WordsOf(IEnumerable<Source> sources, Side side) => new(
        from source in sources
        from word in source.Words
        where word.Side == side
        from Match match in Word().Matches(word.Text)
        select match.Value,
        StringComparer.OrdinalIgnoreCase);

    private static bool IsSame(string words) => Word().Matches(words).All(match => Same.Contains(match.Value));

    private enum Side
    {
        None,
        Polish,
        English,
    }

    private sealed record Written(string Text, int Line, Side Side);

    /// <summary>
    /// A source file taken apart as far as this needs it: the comments are dropped, the words of the string literals
    /// and, in a razor file, of the page itself are gathered, each with whether it stands in a translation.
    /// </summary>
    private sealed class Source
    {
        private readonly string _text;
        private readonly bool _razor;

        // the file with its comments blanked and its literals emptied, so that brackets and words can be counted
        private readonly char[] _code;

        // the Tr and Both calls open at this point: how deep in brackets each started, and which argument it is at
        private readonly List<(int Depth, int Argument)> _calls = [];
        private int _depth;
        private int _at;

        public Source(string name, string text)
        {
            Name = name;
            _text = text;
            _razor = name.EndsWith(".razor", StringComparison.Ordinal);
            _code = text.ToCharArray();
            Code(until: null);
            Markup = new string(_code);
            if (_razor)
            {
                GatherPage();
            }
        }

        public string Name { get; }

        public string Markup { get; }

        public List<Written> Words { get; } = [];

        public int LineOf(int index) => _text.AsSpan(0, index).Count('\n') + 1;

        private Side Current =>
            _calls.Count == 0 ? Side.None : _calls[^1].Argument == 0 ? Side.Polish : Side.English;

        private char Next(int ahead = 0) => _at + ahead < _text.Length ? _text[_at + ahead] : '\0';

        private void Blank(int from, int to)
        {
            for (var i = from; i < to && i < _code.Length; i++)
            {
                if (_code[i] != '\n')
                {
                    _code[i] = ' ';
                }
            }
        }

        private void Take(int from, int to)
        {
            if (to > from)
            {
                Words.Add(new(_text[from..to], LineOf(from), Current));
                Blank(from, to);
            }
        }

        private bool Comment(string open, string close)
        {
            if (string.CompareOrdinal(_text, _at, open, 0, open.Length) != 0)
            {
                return false;
            }

            var end = _text.IndexOf(close, _at + open.Length, StringComparison.Ordinal);
            end = end < 0 ? _text.Length : end + (close == "\n" ? 0 : close.Length);
            Blank(_at, end);
            _at = end;
            return true;
        }

        // reads code until the bracket that closes what was opened before it, or to the end of the file
        private void Code(char? until)
        {
            var outer = _depth;
            while (_at < _text.Length)
            {
                if (!_razor && Comment("//", "\n") || _razor && LineComment() || Comment("/*", "*/")
                    || Comment("@*", "*@") || Comment("<!--", "-->"))
                {
                    continue;
                }

                var c = Next();
                if (c == '\'' && (Next(2) == '\'' && Next(1) != '\\' || Next(1) == '\\' && Next(3) == '\''))
                {
                    var length = Next(1) == '\\' ? 4 : 3;
                    Blank(_at + 1, _at + length - 1);
                    _at += length;
                    continue;
                }

                if (c is '"' || c is '$' or '@' && (Next(1) == '"' || Next(1) is '$' or '@' && Next(2) == '"'))
                {
                    // a quote that opens an attribute of the page, as in title="@Tr(…)"
                    if (_razor && c == '"' && _at > 0 && _text[_at - 1] == '=' && (_at < 2 || _text[_at - 2] != '='))
                    {
                        Attribute();
                    }
                    else
                    {
                        Literal();
                    }

                    continue;
                }

                if (c is '(' or '[' or '{')
                {
                    _depth++;
                    if (c == '(' && Calls(_at))
                    {
                        _calls.Add((_depth, 0));
                    }
                }
                else if (c is ')' or ']' or '}')
                {
                    if (c == until && _depth == outer)
                    {
                        _at++;
                        return;
                    }

                    if (_calls.Count > 0 && _calls[^1].Depth == _depth)
                    {
                        _calls.RemoveAt(_calls.Count - 1);
                    }

                    _depth--;
                }
                else if (c == ',' && _calls.Count > 0 && _calls[^1].Depth == _depth)
                {
                    _calls[^1] = (_depth, _calls[^1].Argument + 1);
                }

                _at++;
            }
        }

        // in a razor file two slashes are a comment only where a line or a statement is over
        private bool LineComment()
        {
            if (Next() != '/' || Next(1) != '/')
            {
                return false;
            }

            var start = _text.LastIndexOf('\n', _at) + 1;
            var before = _text[start.._at].TrimEnd();
            return (before.Length == 0 || before[^1] is ';' or '{' or '}' or ',' or ')') && Comment("//", "\n");
        }

        private bool Calls(int bracket)
        {
            var start = bracket;
            while (start > 0 && char.IsLetterOrDigit(_text[start - 1]))
            {
                start--;
            }

            return _text[start..bracket] is "Tr" or "Both";
        }

        private void Literal()
        {
            var interpolated = false;
            var verbatim = false;
            while (Next() is '$' or '@')
            {
                interpolated |= Next() == '$';
                verbatim |= Next() == '@';
                _at++;
            }

            var quotes = 0;
            while (Next(quotes) == '"')
            {
                quotes++;
            }

            if (quotes >= 3)
            {
                var close = new string('"', quotes);
                var end = _text.IndexOf(close, _at + quotes, StringComparison.Ordinal);
                Take(_at + quotes, end);
                _at = end + quotes;
                return;
            }

            _at++;
            var from = _at;
            while (_at < _text.Length)
            {
                var c = Next();
                if (c == '\\' && !verbatim)
                {
                    _at += 2;
                }
                else if (c == '"' && verbatim && Next(1) == '"')
                {
                    _at += 2;
                }
                else if (c == '"')
                {
                    break;
                }
                else if (c is '{' or '}' && interpolated && Next(1) == c)
                {
                    _at += 2;
                }
                else if (c == '{' && interpolated)
                {
                    Take(from, _at);
                    _at++;
                    Hole();
                    from = _at;
                }
                else
                {
                    _at++;
                }
            }

            Take(from, _at);
            _at++;
        }

        // what stands between the braces of an interpolated string: code, whose commas belong to no call around it
        private void Hole()
        {
            _depth++;
            var calls = _calls.Count;
            Code(until: '}');
            _calls.RemoveRange(calls, _calls.Count - calls);
            _depth--;
        }

        private void Attribute()
        {
            _at++;
            var from = _at;
            while (_at < _text.Length && Next() != '"')
            {
                if (Next() == '@' && (Next(1) == '(' || char.IsLetter(Next(1))))
                {
                    Take(from, _at);
                    _at++;
                    Expression();
                    from = _at;
                }
                else
                {
                    _at++;
                }
            }

            Take(from, _at);
            _at++;
        }

        // what stands after an @ within an attribute: a bracketed expression, or names with calls and indexes
        private void Expression()
        {
            while (_at < _text.Length)
            {
                var c = Next();
                if (c is '(' or '[')
                {
                    var call = c == '(' && Calls(_at);
                    _at++;
                    _depth++;
                    var calls = _calls.Count;
                    if (call)
                    {
                        _calls.Add((_depth, 0));
                    }

                    Code(until: c == '(' ? ')' : ']');
                    _calls.RemoveRange(calls, _calls.Count - calls);
                    _depth--;
                }
                else if (char.IsLetterOrDigit(c) || c == '_' || c is '.' or '?' && char.IsLetter(Next(1)))
                {
                    _at++;
                }
                else
                {
                    return;
                }
            }
        }

        // what is left of a razor file is code, which is in English, and the words written straight into the page
        private void GatherPage()
        {
            var line = 1;
            foreach (var text in Markup.Split('\n'))
            {
                if (!string.IsNullOrWhiteSpace(text))
                {
                    Words.Add(new(text, line, Side.None));
                }

                line++;
            }
        }

        /// <summary>The lines where a static member is given its value with a translation in it.</summary>
        public IEnumerable<int> FrozenLines()
        {
            var code = Markup;
            foreach (Match match in Static().Matches(code))
            {
                var depth = 0;
                for (var i = match.Index + match.Length; i < code.Length; i++)
                {
                    var c = code[i];
                    if (c is '(' or '[' or '<')
                    {
                        depth++;
                    }
                    else if (c is ')' or ']' || c == '>' && code[i - 1] != '=')
                    {
                        depth--;
                    }
                    else if (depth == 0 && c == '{')
                    {
                        // a property made once stands as "{ get; } = value"
                        var made = Initialized().Match(code, i);
                        if (made.Success && made.Index == i && Translates(code, i + made.Length))
                        {
                            yield return LineOf(match.Index);
                        }

                        break;
                    }
                    else if (depth == 0 && c == '=')
                    {
                        if (code[i + 1] != '>' && Translates(code, i + 1))
                        {
                            yield return LineOf(match.Index);
                        }

                        break;
                    }
                    else if (depth == 0 && c == ';')
                    {
                        break;
                    }
                }
            }
        }

        private static bool Translates(string code, int from)
        {
            var depth = 0;
            var end = from;
            for (; end < code.Length && !(depth == 0 && code[end] == ';'); end++)
            {
                depth += code[end] is '(' or '[' or '{' ? 1 : code[end] is ')' or ']' or '}' ? -1 : 0;
            }

            return Picked().IsMatch(code[from..end]);
        }
    }

    [GeneratedRegex(@"[A-Za-ząćęłńóśźżĄĆĘŁŃÓŚŹŻ]{3,}")]
    private static partial Regex Word();

    [GeneratedRegex(@"\{\w+\}")]
    private static partial Regex Sign();

    [GeneratedRegex(@"\d+")]
    private static partial Regex Number();

    // a word typed into an attribute that is read to the player
    [GeneratedRegex(
        """\s(?:title|aria-label|placeholder|alt|Title|Label|Text|Caption|Question)="(?<words>[^"@]*[A-Za-z]{2,}[^"@]*)\x22""")]
    private static partial Regex Attribute();

    // a word typed between the tags of the page; a ">" that compares, or closes a type such as List<int>, is no tag
    [GeneratedRegex(
        """(?<![=\-\s])(?<!\w<[\w.?,<> \[\]()]*)>(?<words>[^<>{}();=@"&|?:]*[A-Za-z]{2,}[^<>{}();=@"&|?:]*)(?=<|@)""")]
    private static partial Regex TextNode();

    [GeneratedRegex(@"\bstatic\b")]
    private static partial Regex Static();

    [GeneratedRegex(@"\{\s*get;\s*\}\s*=")]
    private static partial Regex Initialized();

    // a translation picked where it stands: the tables made once keep both, with Both
    [GeneratedRegex(@"\bTr\(")]
    private static partial Regex Picked();
}
