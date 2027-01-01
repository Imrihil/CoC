using System.Globalization;

namespace CoC.Game;

/// <summary>The names shown in the UI, in the language being read.</summary>
public static class Labels
{
    /// <summary>Victory points as they are said aloud, a half as ½.</summary>
    public static string Points(decimal points) =>
        points % 1 == 0 ? $"{points:0}"
        : points is > -1 and < 1 ? "½"
        : $"{Math.Truncate(points):0}½";

    /// <summary>Victory points as the summary of a finished game writes them, a half after the mark of the language.</summary>
    public static string Summed(decimal points)
    {
        var written = points.ToString("0.#", CultureInfo.InvariantCulture);
        return English ? written : written.Replace('.', ',');
    }

    public static string Of(Terrain terrain) => terrain switch
    {
        Terrain.None => Tr("Brak pola", "No space"),
        Terrain.Water => Tr("Woda", "Water"),
        Terrain.Plain => Tr("Równina", "Plain"),
        Terrain.Forest => Tr("Las", "Forest"),
        Terrain.Mountains => Tr("Góry", "Mountains"),
        Terrain.Wasteland => Tr("Pustkowie", "Wasteland"),
        Terrain.Unknown => Tr("Nieznany", "Unknown"),
        _ => terrain.ToString(),
    };

    public static string Of(TurnAction action) => action switch
    {
        TurnAction.Advance => Tr("Rozwój", "Advance"),
        TurnAction.FoundCity => Tr("Załóż Miasto", "Found City"),
        TurnAction.ActivateCity => Tr("Aktywuj Miasto", "Activate City"),
        TurnAction.Move => Tr("Ruch Jednostek", "Move Units"),
        TurnAction.Happiness => Tr("Zwiększenie Szczęśliwości", "Increase Happiness"),
        TurnAction.Influence => Tr("Wpływ Kulturowy", "Cultural Influence"),
        _ => action.ToString(),
    };

    /// <summary>Why something cannot be done in a turn; null when it can.</summary>
    public static string? Of(BarterProblem problem) => problem switch
    {
        BarterProblem.NotNow => Tr("Nie teraz", "Not now"),
        BarterProblem.Nothing => Tr("Oferta jest pusta", "The offer is empty"),
        BarterProblem.Short => Tr("Nie ma tyle do oddania", "There is not that much to give"),
        BarterProblem.NoRoom => Tr("Nie zmieści się w magazynie", "It will not fit in storage"),
        BarterProblem.NoCard => Tr("Tej karty nie ma już w ręce", "That card is no longer in hand"),
        BarterProblem.Pick => Tr("Wybierz karty, o które prosi oferta", "Pick the cards the offer asks for"),
        _ => null,
    };

