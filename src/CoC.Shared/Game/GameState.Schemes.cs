namespace CoC.Game;

/// <summary>A technology exchange waiting for one of those copied from to copy back.</summary>
public sealed record TechSwap(PlayerColor Student, List<PlayerColor> Partners);

/// <summary>
/// The upper parts of the action cards that ask for choices of their own: spies, new goals, the exchange of
/// technology, what is left of a village won by delight, and the barbarians taken into pay.
/// </summary>
public sealed partial class GameState
{
    /// <summary>What a march of hired barbarians may be paid with, one for each army.</summary>
    public static IReadOnlyList<Resource> HireGoods { get; } =
        [Resource.Food, Resource.Wood, Resource.Ore, Resource.CultureToken, Resource.Gold];

    private const int HireReach = 2;

    // ----- spies -----

    /// <summary>Whose cards the current player is looking through.</summary>
    public PlayerColor? Spying => Turn.Spying;

    // the cards of a hand that can be seen and changed hands
    private List<Card> CardsOf(PlayerColor color) =>
        [
            .. HandOf(color).Where(card => card.Kind is CardKind.Action or CardKind.Objective or CardKind.Wonder
                                           && !LiesInFront(color, card.Id)),
        ];

    public IReadOnlyList<Card> SpiedCards() => Turn.Spying is { } other ? CardsOf(other) : [];

    /// <summary>The current player's cards that can go for the other one's: those of the same type.</summary>
    public IReadOnlyList<Card> CardsToGive(Card theirs) =>
        Turn.Spying is null ? [] : [.. CardsOf(Turn.Current).Where(card => card.Kind == theirs.Kind)];

    /// <summary>One card for one card, and the looking is over.</summary>
    public bool SwapSpied(string theirs, string mine)
    {
        if (Turn.Spying is not { } other || Cards is not { } source
            || SpiedCards().FirstOrDefault(card => card.Id == theirs) is not { } taken
            || CardsToGive(taken).All(card => card.Id != mine))
        {
            return false;
        }

        var player = Turn.Current;
        Keep(() =>
        {
            source.Pass(other, player, theirs);
            source.Pass(player, other, mine);
            Turn.Spying = null;
            Write(player, null, new(LogCode.SpySwap, other), [], extra: true);
        });
        // the hands are kept outside the game, and there is no way back for them
        Seal();
        return true;
    }

    public void EndSpying()
    {
        if (Turn.Spying is not null)
        {
            Keep(() => Turn.Spying = null);
        }
    }

    // ----- new goals -----

    /// <summary>The objective cards just drawn, of which one may be kept in place of one already held.</summary>
    public IReadOnlyList<Card> OfferedGoals() =>
        Cards is { } source && Turn.Offered.Count > 0
            ? [.. source.Hand(Turn.Current).Where(card => Turn.Offered.Contains(card.Id))]
            : [];

    /// <summary>The objective cards the current player held before the draw.</summary>
    public IReadOnlyList<Card> OwnGoals() =>
        [.. CardsOf(Turn.Current).Where(card => card.Kind == CardKind.Objective)];

    private void DrawGoals(ICardSource source, PlayerColor player)
    {
        for (var i = 0; i < 2; i++)
        {
            // a card the oracle set aside for the player is the first they draw
            if (i == 0 && Turn.Foretold.Find(waiting => waiting.For == player) is { } foretold && TakeForetold(player))
            {
                Turn.Offered.Add(foretold.Card);
            }
            else if (source.Draw(player, CardKind.Objective, Held(source.Hand)) is { } card)
            {
                Turn.Offered.Add(card.Id);
            }
        }

        Seal();
        _drew = true;
    }

    /// <summary>
    /// Takes one of the drawn cards in place of one held, or with nulls keeps the hand as it was; what is not kept
    /// goes back to the deck.
    /// </summary>
    public bool ChooseGoal(string? taken, string? given)
    {
        if (Turn.Offered.Count == 0 || Cards is not { } source || (taken is null) != (given is null)
            || (taken is not null && (!Turn.Offered.Contains(taken) || OwnGoals().All(card => card.Id != given))))
        {
            return false;
        }

        var player = Turn.Current;
        Keep(() =>
        {
            ReturnOffered(source, player, taken);
            if (given is not null)
            {
                source.Return(player, given);
            }

            Write(player, null, new(taken is null ? LogCode.GoalsReturned : LogCode.GoalSwapped), [], extra: true);
        });
        Seal();
        return true;
    }

    private void ReturnOffered(ICardSource source, PlayerColor player, string? kept)
    {
        foreach (var id in Turn.Offered.Where(id => id != kept))
        {
            source.Return(player, id);
        }

        Turn.Offered.Clear();
    }

    // ----- exchange of technology -----

    /// <summary>The exchange waiting for the one copied from to choose.</summary>
    public TechSwap? TechSwapDue => Turn.Swap;

    /// <summary>What the partner can copy from the one who played the card.</summary>
    public IReadOnlyList<Advance> SwapChoices(PlayerColor partner) =>
        Turn.Swap is { } swap && swap.Partners.Contains(partner)
            ?
            [
                .. Enum.GetValues<Advance>().Where(advance =>
                    HasAdvance(swap.Student, advance) && CheckNewAdvance(partner, advance) == TurnRefusal.None),
            ]
            : [];

    public bool TakeSwap(PlayerColor partner, Advance advance)
    {
        if (!SwapChoices(partner).Contains(advance))
        {
            return false;
        }

        Keep(() =>
        {
            var stock = StockOf(partner);
            var note = GainAdvance(partner, advance, cube: false);
            Turn.Swap = null;
            Write(partner, null, new(LogCode.TechExchange, advance), Changes(partner, stock), extra: true);
            if (note is not null)
            {
                Write(partner, null, note, []);
            }
        });
        return true;
    }

