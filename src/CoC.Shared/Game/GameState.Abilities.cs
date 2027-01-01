namespace CoC.Game;

/// <summary>What an advance or a wonder lets a player do in their turn besides the six actions.</summary>
public enum Ability
{
    // actions of their own, counted among the three
    Taxes,
    Sports,
    CivilLiberties,

    // one of the six actions, taken on top of the three
    Voting,
    Arts,
    FreeEconomy,

    // done at once, at no action
    Theatre,
    Bartering,
    AbsolutePower,
    ForcedLabor,
    Statue,
}

/// <summary>The abilities of advances and wonders that a player uses in their own turn.</summary>
public sealed partial class GameState
{
    public const int CivilLibertiesMood = 3;
    public const int SportsLevels = 2;

    /// <summary>How many actions the current player has this turn: three, and what was added to them.</summary>
    public int ActionLimit => ActionsPerTurn + Turn.ExtraActions - ActionsLost;

    // what an assassination or an event has taken from this turn
    private int ActionsLost =>
        (Turn.Assassinated.Contains(Turn.Current) ? 1 : 0) + Turn.Lost.Count(color => color == Turn.Current);

    /// <summary>The advance that gives the ability; the great statue is a wonder instead.</summary>
    public static Advance? AdvanceOf(Ability ability) => ability switch
    {
        Ability.Taxes => Advance.Taxes,
        Ability.Sports => Advance.Sports,
        Ability.CivilLiberties => Advance.CivilLiberties,
        Ability.Voting => Advance.Voting,
        Ability.Arts => Advance.Arts,
        Ability.FreeEconomy => Advance.FreeEconomy,
        Ability.Theatre => Advance.Theatre,
        Ability.Bartering => Advance.Bartering,
        Ability.AbsolutePower => Advance.AbsolutePower,
        Ability.ForcedLabor => Advance.ForcedLabor,
        _ => null,
    };

    /// <summary>Whether using the ability is one of the three actions.</summary>
    public static bool IsAction(Ability ability) =>
        ability is Ability.Taxes or Ability.Sports or Ability.CivilLiberties;

    /// <summary>Whether the current player has what gives the ability.</summary>
    public bool Has(Ability ability) =>
        AdvanceOf(ability) is { } advance
            ? Uses(Turn.Current, advance)
            : HasWonder(Turn.Current, Wonder.Statue);

    /// <summary>Whether the ability is there to be used only once a turn.</summary>
    public static bool OncePerTurn(Ability ability) => Once(ability) is not null;

    // what may be used once a turn only, and the mark that says it was
    private static TurnPerk? Once(Ability ability) => ability switch
    {
        Ability.Taxes => TurnPerk.Taxes,
        Ability.Arts => TurnPerk.Arts,
        Ability.FreeEconomy => TurnPerk.FreeEconomy,
        Ability.Theatre => TurnPerk.Theatre,
        Ability.Bartering => TurnPerk.Bartering,
        Ability.AbsolutePower => TurnPerk.AbsolutePower,
        Ability.ForcedLabor => TurnPerk.ForcedLabor,
        Ability.Statue => TurnPerk.Statue,
        _ => null,
    };

    // a price to be paid in one of the two kinds of token
    private Price TokenPrice(Resource token, int count) => Tokenised(Price.Of(count, token));

    /// <summary>Whether the Greeks pay for the arts with two mood; a choice at the table, not saved.</summary>
    public bool ArtsForMood { get; set; }

    /// <summary>
    /// Whether the taxes are taken by activating Cnut's happy city, for no mood; a choice at the table, not saved.
    /// </summary>
    public bool CnutTaxes { get; set; }

    /// <summary>The happy city Cnut is in, which can be activated to take the taxes.</summary>
    public HexCoord? CnutSeat => SeatOf(Leader.Cnut) is { } city && this[city].Mood == Mood.Happy ? city : null;

    // that city, when the taxes are to be taken that way
    private HexCoord? CnutCity => CnutTaxes ? CnutSeat : null;

    /// <summary>What using the ability costs, besides what the action taken with it costs.</summary>
    public Price Fee(Ability ability) => ability switch
    {
        Ability.Taxes when CnutCity is not null => Price.Free,
        Ability.Taxes or Ability.Voting or Ability.FreeEconomy or Ability.ForcedLabor =>
            TokenPrice(Resource.MoodToken, 1),
        // the Greeks may give two mood for the culture
        Ability.Arts when Has(Turn.Current, CivPower.Hellenization)
                          && (ArtsForMood || !CanSpend(Turn.Current, Resource.CultureToken)) =>
            TokenPrice(Resource.MoodToken, 2),
        Ability.Arts => TokenPrice(Resource.CultureToken, 1),
        Ability.AbsolutePower => TokenPrice(Resource.MoodToken, 2),
        _ => Price.Free,
    };

