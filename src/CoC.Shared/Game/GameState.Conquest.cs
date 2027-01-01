namespace CoC.Game;

// how a battle starts and ends: the spoils, the captured city and what is left to say
public sealed partial class GameState
{
    // ----- how it ends -----

    // the current player's units, or the barbarians marching, have just got to a field with an enemy on it
    private void Engage(HexCoord field, HexCoord? from, PlayerColor? by = null, HexCoord? origin = null)
    {
        var hex = this[field];
        var attacker = by ?? Turn.Current;
        // a player's units before the barbarians', whose ships may be there as the player's allies
        var defender = hex.Units.Keys.Where(u => u.Color != attacker)
                           .OrderBy(u => u.Color == PlayerColor.Barbarians).Select(u => (PlayerColor?)u.Color)
                           .FirstOrDefault()
                       ?? hex.CityElements[CityElement.Settlement];
        IboRoads(field, defender);
        var battle = new Battle
        {
            Field = field,
            From = from,
            Origin = origin,
            Naval = !hex.IsLand,
            Attacker = new BattleSide { Color = attacker },
            Defender = new BattleSide { Color = defender },
        };
        LogText opening = hex.HasSettlement
            ? new(LogCode.BattleForCity, StoredCityName(field), attacker, defender)
            : new(battle.Naval ? LogCode.NavalBattle : LogCode.Battle, attacker, defender);
        Write(attacker, null, opening, []);

        foreach (var attacking in new[] { true, false })
        {
            // what costs nothing is taken up without asking
            battle.Side(attacking).SteelWeapons = !battle.Naval && SteelIsFree(battle, attacking)
                                                  && Uses(battle.Side(attacking).Color, Advance.SteelWeapons);
        }

        battle.Defended = Fighters(battle, false).Count > 0;
        foreach (var attacking in new[] { true, false })
        {
            var side = battle.Side(attacking);
            side.Strength = Fighters(battle, attacking).Values.Sum();
            side.Led = hex.Units.ContainsKey((side.Color, UnitType.Leader));
        }

        // the great wall beats barbarians that come against a city of its owner, with no throw
        if (attacker == PlayerColor.Barbarians && hex.CityOwner == defender && HasWonder(defender, Wonder.Wall))
        {
            foreach (var (type, count) in Fighters(battle, true))
            {
                TakeUnits(hex, attacker, type, count);
                battle.Attacker.Fallen += count;
            }

            Write(defender, null, new(LogCode.WallWins, Wonder.Wall), []);
            Finish(battle, attackerWon: false);
            return;
        }

        DarkenSky(battle);

        // barbarians whose attack can be called off wait, even at a city nobody guards
        if (Fighters(battle, false).Count == 0 && !FortressStands(battle))
        {
            // nobody stands in the way, so there is nothing to throw for
            Finish(battle, attackerWon: true);
        }
        else
        {
            Turn.Battle = battle;
        }
    }

    // the battle is over; null when both sides lost all they had
    private void Finish(Battle battle, bool? attackerWon)
    {
        var (attacker, defender) = (battle.Attacker.Color, battle.Defender.Color);
        battle.Winner = attackerWon is { } side ? battle.Side(side).Color : null;
        // with nothing revealed there is nothing to show
        (Turn.Battle, Turn.Fought) = (null, battle.WasFought() ? battle : null);
        AwardEclipse(battle, attackerWon == true);
        var hex = this[battle.Field];
        var temple = hex.HasSettlement && hex.CityElements.ContainsKey(CityElement.Temple);

        // beating an army on one's own turn is what some cards wait for
        if (!battle.Naval && battle.Winner == Turn.Current && (attackerWon == false || battle.Defended))
        {
            Turn.Victory = true;
            Turn.Wins++;
        }

        if (battle.Winner is { } winner)
        {
            Write(winner, null, new(LogCode.Wins, winner), []);
        }
        else
        {
            Write(attacker, null, new(LogCode.NoWinner), []);
        }

        var settlersLost = LoseEscorted(battle, attackerWon);
        Tire(battle);
        RewardForBarbarians(battle, attackerWon);
        PirateSpoils(battle);
        CivAfterBattle(battle, attackerWon);
        OfferRecovery(battle);
        var judged = Judge(battle, attackerWon);
        if (!battle.Naval && attackerWon == true)
        {
            if (IsIbo(attacker))
            {
                IboConquer(battle);
            }
            else if (attacker == PlayerColor.Barbarians)
            {
                Overrun(battle.Field);
            }
            else
            {
                Capture(battle.Field, attacker, battle.Defended);
            }
        }

        // a fanatic who loses the battle for a city with a temple gets an infantry for it
        if (temple && attackerWon is { } outcome)
        {
            var loser = outcome ? defender : attacker;
            if (loser != PlayerColor.Barbarians && Uses(loser, Advance.Fanaticism))
            {
                Turn.Aftermath.Add(new Aftermath(AftermathKind.Fanatic, loser));
            }
        }

        SettleBattle(battle, attackerWon, settlersLost, judged);
        if (battle.Defender.Withdrawn is { } army)
        {
            ComeBack(defender, army);
        }

        Prune();
    }

