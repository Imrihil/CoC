using System.Text.Json.Serialization;

namespace CoC.Game;

/// <summary>One face of the combat die: its value, and the kind of unit whose ability it wakes.</summary>
public sealed record DieFace(int Value, UnitType Icon);

public static class CombatDie
{
    /// <summary>The twelve faces, as on the die in the box; the rulebook does not list them.</summary>
    public static IReadOnlyList<DieFace> Faces { get; } =
    [
        new(1, UnitType.Leader), new(1, UnitType.Leader),
        new(2, UnitType.Cavalry), new(2, UnitType.Elephant),
        new(3, UnitType.Elephant), new(3, UnitType.Infantry),
        new(4, UnitType.Cavalry), new(4, UnitType.Elephant),
        new(5, UnitType.Cavalry), new(5, UnitType.Infantry),
        new(6, UnitType.Infantry), new(6, UnitType.Infantry),
    ];
}

/// <summary>Where a battle waits for somebody.</summary>
public enum BattleStage
{
    /// <summary>The next round is about to be thrown for; before the first, what is paid for is chosen.</summary>
    Throw,

    /// <summary>The dice are down, and a side may still add to what it threw.</summary>
    Boost,

    /// <summary>A side with a choice says which of its units fall.</summary>
    Casualties,

    /// <summary>Both sides still stand: the attacker goes on or draws back.</summary>
    Decide,

    /// <summary>A card takes a unit, and its owner says which.</summary>
    Struck,
}

/// <summary>
/// A die as it lies: whether its icon woke a unit's ability, and what it showed first when it was thrown again. One of
/// Attila's riders may block as an elephant does: the die stays <c>Optional</c>, and counts as any rider's, until
/// blocking turns out to save a unit. An elephant's die may be <c>Spared</c> by its owner: it then counts for its value
/// and stops nothing.
/// </summary>
public sealed record ThrownDie(
    DieFace Face, bool Used, DieFace? First = null, bool Optional = false, bool AsElephant = false, bool Spared = false)
{
    /// <summary>Whether the die stops a hit, and so counts for nothing itself.</summary>
    [JsonIgnore]
    public bool Blocks => Used && !Optional && !Spared && (AsElephant || Face.Icon == UnitType.Elephant);

    /// <summary>Whether the die woke an elephant, which stops a hit with it unless its owner says otherwise.</summary>
    [JsonIgnore]
    public bool IsElephants => Used && !AsElephant && Face.Icon == UnitType.Elephant;
}

/// <summary>What one side threw in a round.</summary>
public sealed partial class SideThrow
{
    public List<ThrownDie> Dice { get; set; } = [];

    /// <summary>The combat value, everything added up.</summary>
    public int Value { get; set; }

    /// <summary>Hits of the enemy this side cancels.</summary>
    public int Cancels { get; set; }

    /// <summary>Units this side loses that are still to be taken off.</summary>
    public int Losses { get; set; }

    /// <summary>Units this side has lost in the round.</summary>
    public List<UnitType> Lost { get; set; } = [];

    /// <summary>Has let go of the arena's offer in this round.</summary>
    public bool Declined { get; set; }

    /// <summary>Has said what its elephants' dice do in this round.</summary>
    public bool ElephantsSettled { get; set; }

    /// <summary>Points added to the value after the throw, by the arena.</summary>
    public int Boost { get; set; }

    /// <summary>A leader cancels one more hit this round.</summary>
    public bool Ward { get; set; }

    /// <summary>Hits this side scores, before the enemy cancels any.</summary>
    public int Hits => Value / 5;
}

/// <summary>One of the two in a battle.</summary>
public sealed partial class BattleSide
{
    public PlayerColor Color { get; set; }

    /// <summary>Uses its steel weapons, which is settled before the first throw.</summary>
    public bool SteelWeapons { get; set; }

    /// <summary>What an action card adds in the round about to be thrown: the cards are on the table.</summary>
    public int CardValue { get; set; }

    public int CardCancels { get; set; }

    /// <summary>Dice a card adds to the round about to be thrown.</summary>
    public int CardDice { get; set; }

    /// <summary>The card played from the hand for the round about to be thrown; one a round.</summary>
    public BattleCard? CardPlayed { get; set; }

    /// <summary>An IBO has turned a card up for the round, whether it fitted the fight or not.</summary>
    public bool CardTurned { get; set; }

    /// <summary>What the history will say of the card of the round, once it is turned face up.</summary>
    public LogText? CardLine { get; set; }

    /// <summary>The id of a card an IBO has turned up for the round that did not fit the fight.</summary>
    public string? WastedId { get; set; }

    /// <summary>Units a card takes that their owner has yet to name.</summary>
    public int Due { get; set; }

    /// <summary>The card taking them.</summary>
    public BattleCard? DueCard { get; set; }

    /// <summary>Has had the arena's one more point in this battle.</summary>
    public bool Boosted { get; set; }

    /// <summary>Cyrus has set the card of the round aside for two more on the combat value.</summary>
    public bool Strategy { get; set; }

    /// <summary>Military units, or ships at sea, the side brought into the battle.</summary>
    public int Strength { get; set; }

    /// <summary>Whether its leader was there when the battle began.</summary>
    public bool Led { get; set; }

    /// <summary>The id of the card played for the round, for scouts to take.</summary>
    public string? CardId { get; set; }

    /// <summary>The action cards the side has used in this battle.</summary>
    public List<string> Used { get; set; } = [];

