namespace CoC.Game;

// a round of a battle: what is chosen before the dice, the throw and the fallen
public sealed partial class GameState
{
    // ----- what is chosen before the dice -----

    /// <summary>Whether what is paid for before a battle can still be chosen.</summary>
    private bool CanPrepare => Turn.Battle is { Stage: BattleStage.Throw, Round: 1, Naval: false };

    public bool CanUseSteelWeapons(bool attacker) =>
        CanPrepare && Uses(Turn.Battle!.Side(attacker).Color, Advance.SteelWeapons);

    public bool CanUseSiegeCraft =>
        CanPrepare && FortressStands(Turn.Battle!) && Uses(Turn.Battle!.Attacker.Color, Advance.SiegeCraft);

    /// <summary>
    /// The attacker says first whether they pay: once the defender has answered, it stands. With the cards face up
    /// it stands for both.
    /// </summary>
    public bool SteelSettled(bool attacker) =>
        Turn.Battle is { CardsUp: true } || (attacker && Turn.Battle is { Defender.SteelWeapons: true });

    /// <summary>Siege craft is declared before the attacker plays a card.</summary>
    public bool SiegeCraftSettled => Turn.Battle is { Attacker.CardPlayed: not null };

    /// <summary>What steel weapons add to the side's throw: less against an enemy who has them too.</summary>
    public int SteelBonus(bool attacker) => Turn.Battle is { } battle ? SteelBonus(battle, attacker) : 0;

    private int SteelBonus(Battle battle, bool attacker) =>
        HasSteel(battle.Side(!attacker).Color) ? 1 : 2;

    /// <summary>Whether metallurgy spares the side the ore, against an enemy without steel weapons.</summary>
    public bool SteelIsFree(bool attacker) => Turn.Battle is { } battle && SteelIsFree(battle, attacker);

    private bool SteelIsFree(Battle battle, bool attacker) =>
        Uses(battle.Side(attacker).Color, Advance.Metallurgy)
        && !HasSteel(battle.Side(!attacker).Color);

    // an IBO gets nothing from them, but having them it blunts those of the player
    private bool HasSteel(PlayerColor color) =>
        Uses(color, Advance.SteelWeapons) || (IsIbo(color) && HasAdvance(color, Advance.SteelWeapons));

    private Price PreparationPrice(Battle battle, bool attacker) =>
        Tokenised(BarePreparationPrice(battle, attacker), battle.Side(attacker).Color);

    private Price BarePreparationPrice(Battle battle, bool attacker)
    {
        var price = CivPreparationPrice(battle, attacker);
        if (!attacker && battle.Side(false).BreakSiege)
        {
            price += Price.Resources(food: SiegeFood);
        }

        if (battle.Round > 1)
        {
            return price;
        }

        if (battle.Side(attacker).SteelWeapons && !SteelIsFree(battle, attacker))
        {
            price += Price.Resources(ore: 1);
        }

        if (attacker && battle.NoFortressDie)
        {
            price += Price.Resources(wood: 2);
        }

        if (attacker && battle.NoFortressCancel)
        {
            price += Price.Resources(ore: 2);
        }

        return price;
    }

    /// <summary>What the side pays at the first throw for what it has chosen.</summary>
    public Price PreparationPrice(bool attacker) =>
        Turn.Battle is { } battle ? PreparationPrice(battle, attacker) : Price.Free;

    // takes up what was chosen, unless the side cannot pay for all of it together
    private bool Prepare(bool attacker, Action choose, Action back)
    {
        var battle = Turn.Battle!;
        choose();
        if (!CanPay(battle.Side(attacker).Color, PreparationPrice(battle, attacker)))
        {
            back();
            return false;
        }

        Apply(() => { });
        return true;
    }

    // whether the side could pay for all of it with this chosen too
    private bool Affords(bool attacker, Action choose, Action back)
    {
        var battle = Turn.Battle!;
        choose();
        var affords = CanPay(battle.Side(attacker).Color, PreparationPrice(battle, attacker));
        back();
        return affords;
    }

