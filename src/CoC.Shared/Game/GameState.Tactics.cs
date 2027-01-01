namespace CoC.Game;

/// <summary>
/// The tactics of action cards that do more than add to a throw. What a card says to do once it is revealed happens
/// as the dice are thrown; where a card takes a unit, its owner names which before the battle goes on.
/// </summary>
public sealed partial class GameState
{
    /// <summary>What the food that breaks a siege costs.</summary>
    public const int SiegeFood = 2;

    // a die of a card has to show this much
    internal const int LuckyValue = 5;

    /// <summary>Why the side cannot play this tactic, as far as the tactic itself says.</summary>
    private TurnRefusal CheckTactic(Battle battle, BattleCard card, bool attacker)
    {
        var army = Fighters(battle, attacker).Count > 0;
        var city = !battle.Naval && this[battle.Field].HasSettlement;
        TurnRefusal ArmyOnLand() => battle.Naval ? TurnRefusal.LandOnly
            : army ? TurnRefusal.None
            : TurnRefusal.NeedsArmy;
        TurnRefusal Defence() => attacker ? TurnRefusal.DefenderOnly : TurnRefusal.None;

        return card switch
        {
            BattleCard.Peltasts or BattleCard.Push or BattleCard.Archers => ArmyOnLand(),
            BattleCard.Provocation or BattleCard.PreparedDefense => Defence(),
            BattleCard.ForThePeople or BattleCard.ImprovedDefense =>
                attacker ? TurnRefusal.DefenderOnly : city ? TurnRefusal.None : TurnRefusal.CityOnly,
            BattleCard.Siege => !attacker ? TurnRefusal.AttackerOnly
                : city ? ArmyOnLand()
                : TurnRefusal.CityOnly,
            BattleCard.BetterPosition => battle.Naval ? TurnRefusal.LandOnly
                : attacker && city ? TurnRefusal.DefenderOnly
                : TurnRefusal.None,
            BattleCard.Sacrifice => army ? TurnRefusal.None : TurnRefusal.NeedsArmy,
            // barbarians play no cards, unless somebody plays them for them
            BattleCard.Scouts when CardHolder(battle, !attacker) is null => TurnRefusal.NoEnemyCards,
            _ => TurnRefusal.None,
        };
    }

    // what a tactic does as soon as it is put down; the rest waits for the dice
    private LogText Put(Battle battle, BattleCard card, bool attacker)
    {
        var side = battle.Side(attacker);
        switch (card)
        {
            case BattleCard.ForThePeople or BattleCard.PreparedDefense:
                side.CardDice++;
                return new(LogCode.ExtraDie);
            case BattleCard.ImprovedDefense:
                side.CardCancels++;
                return new(LogCode.CancelsHit);
            case BattleCard.Siege:
                side.CardValue++;
                return new(LogCode.Siege);
            case BattleCard.BetterPosition:
                return new(LogCode.NoConflict);
            case BattleCard.Provocation:
                return new(LogCode.Provoked);
            case BattleCard.Peltasts:
                return new(LogCode.PeltastsRoll);
            case BattleCard.Push:
                return new(LogCode.PushAfterwards);
            case BattleCard.Archers:
                return new(LogCode.Volley);
            case BattleCard.Scouts:
                return new(LogCode.TakesEnemyCard);
            default:
                return new(LogCode.OneEachSide);
        }
    }

    /// <summary>
    /// Whether the defender can still buy their units' abilities back from a siege: once the cards are face up, and
    /// before the dice.
    /// </summary>
    public bool SiegeBreakable =>
        Turn.Battle is { Stage: BattleStage.Throw, CardsUp: true } battle
        && battle.Attacker.CardPlayed == BattleCard.Siege && IsHuman(battle.Defender.Color);

    public bool SiegeBroken => Turn.Battle?.Defender.BreakSiege ?? false;

    /// <summary>The defender pays, or takes back paying, two food for their abilities under a siege.</summary>
    public bool ToggleBreakSiege()
    {
        if (!SiegeBreakable)
        {
            return false;
        }

        var side = Turn.Battle!.Defender;
        var was = side.BreakSiege;
        return Prepare(false, () => side.BreakSiege = !was, () => side.BreakSiege = was);
    }

    // whether the units of the side may not use what their dice show
    private bool ConflictDenied(Battle battle, bool attacker)
    {
        var enemy = battle.Side(!attacker);
        return enemy.CardPlayed == BattleCard.BetterPosition
               || (!attacker && enemy.CardPlayed == BattleCard.Siege && !battle.Side(attacker).BreakSiege)
               // the great army of Xerxes is too big to use what its units can do
               || (IsWith(battle.Field, battle.Side(attacker).Color, Leader.Xerxes)
                   && Fighters(battle, attacker).Values.Sum() > ArmyLimit);
    }

    // provoked, an enemy throws for one less for every unit it has
    private int Provoked(Battle battle, bool attacker) =>
        battle.Side(!attacker).CardPlayed == BattleCard.Provocation ? Fighters(battle, attacker).Values.Sum() : 0;

    // one hit less for peltasts that threw well
    private int PeltastShields(BattleSide side) =>
        side.CardPlayed == BattleCard.Peltasts && side.Lucky ? 1 : 0;