    public static string? Of(TurnRefusal refusal) => refusal switch
    {
        TurnRefusal.None => null,
        TurnRefusal.NotNow => Tr("Nie teraz", "Not now"),
        TurnRefusal.Unannounced => Tr("Najpierw trzeba zapowiedzieć kartę, bo rywal może ją anulować",
            "Announce the card first, as a rival may cancel it"),
        TurnRefusal.NotYourTurn => Tr("Nie Twoja tura", "Not your turn"),
        TurnRefusal.NotYourBattle => Tr("Tylko w trakcie Twojej walki", "Only during your combat"),
        TurnRefusal.CardsRevealed => Tr("Karty są już odsłonięte", "The cards are already revealed"),
        TurnRefusal.NoActionCards => Tr("Nie masz kart akcji", "You have no action cards"),
        TurnRefusal.DefenderDecided => Tr("Obrońca już zdecydował", "The defender has already decided"),
        TurnRefusal.CardAlreadyPlayed => Tr("Zagrałeś już kartę", "You have already played a card"),
        TurnRefusal.NoOreLeft => Tr("Za mało rudy", "Not enough ore"),
        TurnRefusal.NoWoodLeft => Tr("Za mało drewna", "Not enough wood"),
        TurnRefusal.BarbariansStand => Tr("Barbarzyńcy się nie wycofują", "Barbarians do not retreat"),
        TurnRefusal.NowhereBack => Tr("Statki zwerbowane prosto do bitwy nie mają dokąd wrócić",
            "Ships recruited straight into a battle have nowhere to go back to"),
        TurnRefusal.OreWontFit => Tr("Ruda się nie zmieści", "The ore will not fit"),
        TurnRefusal.GoldWontFit => Tr("Złoto się nie zmieści", "The gold will not fit"),
        TurnRefusal.NoActionsLeft => Tr("Wszystkie akcje tej tury są już wykonane",
            "All actions of this turn are used"),
        TurnRefusal.RollPending => Tr("Najpierw rozstrzygnij rzut wpływu kulturowego",
            "Settle the cultural influence roll first"),
        TurnRefusal.AlreadyOwned => Tr("Masz już to rozwinięcie", "You already have this advance"),
        TurnRefusal.GovernmentChange => Tr("Formę rządów zmienia się w Fazie Podsumowania",
            "The government is changed in the Status Phase"),
        TurnRefusal.AdvanceClosed => Tr("Brakuje wymaganego rozwinięcia", "A required advance is missing"),
        TurnRefusal.CannotAfford => Tr("Nie stać Cię", "You cannot afford it"),
        TurnRefusal.WrongPayment => Tr("Zapłata nie zgadza się z kosztem", "The payment does not match the cost"),
        TurnRefusal.NotYourCity => Tr("To nie jest Twoje miasto", "This is not your city"),
        TurnRefusal.CityTired => Tr("1×: rozgniewane miasto już działało w tej turze",
            "1×: an angry city has already acted this turn"),
        TurnRefusal.AngryCity => Tr("Rozgniewane miasto nie buduje", "An angry city does not build"),
        TurnRefusal.NothingChosen => Tr("Nic nie wybrano", "Nothing chosen"),
        TurnRefusal.NothingThere => Tr("Pola wokół nic tu teraz nie dają", "The spaces around give nothing here now"),
        TurnRefusal.NotLent => Tr("Wielka Biblioteka nie pożycza rozwinięć form rządów",
            "The Great Library does not lend government advances"),
        TurnRefusal.NotDogma => Tr("Najpierw darmowe Rozwinięcie z Dogmatów: wybierz je albo z niego zrezygnuj",
            "The free advance from Dogma comes first: pick it or give it up"),
        TurnRefusal.TooMany => Tr("Za dużo", "Too many"),
        TurnRefusal.WrongField => Tr("Nie to pole", "Not this space"),
        TurnRefusal.NoSettler => Tr("Nie ma tu Twojego osadnika", "You have no settler here"),
        TurnRefusal.BadSite => Tr("Tu nie można założyć miasta", "No city can be founded here"),
        TurnRefusal.CityThere => Tr("Tu jest już miasto", "There is a city here already"),
        TurnRefusal.EnemyThere => Tr("Stoi tu wróg", "An enemy stands here"),
        TurnRefusal.NoPieceLeft => Tr("Nie masz już takich sztuk", "You have no such pieces left"),
        TurnRefusal.CannotBuild => Tr("Tego nie można tu wznieść", "This cannot be built here"),
        TurnRefusal.NoSea => Tr("Potrzebne sąsiednie morze", "An adjacent sea is needed"),
        TurnRefusal.NeedsPort => Tr("Statki werbuje tylko miasto z portem", "Only a city with a port recruits ships"),
        TurnRefusal.NeedsMarket => Tr("Kawalerię i słonie werbuje tylko miasto z targowiskiem",
            "Only a city with a market recruits cavalry and elephants"),
        TurnRefusal.NeedsAdvance => Tr("Brakuje wymaganego rozwinięcia", "A required advance is missing"),
        TurnRefusal.ArmyFull => Tr("Limit wojska na polu", "Army limit of the space"),
        TurnRefusal.NoEnemyCards => Tr("Barbarzyńcy nie grają kart", "Barbarians play no cards"),
        TurnRefusal.TradePending => Tr("Najpierw rozstrzygnij Szlaki Handlowe", "Settle the Trade Routes first"),
        TurnRefusal.OfferPending => Tr("Czeka oferta wymiany", "A trade offer is waiting"),
        TurnRefusal.CityCrowded => Tr("Najpierw rozstaw nadmiar wojska z miasta (Wercyngetoryks)",
            "First spread the excess army out of the city (Vercingetorix)"),
        TurnRefusal.SettlersFull => Tr("Za dużo osadników na polu", "Too many settlers on the space"),
        TurnRefusal.NoLeaderLeft => Tr("Nie ma już przywódców do zwerbowania", "No leaders left to recruit"),
        TurnRefusal.NoRoomOnShips => Tr("Brak miejsca na statkach", "No room on the ships"),
        TurnRefusal.NoUnits => Tr("Te jednostki nie mogą się teraz ruszyć", "These units cannot move now"),
        TurnRefusal.NeedsTactics => Tr("Wojsko rusza się dopiero z Taktyką", "An army moves only with Tactics"),
        TurnRefusal.BattlePending => Tr("Najpierw dokończ bitwę", "Finish the battle first"),
        TurnRefusal.RaidPending => Tr("Najpierw dokończ wydarzenie", "Finish the event first"),
        TurnRefusal.PickPiece => Tr("Wskaż, skąd przenosisz jednostkę", "Point to where you take the unit from"),
        TurnRefusal.PickLeader => Tr("Wybierz przywódcę", "Pick a leader"),
        TurnRefusal.OtherField => Tr("Ta karta daje rozwinięcie z innej dziedziny",
            "This card gives an advance of another group"),
        TurnRefusal.Plague => Tr("Zaraza: bez Higieny nie można wznosić budynków ani cudów",
            "Plague: without Sanitation no buildings or wonders can be built"),
        TurnRefusal.NeedsArmy => Tr("Na pole wroga wchodzi tylko wojsko albo statki",
            "Only army units or ships enter an enemy space"),
        TurnRefusal.Harried => Tr("Łupieżcy w pobliżu: ten osadnik nie może założyć miasta",
            "Raiders nearby: this settler cannot found a city"),
        TurnRefusal.Wooded => Tr("Kto wszedł w tej turze do lasu, nie może już atakować",
            "Units that entered a forest this turn cannot attack any more"),
        TurnRefusal.GardensShield => Tr("Ogrody: po wejściu na równinę nie można w tej turze atakować tego miasta",
            "Gardens: after entering a plain this city cannot be attacked this turn"),
        TurnRefusal.TooFar => Tr("Za daleko", "Too far"),
        TurnRefusal.AlreadySucceeded => Tr("Wpływ udał się już w tej turze", "Influence already succeeded this turn"),
        TurnRefusal.OwnCityOnly => Tr("Miasto pod cudzym wpływem działa tylko na siebie",
            "A city under another's influence affects only itself"),
        TurnRefusal.NoTarget => Tr("Nie ma tam budynku do przejęcia", "There is no building to take over there"),
        TurnRefusal.Guarded => Tr("Pomniki chronią miasta z cudem", "Monuments protect cities with a wonder"),
        TurnRefusal.AlreadyUsed => Tr("Już wykorzystane w tej turze", "Already used this turn"),
        TurnRefusal.RegionClaimed => Tr("Na tym obszarze leży już znacznik", "This region already has a marker"),
        TurnRefusal.OnlyCollect => Tr("Przy Wolności Ekonomicznej zbiera się tylko 1× w turze",
            "With Free Economy you collect only 1× per turn"),
        TurnRefusal.OverLimit => Tr("Nie zmieści się w limicie zasobów", "It will not fit within the resource limit"),
        TurnRefusal.NoAngryCity => Tr("Żadne Twoje miasto nie jest rozgniewane", "None of your cities is angry"),
        TurnRefusal.NoRoads => Tr("Drogi są dla jednostek lądowych idących z Twojego miasta lub do niego",
            "Roads are for land units moving from or to your city"),
        TurnRefusal.CityStays => Tr(
            "Przenieść można tylko nierozgniewane miasto o rozmiarze 1, bez cudów, które nie stanęło w górach",
            "Only a city that is not angry, of size 1, without wonders and not on mountains can be moved"),
        TurnRefusal.NoVictory => Tr("Potrzebna wygrana w tej turze bitwa z armią",
            "A battle won against an army this turn is needed"),
        TurnRefusal.AllHappy => Tr("Wszystkie Twoje miasta są zadowolone", "All your cities are happy"),
        TurnRefusal.NoAcademy => Tr("Nie masz żadnej akademii", "You have no academy"),
        TurnRefusal.NoCard => Tr("Nie masz na ręku takiej karty", "You do not have such a card in hand"),
        TurnRefusal.CardsNeedTactics => Tr("Karty w walce wymagają Taktyki", "Cards in combat need Tactics"),
        TurnRefusal.CardsBarred => Tr("W tej rundzie nie możesz zagrać karty", "You cannot play a card this round"),
        TurnRefusal.CardSpent => Tr("W tej rundzie karta już zagrana", "A card was already played this round"),
        TurnRefusal.AttackerOnly => Tr("Tylko dla atakującego", "For the attacker only"),
        TurnRefusal.LandOnly => Tr("Tylko w bitwie lądowej", "Only in a land battle"),
        TurnRefusal.NotHappy => Tr("Tylko w zadowolonym mieście", "Only in a happy city"),
        TurnRefusal.WonderBuilt => Tr("Ten cud stoi już na mapie", "This wonder already stands on the map"),
        TurnRefusal.ReservedForIbo => Tr("Przywódca IBO zarezerwował ten cud", "The IBO leader has reserved this wonder"),
        TurnRefusal.CityTooBig => Tr("Miasto nie może być większe: za mało osad albo pełne",
            "The city cannot grow: too few settlements, or it is full"),
        TurnRefusal.LighthouseNeedsPort => Tr("Latarnię wznosi tylko miasto z portem",
            "Only a city with a port builds the Lighthouse"),
        TurnRefusal.DefenderOnly => Tr("Tylko dla obrońcy", "For the defender only"),
        TurnRefusal.CityOnly => Tr("Tylko w bitwie o miasto", "Only in a battle for a city"),
        TurnRefusal.Truce => Tr("Negocjacje: z tym graczem nie ma teraz bitwy",
            "Negotiations: there is no battle with this player now"),
        TurnRefusal.NotAtStart => Tr("Tylko na początku tury", "Only at the start of a turn"),
        TurnRefusal.NoOneToChoose => Tr("Nie ma gracza do wskazania", "There is no player to choose"),
        TurnRefusal.NoConquest => Tr("Potrzebne przejęte w tej turze miasto lub wygrana bitwa",
            "A city captured or a battle won this turn is needed"),
        TurnRefusal.AlreadyAnswered => Tr("Karta o tej nazwie już zagrana po tym zdarzeniu",
            "A card of this name was already played after this happened"),
        TurnRefusal.CardFoiled => Tr("Fortel IBO ją anulował – do końca tury nie da się jej zagrać",
            "The IBO's Subterfuge canceled it – it cannot be played again this turn"),
        TurnRefusal.NothingToCopy => Tr("Nie ma czego skopiować", "There is nothing to copy"),
        TurnRefusal.NowhereToRetreat => Tr("Nie ma dokąd wykonać odwrotu", "There is nowhere to retreat to"),
        TurnRefusal.NoSecondStudy => Tr("Karta każe kupić dwa rozwinięcia tej grupy, a na drugie nie starczy",
            "The card has you buy two advances of this group, and you cannot afford the second"),
        TurnRefusal.NothingToInfluence => Tr("Nie ma celu, na który możesz teraz wpłynąć",
            "There is no target you can influence now"),
        TurnRefusal.NothingToCheer => Tr("Nie ma miasta, którego nastrój możesz teraz podnieść",
            "There is no city whose mood you can raise now"),
        _ => refusal.ToString(),
    };