    public bool CanAffordSteelWeapons(bool attacker)
    {
        if (!CanUseSteelWeapons(attacker))
        {
            return false;
        }

        var side = Turn.Battle!.Side(attacker);
        var before = side.SteelWeapons;
        return Affords(attacker, () => side.SteelWeapons = true, () => side.SteelWeapons = before);
    }

    public bool CanAffordSiegeCraft(bool noDie, bool noCancel)
    {
        if (!CanUseSiegeCraft)
        {
            return false;
        }

        var battle = Turn.Battle!;
        var (die, cancel) = (battle.NoFortressDie, battle.NoFortressCancel);
        return Affords(true,
            () => (battle.NoFortressDie, battle.NoFortressCancel) = (noDie, noCancel),
            () => (battle.NoFortressDie, battle.NoFortressCancel) = (die, cancel));
    }

    public bool UseSteelWeapons(bool attacker, bool use)
    {
        if (!CanUseSteelWeapons(attacker) || SteelSettled(attacker))
        {
            return false;
        }

        var side = Turn.Battle!.Side(attacker);
        var before = side.SteelWeapons;
        return Prepare(attacker, () => side.SteelWeapons = use, () => side.SteelWeapons = before);
    }

    /// <summary>Siege craft against the fortress's extra die, its cancelling of a hit, or both.</summary>
    public bool UseSiegeCraft(bool noDie, bool noCancel)
    {
        if (!CanUseSiegeCraft || SiegeCraftSettled)
        {
            return false;
        }

        var battle = Turn.Battle!;
        var (die, cancel) = (battle.NoFortressDie, battle.NoFortressCancel);
        return Prepare(true,
            () => (battle.NoFortressDie, battle.NoFortressCancel) = (noDie, noCancel),
            () => (battle.NoFortressDie, battle.NoFortressCancel) = (die, cancel));
    }

    /// <summary>Whether a player may put a card down for the side in the round about to be thrown.</summary>
    public bool CanPlayCards(bool attacker) =>
        Turn.Battle is { Stage: BattleStage.Throw } battle
        && battle.Side(attacker).Color != PlayerColor.Barbarians
        // an IBO plays its own, unasked
        && !IsIbo(battle.Side(attacker).Color)
        && Uses(battle.Side(attacker).Color, Advance.Tactics)
        && !CardsDenied(battle, attacker);

    // ----- the word of the defender -----

    /// <summary>
    /// Whether the dice wait for the defender: two people fight, the defender has something to choose before the
    /// throw and has not said they are done. The word is given to what the attacker has on the table, and a change of
    /// that asks for it again.
    /// </summary>
    public bool AwaitsDefender =>
        Turn.Battle is { Stage: BattleStage.Throw } battle && DefenderChooses(battle) && battle.Ready != Laid(battle);

    /// <summary>The defender has chosen what they meant to: the dice may be thrown.</summary>
    public bool SayReady()
    {
        if (!AwaitsDefender)
        {
            return false;
        }

        Keep(() => Turn.Battle!.Ready = Laid(Turn.Battle!));
        return true;
    }

    // a bot attacking cannot be seen to be done, so it says so: from then on the table is the defender's
    private bool AttackerLaid => Turn.Battle is { } battle && battle.AttackerDone == Laid(battle);

    internal bool SayLaid()
    {
        if (!AwaitsDefender || AttackerLaid)
        {
            return false;
        }

        Keep(() => Turn.Battle!.AttackerDone = Laid(Turn.Battle!));
        return true;
    }

    // against an IBO or barbarians whoever throws is the only one with anything to say
    private bool DefenderChooses(Battle battle)
    {
        if (CardHolder(battle, true) is not { } attacker || !IsHuman(attacker)
            || CardHolder(battle, false) is not { } holder || !IsHuman(holder) || holder == attacker)
        {
            return false;
        }

        if (battle.CardsUp)
        {
            return SiegeBreakable;
        }

        // a card already down counts too: it can still go back
        var side = battle.Defender;
        var cards = Uses(holder, Advance.Tactics) && !CardsDenied(battle, false)
                    && (side.CardPlayed is not null || side.Strategy
                        || HandOf(holder).Any(card => card.Kind == CardKind.Action));
        return cards || CanUseSteelWeapons(false) || CanUseImmortals(false) || CanUseAkbar(false)
               || CanUseGoToba(false);
    }

