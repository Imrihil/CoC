namespace CoC.Game;

/// <summary>What came of a click on a card.</summary>
public enum CardStep
{
    Refused,

    /// <summary>A rival is asked whether they cancel it.</summary>
    Announced,

    /// <summary>A city or a player is yet to be chosen on the card.</summary>
    Asks,

    Played,

    /// <summary>The action it is played with is to be put together on the board.</summary>
    TakenUp,
}

public enum MarkKind
{
    Option,
    Source,
    Chosen,

    /// <summary>A field to move to where there is an enemy.</summary>
    Attack,

    /// <summary>Where the battle under way is fought.</summary>
    Battle,
}

/// <summary>What on a field was clicked, where that tells more than the field itself.</summary>
public enum FieldPiece
{
    Settler,

    /// <summary>A military unit or a ship.</summary>
    Unit,

    /// <summary>The mask of a city's mood.</summary>
    Mood,
}

/// <summary>One unit hit on a field: whose, of what kind, and which of those of its kind standing there.</summary>
public readonly record struct PieceHit(PlayerColor Color, UnitType Type, int Index);

/// <summary>The button going down on a field, and what on it was hit, if anything in particular.</summary>
public readonly record struct FieldPress(HexCoord Coord, FieldPiece? Piece, PieceHit? Unit, CityElement? Building = null);

/// <summary>
/// A field the board points out, with a word or the resource taken on it; or one building or unit on it, which is then
/// marked by itself and not the field.
/// </summary>
/// <param name="Worth">What going there is worth to the bot watched.</param>
public sealed record FieldMark(
    HexCoord Field, MarkKind Kind, string? Label = null, Resource? Resource = null, CityElement? Building = null,
    PieceHit? Unit = null, BotWorth? Worth = null)
{
    public bool OnPiece => Building is not null || Unit is not null;
}

/// <summary>
/// The action being put together, from choosing it to confirming it: what has been pointed out on the map and in the
/// panel so far. None of it is saved, and nothing happens to the game until it is confirmed - except moving, where
/// pointing out where to is all there is to it.
/// </summary>
public sealed partial class ActionFlow(GameState game)
{
    private string? _priceKey;
    private Dictionary<Resource, int> _payment = [];

    public GameState Game { get; } = game;

    /// <summary>
    /// The seconds between the steps an IBO takes by itself, as chosen; 0 while they follow one another with no
    /// waiting; none while it goes by the button. Kept here, it outlives the turns and the panel that has the buttons,
    /// and is forgotten with the game shown.
    /// </summary>
    public int? IboPace { get; set; }

    /// <summary>
    /// Whether the moves of a bot or the steps of an IBO follow one another just now: no waiting is chosen for them,
    /// and no player has anything to do first. What would come and go with each of them is then put away, so that the
    /// panel and the button that stops them stay where they are.
    /// </summary>
    public bool RunningOn =>
        Game.Runs && (Game.BotDue is not null ? Game.BotPlay.Pace == 0 : IboPace == 0 && Game.CanIboStep);

    public TurnAction? Action { get; private set; }

    /// <summary>The ability the action being put together is taken with, on top of the three of the turn.</summary>
    public Ability? Extra { get; private set; }

    /// <summary>The ability with choices of its own that is open: taxes, or circus and sport.</summary>
    public Ability? Open { get; private set; }

    /// <summary>The ability waiting for the card it takes, with what it gives for it.</summary>
    public (Ability Ability, Resource? Gain)? GivingUp { get; private set; }

    /// <summary>Whether the card in the hand of the color is one to be thrown away, or what an ability waits for.</summary>
    public bool CanGiveUp(PlayerColor color, Card card) =>
        color == Game.CurrentPlayer && !Game.LiesInFront(color, card.Id)
        && (Game.Owes(card.Kind) || (GivingUp is { } asked && GameState.Takes(asked.Ability, card.Kind)));

    /// <summary>The card is given up: what is owed goes first, then to the ability waiting for one.</summary>
    public bool GiveUp(Card card)
    {
        if (Game.Owes(card.Kind))
        {
            return Game.DiscardOwed(card);
        }

        if (GivingUp is not { } asked || !Game.UseAbility(asked.Ability, asked.Gain, card))
        {
            return false;
        }

        Reset();
        return true;
    }

