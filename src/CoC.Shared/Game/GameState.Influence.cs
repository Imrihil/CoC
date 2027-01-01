namespace CoC.Game;

/// <summary>
/// Cultural influence: from a city of one's own on a building of a city in reach, with a die. A 5 or a 6 turns the
/// building over to the player's color; culture tokens lengthen the reach and add to the throw. Some civilizations
/// try it from other places and on other things.
/// </summary>
public sealed partial class GameState
{
    public const int InfluenceSuccess = 5;

    /// <summary>
    /// How many fields away the target is, over explored fields only; null when there is no such way. The city's own
    /// field is at no distance.
    /// </summary>
    public int? Distance(HexCoord from, HexCoord to)
    {
        var seen = new Dictionary<HexCoord, int> { [from] = 0 };
        var open = new Queue<HexCoord>([from]);
        while (open.TryDequeue(out var at))
        {
            if (at == to)
            {
                return seen[at];
            }

            foreach (var next in at.Neighbours().Where(Contains))
            {
                if (!seen.ContainsKey(next) && this[next] is { IsField: true, IsHidden: false })
                {
                    seen[next] = seen[at] + 1;
                    open.Enqueue(next);
                }
            }
        }

        return null;
    }

    // under another's influence: one of its buildings is not the owner's
    private bool IsInfluenced(Hex hex) =>
        hex.CityOwner is { } owner
        && hex.CityElements.Values.Any(color => color != owner);

    // with monuments nobody else can aim at a city that has a wonder, and nobody at the city Sulla is in
    private bool IsGuarded(HexCoord coord) =>
        this[coord] is var hex && hex.CityOwner is { } owner
        && owner != Turn.Current
        && ((hex.Wonders.Count > 0 && !IsIbo(owner) && HasAdvance(owner, Advance.Monuments))
            || IsWith(coord, owner, Leader.Sulla));

    // a city that holds a building of the player's but is not theirs; the Greeks may act from it
    private bool IsHellenized(HexCoord coord) =>
        (Has(Turn.Current, CivPower.Hellenization) || IboHas(Turn.Current, CivPower.Hellenization))
        && this[coord].HasSettlement && !IsOwnCity(coord)
        && this[coord].CityElements.Values.Contains(Turn.Current);

    private int Preachers(HexCoord coord) =>
        Has(Turn.Current, CivPower.Proselytism)
            ? this[coord].Units.GetValueOrDefault((Turn.Current, UnitType.Settler))
            : 0;

    /// <summary>Whether cultural influence can be tried from the field.</summary>
    public bool IsInfluenceSource(HexCoord from) =>
        Contains(from) && (IsOwnCity(from) || IsHellenized(from) || Preachers(from) > 0);

    public IReadOnlyList<HexCoord> InfluenceSources() =>
        [.. _hexes.Where(h => IsInfluenceSource(h.Coord)).Select(h => h.Coord)];

    /// <summary>How far the field reaches on that target without culture; null where it is no source for it.</summary>
    public int? ReachOf(HexCoord from, HexCoord target)
    {
        var hex = this[from];
        if (IsOwnCity(from))
        {
            return hex.CitySize + Preachers(from) + (IsWith(from, Turn.Current, Leader.Cleopatra) ? 1 : 0)
                   + IboReachBonus(Turn.Current);
        }

        if (IsHellenized(from))
        {
            return hex.CitySize + IboReachBonus(Turn.Current);
        }

        // the settlers of India preach to the cities of others: two fields, and one more for each settler after one
        return Preachers(from) is var settlers and > 0
               && this[target].CityOwner is { } owner && owner != Turn.Current
            ? 2 + settlers - 1
            : null;
    }

