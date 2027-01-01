namespace CoC.Game;

// the throws, boosts, cards and losses of a battle
public static partial class BotMoves
{
    // whether the color has a say for that side: its own, or one that nobody else at the table presses for
    private static bool Presses(GameState game, Battle battle, bool attacker, PlayerColor color)
    {
        var side = battle.Side(attacker).Color;
        return side == color || game.CardPlayerOf(attacker) == color
               || ((side == PlayerColor.Barbarians || game.IsIbo(side))
                   && (battle.Side(!attacker).Color == color || game.StandIn == color));
    }

    private static void Battle(GameState game, PlayerColor color, List<BotMove> moves)
    {
        if (game.Battle is not { } battle)
        {
            return;
        }

        void Add(Func<GameState, Random, bool> act, object about) =>
            moves.Add(Other(Choice.Battle, act, about));

        foreach (var attacker in new[] { true, false })
        {
            if (!Presses(game, battle, attacker, color))
            {
                continue;
            }

            switch (battle.Stage)
            {
                case BattleStage.Boost:
                    foreach (var token in Tokens.Concat(Goods))
                    {
                        if (game.CanBoostThrow(attacker, token))
                        {
                            Add((g, _) => g.BoostThrow(attacker, token), new BattlePress("boost", attacker, token));
                        }
                    }

                    if (game.CanUseFireworks(attacker))
                    {
                        Add((g, _) => g.UseFireworks(attacker), new BattlePress("fireworks", attacker));
                    }

                    Add((g, _) => g.Ward(attacker), new BattlePress("ward", attacker));
                    if (game.CanSpareElephant(attacker))
                    {
                        for (var die = 0; die < 8; die++)
                        {
                            var at = die;
                            Add((g, _) => g.ToggleElephant(attacker, at), new BattlePress("elephant", attacker));
                        }
                    }

                    Add((g, _) => g.DeclineBoost(attacker), new BattlePress("decline", attacker));
                    break;

                case BattleStage.Casualties:
                case BattleStage.Struck:
                    foreach (var type in Enum.GetValues<UnitType>().Where(t => game.CanLose(attacker, t)))
                    {
                        moves.Add(Other(Choice.Casualty, (g, dice) => g.Lose(attacker, type, dice), type));
                    }

                    break;

                case BattleStage.Throw:
                    Throwing(game, color, battle, attacker, moves);
                    break;

                case BattleStage.Decide:
                    if (attacker)
                    {
                        Add((g, _) => g.FightOn(), new BattlePress("fight", true));
                        if (game.CanWithdraw)
                        {
                            Add((g, _) => g.Withdraw(), new BattlePress("withdraw", true));
                        }
                    }

                    break;
            }
        }

        if (battle.Stage == BattleStage.Decide)
        {
            if (game.CanSacrificeDido && battle.Defender.Color == color)
            {
                Add((g, _) => g.SacrificeDido(), new BattlePress("dido", false));
            }

            foreach (var (type, side) in game.ExpelChoices)
            {
                if (battle.Attacker.Color == color || battle.Defender.Color == color)
                {
                    Add((g, _) => g.Expel(type, side), new BattlePress("expel", false));
                }
            }
        }
    }

    // what is chosen before the dice, and the throw itself
    private static void Throwing(
        GameState game, PlayerColor color, Battle battle, bool attacker, List<BotMove> moves)
    {
        void Add(Func<GameState, Random, bool> act, string what, int amount = 0) =>
            moves.Add(Other(Choice.Battle, act, new BattlePress(what, attacker, Amount: amount)));

        if (game.CanUseSteelWeapons(attacker) && !battle.Side(attacker).SteelWeapons)
        {
            Add((g, _) => g.UseSteelWeapons(attacker, true), "steel");
        }

        if (attacker && game.CanUseSiegeCraft)
        {
            Add((g, _) => g.UseSiegeCraft(true, false), "siege", 1);
            Add((g, _) => g.UseSiegeCraft(false, true), "siege", 2);
        }

        for (var culture = 1; culture <= 7; culture++)
        {
            var given = culture;
            if (game.CanSetImmortals(attacker, given))
            {
                Add((g, _) => g.SetImmortals(attacker, given), "immortals", given);
            }
        }

        if (game.CanUseAkbar(attacker))
        {
            Add((g, _) => g.UseAkbar(attacker, true), "akbar");
        }

        if (game.CanUseGoToba(attacker))
        {
            Add((g, _) => g.UseGoToba(attacker, true), "gotoba");
        }

        if (!attacker && game.SiegeBreakable)
        {
            Add((g, _) => g.ToggleBreakSiege(), "breaksiege");
        }

        if (attacker && game.CanUseTrojanHorse)
        {
            Add((g, _) => g.UseTrojanHorse(), "trojan");
        }

        foreach (var card in Hand(game, color).Where(c => c.Battle is not null))
        {
            if (game.CheckPlayInBattle(card, attacker) == TurnRefusal.None)
            {
                if (card.Battle == BattleCard.TacticalRetreat)
                {
                    foreach (var field in game.RetreatFields())
                    {
                        moves.Add(Other(Choice.Card, (g, _) => g.PlayInBattle(card, attacker, field),
                            new BattleUse(card, attacker)));
                    }
                }
                else
                {
                    moves.Add(Other(Choice.Card, (g, _) => g.PlayInBattle(card, attacker),
                        new BattleUse(card, attacker)));
                }
            }

            if (game.CheckStrategist(card, attacker) == TurnRefusal.None)
            {
                moves.Add(Other(Choice.Card, (g, _) => g.PlayStrategist(card, attacker),
                    new BattleUse(card, attacker, Strategist: true)));
            }
        }

        if (!attacker && game.AwaitsDefender)
        {
            Add((g, _) => g.SayReady(), "ready");
        }

        if (attacker)
        {
            // where the dice wait for a defender who is a player, the same press says that the attacker is done
            Add((g, dice) => g.AwaitsDefender ? g.SayLaid() : g.ThrowDice(dice), "throw");
        }
    }
}

/// <summary>A press of a button in a battle: what it is and for which side.</summary>
/// <summary>
/// A press in a battle: what is pressed, for which side, and where the press spends something, the token or the
/// amount of it, so that a brain can weigh what it gives up.
/// </summary>
public sealed record BattlePress(string What, bool Attacker, Resource? Token = null, int Amount = 0);

/// <summary>A card laid in a battle for one side; a general of Cyrus sets it aside for the value alone.</summary>
public sealed record BattleUse(Card Card, bool Attacker, bool Strategist = false);