    /// <summary>
    /// What a click on the upper part of a card does: announces it where a rival could cancel it, asks for the city or
    /// the player, plays it at once, or takes up the action it is played with, which is then put together on the board.
    /// </summary>
    public CardStep Play(Card card)
    {
        // a rival who could cancel the card has its say before anything of it is chosen
        if (Game.NeedsAnnouncing(card))
        {
            return Game.Announce(card) ? CardStep.Announced : CardStep.Refused;
        }

        switch (Game.NeedOf(card))
        {
            case CardNeed.City or CardNeed.Player:
                return CardStep.Asks;
            case CardNeed.Nothing:
                return Game.PlayOutright(card) ? CardStep.Played : CardStep.Refused;
            default:
                PlayCard(card);
                return CardStep.TakenUp;
        }
    }

    /// <summary>What the taxes are to be taken in.</summary>
    public Dictionary<Resource, int> Taxed { get; } = [];

    public CityTask? Task { get; private set; }

    /// <summary>The city acting: collecting, building, recruiting or spreading its culture.</summary>
    public HexCoord? City { get; private set; }

    /// <summary>The other field of the action: where to found, whom to influence, what to move from, what to raze.</summary>
    public HexCoord? Field { get; private set; }

    public Advance? ChosenAdvance { get; private set; }

    public CityElement? Element { get; private set; }

    /// <summary>The wonder card whose wonder is to be raised, instead of a building.</summary>
    public Card? WonderCard { get; private set; }

    // what spares the action of what is put together: a card played inside it, or a wonder raised without one
    private bool SparesAction(HexCoord city) =>
        (CardInPlay is { } held && !GameState.Harvests(held) && Game.CardIsExtra(held))
        || (WonderCard is not null && Game.RaisesFree(city));

    /// <summary>Why the city picked cannot be activated for what is being put together.</summary>
    public TurnRefusal ActivationProblem(HexCoord city) =>
        // a leader's fee spares the action too
        Game.CheckActivate(city, Extra is not null, Royal || SparesAction(city));

    /// <summary>Why the city picked can do nothing of that kind now, so that it is not offered.</summary>
    public TurnRefusal TaskProblem(HexCoord city, CityTask task) =>
        Game.CheckTask(city, task, task == CityTask.Collect && Extra is not null,
            CardInPlay is { } held && task switch
            {
                CityTask.Build => held.Effect == CardEffect.CityDevelopment,
                CityTask.Collect => GameState.Harvests(held),
                _ => false,
            } ? held : null);

    // the task asked for if the city can do it, else the first that it can; none with nothing to do
    private CityTask? FirstTask(HexCoord city, CityTask asked) =>
        new CityTask?[] { asked, CityTask.Build, CityTask.Recruit, CityTask.Collect }
            .FirstOrDefault(task => TaskProblem(city, task!.Value) == TurnRefusal.None);

    /// <summary>The resources the recruiting is paid with, one of which medicine gives back.</summary>
    public IReadOnlyList<Resource> MedicineChoices(Price price) =>
        Game.Uses(Game.CurrentPlayer, Advance.Medicine)
            ? [.. PaymentFor(price).Where(p => p.Value > 0 && !p.Key.IsToken()).Select(p => p.Key).Order()]
            : [];

    /// <summary>The one coming back: the one asked for while it is spent, else the first spent.</summary>
    public Resource? MedicineBack(Price price)
    {
        var spent = MedicineChoices(price);
        return spent.Count == 0 ? null
            : MedicineResource is { } asked && spent.Contains(asked) ? asked
            : spent[0];
    }

    public void ChooseWonder(Card card)
    {
        Element = null;
        WinOver = null;
        WonderCard = card;
        _priceKey = null;
    }

    /// <summary>The sea pointed out for the port being built.</summary>
    public HexCoord? Sea { get; private set; }

    /// <summary>The sea a port built now would lead to: the one pointed out, or else the first one there is.</summary>
    public HexCoord? PortChoice =>
        City is { } city ? Sea ?? Game.SeasNextTo(city).Cast<HexCoord?>().FirstOrDefault() : null;

