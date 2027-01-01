# Przegląd kodu i zapisu gry – grudzień 2026

Co warto poprawić, co przygotować przed tłumaczeniami (PL/EN) i przed komputerowym przeciwnikiem oraz czy zapis gry
wymaga przebudowy. Kod nie był przy tym zmieniany, a uwagi pochodzą z czytania go (poza pomiarami zapisu nic nie
odtwarzano). Ścieżki są od `src/CoC.Shared`. „Mała” praca to pojedyncze godziny, „średnia” – około dnia, „duża” – więcej.

**Stan na 28.12:** punkty 1–3 z listy poniżej są zrobione (w tabelach oznaczone ✔). Przy okazji reguły, których pilnował
tylko interfejs, przeszły do gry, a obsługa formatów zapisu 1–3 została usunięta.

## Kolejność, którą proponuję

1. ✔ **Odciąć logikę od polskich napisów** (mała) – bez tego wersja angielska będzie źle działać.
2. ✔ **Test na zapisie z połowy gry** (mała) – siatka bezpieczeństwa przed każdą przeróbką zapisu.
3. ✔ **Cofanie po restarcie serwera** i **wycofanie przerwanej akcji** (mała–średnia) – niezależne od reszty.
4. Tłumaczenia: wybór języka, słowniczek, karty, panele (duża).
5. ✔ Bot: reguły i pytania w silniku, ruchy, sterowanie (duża). Kopia do przeszukiwania na razie niepotrzebna.

## 1. Porządki i ryzyka

| Co | Po co | Praca |
| --- | --- | --- |
| ✔ Akcja przerwana wyjątkiem zostaje zrobiona w połowie (`Keep`/`Act` w `GameState.Turns.cs`), a następna zmiana to zapisuje. Przywrócić stan sprzed akcji i dodać `ErrorBoundary`. | partia nie psuje się po cichu | mała |
| ✔ Kroki cofania są tylko w pamięci: giną po restarcie serwera, ponownym wczytaniu i „Zapisz jako” (szczegóły w części 4). | mniej poprawek w Administracji | mała–średnia |
| ✔ W testach nie ma zapisu z połowy bogatej gry. Zmiana nazwy właściwości w `TurnState` po cichu gubi dane, a zmiana nazwy wartości enum odrzuca cały zapis. | bezpieczne przeróbki | mała |
| `TurnPanel` przy każdym odświeżeniu liczy, które z 6 akcji są możliwe (Ruch sprawdza każde pole z każdym), także przy przeciąganiu jednostek; `HistoryPanel` czyta talie z dysku dla nazw kart. Zapamiętać do następnej zmiany. | płynność w dużej grze (nie mierzone) | mała |
| ✔ „Na co czeka stół” sprawdzane jest w kilku miejscach osobno (`CanEndTurn`, `CheckAct`, `HasTimeFor`, `IsBusy`, dwie drabinki w `ActionFlow.Board.cs`). Jest jedno miejsce: `GameState.Pending.cs`. | mniej błędów przy nowych kartach; potrzebne też botowi | średnia |
| Dwie karty przeglądarki dzielą jeden `GameState` bez blokady; z włączonym tempem IBO w obu każda robi jego kroki (tempo bota należy do partii i kroków nie mnoży). | rzadki przypadek | średnia |
| `TurnState` miesza stan całej gry ze stanem tury, zerowanym ręcznie. | zapomniana flaga przecieka do następnej tury | średnia–duża |
| `BattlePanel`, `SetupPanel` i `Home` mają po ponad 600 linii. | wygoda | średnia |
| ✔ Obsługa formatów zapisu 1–3. | usunięta | mała |
| Nieużywana stała `ScaleBonusCulture` (`GameState.Ibo.cs:16`). | | drobiazg |

Czego nie warto robić: porządkować CSS (prawie bez powtórzeń) ani dzielić `GameState` na klasy – `Pending` i rozdział
`TurnState` dają więcej za mniej.

## 2. Przed tłumaczeniami

Historia jest już zapisywana jako kody, więc stare wpisy przetłumaczą się same, poza nazwami zapisanymi w nich jako
tekst (miasta, karty).

Ile jest tekstu (szacunki z wyszukiwania): `LogPolish` ok. 430 wariantów, `Labels` ok. 220 linii, `Civilizations` ok.
300 linii, panele ok. 500 linii w 42 plikach, talie 318 różnych tekstów, do tego `Gists` i `IboBoards`.

