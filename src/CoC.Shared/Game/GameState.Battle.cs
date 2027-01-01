namespace CoC.Game;

/// <summary>
/// Battles. An army that moves on to an enemy, or to an enemy city, starts one, and so does a ship moved or recruited
/// on to enemy ships. It is thrown round by round until a side has nothing left that fights, or the attacker draws
/// back, and nothing else happens in the game meanwhile. Action cards stay on the table: only what they add is told
/// here.
/// </summary>
public sealed partial class GameState
{
    public Battle? Battle => Turn.Battle;

    /// <summary>The battle just over, with its last dice, until it has been seen.</summary>
    public Battle? BattleFought => Turn.Fought;

    public bool DismissBattle()
    {
        if (Turn.Fought is null)
        {
            return false;
        }

        Apply(() => Turn.Fought = null);
        return true;
    }

    /// <summary>The next thing a battle has left to be said.</summary>
    public Aftermath? Aftermath => Turn.Aftermath.FirstOrDefault();

    /// <summary>A battle, or what it left, is waiting: nothing else can be done.</summary>
    public bool IsFighting => Turn.Battle is not null || Turn.Aftermath.Count > 0;

    /// <summary>Whether moving to the field would be attacking.</summary>
    public bool IsAttack(HexCoord to) => Contains(to) && EnemyAt(this[to], Turn.Current);

    /// <summary>The units of a side that fight: the army on land, the ships at sea.</summary>
    public IReadOnlyDictionary<UnitType, int> Fighters(bool attacker) =>
        Turn.Battle is { } battle ? Fighters(battle, attacker) : new Dictionary<UnitType, int>();

    private Dictionary<UnitType, int> Fighters(Battle battle, bool attacker)
    {
        var color = battle.Side(attacker).Color;
        var fighters = this[battle.Field].Units
            .Where(u => u.Key.Color == color
                        && (battle.Naval ? u.Key.Type == UnitType.Ship : u.Key.Type.IsMilitary()))
            .ToDictionary(u => u.Key.Type, u => u.Value);
        if (PiratesOn(battle, color) is > 0 and var pirates)
        {
            fighters[UnitType.Ship] = fighters.GetValueOrDefault(UnitType.Ship) + pirates;
        }

        return fighters;
    }

    // the fortress of the defender's own city, in the first round
    private bool FortressStands(Battle battle)
    {
        var hex = this[battle.Field];
        return !battle.Naval && battle.Round == 1 && hex.CityElements.ContainsKey(CityElement.Fortress)
               && hex.CityOwner == battle.Defender.Color;
    }

    public int DiceCount(bool attacker) => Turn.Battle is { } battle ? DiceCount(battle, attacker) : 0;

    /// <summary>The dice everybody can tell of: without what a card still face down adds.</summary>
    public int KnownDiceCount(bool attacker) =>
        Turn.Battle is not { } battle ? 0
        : DiceCount(battle, attacker)
          - (FaceDown(battle) && !CardsDenied(battle, attacker) ? battle.Side(attacker).CardDice : 0);

    /// <summary>Whether the cards of the round lie face down: two people fight, and the dice are not thrown.</summary>
    public bool CardsFaceDown => Turn.Battle is { } battle && FaceDown(battle);

    // two people pick their cards without seeing each other's; against an IBO or barbarians nobody is there to peek
    private bool FaceDown(Battle battle) =>
        battle is { Stage: BattleStage.Throw, CardsUp: false }
        && CardHolder(battle, true) is { } attacker && IsHuman(attacker)
        && CardHolder(battle, false) is { } defender && IsHuman(defender);

    private int DiceCount(Battle battle, bool attacker) =>
        Fighters(battle, attacker).Values.Sum()
        + (CardsDenied(battle, attacker) ? 0 : battle.Side(attacker).CardDice)
        + (!attacker && FortressStands(battle) && !battle.NoFortressDie ? 1 : 0)
        // Marqzen takes a die from an army of three and more that meets an IBO of his
        - (IboLeader(battle.Side(!attacker).Color) == Leader.Marqzen
           && Fighters(battle, attacker).Values.Sum() >= 3 ? 1 : 0);

    private bool HasWonder(PlayerColor player, Wonder wonder) =>
        player != PlayerColor.Barbarians
        && _hexes.Any(h => h.Wonders.Any(placed => placed.Type == wonder && placed.Color == player));