    public void ChooseSea(HexCoord sea) => Sea = sea;

    public AdvanceGroup? Government { get; private set; }

    /// <summary>The advances taken in the new government besides its first one.</summary>
    public HashSet<Advance> Others { get; } = [];

    public Dictionary<HexCoord, int> Levels { get; } = [];

    /// <summary>The units to recruit, or the group to move.</summary>
    public Dictionary<UnitType, int> Units { get; } = [];

    /// <summary>What is given to free education with the advance being bought; null to leave it unused.</summary>
    public Resource? Educate { get; set; }

    // how the first unit of a kind is to be paid for where mood will do too; null until said, and then by resources
    // unless only mood is enough
    public bool? SettlerForMood { get; set; }

    /// <summary>The place of the leader picked for the order, where leaders are not drawn.</summary>
    public int? Leader { get; set; }

    public bool? InfantryForMood { get; set; }

    public bool? ShipForMood { get; set; }

    /// <summary>Whether the ballcourts are to make the city count one size bigger.</summary>
    public bool Enlarge { get; set; }

    /// <summary>With polis, the city to be counted as activated instead of the one acting.</summary>
    public HexCoord? StandIn { get; set; }

    /// <summary>Whether a leader is to let the city build or recruit for no action.</summary>
    public bool Royal { get; set; }

    /// <summary>What the leader asks for letting the city act for no action; null where no leader does.</summary>
    public Price? RoyalFee =>
        CardInPlay is null && Task is { } task && City is { } city ? Game.RoyalFee(city, task) : null;

    /// <summary>Whether the ballcourts can make the city count one size bigger for what is put together.</summary>
    public bool MayEnlarge =>
        Game.Has(Game.CurrentPlayer, CivPower.Ballcourts) && Task is CityTask.Collect or CityTask.Recruit;

    public Activation? How => Enlarge || StandIn is not null || Royal ? new Activation(Enlarge, StandIn, Royal) : null;

    /// <summary>How the advance being bought is come by.</summary>
    public Study Study { get; private set; }

    public void ChooseStudy(Study study)
    {
        Study = study;
        _priceKey = null;
    }

    /// <summary>Whether an action card is drafted in place of a unit.</summary>
    public bool Card { get; set; }

    public Resource? MedicineResource { get; set; }

    public Resource NationalismToken { get; set; } = Resource.CultureToken;

    public Resource TempleToken { get; set; } = Resource.MoodToken;

    /// <summary>Why the last thing pointed out could not be taken.</summary>
    public string? Problem => _problem is { } said ? (string)said : null;

    // kept in both languages, so that a message still on screen follows a change of language
    private Bilingual? _problem;

    private void Refuse(Func<string?> say)
    {
        string? polish, english;
        using (Lang.Use(Language.Polish))
        {
            polish = say();
        }

        using (Lang.Use(Language.English))
        {
            english = say();
        }

        _problem = polish is null || english is null ? null : new Bilingual(polish, english);
    }

    private void Refuse(TurnRefusal why) => Refuse(() => Labels.Of(why));

    /// <summary>The card whose action is being put together: a building or an advance that it pays for.</summary>
    public Card? CardInPlay { get; private set; }

    /// <summary>
    /// Takes up what a card does where that needs something pointed out: the city to build in, or the advance to take.
    /// </summary>
    public void PlayCard(Card card)
    {
        var free = Extra == Ability.FreeEconomy;
        Reset();
        if (card.Effect == CardEffect.CityDevelopment)
        {
            CardInPlay = card;
            Action = TurnAction.ActivateCity;
            Task = CityTask.Build;
        }
        else if (GameState.Harvests(card))
        {
            CardInPlay = card;
            Action = TurnAction.ActivateCity;
            Task = CityTask.Collect;
            // with the actions gone it is the collecting of free economy the card goes with
            if (free || (Game.ActionsTaken >= Game.ActionLimit && Game.CheckUse(Ability.FreeEconomy) == TurnRefusal.None))
            {
                Extra = Ability.FreeEconomy;
            }
        }
        else if (card.Effect == CardEffect.CulturalDelight)
        {
            Action = TurnAction.Influence;
        }
        else if (GameState.TakesAdvance(card))
        {
            CardInPlay = card;
            Action = TurnAction.Advance;
        }
        else if (card.Kind == CardKind.Wonder)
        {
            WonderCard = card;
            Action = TurnAction.ActivateCity;
            Task = CityTask.Build;
        }
    }

