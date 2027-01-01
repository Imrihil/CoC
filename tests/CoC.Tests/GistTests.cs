using CoC.Game;

namespace CoC.Tests;

public class GistTests
{
    // what is shown: a sign takes about the room of two letters
    private static int Width(string gist) =>
        CardMarkup.Read(gist, openings: false).Sum(piece =>
            piece.Mark == CardMark.Icon ? piece.Before.Length + 2 + piece.After.Length : piece.Text.Length);

    private static IEnumerable<string> All() =>
        Enum.GetValues<Advance>().Select(Gists.Of).Concat(Enum.GetValues<CivPower>().Select(Gists.Of))
            .Concat(Enum.GetValues<CivPower>().Select(Gists.OfIbo))
            .Concat(Enum.GetValues<Leader>().Select(Gists.OfIbo));

    [Fact]
    public void Every_advance_has_a_short_line_whose_signs_are_all_known()
    {
        foreach (var gist in All())
        {
            var said = string.Concat(CardMarkup.Read(gist, openings: false)
                .Select(piece => piece.Mark == CardMark.Icon ? piece.Before + piece.After : piece.Text));

            Assert.NotEmpty(gist);
            Assert.DoesNotContain("{", said);
            Assert.DoesNotContain("}", said);
            Assert.True(Width(gist) <= 34, $"{Width(gist)}: {gist}");
        }
    }

    [Fact]
    public void A_terrain_is_a_sign_of_its_own()
    {
        var pieces = CardMarkup.Read("{Plain}→{Food}", openings: false);

        Assert.Equal(["Plain", "Food"], pieces.Where(p => p.Mark == CardMark.Icon).Select(p => p.Text));
        Assert.Equal("Równina", Labels.OfSign("Plain"));
    }

    [Fact]
    public void The_line_shows_what_the_advance_opens_to_be_built()
    {
        Assert.StartsWith("▸{Academy} ", Gists.Of(Advance.Writing));
        // the wonders are not spoken of: a star marks what a card in hand waits for
        Assert.DoesNotContain("▸{Wonder}", Gists.Of(Advance.Philosophy));
    }

    [Fact]
    public void An_advance_that_is_used_opens_with_the_kind_of_action_it_is()
    {
        Assert.StartsWith("**A:** 1×: ", Gists.Of(Advance.Taxes));
        Assert.StartsWith("**A:** ", Gists.Of(Advance.Sports));
        // the building makes way for what the action does
        Assert.StartsWith("**DA:** 1×: ", Gists.Of(Advance.Arts));
        Assert.EndsWith(" ▸{Obelisk}", Gists.Of(Advance.Arts));
        Assert.StartsWith("**DA:** ", Gists.Of(Advance.AbsolutePower));
        Assert.DoesNotContain("A:**", Gists.Of(Advance.Farming));

        // what the civilizations' own texts call an action is marked, and nothing else
        foreach (var advance in Enum.GetValues<Civilization>().SelectMany(civ => civ.Advances()))
        {
            var used = advance.Text.Contains("Jako Akcja") || advance.Text.Contains("Dodatkowa Akcja")
                       || advance.Text.Contains("Dodatkowej Akcji");
            var gist = Gists.Of(advance.Power);

            Assert.True(used == (gist.StartsWith("**A:** ") || gist.StartsWith("**DA:** ")), $"{advance.Name}: {gist}");
        }
    }

    [Fact]
    public void What_can_be_done_once_a_turn_says_so()
    {
        foreach (var advance in Enum.GetValues<Advance>().Where(a => Labels.Effect(a).Contains("1×:")))
        {
            Assert.Contains("1×:", Gists.Of(advance));
        }
    }
}