    /// <summary>What a player is called at the table: by their civilization where the game has them.</summary>
    public static string Named(GameState? game, PlayerColor color) =>
        game?.CivilizationOf(color) is { } civilization ? Of(civilization) : Of(color);

    /// <summary>
    /// Whether that name is spoken of as many: "Fenicjanie wygrywają", "Egipt wygrywa". Chiny and Indie are many in
    /// Polish only.
    /// </summary>
    public static bool NamedAsMany(GameState? game, PlayerColor color) =>
        color == PlayerColor.Barbarians
        || game?.CivilizationOf(color) is { } civilization
        && (civilization is Civilization.Aztecs or Civilization.Babylonians or Civilization.Celts
                or Civilization.Huns or Civilization.Maya or Civilization.Phoenicians or Civilization.Vikings
            || !English && civilization is Civilization.China or Civilization.India);

    /// <summary>Who has won, as a verdict says it: "Wygrywa …", "Wygrywają …" or "Remis: … i …".</summary>
    public static string Verdict(GameState game, IReadOnlyList<PlayerColor> winners, Func<PlayerColor, string> name)
    {
        var said = winners.Count > 1 ? Tr("Remis:", "Tie:")
            : NamedAsMany(game, winners[0]) ? Tr("Wygrywają", "Winner:")
            : Tr("Wygrywa", "Winner:");
        return $"{said} {string.Join(Tr(" i ", " and "), winners.Select(name))}";
    }

    /// <summary>The form of a Polish word that goes with the number: 1 akcja, 2 akcje, 5 akcji.</summary>
    public static string Plural(int count, string one, string few, string many) =>
        count == 1 ? one
        : count % 10 is >= 2 and <= 4 && count % 100 is not (>= 12 and <= 14) ? few
        : many;

    /// <summary>The same in English: 1 action, 2 actions.</summary>
    public static string Plural(int count, string one, string many) => count == 1 ? one : many;

    /// <summary>An IBO's level, the number of the objectives it counts as completed.</summary>
    public static int Level(IboDifficulty difficulty) => (int)difficulty + 2;

    /// <summary>The name with the verb that goes with it.</summary>
    public static string Does(GameState? game, PlayerColor color, string one, string many) =>
        $"{Named(game, color)} {(NamedAsMany(game, color) ? many : one)}";

    /// <summary>The kind of a bot, as the tiles and tooltips say it.</summary>
    public static string Of(BotKind kind) => kind switch
    {
        BotKind.New => Tr("nowy", "new"),
        BotKind.Planning => Tr("planujący", "planning"),
        BotKind.Strategic => Tr("strategiczny", "strategic"),
        BotKind.Master => Tr("mistrzowski", "master"),
        _ => Tr("klasyczny", "classic"),
    };

    public static string Of(PlayerColor color) => color switch
    {
        PlayerColor.Blue => Tr("Niebieski", "Blue"),
        PlayerColor.Red => Tr("Czerwony", "Red"),
        PlayerColor.Purple => Tr("Fioletowy", "Purple"),
        PlayerColor.Yellow => Tr("Żółty", "Yellow"),
        PlayerColor.Green => Tr("Zielony", "Green"),
        PlayerColor.Orange => Tr("Pomarańczowy", "Orange"),
        PlayerColor.Pink => Tr("Różowy", "Pink"),
        PlayerColor.Cyan => Tr("Turkusowy", "Turquoise"),
        PlayerColor.Barbarians => Tr("Barbarzyńcy", "Barbarians"),
        _ => color.ToString(),
    };

    public static string Of(Deed deed) => deed switch
    {
        Deed.CaptiveForMood => Tr("Jeniec → {MoodToken}", "Captive → {MoodToken}"),
        Deed.CaptiveForCulture => Tr("Jeniec → {CultureToken}", "Captive → {CultureToken}"),
        Deed.Sacrifice => Tr("Ofiara: anuluj wydarzenie", "Sacrifice: cancel an event"),
        Deed.Calendar => Tr("Kalendarz: podejrzyj kartę wydarzenia", "Calendar: peek at the event card"),
        Deed.Inspire => Tr("Aleksander: karta bez akcji (1 {CultureToken})",
            "Alexander: a card without an action (1 {CultureToken})"),
        Deed.Offering => Tr("Kleopatra: ofiara (1 {CultureToken})", "Cleopatra: offering (1 {CultureToken})"),
        Deed.Spawn => Tr("Przywołaj Barbarzyńców", "Summon Barbarians"),
        Deed.DrawCards => Tr("August: karta akcji i celu (1 {CultureToken})",
            "Augustus: an action and an objective card (1 {CultureToken})"),
        Deed.Proconsul => Tr("Cezar: {Infantry} w zajętym mieście (1 {Gold})",
            "Caesar: {Infantry} in a captured city (1 {Gold})"),
        _ => Tr("Eryk: znacznik (1 {CultureToken})", "Erik: marker (1 {CultureToken})"),
    };