    // settlers go with the last of the army they were with; at sea it is the room on the ships that is lost
    private List<PlayerColor> LoseEscorted(Battle battle, bool? attackerWon)
    {
        var (attacker, defender) = (battle.Attacker.Color, battle.Defender.Color);
        List<PlayerColor> lost = [];
        if (battle.Naval)
        {
            Overload(battle.Field, attacker, defender);
            Overload(battle.Field, defender, attacker);
            return lost;
        }

        if (attackerWon != true && LoseSettlers(battle.Field, attacker))
        {
            lost.Add(attacker);
        }

        if (attackerWon != false && LoseSettlers(battle.Field, defender))
        {
            lost.Add(defender);
        }

        return lost;
    }

    // who fought stays for the turn, attacking or attacked; at sea that is the ships, and what they carry may still
    // land. Only whose turn it is could move at all, so only theirs are noted.
    private void Tire(Battle battle)
    {
        var color = Turn.Current;
        if (battle.Attacker.Color != color && battle.Defender.Color != color)
        {
            return;
        }

        foreach (var (type, count) in this[battle.Field].Units.Where(u => u.Key.Color == color)
                     .Select(u => (u.Key.Type, u.Value)).ToList())
        {
            if (!battle.Naval || type == UnitType.Ship)
            {
                Turn.Tired.RemoveAll(u => u.Field == battle.Field && u.Type == type);
                Turn.Tired.Add(new UnitsAt(battle.Field, type, count));
            }
        }
    }

    // beating barbarians on land is worth gold, also when it was they who attacked
    private void RewardForBarbarians(Battle battle, bool? attackerWon)
    {
        if (battle.Naval || attackerWon is not { } won)
        {
            return;
        }

        var (victor, beaten) = won ? (battle.Attacker, battle.Defender) : (battle.Defender, battle.Attacker);
        if (beaten.Color != PlayerColor.Barbarians || beaten.Fallen == 0)
        {
            return;
        }

        var stock = StockOf(victor.Color);
        Gain(victor.Color, Resource.Gold);
        Write(victor.Color, null, new(LogCode.BeatsBarbarians), Changes(victor.Color, stock));
    }

    private bool LoseSettlers(HexCoord field, PlayerColor color)
    {
        var count = this[field].Units.GetValueOrDefault((color, UnitType.Settler));
        if (count == 0)
        {
            return false;
        }

        TakeUnits(this[field], color, UnitType.Settler, count);
        Write(color, null, new(LogCode.Loses, color, Some(count, UnitType.Settler)), []);
        return true;
    }

    // every sunken pirate ship is worth gold and a token, whoever won
    private void PirateSpoils(Battle battle)
    {
        // an ally's pirates are worth nothing to who beats them
        var sunk = battle.Defender.Color == PlayerColor.Barbarians ? battle.Defender.Fallen : 0;
        if (!battle.Naval || battle.Attacker.Color == PlayerColor.Barbarians || sunk == 0)
        {
            return;
        }

        var player = battle.Attacker.Color;
        var stock = StockOf(player);
        Gain(player, Resource.Gold, sunk);
        Write(player, null, new(LogCode.SinksPirates), Changes(player, stock));
        Turn.Aftermath.Add(new Aftermath(AftermathKind.Pirate, player, sunk));
    }

