namespace CoC.Game;

/// <summary>
/// An advance of a civilization as the solo rules give it to an IBO: it has it with that many advances of the
/// category, or with no category as soon as it has a government.
/// </summary>
public sealed record IboPower(AdvanceGroup? Group, int Count, Bilingual Words)
{
    /// <summary>What it does, in the language being read.</summary>
    public string Text => Words;
}

/// <summary>The overlays of the solo rules: what the civilizations and the leaders give an IBO.</summary>
public static class IboBoards
{
    /// <summary>What it takes an IBO to have a power.</summary>
    public static string Needs(IboPower power) =>
        power.Group is { } group ? $"{power.Count}× {Labels.Of(group)}" : Tr("forma rządów", "government");

    public static readonly IReadOnlyDictionary<CivPower, IboPower> Powers = new Dictionary<CivPower, IboPower>
    {
        [CivPower.Captives] = new(AdvanceGroup.Warfare, 1, Both(
            "Do 4 pokonanych Jednostek (bez przywódców) zostaje Jeńcami, każdy wart ½ PZ.",
            "Up to 4 defeated Units (no leaders) stay as Captives, each worth ½ VP.")),
        [CivPower.HumanSacrifice] = new(AdvanceGroup.Spirituality, 1, Both(
            "W razie potrzeby wydaje Jeńców zamiast Kultury.",
            "Spends Captives instead of Culture if need be.")),
        [CivPower.AztecGold] = new(AdvanceGroup.Culture, 1, Both(
            "Zakłada miasta w odwrotnej kolejności terenu. Realizacja celów: 1 Kultura za każde 3 góry przy miastach.",
            "Founds cities in reverse terrain order. Completing objectives: 1 Culture per 3 mountains by "
                + "cities.")),
        [CivPower.Tribute] = new(null, 1, Both(
            "Realizacja celów: miasta Barbarzyńców do 2 pól tracą po Piechocie, która zostaje Jeńcem.",
            "Completing objectives: Barbarian cities within 2 spaces each lose an Infantry, taken as a "
                + "Captive.")),

        [CivPower.Canals] = new(AdvanceGroup.Construction, 2, Both(
            "Realizacja celów: 1 Nastrój za każde miasto o wielkości 2+; za 6 Nastroju Budowa.",
            "Completing objectives: 1 Mood for each city of size 2+; for 6 Mood, Construct.")),
        [CivPower.Codex] = new(AdvanceGroup.Education, 1, Both(
            "Po udanym Wpływie kulturowym dobiera kartę akcji.",
            "After a successful Cultural Influence, draws an action card.")),
        [CivPower.Astrology] = new(AdvanceGroup.Science, 1, Both(
            "Wywołując wydarzenie, zyskuje 1 Kulturę.",
            "When triggering an event, gains 1 Culture.")),
        [CivPower.Ziggurats] = new(null, 1, Both(
            "Po zdobyciu: Rozwój, Budowa i 1 Kultura.",
            "When gained: Advance, Construct and 1 Culture.")),

        [CivPower.Warbeasts] = new(AdvanceGroup.Agriculture, 2, Both(
            "Przenoszony przywódca zostawia Słonia zamiast Piechoty.",
            "A moving leader leaves behind an Elephant instead of Infantry.")),
        [CivPower.Hegemony] = new(AdvanceGroup.Seafaring, 1, Both(
            "Po Założeniu miasta zdejmuje 1 statek z największej floty i odkrywa dodatkową kartę akcji.",
            "After Found City, removes 1 ship from the largest fleet and reveals an extra action card.")),
        [CivPower.PirateAllies] = new(AdvanceGroup.Seafaring, 2, Both(
            "W swojej turze ma statki Piratów za własne.",
            "In its turn, the Pirates’ ships count as its own.")),
        [CivPower.Mercenaries] = new(AdvanceGroup.Warfare, 2, Both(
            "Po Werbunku Barbarzyńcy ruszają na gracza.",
            "After Recruit, the Barbarians move against the player.")),

        [CivPower.TribalWars] = new(AdvanceGroup.Warfare, 1, Both(
            "+1 CV w walce na lądzie za każde 2 jednostki Barbarzyńców do 2 pól od bitwy.",
            "+1 CV in land combat for every 2 Barbarian units within 2 spaces of the battle.")),
        [CivPower.TribalAllies] = new(AdvanceGroup.Warfare, 2, Both(
            "Nie atakuje Barbarzyńców i nie dotyczy go Ruch Barbarzyńców.",
            "Does not attack Barbarians and is not affected by Barbarians Move.")),
        [CivPower.Druids] = new(AdvanceGroup.Spirituality, 2, Both(
            "Wywiera Wpływ także na miasta Barbarzyńców: kładzie tam żeton wart 1 PZ (jeden na miasto).",
            "Influences Barbarian cities too: places a token there worth 1 VP (one per city).")),
        [CivPower.TribalTrade] = new(AdvanceGroup.Economy, 1, Both(
            "Realizacja celów: 1 Nastrój za każde miasto Barbarzyńców do 2 pól; za 3 Nastroju Rozwój.",
            "Completing objectives: 1 Mood for each Barbarian city within 2 spaces; for 3 Mood, Advance.")),

        [CivPower.RicePaddies] = new(AdvanceGroup.Agriculture, 3, Both(
            "Realizacja celów: 1 Nastrój za każdą równinę przy miastach; za 4 Nastroju Rozwój.",
            "Completing objectives: 1 Mood for each plain by cities; for 4 Mood, Advance.")),
        [CivPower.Sprawl] = new(AdvanceGroup.Agriculture, 2, Both(
            "Po zdobyciu: Zakłada miasto, a osady na Skali przesuwają się o pole w lewo.",
            "When gained: Founds a city, and the settlements on the Scale move one space left.")),
        [CivPower.Fireworks] = new(AdvanceGroup.Science, 2, Both(
            "Broniąc się, kasuje 1 trafienie w 1. rundzie.",
            "When defending, cancels 1 hit in the 1st round.")),
        [CivPower.Boxers] = new(null, 1, Both(
            "Założone miasto jest zadowolone i od razu w nim werbuje.",
            "A founded city is happy and it recruits there at once.")),

        [CivPower.FloodPlains] = new(AdvanceGroup.Agriculture, 2, Both(
            "Realizacja celów: 1 Nastrój za każde wyjałowione pole przy miastach; za 6 Nastroju Budowa.",
            "Completing objectives: 1 Mood for each wasteland space by cities; for 6 Mood, Construct.")),
        [CivPower.Architecture] = new(AdvanceGroup.Construction, 2, Both(
            "Po zdobyciu: Budowa.",
            "When gained: Construct.")),
        [CivPower.Embalming] = new(AdvanceGroup.Spirituality, 1, Both(
            "Po każdej bitwie zyskuje 1 Kulturę.",
            "After every battle, gains 1 Culture.")),
        [CivPower.ManGod] = new(AdvanceGroup.Spirituality, 2, Both(
            "Za 1. i 2. rozwinięcie formy rządów dodatkowa karta akcji (także za już posiadane).",
            "For the 1st and 2nd government advance, an extra action card (also for those already held).")),

        [CivPower.Training] = new(AdvanceGroup.Education, 1, Both(
            "Przy Werbunku 1 Nastrój za każdą Akademię. Realizacja celów: za 4 Nastroju Rozwój.",
            "On Recruit, 1 Mood for each Academy. Completing objectives: for 4 Mood, Advance.")),
        [CivPower.Spartans] = new(AdvanceGroup.Warfare, 2, Both(
            "W 1. rundzie walki z nim nie można grać kart akcji.",
            "No action cards may be played against it in the 1st combat round.")),
        [CivPower.Hellenization] = new(AdvanceGroup.Culture, 1, Both(
            "Wywiera Wpływ także z cudzych miast, w których ma budynek.",
            "Also exerts Influence from others’ cities where it has a building.")),
        [CivPower.Polis] = new(null, 1, Both(
            "Po Budowie Osadnik idzie do największego miasta, które może jeszcze rosnąć.",
            "After Construct, a Settler goes to the largest city that can still grow.")),

        [CivPower.Nomads] = new(AdvanceGroup.Agriculture, 1, Both(
            "Na początku gry osady na polach 0, 1, 3 i 5 Skali.",
            "At the start of the game, settlements on spaces 0, 1, 3 and 5 of the Scale.")),
        [CivPower.MountedArchers] = new(AdvanceGroup.Agriculture, 2, Both(
            "Przenoszony przywódca zostawia Kawalerię.",
            "A moving leader leaves behind Cavalry.")),
        [CivPower.Raiders] = new(AdvanceGroup.Warfare, 1, Both(
            "Osadnicy graczy bez armii w jego zasięgu lądowym nie mogą zakładać miast ani handlować.",
            "Players’ Settlers without armies within its land range can’t found cities or trade.")),
        [CivPower.HunTribes] = new(null, 1, Both(
            "Za 1 Kulturę przekierowuje Ruch Barbarzyńców na gracza.",
            "For 1 Culture, redirects Barbarians Move to the player.")),

        [CivPower.IndianElephants] = new(AdvanceGroup.Agriculture, 2, Both(
            "Przenoszony przywódca zostawia Słonia.",
            "A moving leader leaves behind an Elephant.")),
        [CivPower.Proselytism] = new(AdvanceGroup.Spirituality, 2, Both(
            "Zasięg Wpływu kulturowego +1.",
            "Cultural Influence range +1.")),
        [CivPower.Prosperity] = new(AdvanceGroup.Economy, 2, Both(
            "Zamiast burzenia miasta: wszystkie jego miasta są zadowolone i zyskuje 1 Kulturę za każde cudze miasto "
                + "ze swoim budynkiem.",
            "Instead of razing a city: all its cities are happy and it gains 1 Culture for each city of "
                + "others with its building.")),
        [CivPower.Poetry] = new(AdvanceGroup.Culture, 2, Both(
            "Realizacja celów: 1 Nastrój za każde zadowolone miasto; za 4 Nastroju Rozwój.",
            "Completing objectives: 1 Mood for each happy city; for 4 Mood, Advance.")),

        [CivPower.Pottery] = new(AdvanceGroup.Agriculture, 3, Both(
            "Po Rozwoju 1 Nastrój. Realizacja celów: 3 Nastroju za 2 Kultury.",
            "After Advance, 1 Mood. Completing objectives: 3 Mood for 2 Culture.")),
        [CivPower.Horsemanship] = new(AdvanceGroup.Agriculture, 2, Both(
            "Przenoszony przywódca zostawia Kawalerię.",
            "A moving leader leaves behind Cavalry.")),
        [CivPower.Subterfuge] = new(AdvanceGroup.Warfare, 1, Both(
            "Niebitewna karta akcji zagrana do 2 pól od jego miast na 5–6 jest anulowana i wraca na rękę.",
            "A non-combat action card played within 2 spaces of its cities is canceled on 5–6 and returns to "
                + "hand.")),
        [CivPower.Shogunate] = new(null, 1, Both(
            "Realizacja celów: dobiera kartę akcji. Karta, która nie pasuje do bitwy, daje mu kość bojową.",
            "Completing objectives: draws an action card. A card that doesn’t fit a battle gives it a combat "
                + "die.")),

        [CivPower.Terracing] = new(AdvanceGroup.Agriculture, 2, Both(
            "Zakłada miasta w odwrotnej kolejności terenu. Realizacja celów: 1 Nastrój za każdą górę przy miastach; "
                + "za 6 Nastroju Budowa.",
            "Founds cities in reverse terrain order. Completing objectives: 1 Mood for each mountain by "
                + "cities; for 6 Mood, Construct.")),
        [CivPower.Stelae] = new(AdvanceGroup.Culture, 1, Both(
            "Po Budowie zyskuje 1 Kulturę.",
            "After Construct, gains 1 Culture.")),
        [CivPower.Ballcourts] = new(AdvanceGroup.Culture, 2, Both(
            "Po Werbunku werbuje jeszcze 1 jednostkę.",
            "After Recruit, recruits 1 more unit.")),
        [CivPower.Calendar] = new(AdvanceGroup.Science, 2, Both(
            "Za 1 Kulturę anuluje znak wydarzenia, które wywołał.",
            "For 1 Culture, cancels an event sign it has triggered.")),

        [CivPower.Elephants] = new(AdvanceGroup.Agriculture, 2, Both(
            "Przenoszony przywódca zostawia Słonia.",
            "A moving leader leaves behind an Elephant.")),
        [CivPower.Immortals] = new(AdvanceGroup.Warfare, 2, Both(
            "W walce wydaje do 4 Kultury, po +1 CV każda, jeśli daje to dodatkowe trafienie.",
            "In combat, spends up to 4 Culture, +1 CV each, if that gives an extra hit.")),
        [CivPower.Zoroastrianism] = new(AdvanceGroup.Spirituality, 2, Both(
            "Wpływem przejmuje też jednostki poza miastami; w armii wywołuje to bitwę.",
            "Its Influence also takes over units outside cities; in an army it starts a battle.")),
        [CivPower.Banking] = new(AdvanceGroup.Economy, 2, Both(
            "Realizacja celów: mając Kulturę, zyskuje jeszcze 1 Kulturę.",
            "Completing objectives: having Culture, gains 1 more Culture.")),

        [CivPower.CityIndependence] = new(AdvanceGroup.Seafaring, 1, Both(
            "Jego Portów nie można przejąć Wpływem i są warte dodatkowe ½ PZ.",
            "Its Ports can’t be taken by Influence and are worth an extra ½ VP.")),
        [CivPower.Biremes] = new(AdvanceGroup.Seafaring, 2, Both("+2 CV w bitwach morskich.", "+2 CV in sea battles.")),
        [CivPower.Alphabet] = new(AdvanceGroup.Education, 1, Both(
            "Realizacja celów: 1 Nastrój za każde cudze miasto do 2 pól od jego miast; za 4 Nastroju Rozwój "
                + "i 1 Kultura.",
            "Completing objectives: 1 Mood for each city of others within 2 spaces of its cities; for 4 Mood, "
                + "Advance and 1 Culture.")),
        [CivPower.Cedars] = new(AdvanceGroup.Economy, 2, Both(
            "Realizacja celów: 2 Kultury, jeśli gracz ma Port do 3 pól od jego Portu.",
            "Completing objectives: 2 Culture if the player has a Port within 3 spaces of its Port.")),

        [CivPower.Aqueducts] = new(AdvanceGroup.Construction, 2, Both(
            "Po zdobyciu: Rozwój w Rolnictwie. Nie dotyczy go Jałowa Ziemia.",
            "When gained: an Agriculture Advance. Not affected by Barren Land.")),
        [CivPower.ImperialRoads] = new(AdvanceGroup.Construction, 3, Both(
            "Zanim się obroni, przenosi jednostkę z najbliższego miasta do atakowanego (najwyżej do 4).",
            "Before defending, moves a unit from the nearest city to the attacked one (up to 4).")),
        [CivPower.SlaveEconomy] = new(AdvanceGroup.Economy, 1, Both(
            "Po Budowie 1 Nastrój; za 3 Nastroju miasto się gniewa, a on buduje w nim jeszcze raz.",
            "After Construct, 1 Mood; for 3 Mood a city turns angry and it constructs there again.")),
        [CivPower.Provinces] = new(null, 1, Both(
            "Przenoszony przywódca zostawia Kawalerię; przejęte miasta są neutralne zamiast rozgniewanych.",
            "A moving leader leaves behind Cavalry; captured cities are neutral instead of angry.")),

        [CivPower.Shipcraft] = new(AdvanceGroup.Seafaring, 1, Both(
            "Atakując i zakładając miasta, przechodzi przez jedno pole morza bez statków.",
            "When attacking and founding cities, passes through one sea space without ships.")),
        [CivPower.Longships] = new(AdvanceGroup.Seafaring, 2, Both(
            "Po zdobyciu: buduje statek. Zasięg morski +1.",
            "When gained: builds a ship. Sea range +1.")),
        [CivPower.Marauders] = new(AdvanceGroup.Economy, 2, Both(
            "Realizacja celów: gracz traci surowiec za każde swoje miasto do 2 pól od jego statków.",
            "Completing objectives: the player loses a resource for each of their cities within 2 of its ships.")),
        [CivPower.Runestones] = new(AdvanceGroup.Spirituality, 2, Both(
            "Po bitwie, w której traci 2+ jednostki, kładzie żeton wart 1 PZ.",
            "After a battle in which it loses 2+ units, places a token worth 1 VP.")),
    };