    public static string Of(Errand errand) => errand switch
    {
        Errand.Hegemony => Tr("Hegemonia: statek zakłada miasto", "Hegemony: a ship founds a city"),
        Errand.Push => Tr("Marqzen: przesuń wroga", "Marqzen: push the enemy"),
        Errand.Landing => Tr("Eryk: zejdź na ląd", "Erik: go ashore"),
        Errand.Fleet => Tr("Hanno: płyń flotą", "Hanno: sail the fleet"),
        Errand.Sprawl => Tr("Ekspansywność: rusz osadników", "Expansionism: move settlers"),
        Errand.Deploy => Tr("Rozstaw zwerbowanych", "Deploy the recruits"),
        _ => Tr("Łucznicy Konni: rusz nową kawalerię", "Horse Archers: move the new cavalry"),
    };

    public static string Of(CityElement element) => element switch
    {
        CityElement.Settlement => Tr("Osada", "Settlement"),
        CityElement.Port => Tr("Port", "Port"),
        CityElement.Temple => Tr("Świątynia", "Temple"),
        CityElement.Fortress => Tr("Forteca", "Fortress"),
        CityElement.Academy => Tr("Akademia", "Academy"),
        CityElement.Obelisk => Tr("Obelisk", "Obelisk"),
        CityElement.Market => Tr("Targowisko", "Market"),
        CityElement.Observatory => Tr("Obserwatorium", "Observatory"),
        _ => element.ToString(),
    };

    public static string Of(BattleCard card) => card switch
    {
        BattleCard.HighMorale => Tr("Wysokie Morale", "High Morale"),
        BattleCard.TacticalRetreat => Tr("Taktyczny Odwrót", "Tactical Retreat"),
        BattleCard.Flanking => Tr("Atak z Flanki", "Flank Attack"),
        BattleCard.TacticalManeuver => Tr("Manewr Taktyczny", "Tactical Maneuver"),
        BattleCard.WedgeFormation => Tr("Formacja Klina", "Wedge Formation"),
        BattleCard.Peltasts => Tr("Peltaści", "Peltasts"),
        BattleCard.Push => Tr("Napór", "Push"),
        BattleCard.Provocation => Tr("Prowokacja", "Provocation"),
        BattleCard.BetterPosition => Tr("Lepsza Pozycja", "Better Position"),
        BattleCard.Siege => Tr("Oblężenie", "Siege"),
        BattleCard.ForThePeople => Tr("Dla Ludzi", "For the People"),
        BattleCard.ImprovedDefense => Tr("Ulepszona Obrona", "Improved Defense"),
        BattleCard.PreparedDefense => Tr("Przygotowana Obrona", "Prepared Defense"),
        BattleCard.Scouts => Tr("Zwiadowcy", "Scouts"),
        BattleCard.Sacrifice => Tr("Poświęcenie", "Sacrifice"),
        _ => Tr("Łucznicy", "Archers"),
    };

    public static string Of(EventSign sign) => sign switch
    {
        EventSign.Barbarians => Tr("Przybycie Barbarzyńców", "Barbarians Appear"),
        EventSign.March => Tr("Ruch Barbarzyńców", "Barbarians Move"),
        EventSign.Pirates => Tr("Przybycie i Najazd Piratów", "Pirates Appear and Raid"),
        EventSign.Barren => Tr("Jałowa Ziemia", "Barren Land"),
        _ => Tr("Zyskujesz 2 {Gold}", "Gain 2 {Gold}"),
    };

    public static string Of(CardKind kind) => kind switch
    {
        CardKind.Action => Tr("Akcja", "Action"),
        CardKind.Objective => Tr("Cel", "Objective"),
        CardKind.Wonder => Tr("Cud", "Wonder"),
        _ => Tr("Wydarzenie", "Event"),
    };

    public static string Of(IboAction action) => action switch
    {
        IboAction.Advance => Tr("Rozwój", "Advance"),
        IboAction.Recruit => Tr("Werbunek", "Recruit"),
        IboAction.Attack => Tr("Atak", "Attack"),
        IboAction.Construct => Tr("Budowa", "Construct"),
        IboAction.Influence => Tr("Wpływ kulturowy", "Cultural influence"),
        _ => Tr("Akcja cywilizacji", "Civilization action"),
    };

    public static string Of(Heading way) => way switch
    {
        Heading.East => Tr("na wschód", "east"),
        Heading.NorthEast => Tr("na północny wschód", "north-east"),
        Heading.North => Tr("na północ", "north"),
        Heading.NorthWest => Tr("na północny zachód", "north-west"),
        Heading.West => Tr("na zachód", "west"),
        Heading.SouthWest => Tr("na południowy zachód", "south-west"),
        Heading.South => Tr("na południe", "south"),
        _ => Tr("na południowy wschód", "south-east"),
    };

    public static string Of(ScoreKind kind) => kind switch
    {
        ScoreKind.Settlements => Tr("Budynki", "Buildings"),
        ScoreKind.Advances => Tr("Rozwinięcia", "Advances"),
        ScoreKind.Objectives => Tr("Cele", "Objectives"),
        ScoreKind.Wonders => Tr("Cuda", "Wonders"),
        ScoreKind.Events => Tr("Wydarzenia", "Events"),
        ScoreKind.Leaders => Tr("Przywódcy", "Leaders"),
        ScoreKind.Runestones => Tr("Kamienie Runiczne", "Rune Stones"),
        ScoreKind.Captives => Tr("Jeńcy", "Captives"),
        ScoreKind.Druids => Tr("Druidzi", "Druids"),
        _ => Tr("Zdolności Przywódcy", "Leader Abilities"),
    };

    public static string Of(Wonder wonder) => wonder switch
    {
        Wonder.Arena => Tr("Wielka Arena", "Great Arena"),
        Wonder.Mausoleum => Tr("Wielkie Mauzoleum", "Great Mausoleum"),
        Wonder.Gardens => Tr("Wielkie Ogrody", "Great Gardens"),
        Wonder.Pyramid => Tr("Wielkie Piramidy", "Great Pyramids"),
        Wonder.Library => Tr("Wielka Biblioteka", "Great Library"),
        Wonder.Statue => Tr("Wielki Posąg", "Great Statue"),
        Wonder.Lighthouse => Tr("Wielka Latarnia Morska", "Great Lighthouse"),
        Wonder.Wall => Tr("Wielki Mur", "Great Wall"),
        _ => wonder.ToString(),
    };