    /// <summary>What, besides the dice and what is chosen, counts for the side in the round about to be thrown.</summary>
    public IReadOnlyList<string> BattleNotes(bool attacker)
    {
        if (Turn.Battle is not { } battle)
        {
            return [];
        }

        var side = battle.Side(attacker);
        var notes = new List<string>(CivBonuses(battle, attacker)
            .Select(b => $"{b.Why}: {(b.Value < 0 ? "−" : "+")}{Math.Abs(b.Value)} CV"));
        var first = battle.Round == 1;
        if (!attacker && FortressStands(battle))
        {
            var parts = new[]
            {
                battle.NoFortressDie ? null : Tr("+1 kość", "+1 die"),
                battle.NoFortressCancel ? null : Tr("blokuje 1 trafienie", "cancels 1 hit"),
            }.OfType<string>().ToList();
            if (parts.Count > 0)
            {
                notes.Add(Tr($"Forteca: {string.Join(", ", parts)}", $"Fortress: {string.Join(", ", parts)}"));
            }
        }

        if (TempleSpurs(battle, attacker))
        {
            notes.Add($"{Labels.Of(Advance.Fanaticism)}: +2 CV");
        }

        if (WallPenalty(battle, attacker) is > 0 and var held)
        {
            notes.Add($"{Labels.Of(Wonder.Wall)}: −{held} CV");
        }

        if (SunShield(battle, attacker))
        {
            notes.Add(Tr("Pakal: blokuje 1 trafienie", "Pakal: cancels 1 hit"));
        }

        if (WarshipsCover(battle, attacker))
        {
            notes.Add(Tr($"{Labels.Of(Advance.Warships)}: blokują 1 trafienie",
                $"{Labels.Of(Advance.Warships)}: cancel 1 hit"));
        }

        if (DefendsWithHorses(battle, attacker) && Fighters(battle, attacker).ContainsKey(UnitType.Cavalry))
        {
            notes.Add(Tr("Jeździectwo: zdolność jednej Kawalerii to +3 CV",
                "Horsemanship: one Cavalry's ability is +3 CV"));
        }

        if (attacker && battle.Commander)
        {
            notes.Add(Tr($"*Wielki Dowódca*: +{CommanderValue} CV", $"*Great Commander*: +{CommanderValue} CV"));
        }

        // a card still face down tells nothing
        if (!FaceDown(battle))
        {
            if (side.Strategy)
            {
                notes.Add(Tr($"Cyrus: +{StrategyValue} CV zamiast efektu karty",
                    $"Cyrus: +{StrategyValue} CV instead of the card's effect"));
            }

            // the card of this round, with what it has added by itself
            var added = string.Join(", ", new[]
            {
                side.CardValue > 0 ? $"+{side.CardValue} CV" : null,
                side.CardDice > 0
                    ? Tr($"+{side.CardDice} kość", $"+{side.CardDice} {Labels.Plural(side.CardDice, "die", "dice")}")
                    : null,
                side.CardCancels > 0
                    ? Tr($"anuluje {side.CardCancels} trafienie",
                        $"cancels {side.CardCancels} {Labels.Plural(side.CardCancels, "hit", "hits")}")
                    : null,
            }.OfType<string>());
            if (side.CardPlayed is { } played)
            {
                notes.Add(Tr($"Karta *{Labels.Of(played)}*", $"Card *{Labels.Of(played)}*")
                          + (added.Length > 0 ? $": {added}" : ""));
            }
            else if (added.Length > 0)
            {
                notes.Add(Tr($"Z karty: {added}", $"From the card: {added}"));
            }
        }

        if (battle.Eclipse is not null)
        {
            notes.Add(Tr("*Zaćmienie Słońca*: tylko 1 runda", "*Solar Eclipse*: 1 round only"));
        }

        if (!attacker && first && battle.TrojanHorse)
        {
            notes.Add(Tr("*Koń Trojański*: bez karty w 1. rundzie", "*Trojan Horse*: no card in round 1"));
        }

        if (IsHeldBack(battle, attacker))
        {
            var enemy = battle.Side(!attacker).Color;
            var by = IsWith(battle.Field, enemy, Leader.Hannibal) || IboLeader(enemy) == Leader.Hannibal
                ? "Hannibal"
                : Tr("Słonie wroga", "Enemy elephants");
            notes.Add(Tr($"{by}: z bonusów najwyżej +{MostWhenHeldBack} CV",
                $"{by}: at most +{MostWhenHeldBack} CV from bonuses"));
        }

        return notes;
    }

    // ----- going on, or back -----

