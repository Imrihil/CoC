using System.Text.Json.Serialization;

namespace CoC.Game;

public enum CardKind
{
    Action,
    Objective,
    Wonder,
    Event,
}

/// <summary>What an action card does on its owner's turn, for the cards the app can play itself.</summary>
public enum CardEffect
{
    /// <summary>After a won battle a city's mood gets better, and for a mood token once more.</summary>
    HeroicGeneral,

    /// <summary>A building goes up with no resources spent.</summary>
    CityDevelopment,

    /// <summary>An advance that takes no cube off the event track, and two ideas after it.</summary>
    IdeaSynergy,

    /// <summary>An idea for every academy.</summary>
    AcademyIdeas,

    /// <summary>A free infantry in one of the player's cities, which is not activated by it.</summary>
    Militia,

    /// <summary>One more action this turn.</summary>
    Leadership,

    /// <summary>A rival has one action less in their next turn.</summary>
    Assassination,

    /// <summary>No battle between the player and a rival, this turn and the rival's next one.</summary>
    Negotiations,

    /// <summary>Two ideas after a conquest or a won battle.</summary>
    GoodIdeas,

    /// <summary>An advance for nothing, as an extra action.</summary>
    FreeAdvance,

    /// <summary>An advance a rival nearby has, for nothing.</summary>
    Inspiration,

    /// <summary>An advance of the player a city was taken from, for nothing.</summary>
    TeachUs,

    /// <summary>Two advances of one group, neither taking a cube off the track.</summary>
    TechSynergy,

    /// <summary>A free settler in one of the player's cities.</summary>
    Explorers,

    /// <summary>Two resources more from a collecting.</summary>
    BigHarvest,
    Spies,
    NewGoals,
    SeasonalHarvest,
    CulturalDelight,
    Mercenaries,
    TechExchange,

    /// <summary>The great people an event leaves: an advance of their field, and something of their own.</summary>
    GreatExplorer,
    GreatArtist,
    GreatProphet,
    GreatPhilosopher,
    GreatScientist,
    GreatPolitician,
    GreatCommander,
    GreatMerchant,
    GreatEngineer,
    GreatAthlete,

    /// <summary>Three culture on the card towards a wonder, whose own advance may be missing.</summary>
    GreatArchitect,

    /// <summary>Attacks between the player and a rival cost the attacker; as an action it is put away.</summary>
    Diplomacy,

    /// <summary>An objective card for everybody, to be taken at their next draw of one.</summary>
    Oracle,
}

/// <summary>What an action card does in battle, likewise.</summary>
public enum BattleCard
{
    /// <summary>Two more on the combat value.</summary>
    HighMorale,

    /// <summary>The defending army leaves the field, and the enemy wins without a throw.</summary>
    TacticalRetreat,

    /// <summary>One more die for the attacker.</summary>
    Flanking,

    /// <summary>One more on the combat value, and a card to draw when an enemy unit falls in the round.</summary>
    TacticalManeuver,

    /// <summary>One more on the attacker's combat value for every military unit of the defender.</summary>
    WedgeFormation,

    /// <summary>A die for every unit; a five or six cancels a hit.</summary>
    Peltasts,

    /// <summary>A five or six after the fallen are taken off costs the enemy one more.</summary>
    Push,

    /// <summary>The enemy throws for one less for every unit it has.</summary>
    Provocation,

    /// <summary>The enemy uses no ability of its units.</summary>
    BetterPosition,

    /// <summary>One more on the value of an attack on a city, and no abilities of the defender.</summary>
    Siege,

    /// <summary>One more die defending a city.</summary>
    ForThePeople,

    /// <summary>A hit less defending a city.</summary>
    ImprovedDefense,

    /// <summary>One more die for the defender.</summary>
    PreparedDefense,

    /// <summary>The enemy's card is cancelled and changes hands.</summary>
    Scouts,