**Blokery – logika czytała polski tekst (✔ usunięte):**

- karta Wydarzenia jest wiązana z linią historii przez szukanie `*nazwa*` w polskim zdaniu (`GameState.Turns.cs:351`,
  `GameState.Cards.cs:220–241`, `HistoryPanel.razor`);
- symbole Wydarzeń to polskie zdania używane jak klucze (`Cards.cs:201–205`);
- `CardMarkup.cs` rozpoznaje warunki i akcje na kartach po polskich zwrotach;
- przywódca bywa szukany po polskiej nazwie (`GameState.Events.cs:645`), a nazwy zapisują się w `Chore`, `Trophy`
  i pytaniach IBO.

**Jak tłumaczyć:** nie `resx`, tylko jak dziś – typowane tabele w C# (`Labels`, `LogPolish` i angielskie odpowiedniki
za tą samą fasadą), w Razorze pomocnik `T("Zakończ turę", "End turn")`, a karty jako nakładka po `id` (same nazwy
i teksty, mechanika zostaje w jednym miejscu). Domyślnie polski, żeby testy nie zależały od ustawień komputera. Język
musi być osobny dla każdej karty przeglądarki – trzeba to sprawdzić przy odświeżaniu wywołanym przez inną kartę.

**Przed tłumaczeniem, po kolei:** blokery → jedno miejsce wyboru języka (razem z tabelami `static readonly`, które
zamroziłyby język) → słowniczek pojęć → odmiany i liczby mnogie w jednym miejscu.

## 3. Bot

Jest (grudzień 2026). Co go tworzy:

- `BotMoves.For` – wszystkie ruchy, jakie bot może w tej chwili zrobić albo odpowiedzieć; reguły i tak sprawdza gra
  przy wykonaniu (metoda zwraca `false` i niczego nie zmienia).
- `GameState.BotDue` – czy i który bot ma teraz coś zrobić, także w cudzej turze; `Bot.Step` wykonuje jeden ruch.
- `HeuristicBrain` – wycenia każdy ruch w punktach: co daje teraz i do końca gry, mniej to, co kosztuje, liczone w
  akcjach (rady ze `Strategy.md`), i o ile akcji przybliża do celu z własnej karty albo do cudu. Pliki:
  `Values` (zwykłe ruchy i straty), `War` (marsze, bitwy, odsłonięte miasta), `Rivals` (komu odbieranie punktów waży
  najwięcej), `Goals`, `View`, `Answers`; szanse bitwy liczy dokładnie `BattleOdds`. Nie przeszukuje i nie kopiuje
  stanu, więc nie ma jak podejrzeć zakrytych kart ani terenu.
- Pomiar (29.12.2026): przeciw wersji bez wyceny celów i cudów bot wygrał 97 ze 160 partii dwuosobowych (przegrał 53),
  spełniał prawie trzy razy więcej celów i stawiał cuda, których tamta nie budowała.
- Pomiar po przeróbce zwykłych ruchów (rozbudowa, Osadnicy osobno, odkrywanie, bitwy, niszczenie): przeciw wersji z
  samą wyceną celów wygrał 87% i 86% partii dwuosobowych (dwa zestawy po 160), 73% trzyosobowych i 66%
  czteroosobowych (równa gra to 50, 33 i 25%). W I Wieku stawia średnio 0,8–1,2 budynku (tamta 0,05–0,3).
  Najwięcej daje samo odkrywanie: z premią obniżoną do 40% wygrywał już tylko 74%.
- Pilnowanie pól dla największego miasta nie zmienia wyniku: bez niego, z wagą małą i z pełną wygrywał po 320 partii
  87, 85 i 86% (różnice w granicach przypadku). Waży teraz bardzo mało.
- Pomiar po zasadach o nastroju, dwóch głównych miastach i Barbarzyńcach (przeciw wersji sprzed nich, po 160 partii):
  wygrywa 44 i 50% dwuosobowych, 30% trzyosobowych i 28% czteroosobowych (równa gra to 50, 33 i 25%), czyli nie
  jest silniejszy, a na dwóch graczy bywa trochę słabszy. Za to robi to, czego chciał gracz: nastrój miast spada mu
  1,4 raza na partię zamiast 3,2, z dwóch największych miast zadowolonych ma średnio 1,3 zamiast 0,3–0,4, a
  Barbarzyńcy zabierają mu 0,23 miasta zamiast 0,6–0,8. Te liczby zebrano przed ostatnim zawężeniem wyjątku
  obronnego i przed rezerwą żetonów nastroju.