    /// <summary>Food is paid to keep the units' abilities under a siege.</summary>
    public bool BreakSiege { get; set; }

    /// <summary>The dice of the card of the round came up well.</summary>
    public bool Lucky { get; set; }

    /// <summary>The field the army withdraws to once the cards are revealed.</summary>
    public HexCoord? Retreat { get; set; }

    /// <summary>The army an IBO took off the board by a tactical retreat, to be recruited again.</summary>
    public List<UnitType>? Withdrawn { get; set; }

    /// <summary>The units of the side that fell in this battle.</summary>
    public int Fallen { get; set; }

    /// <summary>Of those, the pirate ships that fought for the side.</summary>
    public int Pirates { get; set; }

    /// <summary>Those of them that were no leader: what the Aztecs can keep.</summary>
    public int Taken { get; set; }

    // ----- what civilizations and leaders let a side do -----

    /// <summary>The enemy plays no card in the first round.</summary>
    public bool Fireworks { get; set; }

    /// <summary>Culture tokens spent on the immortals for the round about to be thrown.</summary>
    public int Immortals { get; set; }

    public bool Akbar { get; set; }
    public bool AkbarPaid { get; set; }
    public bool GoToba { get; set; }
    public bool GoTobaPaid { get; set; }

    /// <summary>A leader has cancelled a hit, which is done once a battle.</summary>
    public bool Warded { get; set; }

    /// <summary>The culture paid for that comes back with a won battle.</summary>
    public bool Refund { get; set; }

    /// <summary>The last round Viriatus sent an enemy away in.</summary>
    public int Expelled { get; set; }

    public SideThrow? Last { get; set; }

    /// <summary>Units lost on revealing the cards, before the dice of the round.</summary>
    public List<UnitType> Struck { get; set; } = [];
}

/// <summary>A battle that is under way; saved with the turn.</summary>
public sealed partial class Battle
{
    public HexCoord Field { get; set; }

    /// <summary>Where the attackers came from and may draw back to; none for ships recruited into the fight.</summary>
    public HexCoord? From { get; set; }

    /// <summary>Where barbarians marched from, to go back to when their attack is called off.</summary>
    public HexCoord? Origin { get; set; }

    /// <summary>Ships fight ships; what they carry only looks on.</summary>
    public bool Naval { get; set; }

    /// <summary>Whether the defender had an army to fight with.</summary>
    public bool Defended { get; set; }

    public BattleSide Attacker { get; set; } = new();
    public BattleSide Defender { get; set; } = new();
    public BattleStage Stage { get; set; }
    public int Round { get; set; } = 1;

    /// <summary>
    /// The cards of the round are face up. Until the dice are thrown this is so only while a siege waits for the
    /// defender's answer.
    /// </summary>
    public bool CardsUp { get; set; }

    /// <summary>What the attacker had on the table when the defender said they were ready.</summary>
    public string? Ready { get; set; }

    /// <summary>
    /// What a bot attacking had on the table when it had nothing more to lay, with the dice waiting for a defender who
    /// is a player.
    /// </summary>
    public string? AttackerDone { get; set; }

    /// <summary>The round after which the defender has left what they may do between the rounds.</summary>
    public int Waived { get; set; }

    /// <summary>Siege craft takes away the fortress's extra die.</summary>
    public bool NoFortressDie { get; set; }

    /// <summary>And the fortress's cancelling of a hit.</summary>
    public bool NoFortressCancel { get; set; }

    /// <summary>The id of the eclipse card: the battle lasts one round, and its winner keeps the card.</summary>
    public string? Eclipse { get; set; }

    /// <summary>Begun by the march of the great commander: two more for the attacker in every round.</summary>
    public bool Commander { get; set; }

    /// <summary>The Trojan horse keeps the defender from a card in the first round.</summary>
    public bool TrojanHorse { get; set; }

    /// <summary>Once it is over: who won, when somebody did.</summary>
    public PlayerColor? Winner { get; set; }

    /// <summary>Once it is over: the attacker drew back.</summary>
    public bool Withdrawn { get; set; }

    /// <summary>The cards have been revealed at least once.</summary>
    public bool Joined { get; set; }

    public BattleSide Side(bool attacker) => attacker ? Attacker : Defender;

    /// <summary>Whether there was fighting: cards revealed or dice thrown.</summary>
    public bool WasFought() => Joined || Attacker.Last is not null;
}

/// <summary>What a battle leaves for somebody to say.</summary>
public enum AftermathKind
{
    /// <summary>A player who lost a city may put a settler in another.</summary>
    Refugee,

    /// <summary>A fanatic who lost gets an infantry in one of the cities.</summary>
    Fanatic,

    /// <summary>Ships were lost, and some of what they carried has to go.</summary>
    Cargo,

    /// <summary>A sunken pirate ship gives a mood or a culture token.</summary>
    Pirate,

    /// <summary>A captured city may be calmed by the Romans.</summary>
    Province,

    /// <summary>Nabopolassar's army is full: the infantry for a lost city goes to one of the cities.</summary>
    Avenger,
}

/// <summary>
/// One thing left to say: <see cref="Count"/> is how many times, <see cref="Field"/> where, and <see cref="Enemy"/>
/// against whom the battle was.
/// </summary>
public sealed record Aftermath(
    AftermathKind Kind, PlayerColor Player, int Count = 1, HexCoord? Field = null, PlayerColor? Enemy = null);
