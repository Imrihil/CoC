namespace CoC.Game;

/// <summary>
/// What civilizations and leaders do to a battle: what adds to a throw, what is paid for before it, what may be done
/// about the dice once they are down, and what a battle or a captured city leaves behind.
/// </summary>
public sealed partial class GameState
{
    private const int MostImmortals = 4;

    /// <summary>The land units a ship of the player carries.</summary>
    public int ShipRoom(PlayerColor color) => Has(color, CivPower.Longships) ? ShipCapacity + 1 : ShipCapacity;

    // ----- what counts for a side -----

    private const int MostFromTribalWars = 4;

    private IEnumerable<(string Why, int Value)> CivBonuses(Battle battle, bool attacker)
    {
        var side = battle.Side(attacker);
        var color = side.Color;
        var enemy = battle.Side(!attacker).Color;
        var field = battle.Field;
        var hex = this[field];
        if (color == PlayerColor.Barbarians)
        {
            return [];
        }

        if (IsIbo(color))
        {
            return IboBonuses(battle, attacker);
        }

        var found = new List<(string, int)>();
        var own = Fighters(battle, attacker).Values.Sum();
        var theirs = Fighters(battle, !attacker).Values.Sum();
        var land = !battle.Naval;
        var city = land && hex.HasSettlement;
        var mine = city && hex.CityOwner == color;
        var near = () => Cities(color).Any(c => Steps(field, c) <= 2);

        void Add(string why, int value)
        {
            if (value != 0)
            {
                found.Add((why, value));
            }
        }

        if (land && enemy != PlayerColor.Barbarians && Has(color, CivPower.TribalWars))
        {
            Add(Tr("Wojny Plemienne", "Tribal Warfare"), Math.Min(MostFromTribalWars, _hexes.Count(h =>
                h.CityOwner == PlayerColor.Barbarians
                && Steps(field, h.Coord) <= 2)));
        }

        Add(Tr("Nieśmiertelni", "Immortals"), side.Immortals);

        // only in the first round against a fleet that has warships too
        if (battle.Naval && Has(color, CivPower.Biremes) && (battle.Round == 1 || !Uses(enemy, Advance.Warships)))
        {
            Add(Tr("Biremy", "Biremes"), 2);
        }

        // the towns of Jimmu count wherever he stands near
        if (mine && hex.CityElements.ContainsKey(CityElement.Fortress) && LeaderOnMap(color) == Leader.Jimmu
            && FindLeader(color) is { } emperor && Steps(emperor, field) <= 2)
        {
            Add(NameOfLeader(color), 2);
        }

        // what was paid for Go-Toba holds for the whole battle, whether he lives through it or not
        if (side.GoToba)
        {
            Add(Civilization.Japan.Leaders().First(l => l.Leader == Leader.GoToba).Name, 2);
        }

        // the tusks Akbar had sharpened stay sharp, whether he lives through the battle or not
        if (side.Akbar)
        {
            Add(Civilization.India.Leaders().First(l => l.Leader == Leader.Akbar).Name,
                Fighters(battle, attacker).GetValueOrDefault(UnitType.Elephant));
        }

        if (LeaderOnMap(color) is not { } leader || !IsWith(field, color, leader))
        {
            return found;
        }

        var value = leader switch
        {
            Leader.Nebuchadnezzar when attacker && city && hex.CityElements.ContainsKey(CityElement.Temple) => 2,
            Leader.Nabopolassar when enemy != PlayerColor.Barbarians && Cities(enemy).Count >= Cities(color).Count => 2,
            Leader.Boudica when AdvanceCount(enemy, AdvanceGroup.Warfare)
                                > AdvanceCount(color, AdvanceGroup.Warfare) => 2,
            Leader.Vercingetorix => _hexes.Where(h => Steps(field, h.Coord) <= 2)
                .Sum(h => h.Units.GetValueOrDefault((color, UnitType.Settler))),
            Leader.WuZetian when own >= theirs => 2,
            Leader.Ramses when attacker && city && !mine && SeasNextTo(field).Count > 0 => 2,
            Leader.Ramses when battle.Naval && enemy == PlayerColor.Barbarians => 2,
            Leader.Ithobaal when Cities(color)
                .Any(c => this[c].CityElements.ContainsKey(CityElement.Temple) && Steps(field, c) <= 2) => 2,
            Leader.Alexander => CityRegionsAway(color),
            Leader.Leonidas when land && theirs > own => 2 * (theirs - own),
            Leader.Pericles when battle.Naval => 2,
            Leader.Suiko when !attacker => 2,
            Leader.Hanno when battle.Naval => 2,
            Leader.Dido when !attacker && mine => 2,
            Leader.WakChanil when near() => 2,
            Leader.SiyajKak when attacker && city && battle.Round == 1 => hex.CitySize,
            Leader.Augustus when IsAbroad(color, field) => 2,
            Leader.Sulla when enemy == PlayerColor.Barbarians => 2,
            Leader.Gupta when CardsDenied(battle, attacker)
                              || (side.CardId is null && side.CardPlayed is null
                                  && (side.CardValue, side.CardCancels) == (0, 0)) => 2,
            Leader.Ragnar when attacker && land && battle.From is { } from && !this[from].IsLand => 2,
            _ => 0,
        };
        Add(NameOfLeader(color), value);
        return found;
    }

