using CoC.Game;

namespace CoC.Tests;

public class GameTermsTests
{
    [Theory]
    [InlineData("Wskaż swoje miasto na mapie.", "Wskaż swoje **Miasto** na **Mapie**.")]
    [InlineData("dobierz kartę wydarzenia", "dobierz **Kartę Wydarzenia**")]
    [InlineData("zamiast miasta natychmiast", "zamiast **Miasta** natychmiast")]
    [InlineData("Karta *Kulturowy Zachwyt*: 1 {CultureToken}", "Karta *Kulturowy Zachwyt*: 1 {CultureToken}")]
    [InlineData("**Karty Akcji** i **Celu**", "**Karty Akcji** i **Celu**")]
    [InlineData("Tor wydarzeń i dodatkowa akcja", "**Tor Wydarzeń** i **Dodatkowa Akcja**")]
    public void Words_of_the_game_are_bold_and_capital(string text, string said) =>
        Assert.Equal(said, GameTerms.Bold(text));

    [Theory]
    [InlineData("draws an action card and an objective card", "draws an **Action Card** and an **Objective Card**")]
    [InlineData("a free action, then actions", "a **Free Action**, then **Actions**")]
    public void In_English_a_card_is_named_as_a_whole(string text, string said)
    {
        using var english = Lang.Use(Language.English);

        Assert.Equal(said, GameTerms.Bold(text));
    }
}
