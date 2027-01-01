namespace CoC.Game;

public enum Civilization
{
    Aztecs, Babylonians, Celts, China, Egypt, Phoenicians, Greece, Huns, India, Japan, Carthage, Maya, Persia, Rome,
    Vikings,
}

/// <summary>The advances of the civilization boards, four to a civilization in the order of the civilizations.</summary>
public enum CivPower
{
    Captives, HumanSacrifice, Tribute, AztecGold,
    Canals, Codex, Astrology, Ziggurats,
    TribalWars, TribalAllies, Druids, TribalTrade,
    RicePaddies, Sprawl, Fireworks, Boxers,
    FloodPlains, Architecture, Embalming, ManGod,
    Alphabet, CityIndependence, Biremes, Cedars,
    Training, Spartans, Hellenization, Polis,
    Nomads, MountedArchers, Raiders, HunTribes,
    IndianElephants, Proselytism, Prosperity, Poetry,
    Pottery, Horsemanship, Subterfuge, Shogunate,
    Warbeasts, Hegemony, PirateAllies, Mercenaries,
    Terracing, Stelae, Ballcourts, Calendar,
    Elephants, Immortals, Zoroastrianism, Banking,
    Aqueducts, ImperialRoads, SlaveEconomy, Provinces,
    Shipcraft, Longships, Runestones, Marauders,
}

/// <summary>The three leaders of every civilization, in the order of the places on its board.</summary>
public enum Leader
{
    Acamapichtli, Ahuitzotl, Marqzen,
    Hammurabi, Nebuchadnezzar, Nabopolassar,
    Boudica, Viriatus, Vercingetorix,
    Qin, WuZetian, SunTzu,
    Imhotep, Cleopatra, Ramses,
    Ithobaal, Hiram, Pygmalion,
    Alexander, Leonidas, Pericles,
    Attila, Rugila, Bleda,
    Akbar, Ashoka, Gupta,
    Suiko, GoToba, Jimmu,
    Hanno, Dido, Hannibal,
    WakChanil, SiyajKak, Pakal,
    Cyrus, Darius, Xerxes,
    Caesar, Augustus, Sulla,
    Ragnar, Eric, Cnut,
}

/// <summary>
/// One of the four advances only one civilization has. It is not bought: it comes with the advance it is tied to.
/// </summary>
/// <param name="With">The advance that brings it; none where any form of government does.</param>
public sealed record CivAdvance(CivPower Power, Bilingual Names, Advance? With, Bilingual Texts)
{
    /// <summary>Its name, in the language being read.</summary>
    public string Name => Names;

    public string Text => Texts;
}

/// <summary>
/// Where a leader of a civilization is: still to be had, chosen and waiting for a figure, on the map, or gone.
/// </summary>
public enum LeaderState
{
    Pool,
    Chosen,
    OnMap,
    Lost,
}

public sealed record CivLeader(Leader Leader, Bilingual Names, Bilingual Texts)
{
    /// <summary>Their name, in the language being read.</summary>
    public string Name => Names;

    public string Text => Texts;
}

/// <summary>
/// What is on the civilization boards and leader cards, word for word from the pieces themselves, icons put into
/// words. The pieces come before the annex of the rulebook where the two differ.
/// </summary>
public static class Civilizations
{
    public const int AdvancesEach = 4;
    public const int LeadersEach = 3;

    public static IReadOnlyList<CivAdvance> Advances(this Civilization civilization) => AllAdvances[civilization];

    /// <summary>
    /// The historical cities of the civilization, its capital first and those added later last, as saved games and the
    /// history keep them: in Polish. <see cref="Shown"/> turns one into the language being read.
    /// </summary>
    public static IReadOnlyList<string> CityNames(this Civilization civilization) =>
        [.. AllCities[civilization].Concat(LaterCities[civilization]).Select(city => city.Polish)];

    /// <summary>
    /// The name of a city as it is kept (the Polish one, or M3 for a city without a name) in the language being read.
    /// A list of them with commas between is turned name by name; anything else comes back as it is.
    /// </summary>
    public static string Shown(string stored) =>
        English ? string.Join(", ", stored.Split(", ").Select(InEnglish)) : stored;

    private static string InEnglish(string stored) =>
        EnglishCities.TryGetValue(stored, out var english) ? english
        : stored is ['M', .. var number] && number.Length > 0 && number.All(char.IsAsciiDigit) ? $"C{number}"
        : stored;

    /// <summary>How many of the names at the end were added later: they are drawn only after the others.</summary>
    public static int LaterCityNames(this Civilization civilization) => LaterCities[civilization].Length;

    public static IReadOnlyList<CivLeader> Leaders(this Civilization civilization) => AllLeaders[civilization];

    /// <summary>The name of one of the three leaders.</summary>
    public static string LeaderName(this Civilization civilization, int leader) => AllLeaders[civilization][leader].Name;

    /// <summary>The leader as their civilization has them, whoever leads with them in this game.</summary>
    public static CivLeader LeaderCard(this Leader leader) =>
        AllLeaders.Values.SelectMany(leaders => leaders).First(card => card.Leader == leader);

    // no initials are taken of titles and numbers
    private static readonly Bilingual[] Titles =
    [
        Both("Król", "King"), Both("Królowa", "Queen"), Both("Cesarz", "Emperor"), Both("Cesarzowa", "Empress"),
        Both("Maharadża", "Maharaja"),
    ];

    /// <summary>What the tabs of the civilization's leaders say.</summary>
    public static IReadOnlyList<string> LeaderInitials(this Civilization civilization) =>
        civilization.Leaders().LeaderInitials();

    /// <summary>
    /// The initials of the leaders' names, and where two have the same ones, as many letters of the name as tell them
    /// apart.
    /// </summary>
    public static IReadOnlyList<string> LeaderInitials(this IReadOnlyList<CivLeader> leaders)
    {
        var names = leaders
            .Select(leader => leader.Name.Split(' ', '-')
                .Where(word => word is not ("II" or "the") && !Titles.Any(title => word == title)).ToList())
            .ToList();
        var initials = names.ConvertAll(words => string.Concat(words.Select(word => word[0])));
        return
        [
            .. names.Select((words, i) =>
            {
                var alike = Enumerable.Range(0, names.Count).Where(j => j != i && initials[j] == initials[i]).ToList();
                if (alike.Count == 0)
                {
                    return initials[i];
                }

                var name = words[0];
                var length = 1;
                while (length < name.Length
                       && alike.Any(j => names[j][0].StartsWith(name[..length], StringComparison.Ordinal)))
                {
                    length++;
                }

                return name[..length];
            }),
        ];
    }

    private static readonly Dictionary<Civilization, NamedCity[]> AllCities = new()
    {
        [Civilization.Aztecs] =
        [
            "Tenochtitlan", "Texcoco", "Tlacopan", "Tlatelolco", "Azcapotzalco", "Xochimilco", "Chalco", "Culhuacan",
            "Cuauhnahuac", "Coyoacan",
        ],
        [Civilization.Babylonians] =
        [
            Both("Babilon", "Babylon"), "Borsippa", "Sippar", "Nippur", "Ur", "Uruk", "Larsa", "Isin",
            Both("Kisz", "Kish"), "Eridu", "Kutha",
        ],
        [Civilization.Celts] =
        [
            "Bibracte", Both("Gergowia", "Gergovia"), Both("Alezja", "Alesia"), "Avaricum", "Cenabum",
            Both("Lutecja", "Lutetia"), Both("Numancja", "Numantia"), "Camulodunum", "Tara", "Emain Macha", "Manching",
        ],
        [Civilization.China] =
        [
            "Chang’an", "Luoyang", Both("Nankin", "Nanjing"), Both("Pekin", "Beijing"), "Kaifeng", "Hangzhou",
            "Chengdu", "Suzhou", Both("Kanton", "Guangzhou"), "Xianyang", "Anyang",
        ],
        [Civilization.Egypt] =
        [
            Both("Memfis", "Memphis"), Both("Teby", "Thebes"), "Heliopolis", Both("Aleksandria", "Alexandria"),
            "Abydos", "Sais", "Tanis", "Bubastis", "Amarna", Both("Pi-Ramzes", "Pi-Ramesses"),
            Both("Elefantyna", "Elephantine"),
        ],
        [Civilization.Phoenicians] =
        [
            Both("Tyr", "Tyre"), Both("Sydon", "Sidon"), "Byblos", "Arwad", Both("Berytos", "Berytus"),
            Both("Akka", "Acre"), "Sarepta", "Kition", "Gadir", "Lixus",
        ],
        [Civilization.Greece] =
        [
            Both("Ateny", "Athens"), "Sparta", Both("Korynt", "Corinth"), "Argos", Both("Delfy", "Delphi"), "Megara",
            Both("Milet", "Miletus"), Both("Efez", "Ephesus"), Both("Syrakuzy", "Syracuse"), Both("Rodos", "Rhodes"),
            Both("Mykeny", "Mycenae"),
        ],
        [Civilization.Huns] =
        [
            "Etzelburg", "Aquincum", "Sirmium", "Margus", "Viminacium", "Singidunum", "Naissus",
            Both("Warachan", "Varachan"), Both("Balandżar", "Balanjar"), "Longcheng",
        ],
        [Civilization.India] =
        [
            "Pataliputra", Both("Taksila", "Taxila"), Both("Udżdżajn", "Ujjain"), "Mathura",
            Both("Waranasi", "Varanasi"), Both("Radżagryha", "Rajagriha"), Both("Ajodhja", "Ayodhya"), "Indraprastha",
            Both("Kanćipuram", "Kanchipuram"), "Madurai", "Agra",
        ],
        [Civilization.Japan] =
        [
            Both("Kioto", "Kyoto"), "Nara", "Asuka", "Kamakura", "Edo", "Osaka", "Sakai", "Nagasaki", "Hakata",
            "Hiraizumi", "Dazaifu",
        ],
        [Civilization.Carthage] =
        [
            Both("Kartagina", "Carthage"), Both("Utyka", "Utica"), "Hadrumetum", Both("Hippona", "Hippo"),
            "Leptis Magna", "Sabratha", Both("Nowa Kartagina", "New Carthage"), "Lilybaeum",
            Both("Panormos", "Panormus"), Both("Tapsus", "Thapsus"), "Ebusus",
        ],
        [Civilization.Maya] =
        [
            "Tikal", "Calakmul", "Palenque", "Copán", "Chichén Itzá", "Uxmal", "Mayapán", "Caracol", "Naranjo",
            "Yaxchilán", "Quiriguá",
        ],
        [Civilization.Persia] =
        [
            "Persepolis", Both("Pasargady", "Pasargadae"), Both("Suza", "Susa"), Both("Ekbatana", "Ecbatana"),
            Both("Sardes", "Sardis"), Both("Ktezyfon", "Ctesiphon"), Both("Istachr", "Istakhr"),
            Both("Biszapur", "Bishapur"), "Gor", Both("Baktra", "Bactra"), "Isfahan",
        ],
        [Civilization.Rome] =
        [
            Both("Rzym", "Rome"), "Ostia", Both("Kapua", "Capua"), Both("Neapol", "Naples"), Both("Rawenna", "Ravenna"),
            Both("Mediolan", "Milan"), Both("Akwileja", "Aquileia"), Both("Pompeje", "Pompeii"),
            Both("Werona", "Verona"), "Lugdunum", "Tarraco",
        ],
        [Civilization.Vikings] =
        [
            "Roskilde", "Hedeby", "Birka", "Kaupang", "Nidaros", "Ribe", "Jelling", "Uppsala", "Jorvik", "Dublin",
            "Aarhus", "Sigtuna",
        ],
    };