    // the card of the leader the color has, whether or not their figure is on the map
    private CivLeader? LeaderAt(PlayerColor color) =>
        CurrentLeader(color) is { } place && LeadersOf(color) is { Count: > 0 } leaders ? leaders[place] : null;

    private string NameOfLeader(PlayerColor color) => LeaderAt(color)?.Name ?? Labels.Of(UnitType.Leader);

    // the leader as the history keeps one: the name is put in where the line is shown
    private object LeaderTag(PlayerColor color) => (object?)LeaderAt(color)?.Leader ?? UnitType.Leader;

    // a card by its id and the name it goes by
    // the history keeps the name as the deck has it, whatever language it was made in
    private LogText CardText(string id, string name) =>
        new(LogCode.Card, id, Cards?.Deck.FirstOrDefault(card => card.Id == id)?.Kept(name) ?? name);

    /// <summary>Whether the side may play no card in the round about to be thrown.</summary>
    public bool IsDeniedCards(bool attacker) => Turn.Battle is { } battle && CardsDenied(battle, attacker);

    private bool CardsDenied(Battle battle, bool attacker)
    {
        var color = battle.Side(attacker).Color;
        var enemy = battle.Side(!attacker);
        var own = Fighters(battle, attacker).Values.Sum();
        return IboDeniesCards(battle, attacker)
               || (battle is { Round: 1, Naval: false } && !attacker && this[battle.Field].HasSettlement
                && IsWith(battle.Field, enemy.Color, Leader.Bleda))
               || (attacker && !battle.Naval && Has(enemy.Color, CivPower.Spartans)
                   && Fighters(battle, false).Values.Sum() < own)
               || (battle is { Round: 1, TrojanHorse: true } && !attacker)
               || (IsWith(battle.Field, color, Leader.Xerxes) && own > ArmyLimit);
    }

    // ----- what is chosen and paid for before the dice -----

    private Price CivPreparationPrice(Battle battle, bool attacker)
    {
        var side = battle.Side(attacker);
        var price = Price.Free;
        price += Price.Of(side.Immortals, Resource.CultureToken);
        if (side.Akbar && !side.AkbarPaid)
        {
            price += Price.Resources(ore: 1);
        }

        if (side.GoToba && !side.GoTobaPaid)
        {
            price += Price.Resources(ore: 1);
        }

        return price;
    }

    public bool CanUseImmortals(bool attacker) =>
        Turn.Battle is { Stage: BattleStage.Throw } battle && Has(battle.Side(attacker).Color, CivPower.Immortals);

    public bool CanSetImmortals(bool attacker, int culture)
    {
        if (!CanUseImmortals(attacker) || Turn.Battle!.CardsUp || culture is < 0 or > MostImmortals)
        {
            return false;
        }

        var side = Turn.Battle!.Side(attacker);
        var before = side.Immortals;
        return Affords(attacker, () => side.Immortals = culture, () => side.Immortals = before);
    }

    public bool SetImmortals(bool attacker, int culture)
    {
        if (!CanSetImmortals(attacker, culture))
        {
            return false;
        }

        var side = Turn.Battle!.Side(attacker);
        var before = side.Immortals;
        return Prepare(attacker, () => side.Immortals = culture, () => side.Immortals = before);
    }