    /// <summary>
    /// Whether culture tokens can help against this target: not from a city under influence, and not against some
    /// advances of the target's owner.
    /// </summary>
    public bool CanBoost(HexCoord from, HexCoord target)
    {
        var hex = this[target];
        if (IsOwnCity(from) && IsInfluenced(this[from]))
        {
            return false;
        }

        if (hex.CityOwner is not { } owner)
        {
            // units the Zoroastrians aim at stand by themselves
            return InfluenceableUnits(target).Count > 0;
        }

        if (owner == Turn.Current)
        {
            return true;
        }

        if (IsIbo(owner))
        {
            return true;
        }

        return !(HasAdvance(owner, Advance.SeparationOfPowers) && hex.Mood == Mood.Happy)
               && !(Uses(owner, Advance.Totalitarianism) && hex.ArmySize > 0)
               && !(HasAdvance(owner, Advance.Devotion) && hex.CityElements.ContainsKey(CityElement.Temple));
    }

    /// <summary>The culture tokens that reaching the target takes.</summary>
    public int ReachCost(HexCoord from, HexCoord target) =>
        // Sulla's cities lie two fields further away
        Math.Max(0, (Distance(from, target)
                     + (this[target].CityOwner is { } owner && IboLeader(owner) == Leader.Sulla ? 2 : 0)
                     ?? int.MaxValue) - (ReachOf(from, target) ?? 0));

    /// <summary>The buildings of the target that the player could take over, wherever it is taken from.</summary>
    public IReadOnlyList<CityElement> InfluenceableBuildings(HexCoord target)
    {
        var player = Turn.Current;
        var hex = this[target];
        if (!hex.HasSettlement)
        {
            return [];
        }

        if (CanDelight(hex))
        {
            return [CityElement.Settlement];
        }

        // the druids leave a token under a settlement of the barbarians instead of taking it
        if (hex.CityOwner == PlayerColor.Barbarians && Has(player, CivPower.Druids))
        {
            return Turn.Druids.Any(d => d.Field == target) ? [] : [CityElement.Settlement];
        }

        return
        [
            // obelisks withstand influence, as do the ports of the independent cities, and there have to be pieces
            // of the player's left to put in
            .. hex.CityElements
                .Where(e => e.Key is not (CityElement.Settlement or CityElement.Obelisk) && e.Value != player
                            && !(e.Key == CityElement.Port && (Has(e.Value, CivPower.CityIndependence)
                                                               || IboHas(e.Value, CivPower.CityIndependence)))
                            && HasPieceLeft(player, e.Key))
                .Select(e => e.Key),
        ];
    }

    /// <summary>The enemy units that Zoroastrians could win over: an army outside any city, leaders aside.</summary>
    public IReadOnlyList<(PlayerColor Owner, UnitType Type)> InfluenceableUnits(HexCoord target)
    {
        var player = Turn.Current;
        var hex = this[target];
        return !(Has(player, CivPower.Zoroastrianism) || IboHas(player, CivPower.Zoroastrianism)) || !hex.IsLand
               || hex.HasSettlement
            ? []
            // whoever is left of them is set upon at once, which a truce or an unpaid pact rules out
            : hex.Units.Values.Sum() > 1 && CheckToll(target) != TurnRefusal.None ? []
            :
            [
                .. hex.Units.Keys
                    .Where(u => u.Color != player && u.Type.IsMilitary() && u.Type != UnitType.Leader
                                && HasPieceLeft(player, u.Type))
                    .Select(u => (u.Color, u.Type)),
            ];
    }

    /// <summary>Whether there is anything at all on the field to try influence on.</summary>
    public bool CanBeInfluenced(HexCoord target) =>
        InfluenceableBuildings(target).Count > 0 || InfluenceableUnits(target).Count > 0;

    /// <summary>The city that may try its influence once for no action; none but after Siyaj K'ak' saw it grow.</summary>
    public HexCoord? FreeInfluence => Turn.FreeInfluence;

    // whether this try takes no action, as the one Siyaj K'ak' opens
    private bool InfluencesFreely(HexCoord from, bool arts) => !arts && Turn.FreeInfluence == from;