- Bez zakazu drugiej aktywacji nowe wagi są dużo gorsze (25% wygranych), a z dawnymi wagami i samym zakazem gra
  jest równa (49%). Każda z nowych wag wyłączona osobno zmienia wynik w granicach przypadku.
- Wagi (`PerPoint`, `PerAction`, `Later`, `YieldPerTurn` i inne na początku `Values`) są dobrane pomiarami przeciw
  poprzedniej wersji bota; po zmianie wyceny warto je zmierzyć od nowa.
- `BotPlay` – tempo i sterownik po stronie serwera, wspólne dla wszystkich kart przeglądarki.
- Test: całe partie botów losowych i ważących ruchy, z kontrolą niezmienników i zapisu–wczytania; bot ważący ruchy ma
  wygrywać z losowym. Wycenę celów sprawdzają osobne testy.

**Co można dodać później:**

- Płytkie przeszukiwanie własnej tury. Potrzebuje kopii stanu bez prawdziwej talii i cudzych rąk, z potasowaną na nowo
  talią i własną kostką (pomiary w części 4).
- Plany pod cele bitewne i pozycyjne (te bot spełnia dziś tylko przy okazji).
- Osobna wycena tego, co dają poszczególne cuda po postawieniu (dziś jeden ryczałt dla wszystkich).
- Handel: bot sam niczego nie proponuje.
- Nastrój i obrona: dobrać na nowo wagi (udział zadowolenia `CoreShare`, obrona `Covered`), razem kosztują
  kilka punktów procentowych wygranych.
- Dwóch obrońców w małym mieście: pierwszy z nich nie usprawiedliwia drugiej aktywacji, bo sam miasta nie utrzyma.
- Drugie aktywacje, które zostały (ok. 0,6 na gracza w partii, głównie werbunek): sprawdzić, ile z nich obniża nastrój
  i czy są naprawdę obronne.
- Żetony nastroju: sprawdzić w grze, czy boty nie wydają ich nadal na Osadników (Higiena) zamiast na miasta.

## 4. Zapis stanu gry

**Wniosek: pod bota w wariancie „heurystyki + przeszukanie własnej tury” nie trzeba go przebudowywać.** Wystarczy
kopiować stan bez historii i bez zapamiętywania kroków do cofnięcia.

### Jak jest

- `GameSave.Serialize` pisze JSON z kilkunastu pól stołu (mapa, gracze, zasoby, Rozwinięcia, warianty, IBO) i całego
  `TurnState` – ten ostatni wprost, bez ręcznego mapowania.
- Ten sam zapis służy do pliku, do „Zapisz jako” i do cofania: każda akcja trzyma stan sprzed niej bez historii
  (do 50 kroków, także w pliku `.undo` obok partii), a „Cofnij” wczytuje go od nowa.
- Nowa rzecz w turze to jedna właściwość w `TurnState`. Nowa rzecz poza turą to cztery miejsca: pole, `SaveData`,
  `Restore…` i `CopyFrom`. To już jest dość proste.

### Ile kosztuje kopia (Release, ten komputer, wartości przybliżone)

| Partia | Historia | Zapis | Kopia z historią | Kopia bez historii |
| --- | --- | --- | --- | --- |
| świeża, 4 kolory | 13 linii | 22 KB | 2–5 ms | 1,2 ms |
| Wiek III | 142 linie | 43 KB | 3,3 ms | 1,2 ms |
| skończona, 6 Wieków | 466 linii | 122 KB | 6,8 ms | 1,4 ms |

W długiej grze historia to prawie 90% zapisu. Próbna głęboka kopia w pamięci (przez refleksję) wyszła w podobnym czasie
co kopia przez zapis bez historii, więc ręczne `Clone()` nic by dziś nie dało, a trzeba by go pilnować przy każdej
nowej właściwości.

### Co to znaczy dla bota

Przy przeszukaniu własnej tury to rząd 1000–3000 pozycji (założenie), czyli ok. 1,5–4 s na turę przy kopii bez historii
i 7–20 s z historią. Potrzeba kilkudziesięciu linii:

1. `Fork()` w silniku: kopia bez historii i z wyłączonym zapamiętywaniem kroków – inaczej każdy ruch próbny serializuje
   stan jeszcze raz.
2. Kopia nie dostaje talii, więc nie podejrzy kolejności kart. Teren zakrytych pól na ręcznie narysowanych mapach jest
   jednak w zapisie – trzeba go w kopii zamazać.

Ręczne klonowanie albo niezmienny stan miałyby sens dopiero przy MCTS z dziesiątkami tysięcy rozegrań na ruch.

### ✔ Uproszczenie, które opłaca się także bez bota (zrobione)

Krok cofania bez historii to ok. 15 KB zamiast 120 KB, więc 50 kroków można zapisywać obok partii i **cofać także po
restarcie serwera**. Krok pamiętałby długość historii i ewentualnie jedną poprawioną linię (`Amend` dopisuje do
starszych wpisów, więc samo ucięcie nie wystarczy).

## 5. Przegląd z 31.12.2026

Przejrzany cały kod, ze szczególną uwagą na nowe boty, grę do 8 graczy, scenariusze i BotArena. Znalezione błędy są
poprawione, a porządki zrobione bez wydzielania wspólnych części botów (klasyczny, nowy i planujący grają dokładnie tak
jak przedtem – sprawdzone na 36 partiach z ustalonymi ziarnami). Poniżej to, czego świadomie nie ruszono.

### Rozstrzygnięte 31.12 i wdrożone

- Układ standardowy i scenariusz ustawiają kolejność tur po kole planszy; na mapie zmienionej ręcznie nie trzeba.
- IBO w scenariuszu zachowuje startowe rozwinięcia (bez zmian).
- **Od nowa** po scenariuszu układa ten sam scenariusz.
- Zaatakowany IBO dostaje 2 Kultury od Wielkiego Dyplomaty (jak w instrukcji).
- Atak na samego Osadnika też odrzuca Wielkiego Dyplomatę (bez zmian).
- Fortel IBO działa także na karty używane w innych akcjach: akcja bez efektu karty. Aplikacja nie wykonuje wtedy
  akcji i nie pobiera kosztu, a gracz robi ją od nowa bez karty; anulowanej nie da się użyć przed następną akcją.
  Karta, która sama daje Rozwinięcie, przepada razem z akcją, jak zagrana przyciskiem. Fortel gracza przeciw karcie
  IBO bez zmian (IBO zachowuje swoją, jak w instrukcji).
- Przy Hegemonii gracz wybiera, kto schodzi ze statku.

### Do rozstrzygnięcia

| Sprawa | Co jest dziś | Wątpliwość |
| --- | --- | --- |
| Armie w scenariuszach | Grecja i Aztekowie: 4 piechoty; Egipt: 2 piechoty i 2 konnicy; Hunowie: 1 piechota i 3 konnicy | wg [zasad scenariuszy](src/CoC.Shared/Game/Scenarios.md) różnić mają tylko statek i słoń – czy to celowe? |

### Bot strategiczny: zasady gracza (31.12)

Pięć zasad (opis w README) jest w `HeuristicBrain4.Rules.cs`. Wagi (`EconomyWeight`, `MarginWeight`, `AttackShort`,
`ExploreWeight`, `ChooserWeight`) dobrane na oko, nie strojone. Pomiar przeciw poprzedniej wersji (60 partii
dwuosobowych): 29,5 wygranych, różnica +0,7 ±2,4 PZ – siła bez wyraźnej zmiany. Na tych samych 144 turach bot liczy
średnio o 2% dłużej; w partiach areny ruch trwał średnio 275 ms wobec 235 ms i częściej dobijał do limitu 4 s (105
wobec 55 z ok. 8000 ruchów, przy 8 partiach naraz). Pomysły i rzeczy niesprawdzone:

- Planowanie obcina wartość ruchu losowego do 2 PZ (`Math.Min(score, 2)`), więc pewny, bardzo dobry atak bywa odłożony
  na rzecz taniej akcji (w położeniu testowym 3 Piechoty obok miasta z 1 wolały osadę i Magazyny).
- Zapas obrony liczy tylko miasta i wojsko na lądzie: bez desantu ze statków i bez Osadników w polu.
- „Nowy kafel” to ląd spoza kafli startowych – bez względu na to, który gracz go odkrył.
- Warunek „gram ostatni, żeby mieć 6 akcji” jest prosty: trzy Rozwinięcia, przewaga 2 żetonów i 5 Kultury albo armia
  w zasięgu cudzego miasta. Nie sprawdzony w całych partiach.