    // what the attacker has put on the table this round, and whether it lies open
    private static string Laid(Battle battle)
    {
        var side = battle.Attacker;
        return string.Join('/', battle.Round, battle.CardsUp, side.CardId, side.SteelWeapons, side.Immortals,
            side.Akbar, side.GoToba, battle.NoFortressDie, battle.NoFortressCancel, battle.TrojanHorse);
    }

    // ----- the throw -----

    public bool CanThrow =>
        Turn.Battle is { Stage: BattleStage.Throw } battle
        && !AwaitsDefender
        && CanPay(battle.Attacker.Color, PreparationPrice(battle, true))
        && CanPay(battle.Defender.Color, PreparationPrice(battle, false));

    /// <summary>Both sides throw for a round. Nothing can be taken back over thrown dice.</summary>
    public bool ThrowDice(Random? random = null)
    {
        if (!CanThrow)
        {
            return false;
        }

        var battle = Turn.Battle!;
        random ??= Random.Shared;
        Apply(() =>
        {
            if (!battle.CardsUp)
            {
                // after the players have put theirs down
                IboPlaysCards(battle);
                TurnUpCards(battle);
                if (SiegeAsks(battle))
                {
                    // the defender answers the siege they see now, and only then are the dice thrown
                    Seal();
                    return;
                }
            }

            foreach (var attacker in new[] { true, false })
            {
                var color = battle.Side(attacker).Color;
                var price = PreparationPrice(battle, attacker);
                if (price.Total > 0)
                {
                    var stock = StockOf(color);
                    Pay(color, price);
                    Write(color, null, new(LogCode.Prepares), Changes(color, stock));
                }

                // what is paid for once lasts the battle
                var side = battle.Side(attacker);
                (side.AkbarPaid, side.GoTobaPaid) = (side.Akbar, side.GoToba);
            }

            Reveal(battle, random);
            Press(battle, random);
            Seal();
        });
        return true;
    }

    // whether a siege leaves a player something to say: nothing undoes it on being revealed, and they have the food
    private bool SiegeAsks(Battle battle) =>
        battle.Attacker.CardPlayed == BattleCard.Siege
        && battle.Defender.CardPlayed is not (BattleCard.Scouts or BattleCard.Sacrifice)
        && IsHuman(battle.Defender.Color)
        && Affords(false, () => battle.Defender.BreakSiege = true, () => battle.Defender.BreakSiege = false);

    // once no card is waiting for a unit to be named, the dice are thrown
    private void Press(Battle battle, Random random)
    {
        if (TakeDue(battle))
        {
            battle.Stage = BattleStage.Struck;
        }
        else if (Engage(battle))
        {
            battle.Attacker.Last = Throw(battle, true, random);
            battle.Defender.Last = Throw(battle, false, random);
            battle.Attacker.Last.Lost.AddRange(battle.Attacker.Struck);
            battle.Defender.Last.Lost.AddRange(battle.Defender.Struck);
            Score(battle);
            IboImmortals(battle);
            battle.Stage = BattleStage.Boost;
            AfterThrow(battle);
        }
    }

    private static DieFace Roll(Random random) => CombatDie.Faces[random.Next(0, CombatDie.Faces.Count)];

    private SideThrow Throw(Battle battle, bool attacker, Random random)
    {
        // ships have no abilities
        var leaders = battle.Naval || ConflictDenied(battle, attacker)
            ? 0
            : Fighters(battle, attacker).GetValueOrDefault(UnitType.Leader);
        var dice = new List<ThrownDie>();
        foreach (var face in Enumerable.Range(0, DiceCount(battle, attacker)).Select(_ => Roll(random)).ToList())
        {
            // a leader has one die thrown again, until it shows something else
            if (face.Icon == UnitType.Leader && leaders > 0)
            {
                leaders--;
                var again = Roll(random);
                while (again.Icon == UnitType.Leader)
                {
                    again = Roll(random);
                }

                dice.Add(new ThrownDie(again, false, face));
            }
            else
            {
                dice.Add(new ThrownDie(face, false));
            }
        }

        return new SideThrow { Dice = Wake(battle, attacker, dice) };
    }