    public static string Of(UnitType unit) => unit switch
    {
        UnitType.Settler => Tr("Osadnik", "Settler"),
        UnitType.Infantry => Tr("Piechota", "Infantry"),
        UnitType.Elephant => Tr("Słoń", "Elephant"),
        UnitType.Cavalry => Tr("Kawaleria", "Cavalry"),
        UnitType.Leader => Tr("Przywódca", "Leader"),
        UnitType.Ship => Tr("Statek", "Ship"),
        _ => unit.ToString(),
    };

    public static string? Of(UnitRefusal refusal) => refusal switch
    {
        UnitRefusal.FieldHidden => Tr("Pole jest zakryte mgłą", "The space is hidden by fog"),
        UnitRefusal.NotInGame => Tr("Ten kolor nie bierze udziału w grze", "This color does not take part in the game"),
        UnitRefusal.NotForBarbarians => Tr("Barbarzyńcy nie mają osadników ani przywódców",
            "Barbarians have no settlers or leaders"),
        UnitRefusal.NoField => Tr("Tu nie ma pola", "There is no space here"),
        UnitRefusal.ShipOnLand => Tr("Statek pływa tylko po wodzie", "A ship sails on water only"),
        UnitRefusal.OtherPlayer => Tr("Stoją tu jednostki innego gracza", "Another player's units stand here"),
        UnitRefusal.LeaderAlreadyOnMap => Tr("Ten gracz ma już przywódcę na mapie",
            "This player already has a leader on the map"),
        UnitRefusal.NoLeaderLeft => Tr("Wszyscy trzej przywódcy tego gracza są straceni",
            "All three leaders of this player are lost"),
        UnitRefusal.ArmyFull => Tr(
            $"Limit wojska na polu: {GameState.ArmyLimit} (z Kserksesem {GameState.XerxesArmyLimit})",
            $"Army limit of the space: {GameState.ArmyLimit} (with Xerxes {GameState.XerxesArmyLimit})"),
        UnitRefusal.SettlersFull => Tr($"Na polu najwyżej {GameState.SettlerLimit} osadników",
            $"At most {GameState.SettlerLimit} settlers on a space"),
        UnitRefusal.NoRoomOnShips => Tr("Brak miejsca na statkach", "No room on the ships"),
        UnitRefusal.NoPieceLeft => Tr("Wszystkie sztuki tego gracza są już na mapie",
            "All of this player's pieces are already on the map"),
        _ => null,
    };

    public static string? Of(CityRefusal refusal) => refusal switch
    {
        CityRefusal.NotInGame => Tr("Ten kolor nie bierze udziału w grze", "This color does not take part in the game"),
        CityRefusal.NeedsSettlement => Tr("Najpierw postaw osadę", "Place a settlement first"),
        CityRefusal.NeedsAdvance => Tr("Brakuje wymaganego rozwinięcia", "A required advance is missing"),
        CityRefusal.NotHappy => Tr("Tylko w zadowolonym mieście", "Only in a happy city"),
        CityRefusal.CityFull => Tr($"Wszystkie {GameState.CitySlots} miejsca w mieście są zajęte",
            $"All {GameState.CitySlots} places in the city are taken"),
        CityRefusal.CityTooBig => Tr("Miasto nie może być większe niż liczba osad gracza",
            "A city cannot be larger than the number of the player's settlements"),
        CityRefusal.BarbarianCity => Tr("To osada Barbarzyńców – nie ma w niej budynków ani cudów",
            "This is a Barbarian settlement – it has no buildings or wonders"),
        CityRefusal.SettlementInUse => Tr("Najpierw usuń budynki i cud", "Remove the buildings and the wonder first"),
        CityRefusal.LastCity => Tr("To ostatnia osada – może ją tylko zdobyć przeciwnik",
            "This is the last settlement – only an opponent can take it"),
        CityRefusal.NotForBarbarians => Tr("Barbarzyńcy mają tylko osadę", "Barbarians have only a settlement"),
        CityRefusal.NoPieceLeft => Tr("Wszystkie sztuki tego gracza są już na mapie",
            "All of this player's pieces are already on the map"),
        CityRefusal.WonderTaken => Tr("Ten cud stoi już na innym polu", "This wonder already stands on another space"),
        CityRefusal.NoSea => Tr("Miasto nie leży nad morzem", "The city is not by the sea"),
        _ => null,
    };

    public static string Of(AdvanceGroup group) => group switch
    {
        AdvanceGroup.Agriculture => Tr("Rolnictwo", "Agriculture"),
        AdvanceGroup.Construction => Tr("Budownictwo", "Construction"),
        AdvanceGroup.Seafaring => Tr("Żegluga", "Seafaring"),
        AdvanceGroup.Education => Tr("Edukacja", "Education"),
        AdvanceGroup.Warfare => Tr("Wojskowość", "Warfare"),
        AdvanceGroup.Spirituality => Tr("Duchowość", "Spirituality"),
        AdvanceGroup.Economy => Tr("Ekonomia", "Economy"),
        AdvanceGroup.Culture => Tr("Tradycje", "Culture"),
        AdvanceGroup.Science => Tr("Nauka", "Science"),
        AdvanceGroup.Democracy => Tr("Demokracja", "Democracy"),
        AdvanceGroup.Autocracy => Tr("Autokracja", "Autocracy"),
        AdvanceGroup.Theocracy => Tr("Teokracja", "Theocracy"),
        _ => group.ToString(),
    };

    public static string Of(Scenario scenario) => scenario switch
    {
        Scenario.Mediterranean => Tr("Basen Morza Śródziemnego", "Mediterranean Basin"),
        Scenario.Asia => Tr("Azja", "Asia"),
        Scenario.Mesopotamia => Tr("Mezopotamia", "Mesopotamia"),
        _ => Tr("Ameryka", "America"),
    };

    public static string Of(Civilization civilization) => civilization switch
    {
        Civilization.Aztecs => Tr("Aztekowie", "Aztecs"),
        Civilization.Babylonians => Tr("Babilończycy", "Babylonians"),
        Civilization.Celts => Tr("Celtowie", "Celts"),
        Civilization.China => Tr("Chiny", "China"),
        Civilization.Egypt => Tr("Egipt", "Egypt"),
        Civilization.Phoenicians => Tr("Fenicjanie", "Phoenicians"),
        Civilization.Greece => Tr("Grecja", "Greece"),
        Civilization.Huns => Tr("Hunowie", "Huns"),
        Civilization.India => Tr("Indie", "India"),
        Civilization.Japan => Tr("Japonia", "Japan"),
        Civilization.Carthage => Tr("Kartagina", "Carthage"),
        Civilization.Maya => Tr("Majowie", "Maya"),
        Civilization.Persia => Tr("Persja", "Persia"),
        Civilization.Rome => Tr("Rzym", "Rome"),
        _ => Tr("Wikingowie", "Vikings"),
    };