    private int Excess(HexCoord field, PlayerColor color) =>
        Cargo(this[field], color) - ShipRoom(color) * Hulls(this[field], color);

    // ships carry two land units each: what is left without room goes, as its owner chooses
    private void Overload(HexCoord field, PlayerColor color, PlayerColor enemy)
    {
        var hex = this[field];
        var excess = Excess(field, color);
        if (excess <= 0)
        {
            return;
        }

        var carried = hex.Units.Keys.Where(u => u.Color == color && u.Type != UnitType.Ship)
            .Select(u => u.Type).ToList();
        if (carried.Count > 1 && excess < Cargo(hex, color))
        {
            Turn.Aftermath.Add(new Aftermath(AftermathKind.Cargo, color, excess, field, enemy));
            return;
        }

        foreach (var type in carried)
        {
            var count = Math.Min(excess, hex.Units.GetValueOrDefault((color, type)));
            for (var i = 0; i < count; i++)
            {
                Sink(field, color, type, enemy);
            }

            excess -= count;
        }
    }

    private void Sink(HexCoord field, PlayerColor color, UnitType type, PlayerColor enemy)
    {
        TakeUnits(this[field], color, type, 1);
        if (color == Turn.Current)
        {
            Forget(field, type, 1);
        }

        if (type == UnitType.Leader)
        {
            Slay(enemy);
            MournLeader(color);
        }

        Write(color, null, new(LogCode.LosesNoRoom, color, type), []);
    }

    // what taking a city brings: a piece of gold for its size, one more for a happy one, and one alone from the
    // barbarians or an angry city
    internal static int CityGold(PlayerColor owner, Hex hex) =>
        owner == PlayerColor.Barbarians || hex.Mood == Mood.Angry ? 1 : hex.CitySize + (hex.Mood == Mood.Happy ? 1 : 0);

    // the city goes over to who took it, and gold with it
    private void Capture(HexCoord field, PlayerColor attacker, bool defended)
    {
        var hex = this[field];
        if (hex.CityOwner is not { } owner || owner == attacker)
        {
            return;
        }

        if (attacker == Turn.Current)
        {
            Turn.TookCity = true;
            Turn.Walkovers += defended ? 0 : 1;
            Turn.FreshConquest = true;
            if (owner != PlayerColor.Barbarians)
            {
                Turn.Plundered.Add(owner);
            }
        }

        var stock = StockOf(attacker);
        var name = StoredCityName(field);
        var before = hex.Mood;
        var influenced = hex.CityElements.Values.Contains(attacker);
        var temple = hex.CityElements.ContainsKey(CityElement.Temple);
        var gold = CityGold(owner, hex);
        LogText told;
        if (!HasPieceLeft(attacker, CityElement.Settlement))
        {
            // with no settlement to put in its place the whole city goes, every element of it paid for besides
            gold += hex.CityElements.Count + hex.Wonders.Count;
            Perish(hex.Wonders);
            hex.Raze();
            told = new(LogCode.DestroysCity, attacker, name, owner);
        }
        else
        {
            // buildings under somebody else's influence keep their color, and an obelisk always does; what there is no
            // piece for is lost
            foreach (var element in hex.CityElements
                         .Where(e => e.Value == owner && e.Key != CityElement.Obelisk
                                     // a port of the Phoenicians has the power of an obelisk
                                     && !(e.Key == CityElement.Port && Has(owner, CivPower.CityIndependence)))
                         .Select(e => e.Key).ToList())
            {
                if (HasPieceLeft(attacker, element))
                {
                    hex.MutableCityElements[element] = attacker;
                }
                else
                {
                    hex.MutableCityElements.Remove(element);
                    gold++;
                }
            }

            HandWonders(hex, attacker);

            hex.Mood = Mood.Angry;
            NameTakenVillage(hex);
            var renamed = StoredCityName(field);
            told = new(LogCode.TakesCity, attacker, name, owner);
            told = renamed == name ? told : LogText.Concat(told, new(LogCode.NowCalled, renamed));
        }

        hex.Version++;
        Gain(attacker, Resource.Gold, gold);
        Write(attacker, null, told, Changes(attacker, stock));
        if (IsIbo(owner))
        {
            LoseCity(owner, field, before);
        }
        else if (owner != PlayerColor.Barbarians)
        {
            Turn.Aftermath.Add(new Aftermath(AftermathKind.Refugee, owner));
        }

        CivAfterCapture(field, attacker, owner, before, influenced, temple);
    }