    // fourteen to a civilization, so that names do not run out when cities change hands and keep theirs
    private static readonly Dictionary<Civilization, NamedCity[]> LaterCities = new()
    {
        [Civilization.Aztecs] = ["Tenayuca", "Cuitlahuac", "Iztapalapa", "Mixquic"],
        [Civilization.Babylonians] = ["Dilbat", "Opis", Both("Lagasz", "Lagash")],
        [Civilization.Celts] = ["Uxellodunum", "Vesontio", "Cruachan"],
        [Civilization.China] = ["Handan", "Linzi", "Datong"],
        [Civilization.Egypt] = ["Hermopolis", "Edfu", "Dendera"],
        [Civilization.Phoenicians] = ["Ugarit", Both("Trypolis", "Tripoli"), Both("Motia", "Motya"), "Malaka"],
        [Civilization.Greece] = [Both("Olimpia", "Olympia"), Both("Chalkis", "Chalcis"), "Pergamon"],
        [Civilization.Huns] =
        [
            Both("Serdika", "Serdica"), "Ratiaria", Both("Marcjanopol", "Marcianopolis"),
            Both("Filippopol", "Philippopolis"),
        ],
        [Civilization.India] =
        [
            Both("Kannaudź", "Kannauj"), Both("Waiśali", "Vaishali"), Both("Tańdźawur", "Thanjavur"),
        ],
        [Civilization.Japan] = ["Azuchi", "Odawara", "Yamaguchi"],
        [Civilization.Carthage] = [Both("Kerkuan", "Kerkouane"), "Tharros", "Karalis"],
        [Civilization.Maya] = ["Bonampak", "Cobá", "Tulum"],
        [Civilization.Persia] = [Both("Rej", "Rey"), Both("Merw", "Merv"), Both("Niszapur", "Nishapur")],
        [Civilization.Rome] = [Both("Florencja", "Florence"), "Bononia", "Londinium"],
        [Civilization.Vikings] = ["Lund", "Visby"],
    };

    // the cities that go by another name in English, by their Polish one
    private static readonly Dictionary<string, string> EnglishCities = AllCities.Values.Concat(LaterCities.Values)
        .SelectMany(cities => cities)
        .Where(city => city.Polish != city.English)
        .Distinct()
        .ToDictionary(city => city.Polish, city => city.English);

    // a city by both its names; most go by the same one in the two languages
    private readonly record struct NamedCity(string Polish, string English)
    {
        public static implicit operator NamedCity(string name) => new(name, name);

        public static implicit operator NamedCity(Bilingual names) => new(names.Polish, names.English);
    }