    // why nothing can be tried on the target from there, what is aimed at aside
    private TurnRefusal CheckAttempt(HexCoord from, HexCoord target, bool arts, bool aimed)
    {
        if ((arts ? CheckTerms(Ability.Arts) : CheckAct(extra: InfluencesFreely(from, arts))) is var act
            && act != TurnRefusal.None)
        {
            return act;
        }

        if (!IsInfluenceSource(from) || ReachOf(from, target) is null)
        {
            return TurnRefusal.NotYourCity;
        }

        if (Turn.Influenced)
        {
            return TurnRefusal.AlreadySucceeded;
        }

        if (IsOwnCity(from) && IsInfluenced(this[from]) && from != target)
        {
            return TurnRefusal.OwnCityOnly;
        }

        if (IsGuarded(target))
        {
            return TurnRefusal.Guarded;
        }

        if (!aimed)
        {
            return TurnRefusal.NoTarget;
        }

        var spent = arts ? Fee(Ability.Arts).Total : 0;
        // the straight line spares a search of the map for what is plainly too far, as this is asked at every render
        if (from.Apart(target) - ReachOf(from, target) > Math.Max(0, CultureToSpend - spent))
        {
            return TurnRefusal.TooFar;
        }

        var cost = ReachCost(from, target);
        return cost > 0 && (!CanBoost(from, target) || cost > CultureToSpend - spent)
            ? TurnRefusal.TooFar
            : TurnRefusal.None;
    }

    /// <summary>With arts the action is taken on top of the three, for a culture token.</summary>
    public TurnRefusal CheckInfluence(HexCoord from, HexCoord target, CityElement element, bool arts = false) =>
        CheckAttempt(from, target, arts, InfluenceableBuildings(target).Contains(element));

    public TurnRefusal CheckWinOver(
        HexCoord from, HexCoord target, PlayerColor owner, UnitType type, bool arts = false) =>
        CheckAttempt(from, target, arts, InfluenceableUnits(target).Contains((owner, type)));

    /// <summary>The fields something can be tried on from this one.</summary>
    public IReadOnlyList<HexCoord> InfluenceTargets(HexCoord from, bool arts = false) =>
        [.. _hexes.Where(h => IsInfluenceTarget(from, h.Coord, arts)).Select(h => h.Coord)];

    // whatever of the field is aimed at, the same stands in the way, so it is asked about once
    private bool IsInfluenceTarget(HexCoord from, HexCoord target, bool arts = false) =>
        (InfluenceableBuildings(target).Count > 0 || InfluenceableUnits(target).Count > 0)
        && CheckAttempt(from, target, arts, true) == TurnRefusal.None;

    /// <summary>
    /// Throws the die. Short of success, with enough culture tokens to make up for it, the attempt waits for
    /// <see cref="ResolveInfluence"/>. Nothing can be taken back over a thrown die.
    /// </summary>
    public bool AttemptInfluence(
        HexCoord from, HexCoord target, CityElement element, Random? random = null, bool arts = false,
        bool card = false) =>
        CheckInfluence(from, target, element, arts) == TurnRefusal.None
        && Attempt(new InfluenceAttempt(from, target, element, 0, Delight: card), random, arts);

    /// <summary>Whether the druids have to say if the card of cultural delight is played on the village.</summary>
    public bool CanChooseDelight(HexCoord target) =>
        Has(Turn.Current, CivPower.Druids) && CanDelight(this[target]) && !Turn.Druids.Any(d => d.Field == target);

    /// <summary>The same on an enemy unit, which changes sides and fights whoever it stood with.</summary>
    public bool AttemptWinOver(
        HexCoord from, HexCoord target, PlayerColor owner, UnitType type, Random? random = null, bool arts = false) =>
        CheckWinOver(from, target, owner, type, arts) == TurnRefusal.None
        && Attempt(new InfluenceAttempt(from, target, default, 0, Unit: type, Owner: owner), random, arts);

    // who tries, and on what, as the history names them
    private object Aimed(InfluenceAttempt aim)
    {
        object source = this[aim.From].HasSettlement ? StoredCityName(aim.From) : new LogText(LogCode.Settlers);
        return aim.Unit is { } unit ? new LogText(LogCode.Towards, source, unit, aim.Owner)
            : aim.From == aim.Target ? source
            : new LogText(LogCode.Towards, source, StoredCityName(aim.Target),
                this[aim.Target].CityElements[CityElement.Settlement]);
    }