    public static readonly IReadOnlyDictionary<Leader, Bilingual> Leaders = new Dictionary<Leader, Bilingual>
    {
        [Leader.Acamapichtli] = Both(
            "Po Budowie może za 2 Jeńców budować jeszcze raz.",
            "After Construct, may pay 2 Captives to construct again."),
        [Leader.Ahuitzotl] = Both(
            "Atakując miasto oddalone o 3+ pola od jego miast, kasuje 1 trafienie w 1. rundzie.",
            "Attacking a city 3+ spaces from its cities, cancels 1 hit in the 1st round."),
        [Leader.Marqzen] = Both(
            "Armia 3+ jednostek walcząca z nim rzuca 1 kością mniej.",
            "An army of 3+ units fighting him rolls 1 die less."),
        [Leader.Hammurabi] = Both(
            "Kładzie Fortecę na Skali; po Budowie Fortece przesuwają się o pole w lewo.",
            "Places a Fortress on the Scale; after Construct, the Fortresses move one space left."),
        [Leader.Nabopolassar] = Both(
            "Po utracie miasta bez gniewu werbuje (dwa razy, gdy było zadowolone).",
            "After losing a city that isn’t angry, recruits (twice if it was happy)."),
        [Leader.Nebuchadnezzar] = Both(
            "Wielkie Ogrody lądują na stole tylko dla niego: za 3 Kultury i 2 budynki, "
                + "z 2 rozwinięciami Rolnictwa lub Budownictwa.",
            "The Great Gardens are revealed for him only: 3 Culture and 2 buildings, with 2 Agriculture "
                + "or Construction advances."),
        [Leader.Boudica] = Both(
            "Po Założeniu miasta pierwsza osada na Skali przesuwa się o 2 pola w lewo.",
            "After Found City, the first settlement on the Scale moves 2 spaces left."),
        [Leader.Vercingetorix] = Both(
            "Atakując, werbuje Piechotę do atakującej armii.",
            "When attacking, recruits an Infantry into the attacking army."),
        [Leader.Viriatus] = Both(
            "Gra karty akcji za Barbarzyńców w bitwach graczy z nimi.",
            "Plays action cards for the Barbarians in players’ battles with them."),
        [Leader.Qin] = Both(
            "Wielki Mur ląduje na stole tylko dla niego: za 3 Kultury i 2 budynki, z 2 rozwinięciami "
                + "Rolnictwa lub Budownictwa.",
            "The Great Wall is revealed for him only: 3 Culture and 2 buildings, with 2 Agriculture or "
                + "Construction advances."),
        [Leader.WuZetian] = Both(
            "Po Rozwoju Rolnictwa za 1 Kulturę kolejny Rozwój.",
            "After an Agriculture Advance, another Advance for 1 Culture."),
        [Leader.SunTzu] = Both(
            "Po Rozwoju Wojskowości za 1 Kulturę kolejny Rozwój.",
            "After a Warfare Advance, another Advance for 1 Culture."),
        [Leader.Cleopatra] = Both("Zasięg Wpływu kulturowego +1.", "Cultural Influence range +1."),
        [Leader.Imhotep] = Both(
            "Po Werbunku i Budowie kładzie żeton; za 2 żetony Rozwój.",
            "After Recruit and Construct, places a token; 2 tokens give an Advance."),
        [Leader.Ramses] = Both("+2 CV, atakując miasta nad morzem.", "+2 CV when attacking cities by the sea."),
        [Leader.Ithobaal] = Both("+1 CV za każdą Świątynię w jego miastach.", "+1 CV for each Temple in his cities."),
        [Leader.Hiram] = Both(
            "Po Rozwoju Budownictwa za 1 Kulturę kolejny Rozwój.",
            "After a Construction Advance, another Advance for 1 Culture."),
        [Leader.Pygmalion] = Both(
            "Realizacja celów: 1 Kultura, jeśli jego statek lub miasto jest do 2 pól od miasta "
                + "gracza.",
            "Completing objectives: 1 Culture if his ship or city is within 2 spaces of the player’s city."),
        [Leader.Alexander] = Both(
            "+1 CV w każdej bitwie za każde jego miasto ponad pierwsze.",
            "+1 CV in every battle for each of his cities beyond the first."),
        [Leader.Leonidas] = Both(
            "+2 CV za każdą jednostkę, o którą wróg ma więcej.",
            "+2 CV for each unit by which the enemy outnumbers him."),
        [Leader.Pericles] = Both(
            "Po Rozwoju Edukacji za 1 Kulturę kolejny Rozwój.",
            "After an Education Advance, another Advance for 1 Culture."),
        [Leader.Attila] = Both(
            "W 1. rundzie każdy znak Kawalerii to +2 CV i skasowane trafienie.",
            "In the 1st round, each Cavalry sign is +2 CV and a canceled hit."),
        [Leader.Rugila] = Both(
            "Małe miasta Barbarzyńców przejmuje zamiast burzyć; są zadowolone.",
            "Captures small Barbarian cities instead of razing them; they are happy."),
        [Leader.Bleda] = Both(
            "Obrońca atakowanego przez niego miasta nie gra kart w 1. rundzie.",
            "The defender of a city he attacks plays no cards in the 1st round."),
        [Leader.Akbar] = Both("+1 CV za każdego Słonia w bitwie.", "+1 CV for each Elephant in the battle."),
        [Leader.Ashoka] = Both(
            "Nieudany rzut Wpływu kulturowego powtarza raz.",
            "Rerolls a failed Cultural Influence roll once."),
        [Leader.Gupta] = Both(
            "Po pierwszym rozwinięciu w kategorii za 1 Kulturę kolejny Rozwój.",
            "After the first advance in a category, another Advance for 1 Culture."),
        [Leader.Suiko] = Both(
            "Przed Wpływem odzyskuje jeden swój budynek zajęty przez gracza.",
            "Before Influence, takes back one of its buildings held by the player."),
        [Leader.GoToba] = Both(
            "Akademie działają też jak Obserwatoria i odwrotnie.",
            "Academies also work as Observatories and vice versa."),
        [Leader.Jimmu] = Both(
            "Broniąc miasta z Fortecą, ma dodatkowe +2 CV.",
            "Defending a city with a Fortress, has an extra +2 CV."),
        [Leader.Hanno] = Both("+2 CV w bitwach morskich.", "+2 CV in sea battles."),
        [Leader.Dido] = Both("Po Założeniu miasta dodatkowa karta akcji.", "After Found City, an extra action card."),
        [Leader.Hannibal] = Both(
            "W 1. rundzie walki z nim zyskuje się najwyżej +2 CV.",
            "In the 1st combat round against him, at most +2 CV can be gained."),
        [Leader.WakChanil] = Both("+2 CV, atakując.", "+2 CV when attacking."),
        [Leader.SiyajKak] = Both(
            "Po Budowie wywiera Wpływ z miasta, w którym budował.",
            "After Construct, exerts Influence from the city where it constructed."),
        [Leader.Pakal] = Both(
            "Broniąc się, kasuje 1 trafienie w 1. rundzie.",
            "When defending, cancels 1 hit in the 1st round."),
        [Leader.Cyrus] = Both(
            "Karta, która nie pasuje do bitwy, daje mu +2 CV.",
            "A card that doesn’t fit a battle gives him +2 CV."),
        [Leader.Darius] = Both(
            "Po Budowie odkłada 1 Kulturę; za 2 buduje jeszcze raz.",
            "After Construct, sets aside 1 Culture; for 2, constructs again."),
        [Leader.Xerxes] = Both(
            "Wznosi cud za 3 Kultury i 3 budynki ze Skali.",
            "Builds a wonder for 3 Culture and 3 buildings from the Scale."),
        [Leader.Caesar] = Both(
            "Po przejęciu miasta poprawia w nim nastrój i werbuje.",
            "After capturing a city, improves its mood and recruits there."),
        [Leader.Augustus] = Both("+2 CV, atakując.", "+2 CV when attacking."),
        [Leader.Sulla] = Both(
            "Wpływ na jego miasta liczy o 2 pola dalej.",
            "Influence on his cities counts them as 2 spaces farther away."),
        [Leader.Ragnar] = Both(
            "+2 CV w bitwie na lądzie przy morzu z jego statkami.",
            "+2 CV in a land battle by a sea with his ships."),
        [Leader.Eric] = Both(
            "Kładzie Port na Skali; na koniec 1 PZ za każdy akwen z jego statkiem.",
            "Places a Port on the Scale; at the end, 1 VP for each sea area with his ship."),
        [Leader.Cnut] = Both(
            "Na koniec ½ PZ za każde pole od startu do jego najdalszego miasta.",
            "At the end, ½ VP for each space from the start to his farthest city."),
    };
}