    public static string Of(Advance advance) => advance switch
    {
        Advance.Farming => Tr("Uprawy", "Farming"),
        Advance.Storage => Tr("Magazynowanie", "Storage"),
        Advance.Irrigation => Tr("Irygacja", "Irrigation"),
        Advance.Husbandry => Tr("Hodowla Zwierząt", "Husbandry"),
        Advance.Mining => Tr("Górnictwo", "Mining"),
        Advance.Engineering => Tr("Inżynieria", "Engineering"),
        Advance.Sanitation => Tr("Higiena", "Sanitation"),
        Advance.Roads => Tr("Drogi", "Roads"),
        Advance.Fishing => Tr("Rybołówstwo", "Fishing"),
        Advance.Navigation => Tr("Nawigacja", "Navigation"),
        Advance.Warships => Tr("Okręty Wojenne", "Warships"),
        Advance.Cartography => Tr("Kartografia", "Cartography"),
        Advance.Writing => Tr("Pismo", "Writing"),
        Advance.PublicEducation => Tr("Powszechna Edukacja", "Public Education"),
        Advance.FreeEducation => Tr("Darmowa Edukacja", "Free Education"),
        Advance.Philosophy => Tr("Filozofia", "Philosophy"),
        Advance.Tactics => Tr("Taktyka", "Tactics"),
        Advance.SiegeCraft => Tr("Machiny Oblężnicze", "Siegecraft"),
        Advance.SteelWeapons => Tr("Stalowa Broń", "Steel Weapons"),
        Advance.Draft => Tr("Pobór", "Draft"),
        Advance.Myths => Tr("Mity", "Myths"),
        Advance.Rituals => Tr("Rytuały", "Rituals"),
        Advance.Priesthood => Tr("Kapłaństwo", "Priesthood"),
        Advance.StateReligion => Tr("Religia Państwowa", "State Religion"),
        Advance.Bartering => Tr("Handel Wymienny", "Bartering"),
        Advance.Taxes => Tr("Podatki", "Taxes"),
        Advance.TradeRoutes => Tr("Szlaki Handlowe", "Trade Routes"),
        Advance.Currency => Tr("Waluta", "Currency"),
        Advance.Arts => Tr("Sztuka", "Arts"),
        Advance.Sports => Tr("Cyrk i Sport", "Sports"),
        Advance.Monuments => Tr("Pomniki", "Monuments"),
        Advance.Theatre => Tr("Teatr i Muzyka", "Drama and Music"),
        Advance.Math => Tr("Matematyka", "Math"),
        Advance.Astronomy => Tr("Astronomia", "Astronomy"),
        Advance.Medicine => Tr("Medycyna", "Medicine"),
        Advance.Metallurgy => Tr("Metalurgia", "Metallurgy"),
        Advance.Voting => Tr("Głosowanie", "Voting"),
        Advance.SeparationOfPowers => Tr("Podział Władzy", "Separation of Powers"),
        Advance.CivilLiberties => Tr("Wolności Obywatelskie", "Civil Liberties"),
        Advance.FreeEconomy => Tr("Wolność Ekonomiczna", "Free Economy"),
        Advance.Nationalism => Tr("Nacjonalizm", "Nationalism"),
        Advance.Totalitarianism => Tr("Totalitaryzm", "Totalitarianism"),
        Advance.AbsolutePower => Tr("Władza Absolutna", "Absolute Power"),
        Advance.ForcedLabor => Tr("Pańszczyzna", "Forced Labor"),
        Advance.Dogma => Tr("Dogmaty", "Dogma"),
        Advance.Devotion => Tr("Pobożność", "Devotion"),
        Advance.Conversion => Tr("Konwersja", "Conversion"),
        Advance.Fanaticism => Tr("Fanatyzm", "Fanaticism"),
        _ => advance.ToString(),
    };

    /// <summary>What an advance does, as the board has it, and what it opens to be built.</summary>
    public static string Effect(Advance advance)
    {
        var opens = Enum.GetValues<CityElement>().Where(element => element.Requirement() == advance).Select(Of)
            .Concat(Enum.GetValues<Wonder>().Where(wonder => wonder.Requirement() == advance).Select(Of))
            .ToList();
        return opens.Count == 0
            ? Does(advance)
            : $"{Does(advance)}\n{Tr("Pozwala wznieść", "Lets you build")}: {string.Join(", ", opens)}.";
    }