    private bool Leads(bool attacker, Leader leader) =>
        Turn.Battle is { Stage: BattleStage.Throw } battle
        && IsWith(battle.Field, battle.Side(attacker).Color, leader);

    public bool CanUseAkbar(bool attacker) =>
        // decided before the battle begins
        Leads(attacker, Leader.Akbar) && Turn.Battle!.Round == 1 && !Turn.Battle!.Side(attacker).AkbarPaid
                                      && Fighters(attacker).ContainsKey(UnitType.Elephant);

    public bool UseAkbar(bool attacker, bool use)
    {
        if (!CanUseAkbar(attacker) || Turn.Battle!.CardsUp)
        {
            return false;
        }

        var side = Turn.Battle!.Side(attacker);
        var before = side.Akbar;
        return Prepare(attacker, () => side.Akbar = use, () => side.Akbar = before);
    }

    public bool CanUseGoToba(bool attacker) =>
        Leads(attacker, Leader.GoToba) && Turn.Battle!.Round == 1 && !Turn.Battle.Side(attacker).GoTobaPaid;

    public bool UseGoToba(bool attacker, bool use)
    {
        if (!CanUseGoToba(attacker) || Turn.Battle!.CardsUp)
        {
            return false;
        }

        var side = Turn.Battle!.Side(attacker);
        var before = side.GoToba;
        return Prepare(attacker, () => side.GoToba = use, () => side.GoToba = before);
    }

    // ----- what may be done about the dice -----

    /// <summary>Whether the side can still do something about what it threw, or say it will not.</summary>
    public bool HasOffer(bool attacker) =>
        Turn.Battle is { Stage: BattleStage.Boost } battle
        && (IsOffered(battle, attacker) || IsWardOffered(battle, attacker) || IsFireworksOffered(battle, attacker)
            || IsElephantOffered(battle, attacker));

    /// <summary>Whether the side is asked what its elephants' dice do: stop a hit, or count for their value.</summary>
    public bool CanSpareElephant(bool attacker) =>
        Turn.Battle is { Stage: BattleStage.Boost } battle && IsElephantOffered(battle, attacker);

    /// <summary>Lets an elephant's die count for its value, or has the elephant stop a hit with it again.</summary>
    public bool ToggleElephant(bool attacker, int die)
    {
        if (!CanSpareElephant(attacker))
        {
            return false;
        }

        var battle = Turn.Battle!;
        var dice = battle.Side(attacker).Last!.Dice;
        if (die < 0 || die >= dice.Count || !dice[die].IsElephants)
        {
            return false;
        }

        Apply(() =>
        {
            var thrown = battle.Side(attacker).Last!;
            thrown.Dice[die] = thrown.Dice[die] with { Spared = !thrown.Dice[die].Spared };
            Score(battle);
        });
        return true;
    }

    // only a player chooses, and is asked only when counting a die instead would cost the enemy more; barbarians and
    // an IBO always block
    private bool IsElephantOffered(Battle battle, bool attacker)
    {
        var color = battle.Side(attacker).Color;
        if (color == PlayerColor.Barbarians || IsIbo(color)
            || battle.Side(attacker).Last is not { ElephantsSettled: false } thrown)
        {
            return false;
        }

        var woken = Enumerable.Range(0, thrown.Dice.Count).Where(i => thrown.Dice[i].IsElephants).ToList();
        if (woken.Count == 0)
        {
            return false;
        }

        var lying = thrown.Dice;

        // what the enemy loses with those of the elephants' dice counting, and the arena's point where it is on offer
        int Toll(int counted)
        {
            thrown.Dice = [.. lying];
            for (var i = 0; i < woken.Count; i++)
            {
                thrown.Dice[woken[i]] = lying[woken[i]] with { Spared = (counted & (1 << i)) != 0 };
            }

            Score(battle);
            var hits = (thrown.Value + (IsOffered(battle, attacker) ? 1 : 0)) / 5;
            return Math.Clamp(hits - battle.Side(!attacker).Last!.Cancels, 0, Fighters(battle, !attacker).Values.Sum());
        }

        var blocking = Toll(0);
        var more = Enumerable.Range(1, (1 << woken.Count) - 1).Any(counted => Toll(counted) > blocking);
        thrown.Dice = lying;
        Score(battle);
        return more;
    }

