namespace CoC.Game;

/// <summary>
/// What the screen asks before it offers something. The rules of what may be pressed, seen or chosen are the game's:
/// a component shows what these say and passes the clicks on.
/// </summary>
public sealed partial class GameState
{
    /// <summary>
    /// Whether the hand of the color shows its backs only: in the game that of a color whose turn it is not, unless
    /// turned over for a battle, and always that of an IBO or a bot, which the app plays. Once the game is over every
    /// hand lies open. Across two devices the hand of a player on the other one is never turned over, and the only
    /// player of a device sees their own at any time.
    /// </summary>
    public bool HandHidden(PlayerColor color, bool turnedOver)
    {
        if (Stage == GameStage.Over)
        {
            return false;
        }

        if (Device is { } device && IsPerson(color))
        {
            return !device.Colors.Contains(color)
                   || (device.Colors.Count > 1 && color != CurrentPlayer && !turnedOver);
        }

        return IsIbo(color) || (IsBot(color) && !OnlyBots) || (color != CurrentPlayer && !turnedOver);
    }

    /// <summary>Whether a hand that lies hidden may be turned over: that of a player fighting the battle under way.</summary>
    public bool MayTurnOver(PlayerColor color) =>
        !IsIbo(color) && (!IsBot(color) || OnlyBots) && Here(color) && CardSide(color) is not null;

    /// <summary>Whether the upper part of the card is something to be played on a turn.</summary>
    public bool HasTurnPart(Card card) =>
        Stage != GameStage.Over && card.Effect != CardEffect.GreatArchitect
        && (card.Effect is not null || card.Kind == CardKind.Wonder);

    /// <summary>Why the color cannot play the upper part of the card now.</summary>
    public TurnRefusal CheckPlayFromHand(PlayerColor color, Card card) =>
        color != CurrentPlayer ? TurnRefusal.NotYourTurn : CheckPlayCard(card);

    /// <summary>Whether the lower part of the card is something to be played in a battle.</summary>
    public bool HasBattlePart(Card card) => Stage != GameStage.Over && card.Battle is not null;

    /// <summary>Why the color cannot play the lower part of the card now.</summary>
    public TurnRefusal CheckBattleFromHand(PlayerColor color, Card card) =>
        CardSide(color) is not { } attacker ? TurnRefusal.NotYourBattle
        : CheckStrategist(card, attacker) == TurnRefusal.None ? TurnRefusal.None
        : CheckPlayInBattle(card, attacker);

    /// <summary>
    /// Whether a choice is to be made before the card is put down in the battle: with Cyrus how it is used, and for a
    /// retreat where to.
    /// </summary>
    public bool AsksBeforeBattle(Card card, bool attacker) =>
        card.Battle == BattleCard.TacticalRetreat || CheckStrategist(card, attacker) == TurnRefusal.None;

    /// <summary>
    /// Whether that half of the card is one to be picked now, of objectives of which only one can be completed.
    /// </summary>
    public bool CanChooseHalf(PlayerColor color, Card card, bool lower) =>
        color == CurrentPlayer && ObjectiveChoices().Any(one => one.Id == card.Id) && ChoosesLower(card) == lower;

    /// <summary>
    /// Whether the color has the advance a wonder's card asks for, bought or borrowed from the great library; null for a
    /// card that asks for none.
    /// </summary>
    public bool? MeetsRequirement(PlayerColor color, Card card) => card.Raises is { } wonder
        ? HasAdvance(color, wonder.Requirement()) || Uses(color, wonder.Requirement())
        : null;

    /// <summary>Whether the color fights a battle in which a card of theirs can still be put down.</summary>
    public bool CanFightWithCards(PlayerColor color) =>
        CardSide(color) is { } attacker && CheckBattleHand(attacker) == TurnRefusal.None;

    /// <summary>Whether the field is on the map and seen.</summary>
    public bool IsShown(HexCoord field) => Contains(field) && !this[field].IsHidden;

    /// <summary>Whether the player whose turn it is has nothing on the field.</summary>
    public bool HoldsNoneOfCurrent(HexCoord field) =>
        this[field].CityOwner != CurrentPlayer && this[field].Units.Keys.All(unit => unit.Color != CurrentPlayer);

    /// <summary>The IBO with a city, an army or a fleet on the field.</summary>
    public PlayerColor? IboOn(HexCoord field) =>
        this[field].CityOwner is { } owner && IsIbo(owner)
            ? owner
            : this[field].Units.Keys.Where(u => IsIbo(u.Color) && (u.Type.IsMilitary() || u.Type == UnitType.Ship))
                .Select(u => (PlayerColor?)u.Color).FirstOrDefault();

    /// <summary>
    /// Where an IBO's attack is to be shown reaching on the map: from a field of one that is looked into, or all of it
    /// from the IBO whose color is shown.
    /// </summary>
    public (IboThreat Threat, HexCoord? From)? IboReach(HexCoord? looked, PlayerColor shown)
    {
        if (Phase != GamePhase.Play)
        {
            return null;
        }

        if (looked is { } field && IboOn(field) is { } there)
        {
            return (ThreatOf(there, field), field);
        }

        return IsIbo(shown) ? (ThreatOf(shown), null) : null;
    }

