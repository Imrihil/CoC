namespace CoC.Game;

/// <summary>
/// What an advance does in the few words and signs that stand under its name on the board. Written as the card texts
/// are, with <c>{icon}</c> for a sign, a colored field for a terrain among them; the whole of it is in the tooltip.
/// It opens with <c>A:</c> where using it is one of the actions, and where it takes none with <c>DA:</c>, in
/// English <c>FA:</c>.
/// </summary>
public static class Gists
{
    private const string Action = "**A:** ";

    private static string FreeAction => Tr("**DA:** ", "**FA:** ");

    /// <summary>
    /// With the building the advance opens to be built ahead of the rest. Where the line opens with a kind of action,
    /// the building follows, so that what the action does is still on the line.
    /// </summary>
    public static string Of(Advance advance)
    {
        var kind = string.Concat(Enum.GetValues<Ability>().Where(ability => GameState.AdvanceOf(ability) == advance)
            .Select(ability => GameState.IsAction(ability) ? Action : FreeAction));
        var buildings = Enum.GetValues<CityElement>().Where(element => element.Requirement() == advance)
            .Select(element => $"▸{{{element}}}").ToList();

        var ahead = kind.Length == 0 ? string.Concat(buildings.Select(building => building + " ")) : kind;
        var behind = kind.Length == 0 ? "" : string.Concat(buildings.Select(building => " " + building));
        return ahead + Does(advance) + behind;
    }