    public bool FightOn()
    {
        if (Turn.Battle is not { Stage: BattleStage.Decide } battle)
        {
            return false;
        }

        Apply(() =>
        {
            battle.Round++;
            battle.Stage = BattleStage.Throw;
            battle.CardsUp = false;
            (battle.Attacker.CardLine, battle.Defender.CardLine) = (null, null);
            (battle.Attacker.CardValue, battle.Attacker.CardCancels) = (0, 0);
            (battle.Defender.CardValue, battle.Defender.CardCancels) = (0, 0);
            (battle.Attacker.CardDice, battle.Defender.CardDice) = (0, 0);
            (battle.Attacker.CardPlayed, battle.Defender.CardPlayed) = (null, null);
            (battle.Attacker.CardTurned, battle.Defender.CardTurned) = (false, false);
            (battle.Attacker.Strategy, battle.Defender.Strategy) = (false, false);
            (battle.Attacker.CardId, battle.Defender.CardId) = (null, null);
            (battle.Attacker.WastedId, battle.Defender.WastedId) = (null, null);
            (battle.Attacker.BreakSiege, battle.Defender.BreakSiege) = (false, false);
            (battle.Attacker.Lucky, battle.Defender.Lucky) = (false, false);
            (battle.Attacker.Immortals, battle.Defender.Immortals) = (0, 0);
        });
        return true;
    }

    public bool CanWithdraw => Turn.Battle is { Stage: BattleStage.Decide, From: not null };

    /// <summary>The attackers, all of them together, go back to the field they came from. Nobody wins.</summary>
    public bool Withdraw()
    {
        if (!CanWithdraw)
        {
            return false;
        }

        var battle = Turn.Battle!;
        Apply(() => DrawBack(battle));
        return true;
    }

    private void DrawBack(Battle battle)
    {
        // barbarians go back to where they marched from
        var from = (battle.From ?? battle.Origin)!.Value;
        var color = battle.Attacker.Color;
        var (there, back) = (this[battle.Field], this[from]);
        // the pirates that came along go back with their ally
        var pirates = PiratesOn(battle, color);
        foreach (var (type, count) in there.Units.Where(u => u.Key.Color == color)
                     .Select(u => (u.Key.Type, u.Value)).ToList())
        {
            // the notes of movement are the current player's, whoever else is sent back
            if (color == Turn.Current)
            {
                Forget(battle.Field, type, count);
            }

            MoveUnits(there, back, color, type, count);
            if (color == Turn.Current && (!battle.Naval || type == UnitType.Ship))
            {
                Turn.Tired.Add(new UnitsAt(from, type, count));
            }
        }

        if (pirates > 0 && from != battle.Field)
        {
            MoveUnits(there, back, PlayerColor.Barbarians, UnitType.Ship, pirates);
        }

        battle.Withdrawn = true;
        (Turn.Battle, Turn.Fought) = (null, battle);
        CivAfterBattle(battle, attackerWon: null);
        OfferRecovery(battle);
        Write(color, null, new(LogCode.Withdraws, color), []);
        if (battle.Naval)
        {
            Overload(from, color, battle.Defender.Color);
            Overload(battle.Field, battle.Defender.Color, color);
        }

        PirateSpoils(battle);
        SettleBattle(battle, attackerWon: null, settlersLost: [], Judge(battle, null));
        Prune();
    }

    // Whether there is still somebody to do what the battle waits for. While the fallen are being chosen, or a unit
    // a card takes, one side may be gone already: what matters then is the side that still chooses.
    private bool CanGoOn(Battle battle)
    {
        if (Phase != GamePhase.Play || !Contains(battle.Field) || !Plays(battle.Attacker.Color))
        {
            return false;
        }

        if (battle.Stage is BattleStage.Casualties or BattleStage.Struck)
        {
            var choosing = new[] { true, false }
                .Where(a => battle.Stage == BattleStage.Struck
                    ? battle.Side(a).Due > 0
                    : battle.Side(a).Last is { Losses: > 0 })
                .ToList();
            return choosing.Count > 0 && choosing.All(a => Fighters(battle, a).Count > 0);
        }

        return Fighters(battle, true).Count > 0
               && (Fighters(battle, false).Count > 0 || FortressStands(battle) || battle.Origin is not null);
    }

    // after a change by hand, or in a save put together by hand, a battle may have nobody left to fight it
    private void CheckBattle()
    {
        if (Turn.Battle is { } battle && !CanGoOn(battle))
        {
            Turn.Battle = null;
        }

        if (Turn.Aftermath.Count > 0)
        {
            Prune();
        }

        MoveOnRaid();
    }

    // a step of a battle: not one to take back by itself, and not a change by hand
    private void Apply(Action change)
    {
        Act(() =>
        {
            change();
            // a march goes on once its battle is over
            MoveOnRaid();
            SettleAtOnce();
        });
    }
}