    private static string Does(Advance advance) => advance switch
    {
        Advance.Farming => Tr("Twoje Miasta mogą Zbierać Żywność z Równin i Drewno z Lasu.",
            "Your cities may collect Food from plains and Wood from forests."),
        Advance.Storage => Tr("Twój limit Żywności zostaje zwiększony z 2 do 7.",
            "Your Food limit is raised from 2 to 7."),
        Advance.Irrigation => Tr("• Twoje Miasta mogą Zbierać Żywność z Pustkowi.\n• Zignoruj Wydarzenia „Głód”.",
            "• Your cities may collect Food from wasteland.\n• Ignore “Famine” events."),
        Advance.Husbandry => Tr("1×: Możesz Zebrać z 1 pola Lądu (lub z 2, jeśli masz Drogi) oddalonego o 2 pola Lądu.",
            "1×: You may collect from 1 land space (or 2, if you have Roads) 2 land spaces away."),

        Advance.Mining => Tr("Twoje Miasta mogą Zbierać Rudę z Gór.", "Your cities may collect Ore from mountains."),
        Advance.Engineering => Tr("• Natychmiast dobierz 1 kartę Cudu.\n• Możesz Wznosić Cud w Zadowolonych Miastach.",
            "• Immediately draw 1 wonder card.\n• You may build wonders in happy cities."),
        Advance.Sanitation => Tr(
            "• Zwerbuj: Możesz kupić pojedynczego Osadnika za 1 Nastrój.\n• Zignoruj Wydarzenia „Zaraza” i „Epidemia”.",
            "• Recruit: You may buy a single settler for 1 Mood.\n• Ignore “Plague” and “Epidemic” events."),
        Advance.Roads => Tr(
            "Możesz zignorować teren i/lub poruszyć się o 2 pola, jeśli Poruszasz się do/ze swoich Miast (zapłać " +
            "1 Żywność + 1 Rudę za grupę).",
            "You may ignore terrain and/or move 2 spaces when moving to or from your cities (pay 1 Food + 1 Ore " +
            "per group)."),

        Advance.Fishing => Tr("Twoje Miasta mogą Zbierać Żywność z jednego sąsiadującego pola Morza.",
            "Your cities may collect Food from one adjacent sea space."),
        Advance.Navigation => Tr("Statki mogą Poruszać się dookoła Mapy do innych grup pól Morza.",
            "Ships may move around the map to other groups of sea spaces."),
        Advance.Warships => Tr(
            "Anuluj 1 „trafienie” w 1. Rundzie Bitew Morskich (oraz Bitew Lądowych, jeśli Armie zaatakują ze " +
            "Statków).",
            "Cancel 1 “hit” in the 1st round of sea battles (and of land battles, if armies attack from ships)."),
        Advance.Cartography => Tr(
            "Po Akcji Ruchu, w której poruszyłeś co najmniej 1 Statek, zyskujesz 1 Ideę (+1 Kultura, jeśli użyłeś " +
            "Nawigacji).",
            "After a movement action in which you moved at least 1 ship, gain 1 Idea (+1 Culture if you used " +
            "Navigation)."),

        Advance.Writing => Tr("Natychmiast dobierz 1 kartę Akcji i 1 kartę Celu.",
            "Immediately draw 1 action card and 1 objective card."),
        Advance.PublicEducation => Tr("1×: Zbierz: Zyskujesz 1 Ideę, jeśli Miasto ma Akademię.",
            "1×: Collect: Gain 1 Idea if the city has an academy."),
        Advance.FreeEducation => Tr(
            "1×: Po zakupie Rozwinięcia z użyciem co najmniej 1 Złota lub Idei: Możesz wymienić 1 Ideę na 1 Nastrój.",
            "1×: After buying an advance using at least 1 Gold or Idea: You may exchange 1 Idea for 1 Mood."),
        Advance.Philosophy => Tr("• Natychmiast zyskujesz 1 Ideę.\n• Zyskujesz 1 Ideę po zdobyciu Rozwinięcia Nauki.",
            "• Immediately gain 1 Idea.\n• Gain 1 Idea after gaining a Science advance."),

        Advance.Tactics => Tr("• Możesz Poruszać Jednostki Wojskowe.\n• Możesz używać Taktyk na kartach Akcji.",
            "• You may move army units.\n• You may use the tactics on action cards."),
        Advance.SiegeCraft => Tr(
            "Przed Bitwą Lądową: Zapłać, aby anulować zdolność +1 kość Fortecy (2 Drewna) i/lub jej zdolność do " +
            "anulowania „trafienia” (2 Rudy).",
            "Before a land battle: Pay to cancel a fortress's +1 die ability (2 Wood) and/or its ability to cancel " +
            "a “hit” (2 Ore)."),
        Advance.SteelWeapons => Tr(
            "Przed Bitwą Lądową: Zapłać 1 Rudę, aby dodać +2 CV w każdej Rundzie Walki lub +1 CV, jeśli wróg ma " +
            "Stalową Broń.",
            "Before a land battle: Pay 1 Ore to add +2 CV in each combat round, or +1 CV if the enemy has " +
            "Steel Weapons."),
        Advance.Draft => Tr("Zwerbuj: Możesz kupić pojedynczą Jednostkę Piechoty za 1 Nastrój.",
            "Recruit: You may buy a single infantry unit for 1 Mood."),

        Advance.Myths => Tr("Możesz zapłacić 1 Nastrój, aby uniknąć obniżenia Nastroju Miasta wskutek Wydarzenia.",
            "You may pay 1 Mood to keep an event from lowering the mood of a city."),
        Advance.Rituals => Tr("Zwiększ Szczęśliwość: Surowce mogą być użyte jako Nastrój.",
            "Increase Happiness: Resources may be used as Mood."),
        Advance.Priesthood => Tr("1×: Rozwinięcia Nauki mogą być kupione bez ponoszenia kosztu Żywności.",
            "1×: Science advances may be bought without paying the Food cost."),
        Advance.StateReligion => Tr("1×: Wznieś Świątynię bez ponoszenia kosztu Żywności.",
            "1×: Build a temple without paying the Food cost."),

        Advance.Bartering => Tr("1×: Dodatkowa Akcja: Odrzuć kartę za 1 Złoto lub Kulturę.",
            "1×: Free Action: Discard a card for 1 Gold or Culture."),
        Advance.Taxes => Tr(
            "1×: Jako Akcja: Zapłać 1 Nastrój, aby zyskać 1 Żywność/Rudę/Drewno za każde posiadane Miasto.",
            "1×: As an Action: Pay 1 Mood to gain 1 Food/Ore/Wood for each city you have."),
        Advance.TradeRoutes => Tr(
            "Początek tury: Zyskujesz 1 Żywność za Statek lub Osadnika (maks. 4), które możesz połączyć z różnymi " +
            "Miastami wroga (nie Rozgniewanymi) w zasięgu 2 pól.",
            "Start of turn: Gain 1 Food for each ship or settler (max. 4) that you can connect to a different " +
            "enemy city (not angry) within 2 spaces."),
        Advance.Currency => Tr("Możesz zyskać Złoto z Podatków i Szlaków Handlowych zamiast innych Surowców.",
            "You may gain Gold from Taxes and Trade Routes instead of other resources."),

        Advance.Arts => Tr("1×: Dodatkowa Akcja: Zapłać 1 Kulturę, aby wykonać Akcję Wpływu Kulturowego.",
            "1×: Free Action: Pay 1 Culture to take a Cultural Influence action."),
        Advance.Sports => Tr("Jako Akcja: Zapłać 1 (lub 2) Kultury, aby poprawić Nastrój Miasta o 1 (lub 2 poziomy).",
            "As an Action: Pay 1 (or 2) Culture to raise the mood of a city by 1 (or 2) levels."),
        Advance.Monuments => Tr(
            "• Natychmiast dobierz 1 kartę Cudu.\n• Wpływ Kulturowy: Wrogowie nie mogą brać za cel Twoich Miast z Cudem.",
            "• Immediately draw 1 wonder card.\n• Cultural influence: Enemies cannot target your cities with a wonder."),
        Advance.Theatre => Tr("1×: Dodatkowa Akcja: Wymień 1 Nastrój na 1 Kulturę lub odwrotnie.",
            "1×: Free Action: Exchange 1 Mood for 1 Culture or the other way round."),

        Advance.Math => Tr("Inżynieria i Drogi mogą być kupione bez ponoszenia kosztu Żywności.",
            "Engineering and Roads may be bought without paying the Food cost."),
        Advance.Astronomy => Tr("Nawigacja i Kartografia mogą być kupione bez ponoszenia kosztu Żywności.",
            "Navigation and Cartography may be bought without paying the Food cost."),
        Advance.Medicine => Tr("Po Akcji Werbunku: Odzyskaj 1 wydany Surowiec.",
            "After a recruit action: Take back 1 resource you spent."),
        Advance.Metallurgy => Tr(
            "• Jeśli Zebrałeś co najmniej 2 Rudy, jedną z nich może być Złoto.\n" +
            "• Używaj za darmo Stalowej Broni przeciwko wrogom bez Stalowej Broni.",
            "• If you collected at least 2 Ore, one of them may be Gold.\n" +
            "• Use Steel Weapons for free against enemies without Steel Weapons."),

        Advance.Voting => Tr("Dodatkowa Akcja: Zapłać 1 Nastrój, aby wykonać Akcję Zwiększenia Szczęśliwości.",
            "Free Action: Pay 1 Mood to take an Increase Happiness action."),
        Advance.SeparationOfPowers => Tr(
            "Wpływ Kulturowy: Wrogowie nie mogą wzmacniać zasięgu lub rzutu przeciwko Twoim Zadowolonym Miastom.",
            "Cultural influence: Enemies cannot boost range or roll against your happy cities."),
        Advance.CivilLiberties => Tr(
            "• Jako Akcja: Zyskujesz 3 Nastroju.\n• Skorzystanie z Poboru kosztuje dodatkowy Nastrój.",
            "• As an Action: Gain 3 Mood.\n• Using Draft costs one more Mood."),
        Advance.FreeEconomy => Tr(
            "1×: Dodatkowa Akcja: Zapłać 1 Nastrój, aby Zebrać (musi to być jedyna akcja Zebrania w tej turze).",
            "1×: Free Action: Pay 1 Mood to collect (this must be the only collect action of the turn)."),

        Advance.Nationalism => Tr(
            "Po Zwerbowaniu co najmniej 1 Jednostki Wojskowej lub Statku: Zyskujesz 1 Nastrój lub 1 Kulturę.",
            "After recruiting at least 1 army unit or ship: Gain 1 Mood or 1 Culture."),
        Advance.Totalitarianism => Tr(
            "Wpływ Kulturowy: Wrogowie nie mogą wzmacniać zasięgu lub rzutu przeciwko Twoim Miastom z Armiami.",
            "Cultural influence: Enemies cannot boost range or roll against your cities with armies."),
        Advance.AbsolutePower => Tr("1×: Zapłać 2 Nastroju, aby wykonać dodatkową Akcję Główną.",
            "1×: Pay 2 Mood to take an extra main action."),
        Advance.ForcedLabor => Tr(
            "1×: Zapłać 1 Nastrój, aby w tej turze traktować Twoje Rozgniewane Miasta jako Neutralne " +
            "(nadal mogą być aktywowane tylko 1×).",
            "1×: Pay 1 Mood to treat your angry cities as neutral this turn (they can still be activated only 1×)."),

        Advance.Dogma => Tr(
            "• Po Wzniesieniu Świątyni: Zyskujesz darmowe Rozwinięcie Teokracji.\n• Jesteś ograniczony do 2 Idei.",
            "• After building a temple: Gain a free Theocracy advance.\n• You are limited to 2 Ideas."),
        Advance.Devotion => Tr(
            "Wpływ Kulturowy: Wrogowie nie mogą wzmacniać zasięgu lub rzutu przeciwko Twoim Miastom ze Świątyniami.",
            "Cultural influence: Enemies cannot boost range or roll against your cities with temples."),
        Advance.Conversion => Tr("Wpływ Kulturowy: Dodaj +1 do rzutu i zyskaj 1 Kulturę w przypadku sukcesu.",
            "Cultural influence: Add +1 to the roll and gain 1 Culture on success."),
        Advance.Fanaticism => Tr(
            "Bitwa w dowolnym Mieście ze Świątynią:\n• Dodaj +2 CV w 1. Rundzie.\n" +
            "• Przegrana: Zyskujesz darmową Piechotę w Mieście.",
            "Battle in any city with a temple:\n• Add +2 CV in the 1st round.\n" +
            "• If you lose: Gain a free infantry in the city."),
        _ => throw new ArgumentOutOfRangeException(nameof(advance), advance, null),
    };