    private bool Attempt(InfluenceAttempt aim, Random? random, bool arts)
    {
        var player = Turn.Current;
        var (from, target) = (aim.From, aim.Target);
        // aiming at a village of the barbarians takes the card of cultural delight out of the hand; the druids
        // may keep it and leave their token instead, where there is none yet
        var delight = aim.Unit is null && aim.Element == CityElement.Settlement && CanDelight(this[aim.Target])
                      && (!Has(player, CivPower.Druids) || aim.Delight || Turn.Druids.Any(d => d.Field == aim.Target))
            ? Delight()
            : null;
        // without the card there is nothing to aim at: the attempt is not made
        var die = Subterfuge(delight);
        if (die == true)
        {
            CallOff(delight!);
            return true;
        }

        var reach = ReachCost(from, target);
        var roll = (random ?? Random.Shared).Next(1, 7);
        var converting = Uses(player, Advance.Conversion);
        var result = roll + (converting ? 1 : 0);
        var short_ = InfluenceSuccess - result;
        var spent = arts ? Fee(Ability.Arts).Total : 0;
        var covered = short_ > 0 && CanBoost(from, target) && CultureToSpend - reach - spent >= short_;
        var again = short_ > 0 && CanThrowAgain(aim);
        var waits = covered || again;

        var at = Aimed(aim);
        LogText thrown = new(converting ? LogCode.RolledPlusOne : LogCode.Rolled, roll);
        var outcome = short_ <= 0 ? new LogText(LogCode.Succeeded)
            : waits ? LogText.Nothing
            : new LogText(LogCode.Failed);
        var free = InfluencesFreely(from, arts);
        aim = aim with { Delight = delight is not null };
        LogText tried = aim.Unit is null
            ? new(LogCode.Influences, aim.Element, thrown, outcome)
            : new(LogCode.InfluencesUnit, thrown, outcome);
        LogText text = new(LogCode.Dots, at, tried);
        text = delight is null
            ? text
            : new(LogCode.Dots, new LogText(LogCode.CardTag, CardText(delight.Id, delight.Name)), text);

        LogText? Throw()
        {
            if (delight is not null)
            {
                Turn.Played.Add(new PlayedCard(player, delight.Id));
            }

            if (arts)
            {
                PayFee(Ability.Arts);
                Mark(TurnPerk.Arts);
            }

            if (free)
            {
                Turn.FreeInfluence = null;
            }

            PayCulture(reach);
            if (short_ <= 0)
            {
                return Win(aim);
            }

            if (waits)
            {
                // the entry of this attempt is the one written next
                Turn.Attempt = aim with { Roll = result, Entry = Turn.Log.Count, Reroll = again };
            }

            return null;
        }

        if (free)
        {
            ActFree(new(LogCode.Colon, LeaderTag(player), text), () =>
            {
                if (Throw() is { } note)
                {
                    Write(player, null, note, []);
                }
            });
        }
        else
        {
            Act(text, Throw, arts ? Ability.Arts : null);
        }

        // a thrown die stays thrown
        Seal();
        if (short_ <= 0)
        {
            FightOver(aim);
        }

        return true;
    }

    // Ashoka's city throws once more, once a turn, when it has a temple or aims at one
    private bool CanThrowAgain(InfluenceAttempt aim) =>
        IsWith(aim.From, Turn.Current, Leader.Ashoka) && !Turn.Used.Contains(TurnPerk.Ashoka)
        && (this[aim.From].CityElements.ContainsKey(CityElement.Temple)
            || (aim.Unit is null && aim.Element == CityElement.Temple));

    /// <summary>Whether the waiting attempt can be paid up.</summary>
    public bool CanPayInfluence =>
        Turn.Attempt is { } attempt && CanBoost(attempt.From, attempt.Target)
                                    && CultureToSpend >= InfluenceSuccess - attempt.Roll;