    /// <summary>Whether the ability takes a card out of the hand for what it gives.</summary>
    public static bool TakesCard(Ability ability) => ability is Ability.Bartering or Ability.Statue;

    /// <summary>
    /// Whether a card of the kind will do for the ability: bartering takes any, the great statue an objective.
    /// </summary>
    public static bool Takes(Ability ability, CardKind kind) =>
        ability == Ability.Bartering || (ability == Ability.Statue && kind == CardKind.Objective);

    // the card pointed out is one the ability takes and the current player holds; without a deck the cards are the
    // players' own business
    private bool Gives(Ability ability, Card? card) =>
        !TakesCard(ability) || Cards is null
        || (card is not null && Takes(ability, card.Kind) && !LiesInFront(Turn.Current, card.Id)
            && HandOf(Turn.Current).Any(held => held.Id == card.Id));

    /// <summary>Why the ability cannot be used now; one with nothing to be used on is not offered either.</summary>
    public TurnRefusal CheckUse(Ability ability) =>
        CheckTerms(ability) is var terms && terms != TurnRefusal.None ? terms : ability switch
        {
            Ability.Arts when !CanInfluenceSomething(arts: true) => TurnRefusal.NothingToInfluence,
            Ability.Voting when !CanCheerSomething(voting: true) => TurnRefusal.NothingToCheer,
            Ability.Sports when CheerableCities().Count == 0 => TurnRefusal.NothingToCheer,
            _ => TurnRefusal.None,
        };

    // whether the player may use it at all as things stand, whatever it would be used on; asked for each target too
    private TurnRefusal CheckTerms(Ability ability)
    {
        // an action of its own counts among the three; everything else goes on top of them
        if (CheckAct(extra: !IsAction(ability)) is var act && act != TurnRefusal.None)
        {
            return act;
        }

        if (!Has(ability))
        {
            return TurnRefusal.NeedsAdvance;
        }

        if (Once(ability) is { } perk && Turn.Used.Contains(perk))
        {
            return TurnRefusal.AlreadyUsed;
        }

        if (TakesCard(ability) && Cards is not null
            && HandOf(Turn.Current).All(card => !Takes(ability, card.Kind) || LiesInFront(Turn.Current, card.Id)))
        {
            return TurnRefusal.NoCard;
        }

        if (ability == Ability.FreeEconomy && Turn.Used.Contains(TurnPerk.Collected))
        {
            return TurnRefusal.OnlyCollect;
        }

        if (ability == Ability.ForcedLabor && CityHexes(Turn.Current).All(hex => hex.Mood != Mood.Angry))
        {
            return TurnRefusal.NoAngryCity;
        }

        return CanPay(Turn.Current, Fee(ability)) ? TurnRefusal.None : TurnRefusal.CannotAfford;
    }

    private void PayFee(Ability ability) =>
        Pay(Turn.Current, Fee(ability).Suggest(r => Amount(Turn.Current, r)) ?? []);

    private void Mark(TurnPerk perk)
    {
        if (!Turn.Used.Contains(perk))
        {
            Turn.Used.Add(perk);
        }
    }

    // something done at no action: paid for, marked as used and written in the log
    // a card given up for it leaves the hand, and comes back with the move taken back
    private void AtOnce(Ability ability, Action change, Card? given = null) =>
        Keep(() =>
        {
            var player = Turn.Current;
            var stock = StockOf(player);
            EndMoving();
            PayFee(ability);
            if (Once(ability) is { } perk)
            {
                Mark(perk);
            }

            LogText text = new(LogCode.Just, ability);
            if (given is not null)
            {
                Turn.Played.Add(new PlayedCard(player, given.Id));
                text = new(LogCode.DiscardsFor, ability, CardText(given.Id, given.Title));
            }

            change();
            Write(player, null, text, Changes(player, stock), extra: true);
        });