    public static string Of(AdvanceRefusal refusal, Advance advance) => refusal switch
    {
        AdvanceRefusal.NeedsTopAdvance => $"{Tr("Najpierw", "First")}: {Of(advance.Group().Top())}",
        AdvanceRefusal.NeedsRequirement when advance.Group().Requirement() is { } needed =>
            $"{Tr("Najpierw", "First")}: {Of(needed)}",
        AdvanceRefusal.GroupInUse => Tr("Najpierw odznacz pozostałe z tej grupy",
            "Unmark the others of this group first"),
        AdvanceRefusal.GovernmentInUse => Tr("Wymaga tego Twoja forma rządów", "Your government requires it"),
        _ => "",
    };

    public static string Of(Ability ability) =>
        GameState.AdvanceOf(ability) is { } advance ? Of(advance) : Of(Wonder.Statue);

    /// <summary>What an icon of a card stands for, by the name it has between the braces.</summary>
    public static string OfSign(string icon) =>
        icon == CardMarkup.CombatValue ? Tr("CV – wartość bojowa", "CV – combat value")
        : icon == CardMarkup.Barbarians ? Tr("Barbarzyńcy", "Barbarians")
        : icon == CardMarkup.Wonder ? Tr("Cud", "Wonder")
        : icon == CardMarkup.Points ? Tr("Punkty zwycięstwa", "Victory points")
        : Enum.TryParse<Resource>(icon, out var resource) ? Of(resource)
        : Enum.TryParse<UnitType>(icon, out var unit) ? Of(unit)
        : Enum.TryParse<Mood>(icon, out var mood) ? Of(mood)
        : Enum.TryParse<Terrain>(icon, out var terrain) ? Of(terrain)
        : Of(Enum.Parse<CityElement>(icon));

    public static string Of(Resource resource) => resource switch
    {
        Resource.Food => Tr("Żywność", "Food"),
        Resource.Ore => Tr("Ruda", "Ore"),
        Resource.Wood => Tr("Drewno", "Wood"),
        Resource.Ideas => Tr("Idee", "Ideas"),
        Resource.Gold => Tr("Złoto", "Gold"),
        Resource.MoodToken => Tr("Nastrój", "Mood"),
        Resource.CultureToken => Tr("Kultura", "Culture"),
        Resource.Captive => Tr("Jeńcy", "Captives"),
        _ => resource.ToString(),
    };

    public static string? Of(TradeProblem problem) => problem switch
    {
        TradeProblem.TooManyRoutes => Tr("Nie masz tylu szlaków", "You do not have that many routes"),
        TradeProblem.NoRoom => Tr("Tyle się nie zmieści", "That much will not fit"),
        TradeProblem.PaidTooMany => Tr("Za mało szlaków, by zapłacić wszystkim wybranym",
            "Too few routes to pay everyone chosen"),
        TradeProblem.Unpaid => Tr("Za mało złota dla przeciwników przy tylu szlakach",
            "Too little gold for the opponents with that many routes"),
        TradeProblem.FoodOnly => Tr("Szlaki do Barbarzyńców przynoszą tylko żywność",
            "Routes to Barbarians bring only food"),
        TradeProblem.NoInfluence => Tr("Kulturę dają tylko szlaki do miast pod Twoim wpływem",
            "Only routes to cities under your influence give culture"),
        _ => null,
    };

    public static string Of(Mood mood) => mood switch
    {
        Mood.None => Tr("Neutralny", "Neutral"),
        Mood.Happy => Tr("Zadowolony", "Happy"),
        Mood.Angry => Tr("Rozgniewany", "Angry"),
        _ => mood.ToString(),
    };
}