    /// <summary>Makes up for the die with culture tokens, or lets the attempt go.</summary>
    public bool ResolveInfluence(bool pay)
    {
        if (Turn.Attempt is not { } attempt || (pay && !CanPayInfluence))
        {
            return false;
        }

        var missing = InfluenceSuccess - attempt.Roll;
        Settle(attempt, () =>
        {
            Turn.Attempt = null;
            if (!pay)
            {
                return (new(LogCode.Failed), null);
            }

            PayCulture(missing);
            return (new(LogCode.PaidUp, missing), Win(attempt));
        });

        if (pay)
        {
            FightOver(attempt);
        }

        return true;
    }

    /// <summary>Ashoka's second throw of a die that came short.</summary>
    public bool RerollInfluence(Random? random = null)
    {
        if (Turn.Attempt is not { Reroll: true } attempt)
        {
            return false;
        }

        var converting = Uses(Turn.Current, Advance.Conversion);
        var roll = (random ?? Random.Shared).Next(1, 7);
        var result = roll + (converting ? 1 : 0);
        var won = result >= InfluenceSuccess;
        Settle(attempt, () =>
        {
            Mark(TurnPerk.Ashoka);
            LogText text = new(LogCode.Rerolled, roll);
            if (won)
            {
                Turn.Attempt = null;
                return (LogText.Concat(text, new(LogCode.Succeeded)), Win(attempt));
            }

            var again = attempt with { Roll = result, Reroll = false };
            if (CanBoost(again.From, again.Target) && CultureToSpend >= InfluenceSuccess - result)
            {
                Turn.Attempt = again;
                return (text, null);
            }

            Turn.Attempt = null;
            return (LogText.Concat(text, new(LogCode.Failed)), null);
        });

        if (won)
        {
            FightOver(attempt);
        }

        return true;
    }

    // what happens to a waiting attempt goes into the entry it was thrown in
    private void Settle(InfluenceAttempt attempt, Func<(LogText Text, LogText? Note)> change)
    {
        var player = Turn.Current;
        Act(() =>
        {
            var stock = StockOf(player);
            var (text, note) = change();
            var at = attempt.Entry is { } written && written < Turn.Log.Count
                ? written
                : Turn.Log.FindLastIndex(e => e.Player == player && e.Number == Turn.Actions);
            Amend(at, text, Changes(player, stock));

            if (note is not null)
            {
                Write(player, null, note, []);
            }

            Seal();
        });
    }

    // the Babylonians learn from an attempt that succeeds, as long as they hold few action cards
    private LogText? Codex(PlayerColor player) =>
        Cards is null ? new(LogCode.Codex)
        : FewActionCards(player) ? Drawn(player, CivPower.Codex, CardKind.Action)
        : null;

    private bool FewActionCards(PlayerColor player) =>
        HandOf(player).Count(card => card.Kind == CardKind.Action && !LiesInFront(player, card.Id)) <= 4;

    // what a successful attempt brings; what is to be done on the table is returned to be written in the log
    private LogText? Win(InfluenceAttempt aim)
    {
        var player = Turn.Current;
        var hex = this[aim.Target];
        if (aim.Unit is { } type)
        {
            TakeUnits(hex, aim.Owner, type, 1);
            PutUnits(hex, player, type, 1);
        }
        else if (aim.Delight)
        {
            WinVillage(aim.Target, player);
        }
        else if (aim.Element == CityElement.Settlement)
        {
            Turn.Druids.Add(new DruidToken(aim.Target, player));
        }
        else
        {
            hex.MutableCityElements[aim.Element] = player;
        }

        hex.Version++;
        Turn.Influenced = true;
        if (Uses(player, Advance.Conversion))
        {
            Gain(player, Resource.CultureToken);
        }

        if (IsWith(aim.From, player, Leader.Darius))
        {
            Gain(player, Resource.MoodToken);
        }

        return Has(player, CivPower.Codex) ? Codex(player) : null;
    }

    // a unit won over fights those it stood with
    private void FightOver(InfluenceAttempt aim)
    {
        if (aim.Unit is null || !EnemyAt(this[aim.Target], Turn.Current))
        {
            return;
        }

        Apply(() =>
        {
            PayToll(aim.Target, PactPartner(this[aim.Target], Turn.Current));
            Engage(aim.Target, null);
        });
        Seal();
    }
}