    // who is picking the advance to borrow from the great library
    private PlayerColor? _borrowing;

    /// <summary>The advance the great library lends is being picked on the board.</summary>
    public bool Borrowing => _borrowing == Game.CurrentPlayer && Game.LibraryChoices().Count > 0;

    /// <summary>Takes up the picking from the library; taken up already, it is let go of.</summary>
    public void ToggleBorrowing()
    {
        var on = !Borrowing;
        Reset();
        _borrowing = on ? Game.CurrentPlayer : null;
    }

    public bool Borrow(Advance advance)
    {
        if (!Game.Borrow(advance))
        {
            return false;
        }

        _borrowing = null;
        // what the routes are to bring is thought over again, with what has been borrowed
        _trade = null;
        return true;
    }

    /// <summary>Whether something is being put together that loading the page anew would lose.</summary>
    public bool Unfinished =>
        Action is not null || Open is not null || GivingUp is not null || CardInPlay is not null || WonderCard is not null
        || Errand is not null || Boxing || Borrowing || BarterDraft is not null || _trade is not null
        || BarterPicks.Count > 0;

    public void Reset()
    {
        _draft = null;
        _borrowing = null;
        CardInPlay = null;
        WonderCard = null;
        Action = null;
        Extra = null;
        Open = null;
        GivingUp = null;
        Roads = false;
        Into = null;
        WithCity = false;
        Errand = null;
        Boxing = false;
        BoxerField = null;
        _exchanges.Clear();
        _errandFrom = null;
        _errandUnit = null;
        _colony = null;
        _ashore.Clear();
        Clear();
    }

    /// <summary>
    /// Takes up an ability that asks for choices: an action on top of the three, or a list to pick from. Taken up
    /// already, it is let go of.
    /// </summary>
    public void ChooseAbility(Ability ability, Resource? gain = null)
    {
        var again = Extra == ability || Open == ability || GivingUp == (ability, gain);
        var harvest = CardInPlay is { } card && GameState.Harvests(card) ? card : null;
        Reset();
        if (again)
        {
            return;
        }

        switch (ability)
        {
            case Ability.Voting:
                Action = TurnAction.Happiness;
                Extra = ability;
                break;

            case Ability.Arts:
                Action = TurnAction.Influence;
                Extra = ability;
                break;

            case Ability.FreeEconomy:
                CardInPlay = harvest;
                Action = TurnAction.ActivateCity;
                Task = CityTask.Collect;
                Extra = ability;
                break;

            case Ability.Bartering or Ability.Statue:
                GivingUp = (ability, gain);
                break;

            case Ability.Taxes or Ability.Sports:
                Open = ability;
                break;
        }
    }

    /// <summary>
    /// A resource asked for: the collecting, waiting for its city to be pointed out, or going on with the one
    /// already pointed out. With the actions used up it is the one free economy adds; false when neither is to be had.
    /// </summary>
    public bool ChooseCollecting()
    {
        if (Action == TurnAction.ActivateCity && Task == CityTask.Collect)
        {
            return true;
        }

        if (Game.ActionsTaken >= Game.ActionLimit)
        {
            if (Game.CheckUse(Ability.FreeEconomy) != TurnRefusal.None)
            {
                return false;
            }

            Reset();
            ChooseAbility(Ability.FreeEconomy);
            return true;
        }

        if (!IsOpen(TurnAction.ActivateCity))
        {
            return false;
        }

        var city = Action == TurnAction.ActivateCity ? City : null;
        Reset();
        Action = TurnAction.ActivateCity;
        City = city;
        Task = CityTask.Collect;
        return true;
    }

    public void Tax(Resource resource, int by) =>
        Taxed[resource] = Math.Max(0, Taxed.GetValueOrDefault(resource) + by);

    /// <summary>Whether one more of the resource fits in what the taxes bring and in what the player can keep.</summary>
    public bool CanTaxMore(Resource resource) =>
        Taxed.Values.Sum() < Game.TaxYield
        && Game.Amount(Game.CurrentPlayer, resource) + Taxed.GetValueOrDefault(resource)
        < (Game.Limit(Game.CurrentPlayer, resource) ?? int.MaxValue);