    private static readonly Dictionary<Civilization, CivAdvance[]> AllAdvances = new()
    {
        [Civilization.Aztecs] =
        [
            new(CivPower.Captives, Both("Jeńcy", "Captives"), Advance.Tactics, Both(
                "• Po wygraniu Bitwy Lądowej: Każda pokonana Jednostka Wojskowa (poza Przywódcą) może zostać " +
                "zatrzymana jako Jeniec.\n" +
                "• Możesz trzymać do 4 Jeńców na tej planszy, a każdy liczy się jako Cel warty ½ punktu.",
                "• After winning a land battle: Each defeated army unit (other than a Leader) may be kept as a " +
                "Captive.\n" +
                "• You may hold up to 4 Captives on this board, and each counts as an objective worth ½ point.")),
            new(CivPower.HumanSacrifice, Both("Ofiara z Ludzi", "Human Sacrifice"), Advance.Rituals, Both(
                "• Po dobraniu karty Wydarzenia usuń Jeńca, aby w całości anulować jej efekt i dobrać nową.\n" +
                "• Usuń Jeńca, aby użyć go jako 1 Kulturę/Nastrój.",
                "• After drawing an event card, remove a Captive to cancel its effect entirely and draw a new " +
                "one.\n" +
                "• Remove a Captive to use it as 1 Culture/Mood.")),
            new(CivPower.Tribute, Both("Danina Imperium", "Tribute Empire"), null, Both(
                "Twoje Miasta mogą Zbierać z pól w zasięgu 2 pól, na których są wrogie Miasta. Miasta Barbarzyńców " +
                "mogą zapewnić Surowiec albo Jeńca (usuń 1 Jednostkę Barbarzyńców z Miasta i ją zatrzymaj).",
                "Your cities may collect from spaces within 2 spaces that hold enemy cities. Barbarian cities may " +
                "provide a resource or a Captive (remove 1 Barbarian unit from the city and keep it).")),
            new(CivPower.AztecGold, Both("Złoto Azteków", "Aztec Gold"), Advance.Arts, Both(
                "Założenie Miasta: Zyskujesz 1 Złoto. Ponadto za każde pole Gór sąsiadujące z tym Miastem możesz " +
                "wymienić 1 Surowiec/1 Nastrój/1 Kulturę na 1 Złoto.",
                "Found City: Gain 1 Gold. Also, for each mountain space adjacent to that city you may exchange 1 " +
                "resource/1 Mood/1 Culture for 1 Gold.")),
        ],
        [Civilization.Babylonians] =
        [
            new(CivPower.Canals, Both("Kanały", "Canals"), Advance.Engineering, Both(
                "Zbierz: Jeśli Miasto Zbierze tylko 1 Żywność (i dowolną liczbę innych Surowców), zyskaj dodatkową " +
                "Żywność za darmo.",
                "Collect: If a city collects only 1 Food (and any number of other resources), gain an extra Food " +
                "for free.")),
            new(CivPower.Codex, Both("Kodeks", "Code of Laws"), Advance.Writing, Both(
                "Wpływ Kulturowy: Jeśli zakończony sukcesem, dobierz kartę Akcji (o ile masz ich nie więcej niż 4).",
                "Cultural Influence: If successful, draw an action card (as long as you have no more than 4).")),
            new(CivPower.Astrology, Both("Astrologia", "Star Catalogues"), Advance.Astronomy, Both(
                "Zyskaj 1 Ideę/Kulturę przed dobraniem Wydarzenia.",
                "Gain 1 Idea/Culture before drawing an event.")),
            new(CivPower.Ziggurats, Both("Zigguraty", "Ziggurats"), Advance.Dogma, Both(
                "• Anuluje limit Idei narzucony przez Dogmaty.\n" +
                "• Idee mogą być wydane jako dowolny Surowiec podczas Wznoszenia Świątyni.",
                "• Cancels the limit on Ideas imposed by Dogma.\n" +
                "• Ideas may be spent as any resource when building a temple.")),
        ],
        [Civilization.Celts] =
        [
            new(CivPower.TribalWars, Both("Wojny Plemienne", "Tribal Warfare"), Advance.Tactics, Both(
                "Rzut na walkę przeciwko Armiom graczy: Dodaj +1 CV za każde Miasto Barbarzyńców w zasięgu 2 pól " +
                "od Bitwy (maks. +4 CV).",
                "Combat roll against armies of players: Add +1 CV for each Barbarian city within 2 spaces of the " +
                "battle (max. +4 CV).")),
            new(CivPower.TribalAllies, Both("Plemienni Sojusznicy", "Tribal Allies"), Advance.Draft, Both(
                "• 1×: Jako Akcja: Umieść Barbarzyńców tak jak wskutek ikony na karcie Wydarzenia.\n" +
                "• Po wywołaniu Wydarzenia „Ruch Barbarzyńców”: Zapłać 1 Żywność, aby uniemożliwić ruch wybranym " +
                "przez ciebie Armiom Barbarzyńców.",
                "• 1×: As an Action: Place Barbarians as the icon on an event card would.\n" +
                "• After a “Barbarians Move” event is triggered: Pay 1 Food to keep Barbarian armies of your " +
                "choice from moving.")),
            new(CivPower.Druids, Both("Wpływ Druidów", "Druidic Influence"), Advance.Priesthood, Both(
                "Możesz wykonać próbę Wpływu Kulturowego na Miasta Barbarzyńców. W przypadku sukcesu umieść Kulturę " +
                "ze wspólnej puli pod Miastem Barbarzyńców (warte 1 punkt, maks. 1 na Miasto). Usuń, jeśli zostanie " +
                "przejęte.",
                "You may attempt Cultural Influence on Barbarian cities. On success, place a Culture token from " +
                "the common supply under the Barbarian city (worth 1 point, max. 1 per city). Remove it if the " +
                "city is captured.")),
            new(CivPower.TribalTrade, Both("Handel Plemienny", "Tribal Trade"), Advance.TradeRoutes, Both(
                "Możesz ustanowić Szlaki Handlowe z nie-Rozgniewanymi Miastami Barbarzyńców (wyłącznie dla " +
                "Żywności, nigdy Złota).",
                "You may set up Trade Routes with Barbarian cities that are not angry (for Food only, never Gold).")),
        ],
        [Civilization.China] =
        [
            new(CivPower.RicePaddies, Both("Pola Ryżowe", "Rice Paddies"), Advance.Irrigation, Both(
                "Zbierz: Zyskujesz +1 Żywność z pól Równin, na których są twoi Osadnicy, ale nie ma Miast " +
                "(maks. 2 dodatkowe Żywności na Zbieranie).",
                "Collect: Gain +1 Food from plain spaces that have your settlers but no city (max. 2 extra Food " +
                "per collect).")),
            new(CivPower.Sprawl, Both("Ekspansywność", "Expansionism"), Advance.Husbandry, Both(
                "Natychmiast po Zwerbowaniu co najmniej 1 Osadnika: Możesz Poruszyć twoich Osadników w Miastach " +
                "(i tylko ich), w ramach Dodatkowej Akcji.",
                "Immediately after recruiting at least 1 settler: You may move your settlers in cities (and only " +
                "them) as a Free Action.")),
            new(CivPower.Fireworks, Both("Sztuczne Ognie", "Fireworks"), Advance.Metallurgy, Both(
                "Usuwając Poległych podczas 1. Rundy Walki: Możesz zapłacić 1 Rudę i 1 Drewno, aby anulować " +
                "1 „trafienie”.",
                "When removing casualties in the 1st combat round: You may pay 1 Ore and 1 Wood to cancel 1 “hit”.")),
            new(CivPower.Boxers, Both("Bokserzy", "Fighting Bands"), null, Both(
                "1×: Jako Akcja: Zamień dowolnego ze swoich Osadników na Piechotę i dowolną ze swoich " +
                "Jednostek Piechoty na Osadnika.",
                "1×: As an Action: Turn any of your settlers into infantry and any of your infantry units into a " +
                "settler.")),
        ],
        [Civilization.Egypt] =
        [
            new(CivPower.FloodPlains, Both("Pola Zalewowe", "Flood Plains"), Advance.Irrigation, Both(
                "• Twoje Miasta mogą Zbierać Żywność/Drewno z Pustkowi.\n" +
                "• Możesz Zakładać Miasta na polach Pustkowi.",
                "• Your cities may collect Food/Wood from wasteland.\n" +
                "• You may found cities on wasteland spaces.")),
            new(CivPower.Architecture, Both("Architektura", "Architecture"), Advance.Engineering, Both(
                "Nastrój może być wydany jako dowolny Surowiec lub Kultura podczas Wznoszenia Budynków lub Cudów.",
                "Mood may be spent as any resource or as Culture when building buildings or wonders.")),
            new(CivPower.Embalming, Both("Balsamowanie", "Embalming"), Advance.Rituals, Both(
                "• Po stoczeniu dowolnej Bitwy: Zyskujesz 1 Kulturę, jeśli masz 4 lub mniej Kultury.\n" +
                "• Zyskujesz 1 Kulturę, jeśli twój Przywódca zginie lub zostanie odrzucony.",
                "• After fighting any battle: Gain 1 Culture if you have 4 or less Culture.\n" +
                "• Gain 1 Culture if your leader dies or is discarded.")),
            new(CivPower.ManGod, Both("Równy Bogom", "Man God"), Advance.Priesthood, Both(
                "Każde Rozwinięcie Teokracji zapewnia ci zdolność Rozwinięcia Autokracji na lewo od niego " +
                "(bez umieszczania kosteczki).",
                "Each Theocracy advance gives you the ability of the Autocracy advance to its left (without " +
                "placing a cube).")),
        ],
        [Civilization.Phoenicians] =
        [
            new(CivPower.Alphabet, Both("Alfabet", "Alphabet"), Advance.Writing, Both(
                "Do 2 Szlaków Handlowych zamiast Surowców może dostarczyć 1 Kulturę / 2 Idee każdy.",
                "Up to 2 Trade Routes may each bring 1 Culture / 2 Ideas instead of resources.")),
            new(CivPower.CityIndependence, Both("Niepodległe Miasta", "City Independence"), Advance.Fishing, Both(
                "• Wszystkie Porty w twoim kolorze mają moc Obelisku i są warte 1½ punktu.\n" +
                "• Twoje Rozwinięcia Formy Rządów są warte 0 punktów.",
                "• All ports in your color have the power of an obelisk and are worth 1½ points.\n" +
                "• Your government advances are worth 0 points.")),
            new(CivPower.Biremes, Both("Biremy", "Biremes"), Advance.Warships, Both(
                "Bitwy Morskie: Dodaj +2 CV w każdej Rundzie Walki (tylko w 1., jeśli wróg ma Okręty Wojenne).",
                "Sea battles: Add +2 CV in each combat round (only in the 1st if the enemy has Warships).")),
            new(CivPower.Cedars, Both("Cedry i Barwniki", "Cedars & Dyes"), Advance.TradeRoutes, Both(
                "Szlaki Handlowe: Twoje Statki i Miasta z Portami mogą łączyć się z Miastami sąsiadującymi z polem " +
                "Morza, w zasięgu do 3 pól.",
                "Trade Routes: Your ships and cities with ports may connect to cities next to a sea space, up to 3 " +
                "spaces away.")),
        ],
        [Civilization.Greece] =
        [
            new(CivPower.Training, Both("Wyszkolenie", "Formal Training"), Advance.PublicEducation, Both(
                "Zyskujesz 1 Ideę, kiedy Werbujesz Jednostki w Mieście z Akademią.",
                "Gain 1 Idea when you recruit units in a city with an academy.")),
            new(CivPower.Spartans, Both("Spartanie", "Spartans"), Advance.Draft, Both(
                "• Kultura może być wydana jako Nastrój podczas Poboru.\n" +
                "• Atakujące Armie nie mogą zagrywać przeciwko tobie kart Akcji w Rundach Walki, w których masz " +
                "mniej Jednostek Wojskowych.",
                "• Culture may be spent as Mood when using Draft.\n" +
                "• Attacking armies may not play action cards against you in combat rounds in which you have fewer " +
                "army units.")),
            new(CivPower.Hellenization, Both("Hellenizacja", "Hellenization"), Advance.Arts, Both(
                "• Możesz wykonać próbę wywarcia Wpływu Kulturowego z wrogiego Miasta będącego pod twoim Wpływem " +
                "Kulturowym.\n" +
                "• Możesz zapłacić 2 Nastrój zamiast 1 Kultury, używając Sztuki.",
                "• You may attempt Cultural Influence from an enemy city that is under your Cultural Influence.\n" +
                "• You may pay 2 Mood instead of 1 Culture when using Arts.")),
            new(CivPower.Polis, Both("Polis", "City-States"), null, Both(
                "1×: Po aktywowaniu Miasta po raz drugi możesz uniknąć spadku jego Nastroju, sprawiając " +
                "w zamian, że inne Miasto o co najmniej takim samym rozmiarze i Nastroju będzie uważane za " +
                "aktywowane.",
                "1×: After activating a city for the second time, you may keep its mood from dropping by having " +
                "another city of at least the same size and mood count as activated instead.")),
        ],
        [Civilization.Huns] =
        [
            new(CivPower.Nomads, Both("Nomadzi", "Nomads"), Advance.Storage, Both(
                "Nie-Rozgniewane Miasta o rozmiarze 1 mogą być aktywowane, aby Poruszyć je same lub z Jednostkami " +
                "na pole Lądu bez Miast i wrogów. Zyskujesz 1 Surowiec odpowiadający nowemu polu.",
                "Cities of size 1 that are not angry may be activated to move them, alone or with units, to a land " +
                "space without cities or enemies. Gain 1 resource matching the new space.")),
            new(CivPower.MountedArchers, Both("Łucznicy Konni", "Horse Archers"), Advance.Husbandry, Both(
                "• Twoje Miasta o rozmiarze 1 mogą Werbować Kawalerię.\n" +
                "• Natychmiast po Zwerbowaniu co najmniej 1 Kawalerii: Możesz Poruszyć każdą z nowych Kawalerii " +
                "(i nic więcej) w ramach Dodatkowej Akcji.",
                "• Your cities of size 1 may recruit cavalry.\n" +
                "• Immediately after recruiting at least 1 cavalry: You may move each of the new cavalry (and " +
                "nothing else) as a Free Action.")),
            new(CivPower.Raiders, Both("Łupieżcy", "Raiders"), Advance.Tactics, Both(
                "Wrodzy Osadnicy w zasięgu 2 pól od Armii Hunów nie mogą Zakładać Miast lub być używani do Szlaków " +
                "Handlowych, chyba że są z Armią lub w Mieście.",
                "Enemy settlers within 2 spaces of a Hun army may not found cities or be used for Trade Routes " +
                "unless they are with an army or in a city.")),
            new(CivPower.HunTribes, Both("Plemiona Hunów", "Hunnic Tribes"), null, Both(
                "Zapłać 1 Złoto/Kulturę, aby kontrolować kierunek wszystkich Armii Barbarzyńców, które poruszają " +
                "się wskutek dobranych przez ciebie kart Wydarzeń.",
                "Pay 1 Gold/Culture to control the direction of all Barbarian armies that move because of event " +
                "cards you draw.")),
        ],
        [Civilization.India] =
        [
            new(CivPower.IndianElephants, Both("Słonie Indyjskie", "Indian Elephants"), Advance.Husbandry, Both(
                "• Możesz Werbować Słonie w Miastach na polach Lasu.\n" +
                "• Słonie w nie-Rozgniewanych Miastach mogą być używane do ustanawiania Szlaków Handlowych.",
                "• You may recruit elephants in cities on forest spaces.\n" +
                "• Elephants in cities that are not angry may be used to set up Trade Routes.")),
            new(CivPower.Proselytism, Both("Prozelityzm", "Proselytism"), Advance.StateReligion, Both(
                "Wpływ Kulturowy: Osadnicy mogą być wykorzystywani, aby wziąć za cel Miasto (zasięg 2) i każdy " +
                "dodaje +1 do zasięgu Miasta, w którym jest, lub Osadnikowi, z którym znajduje się na tym samym polu.",
                "Cultural Influence: Settlers may be used to target a city (range 2), and each adds +1 to the " +
                "range of the city it is in, or of a settler on the same space.")),
            new(CivPower.Prosperity, Both("Dobrobyt", "Prosperity"), Advance.TradeRoutes, Both(
                "Szlaki Handlowe mogą dostarczać Nastrój (lub Kulturę ze wskazanego Miasta pod twoim Wpływem " +
                "Kulturowym) zamiast Surowców.",
                "Trade Routes may bring Mood (or Culture from the chosen city under your Cultural Influence) " +
                "instead of resources.")),
            new(CivPower.Poetry, Both("Pokój i Poezja", "Peace & Poetry"), Advance.Theatre, Both(
                "1×: Rozwój: Możesz zapłacić za Rozwinięcie 1 Nastrój zamiast 2 Żywności.",
                "1×: Advance: You may pay 1 Mood instead of 2 Food for an advance.")),
        ],
        [Civilization.Japan] =
        [
            new(CivPower.Pottery, Both("Garncarstwo", "Pottery"), Advance.Storage, Both(
                "1×: Jeśli Miasto Zbierze co najmniej 3 Żywności, zyskujesz 1 Kulturę.",
                "1×: If a city collects at least 3 Food, gain 1 Culture.")),
            new(CivPower.Horsemanship, Both("Jeździectwo", "Horsemanship"), Advance.Husbandry, Both(
                "• Możesz Werbować Kawalerię w Miastach z Fortecami.\n" +
                "• 1. Runda Walki podczas obrony Fortecy: Zdolność Konfliktu jednej z Jednostek Kawalerii to +3 CV.",
                "• You may recruit cavalry in cities with fortresses.\n" +
                "• 1st combat round when defending a fortress: The combat ability of one of the cavalry units is " +
                "+3 CV.")),
            new(CivPower.Subterfuge, Both("Fortel", "Subterfuge"), Advance.Tactics, Both(
                "Odrzuć kartę Akcji, aby całkowicie anulować dowolną, niedotyczącą walki kartę Akcji, zagraną " +
                "przez wroga w zasięgu 2 pól od twojego Miasta lub Jednostki Wojskowej.",
                "Discard an action card to cancel entirely any action card not about combat that an enemy plays " +
                "within 2 spaces of your city or army unit.")),
            new(CivPower.Shogunate, Both("Szogunat", "Shogunate"), null, Both(
                "• 1×: Karty „Jako Akcja” mogą być zagrane jako Dodatkowa Akcja.\n" +
                "• 1×: Możesz użyć Poboru, aby dobrać kartę Akcji zamiast kupić Jednostkę Piechoty.",
                "• 1×: “As an Action” cards may be played as a Free Action.\n" +
                "• 1×: You may use Draft to draw an action card instead of buying an infantry unit.")),
        ],
        [Civilization.Carthage] =
        [
            new(CivPower.Warbeasts, Both("Bojowe Bestie", "Warbeasts"), Advance.Husbandry, Both(
                "Możesz Werbować Słonie w swoim dowolnym Mieście, jeśli zapłacisz co najmniej 1 Złoto / Kulturę " +
                "zamiast standardowego Surowca (za każdego Słonia).",
                "You may recruit elephants in any of your cities if you pay at least 1 Gold / Culture instead of " +
                "the standard resource (for each elephant).")),
            new(CivPower.Hegemony, Both("Hegemonia", "Hegemony"), Advance.Cartography, Both(
                "Jako Akcja: Usuń Statek, aby Założyć Miasto na sąsiadującym polu Lądu, na którym nie ma wrogów. " +
                "Jednostki z tego Statku mogą zostać umieszczone w tym Mieście, ale nie mogą już poruszyć się w tej " +
                "turze.",
                "As an Action: Remove a ship to found a city on an adjacent land space without enemies. Units from " +
                "that ship may be placed in the city, but may not move any more this turn.")),
            new(CivPower.PirateAllies, Both("Sojusz z Piratami", "Pirate Allies"), Advance.Navigation, Both(
                "Twoje Jednostki mogą Poruszyć się przez pole ze Statkami Piratów lub dzielić je z nimi. Kiedy " +
                "dzielą pole, Statki Piratów są uważane za twoje Statki.",
                "Your units may move through a space with Pirate ships or share it with them. While they share a " +
                "space, the Pirate ships count as your ships.")),
            new(CivPower.Mercenaries, Both("Najemnicy", "Mercenaries"), Advance.Draft, Both(
                "• Złoto może być wydane jako Nastrój podczas Poboru.\n" +
                "• Miasta z Portami mogą przeprowadzać Pobór Statków.",
                "• Gold may be spent as Mood when using Draft.\n" +
                "• Cities with ports may draft ships.")),
        ],
        [Civilization.Maya] =
        [
            new(CivPower.Terracing, Both("Tarasy", "Terracing"), Advance.Irrigation, Both(
                "• Twoje Miasta mogą Zbierać Rudę/Drewno/Żywność z Gór.\n" +
                "• Osadnicy i Przywódcy mogą ignorować kary terenu Gór.",
                "• Your cities may collect Ore/Wood/Food from mountains.\n" +
                "• Settlers and leaders may ignore the terrain penalties of mountains.")),
            new(CivPower.Stelae, Both("Stele", "Stelae"), Advance.Arts, Both(
                "Zyskujesz 1 Kulturę/Ideę, kiedy Wznosisz Obelisk, Zakładasz lub przejmujesz Miasto.",
                "Gain 1 Culture/Idea when you build an obelisk, or found or capture a city.")),
            new(CivPower.Ballcourts, Both("Boiska", "Ballcourts"), Advance.Sports, Both(
                "• Zbierz lub Zwerbuj: Zapłać 1 Nastrój, aby traktować nie-Rozgniewane Miasto jako o 1 rozmiar " +
                "większe.\n" +
                "• 1×: Rozwinięcia Duchowości kosztują o 1 Żywność mniej.",
                "• Collect or Recruit: Pay 1 Mood to treat a city that is not angry as 1 size larger.\n" +
                "• 1×: Spirituality advances cost 1 Food less.")),
            new(CivPower.Calendar, Both("Kalendarz", "Calendar"), Advance.Astronomy, Both(
                "Dodatkowa Akcja: Możesz podejrzeć wierzchnią kartę Wydarzenia, a następnie możesz zapłacić " +
                "1 Kulturę, aby umieścić ją na spodzie talii.",
                "Free Action: You may look at the top event card, and then you may pay 1 Culture to put it at the " +
                "bottom of the deck.")),
        ],
        [Civilization.Persia] =
        [
            new(CivPower.Elephants, Both("Słonie", "Elephants"), Advance.Husbandry, Both(
                "• Możesz Werbować Słonie w Miastach sąsiadujących z polami Pustkowi.\n" +
                "• 1. Runda Walki: Jeśli w twojej Armii jest Słoń, twój wróg może dodać maks. +2 CV.",
                "• You may recruit elephants in cities next to wasteland spaces.\n" +
                "• 1st combat round: If your army has an elephant, your enemy may add at most +2 CV.")),
            new(CivPower.Immortals, Both("Nieśmiertelni", "Immortals"), Advance.Draft, Both(
                "Przed każdym rzutem na walkę: Dodaj +1 CV za każdy wydany przez ciebie żeton Kultury (maks. 4 " +
                "na Rundę Walki).",
                "Before each combat roll: Add +1 CV for each Culture token you spend (max. 4 per combat round).")),
            new(CivPower.Zoroastrianism, Both("Zoroastrianizm", "Zoroastrianism"), Advance.Priesthood, Both(
                "Wpływ Kulturowy: Możesz wziąć za cel wrogą Jednostkę Wojskową niebędącą Przywódcą (w tym " +
                "Barbarzyńców) na polu Lądu bez Miasta. W przypadku sukcesu zmień Jednostkę na swój kolor i stocz " +
                "Bitwę z obecnymi tam wrogami.",
                "Cultural Influence: You may target an enemy army unit that is not a leader (Barbarians included) " +
                "on a land space without a city. On success, change the unit to your color and fight a battle with " +
                "the enemies there.")),
            new(CivPower.Banking, Both("Bankowość", "Banking"), Advance.Currency, Both(
                "Początek tury (przed Szlakami Handlowymi): Jeśli masz co najmniej 1 Złoto, zyskujesz " +
                "1 Złoto/Kulturę.",
                "Start of turn (before Trade Routes): If you have at least 1 Gold, gain 1 Gold/Culture.")),
        ],
        [Civilization.Rome] =
        [
            new(CivPower.Aqueducts, Both("Akwedukty", "Aqueducts"), Advance.Engineering, Both(
                "• Zignoruj Wydarzenia „Głód”.\n" +
                "• Możesz kupić Higienę bez ponoszenia kosztu albo w ramach Dodatkowej Akcji.",
                "• Ignore “Famine” events.\n" +
                "• You may buy Sanitation without paying its cost, or as a Free Action.")),
            new(CivPower.ImperialRoads, Both("Imperialne Drogi", "Imperial Roads"), Advance.Roads, Both(
                "Jednostki/grupy mogą Poruszyć się o 4 pola używając Dróg, jeśli zaczynają i kończą ruch w " +
                "Rzymskich Miastach.",
                "Units/groups may move 4 spaces using Roads if they start and end their movement in Roman cities.")),
            new(CivPower.SlaveEconomy, Both("Niewolnictwo", "Slave Economy"), Advance.Bartering, Both(
                "• Nastrój może być wydany jako dowolny Surowiec podczas Wznoszenia Budynków.\n" +
                "• Zyskujesz 1 Złoto i 1 Nastrój po każdej Bitwie, którą wygrasz.",
                "• Mood may be spent as any resource when building buildings.\n" +
                "• Gain 1 Gold and 1 Mood after every battle you win.")),
            new(CivPower.Provinces, Both("Prowincje", "Provinces"), null, Both(
                "• Możesz Werbować Kawalerię w Miastach oddalonych o 3+ pól od startowego pola twojego pierwszego " +
                "Miasta.\n" +
                "• Po przejęciu Miasta, w ostatnim kroku staje się ono Neutralne (lub Zadowolone, jeśli zapłacisz " +
                "1 Kulturę).",
                "• You may recruit cavalry in cities 3+ spaces from the starting space of your first city.\n" +
                "• After capturing a city, as the last step it becomes neutral (or happy if you pay 1 Culture).")),
        ],
        [Civilization.Vikings] =
        [
            new(CivPower.Shipcraft, Both("Szkutnictwo", "Shipcraft"), Advance.Fishing, Both(
                "• Piechota/Osadnicy mogą Poruszyć się na sąsiadujące pole Morza bez wroga, aby zmienić się " +
                "w Statki (lub odwrotnie); potrzeba nowego Ruchu, aby poruszyć zmienioną Jednostkę.\n" +
                "• Nawigacja nie wymaga kosztu Żywności.",
                "• Infantry/settlers may move to an adjacent sea space without an enemy to turn into ships (or the " +
                "other way round); a new move is needed to move the changed unit.\n" +
                "• Navigation has no Food cost.")),
            new(CivPower.Longships, Both("Langskip", "Longships"), Advance.Warships, Both(
                "• Statki mogą Poruszać się, nawet jeśli stoczyły w tej turze Bitwę.\n" +
                "• Statki mogą transportować 3 Jednostki Lądowe.",
                "• Ships may move even if they fought a battle this turn.\n" +
                "• Ships may carry 3 land units.")),
            new(CivPower.Runestones, Both("Kamienie Runiczne", "Rune Stones"), Advance.Rituals, Both(
                "Po każdej Bitwie, w której stracisz 2+ Jednostek Wojskowych: Możesz umieścić przed sobą Obelisk, " +
                "który liczy się jako Cel warty 1 punkt.",
                "After every battle in which you lose 2+ army units: You may place an obelisk in front of you that " +
                "counts as an objective worth 1 point.")),
            new(CivPower.Marauders, Both("Maruderzy", "Marauders"), Advance.TradeRoutes, Both(
                "Szlaki Handlowe: Kiedy twoje Statki są połączone z sąsiadującymi Miastami, właściciel Miasta, " +
                "o ile to możliwe, traci 1 Surowiec (wybrany przez niego i tylko jeden na gracza).",
                "Trade Routes: When your ships are connected to adjacent cities, the owner of the city loses 1 " +
                "resource if possible (of their choice, and only one per player).")),
        ],
    };