    // Qin and Pygmalion pay culture to have one more hit cancelled, once a battle
    private int WardCulture(Battle battle, bool attacker)
    {
        var color = battle.Side(attacker).Color;
        if (IsWith(battle.Field, color, Leader.Qin))
        {
            return 2;
        }

        return !attacker && IsWith(battle.Field, color, Leader.Pygmalion)
                         && this[battle.Field].CityOwner == color
            ? 1
            : 0;
    }

    private bool IsWardOffered(Battle battle, bool attacker)
    {
        var side = battle.Side(attacker);
        var culture = WardCulture(battle, attacker);
        return culture > 0 && !side.Warded && side.Last is { Declined: false }
               && battle.Side(!attacker).Last!.Hits > side.Last.Cancels
               && Fighters(battle, attacker).Count > 0
               && Spendable(side.Color, Resource.CultureToken) >= culture;
    }

    /// <summary>The culture it takes to cancel a hit, when the side can.</summary>
    public int WardCost(bool attacker) =>
        Turn.Battle is { Stage: BattleStage.Boost } battle && IsWardOffered(battle, attacker)
            ? WardCulture(battle, attacker)
            : 0;

    /// <summary>Whose doing the cancelled hit is.</summary>
    public string Warder(bool attacker) =>
        Turn.Battle is { } battle ? NameOfLeader(battle.Side(attacker).Color) : "";

    public bool Ward(bool attacker)
    {
        var culture = WardCost(attacker);
        if (culture == 0)
        {
            return false;
        }

        var battle = Turn.Battle!;
        var side = battle.Side(attacker);
        Apply(() =>
        {
            var stock = StockOf(side.Color);
            Spend(side.Color, Resource.CultureToken, culture);
            Write(side.Color, null, new(LogCode.Blocks, LeaderTag(side.Color)), Changes(side.Color, stock));
            (side.Warded, side.Last!.Ward) = (true, true);
            // what Pygmalion paid comes back with a won battle
            side.Refund = LeaderOnMap(side.Color) == Leader.Pygmalion;
            Score(battle);
            AfterThrow(battle);
        });
        return true;
    }

    // the fireworks of China: a hit of the first round stopped for ore and wood, once the dice show there is one
    private static Price FireworksPrice => Price.Resources(ore: 1, wood: 1);

    private bool IsFireworksOffered(Battle battle, bool attacker)
    {
        var side = battle.Side(attacker);
        return battle.Round == 1 && !side.Fireworks && side.Last is { Declined: false }
               && Has(side.Color, CivPower.Fireworks)
               && battle.Side(!attacker).Last!.Hits > side.Last.Cancels
               && Fighters(battle, attacker).Count > 0
               && CanPay(side.Color, FireworksPrice);
    }

    public bool CanUseFireworks(bool attacker) =>
        Turn.Battle is { Stage: BattleStage.Boost } battle && IsFireworksOffered(battle, attacker);

    public bool UseFireworks(bool attacker)
    {
        if (!CanUseFireworks(attacker))
        {
            return false;
        }

        var battle = Turn.Battle!;
        var side = battle.Side(attacker);
        Apply(() =>
        {
            var stock = StockOf(side.Color);
            Pay(side.Color, FireworksPrice);
            Write(side.Color, null, new(LogCode.Fireworks), Changes(side.Color, stock));
            side.Fireworks = true;
            Score(battle);
            AfterThrow(battle);
        });
        return true;
    }

    // what goes by itself once nobody has anything more to say about the throw
    private void SettlePowers(Battle battle)
    {
        foreach (var attacker in new[] { true, false })
        {
            var side = battle.Side(attacker);
            var thrown = side.Last!;
            int Coming() => battle.Side(!attacker).Last!.Hits - thrown.Cancels;

            // an elephant that may either block or count blocks when that saves a unit
            while (Coming() > 0 && thrown.Dice.FindIndex(d => d is { Used: true, Optional: true }) is >= 0 and var at)
            {
                thrown.Dice[at] = thrown.Dice[at] with { Optional = false };
                Score(battle);
            }

            if (Coming() > 0 && !thrown.Ward && IsWith(battle.Field, side.Color, Leader.Ahuitzotl)
                && !Cities(side.Color).Any(city => Steps(battle.Field, city) <= 2))
            {
                thrown.Ward = true;
                Score(battle);
            }
        }
    }