    private void Clear()
    {
        Task = null;
        City = null;
        ClearChoices();
    }

    private void ClearChoices()
    {
        Field = null;
        _settlerAsked = null;
        WithCity = false;
        ChosenAdvance = null;
        Element = null;
        WinOver = null;
        CardForVillage = false;
        Sea = null;
        Government = null;
        Others.Clear();
        Picks.Clear();
        Again.Clear();
        (_keepOre, _smelted) = (false, null);
        Levels.Clear();
        Taxed.Clear();
        Units.Clear();
        Brought.Clear();
        _going.Clear();
        SettlerForMood = null;
        InfantryForMood = null;
        ShipForMood = null;
        Enlarge = false;
        StandIn = null;
        Royal = false;
        Card = false;
        Leader = null;
        Study = Study.Usual;
        Educate = null;
        MedicineResource = null;
        _problem = null;
        _priceKey = null;
    }

    /// <summary>Takes up an action, or lets go of it when it was the one taken up already.</summary>
    // a bot among bots that moves only when told to: what it could do can be gone through, and none of it is put through
    private bool Browsing => Game.Watching && Game.BotPlay.Pace is null;

    public void Choose(TurnAction action)
    {
        // a bot that moves by itself is only watched
        if (Game.Watching && !Browsing)
        {
            return;
        }

        var again = Action == action && Extra is null;
        Reset();
        Action = again ? null : action;
    }

    public void ChooseTask(CityTask task)
    {
        var city = City;
        Clear();
        City = city;
        Task = task;
        // a card that builds is let go of with the building
        if (task != CityTask.Build)
        {
            // great harvests stay with the collecting
            if (task != CityTask.Collect || CardInPlay is not { } held || !GameState.Harvests(held))
            {
                CardInPlay = null;
            }

            WonderCard = null;
        }
        // only the collecting can be taken on top of the three actions
        if (task != CityTask.Collect)
        {
            Extra = null;
        }
    }

    /// <summary>What a payment for the price starts as, and then whatever it was changed to.</summary>
    public Dictionary<Resource, int> PaymentFor(Price price)
    {
        // anew for another price, and when what was put in is no longer all there
        if (price.Key != _priceKey || _payment.Any(p => p.Value > Game.Amount(Game.CurrentPlayer, p.Key)))
        {
            _priceKey = price.Key;
            _payment = price.Suggest(r => Game.Amount(Game.CurrentPlayer, r)) ?? [];
        }

        return _payment;
    }

    public void Pay(Resource resource, int by) =>
        _payment[resource] = Math.Clamp(
            _payment.GetValueOrDefault(resource) + by, 0, Game.Amount(Game.CurrentPlayer, resource));

    public void ChooseAdvance(Advance advance)
    {
        ChosenAdvance = ChosenAdvance == advance ? null : advance;
        // the usual way, unless only another one is open
        Study = CardInPlay is not null ? Study.Usual : Game.Studies(advance)
            .OrderBy(way => Game.CheckBuyAdvance(advance, way) == TurnRefusal.None ? 0 : 1)
            .First();
        _priceKey = null;
    }

    // which of the units of its kind standing there was pointed at
    private int _wonIndex;

    /// <summary>The enemy unit that cultural influence is aimed at, instead of a building.</summary>
    public (PlayerColor Owner, UnitType Type)? WinOver { get; private set; }

    public void ChooseWinOver(PlayerColor owner, UnitType type)
    {
        _wonIndex = 0;
        WinOver = (owner, type);
        Element = null;
    }

    /// <summary>The druids play the card of cultural delight rather than leave their token.</summary>
    public bool CardForVillage { get; private set; }

    public void ToggleCardForVillage() => CardForVillage = !CardForVillage;

    public void ChooseElement(CityElement element)
    {
        WinOver = null;
        WonderCard = null;
        Element = element;
        _priceKey = null;
    }

    public void ChooseGovernment(AdvanceGroup group)
    {
        Government = group;
        Others.Clear();
    }