    // ----- what is left to be said -----

    /// <summary>The cities the settler, or the infantry, of what is being said can be put in.</summary>
    public IReadOnlyList<HexCoord> AftermathCities() =>
        Aftermath is { } open ? CitiesFor(open) : [];

    private IReadOnlyList<HexCoord> CitiesFor(Aftermath open) => open.Kind switch
    {
        AftermathKind.Refugee when HasPieceLeft(open.Player, UnitType.Settler) =>
        [
            .. Cities(open.Player)
                .Where(c => this[c].Units.GetValueOrDefault((open.Player, UnitType.Settler)) < SettlerLimit),
        ],
        AftermathKind.Fanatic or AftermathKind.Avenger when HasPieceLeft(open.Player, UnitType.Infantry) =>
            [.. Cities(open.Player).Where(c => this[c].ArmySize < ArmyLimitOn(this[c]))],
        AftermathKind.Province when open.Field is { } field && Contains(field) && CanCalm(open.Player, field) =>
            [field],
        _ => [],
    };

    public bool SettleAftermath(HexCoord city)
    {
        if (Aftermath is not { } open || !CitiesFor(open).Contains(city))
        {
            return false;
        }

        if (open.Kind == AftermathKind.Province)
        {
            Apply(() => Calm(open.Player, city));
            return true;
        }

        var type = open.Kind == AftermathKind.Refugee ? UnitType.Settler : UnitType.Infantry;
        Apply(() =>
        {
            PutUnits(this[city], open.Player, type, 1);
            Write(open.Player, null, new(LogCode.ArrivesIn, type, StoredCityName(city)), []);
            Turn.Aftermath.RemoveAt(0);
            Prune();
        });
        return true;
    }

    /// <summary>A settler or an infantry offered need not be taken.</summary>
    public bool SkipAftermath()
    {
        if (Aftermath is not
            {
                Kind: AftermathKind.Refugee or AftermathKind.Fanatic or AftermathKind.Avenger or AftermathKind.Province,
            })
        {
            return false;
        }

        Apply(() => Turn.Aftermath.RemoveAt(0));
        return true;
    }

    public bool CanDrop(UnitType type) =>
        Aftermath is { Kind: AftermathKind.Cargo, Field: { } field } open && type != UnitType.Ship
        && this[field].Units.ContainsKey((open.Player, type));

    public bool DropCargo(UnitType type)
    {
        if (!CanDrop(type))
        {
            return false;
        }

        var open = Aftermath!;
        Apply(() =>
        {
            Sink(open.Field!.Value, open.Player, type, open.Enemy ?? PlayerColor.Barbarians);
            Turn.Aftermath[0] = open with { Count = open.Count - 1 };
            if (open.Count == 1)
            {
                Turn.Aftermath.RemoveAt(0);
            }

            Prune();
        });
        return true;
    }

    public bool TakePirateToken(Resource token)
    {
        if (Aftermath is not { Kind: AftermathKind.Pirate } open || !token.IsToken())
        {
            return false;
        }

        Apply(() =>
        {
            var stock = StockOf(open.Player);
            Gain(open.Player, token);
            Write(open.Player, null, new(LogCode.PirateToken), Changes(open.Player, stock));
            Turn.Aftermath[0] = open with { Count = open.Count - 1 };
            Prune();
        });
        return true;
    }

    // lets go of what there is nothing to say about any more
    private void Prune() => Turn.Aftermath.RemoveAll(open => open.Kind switch
    {
        AftermathKind.Refugee or AftermathKind.Fanatic or AftermathKind.Avenger or AftermathKind.Province =>
            CitiesFor(open).Count == 0,
        AftermathKind.Cargo => open.Field is not { } field || !Contains(field) || Excess(field, open.Player) <= 0,
        _ => open.Count <= 0,
    });
}