    // the places are what saved games keep, so a leader does not move to another
    private static readonly Dictionary<Civilization, CivLeader[]> AllLeaders = new()
    {
        [Civilization.Aztecs] =
        [
            new(Leader.Acamapichtli, Both("Acamapichtli", "Acamapichtli"), Both(
                "Rozrost\n" +
                "Wznosząc w jego Mieście Budynek lub Cud, możesz wydać Jeńców zamiast dowolnych Surowców (po " +
                "2 Surowce za każdego Jeńca).\n\n" +
                "Daniny\n" +
                "1×: Dodatkowa Akcja: Zapłać 2 Nastroju, aby Zebrać z jego Miasta, o ile ma ono rozmiar 3 " +
                "lub mniejszy.",
                "Growth\n" +
                "When building a building or wonder in his city, you may spend Captives instead of any resources " +
                "(2 resources for each Captive).\n\n" +
                "Tributes\n" +
                "1×: Free Action: Pay 2 Mood to collect from his city, if it is of size 3 or smaller.")),
            new(Leader.Ahuitzotl, Both("Ahuitzotl", "Ahuitzotl"), Both(
                "Zdobywca\n" +
                "Usuwając Poległych: Może anulować jedno „trafienie”, jeśli w zasięgu 2 pól od niego nie ma " +
                "Azteckiego Miasta.\n\n" +
                "Masowe Ofiary\n" +
                "1×: Dodatkowa Akcja: Poświęć 2 Jeńców, aby Wznieść Budynek lub Cud w jego Mieście płacąc " +
                "standardowy koszt.",
                "Conqueror\n" +
                "When removing casualties: May cancel one “hit” if there is no Aztec city within 2 spaces of " +
                "him.\n\n" +
                "Mass Sacrifice\n" +
                "1×: Free Action: Sacrifice 2 Captives to build a building or wonder in his city, paying the " +
                "standard cost.")),
            new(Leader.Marqzen, Both("Marqzen", "Marqzen"), Both(
                "Pan Burzy\n" +
                "Po Wydarzeniu (nie ikonie) obniżającym Nastrój lub eliminującym w jego Mieście dowolne Jednostki " +
                "niebędące Przywódcą, może on cofnąć obniżenie Nastroju i odzyskać niektóre lub wszystkie " +
                "Jednostki, jakie stracił w swoim Mieście.\n\n" +
                "Siewca Strachu\n" +
                "1×: Jako Akcja: Wroga Jednostka Lądowa sąsiadująca z nim może być odsunięta o 1 pole Lądu " +
                "od niego (nie może to skutkować Bitwą).",
                "Lord of the Storm\n" +
                "After an event (not an icon) that lowers mood or removes any non-leader units in his city, he may " +
                "undo the drop in mood and take back some or all of the units he lost in his city.\n\n" +
                "Sower of Fear\n" +
                "1×: As an Action: An enemy land unit next to him may be pushed 1 land space away from him (this " +
                "may not lead to a battle).")),
        ],
        [Civilization.Babylonians] =
        [
            new(Leader.Hammurabi, Both("Hammurabi", "Hammurabi"), Both(
                "Prawodawca\n" +
                "Zwiększ Szczęśliwość: Może podnieść poziom Nastroju w swoim Mieście bezpośrednio do Zadowolonego, " +
                "płacąc 1 Kulturę zamiast standardowego kosztu Nastroju.\n\n" +
                "Strażnik\n" +
                "Wznosząc Fortecę w jego Mieście nie ponosi się kosztu Żywności/Drewna.",
                "Lawgiver\n" +
                "Increase Happiness: May raise the mood of his city straight to happy, paying 1 Culture instead of " +
                "the standard Mood cost.\n\n" +
                "Guardian\n" +
                "Building a fortress in his city has no Food/Wood cost.")),
            new(Leader.Nebuchadnezzar, Both("Nabuchodonozor II", "Nebuchadnezzar II"), Both(
                "Wiszące Ogrody\n" +
                "Dobierając Cud musi, o ile to możliwe, wybrać Wielkie Ogrody. Przeszukaj talię lub stos kart " +
                "odrzuconych (przetasuj) lub weź ją od gracza, który ma je na ręku (dobiera on zastępczą). Dowolny " +
                "Cud może być Wzniesiony w jego Mieście w ramach Dodatkowej Akcji, a Wiszące Ogrody za 2 Kultury " +
                "mniej.\n\n" +
                "Ikonoklasta\n" +
                "Zyskuje +2 CV, gdy atakuje Miasta ze Świątyniami.",
                "Hanging Gardens\n" +
                "When drawing a wonder, he must pick the Great Gardens if possible. Search the deck or the discard " +
                "pile (shuffle) or take the card from the player who holds it (that player draws a replacement). " +
                "Any wonder may be built in his city as a Free Action, and the Hanging Gardens for 2 Culture " +
                "less.\n\n" +
                "Iconoclast\n" +
                "Gains +2 CV when attacking cities with temples.")),
            new(Leader.Nabopolassar, Both("Nabopolassar", "Nabopolassar"), Both(
                "Wyzwoliciel\n" +
                "Zyskuje +2 CV przeciwko graczowi z taką samą lub większą liczbą Miast.\n\n" +
                "Rewolta\n" +
                "Po tym, gdy którekolwiek z twoich Miast zostanie przejęte: Umieść darmową Jednostkę Piechoty przy " +
                "Nabopolassarze (lub w jednym z twoich Miast jeśli jego Armia osiągnęła limit Koncentracji Wojsk).",
                "Liberator\n" +
                "Gains +2 CV against a player with as many cities or more.\n\n" +
                "Revolt\n" +
                "After any of your cities is captured: Place a free infantry unit with Nabopolassar (or in one of " +
                "your cities if his army has reached the army limit).")),
        ],
        [Civilization.Celts] =
        [
            new(Leader.Boudica, Both("Królowa Boudika", "Queen Boudica"), Both(
                "Nieustraszona\n" +
                "Zyskuje +2 CV przeciwko graczowi, który ma więcej Rozwinięć Wojskowości.\n\n" +
                "Liczni\n" +
                "Kiedy jest z Osadnikiem, który Zakłada Miasto, możesz zapłacić 1 Żywność, aby zatrzymać tego " +
                "Osadnika.",
                "Fearless\n" +
                "Gains +2 CV against a player who has more Warfare advances.\n\n" +
                "Numerous\n" +
                "When she is with a settler that founds a city, you may pay 1 Food to keep that settler.")),
            new(Leader.Viriatus, Both("Wiriatus", "Viriatus"), Both(
                "Terror\n" +
                "Przed 2. lub późniejszą Rundą Walki: Może wypchnąć wrogą Jednostkę Wojskową biorącą udział " +
                "w Bitwie na sąsiadujące pole Lądu bez Miast i Jednostek. Zapłać 2 Nastroju.\n\n" +
                "Lojalność\n" +
                "Może zagrywać karty Akcji w imieniu dowolnych Barbarzyńców atakujących lub broniących się " +
                "w zasięgu 2 pól od niego.",
                "Terror\n" +
                "Before the 2nd or a later combat round: May push an enemy army unit taking part in the battle to " +
                "an adjacent land space without cities or units. Pay 2 Mood.\n\n" +
                "Loyalty\n" +
                "May play action cards on behalf of any Barbarians attacking or defending within 2 spaces of him.")),
            new(Leader.Vercingetorix, Both("Wercyngetoryks", "Vercingetorix"), Both(
                "Wojowniczy Lud\n" +
                "Zyskuje +1 CV za każdego twojego Osadnika w zasięgu 2 pól od niego.\n\n" +
                "Szybki Werbunek\n" +
                "Werbując Jednostki w jego Mieście, możesz rozmieścić każdą z nich bezpośrednio na dowolnym " +
                "odkrytym i sąsiadującym polu Lądu, bez wrogich Jednostek i wrogiego Miasta.",
                "Warlike People\n" +
                "Gains +1 CV for each of your settlers within 2 spaces of him.\n\n" +
                "Swift Recruitment\n" +
                "When recruiting units in his city, you may deploy each of them straight to any revealed adjacent " +
                "land space without enemy units or an enemy city.")),
        ],
        [Civilization.China] =
        [
            new(Leader.Qin, Both("Qin Shi Huang", "Qin Shi Huang"), Both(
                "Wielki Mur\n" +
                "Dobierając Cud musi, o ile to możliwe, wybrać Wielki Mur. Przeszukaj talię lub stos kart " +
                "odrzuconych (przetasuj) lub weź go od gracza, który go ma (dobiera on zastępczy). Dowolny Cud może " +
                "być Wzniesiony w jego Mieście w ramach Dodatkowej Akcji, a Wielki Mur za 2 Kultury mniej.\n\n" +
                "Taktyk\n" +
                "Usuwając Poległych: Może zapłacić 2 Kultury, aby anulować jedno „trafienie” (raz na Bitwę).",
                "Great Wall\n" +
                "When drawing a wonder, he must pick the Great Wall if possible. Search the deck or the discard " +
                "pile (shuffle) or take the card from the player who has it (that player draws a replacement). Any " +
                "wonder may be built in his city as a Free Action, and the Great Wall for 2 Culture less.\n\n" +
                "Tactician\n" +
                "When removing casualties: May pay 2 Culture to cancel one “hit” (once per battle).")),
            new(Leader.WuZetian, Both("Cesarzowa Wu Zetian", "Empress Wu Zetian"), Both(
                "Opiekunka Roli\n" +
                "Jako Akcja: Jeśli jest w Zadowolonym Mieście: Możesz kupić Rozwinięcie Rolnictwa za " +
                "1 Kulturę/Nastrój.\n\n" +
                "Zdobywczyni\n" +
                "Zyskuje +2 CV tuż przed rzutem na walkę, jeśli jej Armia ma tyle samo lub więcej Jednostek niż " +
                "wróg.",
                "Patron of the Fields\n" +
                "As an Action: If she is in a happy city: You may buy an Agriculture advance for 1 " +
                "Culture/Mood.\n\n" +
                "Conqueror\n" +
                "Gains +2 CV just before a combat roll if her army has as many units as the enemy or more.")),
            new(Leader.SunTzu, Both("Sun Tzu", "Sun Tzu"), Both(
                "Sztuka Wojny\n" +
                "Jako Akcja: Jeśli jest w Zadowolonym Mieście: Możesz kupić Rozwinięcie Wojskowości za " +
                "1 Kulturę/Nastrój.\n\n" +
                "Wojna Błyskawiczna\n" +
                "Jeśli w ciągu jednej Rundy Walki wygra i przeżyje Bitwę przeciwko Armii (w tym Barbarzyńców): " +
                "Zyskujesz 1 Kulturę i 1 Nastrój.",
                "Art of War\n" +
                "As an Action: If he is in a happy city: You may buy a Warfare advance for 1 Culture/Mood.\n\n" +
                "Lightning War\n" +
                "If within a single combat round he wins and survives a battle against an army (Barbarians " +
                "included): Gain 1 Culture and 1 Mood.")),
        ],
        [Civilization.Egypt] =
        [
            new(Leader.Imhotep, Both("Imhotep", "Imhotep"), Both(
                "Innowator\n" +
                "Po tym jak jego Miasto zostanie aktywowane do innych celów niż Zbiory: Zyskujesz 1 Ideę.\n\n" +
                "Lekarz\n" +
                "Wzniesienie w jego Mieście Akademii lub Obserwatorium nie wymaga kosztu Żywności/Drewna.",
                "Innovator\n" +
                "After his city is activated for anything other than collecting: Gain 1 Idea.\n\n" +
                "Physician\n" +
                "Building an academy or observatory in his city has no Food/Wood cost.")),
            new(Leader.Cleopatra, Both("Kleopatra", "Cleopatra"), Both(
                "Legendarna\n" +
                "Jej Miasto ma +1 do zasięgu Wpływu Kulturowego.\n\n" +
                "Ukochana\n" +
                "1×: Dodatkowa Akcja: Zapłać 1 Kulturę i umieść ten żeton na stałe w jej Mieście. By " +
                "zaatakować Miasto, w którym są jej żetony Kultury, atakujący gracz musi najpierw zapłacić do " +
                "wspólnej puli taką samą liczbę Kultury, aby usunąć te żetony. Usuń je jeśli ona zginie lub " +
                "zostanie zastąpiona.",
                "Legendary\n" +
                "Her city has +1 to the range of Cultural Influence.\n\n" +
                "Beloved\n" +
                "1×: Free Action: Pay 1 Culture and place that token in her city for good. To attack a city that " +
                "holds her Culture tokens, the attacking player must first pay the same amount of Culture to the " +
                "common supply to remove those tokens. Remove them if she dies or is replaced.")),
            new(Leader.Ramses, Both("Ramzes II", "Ramses II"), Both(
                "Monumentalny\n" +
                "Po Wzniesieniu Obelisku w jego Mieście: Zyskujesz 1 Kulturę / 2 Idee.\n\n" +
                "Siła Wybrzeża\n" +
                "Zyskuje +2 CV przeciwko Miastom sąsiadującym z polem Morza oraz, kiedy jest na pokładzie, zapewnia " +
                "Statkowi +2 CV przeciwko Statkom Piratów.",
                "Monumental\n" +
                "After an obelisk is built in his city: Gain 1 Culture / 2 Ideas.\n\n" +
                "Power of the Coast\n" +
                "Gains +2 CV against cities next to a sea space and, while aboard, gives the ship +2 CV against " +
                "Pirate ships.")),
        ],
        [Civilization.Phoenicians] =
        [
            new(Leader.Ithobaal, Both("Etbaal", "Ithobaal"), Both(
                "Zbawienie\n" +
                "Po tym gdy przejmie Miasto będące pod twoim Wpływem Kulturowym: W ostatnim kroku zmienia Nastrój " +
                "tego Miasta na Zadowolony.\n\n" +
                "Kapłan Astarte\n" +
                "Zyskuje +2 CV, jeśli jest w zasięgu 2 pól od twojego Miasta ze Świątynią.",
                "Salvation\n" +
                "After he captures a city under your Cultural Influence: As the last step, he changes the mood of " +
                "that city to happy.\n\n" +
                "Priest of Astarte\n" +
                "Gains +2 CV if he is within 2 spaces of your city with a temple.")),
            new(Leader.Hiram, Both("Król Hiram", "King Hiram"), Both(
                "Mistrz Handlu\n" +
                "Jeden Szlak Handlowy, wiodący od Osadnika lub Statku, któremu towarzyszy, nie wlicza się do limitu " +
                "4 Szlaków Handlowych.\n\n" +
                "Budowniczy\n" +
                "Jako Akcja: Jeśli jest w Zadowolonym Mieście: Możesz kupić Rozwinięcie Budownictwa za " +
                "1 Kulturę/Nastrój.",
                "Master of Trade\n" +
                "One Trade Route from a settler or ship he is with does not count against the limit of 4 Trade " +
                "Routes.\n\n" +
                "Builder\n" +
                "As an Action: If he is in a happy city: You may buy a Construction advance for 1 Culture/Mood.")),
            new(Leader.Pygmalion, Both("Pigmalion", "Pygmalion"), Both(
                "Śródziemnomorski Kupiec\n" +
                "Jeden Szlak Handlowy, wiodący od Osadnika lub Statku, któremu towarzyszy, zapewnia +1 Złoto/+1 " +
                "Kulturę.\n\n" +
                "Obrońca\n" +
                "Usuwając Poległych podczas obrony Miasta: Może zapłacić 1 Kulturę, aby anulować jedno „trafienie” " +
                "(raz na Bitwę). Odzyskuje żeton Kultury, jeśli Bitwa została wygrana.",
                "Mediterranean Merchant\n" +
                "One Trade Route from a settler or ship he is with brings +1 Gold/+1 Culture.\n\n" +
                "Defender\n" +
                "When removing casualties while defending a city: May pay 1 Culture to cancel one “hit” (once per " +
                "battle). Gets the Culture token back if the battle is won.")),
        ],
        [Civilization.Greece] =
        [
            new(Leader.Alexander, Both("Aleksander Wielki", "Alexander the Great"), Both(
                "Inspirujący\n" +
                "Dodatkowa Akcja: Zapłać 1 Kulturę i aktywuj jego Miasto, aby zagrać kartę Akcji z frazą " +
                "„Jako Akcja”.\n\n" +
                "Znany Świat\n" +
                "Zyskuje +1 CV za każdy Obszar, na którym masz Miasto (poza twoim Obszarem Startowym).",
                "Inspiring\n" +
                "Free Action: Pay 1 Culture and activate his city to play an action card with the phrase “As an " +
                "Action”.\n\n" +
                "Known World\n" +
                "Gains +1 CV for each region in which you have a city (other than your starting region).")),
            new(Leader.Leonidas, Both("Leonidas", "Leonidas"), Both(
                "To jest Sparta!\n" +
                "Po użyciu Rozwinięcia: Pobór w jego Mieście: Zyskujesz 1 Kulturę.\n\n" +
                "Waleczny\n" +
                "Zyskuje +2 CV tuż przed rzutem na walkę, za każdą Jednostkę Wojskową wroga, która stanowi " +
                "o przewadze liczebnej nad jego Armią.",
                "This Is Sparta!\n" +
                "After using the advance: Draft in his city: Gain 1 Culture.\n\n" +
                "Valiant\n" +
                "Gains +2 CV just before a combat roll for each enemy army unit by which the enemy outnumbers his " +
                "army.")),
            new(Leader.Pericles, Both("Perykles", "Pericles"), Both(
                "Nauczyciel\n" +
                "Jako Akcja: Jeśli jest w Zadowolonym Mieście: Możesz kupić Rozwinięcie Edukacji za " +
                "1 Kulturę/Nastrój.\n\n" +
                "Admirał\n" +
                "Będąc na Statku: Dodaje +2 CV w Bitwach Morskich na swoim polu.",
                "Teacher\n" +
                "As an Action: If he is in a happy city: You may buy an Education advance for 1 Culture/Mood.\n\n" +
                "Admiral\n" +
                "While on a ship: Adds +2 CV in sea battles on his space.")),
        ],
        [Civilization.Huns] =
        [
            new(Leader.Attila, Both("Attyla", "Attila"), Both(
                "Władca\n" +
                "Jego Zadowolone/Neutralne Miasto o rozmiarze 1, traktuje się jak o jeden rozmiar większe podczas " +
                "Zbierania lub Werbunku.\n\n" +
                "Mistrz Koni\n" +
                "1. Runda Walki: 1 Jednostka Kawalerii w jego Armii może zamiennie użyć zdolności Konfliktu Słoni, " +
                "gdy wywołana jest ikona Konfliktu Kawalerii.",
                "Ruler\n" +
                "His happy/neutral city of size 1 counts as one size larger when collecting or recruiting.\n\n" +
                "Master of Horses\n" +
                "1st combat round: 1 cavalry unit in his army may use the combat ability of elephants instead when " +
                "the cavalry combat icon comes up.")),
            new(Leader.Rugila, Both("Ruas", "Rugila"), Both(
                "Hołd\n" +
                "Po tym gdy przejmie Miasto: Zyskujesz +2 Złota jeśli w zasięgu 2 pól od przejętego Miasta są " +
                "wrogie Miasta (w tym Barbarzyńców).\n\n" +
                "Zjednoczyciel\n" +
                "Po przejęciu Miasta Barbarzyńców, w ostatnim kroku zmienia jego Nastrój na Zadowolony.",
                "Homage\n" +
                "After he captures a city: Gain +2 Gold if there are enemy cities (Barbarian ones included) within " +
                "2 spaces of the captured city.\n\n" +
                "Unifier\n" +
                "After capturing a Barbarian city, as the last step, he changes its mood to happy.")),
            new(Leader.Bleda, Both("Bleda", "Bleda"), Both(
                "Oprawca\n" +
                "Jego Miasto niezależnie od jego Nastroju, może funkcjonować jako Zadowolone podczas pierwszej " +
                "aktywacji, ale nie może być aktywowane ponownie w tej turze.\n\n" +
                "Tarany\n" +
                "1. Runda Walki: Kiedy atakuje Miasto, jego wróg nie może zagrać karty Akcji.",
                "Tormentor\n" +
                "His city, whatever its mood, may act as happy for its first activation, but may not be activated " +
                "again this turn.\n\n" +
                "Battering Rams\n" +
                "1st combat round: When he attacks a city, his enemy may not play an action card.")),
        ],
        [Civilization.India] =
        [
            new(Leader.Akbar, Both("Akbar Wielki", "Akbar the Great"), Both(
                "Zaostrzone Kły\n" +
                "Przed rozpoczęciem Bitwy: Zapłać 1 Rudę, aby dodać +1 CV za każdego żywego Słonia w jego Armii " +
                "przed każdym rzutem na walkę (nawet jeśli on w niej zginie).\n\n" +
                "Dostatni\n" +
                "Za każdym razem gdy Poruszysz Akbara do jednego ze swoich Miast: Zyskujesz 1 Złoto.",
                "Sharpened Tusks\n" +
                "Before a battle begins: Pay 1 Ore to add +1 CV for each living elephant in his army before each " +
                "combat roll (even if he dies in the battle).\n\n" +
                "Prosperous\n" +
                "Every time you move Akbar into one of your cities: Gain 1 Gold.")),
            new(Leader.Ashoka, Both("Aśoka Wielki", "Ashoka the Great"), Both(
                "Buddyzm\n" +
                "1×: Jego Miasto może przerzucić próbę Wpływu Kulturowego jeśli ma Świątynię lub jeśli " +
                "próbuje wywrzeć Wpływ na Świątynię.\n\n" +
                "Zdobywca\n" +
                "Zyskujesz 1 Kulturę, kiedy przejmuje Miasto lub 2 Kultury, jeśli ma ono Świątynię.",
                "Buddhism\n" +
                "1×: His city may reroll a Cultural Influence attempt if it has a temple or if it is trying to " +
                "influence a temple.\n\n" +
                "Conqueror\n" +
                "Gain 1 Culture when he captures a city, or 2 Culture if it has a temple.")),
            new(Leader.Gupta, Both("Maharadża Sri Gupta", "Maharaja Sri Gupta"), Both(
                "Złoty Wiek\n" +
                "Dodatkowa Akcja: Zyskaj Rozwinięcie w nowej kategorii aktywując jego Miasto i płacąc dodatkowo " +
                "1 Kulturę oprócz kosztu Surowców.\n\n" +
                "Przygotowany\n" +
                "Zyskuje +2 CV w każdej Rundzie Walki, w której nie zagrasz karty Akcji.",
                "Golden Age\n" +
                "Free Action: Gain an advance in a new group by activating his city and paying 1 Culture on top of " +
                "the resource cost.\n\n" +
                "Prepared\n" +
                "Gains +2 CV in every combat round in which you play no action card.")),
        ],
        [Civilization.Japan] =
        [
            new(Leader.Suiko, Both("Cesarzowa Suiko", "Empress Suiko"), Both(
                "Buddyzm Japoński\n" +
                "Jako Akcja (lub Dodatkowa Akcja, jeśli posiadasz Religię Państwową): Zapłać 1 Kulturę, aby " +
                "zmienić element pod obcym Wpływem (nie Obelisk) w jej Mieście na twój kolor. Nie liczy się jako " +
                "próba Wpływu Kulturowego.\n\n" +
                "Obrończyni\n" +
                "Kiedy się broni: Zyskuje +2 CV.",
                "Japanese Buddhism\n" +
                "As an Action (or a Free Action if you have State Religion): Pay 1 Culture to change an element " +
                "under another's influence (not an obelisk) in her city to your color. It does not count as a " +
                "Cultural Influence attempt.\n\n" +
                "Defender\n" +
                "When defending: Gains +2 CV.")),
            new(Leader.GoToba, Both("Cesarz Go-Toba", "Emperor Go-Toba"), Both(
                "Droga Miecza\n" +
                "Przed rozpoczęciem Bitwy: Zapłać 1 Rudę, aby dodał +2 CV w każdej Rundzie Walki przez całą Bitwę " +
                "(nawet jeśli on zginie).\n\n" +
                "Uczony\n" +
                "Po Wzniesieniu w jego Mieście Akademii lub Obserwatorium: Możesz kupić Rozwinięcie w ramach " +
                "Dodatkowej Akcji.",
                "Way of the Sword\n" +
                "Before a battle begins: Pay 1 Ore to have him add +2 CV in every combat round for the whole " +
                "battle (even if he dies).\n\n" +
                "Scholar\n" +
                "After an academy or observatory is built in his city: You may buy an advance as a Free Action.")),
            new(Leader.Jimmu, Both("Cesarz Jimmu", "Emperor Jimmu"), Both(
                "Ufortyfikowany\n" +
                "Twoje Fortece zyskują +2 CV w każdej Rundzie Walki tak długo, jak on jest w zasięgu 2 pól od nich " +
                "(nawet jeśli użyte zostały Machiny Oblężnicze).\n\n" +
                "Mityczny\n" +
                "Po tym gdy stoczył Bitwę i przeżył: Możesz zapłacić 1 Kulturę, aby odzyskać kartę Akcji, użytą " +
                "przez ciebie podczas tej Bitwy.",
                "Fortified\n" +
                "Your fortresses gain +2 CV in every combat round as long as he is within 2 spaces of them (even " +
                "if Siegecraft is used).\n\n" +
                "Mythical\n" +
                "After he has fought a battle and survived: You may pay 1 Culture to take back the action card you " +
                "used in that battle.")),
        ],
        [Civilization.Carthage] =
        [
            new(Leader.Hanno, Both("Hanno", "Hanno"), Both(
                "Nawigator\n" +
                "1×: Dodatkowa Akcja: Może Poruszyć się z grupą Statków, jeśli nie poruszały się w tej " +
                "turze i nie będą ponownie poruszane w tej turze.\n\n" +
                "Dowódca Floty\n" +
                "Będąc na Statku: Dodaje +2 CV w Bitwach Morskich na swoim polu.",
                "Navigator\n" +
                "1×: Free Action: May move with a group of ships if they have not moved this turn and will not be " +
                "moved again this turn.\n\n" +
                "Fleet Commander\n" +
                "While on a ship: Adds +2 CV in sea battles on his space.")),
            new(Leader.Dido, Both("Królowa Dido", "Queen Dido"), Both(
                "Założycielka\n" +
                "Kiedy jest z Jednostką, która może Założyć Miasto: Ta Jednostka może zrobić to w ramach " +
                "Dodatkowej Akcji.\n\n" +
                "Poświęcenie\n" +
                "Jeśli jej Miasto jest atakowane: Zyskuje +2 CV. Po tym jak przetrwasz Rundę Walki, możesz ją " +
                "odrzucić, by zmusić atakującego do wycofania się (nie przyznając punktów za Przywódcę) i " +
                "zastępując ją Jednostką Piechoty.",
                "Founder\n" +
                "When she is with a unit that can found a city: That unit may do so as a Free Action.\n\n" +
                "Sacrifice\n" +
                "If her city is attacked: Gains +2 CV. After you survive a combat round, you may discard her to " +
                "force the attacker to retreat (awarding no points for the leader), replacing her with an infantry " +
                "unit.")),
            new(Leader.Hannibal, Both("Hannibal", "Hannibal"), Both(
                "Ojciec Strategii\n" +
                "1. Runda Walki: Jego wróg może zyskać łącznie co najwyżej +2 CV (zignoruj wszystkie bonusy CV " +
                "ponad to).\n\n" +
                "Hannibal u Bram\n" +
                "Kiedy są z nim Słonie, cała grupa może zignorować karę terenu Gór podczas Poruszania.",
                "Father of Strategy\n" +
                "1st combat round: His enemy may gain at most +2 CV in total (ignore all CV bonuses beyond " +
                "that).\n\n" +
                "Hannibal at the Gates\n" +
                "When elephants are with him, the whole group may ignore the mountain terrain penalty when moving.")),
        ],
        [Civilization.Maya] =
        [
            new(Leader.WakChanil, Both("Wak Chanil Ajaw", "Wak Chanil Ajaw"), Both(
                "Nowa Dynastia\n" +
                "Zyskuje +2 CV, jeśli jest w zasięgu 2 pól od jednego z twoich Miast.\n\n" +
                "Przebudowa\n" +
                "Po Akcji Ruchu, w której przejęła Miasto: Możesz usunąć 1 Budynek w twoim kolorze z jej Miasta, " +
                "aby Wznieść inny Budynek w jej Mieście (nawet jeśli jest ono Rozgniewane) bez ponoszenia kosztu " +
                "Surowców i w ramach Dodatkowej Akcji.",
                "New Dynasty\n" +
                "Gains +2 CV if she is within 2 spaces of one of your cities.\n\n" +
                "Rebuilding\n" +
                "After a movement action in which she captured a city: You may remove 1 building in your color " +
                "from her city to build another building in her city (even if it is angry) without paying the " +
                "resource cost and as a Free Action.")),
            new(Leader.SiyajKak, Both("Siyaj K'ak'", "Siyaj K'ak'"), Both(
                "Narodziny Ognia\n" +
                "1. Runda Walki: Zyskuje dodatkową CV równą rozmiarowi Miasta, które atakuje.\n\n" +
                "Napływ Kulturowy\n" +
                "Po Wzniesieniu w jego Mieście Budynku lub Cudu: Możesz wykonać próbę wywarcia Wpływu Kulturowego " +
                "z jego Miasta w ramach Dodatkowej Akcji.",
                "Birth of Fire\n" +
                "1st combat round: Gains extra CV equal to the size of the city he attacks.\n\n" +
                "Cultural Influx\n" +
                "After a building or wonder is built in his city: You may attempt Cultural Influence from his city " +
                "as a Free Action.")),
            new(Leader.Pakal, Both("K'inich Janaab' Pakal", "K'inich Janaab' Pakal"), Both(
                "Tarcza Słońca\n" +
                "1. Runda Walki (podczas usuwania Poległych): Anuluje jedno „trafienie” jeśli broni Miasta " +
                "z Obeliskiem w jego kolorze.\n\n" +
                "Sztuka i Architektura\n" +
                "Wznosząc Budynek w jego Mieście, zapłać 1 Kulturę, aby obniżyć koszt o dowolne 2 Surowce.",
                "Sun Shield\n" +
                "1st combat round (when removing casualties): Cancels one “hit” if he is defending a city with an " +
                "obelisk in his color.\n\n" +
                "Art and Architecture\n" +
                "When building a building in his city, pay 1 Culture to lower the cost by any 2 resources.")),
        ],
        [Civilization.Persia] =
        [
            new(Leader.Cyrus, Both("Cyrus Wielki", "Cyrus the Great"), Both(
                "Król Persji\n" +
                "Jako Akcja: Aktywuj jego Miasto, aby zyskać 1 Kulturę/Nastrój za każdy Obszar z co najmniej " +
                "jednym twoim Miastem (maks. tyle, ile wynosi rozmiar jego obecnego Miasta).\n\n" +
                "Strateg\n" +
                "Po odkryciu karty Akcji podczas Bitwy: Może zignorować efekt twojej karty, aby zamiast tego " +
                "zyskać +2 CV (nawet, jeśli karta zostanie anulowana).",
                "King of Persia\n" +
                "As an Action: Activate his city to gain 1 Culture/Mood for each region with at least one of your " +
                "cities (max. the size of the city he is in).\n\n" +
                "Strategist\n" +
                "After action cards are revealed in a battle: May ignore the effect of your card to gain +2 CV " +
                "instead (even if the card is canceled).")),
            new(Leader.Darius, Both("Dariusz", "Darius"), Both(
                "Jedność Kulturowa\n" +
                "Jeśli jego Miasto z sukcesem wywrze Wpływ Kulturowy: Zyskujesz 1 Nastrój.\n\n" +
                "Architekt\n" +
                "1×: Dodatkowa Akcja: Zapłać 2 Kultury, aby Wznieść Budynek lub Cud w jego Mieście, za " +
                "standardowy koszt.",
                "Cultural Unity\n" +
                "If his city exerts Cultural Influence successfully: Gain 1 Mood.\n\n" +
                "Architect\n" +
                "1×: Free Action: Pay 2 Culture to build a building or wonder in his city at the standard cost.")),
            new(Leader.Xerxes, Both("Kserkses", "Xerxes"), Both(
                "Potężna Armia\n" +
                "Armia, której jest częścią, ma limit Koncentracji równy 5. (Nie możesz zagrywać kart Akcji podczas " +
                "Bitwy ani aktywować zdolności Konfliktu dla tej Armii, dopóki nie będzie ona mieć 4 lub mniej " +
                "Jednostek Wojskowych).\n\n" +
                "Wielki Budowniczy\n" +
                "Każdy Cud Wzniesiony w jego Mieście kosztuje mniej o 2 żetony Kultury, Surowce lub kombinację " +
                "obu.",
                "Mighty Army\n" +
                "The army he is part of has an army limit of 5. (You may not play action cards in a battle or " +
                "trigger combat abilities for this army until it has 4 army units or fewer.)\n\n" +
                "Great Builder\n" +
                "Every wonder built in his city costs 2 Culture tokens, resources or a mix of both less.")),
        ],
        [Civilization.Rome] =
        [
            new(Leader.Caesar, Both("Gajusz Juliusz Cezar", "Gaius Julius Caesar"), Both(
                "Polityk\n" +
                "Dodatkowa Akcja: Aktywuj jego Miasto, aby ponosząc standardowy koszt wykonać Akcję Zwiększenia " +
                "Szczęśliwości, tylko w jego Mieście.\n\n" +
                "Prokonsul\n" +
                "Po Akcji Ruchu, w której przejmie Miasto: Możesz zapłacić 1 Złoto, aby umieścić Piechotę w jego " +
                "Mieście.",
                "Politician\n" +
                "Free Action: Activate his city to take an Increase Happiness action, paying the standard cost, in " +
                "his city only.\n\n" +
                "Proconsul\n" +
                "After a movement action in which he captures a city: You may pay 1 Gold to place infantry in his " +
                "city.")),
            new(Leader.Augustus, Both("Cesarz Oktawian August", "Emperor Octavian Augustus"), Both(
                "Princeps\n" +
                "Jako Akcja: Aktywuj jego Miasto i zapłać 1 Kulturę, aby dobrać kartę Akcji i kartę Celu. " +
                "Następnie odrzuć kartę Akcji i kartę Celu ze swojej ręki.\n\n" +
                "Imperator\n" +
                "Zyskuje +2 CV na Obszarze bez twoich Miast.",
                "Princeps\n" +
                "As an Action: Activate his city and pay 1 Culture to draw an action card and an objective card. " +
                "Then discard an action card and an objective card from your hand.\n\n" +
                "Imperator\n" +
                "Gains +2 CV in a region without your cities.")),
            new(Leader.Sulla, Both("Sulla", "Sulla"), Both(
                "Dyktator\n" +
                "Jego Miasto nie może być celem wrogich Wpływów Kulturowych. Żadni Barbarzyńcy w zasięgu dwóch " +
                "pól od niego nie mogą Poruszyć się, chyba że on na to pozwoli.\n\n" +
                "Cywilizujący\n" +
                "Zyskuje +2 CV przeciwko Barbarzyńcom.",
                "Dictator\n" +
                "His city cannot be the target of enemy Cultural Influence. No Barbarians within two spaces of him " +
                "may move unless he allows it.\n\n" +
                "Civilizer\n" +
                "Gains +2 CV against Barbarians.")),
        ],
        [Civilization.Vikings] =
        [
            new(Leader.Ragnar, Both("Ragnar Lodbrok", "Ragnar Lodbrok"), Both(
                "Łupieżca\n" +
                "Zyskuje +2 Złota, gdy przejmuje nie-Rozgniewane Miasto.\n\n" +
                "Wiking\n" +
                "Jeśli atakuje ze Statku: Zyskuje +2 CV w Bitwie Lądowej.",
                "Plunderer\n" +
                "Gains +2 Gold when he captures a city that is not angry.\n\n" +
                "Viking\n" +
                "If he attacks from a ship: Gains +2 CV in the land battle.")),
            new(Leader.Eric, Both("Eryk Rudy", "Erik the Red"), Both(
                "Odkrywca\n" +
                "Jako Akcja: Kiedy jest na Statku: umieść 1 Kulturę ze swojej puli na jego Obszarze (maks. jeden na " +
                "Obszar). Każdy liczy się dla ciebie jako trwały Cel warty 1 punkt, nawet jeśli on zginie lub " +
                "zostanie zastąpiony.\n\n" +
                "Kolonizator\n" +
                "Dodatkowa Akcja: On i każda Jednostka Lądowa na jego polu może Poruszyć się ze Statku na " +
                "sąsiadujące pole Lądu.",
                "Explorer\n" +
                "As an Action: While on a ship: Place 1 Culture from your supply in his region (max. one per " +
                "region). Each counts for you as a permanent objective worth 1 point, even if he dies or is " +
                "replaced.\n\n" +
                "Colonizer\n" +
                "Free Action: He and every land unit on his space may move from the ship to an adjacent land space.")),
            new(Leader.Cnut, Both("Knut Wielki", "Cnut the Great"), Both(
                "Król Północy\n" +
                "Punktacja: Osada w jego Mieście zapewnia dodatkowe +½ punktu za każde pole o jakie jest ono " +
                "oddalone od pola twojego startowego Miasta.\n\n" +
                "Danegeld\n" +
                "Jako Akcja: Aktywuj jego Zadowolone Miasto, aby użyć Rozwinięcia Podatki (jeśli je masz) nie " +
                "ponosząc kosztu Nastroju.",
                "King of the North\n" +
                "Scoring: The settlement in his city gives an extra +½ point for each space the city is from the " +
                "space of your starting city.\n\n" +
                "Danegeld\n" +
                "As an Action: Activate his happy city to use the Taxes advance (if you have it) without paying " +
                "the Mood cost.")),
        ],
    };
}