    /// <summary>How many cubes move over to another form of government besides the first one, which always does.</summary>
    public int OtherPlaces => Game.Government(Game.CurrentPlayer) is { } current
        ? Game.AdvanceCount(Game.CurrentPlayer, current) - 1
        : 0;

    /// <summary>Whether the advance can be marked to move over, or the mark taken back.</summary>
    public bool CanToggleOther(Advance advance) => Others.Contains(advance) || Others.Count < OtherPlaces;

    public void ToggleOther(Advance advance)
    {
        if (!Others.Remove(advance) && CanToggleOther(advance))
        {
            Others.Add(advance);
        }
    }

    private bool IsOwnCity(HexCoord coord) => Game.Cities(Game.CurrentPlayer).Contains(coord);

    /// <summary>Whether the action can be taken up now: there is time for it, and something it can come to.</summary>
    public bool IsOpen(TurnAction action) => Closed(action) is null;

    /// <summary>Why the action cannot be taken up now; null when it can.</summary>
    public string? Closed(TurnAction action)
    {
        // a bot takes its own actions; where only bots play, they can be gone through all the same
        if (Game.IsBotTurn && !Game.OnlyBots)
        {
            return Labels.Of(TurnRefusal.NotNow);
        }

        if (Game.TradePending)
        {
            return Labels.Of(TurnRefusal.TradePending);
        }

        if (Game.Barter is not null)
        {
            return Labels.Of(TurnRefusal.OfferPending);
        }

        if (!Game.HasTimeFor(action))
        {
            return Game.Stage == GameStage.Turns && Game.PendingRoll is null && !Game.IsBusy
                ? Labels.Of(TurnRefusal.NoActionsLeft)
                : Labels.Of(TurnRefusal.NotNow);
        }

        return action switch
        {
            TurnAction.Advance when !Game.CanResearchSomething() => Tr("Nie ma rozwinięcia, które możesz teraz zdobyć",
                "There is no advance you can gain now"),
            TurnAction.FoundCity when !Game.CanFoundSomewhere() => Tr("Żaden osadnik nie może teraz założyć miasta",
                "No settler can found a city now"),
            TurnAction.ActivateCity when !Game.CanWorkSomewhere() => Tr("Żadne miasto nie może teraz nic zrobić",
                "No city can do anything now"),
            TurnAction.Move when !Game.CanMoveSomething() =>
                Game.ArmiesNeedTactics
                    ? Tr("Wojsko rusza się dopiero z Taktyką", "An army moves only with Tactics")
                    : Tr("Żadna jednostka nie może się teraz ruszyć", "No unit can move now"),
            TurnAction.Happiness when !Game.CanCheerSomething() =>
                Tr("Nie ma miasta, którego nastrój możesz teraz podnieść",
                    "There is no city whose mood you can raise now"),
            TurnAction.Influence when !Game.CanInfluenceSomething() => Tr("Nie ma celu, na który możesz teraz wpłynąć",
                "There is no target you can influence now"),
            _ => null,
        };
    }

    // nothing that was put together with some care would be lost by taking up something else
    private bool Untouched =>
        Levels.Count == 0 && !(Action == TurnAction.Move && Field is not null)
        && (Task is null || (Task != CityTask.Collect && NothingPicked));

    // nothing has been chosen for the city to build or to recruit; a card in play or an ability is a choice too
    private bool NothingPicked =>
        CardInPlay is null && WonderCard is null && Extra is null && Element is null && !Card
        && Units.Values.All(count => count == 0);

    /// <summary>What a hired army is paid with.</summary>
    public Resource HirePay { get; private set; } = Resource.Food;

    public void ChooseHirePay(Resource resource) => HirePay = resource;

    /// <summary>The fields figures are brought from for those the box has none for, one entry a figure.</summary>
    public List<(UnitType Type, HexCoord From)> Brought { get; } = [];

    /// <summary>
    /// Takes one more figure from the field; when no more can be taken from it, gives back what was taken there.
    /// </summary>
    public void Bring(UnitType type, HexCoord from, int there, int lacking)
    {
        if (Brought.Count(b => b == (type, from)) < there && Brought.Count(b => b.Type == type) < lacking)
        {
            Brought.Add((type, from));
        }
        else
        {
            Brought.RemoveAll(b => b == (type, from));
        }
    }