    private static string Does(Advance advance) => advance switch
    {
        Advance.Farming => "{Plain}→{Food} {Forest}→{Wood}",
        Advance.Storage => Tr("limit {Food} 2→7", "{Food} limit 2→7"),
        Advance.Irrigation => Tr("{Wasteland}→{Food}, −Głód", "{Wasteland}→{Food}, −Famine"),
        Advance.Husbandry => Tr("1×: zbiór o 2 pola", "1×: collect 2 spaces away"),

        Advance.Mining => "{Mountains}→{Ore}",
        Advance.Engineering => Tr("+karta {Wonder}, w {Happy}", "+{Wonder} card, in {Happy}"),
        Advance.Sanitation => Tr("{Settler} za {MoodToken}, −Zaraza", "{Settler} for {MoodToken}, −Plague"),
        Advance.Roads => Tr("{Food}{Ore}: ruch 2 pola", "{Food}{Ore}: move 2 spaces"),

        Advance.Fishing => "{Water}→{Food}",
        Advance.Navigation => Tr("{Ship} dookoła mapy", "{Ship} around the map"),
        Advance.Warships => Tr("{Ship}: −1 trafienie", "{Ship}: −1 hit"),
        Advance.Cartography => Tr("ruch {Ship}: +{Ideas}", "{Ship} move: +{Ideas}"),

        Advance.Writing => Tr("+karta akcji i celu", "+action and objective card"),
        Advance.PublicEducation => "1×: {Academy} +{Ideas}",
        Advance.FreeEducation => Tr("1×: zakup: {Ideas}→{MoodToken}", "1×: on buy: {Ideas}→{MoodToken}"),
        Advance.Philosophy => Tr("+{Ideas}, Nauka +{Ideas}", "+{Ideas}, Science +{Ideas}"),

        Advance.Tactics => Tr("ruch i taktyki", "movement and tactics"),
        Advance.SiegeCraft => "2{Wood}/2{Ore}: −{Fortress}",
        Advance.SteelWeapons => Tr("bitwa: {Ore}→+2{CV}", "battle: {Ore}→+2{CV}"),
        Advance.Draft => Tr("{Infantry} za {MoodToken}", "{Infantry} for {MoodToken}"),

        Advance.Myths => Tr("{MoodToken} chroni nastrój", "{MoodToken} protects mood"),
        Advance.Rituals => Tr("{Happy} za surowce", "{Happy} for resources"),
        Advance.Priesthood => Tr("1×: Nauka −{Food}", "1×: Science −{Food}"),
        Advance.StateReligion => "1×: {Temple} −{Food}",

        Advance.Bartering => Tr("1×: karta→{Gold}{CultureToken}", "1×: card→{Gold}{CultureToken}"),
        Advance.Taxes => Tr("1×: {MoodToken}→{Food}{Wood}{Ore}×miasta", "1×: {MoodToken}→{Food}{Wood}{Ore}×cities"),
        Advance.TradeRoutes => Tr("+{Food} za {Ship}{Settler}", "+{Food} for {Ship}{Settler}"),
        Advance.Currency => Tr("Podatki, Szlaki: {Gold}", "Taxes, Routes: {Gold}"),

        Advance.Arts => Tr("1×: {CultureToken}→wpływ", "1×: {CultureToken}→influence"),
        Advance.Sports => Tr("{CultureToken}→nastrój +1/2", "{CultureToken}→mood +1/2"),
        Advance.Monuments => Tr("+{Wonder}, cuda chronione", "+{Wonder}, wonders guarded"),
        Advance.Theatre => "1×: {MoodToken}⇄{CultureToken}",

        Advance.Math => Tr("Inż., Drogi −{Food}", "Eng., Roads −{Food}"),
        Advance.Astronomy => Tr("Nawig., Kart. −{Food}", "Navig., Cart. −{Food}"),
        Advance.Medicine => Tr("werbunek: zwrot 1", "recruit: 1 back"),
        Advance.Metallurgy => Tr("{Ore}→{Gold}, stal gratis", "{Ore}→{Gold}, free steel"),

        Advance.Voting => "{MoodToken}→{Happy}",
        Advance.SeparationOfPowers => Tr("{Happy}: opór wpływom", "{Happy}: resists influence"),
        Advance.CivilLiberties => Tr("+3{MoodToken}, pobór +1", "+3{MoodToken}, draft +1"),
        Advance.FreeEconomy => Tr("1×: {MoodToken}→zbiór", "1×: {MoodToken}→collect"),

        Advance.Nationalism => Tr("wojsko: +{MoodToken}/{CultureToken}", "army: +{MoodToken}/{CultureToken}"),
        Advance.Totalitarianism => Tr("armia: opór wpływom", "army: resists influence"),
        Advance.AbsolutePower => Tr("1×: 2{MoodToken}→akcja", "1×: 2{MoodToken}→action"),
        Advance.ForcedLabor => "1×: {MoodToken}: {Angry}→{None}",

        Advance.Dogma => Tr("{Temple}→Teokracja, max 2{Ideas}", "{Temple}→Theocracy, max 2{Ideas}"),
        Advance.Devotion => Tr("{Temple}: opór wpływom", "{Temple}: resists influence"),
        Advance.Conversion => Tr("wpływ +1, +{CultureToken}", "influence +1, +{CultureToken}"),
        Advance.Fanaticism => "{Temple}: +2{CV}, +{Infantry}",
        _ => throw new ArgumentOutOfRangeException(nameof(advance), advance, null),
    };