    /// <summary>
    /// Who may pay to say where the barbarians go: the Huns, when they drew the card themselves. Their armies then
    /// march a field in any direction.
    /// </summary>
    public IReadOnlyList<PlayerColor> CanSteerBarbarians =>
        Turn.Raid is { Step: RaidStep.March } raid && !IsFighting && MaySteer(raid) ? [raid.Player] : [];

    private bool MaySteer(Raid raid) =>
        raid is { Hired: false, Steered: false, Declined: false } && Has(raid.Player, CivPower.HunTribes)
        && Amount(raid.Player, Resource.Gold) + Spendable(raid.Player, Resource.CultureToken) > 0;

    /// <summary>Whether only steering could move an army, so the Huns are also given the choice not to.</summary>
    public bool CanDeclineSteering
    {
        get
        {
            if (CanSteerBarbarians.Count == 0 || Turn.Raid is not { } raid)
            {
                return false;
            }

            var near = LandDistances(Cities(raid.Player));
            return raid.Fields.All(from => Targets(raid, from, near).Count == 0);
        }
    }

    public bool DeclineSteering()
    {
        if (!CanDeclineSteering)
        {
            return false;
        }

        Keep(() =>
        {
            Turn.Raid!.Declined = true;
            MoveOnRaid();
        });
        return true;
    }

    public bool SteerBarbarians(PlayerColor player, Resource with)
    {
        if (!CanSteerBarbarians.Contains(player) || with is not (Resource.Gold or Resource.CultureToken)
                                                 || Spendable(player, with) < 1)
        {
            return false;
        }

        Keep(() =>
        {
            var stock = StockOf(player);
            Spend(player, with);
            Turn.Raid!.Steered = true;
            Write(player, null, new(LogCode.HunsSteer), Changes(player, stock));
        });
        return true;
    }

    // ----- between the rounds -----

    public bool CanSacrificeDido =>
        Turn.Battle is { Stage: BattleStage.Decide, Naval: false } battle && (battle.From ?? battle.Origin) is not null
        && IsWith(battle.Field, battle.Defender.Color, Leader.Dido)
        && this[battle.Field].CityOwner == battle.Defender.Color;

    /// <summary>The queen gives herself up, and the attackers have to go back.</summary>
    public bool SacrificeDido()
    {
        if (!CanSacrificeDido)
        {
            return false;
        }

        var battle = Turn.Battle!;
        Apply(() =>
        {
            TakeUnits(this[battle.Field], battle.Defender.Color, UnitType.Leader, 1);
            RememberLost(battle.Defender.Color);
            if (HasPieceLeft(battle.Defender.Color, UnitType.Infantry))
            {
                PutUnits(this[battle.Field], battle.Defender.Color, UnitType.Infantry, 1);
            }

            Write(battle.Defender.Color, null, new(LogCode.DidoSacrifice), []);
            DrawBack(battle);
        });
        return true;
    }

    // the side with Viriatus, when it may send somebody away
    private bool? Expeller =>
        Turn.Battle is { Stage: BattleStage.Decide, Naval: false } battle
            ? new[] { true, false }.Cast<bool?>().FirstOrDefault(a =>
                IsWith(battle.Field, battle.Side(a!.Value).Color, Leader.Viriatus)
                && battle.Side(a.Value).Expelled < battle.Round
                && Spendable(battle.Side(a.Value).Color, Resource.MoodToken) >= 2)
            : null;