    // the cards are revealed: what they do before the dice
    private void Reveal(Battle battle, Random random)
    {
        battle.Joined = true;
        foreach (var side in new[] { battle.Attacker, battle.Defender })
        {
            side.Last = null;
            side.Struck.Clear();
        }

        foreach (var attacker in new[] { true, false })
        {
            if (battle.Side(attacker).CardPlayed == BattleCard.Scouts)
            {
                Scout(battle, attacker);
            }
        }

        foreach (var attacker in new[] { true, false })
        {
            var side = battle.Side(attacker);
            if (side.CardPlayed != BattleCard.Sacrifice)
            {
                continue;
            }

            Cancel(battle.Side(!attacker));
            foreach (var who in new[] { attacker, !attacker })
            {
                Strike(battle, who, BattleCard.Sacrifice);
            }
        }

        foreach (var attacker in new[] { true, false })
        {
            var side = battle.Side(attacker);
            var dice = side.CardPlayed switch
            {
                BattleCard.Archers or BattleCard.Push => 1,
                BattleCard.Peltasts => Fighters(battle, attacker).Values.Sum() - side.Due,
                _ => 0,
            };
            if (dice == 0)
            {
                continue;
            }

            var rolls = Enumerable.Range(0, dice).Select(_ => Roll(random).Value).ToList();
            side.Lucky = rolls.Any(roll => roll >= LuckyValue);
            Write(side.Color, null,
                new(side.Lucky ? LogCode.ShotsHit : LogCode.ShotsMissed, side.CardPlayed!.Value,
                    string.Join(", ", rolls)), []);
            if (side.CardPlayed == BattleCard.Archers && side.Lucky)
            {
                Strike(battle, !attacker, BattleCard.Archers);
            }
        }
    }

    // what follows the cards, once every unit they take has been named; false when nobody is left to throw
    private bool Engage(Battle battle)
    {
        var attackers = Fighters(battle, true).Count > 0;
        var defenders = Fighters(battle, false).Count > 0;
        // a retreat ends the battle after everything else the cards do on being revealed, unless scouts took it
        if (attackers && battle.Defender is { CardPlayed: BattleCard.TacticalRetreat, Retreat: { } back })
        {
            Retreat(battle, back);
            return false;
        }

        if (attackers && (defenders || FortressStands(battle)))
        {
            return true;
        }

        Finish(battle, attackers ? true : defenders ? false : null);
        return false;
    }

    // the enemy's card does nothing
    private static void Cancel(BattleSide side)
    {
        if (side.CardPlayed is null)
        {
            return;
        }

        (side.CardPlayed, side.CardValue, side.CardCancels, side.CardDice) = (null, 0, 0, 0);
        side.BreakSiege = false;
        side.Retreat = null;
    }

    // and goes over to the hand of the one whose scouts found it
    private void Scout(Battle battle, bool attacker)
    {
        var (side, enemy) = (battle.Side(attacker), battle.Side(!attacker));
        if (enemy.CardPlayed is null)
        {
            return;
        }

        var id = enemy.CardId;
        Cancel(enemy);
        LogText cancelled = enemy.Color == PlayerColor.Barbarians
            ? new(LogCode.ScoutsCancelBarbarians)
            : new(LogCode.ScoutsCancel, enemy.Color);
        Write(side.Color, null, cancelled, []);
        // for the barbarians it goes to whoever plays their cards
        if (id is not null && enemy.Color != PlayerColor.Barbarians && CardHolder(battle, attacker) is { } finder
            && Cards?.Pass(enemy.Color, finder, id) == true)
        {
            var at = Turn.Played.FindLastIndex(p => p.Player == enemy.Color && p.Id == id);
            if (at >= 0)
            {
                Turn.Played.RemoveAt(at);
            }

            // what has gone over to the scouts is not there to be taken back
            enemy.Used.Remove(id);
            Write(side.Color, null, new(LogCode.ScoutsKeep), []);
        }
    }

    // the card takes one more unit of the side, as long as there is one
    private void Strike(Battle battle, bool attacker, BattleCard by)
    {
        var side = battle.Side(attacker);
        if (Fighters(battle, attacker).Values.Sum() > side.Due)
        {
            side.Due++;
            side.DueCard = by;
        }
    }

    // takes off what the cards take where the owner has no choice; true while a unit is still to be named
    private bool TakeDue(Battle battle)
    {
        foreach (var attacker in new[] { true, false })
        {
            var side = battle.Side(attacker);
            while (side.Due > 0)
            {
                var fighters = Fighters(battle, attacker);
                if (fighters.Count == 0)
                {
                    side.Due = 0;
                }
                else if (fighters.Count == 1 || side.Due >= fighters.Values.Sum())
                {
                    Yield(battle, attacker, fighters.Keys.First());
                }
                else if (LosesByLot(battle, attacker))
                {
                    Yield(battle, attacker, LotToFall(fighters));
                }
                else
                {
                    break;
                }
            }
        }

        return battle.Attacker.Due + battle.Defender.Due > 0;
    }

    // one unit of the side goes to a card
    private void Yield(Battle battle, bool attacker, UnitType type)
    {
        var side = battle.Side(attacker);
        Dies(battle, attacker, type);
        side.Due--;
        // before the dice of the round it waits for them
        (side.Last?.Lost ?? side.Struck).Add(type);
        Write(side.Color, null, new(LogCode.CardTakes, side.DueCard!.Value, side.Color, type), []);
    }

    // after the fallen are taken off, a push that cost the enemy no less may cost them one more
    private void PushOn(Battle battle)
    {
        // both sides count what fell before either pushes
        var pushing = new[] { true, false }
            .Where(a => battle.Side(a) is { CardPlayed: BattleCard.Push, Lucky: true }
                        && battle.Side(!a).Last!.Lost.Count >= battle.Side(a).Last!.Lost.Count)
            .ToList();
        foreach (var attacker in pushing)
        {
            // once a round
            battle.Side(attacker).Lucky = false;
            Strike(battle, !attacker, BattleCard.Push);
        }
    }
}
