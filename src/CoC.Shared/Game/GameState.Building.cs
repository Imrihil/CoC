namespace CoC.Game;

// raising a building in a city
public sealed partial class GameState
{
    /// <summary>
    /// One food, one ore and one wood; a temple once a turn without the food with a state religion. Civilizations
    /// and their leaders spare some of it or let other things stand in.
    /// </summary>
    public Price BuildPrice(HexCoord city, CityElement element, Card? card = null)
    {
        // a card that builds waives the resources and asks for what it costs itself
        if (card is not null)
        {
            return CardPrice(card);
        }

        var player = Turn.Current;
        var spared = element == CityElement.Temple && SparesTemple;
        var free = (element == CityElement.Fortress && IsWith(city, player, Leader.Hammurabi))
                   || (element is CityElement.Academy or CityElement.Observatory
                       && IsWith(city, player, Leader.Imhotep));
        var price = Price.Resources(food: spared || free ? 0 : 1, ore: 1, wood: free ? 0 : 1);

        if (Has(player, CivPower.SlaveEconomy) || Has(player, CivPower.Architecture))
        {
            price = price.Also(Resource.MoodToken, Goods);
        }

        if (element == CityElement.Temple && Has(player, CivPower.Ziggurats))
        {
            price = price.Also(Resource.Ideas, Goods);
        }

        if (IsWith(city, player, Leader.Acamapichtli))
        {
            price = price.Twofold(Resource.Captive, Goods);
        }

        if (IsWith(city, player, Leader.Pakal))
        {
            // one culture, once, takes two off
            price = price.OnceForTwo(Resource.CultureToken, Goods);
        }

        return Tokenised(price);
    }

    // a state religion spares the food of one temple a turn
    private bool SparesTemple =>
        Uses(Turn.Current, Advance.StateReligion) && !Turn.Used.Contains(TurnPerk.StateReligion);

    /// <summary>The advance the building waits for, when the current player has not got it in use.</summary>
    public Advance? MissingBuildingAdvance(CityElement element) =>
        element.Requirement() is { } needed && !Uses(Turn.Current, needed) ? needed : null;

    /// <summary>Why the city cannot build the element; <see cref="BuildingRefusals"/> tells more.</summary>
    public TurnRefusal CheckBuild(HexCoord city, CityElement element, Activation? how = null, Card? card = null)
    {
        if (Turn.Plague is not null && !Uses(Turn.Current, Advance.Sanitation))
        {
            return TurnRefusal.Plague;
        }

        var royal = how is { Royal: true };
        if (card is not null)
        {
            // the leader's fee buys no action, and a card is not played with it
            if (royal || card.Effect != CardEffect.CityDevelopment)
            {
                return TurnRefusal.NotNow;
            }

            if (CheckPlayNow(card) is var play && play != TurnRefusal.None)
            {
                return play;
            }
        }

        if (CheckActivate(city, free: royal || (card is not null && CardIsExtra(card))) is var activate
            && activate != TurnRefusal.None)
        {
            return activate;
        }

        if (CheckWay(city, how) is var way && way != TurnRefusal.None)
        {
            return way;
        }

        var hex = this[city];
        if (WorkingMood(city) == Mood.Angry)
        {
            return TurnRefusal.AngryCity;
        }

        if (element == CityElement.Port && SeasNextTo(city).Count == 0)
        {
            return TurnRefusal.NoSea;
        }

        // building is putting up what is not there yet; settlements come from settlers
        if (element == CityElement.Settlement || hex.CityElements.ContainsKey(element)
            || CheckToggleCityElement(city, element, Turn.Current) != CityRefusal.None)
        {
            return TurnRefusal.CannotBuild;
        }

        if (!CanPay(Turn.Current, BuildPrice(city, element, card)))
        {
            return TurnRefusal.CannotAfford;
        }

        return royal
            ? CheckRoyal(city, CityTask.Build, BuildPrice(city, element).Suggest(r => Amount(Turn.Current, r))!)
            : TurnRefusal.None;
    }