    /// <summary>Which enemy unit Viriatus may send to which of the fields around the battle.</summary>
    public IReadOnlyList<(UnitType Type, HexSide Side)> ExpelChoices
    {
        get
        {
            if (Expeller is not { } attacker)
            {
                return [];
            }

            var battle = Turn.Battle!;
            var open = Enum.GetValues<HexSide>().Where(s =>
            {
                var to = battle.Field.Neighbour(s);
                return Contains(to) && this[to] is { IsLand: true, IsHidden: false, HasSettlement: false }
                       && this[to].Units.Count == 0;
            }).ToList();
            // out of a city of an IBO the unit does not go to a field but to another city of its own
            if (ExpelsToCity(battle, attacker))
            {
                var owner = battle.Side(!attacker).Color;
                return
                [
                    .. Fighters(battle, !attacker).Keys
                        .Where(t => IboShelter(owner, battle.Field, t) is not null)
                        .Select(t => (t, HexSide.UpLeft)),
                ];
            }

            return
            [
                .. Fighters(battle, !attacker).Keys.SelectMany(t => open.Select(s => (t, s))),
            ];
        }
    }

    private bool ExpelsToCity(Battle battle, bool expeller) =>
        IsIbo(battle.Side(!expeller).Color) && this[battle.Field].CityOwner == battle.Side(!expeller).Color;

    /// <summary>Whether Viriatus sends the unit to another city of an IBO, not to a field next to the battle.</summary>
    public bool ExpelsToAnotherCity =>
        Turn.Battle is { } battle && Expeller is { } attacker && ExpelsToCity(battle, attacker);

    public bool Expel(UnitType type, HexSide side)
    {
        if (!ExpelChoices.Contains((type, side)))
        {
            return false;
        }

        var attacker = Expeller!.Value;
        var battle = Turn.Battle!;
        var (mine, theirs) = (battle.Side(attacker), battle.Side(!attacker));
        var to = ExpelsToCity(battle, attacker) ? IboShelter(theirs.Color, battle.Field, type)!.Value
            : battle.Field.Neighbour(side);
        Apply(() =>
        {
            var stock = StockOf(mine.Color);
            Spend(mine.Color, Resource.MoodToken, 2);
            Write(mine.Color, null, new(LogCode.Viriatus, type, theirs.Color),
                Changes(mine.Color, stock));
            mine.Expelled = battle.Round;
            MoveUnits(this[battle.Field], this[to], theirs.Color, type, 1);
            if (theirs.Color == Turn.Current)
            {
                Forget(battle.Field, type, 1);
                Turn.Tired.Add(new UnitsAt(to, type, 1));
            }

            if (Fighters(battle, !attacker).Count == 0)
            {
                Finish(battle, attackerWon: attacker);
            }
        });
        return true;
    }

    // ----- what a battle leaves -----

    // Embalming gives culture for a leader lost, however much there already is
    private void MournLeader(PlayerColor color)
    {
        RememberLost(color);
        if (!Has(color, CivPower.Embalming))
        {
            return;
        }

        var stock = StockOf(color);
        Gain(color, Resource.CultureToken);
        Write(color, null, new(LogCode.Embalming), Changes(color, stock));
    }

    private void CivAfterBattle(Battle battle, bool? attackerWon)
    {
        // where no card was revealed nothing was fought, but it was a battle all the same
        var fought = battle.WasFought();
        foreach (var attacking in new[] { true, false })
        {
            var side = battle.Side(attacking);
            var color = side.Color;
            if (color == PlayerColor.Barbarians)
            {
                continue;
            }

            var won = attackerWon == attacking;
            var enemy = battle.Side(!attacking);
            var stock = StockOf(color);
            if (Has(color, CivPower.Embalming) && Amount(color, Resource.CultureToken) < 5)
            {
                Gain(color, Resource.CultureToken);
            }

            if (!fought)
            {
                if (Changes(color, stock) is { Count: > 0 } gained)
                {
                    Write(color, null, new(LogCode.AfterBattle), gained);
                }

                continue;
            }

            if (IsIbo(color))
            {
                IboAfterBattle(battle, attacking);
            }

            if (won && !battle.Naval && enemy.Taken > 0 && Has(color, CivPower.Captives))
            {
                Gain(color, Resource.Captive, enemy.Taken);
            }

            if (won && Has(color, CivPower.SlaveEconomy))
            {
                Gain(color, Resource.Gold);
                Gain(color, Resource.MoodToken);
            }

            if (won && battle is { Round: 1, Naval: false } && enemy.Fallen > 0
                && IsWith(battle.Field, color, Leader.SunTzu))
            {
                Gain(color, Resource.CultureToken);
                Gain(color, Resource.MoodToken);
            }

            if (won && side.Refund)
            {
                Gain(color, Resource.CultureToken);
            }

            if (Changes(color, stock) is { Count: > 0 } changes)
            {
                Write(color, null, new(LogCode.AfterBattle), changes);
            }

            if (!battle.Naval && side.Fallen >= 2 && Has(color, CivPower.Runestones)
                && HasPieceLeft(color, CityElement.Obelisk))
            {
                Turn.Runestones.Add(color);
                Write(color, null, new(LogCode.Runestone), []);
            }
        }
    }