    // every unit's ability once; the elephant costs the die's value, so it is given the lowest it can have
    private List<ThrownDie> Wake(Battle battle, bool attacker, IReadOnlyList<ThrownDie> thrown)
    {
        var color = battle.Side(attacker).Color;
        var denied = battle.Naval || ConflictDenied(battle, attacker);
        var ready = denied ? new Dictionary<UnitType, int>() : Fighters(battle, attacker);
        // one of Attila's riders can block as an elephant does, in the first round
        var attila = battle.Round == 1 && !denied && IsWith(battle.Field, color, Leader.Attila)
                     && ready.ContainsKey(UnitType.Cavalry);
        var dice = thrown.Select(d => d with { Used = false, Optional = false, AsElephant = false, Spared = false }).ToList();
        foreach (var index in Enumerable.Range(0, dice.Count).OrderBy(i => dice[i].Face.Value))
        {
            var icon = dice[index].Face.Icon;
            if (icon != UnitType.Leader && ready.GetValueOrDefault(icon) > 0)
            {
                ready[icon]--;
                var stops = attila && icon == UnitType.Cavalry;
                attila &= !stops;
                dice[index] = dice[index] with { Used = true, Optional = stops, AsElephant = stops };
            }
        }

        return dice;
    }

    // what both sides' dice come to, with everything else that counts
    private void Score(Battle battle)
    {
        foreach (var attacker in new[] { true, false })
        {
            var side = battle.Side(attacker);
            var thrown = side.Last!;
            var value = thrown.Dice.Where(d => !d.Blocks).Sum(d => d.Face.Value) + Gains(battle, attacker)
                        - WallPenalty(battle, attacker) - Provoked(battle, attacker);
            thrown.Value = Math.Max(0, value);
            thrown.Cancels = thrown.Dice.Count(d => d.Blocks) + Shields(battle, attacker) + PeltastShields(side)
                             + (thrown.Ward ? 1 : 0);
        }
    }

    // the enemies of Hannibal, and of an army with Persian elephants, gain no more than this in the first round,
    // whatever they gain it from
    private const int MostWhenHeldBack = 2;

    private bool IsHeldBack(Battle battle, bool attacker) =>
        battle is { Round: 1, Naval: false }
        && (IsWith(battle.Field, battle.Side(!attacker).Color, Leader.Hannibal)
            || IboLeader(battle.Side(!attacker).Color) == Leader.Hannibal
            || (Has(battle.Side(!attacker).Color, CivPower.Elephants)
                && Fighters(battle, !attacker).ContainsKey(UnitType.Elephant)));

    // one of the horsemen of Japan counts for more in the first round of holding a fortress
    private bool DefendsWithHorses(Battle battle, bool attacker) =>
        !attacker && battle is { Round: 1, Naval: false } && Has(battle.Defender.Color, CivPower.Horsemanship)
        && this[battle.Field].CityElements.ContainsKey(CityElement.Fortress);

    // every bonus to what the dice show: the abilities they woke, cards, buildings, leaders
    private int Gains(Battle battle, bool attacker)
    {
        var thrown = battle.Side(attacker).Last!;
        int Woken(UnitType type) => thrown.Dice.Count(d => d.Used && !d.Blocks && d.Face.Icon == type);

        var cavalry = Woken(UnitType.Cavalry);

        var charge = cavalry > 0 && DefendsWithHorses(battle, attacker) ? 1 : 0;
        var gains = Woken(UnitType.Infantry) + 2 * cavalry + charge + thrown.Boost + Added(battle, attacker);
        return Held(battle, attacker, gains);
    }

    // what counts besides the dice and what their symbols wake
    private int Added(Battle battle, bool attacker) =>
        Bonus(battle, attacker) + CivBonuses(battle, attacker).Sum(b => b.Value)
        + (battle.Side(attacker).Strategy ? StrategyValue : 0)
        + (attacker && battle.Commander ? CommanderValue : 0);

