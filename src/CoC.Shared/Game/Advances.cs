namespace CoC.Game;

/// <summary>The groups of advances, in the order they have on a player's board: two rows of six.</summary>
public enum AdvanceGroup
{
    Agriculture,
    Construction,
    Seafaring,
    Education,
    Warfare,
    Spirituality,
    Economy,
    Culture,
    Science,
    Democracy,
    Autocracy,
    Theocracy,
}

/// <summary>
/// Four to a group, group by group in the order of <see cref="AdvanceGroup"/>; the first of the four is the one that
/// opens its group.
/// </summary>
public enum Advance
{
    Farming, Storage, Irrigation, Husbandry,
    Mining, Engineering, Sanitation, Roads,
    Fishing, Navigation, Warships, Cartography,
    Writing, PublicEducation, FreeEducation, Philosophy,
    Tactics, SiegeCraft, SteelWeapons, Draft,
    Myths, Rituals, Priesthood, StateReligion,
    Bartering, Taxes, TradeRoutes, Currency,
    Arts, Sports, Monuments, Theatre,
    Math, Astronomy, Medicine, Metallurgy,
    Voting, SeparationOfPowers, CivilLiberties, FreeEconomy,
    Nationalism, Totalitarianism, AbsolutePower, ForcedLabor,
    Dogma, Devotion, Conversion, Fanaticism,
}

/// <summary>Why an advance cannot be marked, or unmarked, for a player.</summary>
public enum AdvanceRefusal
{
    None,
    NotHere,
    NeedsTopAdvance,
    NeedsRequirement,
    GroupInUse,
    GovernmentInUse,
}

public static class Advances
{
    public const int PerGroup = 4;

    /// <summary>What every player has from the start.</summary>
    public static IReadOnlyList<Advance> Starting { get; } = [Advance.Farming, Advance.Mining];

    public static AdvanceGroup Group(this Advance advance) => (AdvanceGroup)((int)advance / PerGroup);

    /// <summary>The advance that has to be taken before the others of the group.</summary>
    public static Advance Top(this AdvanceGroup group) => (Advance)((int)group * PerGroup);

    public static IEnumerable<Advance> All(this AdvanceGroup group) =>
        Enumerable.Range((int)group.Top(), PerGroup).Select(number => (Advance)number);

    /// <summary>A player has advances of one form of government at most.</summary>
    public static bool IsGovernment(this AdvanceGroup group) => group >= AdvanceGroup.Democracy;

    /// <summary>
    /// The token that comes with an advance, if one does: the yellow and blue boxes of the player's board. The forms
    /// of government bring none.
    /// </summary>
    public static Resource? Token(this Advance advance) => advance switch
    {
        Advance.Storage or Advance.Irrigation or Advance.Husbandry or Advance.Sanitation or Advance.Fishing
            or Advance.PublicEducation or Advance.FreeEducation or Advance.Philosophy or Advance.Myths
            or Advance.StateReligion or Advance.Bartering or Advance.Sports or Advance.Theatre => Resource.MoodToken,
        Advance.Roads or Advance.Navigation or Advance.Writing or Advance.Tactics or Advance.Draft or Advance.Rituals
            or Advance.Arts or Advance.Monuments or Advance.Math or Advance.Astronomy or Advance.Medicine
            or Advance.Metallurgy or Advance.Currency => Resource.CultureToken,
        _ => null,
    };

    /// <summary>What a building asks for before it can be built; null for the settlement.</summary>
    public static Advance? Requirement(this CityElement element) => element switch
    {
        CityElement.Port => Advance.Fishing,
        CityElement.Temple => Advance.Myths,
        CityElement.Fortress => Advance.Tactics,
        CityElement.Academy => Advance.Writing,
        CityElement.Obelisk => Advance.Arts,
        CityElement.Market => Advance.Bartering,
        CityElement.Observatory => Advance.Math,
        _ => null,
    };

    /// <summary>What raising any wonder asks for, besides the advance of its own.</summary>
    public const Advance WonderBuilding = Advance.Engineering;

    /// <summary>The advance of its own that a wonder asks for.</summary>
    public static Advance Requirement(this Wonder wonder) => wonder switch
    {
        Wonder.Arena => Advance.Sports,
        Wonder.Mausoleum => Advance.Priesthood,
        Wonder.Gardens => Advance.Irrigation,
        Wonder.Pyramid => Advance.Rituals,
        Wonder.Library => Advance.Philosophy,
        Wonder.Statue => Advance.Monuments,
        Wonder.Lighthouse => Advance.Cartography,
        Wonder.Wall => Advance.SiegeCraft,
        _ => throw new ArgumentOutOfRangeException(nameof(wonder), wonder, null),
    };

    /// <summary>What the first advance of a form of government asks for; null for the other groups.</summary>
    public static Advance? Requirement(this AdvanceGroup group) => group switch
    {
        AdvanceGroup.Democracy => Advance.Philosophy,
        AdvanceGroup.Autocracy => Advance.Draft,
        AdvanceGroup.Theocracy => Advance.StateReligion,
        _ => null,
    };
}