### Znane, mniej ważne

- `BattleOdds` (szanse liczone przez boty) pomija przerzut twarzy przywódcy, więc armie z przywódcą są trochę
  niedoszacowane.
- Surowiec, który zabierają Maruderzy, można wydać, zanim się go wskaże.
- `ActionFlow` ma kilka polskich napisów poza tabelami – do zrobienia przy tłumaczeniu.

### Bot mistrzowski i gry botów z IBO (31.12)

Pomiar przeciw klasycznemu (dwa zestawy po 96 par, 192 partie każdy): mistrzowski +6,4 i +5,8 PZ (76 i 72%
wygranych), strategiczny na tych samych ziarnach +5,0 i +5,2 PZ (72 i 74%). Przeciw strategicznemu w bezpośrednich
grach tego z początku prac nie mierzono ponownie.

- **Burzenie miast** za złoto w Fazie Podsumowania: waga zagrożonego miasta (brakujący obrońcy) była większa niż
  miasto, więc bot wolał je zburzyć niż bronić. Po zakazie wzrosło z ok. 3,8 do 4,2 miasta i o ok. 1 PZ na partię.

Gracz zestawił gry botów z normalnym IBO (bez cywilizacji) ze swoją partią z trudnym: 24,5–31 PZ wobec 58,5, cele
1,5–3,5 wobec 8, cuda 0–0,5 wobec 2, miasta 3–4 wobec 7, rozwinięcia 17–19 wobec 29, wpływ kulturowy 6,5–10 akcji
wobec 1. Przyczyny znalezione w kodzie i na próbach:

- **Cele płacone surowcami były odrzucane** (strategiczny i mistrzowski): wycena celu spełnionego i trzymanego w
  ręku (waga celu 1,4–1,7 i karty 0,5) przewyższała 2 PZ za wykonanie pomniejszone o zapłatę. W mistrzowskim
  poprawione; klasyczny, nowy i planujący płacą. Strategicznego nie zmieniano.
- **Cuda:** 17 surowców w liniowej wycenie (ok. 5,6) to więcej niż 4 PZ, więc bot nie miał po co ich zbierać ani
  cudu stawiać. Mistrzowski ma teraz osobną wagę za postawiony cud, ale do zebrania wszystkiego rzadko dochodzi –
  potrzebny byłby plan na kilka tur.
- **Miasta:** za mało i za małe, więc też mały zbiór na akcję. Założenie miasta dalej niż o pole to 3–4 akcje, a plan
  bota kończy się na turze; osadnik w drodze jest za tani w ocenie, żeby go werbować.
- **Wpływ kulturowy:** próba to rzut kością, liczony średnią; bot sięga po niego, gdy nic pewnego nie jest warte
  więcej. Do sprawdzenia, czy przy zerowym zbiorze nie lepiej ruszyć z osadnikiem.
- **Bitwy i Barbarzyńcy:** cel widać tylko z pola obok i atak wymaga przewagi, więc bot rzadko tam dochodzi (człowiek
  13 bitew z Barbarzyńcami, boty 0,5–1,5).
- **Demokracja i Targowisko:** nie wynikają z niczego, co bot wycenia w przód.

**Plan na dwie tury (1.01).** Spróbowano planu z rachunkiem akcji (tej i następnej tury) w ocenie stołu oraz
rozgrywania drugiej tury dla najlepszych planów (`Rollouts`). Różnice w PZ na partię:

| Wariant | przeciw mistrzowskiemu bez planów | przeciw klasycznemu (ziarna 7000 / 9000) |
|---|---|---|
| bez planów | – | +6,39 / +5,78 |
| miasto dla osadnika | −1,3 ± 1,4 | nie mierzono |
| cel | 0,0 ± 1,2 | nie mierzono |
| cud i cel (waga cudu 1,5) | +0,1 ± 0,9 | +5,24 / +5,62 |
| **cud (waga 0,5)** | nie mierzono | **+6,53 / +5,93** |
| druga tura rozgrywana | od −0,6 do +1,4, każde w granicy błędu | +4,20 / +5,80 (z celem i cudem) |

