namespace CoC.Game;

/// <summary>
/// What a card left on the table, or a march under way, does to a battle: the eclipse, the Trojan horse and the great
/// commander.
/// </summary>
public sealed partial class GameState
{
    public const int CommanderValue = 2;
    public const int StrategyValue = 2;

    /// <summary>The ids of the event cards that wait on the table for their battle.</summary>
    public IReadOnlyList<string> Omens =>
    [
        .. new[] { Turn.Eclipse, Turn.Trojan, Turn.OpenWonder?.Card }.OfType<string>(),
        .. Turn.Foretold.Select(card => card.Card),
    ];

    // the eclipse falls on the next battle in which armies of two players meet
    private void DarkenSky(Battle battle)
    {
        if (Turn.Eclipse is not { } card || battle.Naval
            || battle.Attacker.Color == PlayerColor.Barbarians || battle.Defender.Color == PlayerColor.Barbarians
            || Fighters(battle, true).Count == 0 || Fighters(battle, false).Count == 0)
        {
            return;
        }

        battle.Eclipse = card;
        Turn.Eclipse = null;
        Write(battle.Attacker.Color, null, new(LogCode.EclipseOneRound), []);
    }

    // after its one round the card goes to the attacker who has won, and otherwise to the defender, while the
    // attackers who are left draw back
    private bool EclipseEnds(Battle battle, bool attackers, bool defenders)
    {
        if (battle.Eclipse is null)
        {
            return false;
        }

        AwardEclipse(battle, attackers && !defenders);
        if (attackers && defenders && battle.From is not null)
        {
            DrawBack(battle);
            return true;
        }

        return false;
    }

    // the card goes to the attacker who won by the end of the one round, to the defender otherwise
    private void AwardEclipse(Battle battle, bool attackerWon)
    {
        if (battle.Eclipse is not { } card)
        {
            return;
        }

        battle.Eclipse = null;
        var keeper = attackerWon ? battle.Attacker.Color : battle.Defender.Color;
        // an IBO gets nothing from a card: one that would go to it is thrown away
        if (IsIbo(keeper))
        {
            Write(keeper, null, new(LogCode.EclipseThrown), []);
            return;
        }

        AddTrophy(keeper, card, 1);
        Write(keeper, null, new(LogCode.EclipsePoint), []);
    }

    private Price TrojanPrice(PlayerColor player) =>
        Tokenised(Price.Of(1, Resource.CultureToken) + Price.Resources(wood: 1), player);

    // an assault on a player's city that an army or a fortress holds, before the defender has played a card
    private bool TrojanFits(Battle battle) =>
        battle is { Stage: BattleStage.Throw, CardsUp: false, Round: 1, Naval: false, TrojanHorse: false }
        && battle.Attacker.Color != PlayerColor.Barbarians && battle.Defender.Color != PlayerColor.Barbarians
        && !IsIbo(battle.Attacker.Color)
        && this[battle.Field] is { HasSettlement: true } hex
        && hex.CityOwner == battle.Defender.Color
        && (Fighters(battle, false).Count > 0 || hex.CityElements.ContainsKey(CityElement.Fortress))
        && battle.Defender.CardPlayed is null && !battle.Defender.Strategy;

    /// <summary>Whether the Trojan horse waits for this assault, paid for or not.</summary>
    public bool TrojanOffered => Turn.Trojan is not null && Turn.Battle is { } battle && TrojanFits(battle);

    public bool CanUseTrojanHorse => TrojanOffered && CanPay(Turn.Battle!.Attacker.Color, TrojanPrice(Turn.Battle!.Attacker.Color));

    /// <summary>
    /// A culture token and a wood keep the defender from a card in the first round; the card is then the attacker's,
    /// worth a point.
    /// </summary>
    public bool UseTrojanHorse()
    {
        if (!CanUseTrojanHorse)
        {
            return false;
        }

        var battle = Turn.Battle!;
        var player = battle.Attacker.Color;
        Apply(() =>
        {
            var stock = StockOf(player);
            Pay(player, TrojanPrice(player));
            battle.TrojanHorse = true;
            AddTrophy(player, Turn.Trojan!, 1);
            Turn.Trojan = null;
            Write(player, null, new(LogCode.TrojanHorse), Changes(player, stock));
        });
        return true;
    }
}