    public static string Of(CivPower power) => power switch
    {
        CivPower.Captives => Tr("jeńcy: ½{Points}", "captives: ½{Points}"),
        CivPower.HumanSacrifice => Tr("jeniec: nowe Wydarz.", "captive: new event"),
        CivPower.Tribute => Tr("zbiór z wrogich miast", "collect from enemy cities"),
        CivPower.AztecGold => Tr("miasto +{Gold}, {Mountains}{Gold}", "city +{Gold}, {Mountains}{Gold}"),

        CivPower.Canals => Tr("zbiór 1{Food}: +{Food}", "collect 1{Food}: +{Food}"),
        CivPower.Codex => Tr("wpływ: +karta akcji", "influence: +action card"),
        CivPower.Astrology => Tr("Wydarz.: +{Ideas}/{CultureToken}", "event: +{Ideas}/{CultureToken}"),
        CivPower.Ziggurats => Tr("{Temple} za {Ideas}, bez limitu", "{Temple} for {Ideas}, no limit"),

        CivPower.TribalWars => Tr("+{CV} za {Barbarians} obok", "+{CV} per {Barbarians} nearby"),
        CivPower.TribalAllies => Action + Tr("1×: +{Barbarians}, {Food} stop", "1×: +{Barbarians}, {Food} stops"),
        CivPower.Druids => Tr("wpływ na {Barbarians}: 1{Points}", "influence {Barbarians}: 1{Points}"),
        CivPower.TribalTrade => Tr("Szlaki z {Barbarians}: {Food}", "Routes to {Barbarians}: {Food}"),

        CivPower.RicePaddies => Tr("{Settler} na {Plain}: +{Food}", "{Settler} on {Plain}: +{Food}"),
        CivPower.Sprawl => FreeAction + Tr("nowi {Settler}: ruch", "new {Settler}: move"),
        CivPower.Fireworks => Tr("{Ore}{Wood}: −1 trafienie", "{Ore}{Wood}: −1 hit"),
        CivPower.Boxers => Action + "1×: {Settler}⇄{Infantry}",

        CivPower.FloodPlains => Tr("{Wasteland}→{Food}{Wood}, miasta", "{Wasteland}→{Food}{Wood}, cities"),
        CivPower.Architecture => Tr("budowa za {MoodToken}", "build with {MoodToken}"),
        CivPower.Embalming => Tr("bitwa: +{CultureToken}", "battle: +{CultureToken}"),
        CivPower.ManGod => Tr("Teokracja + Autokracja", "Theocracy + Autocracy"),

        CivPower.Alphabet => Tr("Szlak: {CultureToken}/2{Ideas}", "Route: {CultureToken}/2{Ideas}"),
        CivPower.CityIndependence => Tr("{Port} 1½{Points}, rządy 0{Points}", "{Port} 1½{Points}, gov. 0{Points}"),
        CivPower.Biremes => "{Ship}: +2{CV}",
        CivPower.Cedars => Tr("Szlaki {Water} do 3 pól", "Routes {Water} up to 3 spaces"),

        CivPower.Training => Tr("werbunek {Academy}: +{Ideas}", "recruit {Academy}: +{Ideas}"),
        CivPower.Spartans => Tr("pobór {CultureToken}, −karty wroga", "draft {CultureToken}, −enemy cards"),
        CivPower.Hellenization => Tr("Sztuka 2{MoodToken}, wpływ+", "Arts 2{MoodToken}, influence+"),
        CivPower.Polis => Tr("1×: 2. aktyw. gratis", "1×: 2nd activation free"),

        CivPower.Nomads => Tr("miasto 1 wędruje", "size-1 city roams"),
        CivPower.MountedArchers => FreeAction + Tr("nowa {Cavalry} rusza; miasto 1", "new {Cavalry} moves; city 1"),
        CivPower.Raiders => Tr("blokada wrogich {Settler}", "blocks enemy {Settler}"),
        CivPower.HunTribes => Tr("{Gold}: ruch {Barbarians}", "{Gold}: steer {Barbarians}"),

        CivPower.IndianElephants => Tr("{Elephant}: {Forest}, Szlaki", "{Elephant}: {Forest}, Routes"),
        CivPower.Proselytism => Tr("wpływ: {Settler} +1", "influence: {Settler} +1"),
        CivPower.Prosperity => Tr("Szlaki: {MoodToken}/{CultureToken}", "Routes: {MoodToken}/{CultureToken}"),
        CivPower.Poetry => Tr("1×: Rozwój za {MoodToken}", "1×: Advance for {MoodToken}"),

        CivPower.Pottery => "1×: 3{Food}: +{CultureToken}",
        CivPower.Horsemanship => "{Fortress}: {Cavalry} +3{CV}",
        CivPower.Subterfuge => Tr("anuluj kartę wroga", "cancel an enemy card"),
        CivPower.Shogunate => FreeAction + Tr("1×: karta; pobór→karta", "1×: card; draft→card"),

        CivPower.Warbeasts => Tr("{Elephant} wszędzie za {Gold}", "{Elephant} anywhere for {Gold}"),
        CivPower.Hegemony => Action + Tr("{Ship}→nowe miasto", "{Ship}→new city"),
        CivPower.PirateAllies => Tr("Piraci: sojusz", "Pirates: allies"),
        CivPower.Mercenaries => Tr("pobór: {Gold}, {Ship}", "draft: {Gold}, {Ship}"),

        CivPower.Terracing => "{Mountains}→{Food}{Wood}{Ore}",
        CivPower.Stelae => Tr("{Obelisk}/miasto: +{CultureToken}", "{Obelisk}/city: +{CultureToken}"),
        CivPower.Ballcourts => Tr("{MoodToken}: miasto +1", "{MoodToken}: city +1"),
        CivPower.Calendar => FreeAction + Tr("podgląd Wydarzeń", "peek at events"),

        CivPower.Elephants => Tr("{Elephant}: {Wasteland}, wróg +2{CV}", "{Elephant}: {Wasteland}, foe +2{CV}"),
        CivPower.Immortals => "{CultureToken}→+1{CV}, max 4",
        CivPower.Zoroastrianism => Tr("wpływ: bierze wojsko", "influence: takes units"),
        CivPower.Banking => Tr("tura: +{Gold}/{CultureToken}", "turn: +{Gold}/{CultureToken}"),

        CivPower.Aqueducts => FreeAction + Tr("Higiena albo gratis, −Głód", "Sanitation or free, −Famine"),
        CivPower.ImperialRoads => Tr("miasta: ruch o 4", "cities: move 4"),
        CivPower.SlaveEconomy => Tr("budowa {MoodToken}, wygrana +{Gold}", "build {MoodToken}, victory +{Gold}"),
        CivPower.Provinces => Tr("dalekie {Cavalry}, łup {None}", "distant {Cavalry}, loot {None}"),

        CivPower.Shipcraft => Tr("{Infantry}⇄{Ship}, Nawig. −{Food}", "{Infantry}⇄{Ship}, Navig. −{Food}"),
        CivPower.Longships => Tr("{Ship}: 3 miejsca, +ruch", "{Ship}: 3 seats, +move"),
        CivPower.Runestones => Tr("strata 2+: {Obelisk} 1{Points}", "lose 2+: {Obelisk} 1{Points}"),
        CivPower.Marauders => Tr("Szlaki: łupią wroga", "Routes: rob the enemy"),
        _ => throw new ArgumentOutOfRangeException(nameof(power), power, null),
    };