    /// <summary>The game is begun anew, and the cards drawn in it go back.</summary>
    public void StartOver()
    {
        Reset();
        Cards?.Forget();
        _botPlay?.Forget();
    }

    /// <summary>Why whoever puts cards down for the side cannot look for one now.</summary>
    public TurnRefusal CheckLookForBattleCard(bool attacker)
    {
        if (Turn.Battle is not { } battle)
        {
            return TurnRefusal.NotNow;
        }

        if (battle.CardsUp)
        {
            return TurnRefusal.CardsRevealed;
        }

        return CheckBattleHand(attacker) is var closed && closed != TurnRefusal.None ? closed
            : CardPlayerOf(attacker) is { } holder && HandOf(holder).Any(card => card.Kind == CardKind.Action)
                ? TurnRefusal.None
                : TurnRefusal.NoActionCards;
    }

    /// <summary>Whether what is chosen before the cards are turned over can still be changed.</summary>
    public bool BattleChoicesOpen => Turn.Battle is { CardsUp: false };

    /// <summary>Why the side cannot take up steel weapons, or let go of them.</summary>
    public TurnRefusal CheckSteelChoice(bool attacker) =>
        Turn.Battle is not { } battle ? TurnRefusal.NotNow
        : SteelSettled(attacker) ? battle.CardsUp ? TurnRefusal.CardsRevealed : TurnRefusal.DefenderDecided
        : battle.Side(attacker).SteelWeapons || CanAffordSteelWeapons(attacker) ? TurnRefusal.None
        : TurnRefusal.NoOreLeft;

    /// <summary>Why siege craft cannot take away the die of the fortress, or give it back.</summary>
    public TurnRefusal CheckFortressDie() =>
        Turn.Battle is not { } battle ? TurnRefusal.NotNow
        : SiegeCraftSettled ? TurnRefusal.CardAlreadyPlayed
        : battle.NoFortressDie || CanAffordSiegeCraft(true, battle.NoFortressCancel) ? TurnRefusal.None
        : TurnRefusal.NoWoodLeft;

    /// <summary>Why siege craft cannot take away the block of the fortress, or give it back.</summary>
    public TurnRefusal CheckFortressCancel() =>
        Turn.Battle is not { } battle ? TurnRefusal.NotNow
        : SiegeCraftSettled ? TurnRefusal.CardAlreadyPlayed
        : battle.NoFortressCancel || CanAffordSiegeCraft(battle.NoFortressDie, true) ? TurnRefusal.None
        : TurnRefusal.NoOreLeft;

    /// <summary>Why the attack cannot be broken off.</summary>
    public TurnRefusal CheckWithdraw() =>
        CanWithdraw ? TurnRefusal.None
        : Turn.Battle is not { Stage: BattleStage.Decide } battle ? TurnRefusal.NotNow
        : battle.Attacker.Color == PlayerColor.Barbarians ? TurnRefusal.BarbariansStand
        : TurnRefusal.NowhereBack;

    /// <summary>Whether units of the type fight in the battle: ships at sea, the army on land.</summary>
    public static bool Fights(Battle battle, UnitType type) =>
        battle.Naval ? type == UnitType.Ship : type.IsMilitary();

    /// <summary>
    /// Whether an activation refused for this is still to be had: what is missing is only said by ordering it.
    /// </summary>
    public static bool StillRecruitable(TurnRefusal refusal) =>
        refusal is TurnRefusal.None or TurnRefusal.PickPiece or TurnRefusal.PickLeader;

    /// <summary>The city Caesar sits in, while the player may raise its mood by his decree on their turn.</summary>
    public HexCoord? DecreeCity =>
        Stage == GameStage.Turns && SeatOf(Leader.Caesar) is { } rome && MoodSteps(rome) > 0 ? rome : null;

    /// <summary>Whether Cyrus may gather his tokens now.</summary>
    public bool OffersGathering => Stage == GameStage.Turns && CyrusReach > 0;

    /// <summary>What can be taken back to what it was, offered on the player's turn only.</summary>
    public IReadOnlyList<CityElement> OfferedReversions => Stage == GameStage.Turns ? Reversions : [];

    /// <summary>Whether the general can go once more after that city: it is paid for, and needs a city left.</summary>
    public bool CanGoAgain(PlayerColor color, Card card, HexCoord first) =>
        CanSpend(color, Resource.MoodToken) && CardCities(card, first).Count > 0;

    /// <summary>Why the ability cannot be taken up, where it also takes a token the player may lack.</summary>
    public TurnRefusal CheckUse(Ability ability, Resource? paid) =>
        CheckUse(ability) is var refusal && refusal == TurnRefusal.None
        && paid is { } token && Amount(CurrentPlayer, token) <= 0
            ? TurnRefusal.CannotAfford
            : refusal;

    /// <summary>Whether the side can put that token into the throw of the arena.</summary>
    public bool CanBoostThrow(bool attacker, Resource token) =>
        CanBoostThrow(attacker) && token.IsToken() && Amount(Turn.Battle!.Side(attacker).Color, token) > 0;
}