    private int Held(Battle battle, bool attacker, int gains) =>
        IsHeldBack(battle, attacker) ? Math.Min(gains, MostWhenHeldBack) : gains;

    /// <summary>
    /// What a side of the battle has on top of its dice, and how many hits it blocks: before the throw everything that
    /// is certain by now, but for a card lying face down and for any card of an IBO, after it what did count. Null when
    /// the battle was over with no dice thrown.
    /// </summary>
    public (int Value, int Cancels)? BattleBonus(Battle battle, bool attacker)
    {
        var side = battle.Side(attacker);
        if (battle == Turn.Battle && battle.Stage is BattleStage.Throw or BattleStage.Struck)
        {
            bool Untold(bool whose) => FaceDown(battle) || IboCardPlayer(battle, whose) is not null;

            var untold = Untold(attacker);
            var left = untold && !CardsDenied(battle, attacker) ? (Value: side.CardValue, Cancels: side.CardCancels)
                : (Value: 0, Cancels: 0);
            var gains = Added(battle, attacker) - left.Value - (untold && side.Strategy ? StrategyValue : 0);
            var value = Held(battle, attacker, gains) - WallPenalty(battle, attacker)
                        - (Untold(!attacker) ? 0 : Provoked(battle, attacker));
            return (value, Shields(battle, attacker) - left.Cancels + (untold ? 0 : PeltastShields(side)));
        }

        return side.Last is { } thrown
            ? (thrown.Value - thrown.Dice.Where(d => !d.Blocks).Sum(d => d.Face.Value), thrown.Cancels)
            : null;
    }

    // the great wall holds back whoever attacks a happy city of its owner
    private int WallPenalty(Battle battle, bool attacker)
    {
        var hex = this[battle.Field];
        return attacker && battle is { Round: 1, Naval: false } && hex.HasSettlement && hex.Mood == Mood.Happy
               && hex.CityOwner == battle.Defender.Color
               && HasWonder(battle.Defender.Color, Wonder.Wall)
            ? 2
            : 0;
    }

    // what cards and buildings add to a throw
    private int Bonus(Battle battle, bool attacker)
    {
        var side = battle.Side(attacker);
        return (CardsDenied(battle, attacker) ? 0 : side.CardValue)
               + (side.SteelWeapons ? SteelBonus(battle, attacker) : 0)
               + (TempleSpurs(battle, attacker) ? 2 : 0);
    }

    // fanaticism: a temple of the city fought over spurs its believers on in the first round
    private bool TempleSpurs(Battle battle, bool attacker) =>
        battle is { Round: 1, Naval: false } && this[battle.Field] is { HasSettlement: true } hex
        && hex.CityElements.ContainsKey(CityElement.Temple) && Uses(battle.Side(attacker).Color, Advance.Fanaticism);

    // warships cancel a hit in the first round of a fight at sea, or of a landing from it
    private bool WarshipsCover(Battle battle, bool attacker)
    {
        var landing = attacker && battle.From is { } from && !this[from].IsLand;
        return battle.Round == 1 && (battle.Naval || landing) && Uses(battle.Side(attacker).Color, Advance.Warships);
    }

    // Pakal's shield of the sun, over a city with an obelisk of his
    private bool SunShield(Battle battle, bool attacker)
    {
        var color = battle.Side(attacker).Color;
        var hex = this[battle.Field];
        return !attacker && battle is { Round: 1, Naval: false } && hex.HasSettlement
               && hex.CityElements.TryGetValue(CityElement.Obelisk, out var raised) && raised == color
               && IsWith(battle.Field, color, Leader.Pakal);
    }

    // the enemy's hits the side cancels besides what its elephants do
    private int Shields(Battle battle, bool attacker)
    {
        var side = battle.Side(attacker);
        var shields = CardsDenied(battle, attacker) ? 0 : side.CardCancels;
        if (!attacker && FortressStands(battle) && !battle.NoFortressCancel)
        {
            shields++;
        }

        shields += IboShields(battle, attacker);
        if (battle.Round == 1 && side.Fireworks)
        {
            shields++;
        }

        if (SunShield(battle, attacker))
        {
            shields++;
        }

        if (WarshipsCover(battle, attacker))
        {
            shields++;
        }

        return shields;
    }