    /// <summary>A unit of each side is gone before the dice, and the enemy's card with it.</summary>
    Sacrifice,

    /// <summary>A five or six takes an enemy unit before the dice.</summary>
    Archers,
}

/// <summary>The words of a card in another language than the deck's own, each where the card has it.</summary>
public sealed record CardWords(string? Name = null, string? BottomName = null, string? Top = null, string? Bottom = null);

/// <summary>
/// A card as read off the physical one; one not yet read off has only its number. <see cref="Top"/> is an action card's
/// effect outside battle, the first of the two objectives, a wonder's power or an event's text; <see cref="Bottom"/>
/// an action card's effect in battle or the second objective. <see cref="Name"/> heads the upper part and
/// <see cref="BottomName"/> the lower one.
/// </summary>
public sealed record Card(string Id, CardKind Kind, string Name = "")
{
    /// <summary>Its text has not been copied from the physical card yet.</summary>
    public bool IsBlank => Name.Length == 0;

    /// <summary>What it is called on screen, blank or not; an objective card by both its objectives.</summary>
    public string Title =>
        IsBlank ? Tr($"Karta {Id}", $"Card {Id}")
        : Kind == CardKind.Objective && BottomName is { } other ? $"{Name} / {other}"
        : Name;

    public string? BottomName { get; init; }

    public string? Top { get; init; }

    public string? Bottom { get; init; }

    /// <summary>The words of the card in English, as the deck file has them beside the Polish ones.</summary>
    public CardWords? En { get; init; }

    /// <summary>For a card read in English: the card as the deck has it, whose names the history keeps.</summary>
    [JsonIgnore]
    public Card? Original { get; init; }

    /// <summary>The card with its English words; where it has none, it stays as it is.</summary>
    public Card InEnglish() => En is null
        ? this
        : this with
        {
            Name = En.Name ?? Name, BottomName = En.BottomName ?? BottomName, Top = En.Top ?? Top,
            Bottom = En.Bottom ?? Bottom, Original = this,
        };

    /// <summary>One of the card's names, whichever language it is in, as the deck has it.</summary>
    public string Kept(string name) =>
        Original is not { } original ? name
        : name == Name ? original.Name
        : name == BottomName ? original.BottomName ?? name
        : name == Title ? original.IsBlank ? name : original.Name
        : name;

    /// <summary>Playing it takes one of the turn's actions.</summary>
    public bool AsAction { get; init; }

    /// <summary>What raising a wonder, or playing an action card outside battle, costs.</summary>
    public Dictionary<Resource, int>? Cost { get; init; }

    /// <summary>What the app does when the card is played on its owner's turn; null when it is played by hand.</summary>
    public CardEffect? Effect { get; init; }

    /// <summary>What the app does when the card is played in battle; null when it is played by hand.</summary>
    public BattleCard? Battle { get; init; }

    /// <summary>The wonder a wonder card raises.</summary>
    public Wonder? Raises { get; init; }

    /// <summary>What meets the upper objective of the card; null when the players settle it.</summary>
    public ObjectiveGoal? Goal { get; init; }

    public ObjectiveGoal? BottomGoal { get; init; }

    /// <summary>The sign in the corner of an event card, seen to before its text.</summary>
    public EventSign? Icon { get; init; }

    /// <summary>An event that was kept, and is played from the hand as an action card.</summary>
    public bool FromEvent { get; init; }

    /// <summary>What the app carries out of an event once its sign is seen to; null when left to the players.</summary>
    public EventEffect? Happens { get; init; }

    /// <summary>How much of it: the food of a good year or of a famine.</summary>
    public int Amount { get; init; }

    /// <summary>An event that can be paid for and kept as an action card.</summary>
    public bool Keepable { get; init; }
}

/// <summary>The signs an event card can have in its corner; the cards say them by these names.</summary>
public enum EventSign
{
    Barbarians,
    March,
    Pirates,
    Barren,
    Gold,
}