    /// <summary>
    /// Builds in the city, with what comes with the building: ideas with an academy, and with a temple the token
    /// asked for. A port goes to the sea asked for, or else to the first one there is.
    /// </summary>
    public bool Build(
        HexCoord city, CityElement element, IReadOnlyDictionary<Resource, int> payment,
        Resource templeToken = Resource.MoodToken, HexCoord? sea = null, Activation? how = null, Card? card = null)
    {
        var player = Turn.Current;
        // the ballcourts help with collecting and recruiting only
        how = how is null ? null : how with { Enlarged = false };
        if (CheckBuild(city, element, how, card) != TurnRefusal.None
            || CheckPayment(player, BuildPrice(city, element, card), payment) != TurnRefusal.None
            || !templeToken.IsToken()
            || (element == CityElement.Port && sea is { } chosen && !SeasNextTo(city).Contains(chosen))
            // the fee of a leader comes besides the price
            || (how is { Royal: true } && CheckRoyal(city, CityTask.Build, payment) != TurnRefusal.None))
        {
            return false;
        }

        var die = Subterfuge(card);
        if (die == true)
        {
            CallOff(card!);
            return true;
        }

        var spared = card is null && element == CityElement.Temple && SparesTemple;
        var royal = how is { Royal: true };
        var fee = royal ? RoyalFee(city, CityTask.Build) : null;
        LogText what = new(LogCode.Raises, element);
        what = royal ? new(LogCode.Colon, LeaderTag(player), what)
            : card is null ? what
            : new(LogCode.Colon, new LogText(LogCode.CardTag, CardText(card.Id, card.Name)), what);
        ActInCity(city, what, () =>
        {
            Pay(player, payment);
            if (card is not null)
            {
                UseShogunate(card);
                Turn.Played.Add(new PlayedCard(player, card.Id));
            }

            if (fee is not null)
            {
                PayRoyal(fee);
            }

            if (spared)
            {
                Turn.Used.Add(TurnPerk.StateReligion);
            }

            return Raised(city, element, templeToken, sea);
        }, how: how, free: royal || (card is not null && CardIsExtra(card)),
            within: card is not null && CardIsExtra(card));
        if (die is not null)
        {
            Seal();
        }

        return true;
    }

    // what the leader of a city makes of anything raised in it
    private void Honour(HexCoord city, PlayerColor player)
    {
        foreach (var bonus in Honoured(city))
        {
            Gain(player, bonus.Resource!.Value, bonus.Amount);
        }

        // what grows under Siyaj K'ak' may try its influence for no action
        if (IsWith(city, player, Leader.SiyajKak))
        {
            Turn.FreeInfluence = city;
        }
    }

    // the element goes up in the city, with what comes with it; what is to be drawn from the decks is returned
    private LogText? Raised(HexCoord city, CityElement element, Resource templeToken, HexCoord? sea)
    {
        var player = Turn.Current;
        var hex = this[city];
        if (element == CityElement.Port)
        {
            hex.PortSide = SideTowards(city, sea ?? SeasNextTo(city)[0]);
        }

        hex.MutableCityElements[element] = player;
        hex.Version++;
        Honour(city, player);

        // Go-Toba's scholars study for no action
        if (element is CityElement.Academy or CityElement.Observatory && IsWith(city, player, Leader.GoToba))
        {
            Turn.FreeDevelopment = true;
        }

        switch (element)
        {
            case CityElement.Academy:
                Gain(player, Resource.Ideas, AcademyIdeas);
                break;
            case CityElement.Temple:
                Gain(player, templeToken);
                // every new temple offers one, as long as there is one left to take
                if (Uses(player, Advance.Dogma)
                    && Turn.Dogma < Advances.PerGroup - AdvanceCount(player, AdvanceGroup.Theocracy))
                {
                    Turn.Dogma++;
                }

                break;
            case CityElement.Obelisk:
                if (IsWith(city, player, Leader.Ramses))
                {
                    Offer(player, new(LogCode.RamsesObelisk), new(Resource.CultureToken, 1), new(Resource.Ideas, 2));
                }

                if (Has(player, CivPower.Stelae))
                {
                    Offer(player, new(LogCode.StelaeObelisk), new(Resource.CultureToken, 1), new(Resource.Ideas, 1));
                }

                break;
            case CityElement.Observatory:
                return Drawn(player, element, CardKind.Action);
        }

        return null;
    }
}