    /// <summary>The order as put together.</summary>
    public RecruitOrder Order()
    {
        var order = Ordering(Units.Where(u => u.Value > 0).ToDictionary());
        // what was pointed out for units since taken off the order stays out of it
        return Brought.Count == 0
            ? order
            : order with
            {
                Brought = [.. Brought.GroupBy(b => b.Type).SelectMany(g => g.Take(Game.Short(order, g.Key)))],
            };
    }

    /// <summary>The order as it would be with one more of the type.</summary>
    public RecruitOrder OrderWithOneMore(UnitType type)
    {
        var units = Units.Where(u => u.Value > 0).ToDictionary();
        units[type] = units.GetValueOrDefault(type) + 1;
        return Ordering(units) with { Brought = Order().Brought };
    }

    /// <summary>The order as it would be with one of the type and nothing else.</summary>
    public RecruitOrder OrderOfOne(UnitType type) =>
        Ordering(new() { [type] = 1 }) with { Card = false, Brought = Order().Brought };

    /// <summary>Whether one unit of the type can be had for mood instead of its resources.</summary>
    public bool TakesMood(UnitType type) => type switch
    {
        UnitType.Settler => Game.Uses(Game.CurrentPlayer, Advance.Sanitation),
        // an action card drafted in place of a unit is the draft of the turn
        UnitType.Infantry => Game.Uses(Game.CurrentPlayer, Advance.Draft) && !Card,
        UnitType.Ship => Game.Uses(Game.CurrentPlayer, Advance.Draft)
                         && Game.Has(Game.CurrentPlayer, CivPower.Mercenaries),
        _ => false,
    };

    /// <summary>Says how the first unit of the type is to be paid for.</summary>
    public void PayWith(UnitType type, bool mood)
    {
        switch (type)
        {
            case UnitType.Settler:
                SettlerForMood = mood;
                break;
            case UnitType.Infantry:
                InfantryForMood = mood;
                break;
            case UnitType.Ship:
                ShipForMood = mood;
                break;
        }
    }

    /// <summary>Whether the order can be paid for with the first unit of the type had that way.</summary>
    public bool CanPayWith(UnitType type, bool mood) =>
        Ways(Order().Units.ToDictionary()).Any(way => ForMood(way, type) == mood && Affordable(way));

    public static bool ForMood(RecruitOrder order, UnitType type) => type switch
    {
        UnitType.Settler => order.SettlerForMood,
        UnitType.Infantry => order.InfantryForMood,
        UnitType.Ship => order.ShipForMood,
        _ => false,
    };

    // the way that was said, and where that cannot be paid the nearest one that can
    private RecruitOrder Ordering(Dictionary<UnitType, int> units) =>
        Ways(units).FirstOrDefault(Affordable) ?? Ways(units).First();

    private bool Affordable(RecruitOrder order) =>
        City is not { } city || Game.CheckRecruit(city, order, How) != TurnRefusal.CannotAfford;

    // every way of paying for the units: first as said, then with what was left unsaid turned round, then the rest
    private IEnumerable<RecruitOrder> Ways(Dictionary<UnitType, int> units)
    {
        var open = units.Keys.Where(TakesMood).Order().ToList();
        bool? Said(UnitType type) => type switch
        {
            UnitType.Settler => SettlerForMood,
            UnitType.Infantry => InfantryForMood,
            _ => ShipForMood,
        };

        bool Turns(int turned, int at) => (turned & (1 << at)) != 0;

        RecruitOrder Way(int turned)
        {
            bool Mood(UnitType type) =>
                open.IndexOf(type) is var at && at >= 0 && (Said(type) ?? false) != Turns(turned, at);

            return new(units, Mood(UnitType.Settler), Mood(UnitType.Infantry), Mood(UnitType.Ship), Card,
                Leader: units.ContainsKey(UnitType.Leader) ? Leader : null);
        }

        return Enumerable.Range(0, 1 << open.Count)
            .OrderBy(turned => open.Where((type, at) => Turns(turned, at) && Said(type) is not null).Count())
            .ThenBy(turned => int.PopCount(turned))
            .Select(Way);
    }

