using System.Text.RegularExpressions;

namespace CoC.Game;

/// <summary>Writes the words of the game in the panels the way the cards do: bold, each word with a capital.</summary>
public static partial class GameTerms
{
    // what is marked up already stays as it is: a keyword, the name of a card, a sign
    private const string Marked = @"(?<kept>\*\*.+?\*\*|\*.+?\*|\{\w+\})";

    private const string Terms =
        @"miast(?:o|a|u|em|om|ami|ach)?|mieście"
        + @"|(?:(?:dodatkow|główn|darmow)\w+ )?akcj(?:a|i|ę|ą|e|om|ami|ach)(?: (?:ruchu|werbunku))?"
        + @"|armi(?:a|i|ę|ą|e|om|ami|ach)"
        + @"|jednost(?:ka|ki|ce|kę|ką|ek|kom|kami|kach)(?: wojskow\w+)?"
        + @"|rozwinię(?:cie|cia|ciu|ciem|ć|ciom|ciami|ciach)"
        + @"|bitw(?:a|y|ie|ę|ą|om|ami|ach)(?: (?:morsk|lądow)\w+)?|bitew"
        + @"|rund(?:a|y|zie|ę|ą) walki|walk(?:a|i|ę|ą)|walce"
        + @"|tur(?:a|y|ze|ę|ą|om|ami|ach)?"
        + @"|stat(?:ek|ku|kiem|ki|ków|kom|kami|kach)"
        + @"|fortec(?:a|y|ę|ą|e|om|ami|ach)"
        + @"|(?:kart(?:a|y|ę|ą|om|ami|ach)?|karcie) (?:akcji|celu|celów|cudu|cudów|wydarzenia|wydarzeń)"
        + @"|tor(?:u|ze)? wydarzeń"
        + @"|faz(?:a|y|ie|ę|ą) podsumowania"
        + @"|surow(?:iec|ca|cu|cem|ce|ców|com|cami|cach)"
        + @"|(?:pol(?:e|a|u|em|om|ami|ach)|pól)(?: (?:lądu|morza|lasu))?"
        + @"|obszar(?:u|em|ze|y|ów|om|ami|ach)?"
        + @"|osad(?:a|y|zie|ę|ą|om|ami|ach)?"
        + @"|budyn(?:ek|ku|kiem|ki|ków|kom|kami|kach)"
        + @"|map(?:a|y|ie|ę|ą)"
        + @"|kość|kości|kością|kośćmi"
        + @"|wpływ(?:u|em)? kulturow(?:y|ego|emu|ym)"
        + @"|form(?:a|y|ę|ą|ie) rządów"
        + @"|szlak(?:i|u|ów|om|ami|iem|ach)? handlow\w+"
        + @"|obrońc(?:a|y|ę|ą|om|ami|ach)"
        + @"|atakując(?:y|ego|emu|ym)"
        + @"|pierwsz(?:y|ego|emu|ym) gracz(?:a|em|owi)?";

    // a card is named as a whole, so its alternative stands before the action alone
    private const string EnglishTerms =
        @"cit(?:y|ies)"
        + @"|(?:action|objective|wonder|event) cards?"
        + @"|(?:(?:free|main|extra|movement|recruit|recruitment) )?actions?"
        + @"|arm(?:y|ies)"
        + @"|(?:military )?units?"
        + @"|advances?"
        + @"|(?:(?:sea|land) )?battles?"
        + @"|combat rounds?|combat"
        + @"|turns?"
        + @"|ships?"
        + @"|fortress(?:es)?"
        + @"|event track"
        + @"|status phases?"
        + @"|resources?"
        + @"|(?:(?:land|sea|forest) )?spaces?"
        + @"|regions?"
        + @"|settlements?"
        + @"|buildings?"
        + @"|map"
        + @"|die|dice"
        + @"|cultural influence"
        + @"|governments?"
        + @"|trade routes?"
        + @"|defenders?"
        + @"|attackers?"
        + @"|first player";

    public static string Bold(string text) => (English ? EnglishWords() : Words()).Replace(text, match =>
        match.Groups["kept"].Success
            ? match.Value
            : $"**{string.Join(' ', match.Value.Split(' ').Select(word => char.ToUpperInvariant(word[0]) + word[1..]))}**");

    [GeneratedRegex(Marked + @"|\b(?:" + Terms + @")\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Words();

    [GeneratedRegex(Marked + @"|\b(?:" + EnglishTerms + @")\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EnglishWords();
}