    // whoever the advance was copied from owes a choice, when there is one to make
    private void OpenSwap(PlayerColor student, IEnumerable<PlayerColor> teachers, Advance advance)
    {
        var willing = teachers.Where(other => HasAdvance(other, advance)).ToList();
        // an IBO chooses nothing: it takes an advance of its own when its turn comes
        foreach (var color in willing.Where(IsIbo))
        {
            Turn.IboOwed.Add(color);
            Write(color, null, new(LogCode.TechExchangeIbo), []);
        }

        Turn.Swap = new TechSwap(student, [.. willing.Where(other => !IsIbo(other))]);
        if (Turn.Swap.Partners.All(partner => SwapChoices(partner).Count == 0))
        {
            Turn.Swap = null;
        }
    }

    // ----- cultural delight -----

    // the card of cultural delight in the current player's hand
    private Card? Delight() =>
        HandOf(Turn.Current).FirstOrDefault(card =>
            card.Effect == CardEffect.CulturalDelight && !NeedsAnnouncing(card) && !IsFoiled(card));

    // a village of the barbarians, which the card lets be aimed at like a city of a player's
    private bool CanDelight(Hex hex) =>
        hex.CityOwner == PlayerColor.Barbarians && hex.CitySize == 1
        && HasPieceLeft(Turn.Current, CityElement.Settlement) && Delight() is not null;

    // the village changes hands; its barbarians go, and one of them may stay on as a settler or an infantryman
    private void WinVillage(HexCoord field, PlayerColor player)
    {
        var hex = this[field];
        hex.MutableCityElements[CityElement.Settlement] = player;
        hex.Mood = Mood.None;
        // a city the barbarians took from a player keeps its name
        NameTakenVillage(hex);
        hex.Version++;
        var barbarians = hex.Units.Keys.Where(unit => unit.Color == PlayerColor.Barbarians).ToList();
        foreach (var (color, type) in barbarians)
        {
            TakeUnits(hex, color, type, hex.Units[(color, type)]);
        }

        if (barbarians.Count > 0)
        {
            Turn.Delighted = field;
        }
    }

    /// <summary>The village where one of the barbarians may stay on.</summary>
    public HexCoord? Delighted => Turn.Delighted;

    /// <summary>What can be left in the village.</summary>
    public IReadOnlyList<UnitType> DelightChoices() =>
        Turn.Delighted is not { } field
            ? []
            :
            [
                .. new[] { UnitType.Settler, UnitType.Infantry }.Where(type =>
                    HasPieceLeft(Turn.Current, type) && HasRoom(field, Turn.Current, type)),
            ];

    /// <summary>A settler or an infantryman stays, or with null nobody.</summary>
    public bool LeaveInVillage(UnitType? type)
    {
        if (Turn.Delighted is not { } field || (type is { } asked && !DelightChoices().Contains(asked)))
        {
            return false;
        }

        var player = Turn.Current;
        Keep(() =>
        {
            if (type is { } stays)
            {
                PutUnits(this[field], player, stays, 1);
                Write(player, null, new(LogCode.CulturalDelight, stays), [], extra: true);
            }

            Turn.Delighted = null;
        });
        return true;
    }

    // ----- mercenaries -----

    /// <summary>The barbarian armies close enough to a city or an army of the current player's to be hired.</summary>
    public IReadOnlyList<HexCoord> HireableArmies()
    {
        var player = Turn.Current;
        var near = _hexes
            .Where(hex => hex.Units.Keys.Any(unit => unit.Color == player && unit.Type.IsMilitary())
                          || hex.CityOwner == player)
            .Select(hex => hex.Coord)
            .ToList();
        return
        [
            .. _hexes.Where(hex => BarbarianArmy(hex) > 0
                                   && near.Any(mine => Steps(mine, hex.Coord) <= HireReach))
                .Select(hex => hex.Coord),
        ];
    }

    private bool CanPayHire(PlayerColor player) => HireGoods.Any(resource => Spendable(player, resource) > 0);

    // the fields next door a hired army can be sent to
    private List<HexCoord> HiredTargets(Raid raid, HexCoord from) =>
    [
        .. from.Neighbours().Where(to =>
            Contains(to) && this[to] is { IsLand: true, IsHidden: false }
            // marching the hired into someone is causing the battle, which negotiations rule out
            && !Truced(this[to], raid.Player)
            && BarbarianArmy(this[to]) + BarbarianArmy(this[from])
            - raid.Arrived.Where(unit => unit.Field == from).Sum(unit => unit.Count) <= ArmyLimit),
    ];

    /// <summary>Sends the barbarians home from the pay: every city they were moved from gets a unit more.</summary>
    public bool EndHire()
    {
        if (Turn.Raid is not { Hired: true } raid || IsFighting)
        {
            return false;
        }

        Keep(() =>
        {
            Dismiss(raid);
            MoveOnRaid();
        });
        return true;
    }

    private void Dismiss(Raid raid) =>
        Turn.Raid = raid.Left.Count > 0 ? Reinforcements(raid.Player, raid.Left, raid.Left.Count) : null;

    // what was left undone when the turn ends
    private void SettleSchemes()
    {
        if (Cards is { } source && Turn.Offered.Count > 0)
        {
            ReturnOffered(source, Turn.Current, null);
        }

        Turn.Spying = null;
        Turn.Delighted = null;
        Turn.Swap = null;
    }
}