    /// <summary>What a civilization advance does for an IBO, as its overlay has it.</summary>
    public static string OfIbo(CivPower power) => power switch
    {
        CivPower.Captives => Tr("wrogowie → jeńcy ½{Points}", "enemies → captives ½{Points}"),
        CivPower.HumanSacrifice => Tr("jeniec jak {CultureToken}", "captive as {CultureToken}"),
        CivPower.Tribute => Tr("cele: {Barbarians}{Infantry} → jeniec", "goals: {Barbarians}{Infantry} → captive"),
        CivPower.AztecGold => Tr("cele: {CultureToken} za 3{Mountains}", "objectives: {CultureToken} per 3{Mountains}"),

        CivPower.Canals => Tr("cele: {MoodToken} za miasto 2+", "objectives: {MoodToken} per city 2+"),
        CivPower.Codex => Tr("udany wpływ: +karta akcji", "influence won: +action card"),
        CivPower.Astrology => Tr("Wydarz.: +{CultureToken}", "event: +{CultureToken}"),
        CivPower.Ziggurats => Tr("raz: Rozwój, Budowa, {CultureToken}", "once: Advance, Construct, {CultureToken}"),

        CivPower.TribalWars => Tr("ląd: +{CV} za 2{Barbarians} blisko", "land: +{CV} per 2 near {Barbarians}"),
        CivPower.TribalAllies => Tr("pokój z {Barbarians}", "peace with {Barbarians}"),
        CivPower.Druids => Tr("wpływ na {Barbarians}: 1{Points}", "influence {Barbarians}: 1{Points}"),
        CivPower.TribalTrade => Tr("cele: {MoodToken} za {Barbarians}", "objectives: {MoodToken} per {Barbarians}"),

        CivPower.RicePaddies => Tr("cele: {MoodToken} za {Plain}", "objectives: {MoodToken} per {Plain}"),
        CivPower.Sprawl => Tr("raz: miasto, Skala w lewo", "once: city, Scale moves left"),
        CivPower.Fireworks => Tr("obrona: −1 trafienie", "defense: −1 hit"),
        CivPower.Boxers => Tr("nowe miasto {Happy}, werbuje", "new city {Happy}, recruits"),

        CivPower.FloodPlains => Tr("cele: {MoodToken} za jałowe pole", "objectives: {MoodToken} per wasteland"),
        CivPower.Architecture => Tr("raz: Budowa", "once: Construct"),
        CivPower.Embalming => Tr("bitwa: +{CultureToken}", "battle: +{CultureToken}"),
        CivPower.ManGod => Tr("rządy 1. i 2.: +karta akcji", "gov. 1 and 2: +action card"),

        CivPower.Alphabet => Tr("cele: {MoodToken} za cudze miasto", "objectives: {MoodToken} per other city"),
        CivPower.CityIndependence => Tr("{Port}: +½{Points}, nie do przejęcia", "{Port}: +½{Points}, can’t be taken"),
        CivPower.Biremes => "{Ship}: +2{CV}",
        CivPower.Cedars => Tr("cele: 2{CultureToken} za {Port} blisko", "objectives: 2{CultureToken} for near {Port}"),

        CivPower.Training => Tr("werbunek: {MoodToken} za {Academy}", "recruit: {MoodToken} per {Academy}"),
        CivPower.Spartans => Tr("1. runda: wróg bez kart", "1st round: no enemy cards"),
        CivPower.Hellenization => Tr("wpływ też z cudzych miast", "influence from others’ cities"),
        CivPower.Polis => Tr("budowa: {Settler} do miasta", "construct: {Settler} to a city"),

        CivPower.Nomads => Tr("start: osady 0,1,3,5", "start: settlements 0,1,3,5"),
        CivPower.MountedArchers => Tr("przywódca zostawia {Cavalry}", "leader leaves {Cavalry}"),
        CivPower.Raiders => Tr("blokuje wrogich {Settler}", "blocks enemy {Settler}"),
        CivPower.HunTribes => Tr("{CultureToken}: {Barbarians} na gracza", "{CultureToken}: {Barbarians} on player"),

        CivPower.IndianElephants => Tr("przywódca zostawia {Elephant}", "leader leaves {Elephant}"),
        CivPower.Proselytism => Tr("zasięg wpływu +1", "influence range +1"),
        CivPower.Prosperity => Tr("bez burzenia: {Happy}, +{CultureToken}", "no razing: {Happy}, +{CultureToken}"),
        CivPower.Poetry => Tr("cele: {MoodToken} za {Happy}", "objectives: {MoodToken} per {Happy}"),

        CivPower.Pottery => Tr("cele: 3{MoodToken} → 2{CultureToken}", "objectives: 3{MoodToken} → 2{CultureToken}"),
        CivPower.Horsemanship => Tr("przywódca zostawia {Cavalry}", "leader leaves {Cavalry}"),
        CivPower.Subterfuge => Tr("anuluje karty blisko: 5–6", "cancels near cards on 5–6"),
        CivPower.Shogunate => Tr("cele: +karta; karta → kość", "objectives: +card; card → die"),

        CivPower.Warbeasts => Tr("przywódca zostawia {Elephant}", "leader leaves {Elephant}"),
        CivPower.Hegemony => Tr("nowe miasto: −{Ship}, +karta", "new city: −{Ship}, +card"),
        CivPower.PirateAllies => Tr("statki Piratów jak własne", "Pirate ships as its own"),
        CivPower.Mercenaries => Tr("werbunek: {Barbarians} na gracza", "recruit: {Barbarians} on player"),

        CivPower.Terracing => Tr("cele: {MoodToken} za {Mountains}", "objectives: {MoodToken} per {Mountains}"),
        CivPower.Stelae => Tr("budowa: +{CultureToken}", "construct: +{CultureToken}"),
        CivPower.Ballcourts => Tr("werbunek: +1 jednostka", "recruit: +1 unit"),
        CivPower.Calendar => Tr("{CultureToken}: anuluje Wydarz.", "{CultureToken}: cancels event"),

        CivPower.Elephants => Tr("przywódca zostawia {Elephant}", "leader leaves {Elephant}"),
        CivPower.Immortals => "{CultureToken} → +1{CV}, max 4",
        CivPower.Zoroastrianism => Tr("wpływ: bierze też wojsko", "influence: takes units too"),
        CivPower.Banking => Tr("cele: +{CultureToken}", "objectives: +{CultureToken}"),

        CivPower.Aqueducts => Tr("raz: Rolnictwo; bez jałowej", "once: Agriculture; no barren"),
        CivPower.ImperialRoads => Tr("obrona: +jednostka z miasta", "defense: +unit from a city"),
        CivPower.SlaveEconomy => Tr("budowa: {MoodToken}, 3 → znów", "construct: {MoodToken}, 3 → again"),
        CivPower.Provinces => Tr("zostawia {Cavalry}, łup {None}", "leaves {Cavalry}, loot {None}"),

        CivPower.Shipcraft => Tr("1 pole {Water} bez {Ship}", "1 {Water} space without {Ship}"),
        CivPower.Longships => Tr("+{Ship}, zasięg {Water} +1", "+{Ship}, {Water} range +1"),
        CivPower.Runestones => Tr("strata 2+: żeton 1{Points}", "lose 2+: token 1{Points}"),
        CivPower.Marauders => Tr("cele: łupi miasta przy {Ship}", "objectives: robs cities by {Ship}"),
        _ => throw new ArgumentOutOfRangeException(nameof(power), power, null),
    };