    /// <summary>
    /// Uses an ability that asks for nothing to be pointed out. The theatre takes the token given away, bartering
    /// the one got for the card thrown away on the table.
    /// </summary>
    public bool UseAbility(Ability ability, Resource? token = null, Card? card = null)
    {
        if (CheckUse(ability) != TurnRefusal.None)
        {
            return false;
        }

        var player = Turn.Current;
        switch (ability)
        {
            case Ability.CivilLiberties:
                Act(new(LogCode.Just, ability), () =>
                {
                    Gain(player, Resource.MoodToken, CivilLibertiesMood);
                    return null;
                });
                return true;

            case Ability.Theatre when token is { } given && given.IsToken() && Amount(player, given) > 0:
                AtOnce(ability, () =>
                {
                    Pay(player, given);
                    Gain(player, given == Resource.MoodToken ? Resource.CultureToken : Resource.MoodToken);
                });
                return true;

            case Ability.Bartering when token is Resource.Gold or Resource.CultureToken && Gives(ability, card):
                AtOnce(ability, () => Gain(player, token.Value), card);
                return true;

            case Ability.AbsolutePower or Ability.Statue when Gives(ability, card):
                AtOnce(ability, () => Turn.ExtraActions++, card);
                return true;

            // the mark of its use is all there is to it
            case Ability.ForcedLabor:
                AtOnce(ability, () => { });
                return true;

            default:
                return false;
        }
    }

    // what a city works like: with forced labor an angry one of the current player's works like a neutral one, and
    // Bleda's works like a happy one the first time it is activated
    private Mood WorkingMood(HexCoord city) =>
        IsOwnCity(city) && TimesActivated(city) == 0 && IsWith(city, Turn.Current, Leader.Bleda) ? Mood.Happy
        : this[city].Mood == Mood.Angry && Turn.Used.Contains(TurnPerk.ForcedLabor) && IsOwnCity(city) ? Mood.None
        : this[city].Mood;

    // ----- taxes -----

    /// <summary>What taxes can be taken in: food, ore and wood, and with a currency gold.</summary>
    public IReadOnlyList<Resource> TaxResources =>
        Uses(Turn.Current, Advance.Currency)
            ? [Resource.Food, Resource.Wood, Resource.Ore, Resource.Gold]
            : [Resource.Food, Resource.Wood, Resource.Ore];

    /// <summary>One resource for every city.</summary>
    public int TaxYield => CityHexes(Turn.Current).Count();

    public TurnRefusal CheckTaxes(IReadOnlyDictionary<Resource, int> take)
    {
        if (CheckUse(Ability.Taxes) is var use && use != TurnRefusal.None)
        {
            return use;
        }

        if (take.Values.Sum() <= 0 || take.Any(t => t.Value < 0 || (t.Value > 0 && !TaxResources.Contains(t.Key))))
        {
            return TurnRefusal.NothingChosen;
        }

        return take.Values.Sum() > TaxYield ? TurnRefusal.TooMany : TurnRefusal.None;
    }

    /// <summary>A mood token for the taxes of all cities, in the resources asked for.</summary>
    public bool Tax(IReadOnlyDictionary<Resource, int> take)
    {
        if (CheckTaxes(take) != TurnRefusal.None)
        {
            return false;
        }

        var player = Turn.Current;
        var seat = CnutCity;
        Act(new(seat is null ? LogCode.Just : LogCode.Cnut, Ability.Taxes), () =>
        {
            PayFee(Ability.Taxes);
            Mark(TurnPerk.Taxes);
            if (seat is { } city)
            {
                Activate(city);
            }

            foreach (var (resource, amount) in take.Where(t => t.Value > 0))
            {
                Gain(player, resource, amount);
            }

            return null;
        });
        return true;
    }

    // ----- circus and sport -----

    public TurnRefusal CheckSports(HexCoord city, int levels)
    {
        if (CheckTerms(Ability.Sports) is var use && use != TurnRefusal.None)
        {
            return use;
        }

        if (!IsOwnCity(city))
        {
            return TurnRefusal.NotYourCity;
        }

        return levels < 1 ? TurnRefusal.NothingChosen
            : levels > Math.Min(SportsLevels, MoodSteps(city)) ? TurnRefusal.TooMany
            : CanPay(Turn.Current, TokenPrice(Resource.CultureToken, levels)) ? TurnRefusal.None
            : TurnRefusal.CannotAfford;
    }

    /// <summary>A culture token for every level the mood of one city goes up.</summary>
    public bool Sport(HexCoord city, int levels)
    {
        if (CheckSports(city, levels) != TurnRefusal.None)
        {
            return false;
        }

        var player = Turn.Current;
        Act(new(LogCode.Colon, Ability.Sports, StoredCityName(city)), () =>
        {
            Pay(player, TokenPrice(Resource.CultureToken, levels));
            Cheer(city, levels);
            return null;
        });
        return true;
    }
}
