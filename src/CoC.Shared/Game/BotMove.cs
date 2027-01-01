namespace CoC.Game;

/// <summary>
/// One thing a bot can do, said by what is chosen rather than by the table it is done on, so that it can be carried
/// out on any copy of the game. What has to be paid is worked out when it is run, unless the move says how it pays.
/// </summary>
public abstract record BotMove
{
    /// <summary>
    /// Does it. False, with nothing changed, where the rules refuse it: moves are offered without being checked first.
    /// </summary>
    public abstract bool Run(GameState game, Random dice);

    // the obvious way of paying out of what the color has, or null where it cannot pay
    private protected static Dictionary<Resource, int>? Pay(GameState game, PlayerColor color, Price price) =>
        price.Suggest(resource => game.Amount(color, resource));
}

public sealed record EndTurnMove : BotMove
{
    public override bool Run(GameState game, Random dice) => game.EndTurn();
}

/// <param name="Card">The action card the advance is taken with.</param>
public sealed record AdvanceMove(
    Advance Advance, Study Study = Study.Usual, Resource? Educate = null, Card? Card = null,
    IReadOnlyDictionary<Resource, int>? Payment = null)
    : BotMove
{
    public override bool Run(GameState game, Random dice)
    {
        var price = Card is { } card ? game.CardAdvancePrice(card, Advance) : game.PriceOf(Advance, Study);
        return (Payment ?? Pay(game, game.CurrentPlayer, price)) is { } payment
               && game.BuyAdvance(Advance, payment, Educate, Study, Card);
    }
}

/// <summary>The advance of the status phase, for nothing.</summary>
public sealed record FreeAdvanceMove(Advance Advance) : BotMove
{
    public override bool Run(GameState game, Random dice) => game.TakeFreeAdvance(Advance);
}

public sealed record FoundMove(HexCoord Field, bool KeepSettler = false) : BotMove
{
    public override bool Run(GameState game, Random dice) => game.FoundCity(Field, KeepSettler);
}

public sealed record HappinessMove(
    IReadOnlyDictionary<HexCoord, int> Levels, bool Voting = false,
    IReadOnlyDictionary<Resource, int>? Payment = null) : BotMove
{
    public override bool Run(GameState game, Random dice) =>
        (Payment ?? Pay(game, game.CurrentPlayer, game.HappinessPrice(Levels, Voting))) is { } payment
        && game.IncreaseHappiness(Levels, payment, Voting);
}

public sealed record CollectMove(
    HexCoord City, IReadOnlyList<Harvest> Picks, bool FreeEconomy = false, bool Smelt = false,
    Activation? How = null, Card? Card = null) : BotMove
{
    public override bool Run(GameState game, Random dice) =>
        game.Collect(City, Picks, FreeEconomy, Smelt, How, Card);
}

public sealed record BuildMove(
    HexCoord City, CityElement Element, Resource Token = Resource.MoodToken, HexCoord? Sea = null,
    Activation? How = null, Card? Card = null, IReadOnlyDictionary<Resource, int>? Payment = null) : BotMove
{
    public override bool Run(GameState game, Random dice) =>
        (Payment ?? Pay(game, game.CurrentPlayer, game.BuildPrice(City, Element, Card))) is { } payment
        && game.Build(City, Element, payment, Token, Sea, How, Card);
}

public sealed record WonderMove(
    HexCoord City, Card Card, Activation? How = null, IReadOnlyDictionary<Resource, int>? Payment = null) : BotMove
{
    public override bool Run(GameState game, Random dice) =>
        (Payment ?? Pay(game, game.CurrentPlayer, game.WonderPrice(City, Card))) is { } payment
        && game.BuildWonder(City, Card, payment, How);
}

/// <param name="Nationalism">The token nationalism brings with a new army or ship.</param>
public sealed record RecruitMove(
    HexCoord City, RecruitOrder Order, Activation? How = null, Resource Nationalism = Resource.MoodToken,
    IReadOnlyDictionary<Resource, int>? Payment = null) : BotMove
{
    public override bool Run(GameState game, Random dice)
    {
        var player = game.CurrentPlayer;
        if ((Payment ?? Pay(game, player, game.RecruitPrice(City, Order))) is not { } payment)
        {
            return false;
        }

        // medicine hands back the first resource paid
        var back = game.Uses(player, Advance.Medicine)
            ? payment.Where(p => p.Value > 0 && !p.Key.IsToken()).Select(p => (Resource?)p.Key).FirstOrDefault()
            : null;
        Resource? token = game.NationalismPays(Order) ? Nationalism : null;
        return game.Recruit(City, Order, payment, back, token, dice, How);
    }
}

public sealed record MarchMove(
    HexCoord From, HexCoord To, IReadOnlyDictionary<UnitType, int> Group, bool Roads = false, UnitType? Into = null,
    bool City = false, int Pirates = 0) : BotMove
{
    public override bool Run(GameState game, Random dice) =>
        game.Move(From, To, Group, Roads, Into, City, Pirates);
}

public sealed record EndMarchMove : BotMove
{
    public override bool Run(GameState game, Random dice) => game.EndMove();
}

/// <param name="Unit">The unit that is to be won over, with its owner; else the building.</param>
public sealed record InfluenceMove(
    HexCoord From, HexCoord Target, CityElement Element = default, (PlayerColor Owner, UnitType Type)? Unit = null,
    bool Arts = false, bool Card = false) : BotMove
{
    public override bool Run(GameState game, Random dice) =>
        Unit is var (owner, type)
            ? game.AttemptWinOver(From, Target, owner, type, dice, Arts)
            : game.AttemptInfluence(From, Target, Element, dice, Arts, Card);
}

/// <summary>What a move outside the actions is about, for whoever chooses among them.</summary>
public enum Choice
{
    /// <summary>A culture roll is boosted or let go.</summary>
    Roll,

    /// <summary>A throw, a boost, a card or a unit of a battle.</summary>
    Battle,

    /// <summary>A unit that falls.</summary>
    Casualty,

    /// <summary>What a battle leaves to be said.</summary>
    Aftermath,

    Trade,

    /// <summary>What barbarians and pirates do.</summary>
    Raid,

    /// <summary>A question of a card or a discovery.</summary>
    Chore,

    /// <summary>An exchange offered by another.</summary>
    Barter,

    /// <summary>The event card drawn: seen to, kept or put away.</summary>
    Event,

    /// <summary>Something a temple, a lighthouse, a discard or a swap asks.</summary>
    Owed,

    /// <summary>A step of the status phase.</summary>
    Summary,

    /// <summary>A leader's or a civilization's move on the side.</summary>
    Deed,

    /// <summary>A card played from the hand.</summary>
    Card,

    /// <summary>A move of an advance or a wonder besides the six actions.</summary>
    Ability,

    /// <summary>Something that may be done and may be left.</summary>
    Offer,
}

/// <summary>Any other move: what it is about, what it names and how it is done.</summary>
public sealed record OtherMove(Choice Kind, Func<GameState, Random, bool> Act, object? About = null) : BotMove
{
    public override bool Run(GameState game, Random dice) => Act(game, dice);
}