/// <summary>What the player has to say before the action part of a card can be carried out.</summary>
public enum CardNeed
{
    /// <summary>It takes effect at once.</summary>
    Nothing,

    /// <summary>One of <see cref="GameState.CardCities"/>.</summary>
    City,

    /// <summary>One of <see cref="GameState.Targets"/>.</summary>
    Player,

    /// <summary>It is put together like an action, on the map and the boards.</summary>
    Pointing,
}

/// <summary>The cards of one game, as far as the game itself needs them.</summary>
public interface ICardSource
{
    /// <summary>What the color has drawn and not let go, played cards among it.</summary>
    IReadOnlyList<Card> Hand(PlayerColor color);

    /// <summary>
    /// A card of the kind drawn at random for the color; null when there is none to draw. An event is not held: it
    /// lies on the table until it has been seen to.
    /// </summary>
    Card? Draw(PlayerColor color, CardKind kind, IReadOnlyCollection<string> held);

    /// <summary>Every card there is to draw from, where that is known.</summary>
    IReadOnlyList<Card> Deck => [];

    /// <summary>Moves a card from one hand to another; false where that cannot be done.</summary>
    bool Pass(PlayerColor from, PlayerColor to, string id) => false;

    /// <summary>Gives the color this very card, out of the pile or the discarded ones.</summary>
    bool Take(PlayerColor color, string id) => false;

    /// <summary>Puts a card of the color's hand back into the deck.</summary>
    bool Return(PlayerColor color, string id) => false;

    /// <summary>Lets go of a card of the color's hand.</summary>
    bool Discard(PlayerColor color, string id) => false;

    /// <summary>
    /// The top event card turned over straight on to the discards, without lying on the table, as an IBO reads its
    /// actions; null when there is none.
    /// </summary>
    Card? TurnOver(IReadOnlyCollection<string> held) => null;

    /// <summary>Puts a card of the color's hand under the others, the next one to be taken up last.</summary>
    bool ToBottom(PlayerColor color, string id) => false;

    /// <summary>The card of the kind that will be drawn next, chosen now and kept to; null when there is none.</summary>
    Card? Peek(CardKind kind, IReadOnlyCollection<string> held) => null;

    /// <summary>Puts a card under its pile, to be drawn only when nothing else is left.</summary>
    bool Bury(CardKind kind, string id) => false;

    /// <summary>The discarded event cards, the last one first.</summary>
    IReadOnlyList<Card> DiscardedEvents => [];

    /// <summary>Lays a discarded event card on the table again.</summary>
    bool Reshow(string id) => false;

    /// <summary>The cards as they lie now, for <see cref="Restore"/>; null where that cannot be had.</summary>
    string? Snapshot() => null;

    /// <summary>Lays the cards back as they were.</summary>
    void Restore(string snapshot)
    {
    }

    /// <summary>The event on the table is done with: to the discards, or under all of them.</summary>
    bool SeeToEvent(bool under) => false;

    /// <summary>The event on the table goes to the color, to be kept.</summary>
    bool KeepEvent(PlayerColor color) => false;

    /// <summary>The event card on the table, drawn and not yet seen to; null where none lies or it is not told.</summary>
    Card? OnTable => null;

    /// <summary>Everything drawn in the game is put back.</summary>
    void Forget()
    {
    }
}

/// <summary>What has been drawn in one game: the hands, the event waiting to be seen to, and what was let go.</summary>
public sealed class CardTable
{
    public Dictionary<PlayerColor, List<string>> Hands { get; set; } = [];

    public string? Event { get; set; }

    public List<string> Discarded { get; set; } = [];

    /// <summary>The cards already chosen to be drawn next, by kind.</summary>
    public Dictionary<CardKind, string> Next { get; set; } = [];

    /// <summary>The cards put under their piles.</summary>
    public List<string> Buried { get; set; } = [];
}