    // ----- the great arena -----

    // one more point for a token, once in a land battle, offered where it makes one more hit
    private bool IsOffered(Battle battle, bool attacker)
    {
        var side = battle.Side(attacker);
        var enemy = battle.Side(!attacker);
        return !battle.Naval && !side.Boosted && side.Last is { Declined: false } thrown && thrown.Value % 5 == 4
               && thrown.Hits + 1 > enemy.Last!.Cancels
               // past what Hannibal allows another point would count for nothing
               && !(IsHeldBack(battle, attacker) && Gains(battle, attacker) >= MostWhenHeldBack)
               && Fighters(battle, !attacker).Values.Sum() > Math.Max(0, thrown.Hits - enemy.Last.Cancels)
               && !IsIbo(side.Color) && HasWonder(side.Color, Wonder.Arena)
               && Amount(side.Color, Resource.MoodToken) + Amount(side.Color, Resource.CultureToken) > 0;
    }

    public bool CanBoostThrow(bool attacker) =>
        Turn.Battle is { Stage: BattleStage.Boost } battle && IsOffered(battle, attacker);

    public bool BoostThrow(bool attacker, Resource token)
    {
        if (!CanBoostThrow(attacker, token))
        {
            return false;
        }

        var battle = Turn.Battle!;
        var side = battle.Side(attacker);
        Apply(() =>
        {
            var stock = StockOf(side.Color);
            Pay(side.Color, token);
            Write(side.Color, null, new(LogCode.PlusOneCvFrom, Wonder.Arena), Changes(side.Color, stock));
            side.Boosted = true;
            side.Last!.Boost++;
            Score(battle);
            AfterThrow(battle);
        });
        return true;
    }

    public bool DeclineBoost(bool attacker)
    {
        if (!HasOffer(attacker))
        {
            return false;
        }

        var battle = Turn.Battle!;
        Apply(() =>
        {
            var thrown = battle.Side(attacker).Last!;
            (thrown.Declined, thrown.ElephantsSettled) = (true, true);
            AfterThrow(battle);
        });
        return true;
    }

    // ----- the fallen -----

    // once nobody can add to the throw any more, the hits fall
    private void AfterThrow(Battle battle)
    {
        if (IsOffered(battle, true) || IsOffered(battle, false) || IsWardOffered(battle, true)
            || IsWardOffered(battle, false) || IsFireworksOffered(battle, true)
            || IsFireworksOffered(battle, false) || IsElephantOffered(battle, true)
            || IsElephantOffered(battle, false))
        {
            return;
        }

        SettlePowers(battle);
        foreach (var attacker in new[] { true, false })
        {
            var thrown = battle.Side(attacker).Last!;
            var hits = battle.Side(!attacker).Last!.Hits - thrown.Cancels;
            thrown.Losses = Math.Clamp(hits, 0, Fighters(battle, attacker).Values.Sum());
        }

        battle.Stage = BattleStage.Casualties;
        TakeOff(battle);
    }

    // takes off what leaves no choice, and closes the round when nothing is left to take
    private void TakeOff(Battle battle)
    {
        foreach (var attacker in new[] { true, false })
        {
            var thrown = battle.Side(attacker).Last!;
            while (thrown.Losses > 0)
            {
                var fighters = Fighters(battle, attacker);
                if (fighters.Count == 0)
                {
                    thrown.Losses = 0;
                }
                else if (fighters.Count == 1 || thrown.Losses >= fighters.Values.Sum())
                {
                    Fall(battle, attacker, fighters.Keys.First());
                }
                else if (LosesByLot(battle, attacker))
                {
                    Fall(battle, attacker, LotToFall(fighters));
                }
                else
                {
                    break;
                }
            }
        }

        if (battle.Attacker.Last!.Losses == 0 && battle.Defender.Last!.Losses == 0)
        {
            PushOn(battle);
            CloseUnlessDue(battle);
        }
    }

    // a push may still be waiting for the unit it takes to be named
    private void CloseUnlessDue(Battle battle)
    {
        if (TakeDue(battle))
        {
            battle.Stage = BattleStage.Struck;
        }
        else
        {
            CloseRound(battle);
        }
    }