    // what a leader or a civilization makes of a city just taken
    private void CivAfterCapture(HexCoord field, PlayerColor attacker, PlayerColor owner, Mood before, bool influenced,
        bool temple)
    {
        var hex = this[field];
        var stands = hex.CityOwner == attacker;
        // what some leaders do with a city just taken
        if (stands && attacker == Turn.Current)
        {
            Turn.Conquest = field;
        }

        var stock = StockOf(attacker);
        if (IsWith(field, attacker, Leader.Rugila))
        {
            if (_hexes.Any(h => h.CityOwner is { } other && other != attacker
                                && Steps(field, h.Coord) <= 2))
            {
                Gain(attacker, Resource.Gold, 2);
            }

            if (stands && owner == PlayerColor.Barbarians)
            {
                hex.Mood = Mood.Happy;
            }
        }

        if (stands && influenced && IsWith(field, attacker, Leader.Ithobaal))
        {
            hex.Mood = Mood.Happy;
        }

        if (before != Mood.Angry && IsWith(field, attacker, Leader.Ragnar))
        {
            Gain(attacker, Resource.Gold, 2);
        }

        if (IsWith(field, attacker, Leader.Ashoka))
        {
            Gain(attacker, Resource.CultureToken, temple ? 2 : 1);
        }

        if (stands && Has(attacker, CivPower.Provinces))
        {
            if (hex.Mood == Mood.Angry)
            {
                hex.Mood = Mood.None;
            }

            Turn.Aftermath.Add(new Aftermath(AftermathKind.Province, attacker, Field: field));
        }

        hex.Version++;
        // Cleopatra's offerings go with the city
        Turn.Offerings.RemoveAll(city => city == field);
        // and so does the druids' token under a settlement that changes hands
        Turn.Druids.RemoveAll(token => token.Field == field);
        if (Changes(attacker, stock) is { Count: > 0 } changes)
        {
            Write(attacker, null, new(LogCode.Spoils), changes);
        }

        if (Has(attacker, CivPower.Stelae))
        {
            Offer(attacker, new(LogCode.StelaeConquest), new ResourceChange(Resource.CultureToken, 1),
                new ResourceChange(Resource.Ideas, 1));
        }

        Avenge(owner);
    }

    // Nabopolassar answers every city lost with an infantry at his side
    private void Avenge(PlayerColor owner)
    {
        if (LeaderOnMap(owner) != Leader.Nabopolassar || FindLeader(owner) is not { } at)
        {
            return;
        }

        var hex = this[at];
        if (!hex.IsLand || !HasPieceLeft(owner, UnitType.Infantry))
        {
            return;
        }

        // with no room beside him it goes to a city of the owner's choosing
        if (hex.ArmySize >= ArmyLimitOn(hex))
        {
            Turn.Aftermath.Add(new Aftermath(AftermathKind.Avenger, owner));
            return;
        }

        PutUnits(hex, owner, UnitType.Infantry, 1);
        hex.Version++;
        Write(owner, null, new(LogCode.Nabopolassar), []);
    }

    private bool CanCalm(PlayerColor player, HexCoord city) =>
        this[city].CityOwner == player
        && this[city].Mood != Mood.Happy && Spendable(player, Resource.CultureToken) > 0;

    // a province made happy for a culture token
    private void Calm(PlayerColor player, HexCoord city)
    {
        var stock = StockOf(player);
        Spend(player, Resource.CultureToken);
        this[city].Mood = Mood.Happy;
        this[city].Version++;
        Write(player, null, new(LogCode.Province, StoredCityName(city)), Changes(player, stock));
        Turn.Aftermath.RemoveAt(0);
    }
}