Włączony jest tylko plan cudu: wynik taki sam jak bez niego, a cudów wyraźnie więcej (26 i 19 na 192 partie, przy
ok. 8 poprzednio; klasyczny 44 i 39). Plan miasta i celu oraz dobór układów ruchów do drugiej tury są na gałęzi
`feature/two-turns` (commit 023a9fb); druga tura zostaje wyłączona także dlatego, że wydłużała namysł o ok. 1/6.

Czego plany nie poprawiły: **cel „Rządy”** klasyczny spełnia ok. 40 razy na 192 partie, mistrzowski 2–5 razy, podobnie
„Flota” i cele surowcowe („Rudę!”, „Pomysły!”). Całej grupy rządów nie widać z dwóch tur – potrzebna byłaby osobna
wartość za kolejne rozwinięcia tej grupy, gdy cel jest w ręku.

Pomysły, w kolejności spodziewanego zysku:

- wartość rozwinięć i surowców zależna od celu w ręku (Rządy, Flota, cele płacone), bez limitu dwóch tur;
- wartość surowców malejąca z zapasem i zależna od tego, na co są potrzebne (cud, cel);
- celowanie w Barbarzyńców o kilka pól.

### Dwa boty (1.01)

Boty nowy, planujący i strategiczny usunięto: grały podobnie do pozostałych i żaden nie był potrzebny. Nowy wygrywał
z klasycznym 60% partii (+1,0 PZ, 96 partii), strategiczny ok. 73% (+5 PZ), tyle co mistrzowski lub mniej (w
bezpośrednich grach mistrzowski wygrał 53%, +1,6 PZ, w granicy błędu). Zostały **szybki** (dawny klasyczny,
`QuickBrain`) i **myślący** (dawny mistrzowski, `ThinkingBrain`). Wyżej nazwy są takie, jak w chwili pisania. Kod
usuniętych jest w historii gita.

Znane w botach, które zostały:

- Myślący nie idzie osadnikiem odkryć kafla obok, choć strategiczny to robił: w takiej turze bierze rozwinięcia (test
  w `BotRulesTests` jest pominięty).
- Szybki czyta teren zakrytych pól na ręcznie narysowanych mapach.
- W kopii stołu myślącego rywale „trzymają” także spełnione już cele, co może zawyżać ich wagę (do sprawdzenia).

### Wycena celów i rozwinięć w myślącym (1.01)

Różnice w PZ na partię przeciw myślącemu 5.0 (po 96 partii; żadna nie wychodzi poza błąd, ok. ±1,2–1,9):

| Wariant | PZ | wygrane |
|---|---|---|
| im bliżej celu, tym cenniej (bliskość w kwadracie) | −0,3 i −0,4 | 52% |
| wszystkie rozwinięcia warte 1,6 raza więcej | +1,0 i +0,8 | 55% i 51% |
| rozwinięcia otwierające drogę do celu | +0,6 | 55% |
| dwa ostatnie razem | −0,3 | 48% |

Włączone są tylko rozwinięcia otwierające drogę do celu (wersja 5.1.0): przy celach o budynkach, statkach, słoniach,
jeździe i formie rządów bot nie widział wcześniej żadnego postępu. Wagi rozwinięć zostały bez zmian.

Nadal nie działa cel „Rządy” (0–2 razy na 96 partii): dwa rozwinięcia wstępne i cztery z grupy to za daleko na plan
jednej tury.

### Miasta w myślącym (1.01)

Myślący nie zakładał trzeciego miasta, choć mógł: dwaj osadnicy liczyli sobie to samo jedyne dobre miejsce (po
założeniu obie wartości znikały), a miasto było warte mniej niż darmowe rozwinięcie po Matematyce. Teraz miejsce liczy
się dla jednego osadnika, a wagi miast są 2,5 raza większe (wersja 5.2.0).

| Przeciw myślącemu 5.1 (96 partii) | PZ na partię (przedział 95%) | wygrane | miasta (było 3,7) |
|---|---|---|---|
| miejsce liczone raz, wagi miast × 1,7 | +1,7 (od +0,1 do +3,3) | 57% | 3,9 |
| miejsce liczone raz, wagi miast × 2,5 (włączone) | +1,6 (od +0,3 do +2,9) | 59% | 4,1 |

W przeciwieństwie do wyceny celów ten zysk wychodzi poza błąd pomiaru. Miast nadal jest dużo mniej niż u człowieka
w porównaniu z IBO (ok. 7).