    private void Fall(Battle battle, bool attacker, UnitType type)
    {
        var side = battle.Side(attacker);
        Dies(battle, attacker, type);
        side.Last!.Losses--;
        side.Last.Lost.Add(type);
    }

    // one unit of the side is lost: it counts against the side, and a leader earns the enemy points
    private void Dies(Battle battle, bool attacker, UnitType type)
    {
        var side = battle.Side(attacker);
        Sunken(battle, side, type);
        side.Fallen++;
        if (type == UnitType.Leader)
        {
            Slay(battle.Side(!attacker).Color);
            MournLeader(side.Color);
        }
        else if (type.IsMilitary())
        {
            side.Taken++;
        }
    }

    // a leader killed is worth points to who killed it
    private void Slay(PlayerColor by)
    {
        if (by != PlayerColor.Barbarians)
        {
            Turn.Slain.Add(by);
        }
    }

    public bool CanLose(bool attacker, UnitType type) =>
        Turn.Battle is { } battle
        && (battle.Stage == BattleStage.Casualties ? battle.Side(attacker).Last is { Losses: > 0 }
            : battle.Stage == BattleStage.Struck && battle.Side(attacker).Due > 0)
        && Fighters(battle, attacker).ContainsKey(type);

    /// <summary>
    /// A side says which of its units takes one of the hits, or goes to a card. After the last one a card takes before
    /// the dice, they are thrown.
    /// </summary>
    public bool Lose(bool attacker, UnitType type, Random? random = null)
    {
        if (!CanLose(attacker, type))
        {
            return false;
        }

        var battle = Turn.Battle!;
        Apply(() =>
        {
            if (battle.Stage != BattleStage.Struck)
            {
                Fall(battle, attacker, type);
                TakeOff(battle);
                return;
            }

            Yield(battle, attacker, type);
            // no dice of the round yet: the card took the unit before them
            if (battle.Attacker.Last is null)
            {
                Press(battle, random ?? Random.Shared);
            }
            else
            {
                CloseUnlessDue(battle);
            }

            Seal();
        });
        return true;
    }

    private void CloseRound(Battle battle)
    {
        var (attack, defence) = (battle.Attacker.Last!, battle.Defender.Last!);
        var lost = new[] { battle.Attacker, battle.Defender }
            .Where(side => side.Last!.Lost.Count > 0)
            .Select(side => new LogText(LogCode.AlsoLoses, side.Color, LogText.List(LogCode.Commas,
                side.Last!.Lost.GroupBy(t => t).Select(g => Some(g.Count(), g.Key)))));
        LogText round = new(LogCode.CombatRound, battle.Round, battle.Attacker.Color, attack.Value,
            battle.Defender.Color, defence.Value);
        Write(battle.Attacker.Color, null, LogText.Concat([round, .. lost]), []);

        foreach (var attacking in new[] { true, false })
        {
            // a manoeuvre that has cost the enemy a unit is worth a card
            if (battle.Side(attacking).CardPlayed == BattleCard.TacticalManeuver
                && battle.Side(!attacking).Last!.Lost.Count > 0)
            {
                var winner = battle.Side(attacking).Color;
                Write(winner, null, Cards is null
                    ? new(LogCode.MayDrawForManeuver)
                    : Drawn(CardHolder(battle, attacking) ?? winner, BattleCard.TacticalManeuver, CardKind.Action), []);
            }
        }

        var attackers = Fighters(battle, true).Count > 0;
        var defenders = Fighters(battle, false).Count > 0;
        if (EclipseEnds(battle, attackers, defenders))
        {
            return;
        }

        if (attackers && defenders)
        {
            battle.Stage = BattleStage.Decide;
        }
        else if (attackers)
        {
            Finish(battle, attackerWon: true);
        }
        else if (defenders || battle.Defender.Fallen == 0)
        {
            // a fortress without an army wins too, when the attacker falls in the first round
            Finish(battle, attackerWon: false);
        }
        else
        {
            Finish(battle, attackerWon: null);
        }
    }
}
