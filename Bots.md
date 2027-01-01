# Boty – generacje i pomysły

Numer generacji to pierwsza liczba wersji bota, którą trzyma zapis gry (`1.0.0`, `5.2.0`); druga rośnie, gdy zmienia się
jego gra. Jak boty grają dzisiaj, opisuje [README](README.md#bot--komputerowy-gracz).

Liczby niżej są przybliżone. Pochodzą z pomiarów robionych po drodze: w różnych dniach, na różnej liczbie partii, wobec
różnych przeciwników i na zmieniającym się silniku, więc nie da się ich wprost zestawiać. Jeśli nie napisano inaczej,
to partie dwuosobowe, a „+5 PZ” to średnia różnica punktów na partię.

## W skrócie

| Gen. | Nazwa | Jak wybiera ruch | Siła (mniej więcej) | Los |
|---|---|---|---|---|
| 1 | klasyczny, dziś **szybki** | najlepszy ruch po tym, co daje od razu | punkt odniesienia | została |
| 2 | nowy | jak 1, z poprawionymi wycenami | +0 do +1 PZ wobec 1 | usunięta |
| 3 | planujący | planuje całą turę na wycenach 2 | ok. +4 PZ wobec 1 | usunięta |
| 4 | strategiczny | jak 3, z celem na koniec tury i zasadami gracza | ok. +5 PZ wobec 1 | usunięta |
| 5 | mistrzowski, dziś **myślący** | planuje turę, oceniając stoły na kopii gry | ok. +6 PZ wobec 1 już w wersji 5.0 | została |
| 6 | **dworski** | jak 5, z wagami dobranymi grą, ostrzejszym nastrojem i turą naprzód; liczy statystyki położenia | ok. +2 PZ na partię wobec 1 więcej niż 5 (6.1), wprost z 5 na równi; 6.2 ma o ok. 1 PZ więcej niż 6.1 | w budowie |

## Generacje

### 1. Klasyczny, dziś „szybki” (`QuickBrain`, od 29.12)

Wycenia każdy możliwy ruch w punktach: co daje teraz i do końca gry, mniej to, co kosztuje, liczone w akcjach (rady ze
`Strategy.md`), oraz o ile akcji przybliża do celu z własnej karty albo do cudu. Niczego nie przeszukuje i nie kopiuje
gry.

Co mu kolejno dodawano i co to dało:

- wycena celów i cudów: wygrał 97 ze 160 partii z wersją bez niej (przegrał 53) i spełniał prawie trzy razy więcej
  celów;
- nowa wycena zwykłych ruchów (rozbudowa, osadnicy osobno, odkrywanie, bitwy, niszczenie): 86–87% wygranych z wersją
  sprzed niej, w trzy osoby 73%, w cztery 66%. Najwięcej dawało samo odkrywanie;
- nastrój miast, dwa główne miasta i obrona przed Barbarzyńcami: bez zysku w sile (44–50%), ale zaczął grać tak, jak
  chciał gracz (rzadziej traci nastrój i miasta);
- wycena kart, Podatków i zdolności przywódców po tym, co dają w tej chwili.

**Został**, bo rusza się od razu, jest prosty i jest stałym punktem odniesienia w pomiarach. Nie jest rozwijany.

### 2. Nowy (30.12) – usunięty

Kopia klasycznego z kilkunastoma kolejnymi poprawkami wycen. Najpierw nie dało się go od klasycznego odróżnić (550
partii: −0,1 ± 0,6 PZ), w późniejszym pomiarze wygrywał ok. 60% (+1 PZ, 96 partii).

### 3. Planujący (30.12) – usunięty

Na początku tury planował wszystkie akcje naraz na wycenach nowego, z bezpieczeństwem miast na koniec tury w ocenie
planu; po ruchu losowym planował resztę od nowa. Myślał do 4 sekund według zegara, więc na wolnym urządzeniu grał
słabiej. Wobec klasycznego ok. +4 PZ (80 partii, ± 2).

### 4. Strategiczny (30–31.12) – usunięty

Kopia planującego z celem na koniec tury i zgrubnym rachunkiem następnych tur. Potem dostał zasady gracza: zapas w
obronie i w ataku, większą wagę odkrywania, pilnowanie nastroju największego miasta, potencjał gospodarczy i wybór
pierwszego gracza, oraz zakaz przeczekiwania tur. Wobec klasycznego +5,0 i +5,2 PZ (72 i 74% wygranych, po 192 partie).
Same zasady gracza siły wyraźnie nie zmieniły (29,5 z 60 partii z poprzednią wersją).

### 5. Mistrzowski, dziś „myślący” (`ThinkingBrain`, od 31.12)

Napisany od nowa, bez kodu poprzednich. Zamiast wyceniać ruchy, robi każdy na kopii gry (bez cudzych kart, z
przetasowaną talią i losowymi zakrytymi kaflami) i ocenia stół, jaki wyszedł. Szuka najlepszego ciągu ruchów na całą
turę. Liczy ocenione stoły, nie czas, więc gra tak samo na szybkim i wolnym komputerze.

| Wersja | Co się zmieniło | Wynik |
|---|---|---|
| 5.0 | pierwsza; potem zakaz burzenia miast za złoto, płacenie celów surowcami i plan cudu na tę i następną turę | +6,4 i +5,8 PZ wobec klasycznego (76 i 72%, po 192 partie); wobec strategicznego 53% i +1,6 PZ (w granicy błędu) |
| 5.1 | ceni rozwinięcie, które dopiero otwiera drogę do celu z ręki | +0,6 PZ wobec 5.0 (w granicy błędu) |
| 5.2 | zakłada trzecie miasto: dobre miejsce liczy dla jednego osadnika, miasta warte 2,5 raza więcej | +1,6 PZ wobec 5.1 (od +0,3 do +2,9), 59% wygranych, 4,1 miasta zamiast 3,7 |

Czego próbowano bez skutku: planu dalszego miasta i celu na dwie tury oraz rozgrywania drugiej tury dla najlepszych
planów; tego, by cel był tym cenniejszy, im bliżej spełnienia;
podniesienia wartości wszystkich rozwinięć (+1,0 i +0,8 PZ, za mało, by to uznać).

**Został**, bo jest najsilniejszy i ma osobny kod, na którym da się budować dalej. Nazwę „mistrzowski” stracił, bo do
oczekiwanej gry wciąż mu daleko.

### 6. Dworski (`CourtBrain`, od 01.01) – w budowie

Pomysł: ze stanu stołu policzyć kilka statystyk, dać ministrom (generał, ekonomista, planista, badacz) wyznaczać cele
z priorytetami, a królowi wybierać między nimi. Zaczął jako kopia myślącego, bez wspólnego kodu; myślący zostaje
punktem odniesienia, a jeśli dworski okaże się lepszy, zastąpi go.

| Wersja | Co się zmieniło | Wynik |
|---|---|---|
| 6.0 | liczy i pokazuje rozeznanie: tempo, gospodarkę, drogę do celów i cudów, zagrożenia, podbój; ruchy jak 5.2 | nie mierzona |
| 6.1 | wojsko liczone też przez wodę, desanty jako zagrożenie; nastroju nie traci żadne miasto; wartość szlaków handlowych i gromadzenia na cud; wagi dobrane grą | poniżej |
| 6.2 | sześć najlepszych planów rozgrywa jeszcze o turę dalej i dolicza to, co by przyniosła | +0,9 PZ wobec 6.1 (±0,7; 384 partie) |

**Pomiar 6.1 (01.01, dwie osoby, zwykła mapa, losowe cywilizacje).** Celem było ok. 40 PZ na partię – nie osiągnięty.

| Przeciwnik | Partie | PZ dworskiego | PZ w tych samych warunkach u 5.2 | Różnica punktów w parze |
|---|---|---|---|---|
| myślący 5.2 | 192 | 35,7 | 35,5 (przeciwnik) | +0,2 (od −0,9 do +1,3) – brak |
| szybki 1.0 | 96 | 37,5 (szybki 33,4) | 35,7 (szybki 29,9) | +4,0 wobec +5,8 u 5.2 |
| sam ze sobą | 96 | 36,1 | 35,7 | – |

Czyli punktów ma trochę więcej przeciw szybkiemu (+1,8) i w grze z sobą (+0,5), ale oddaje przy tym więcej
szybkiemu (rzadziej zabiera mu budynki wpływem), a z myślącym gra na równi. Cuda: 1,4–1,7 PZ zamiast 0,4; za to
miasta trochę mniejsze, a cele bez zmian (ok. 5 PZ, w ręce zostaje 3–4 niespełnionych).

Czego w 6.1 próbowano bez skutku:

- trzy razy głębszego przeszukiwania (+0,2 PZ, 64 partie) – ogranicza ocena stołu, nie szukanie;
- liczenia kroków do celu z ręki, w dwóch wersjach (−0,1, −0,5 i −0,4 PZ); w pierwszej cel o krok od spełnienia bywał
  wart więcej niż spełniony;
- zniesienia zasady gracza o trzecim mieście (+0,4 PZ, w granicy błędu) – zasada zostaje, nic nie kosztuje;
- samego postępu ku cudowi przed strojeniem: cuda 2,1 PZ, ale o tyle mniejsze miasta;
- strojenia mnożników grup wag (`BotArena breed`, 14 pokoleń, 20 zestawów po 10 partii): na mapach spoza strojenia
  z +0,8 PZ zostało +0,2. Dziesięć partii na zestaw to za mało wobec rozrzutu ok. 6 PZ na parę.

**Pomiar 6.2 (01.01).** Obie wersje grały te same 384 partie z myślącym: 6.2 zdobywa 36,3 PZ, 6.1 – 35,4 (różnica w
parach +0,93 ±0,73, w dwóch osobnych seriach po 192 partie +0,95 i +0,90). Przewaga nad przeciwnikiem rośnie mniej i
niepewnie (+0,7 ±1,0), bo myślący też zdobywa wtedy trochę więcej. Koszt: ok. 6% czasu partii. Do 40 PZ dalej daleko.

Czego przy 6.2 próbowano bez skutku (po 192 partie, różnica do 6.1 w PZ):

- pełniejszej wyceny celów z ręki (obie połówki karty, cele z rozwinięć od pierwszego kroku): −0,1 ±0,5, a z dwa razy
  mocniejszym dążeniem do celu −0,3 ±0,8;
- trzy razy wyższej premii za otwieranie grup rozwinięć: +0,3 ±1,1;
- częstszego próbowania tego, co zależy od losu (bitwy, wpływ): −0,1 ±0,9.

Kolejne kroki:

1. Plan na kilka tur: to, czego ocena jednego stołu nie widzi (cel z kilku kroków, cud, kolejne miasto).
2. Ministrowie zgłaszają **cele** (wartość, koszt w akcjach i surowcach, termin), nie ruchy; król wybiera zestaw na
   2–3 tury, licząc wspólne kroki raz; ruchy wybiera dalej przeszukiwanie tury, z premią za postęp ku celom.
3. Minister od miast (osadnicy, nastrój, odkrywanie), budżet w ocenionych stołach zamiast sekund, cele pamiętane między
   ruchami także po przeładowaniu, garnizon według zagrożenia.

## Dlaczego usunięto generacje 2–4

Grały bardzo podobnie: 3 i 4 stały na wycenach 2, a 2 na wycenach 1. Żadna nie miała niczego, czego nie daje 1
(szybkość) albo 5 (siła), a każda była osobną kopią kodu – razem ok. połowy wszystkich linii botów. W starym zapisie z
takim botem jego kolor przejmuje bot szybki. Kod jest w historii gita.

## Wobec człowieka

Zestawienie gracza z 31.12: boty z IBO 4 bez cywilizacji, gracz z IBO 6 z cywilizacjami, więc nie jest to porównanie
wprost. Boty: 24,5–31 PZ wobec 58,5, cele 1,5–3,5 wobec 8, cuda 0–0,5 wobec 2, miasta 3–4 wobec 7, rozwinięcia 17–19
wobec 29, a wpływu kulturowego próbowały 6,5–10 razy wobec 1. Od tego czasu doszły wersje 5.1 i 5.2; zestawienia nie
powtórzono.

## Pomysły na rozwój

Dotyczą bota myślącego (i dworskiego, który z niego wyrasta), mniej więcej w kolejności spodziewanego zysku:

1. **Plan na kilka tur.** Cud (17 surowców), cel „Rządy” (sześć rozwinięć), dalekie miejsce na miasto czy Barbarzyńcy o
   kilka pól nie mieszczą się w jednej turze. Proste plany na dwie tury pomogły tylko przy cudzie.
2. **Więcej miast.** Nadal ok. 4 wobec 7: częściej werbować osadników, cenić osadnika w drodze, sprawdzić inne wagi miast
   (mierzone były tylko 1,7 i 2,5 raza).
3. **Odkrywanie.** Gdy może odkryć kafel obok albo wziąć darmowe rozwinięcia, bierze rozwinięcia (ten test w
   `BotRulesTests` jest pominięty).
4. **Cele i surowce.** „Rządy”, „Flota” i cele płacone surowcami zdarzają się rzadko. Wartość surowca powinna zależeć od
   tego, na co jest potrzebny, i maleć z zapasem.
5. **Rozwinięcia i cuda osobno.** Sprawdzono tylko podniesienie wszystkich rozwinięć naraz; każdy postawiony cud jest
   dziś wart tyle samo.
6. **Wpływ kulturowy.** Bot sięga po niego dużo częściej niż człowiek; sprawdzić, czy przy słabym zbiorze nie lepiej
   ruszyć osadnikiem.
7. **Handel.** Bot sam niczego nie proponuje.
8. **Więcej przeciwników.** Pomiary myślącego były dwuosobowe: zmierzyć go w trzy i cztery osoby i powtórzyć zestawienie
   z IBO.
9. **Strojenie wag grą:** spróbowane raz (`BotArena breed`, patrz dworski 6.1); sensowne dopiero z wielokrotnie większą
   liczbą partii na zestaw.

## Jak mierzyć

`tools/BotArena` ([opis](tools/BotArena/README.md)). Jedna runda porównawcza (96 partii, ok. 10 minut) pokazuje dopiero
różnice od ok. 1,5 PZ; mniejsze giną w przypadku.
