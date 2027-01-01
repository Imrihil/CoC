using System.Runtime.CompilerServices;

namespace CoC;

public enum Language
{
    Polish,
    English,
}

/// <summary>
/// The language the player reads the game in. It is no part of a game: saves keep names and codes, and every word is
/// picked while the page is drawn, with <see cref="Tr"/>, both languages written side by side. A server draws pages
/// for several browsers, so each page keeps its own: it is found by the context the page is drawn in, which stays
/// right even when another page's move makes this one draw again.
/// </summary>
public static class Lang
{
    private static readonly ConditionalWeakTable<SynchronizationContext, StrongBox<Language>> Pages = [];
    private static readonly AsyncLocal<Language?> Own = new();

    /// <summary>The language where there is one page only, as in a browser that runs the game by itself.</summary>
    public static Language Default { get; set; }

    public static Language Current =>
        Own.Value
        ?? (SynchronizationContext.Current is { } page && Pages.TryGetValue(page, out var shown)
            ? shown.Value
            : Default);

    public static bool English => Current == Language.English;

    /// <summary>The words in the language being read.</summary>
    public static string Tr(string polish, string english) => English ? english : polish;

    /// <summary>The same for a table made once: its words are picked when they are read, not when it is made.</summary>
    public static Bilingual Both(string polish, string english) => new(polish, english);

    /// <summary>The page being drawn shows this language from now on.</summary>
    public static void Show(Language language)
    {
        if (SynchronizationContext.Current is { } page)
        {
            Pages.AddOrUpdate(page, new StrongBox<Language>(language));
        }
        else
        {
            Default = language;
        }
    }

    /// <summary>What is run until this is disposed reads in the language, whatever page it belongs to.</summary>
    internal static IDisposable Use(Language language)
    {
        var before = Own.Value;
        Own.Value = language;
        return new Restored(before);
    }

    /// <summary>The language by its code, as the browser keeps it: anything but "en" is Polish.</summary>
    public static Language Parse(string? code) => code == "en" ? Language.English : Language.Polish;

    public static string Code(Language language) => language == Language.English ? "en" : "pl";

    private sealed class Restored(Language? before) : IDisposable
    {
        public void Dispose() => Own.Value = before;
    }
}

/// <summary>Words kept in both languages; read as a string they are in the language being read.</summary>
public readonly record struct Bilingual(string Polish, string English)
{
    public static implicit operator string(Bilingual words) => Lang.Tr(words.Polish, words.English);

    public override string ToString() => this;
}