    public void Count(UnitType type, int by, int most = int.MaxValue)
    {
        var count = Math.Clamp(Units.GetValueOrDefault(type) + by, 0, most);
        Units[type] = count;
        if (Action == TurnAction.Move && Field is { } from)
        {
            Match(type, count, from);
        }
    }

    // whatever was put through ends the action; on a bot's turn nothing is, so what is looked at stays
    private bool Done(bool done)
    {
        if (done && !Game.Watching)
        {
            Reset();
        }

        return done;
    }

    public bool BuyAdvance()
    {
        if (ChosenAdvance is not { } advance)
        {
            return false;
        }

        var payment = PaymentFor(AdvanceCost(advance));
        var educate = Game.CanEducate(advance, payment)
                      && Educate is { } token && Game.EducationPrices(advance, payment).Contains(token)
            ? Educate
            : null;
        var bought = Done(Game.BuyAdvance(advance, payment, educate, Study, CardInPlay));
        // a card played in the middle of a move leaves it under way, so its next group may be picked at once
        if (bought && Game.IsMoving)
        {
            Action = TurnAction.Move;
        }

        return bought;
    }

    /// <summary>What the advance being bought costs, with the card when one is in play.</summary>
    public Price AdvanceCost(Advance advance) =>
        CardInPlay is { } card ? Game.CardAdvancePrice(card, advance) : Game.PriceOf(advance, Study);

    public bool TakeFreeAdvance() => ChosenAdvance is { } advance && Done(Game.TakeFreeAdvance(advance));

    // the site Boudica's question about the settler stands for
    private HexCoord? _settlerAsked;

    /// <summary>Whether founding waits to be told if Boudica saves the settler.</summary>
    public bool AsksToKeepSettler => _settlerAsked is not null && _settlerAsked == Field;

    /// <summary>
    /// Founds on the field pointed out. Where Boudica could save the settler it asks about that first, and pressed again
    /// takes the question back.
    /// </summary>
    public bool FoundCity()
    {
        if (Field is not { } field)
        {
            return false;
        }

        if (Game.CheckFoundCity(field, true) != TurnRefusal.None)
        {
            return Done(Game.FoundCity(field));
        }

        _settlerAsked = AsksToKeepSettler ? null : field;
        return true;
    }

    /// <summary>The answer: the city is founded, with the settler saved for a food or used up.</summary>
    public bool AnswerSettler(bool keep) => AsksToKeepSettler && Done(Game.FoundCity(Field!.Value, keep));

    public bool IncreaseHappiness() =>
        Done(Game.IncreaseHappiness(Levels, PaymentFor(Game.HappinessPrice(Levels, Extra is not null)),
            Extra is not null));

    public bool Tax() => Done(Game.Tax(Taxed));

    public bool Sport(HexCoord city, int levels) => Done(Game.Sport(city, levels));

    public bool Build() =>
        City is { } city && Element is { } element
        && Done(Game.Build(city, element, PaymentFor(Game.BuildPrice(city, element, CardInPlay)), TempleToken,
            element == CityElement.Port ? PortChoice : null, How, CardInPlay));

    public bool BuildWonder() =>
        City is { } city && WonderCard is { } card
        && Done(Game.BuildWonder(city, card, PaymentFor(Game.WonderPrice(city, card)), How));

    public bool Recruit()
    {
        if (City is not { } city)
        {
            return false;
        }

        var order = Order();
        var price = Game.RecruitPrice(city, order);
        Resource? token = Game.NationalismPays(order) ? NationalismToken : null;
        return Done(Game.Recruit(city, order, PaymentFor(price), MedicineBack(price), token, how: How));
    }

    public bool Influence(Random? random = null) =>
        City is { } from && Field is { } target
        && ((Element is { } element
             && Done(Game.AttemptInfluence(from, target, element, random, Extra is not null, CardForVillage)))
            || (WinOver is { } unit
                && Done(Game.AttemptWinOver(from, target, unit.Owner, unit.Type, random, Extra is not null))));

    public bool Raze() => Field is { } field && Done(Game.Raze(field));

    public bool ChangeGovernment() =>
        Government is { } to && Done(Game.ChangeGovernment(to, [.. Others]));
}