    /// <summary>What a leader does for an IBO, as their overlay has it.</summary>
    public static string OfIbo(Leader leader) => leader switch
    {
        Leader.Acamapichtli => Tr("budowa: 2 jeńców → jeszcze raz", "construct: 2 captives → again"),
        Leader.Ahuitzotl => Tr("atak daleko od miast: −1 trafienie", "attack far from cities: −1 hit"),
        Leader.Marqzen => Tr("wroga armia 3+: −1 kość", "enemy army 3+: −1 die"),

        Leader.Hammurabi => Tr("kładzie {Fortress} na Skali", "puts {Fortress} on the Scale"),
        Leader.Nabopolassar => Tr("strata miasta: werbunek", "city lost: recruit"),
        Leader.Nebuchadnezzar => Tr("{Wonder} Ogrody: 3{CultureToken}, 2 budynki",
            "{Wonder} Gardens: 3{CultureToken}, 2 buildings"),

        Leader.Boudica => Tr("nowe miasto: osada o 2 w lewo", "new city: settlement 2 left"),
        Leader.Vercingetorix => Tr("atak: +{Infantry}", "attack: +{Infantry}"),
        Leader.Viriatus => Tr("gra karty za {Barbarians}", "plays cards for {Barbarians}"),

        Leader.Qin => Tr("{Wonder} Mur: 3{CultureToken}, 2 budynki", "{Wonder} Wall: 3{CultureToken}, 2 buildings"),
        Leader.WuZetian => Tr("Rolnictwo: {CultureToken} → Rozwój", "Agriculture: {CultureToken} → Advance"),
        Leader.SunTzu => Tr("Wojskowość: {CultureToken} → Rozwój", "Warfare: {CultureToken} → Advance"),

        Leader.Cleopatra => Tr("zasięg wpływu +1", "influence range +1"),
        Leader.Imhotep => Tr("akcje miasta: żeton, 2 → Rozwój", "city actions: token, 2 → Advance"),
        Leader.Ramses => Tr("atak na miasto nad {Water}: +2{CV}", "attack city by {Water}: +2{CV}"),

        Leader.Ithobaal => Tr("+{CV} za każdą {Temple}", "+{CV} per {Temple}"),
        Leader.Hiram => Tr("Budownictwo: {CultureToken} → Rozwój", "Construction: {CultureToken} → Advance"),
        Leader.Pygmalion => Tr("cele: {CultureToken}, gdy blisko gracza", "objectives: {CultureToken} if near player"),

        Leader.Alexander => Tr("+{CV} za miasto ponad pierwsze", "+{CV} per city after the first"),
        Leader.Leonidas => Tr("+2{CV} za każdego wroga więcej", "+2{CV} per extra enemy"),
        Leader.Pericles => Tr("Edukacja: {CultureToken} → Rozwój", "Education: {CultureToken} → Advance"),

        Leader.Attila => Tr("1. runda: {Cavalry} +2{CV}, −trafienie", "1st round: {Cavalry} +2{CV}, −hit"),
        Leader.Rugila => Tr("małe {Barbarians}: przejmuje", "small {Barbarians}: captures"),
        Leader.Bleda => Tr("atak na miasto: obrona bez kart", "city attack: defender no cards"),

        Leader.Akbar => Tr("+{CV} za każdego {Elephant}", "+{CV} per {Elephant}"),
        Leader.Ashoka => Tr("wpływ: powtarza nieudany rzut", "influence: rerolls a failure"),
        Leader.Gupta => Tr("1. w kategorii: {CultureToken} → Rozwój", "1st in group: {CultureToken} → Advance"),

        Leader.Suiko => Tr("przed wpływem odzyskuje budynek", "before influence: takes back"),
        Leader.GoToba => Tr("{Academy} i {Observatory} za oba", "{Academy} and {Observatory} as both"),
        Leader.Jimmu => Tr("obrona z {Fortress}: +2{CV}", "defense with {Fortress}: +2{CV}"),

        Leader.Hanno => Tr("{Ship}: +2{CV}", "{Ship}: +2{CV}"),
        Leader.Dido => Tr("nowe miasto: +karta akcji", "new city: +action card"),
        Leader.Hannibal => Tr("1. runda: wróg max +2{CV}", "1st round: enemy max +2{CV}"),

        Leader.WakChanil => Tr("atak: +2{CV}", "attack: +2{CV}"),
        Leader.SiyajKak => Tr("budowa: wpływ z tego miasta", "construct: influence from there"),
        Leader.Pakal => Tr("obrona: −1 trafienie", "defense: −1 hit"),

        Leader.Cyrus => Tr("zbędna karta w bitwie: +2{CV}", "spare card in battle: +2{CV}"),
        Leader.Darius => Tr("budowa: {CultureToken}; 2 → jeszcze raz", "construct: {CultureToken}; 2 → again"),
        Leader.Xerxes => Tr("{Wonder}: 3{CultureToken}, 3 budynki", "{Wonder}: 3{CultureToken}, 3 buildings"),

        Leader.Caesar => Tr("zdobyte miasto: nastrój, werbuje", "captured city: mood, recruits"),
        Leader.Augustus => Tr("atak: +2{CV}", "attack: +2{CV}"),
        Leader.Sulla => Tr("wpływ na niego: 2 pola dalej", "influence on him: 2 farther"),

        Leader.Ragnar => Tr("bitwa przy flocie: +2{CV}", "battle by its fleet: +2{CV}"),
        Leader.Eric => Tr("{Port} na Skali, {Points} za akwen", "{Port} on Scale, {Points} per sea"),
        Leader.Cnut => Tr("koniec: ½{Points} za pole od startu", "end: ½{Points} per space from start"),
        _ => throw new ArgumentOutOfRangeException(nameof(leader), leader, null),
    };
}
