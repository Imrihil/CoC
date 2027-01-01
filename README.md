# Clash of Cultures – plansza

Cyfrowy stół do gry w Clash of Cultures: mapa z heksów, pionki i prowadzenie rozgrywki – tury, koszty akcji, walka
i historia. Karty akcji, celów i cudów dobiera z talii, a te, których skutki zna, pozwala zagrać ([Karty](#karty)).

## Uruchomienie

Wymagane: .NET SDK 10 lub nowszy (z runtime ASP.NET Core 10).

Z wiersza poleceń, w katalogu repozytorium:

```powershell
dotnet run --project src/CoC.Web
```

Następnie otwórz <http://localhost:5292>.

W Visual Studio: otwórz `CoC.sln`, ustaw `CoC.Web` jako projekt startowy i naciśnij F5.

Testy:

```powershell
dotnet test
```

### Wersja w przeglądarce

Ta sama gra działa też w całości w przeglądarce (Blazor WebAssembly), bez serwera:

```powershell
dotnet run --project src/CoC.WebAssembly
```

Następnie otwórz <http://localhost:5293>. Różni ją to, gdzie leżą zapisy ([Zapis gry](#zapis-gry)), i szybkość
botów: przeglądarka liczy na jednym wątku i kilka razy wolniej niż serwer, więc ruch potrafi trwać sekundy
(strona w tym czasie działa).
Jak ją wystawić w sieci, opisuje [Publikacja na GitHub Pages](#publikacja-na-github-pages). Tylko w niej można grać
we dwóch na dwóch urządzeniach: [Gra we dwóch przez Google Drive](#gra-we-dwóch-przez-google-drive).

## Jak grać

W górnym pasku obok tytułu stoi nazwa otwartej rozgrywki, a po prawej, po kolei:

- **Powiększenie** mapy – w wąskim oknie zostaje z niego lupka, pod którą po kliknięciu rozwija się suwak,
- **Administracja**, a gdy już w niej jesteś – **Gra** (dopóki mapa nie jest zatwierdzona, przycisk jest szary),
- **PL / EN** – język ([Język](#język)),
- **Nowa gra** i **Wczytaj** ([Zapis gry](#zapis-gry)).

W najwęższym oknie przyciski zostają z samymi ikonami; nazwy są w dymkach. Na ekranie dotykowym dymek pokazuje
przytrzymanie palcem, a puszczenie go wtedy niczego nie naciska. Ustawione powiększenie pamięta przeglądarka. F5
i Ctrl+R nie przeładowują strony, a na telefonie nie robi tego też przeciągnięcie w dół, żeby nie stracić przypadkiem
w połowie składanej akcji (celowo: Ctrl+F5 albo Ctrl+Shift+R). Rozgrywka ma dwa etapy:

1. **Mapa.** Nowa rozgrywka zaczyna od standardowego układu dla 4 graczy (szerokość 9, wysokość 11): w rogach
   kafle startowe z polami startowymi na równinie, pomiędzy nimi 56 pól o nieznanym terenie, losowanym przy odkryciu.

   Na górze sekcji **Teren** są działania na całej mapie:

   - **2**–**4** układają standardową mapę dla tylu graczy, z nieznanym terenem poza kaflami startowymi;
     **▼** w miejscu piątki rozwija układy dla **5**–**8** graczy (i kolory graczy 5–8 w sekcji poniżej),
     a **▲** na końcu je zwija. Układy dla 2, 3 i 4 graczy są z instrukcji (8×7, 10×10 i 9×11); dla 5–8,
     których instrukcja nie ma, plansza jest okrągła (11×12, 13×13, 14×14 i 13×15), a pola startowe stoją
     na wierzchołkach regularnej gwiazdy o tylu ramionach, ilu jest graczy, tak równo, jak pozwala siatka
     heksów (dla 6 dokładnie co 60°, za to bez pola w samym środku). Sąsiednie pola startowe dzielą równo
     4 puste pola, a w ciaśniejszym układzie dla 8 graczy 3 puste pola. Dla 5, 7 i 8 graczy na środku
     planszy leżą dwa połączone kafle samego morza, odkryte od początku gry; morze nigdzie nie styka się
     z kaflem startowym, więc nie łączy stolic żadnych dwóch graczy. Morze nie liczy się do kafli
     na gracza, więc lądowych przypada 20 (4 na gracza), 29 (ok. 4,1 na gracza) i 32 (4 na gracza).
     O potwierdzenie pytają tylko
     wtedy, gdy kształt mapy albo pola startowe są inne niż w układach standardowych (sam teren się nie liczy),
   - po rozwinięciu **▼** pod układami standardowymi jest rząd **scenariuszy**, od najmniejszego stołu:
     **Ameryka** (3 graczy: Wikingowie, Aztekowie i Majowie), **Mezopotamia** (4: Fenicjanie, Babilończycy,
     Persja i Egipt), **Azja** (5: Persja, Hunowie, Indie, Chiny i Japonia) i **Basen Morza Śródziemnego**
     (6: Celtowie, Rzym, Grecja, Fenicjanie, Egipt i Kartagina). Mapa scenariusza jest realistyczna, cały jej teren jest ustalony
     z góry, rzeki i morza krawędziowe są wodą do transportu wojsk, a mapa jest odkryta od początku gry –
     nic nie jest losowane przy odkryciu. Cywilizacje są wybrane (można je zmienić pod kolorem gracza),
     a każdy gracz zaczyna równo: szczęśliwa stolica rozmiaru 3 (osada, forteca i port, targowisko albo
     akademia), 6 rozwinięć (Uprawy i Górnictwo oraz cztery z planszetki cywilizacji), 4 jednostki wojska
     i osadnik, bez drugiego miasta – mniej więcej tyle, ile ma się na początku III wieku po spokojnym
     rozwoju. Za startowe rozwinięcia dostaje się to, co przy ich zdobyciu (Pismo – kartę akcji i celu,
     Inżynieria – kartę cudu), a w skróconej grze startuje się z dwoma Osadnikami. Mapę scenariusza można dalej
     edytować ręcznie (pola bez terenu odkrywają się jak na zwykłej mapie); scenariusz i pakiety startowe
     zostają, aż zastąpi je układ standardowy albo pusta mapa. Zapis gry pamięta scenariusz,
   - Kafel startowy ma równinę, z której się zaczyna, góry, las i pustkowie z tyłu. Pięć cywilizacji ma własne,
     jak na planszetkach: Kartagina, Fenicjanie i Wikingowie – morze zamiast pustkowia, Majowie – drugie góry zamiast
     pustkowia, Egipt – pustkowie zamiast lasu (po wybraniu cywilizacji, a przy losowaniu – od zatwierdzenia mapy),
   - **Teren nieznany** zabiera teren wszystkim polom poza kaflami startowymi, polami startowymi i morzem –
     zostanie wylosowany dopiero przy odkryciu,
   - **Podziel na kafle** rozdziela narysowaną mapę na kafle po 4 pola. Podczas rysowania podział nie jest liczony,
     a układy standardowe mają go od razu (przycisk jest wtedy wygaszony),
   - **Wyczyść mapę** usuwa wszystkie pola – zostaje stara, postrzępiona mapa z różą wiatrów do rysowania od zera.

   Teren można też poprawiać ręcznie: wybierz go i klikaj (albo maluj, trzymając przycisk myszy): woda, równina,
   las, góry, pustkowie; **Nieznany** (domyślny pędzel) zostawia pole do wylosowania, a **Brak pola** je usuwa.
   Rozmiar mapy to od 3 do 40.

   Wszystko, co się na tym etapie naciska, to kafle, jak w grze. Szerokość i wysokość wpisuje się prosto w ich
   kafle.

   **Obrót:** kafle **W lewo** i **W prawo** obok nich obracają mapę o 90°; obrót zostaje w rozgrywce
   i w zapisie. Po obrocie na bok pola leżą płaskim bokiem do góry (układy standardowe obrócone w prawo wyglądają
   jak w instrukcji). Obraca się tylko położenie pól: nastrój jest zawsze na górze pola, osadnicy po lewej, a
   wojsko po prawej.

   **Gracze i pola startowe:** wybierz kolor i klikaj pola lądu, na których zaczyna (kliknięcie jego pola je
   zdejmuje; na jednym polu startuje jeden gracz). Gra ten, kto ma na mapie pole startowe – od 2 do 8 kolorów,
   po zatwierdzeniu mapy już bez zmian. Widać cztery pierwsze kolory; piąty i dalsze pojawiają się po
   rozwinięciu **▼** przy układach standardowych. Kolory stoją w kolejności tur (od lewej, po cztery w rzędzie);
   przeciągnięcie jednego na drugi ją zmienia. Ułożenie stołu standardowego albo scenariusza samo ustawia ją
   zgodnie z ruchem wskazówek zegara, jak każe instrukcja (zaczyna ten, kto był pierwszy z grających); na mapie
   narysowanej albo zmienionej ręcznie zostaje ta, którą ustawisz. Gracz może mieć kilka pól startowych, więc i
   kilka osad na początku – do 7,
   tyle jest w pudełku. Na każdym polu startowym stoi to samo: **Osada**, **Osadnik** albo **Oba** (domyślnie),
   a do tego wojsko: piechota, konnica i słonie (razem najwyżej 4, domyślnie 0). Przy ograniczonych elementach
   jednostki trafiają na pola w kolejności ich wskazywania, dopóki są w pudełku: osadnika, konia i słonia dostają
   najwyżej pierwsze 4 pola. Bez osady każde pole
   potrzebuje osadnika, więc pól jest wtedy najwyżej 4. Dopóki pól nie mają co
   najmniej dwa kolory, mapy nie da się zatwierdzić. **Zatwierdź mapę** stoi przy dolnej krawędzi panelu i nie
   odjeżdża z ustawieniami.

   **Warianty** (strona 35 instrukcji), każdy domyślnie wyłączony:

   | Wariant | Co robi w aplikacji |
   | --- | --- |
   | Wydarzenia: **Sam znak** (Brak Wydarzeń) | karta się dobiera, ale liczy się tylko znak w jej rogu |
   | Wydarzenia: **Do wyboru** (Opcjonalne) | zanim karta zostanie dobrana, gracz mówi, czy rozpatrzy ją całą, czy sam znak |
   | **4 Wieki** (Skrócona gra) | na start osadnik więcej; w Podsumowaniu wszyscy biorą darmowe rozwinięcie, potem drugie (z kostką z zapasu, nie z toru wydarzeń) |
   | **Rzut** (Rzut na Zakończenie) | do 7 wieków; na początku pięciu ostatnich rund aplikacja rzuca za Pierwszego Gracza: VI wiek – 6 i 5–6 (rundy 2 i 3), VII – 4–6, 3–6, 2–6 |
   | **Cud** (Cudowne Zakończenie) | do 7 wieków; cud wzniesiony od 2. rundy VI wieku kończy grę razem z tą rundą |
   | **Losowi przywódcy** | przywódcę przy werbunku losuje aplikacja; bez tego gracz wybiera go sam |
   | **Wspólne Cuda** | dobrane karty cudów leżą odkryte na stole i wznieść je może każdy; z IBO zawsze włączone, bez możliwości zmiany |
   | **Historia Alternatywna** | każdy gracz dostaje 3 przywódców z potasowanej talii wszystkich |

   Przy zmiennym końcu gra kończy się Podsumowaniem z samymi Celami; rundy, w których może się skończyć, są na torze
   czasu czerwone. Rozgrywki zapisane przed wariantami mają włączonych Losowych przywódców.

2. **Gra** ([Rozgrywka](#rozgrywka)) – po zatwierdzeniu mapy i przy otwarciu rozpoczętej rozgrywki. Przycisk
   **Administracja** w górnym pasku włącza ręczne poprawki na stole, gdyby logika gry coś zrobiła źle, a **Gra** wraca do
   rozgrywki.

   **Administracja.** Terenu nie da się już zmienić. Plansza przycina się do pól: znikają puste wiersze i kolumny
   dookoła (przerwy w środku mapy zostają). Odkryte są tylko kafle startowe (i te, na których coś stoi), resztę
   zakrywa mgła – widać przez nią mapę i zarys pól. Kliknięcie zakrytego pola odkrywa cały kafel, a przeciągnięcie
   rozpoczęte na zakrytym polu – wszystkie, przez które przechodzi. Kliknij pole i ustawiaj elementy w panelu
   z lewej: liczniki i kafle pokazują, co na nim stoi. Pod nazwą pola, w jednym rzędzie z przyciskiem jałowej ziemi,
   stoi jeden przycisk porządkujący: **Wyczyść pole**, gdy coś na polu stoi, a na pustym – **Ukryj pole**, którym można
   znów zakryć kafel odkryty przez pomyłkę, dopóki nic na nim nie stoi (wylosowany kafel wraca do pudełka, a teren
   wylosuje się od nowa przy następnym odkryciu; teren namalowany ręcznie na Mapie zostaje).

   **Cofnij ostatnią akcję** (pod nazwą pola) cofa w Administracji krok po kroku także to, czego gracz już cofnąć nie
   może: po rzucie kością, dobranej karcie czy odkrytym polu. Karty wracają tam, gdzie leżały, a pod przyciskiem
   stoi pierwsza linia historii, która zniknie. Cofnięcie zabiera też późniejsze ręczne poprawki, a po ponownym
   uruchomieniu aplikacji historia cofania jest pusta.

   Kliknięcie pola przełącza aktywny kolor na właściciela osady, bez osady – na gracza, którego elementy tam
   stoją, a na pustym polu – na barbarzyńców. Przeciągnięcie z pola na pole wybiera to, na którym puścisz
   przycisk, i zostawia kolor pola, z którego ruszyło: tak dostawisz coś swojego na puste albo cudze pole.
   W trakcie przeciągania widać strzałkę w tym kolorze, od pola startowego do pola pod kursorem.
   Kolor można też zawsze zmienić zakładkami na pasku pod mapą.

Kolory: niebieski, czerwony, fioletowy, żółty, zielony, pomarańczowy, różowy i turkusowy (gracze biorący udział) oraz szary (barbarzyńcy, są zawsze).

| Rodzaj | Elementy |
| --- | --- |
| Miasto | osada, port, świątynia, forteca, akademia, obelisk, targowisko, obserwatorium |
| Cuda świata | arena, mauzoleum, ogrody, piramida, biblioteka, posąg, latarnia, mur |
| Jednostki | osadnik, piechota, słoń, kawaleria, przywódca, statek |
| Żetony | nastrój (zadowolony, neutralny, rozgniewany), jałowa ziemia |

Na planszy osada stoi na środku pola, a budynki i cuda otaczają ją jak ćwiartki tortu: budynki w kolejności
budowania, od prawej górnej, zgodnie z ruchem wskazówek zegara, a cuda (większe ćwiartki w złotej obwódce) od końca,
pierwszy od lewej górnej. Ikony w panelach mają te same kształty. Nastrój to maska teatralna na tarczy nad miastem: żółta roześmiana albo czerwona
rozgniewana. Statki (prostokąty z zaokrąglonymi bokami) są na środku, osadnicy (łuki:
pagony z okrągłą górą) wzdłuż lewej i lewej dolnej krawędzi, a jednostki wojskowe (pagony) wzdłuż prawej
i prawej dolnej. Każda jednostka jest rysowana osobno. Na polu bez miasta i statków środek jest wolny: stają tam osadnicy
(więksi), a wojsko zostaje przy prawej krawędzi. Jeśli osadników nie ma, w środku staje wojsko.

Panele boczne można zmniejszyć przyciskiem `«` / `»` w ich rogu, a mapa zajmuje zwolnione miejsce. Lewy panel
kurczy się do samych ikon (nazwy są w dymkach) i nadal się z niego korzysta; w oknie węższym niż 1100 px
robi to sam, dopóki go nie rozwiniesz. Wybranie akcji nie rozszerza wąskiego panelu: wybory i przyciski mieszczą
się w nim; rozwija się sam tylko na czas fazy podsumowania, bitwy, wydarzenia oraz gdy coś czeka na rzut lub decyzję.
Po końcu gry pokazuje rozwinięte punkty, ale `«` zwija go, żeby odsłonić mapę.
Obok stoi przycisk, który **chowa lewy panel całkiem** – zawsze, także w czasie wydarzenia czy bitwy – i zostawia po
nim wąski pasek z przyciskiem `»`; świeci on, gdy coś w panelu czeka na gracza. Tam, gdzie historia stoi pod lewym
panelem (okno węższe niż 1100 px), chowa się razem z nim.
Nigdzie nie ma pasków przewijania. Gdy coś chowa się za krawędzią panelu, mapy, planszy rozwinięć, kafelka, karty
czy okna, przy tej krawędzi stoi mały pomarańczowy trójkącik. Kliknięcie przewija w tę stronę o ćwierć wysokości
albo szerokości (co najmniej o linię); działa też kółko myszy, a w bok – z klawiszem Shift.

W oknie węższym niż 590 px rozwinięty lewy panel kładzie się na planszy i
pasku pod nią, zamiast stać obok, a historia zostaje pod nim w tej samej szerokości. Prawy panel zwija się do wąskiego paska. Aplikacja nie zwęża się poniżej 430 px
(przy tej szerokości w rzędzie mieści się jeszcze 5 zasobów); węższe okno przewija się w bok.

Ograniczenia miejsca:

- statek tylko na wodzie (na lądzie lewy panel w ogóle nie pokazuje floty),
- elementy miasta, cud, nastrój i jałowa ziemia tylko na lądzie,
- budynki, cud i nastrój tylko tam, gdzie stoi osada (bez niej panel w ogóle nie pokazuje ich przycisków);
  zdjęcie osady usuwa z pola także budynki, cud i nastrój,
- ostatniej osady gracza nie da się usunąć w trakcie gry niczym poza przejęciem przez przeciwnika (także przez
  Barbarzyńców w bitwie): ani trzęsieniem
  ziemi czy wulkanem, ani paleniem w Fazie Podsumowania, ani ręczną poprawką,
- przy osadzie są 4 miejsca na budynki (każdy rodzaj raz) i cuda (każdy zajmuje jedno),
- port tylko w mieście nad morzem; prowadzi na jedno sąsiednie pole morza – zaznacza je kotwica przy brzegu, a gdy
  morza są co najmniej dwa, strzałki pod nastrojami pozwalają port przestawić,
- rozmiar miasta (osada, budynki i cuda) nie może przekroczyć liczby osad jego właściciela na mapie; po utracie
  osady miasto zachowuje to, co ma, ale nie rośnie; osady można stawiać zawsze, dopóki są w pudełku,
- każdy cud tylko raz na całej mapie,
- jałowej ziemi nie kładzie się na pustkowiu (przycisk pod nazwą pola; położona rysuje całe pole jako pustkowie,
  a ten sam przycisk przywraca teren).

Limity jednostek:

- na polu stoją jednostki tylko jednego gracza (budynki mogą być w różnych kolorach),
- na polu lądu najwyżej 4 jednostki wojskowe razem z przywódcą (osadnicy się nie liczą), a 5 tylko w armii,
  w której jest Kserkses,
- na polu najwyżej 4 osadników, także przy nieograniczonych elementach,
- gracz ma na mapie najwyżej jednego przywódcę,
- na morzu jednostki lądowe stoją tylko na statkach, po 2 na statek (limit wojska tam nie działa),
- barbarzyńcy mają w mieście tylko osadę (nikt w niej nie buduje) i nie mają osadników ani przywódców.

**Ograniczone elementy** (przełącznik w konfiguracji mapy, domyślnie włączony, po zatwierdzeniu mapy już bez
zmian): na mapie może stać tylko tyle sztuk, ile jest w pudełku.

| Sztuki | Gracz | Barbarzyńcy |
| --- | --- | --- |
| osady | 7 | 10 |
| budynki, każdy rodzaj osobno | 5 | – |
| piechota | 16 | 20 |
| słonie, kawaleria, statki | po 4 | po 4 |
| osadnicy | 4 | – |
| przywódca | 1 | – |

Znaczników jałowej ziemi można położyć dowolnie dużo (w grze w razie potrzeby zastępuje je cokolwiek). Po
wyłączeniu przełącznika liczby sztuk nie są ograniczone, a pozostałe limity działają.

Limity działają przy dostawianiu. Zapis, który je łamie, wczytuje się bez zmian, a nadmiar można zdjąć.
Wyjątkiem są osadnicy: ponad 4 na polu są przy wczytywaniu pomijani.

## Zasoby i żetony

W rozgrywce pod mapą jest pasek z tym, co ma aktywny gracz, a kolor wybiera się zakładkami nad jego lewym
brzegiem. Ostatnia zakładka, ze strzałką, chowa cały pasek, żeby widać było całą mapę, i przywraca go; pasek wraca
też sam, gdy trzeba na nim wybrać rozwinięcie albo kartę. Na pasku są: żywność, drewno, ruda, złoto i idee oraz żetony nastroju i kultury. W tej samej kolejności surowce stoją wszędzie:
w kosztach, płatnościach, wyborach, szlakach handlowych i historii. Panel ma odcień koloru tego gracza, a nazwy zasobów są w dymkach. Ikony zasobów to koła, jak w
grze (kwadraty są dla rozwinięć): białe rysunki na tłach o ton ciemniejszych niż teren, z którego się je zbiera (drewno
ma brąz pni drzew na polach lasu). Liczba stoi w kółku w prawym dolnym rogu ikony (zero na szaro). Wszędzie, gdzie coś
się ustawia po sztuce – w płatnościach, szlakach, podatkach, werbunku, ruchu, szczęśliwości, bitwie, Administracji i na
polach startowych – wygląda to tak samo: ikona z liczbą i „+” nad „−” obok niej albo, w kaflach surowców (płatności,
zbiory, podatki, szlaki; po cztery w rzędzie) i jednostek w Administracji (po trzy w rzędzie), pod nią. Jednostki
w ruchu stoją po trzy w rzędzie, z nazwami w dymkach; w Administracji nazwa jest na kaflu (w wąskim panelu tylko
w dymku). Żetony mają
kształty z gry i ciemną krawędź: maska nastroju oraz szara dziewięcioramienna gwiazda kultury z niebieskim wazonem. Przy włączonych ograniczonych elementach każdego zasobu można mieć od 0 do 7, po
wyłączeniu – bez górnej granicy; żetony nie mają jej nigdy. Na start żywność stoi na 2, reszta na 0.
Barbarzyńcy nie mają zasobów.

W grze kliknięcie w zasób wybiera akcję **Zbierz Surowce** i prosi o wskazanie miasta, a kliknięcie w żeton – akcję,
za którą się nim płaci.

Bez Magazynowania żywności można mieć najwyżej 2 (także tylko przy włączonych ograniczonych elementach) – przycisk
„+” jest wtedy przygaszony na zielono jak Rolnictwo. Odznaczenie Magazynowania nie odbiera zebranej żywności, tylko
nie pozwala dodać więcej.

## Technologie

Kolory grup: Rolnictwo jak żywność, Budownictwo jak ruda, Żegluga jak woda, Edukacja jak idee, Ekonomia pomarańczowozłota,
Tradycje cytrynowe (blisko koloru nastroju), Nauka jak żeton kultury, Wojskowość czerwona, Duchowość purpurowa.
Forma rządów ma kolor grupy wymaganego rozwinięcia: Demokracja jak Edukacja (Filozofia), Autokracja jak
Wojskowość (Pobór), Teokracja jak Duchowość (Religia Państwowa). Trzy formy rządów stoją we wspólnej
ramce w kolorze ramek pozostałych grup – na planszy i w małych ikonach.

Na prawo od zasobów stoi 12 ikon grup rozwinięć aktywnego gracza w układzie 6 × 2, a w siódmej kolumnie ikona
przywódcy (w kolorze gracza, gdy stoi na mapie, szara, gdy go nie ma) nad ikoną rozwinięć cywilizacji (proporzec,
z liczbą posiadanych). Gdy okno się zwęża, najpierw
żetony nastroju i kultury przechodzą pod zasoby, a dopiero w bardzo wąskim ikony stają w jednym rzędzie nad
nimi. Ikona jest kolorowa z liczbą posiadanych albo szara, gdy
gracz nie ma z grupy żadnego. Kliknięcie dowolnej ikony rozwija nad paskiem całą planszę (6 × 2 grupy po 4 rozwinięcia
i kolumna z kartą przywódcy nad rozwinięciami cywilizacji), od razu przewiniętą do tego, co ikona oznacza; kliknięcie
innej ikony przewija dalej, a tej samej – zwija planszę (w bardzo wąskim oknie układ zostaje ten sam, ale na
szerokość mieszczą się trzy kolumny i planszę przesuwa się w lewo i w prawo).
Na planszy zaznacza się i odznacza rozwinięcia. Każdy gracz zaczyna z Uprawami i Górnictwem. Co robi rozwinięcie
i co pozwala wznieść, mówi dymek po najechaniu na nie.

Co robi budynek, też mówi dymek: po najechaniu na pole mapy, na listę „Na polu”, na Skalę IBO i na przyciski
budowy. Opis dotyczy właściciela budynku – dolicza to, co dają mu rozwinięcia i cywilizacja, a u IBO podaje zasady
wariantu solo.

Plansza pilnuje, co można zaznaczyć (także przy wyłączonych ograniczonych elementach):

- pierwsze rozwinięcie grupy otwiera pozostałe i nie da się go odznaczyć przed nimi,
- gracz ma rozwinięcia tylko z jednej formy rządów (zmiana ustroju: niżej),
- Głosowanie wymaga Filozofii, Nacjonalizm Poboru, a Dogmaty Religii Państwowej.

Zmiana ustroju: mając rozwinięcia jednej formy rządów, można zaznaczyć górne rozwinięcie innej, której wymaganie
się spełnia. Aplikacja pyta, czy na pewno, i po potwierdzeniu odznacza wszystkie rozwinięcia starej. Kolejne
w nowej zaznacza się jak zwykle.

Kto ma wszystkie cztery rozwinięcia starej formy, przenosi je w całości: kliknięcie dowolnego rozwinięcia innej
(której wymaganie spełnia) od razu, bez pytania, zamienia komplet na komplet.

Część rozwinięć daje żeton (żółte i niebieskie pola planszy gracza): zaznaczenie dodaje 1, odznaczenie zabiera 1,
o ile gracz go jeszcze ma. Rozwinięcia form rządów nie dają żetonów. Rozwinięcie, którego gracz jeszcze nie ma,
pokazuje, co da: żetonem nastroju lub kultury w rogu i paskiem w jego kolorze (żółtym albo niebieskim) z lewej.

Na planszy gracza, który ma turę, każde rozwinięcie, którego jeszcze nie ma, pokazuje w lewym dolnym rogu, ile sztuk
trzeba by teraz za nie oddać: zwykle 2, mniej ze zniżką, 0, gdy jest za darmo (np. Matematyka, Kapłaństwo, darmowe
rozwinięcie w Fazie Podsumowania). Przy zagranej karcie, która daje rozwinięcie, liczy się to, czego chce karta. Liczba
stoi w kółku w kolorze żywności, którą się płaci; zero jest wyszarzone.

- nastrój: Magazynowanie, Irygacja, Hodowla Zwierząt, Higiena, Rybołówstwo, Powszechna i Darmowa Edukacja,
  Filozofia, Mity, Religia Państwowa, Handel Wymienny, Cyrk i Sport, Teatr i Muzyka,
- kultura: Drogi, Nawigacja, Pismo, Taktyka, Pobór, Rytuały, Sztuka, Pomniki, Matematyka, Astronomia, Medycyna,
  Metalurgia, Waluta.

Powód wyszarzenia i rodzaj żetonu są w dymku. W Administracji zaznaczanie nic nie kosztuje; w grze rozwinięcia kupuje
się akcją.
Barbarzyńcy nie mają rozwinięć.

Budynek można postawić dopiero z jego rozwinięciem: Port – Rybołówstwo, Akademia – Pismo, Forteca – Taktyka,
Świątynia – Mity, Targowisko – Handel Wymienny, Obelisk – Sztuka, Obserwatorium – Matematyka. Stojące budynki
zostają, także po odznaczeniu rozwinięcia. Przejęcie budynku innego gracza (Wpływ Kulturowy) nie wymaga
rozwinięcia: kliknij jego przycisk, mając wybrany kolor przejmującego. Osada nie zależy od technologii. Dymek
wyszarzonego budynku wymienia wszystkie braki naraz (rozwinięcie, rozmiar miasta, brak sztuk).

Cud wznosi się tylko w szczęśliwym mieście, mając Inżynierię i rozwinięcie tego cudu: Ogrody – Irygacja, Latarnia –
Kartografia, Biblioteka – Filozofia, Mur – Machiny Oblężnicze, Piramida – Rytuały, Mauzoleum – Kapłaństwo, Arena –
Cyrk i Sport, Posąg – Pomniki. Panel pokazuje budynki i cuda w tej samej kolejności. Stojący cud zostaje, także gdy nastrój spadnie. Przejęcie go razem z miastem
niczego nie wymaga. Czego brakuje, mówi dymek przy przycisku „Cud” i przy każdym cudzie – wszystkie braki naraz
(rozwinięcia, zadowolenie, rozmiar miasta).

Przycisk budynku lub cudu, któremu brakuje rozwinięcia, ma przygaszony kolor jego grupy – także wtedy, gdy
przeszkadza coś jeszcze. Cud bierze kolor własnego rozwinięcia, a gdy je ma, ale brakuje Inżynierii – kolor
Budownictwa; ten sam ma wtedy przycisk „Cud”. Gdy rozwinięcia są, a miasto nie jest szczęśliwe, przycisk „Cud”
(i cud) jest przygaszony na żółto. W pozostałych przypadkach (np. tylko za małe miasto albo brak sztuk, cud stojący
gdzie indziej, osada barbarzyńców) przycisk zostaje szary.

Tak samo wyglądają budynki w akcji wznoszenia w trakcie gry. Tam budynki, cuda i jednostki mają w lewym dolnym
rogu ikony kółka z kosztem, jedno nad drugim: po jednym dla każdego surowca i żetonu, w jego kolorze, z liczbą w środku – już po
zniżkach tego miasta (to, co może go zastąpić, widać przy płatności). Jednostki, które czekają na rozwinięcie, mają w
werbunku kolor jego grupy: Kawaleria i Słoń przez Targowisko na Handel Wymienny, Statek przez Port na Rybołówstwo –
chyba że miasto ma już ten budynek albo cywilizacja obywa się bez niego.

## Rozgrywka

Po zatwierdzeniu mapy aplikacja prowadzi tury i pilnuje kosztów. Nad mapą stoi tor czasu: 6 wieków (w wariantach 4 albo 7) po 3 rundy, po każdym wieku Faza
Podsumowania (rozwinięty jest tylko bieżący wiek). Po najechaniu na tor każdy wiek pokazuje w prawym górnym rogu,
w kółku w kolorze IBO, ile akcji ma on w turze tego wieku (przy kilku IBO – kółka jedno pod drugim). W panelu z lewej widać, czyja jest tura (z trzema kropkami
zrobionych akcji), **Cofnij** (↶), **Zakończ turę** (można skończyć z niewykorzystanymi akcjami – przycisk jest wtedy
czerwony i najpierw pyta, czy na pewno, mówiąc, ile akcji zostało) – dwa kafle w siatce akcji – potem sześć akcji i graczy z torami wydarzeń, a pod nimi to, co leży w grze (dymek po najechaniu mówi, co robi karta). Po wyborze
akcji sześć kafli zostaje na swoim miejscu, a wybrany jest wyróżniony. Dłuższe instrukcje w panelach
są w jednej linii, a całość rozwija się pod **?**. Gdy gra czeka na rozstrzygnięcie (np. szlaki handlowe), a żadnej
akcji nie można zacząć, ich przyciski znikają i pytanie ma cały panel dla siebie.
Panel z prawej to historia: każda akcja z tym, co kosztowała i dała, zawsze w całości. W wąskim oknie stoi ona pod lewym
panelem i widać tam dwa ostatnie wpisy, a **▾ całość** na dole rozwija resztę. Pola, które można wskazać, mapa obrysowuje
przerywaną linią; miasta mają nazwy M1, M2… albo – z [cywilizacją](#cywilizacje) – historyczne. Figurki i miasta są
wypukłe jak kafle mapy, a Barbarzyńcy są na niej prawie czarni, żeby nie ginęli w górach (w panelach zostają szarzy).

Przyciski, które coś zatwierdzają albo kończą (✓: zatwierdzenie akcji, **Zakończ ruch**, **Zatwierdź ułożenie**
kafla, **Gotowe**), są zielone; czerwone jest tylko zakończenie tury przed wykorzystaniem akcji.
Nad przyciskiem, który zatwierdza akcję, panel pokazuje też, co przyjdzie **samo z siebie** (zielone „+”, z nazwą
tego, co to daje): np. Ideę z Powszechnej Edukacji przy zbieraniu w mieście z Akademią, żywność z Kanałów i Pól
Ryżowych, żeton z rozwinięcia czy kartę z Obserwatorium. Przy zbieraniu takie premie stoją wśród zbieranych surowców
i na dolnym pasku; gdy nie ma na nie miejsca, są przekreślone.

Wybory w panelu z lewej to kafle, po trzy w rzędzie na całą jego szerokość (surowce do wzięcia po cztery): akcje tury,
zadania miasta, zdolności rozwinięć oraz akcje cywilizacji i przywódców (krótka nazwa z kosztem i zyskiem, pełny opis
w dymku), żetony, surowce, figurki, ustrój, gracze (w swoich kolorach), nastrój i strona portu. Wybrany kafel ma białą
ramkę, a w zwiniętym panelu zostają same ikony i kolory. Kaflami są też wszystkie pozostałe przyciski – potwierdzenia,
**Rzuć kośćmi**, **Cofnij**, **Zakończ turę**, „Tak”/„Nie”, listy nazw (np. miast) i przyciski menu rozgrywek; te, które
coś rozstrzygają, mają ikonę nad napisem, a w zwiniętym panelu zostaje sama ikona. Kafle są lekko wypukłe jak kafle
mapy (jasna krawędź u góry i z lewej, ciemna na dole i z prawej), a naciśnięty się zapada. Kafle jednej grupy stykają
się ze sobą – dzielą je same krawędzie, a odstęp zostaje tylko między grupami. Zwinięty panel chowa instrukcje, ale nie
liczniki: przy zbiorach zostaje „Wybrane: X z Y”, przy ruchu „Grupy: X z Y”, a przy werbunku limit Jednostek.

Przy tworzeniu mapy tak samo leżą pędzle terenu, kolumny graczy (każda na przygaszonym kolorze gracza), wybór
cywilizacji, zawartość pola startowego, Wydarzenia i koniec gry.

Kliknięcie pustego albo cudzego pola (bez twoich jednostek) pokazuje w panelu z prawej, nad historią, co na nim stoi:
teren, miasto z rozmiarem i nastrojem, cuda, budynki i jednostki. Tak samo twojego pola, z którym nic nie da się teraz
zrobić (np. po wykorzystaniu wszystkich akcji). Drugie kliknięcie chowa listę.

Przy przewijaniu nagłówek rundy („Wiek X · Runda Y”) zostaje pod tytułem panelu, dopóki widać jej wpisy, więc zawsze
mówi o najwyższym widocznym.

Pod wpisami historia wymienia włączone [warianty](#jak-grać) – w wąskim oknie pod dwoma ostatnimi trzeba do nich
przewinąć. Na dole stoją strzałki na górę i na dół (w wąskim oknie obok **▾ całość**); każdą widać tylko wtedy, gdy
jest dokąd przewinąć.

Historia zaczyna się od przygotowania gry: miasta, jednostki i karty, z którymi startuje każdy gracz.
Pierwszego gracza losuje zatwierdzenie mapy (wynik jest pierwszym wpisem w historii), dalej tury idą w kolejności
ustawionej przy przygotowaniu mapy. Kolejnych pierwszych graczy wskazuje Faza Podsumowania. Na liście graczy
każdy ma wiersz w swoim kolorze z liczbą punktów (połówka jako ½) i znakiem tego, kto nim gra – człowieka albo, u
IBO, hełmu Barbarzyńców z zasięgiem jego ataku w kółku (1 + liczba rozwinięć Wojskowości).
Pierwszy ma złoty żeton z cyfrą **1**
(ośmioramienna gwiazda z kołem), a reszta stoi pod nim w kolejności tur. Mały numerek obok to suma żetonów nastroju
i kultury gracza; w kolorze żetonu pierwszego gracza ma go ten, kto w tej chwili wskazałby pierwszego gracza
następnego wieku (przy remisie – obecny pierwszy gracz, a gdy nie remisuje, pierwszy z remisujących po nim; Wielka
Latarnia daje to prawo swojemu właścicielowi).

Akcja, której nie da się teraz wykonać, jest wyszarzona, a dymek mówi dlaczego: nie ma czego rozwinąć ani gdzie
założyć miasta, żadna jednostka nie może się ruszyć, żadnego nastroju nie da się podnieść (np. brak żetonów) albo nie
ma celu w zasięgu, także po przedłużeniu go żetonami kultury.

| Akcja | Jak ją wykonać | Co robi aplikacja |
| --- | --- | --- |
| Rozwój | kliknij rozwinięcie na planszy u dołu, potem **Rozwiń** | 2 żywności (zastępują ją idee i złoto), żeton, kostka z toru wydarzeń |
| Załóż Miasto | wskaż pole ze swoim osadnikiem, potem **Załóż miasto** | osadnik zamienia się w osadę; nie na pustkowiu, jałowej ziemi ani na polu z wrogiem; gdy z osadnikiem jest Boudika, po **Załóż miasto** pada pytanie, czy zachować go za 1 żywność (przycisk wciśnięty drugi raz wycofuje pytanie) |
| Aktywuj Miasto | wskaż miasto i wybierz, co robi (na początek: **Wznieś Budynek**, a gdy się nie da, pierwsza możliwa) | druga i kolejna aktywacja w turze obniża nastrój; rozgniewane miasto działa raz |
| – Zbierz Surowce | ustaw w panelu, ile czego zebrać (pola dobierają się same), albo klikaj pola (kliknięte ponownie zmienia zasób lub z niego rezygnuje; pierwsze kliknięcie gór z Tarasami bierze rudę, a morza przy porcie złoto) lub ikony zasobów na pasku u dołu, **Zbierz** | tyle, ile rozmiar miasta (+1 zadowolone, 1 rozgniewane); najwyżej jedno pole morza; nie więcej, niż zmieści się w limicie zasobu |
| – Wznieś Budynek | wybierz budynek (port: także morze, na mapie lub strzałką), **Wznieś** | żywność, drewno i ruda (złoto zastępuje); Akademia daje 2 idee, Świątynia żeton |
| – Zwerbuj Jednostki | wybierz liczby, **Zwerbuj** | koszt jednostek, limity pól i sztuk; statki stają na morzu przy porcie; gdy brakuje figurki w pudełku, wskaż w panelu pole, z którego ją przenosisz |
| Ruch Jednostek | przeciągnij jednostki na cel albo wskaż pole, ustaw grupę (klikając jednostki na mapie lub liczbami w panelu) i wskaż cel | do 3 grup w jednej akcji; wojsko tylko z Taktyką; z gór i po bitwie nie rusza się dalej w tej turze |
| Zwiększenie Szczęśliwości | klikaj miasta (kolejne kliknięcie to kolejny poziom), **Zwiększ szczęśliwość** | żetony nastroju: rozmiar miasta za każdy poziom |
| Wpływ Kulturowy | wskaż swoje miasto, a potem na mapie od razu budynek (albo jednostkę) do przejęcia – zaznaczy się sam on; kliknięte samo pole bierze pierwszy możliwy, a lewy panel pozwala wybrać inny; **Rzuć kością** | zasięg i dopłata żetonami kultury; sukces 5–6, raz na turę |

**Skróty:** akcję można też zacząć od tego, czego dotyczy:

- swoje miasto – **Aktywuj Miasto**,
- jednostka wojskowa lub statek – **Ruch**,
- osadnik – **Załóż miasto**, a w mieście, na pustkowiu, jałowej ziemi i morzu (tam miasta nie założy) – **Ruch**,
- maska nastroju nad miastem lub żeton nastroju na pasku – **Zwiększenie Szczęśliwości**,
- żeton kultury na pasku – **Wpływ Kulturowy**,
- rozwinięcie na planszy – **Rozwój**.

W **Ruchu** wybrane jest na początek wszystko, co na polu może się ruszyć: wybrane jednostki świecą, a zostające
bledną. Kliknięcie jednostki usuwa ją z grupy albo dodaje z powrotem. Kliknięcie miasta, z którego pola ruszają,
przełącza na **Aktywuj Miasto**, a kliknięcie samego pola bez miasta rezygnuje z ruchu.

Budowle, cuda i jednostki do wyboru to kafle z kosztem w rogu, po trzy w rzędzie na całą szerokość panelu. Wzniesione
w tym mieście budowle są przygaszone i mają **✓**, a te, którym brakuje rozwinięcia, czekają w małym rzędzie pod nimi,
w kolorach tego rozwinięcia (nazwa i wymaganie w dymku). W takim samym rzędzie pod jednostkami czekają te, których nie
da się teraz zwerbować, też z kosztem w rogu; powód stoi w dymku. Po wyborze budynku, cudu albo jednostek oba rzędy
znikają, żeby zrobić miejsce na cenę.

W **Aktywuj Miasto** przycisk, z którego nic by nie wynikło, jest szary, a powód stoi w jego podpowiedzi: żadnego
budynku ani cudu nie da się wznieść (np. miasto ma największy możliwy rozmiar albo nie stać na koszt), żadnej jednostki
zwerbować (brak miejsca, figurek lub środków) albo nic z pól nie zmieści się już w magazynach.

Drugie kliknięcie miasta przechodzi od budowy do werbunku, a trzecie rezygnuje z akcji. Dopóki
nie ma wybranego budynku ani jednostek, kliknięcie pola z surowcami przełącza na **Zbierz Surowce** i bierze surowiec
z tego pola (kliknięta jednostka na takim polu znaczy nadal ją samą).

Na czas zbiorów ikony zasobów na pasku są przyciskami: kliknięcie bierze ten surowiec z pasującego pola, a te,
których nie da się (więcej) zebrać – bo nie ma skąd albo nie zmieści się w limicie – są wyszarzone. Przy wybranych
stoi „+1”, „+2”….

Gdzie zapłacić można na kilka sposobów, panel proponuje ten oczywisty i pozwala go zmienić. Gdy sposób jest tylko
jeden, zamiast liczników stoją same ikony z liczbami, a pod nimi przycisk, który płaci. To, co się płaci, stoi
pod napisem „Koszt” z czerwonym „−1”, a to, co akcja daje przy okazji, pod „Zyskujesz” z zielonym „+1”. Uwzględniane
są też m.in. Rytuały, Hodowla Zwierząt, Powszechna Edukacja, Religia Państwowa, Higiena, Pobór, Medycyna, Nacjonalizm,
Nawracanie, Podział Władzy, Totalitaryzm i Pobożność.

To, co zaraz zapłacisz, widać też na pasku zasobów: przy ikonie zasobu albo żetonu stoi czerwone „−1”, „−2”…
Liczone są koszt ustawiony w panelu (rozwinięcie, budowa, cud, werbunek, szczęśliwość) razem z tym, co idzie poza
nim: opłatą za zdolność lub przywódcę, żetonem za Podatki, Drogami i Kulturą za zasięg Wpływu Kulturowego.

**Cofnij** przywraca stan sprzed ostatniej akcji (także sprzed zakończenia tury). Nie da się cofnąć rzutu kością ani
ruchu, który odkrył nowe pola. Kroki cofania zapisują się obok rozgrywki, więc zostają po ponownym uruchomieniu
aplikacji i przechodzą na kopię z **Zapisz jako**. Ręczna zmiana mapy lub zasobów w Administracji nie jest osobnym
krokiem: cofnięcie ostatniej akcji zabiera ją razem z nią. Gdy coś trzeba mimo to odkręcić, **Administracja** ma
własne **Cofnij ostatnią akcję**. Akcja, którą przerwał błąd programu, jest wycofywana w całości.

**Faza Podsumowania** zaczyna się od zaliczenia [celów](#cele), potem prowadzi każdego gracza przez darmowe
rozwinięcie (trzeba je wziąć), zburzenie miasta o rozmiarze 1 za złoto (jedynego miasta zburzyć nie wolno) i zmianę formy rządów (rozwinięcia nowej
formy wybiera się na takich samych kaflach, jak na planszy rozwinięć), a na końcu gracz z największą liczbą
żetonów nastroju i kultury wskazuje pierwszego gracza. Gdy darmowe rozwinięcie odkryje kartę wydarzenia,
podsumowanie czeka, aż zostanie rozpatrzona, i rusza dalej przyciskiem **Dalej**. Po ostatnim wieku (VI, w wariantach IV albo VII) lub gdy ktoś nie ma już miasta, gra się kończy
(po zaliczeniu celów), panel pokazuje punkty i ogłasza zwycięzcę. Remis wygrywa właściciel Wielkich Piramid, a bez
nich decydują kolejno punkty za osady i budynki, rozwinięcia, cele (z kamieniami runicznymi), cuda, karty wydarzeń i pokonanych przywódców.
Po końcu gry aktywnym kolorem jest zwycięzca, a karty na ręku wszystkich graczy (IBO też) leżą odkryte. Na złotym
kaflu stoi „Wygrywa NIEBIESKI!”, a pod nim są kafle w kolorach graczy, od zwycięzcy w dół. Pod sumą punktów każdy ma
rozpisane, za co je zdobył: sześć kategorii z instrukcji w jej kolejności i – tylko gdy coś dały – kamienie runiczne,
jeńców, druidów i zdolności przywódcy. Połówki są tu zapisane jako „,5”. Panel **Gracze** zostaje w kolejności tur.

### Wymiana między graczami

Na swojej turze, jako dodatkową akcję (dowolnie często), gracz składa innemu ofertę przyciskiem **Wymiana**:

- **Dajesz** – surowce, żetony nastroju i kultury oraz karty akcji, celów i cudów z ręki. Każdy rodzaj kart, który
  masz, ma swój kafelek za surowcami: „+” otwiera Twoje karty na pasku zasobów, kliknięta trafia do oferty, a „−”
  (albo ponowne kliknięcie na karcie) ją cofa; wybrane karty nazywa dymek kafelka. **Pokaż, jakie to karty** odkrywa
  je przed zgodą,
- **Chcesz** – to samo od drugiego gracza, przy czym kart żąda się według rodzaju (cudzej ręki nie widać); które odda,
  wybiera on sam: klika rewers na liście tego, co ma dać, i wskazuje kartę w swojej ręce (licznik **0/1** pokazuje,
  ile już wybrał, a kliknięcie pełnego rewersu cofa kartę),
- po **Złóż ofertę** nic innego nie można zrobić, póki nie padnie **Zgoda** drugiego gracza albo **Anuluj** (którejkolwiek
  strony – oferta znika bez śladu). Po zgodzie wszystko przechodzi od razu i nie da się tego cofnąć,
- oferta nie może zawierać więcej, niż któraś strona ma albo pomieści. IBO nie wymienia, a obietnice na później
  zostają między graczami.

### Rozwinięcia w grze

- Za rozwinięcie aplikacja proponuje zapłatę najpierw ideami (do niczego innego nie służą), potem żywnością, na końcu
  złotem; można ją zmienić przed „Rozwiń”.
- **Filozofia** daje ideę od razu i po każdym kolejnym rozwinięciu Nauki.
- **Matematyka** (Inżynieria, Drogi), **Astronomia** (Nawigacja, Kartografia) i **Kapłaństwo** (jedno rozwinięcie
  Nauki na turę) dają te rozwinięcia za darmo.
- **Darmowa Edukacja**: po rozwoju opłaconym choć jedną ideą lub złotem można raz na turę wymienić ideę na żeton
  nastroju; zamiast idei można oddać złoto (przyciski z ikonami nad „Rozwiń”).
- **Pismo** dobiera kartę akcji i celu, a **Inżynieria** i **Pomniki** – kartę cudu ([Karty](#karty)).
- **Metalurgia**: przy zbiorach z co najmniej 2 rudami jedna sama wchodzi jako złoto, o ile się zmieści. Kliknięte na
  mapie pole ze złotem daje z powrotem rudę (kolejne kliknięcie z niej rezygnuje); to samo robi odznaczenie pola
  wyboru nad „Zbierz”. Gdy rudy nie ma gdzie trzymać, zostaje złoto.
- **Dogmaty** pozwalają po wzniesieniu świątyni (nie po jej przejęciu) wziąć darmowe rozwinięcie Teokracji i
  ograniczają idee do 2; nadmiar przepada od razu po ich zdobyciu. Wskazuje się je w panelu z lewej albo na drzewku
  rozwinięć, które rozkłada się samo, póki nie wybierzesz żadnej akcji.
- **Pomniki** nie pozwalają brać za cel wpływu kulturowego Twoich miast z cudem, a **Obelisk** zostaje w kolorze
  budowniczego także po zdobyciu miasta.

Moce cudów w grze:

- **Wielka Arena** – żetony nastroju i kultury płacą jeden za drugi (poza wznoszeniem cudu); w bitwie lądowej raz
  można dać żeton za +1 CV.
- **Wielkie Ogrody** – ich miasto zbiera z równin dowolny surowiec; wróg nie zaatakuje go w turze wejścia na równinę.
- **Wielki Mur** – atakujący szczęśliwe miasto ma −2 CV w pierwszej rundzie; armia Barbarzyńców, która napada na
  miasto właściciela, ginie bez rzutu.
- **Wielka Latarnia Morska** – po aktywacji jej miasta wskaż na mapie morze dla darmowego statku; jej właściciel
  wybiera pierwszego gracza.
- **Wielka Biblioteka** – raz na turę naciśnij **Wielka Biblioteka: wybierz rozwinięcie** i wskaż je na planszy
  rozwinięć u dołu ekranu (poza formami rządów); korzystasz z niego do końca tury, a na planszy ma wtedy ukośne,
  wyblakłe paski (tak samo rozwinięcia Autokracji, które Egiptowi daje **Równy Bogom**).
  Przycisk stoi też nad Szlakami Handlowymi: Walutę (albo Magazynowanie) można wypożyczyć przed ich
  rozpatrzeniem, więc gdy to coś zmienia, szlaki czekają na zatwierdzenie.
- **Wielki Posąg** – po wzniesieniu dobiera kartę celu; karta celu odrzucona z ręki daje czwartą akcję.

- **Wielkie Mauzoleum** – przy dobieraniu karty akcji albo wydarzenia pyta, czy wziąć ją z wierzchu odrzuconych
  (z kart akcji: ostatnią zagraną przez innego gracza); to, co odrzuca właściciel, idzie na spód.

Punkty: cud jest wart 4; przejęty daje po 2 temu, kto go wzniósł, i temu, kto go trzyma. Wielkie Piramidy są warte
5 i zawsze liczy się budowniczemu. Cud w mieście zajętym przez Barbarzyńców jest odłożony na bok:
nikomu nie działa (poza Wielkimi Ogrodami, które dalej chronią miasto przed każdym), a budowniczemu zostają z niego
2 punkty, dopóki ktoś nie odbije miasta. Zniszczony cud wypada z gry razem z kartą.

### Wznoszenie cudu

W grze to zwykła akcja budowy. Cud wznosi się z karty z ręki: pod budynkami w „Wznieś budynek” stoją przyciski
cudów, które masz na kartach (można też zacząć od kliknięcia karty, a potem wskazać miasto). Trzeba mieć:

- **Inżynierię** i rozwinięcie tego cudu,
- **szczęśliwe** miasto, które może jeszcze urosnąć (cudów może mieć kilka); Latarnia Morska wymaga w nim portu,
- cenę z karty – złoto zastępuje surowce, kultury nie zastępuje nic (także z Wielką Areną).

Nabuchodonozor II i Qin Shi Huang wznoszą cud w swoim mieście bez zużywania akcji, a odpowiednio Wielkie Ogrody
i Wielki Mur kosztują ich o 2 kultury mniej. Architektura Egiptu pozwala płacić nastrojem za surowce i kulturę.
Kserkses obniża cenę cudu w swoim mieście o 2 sztuki, a które, wybierasz w panelu płatności (na start zniżka idzie na
to, czego brakuje w zapasach, a potem na kulturę).
Wzniesienie można cofnąć, chyba że dobrało kartę (Posąg).

Zdolności używane we własnej turze pojawiają się w panelu z lewej pod akcjami (w historii akcje poza limitem mają
znak „+”):

Sztuka, Głosowanie i Cyrk i Sport są nieaktywne, gdy nie mają na czym zadziałać: nie ma celu Wpływu Kulturowego w
zasięgu albo miasta, któremu można podnieść nastrój.

| Zdolność | Rodzaj | Co robi |
| --- | --- | --- |
| Podatki | akcja, raz na turę | 1 nastrój za tyle żywności, rudy i drewna (z Walutą też złota), ile masz miast |
| Cyrk i Sport | akcja | 1 lub 2 kultury za 1 lub 2 poziomy nastroju jednego miasta |
| Wolności Obywatelskie | akcja | +3 nastroju; Pobór kosztuje wtedy 2 nastroju |
| Głosowanie | dodatkowa akcja | 1 nastrój i Zwiększenie Szczęśliwości poza limitem |
| Sztuka | dodatkowa akcja, raz na turę | 1 kultura i Wpływ Kulturowy poza limitem |
| Wolność Ekonomiczna | dodatkowa akcja | 1 nastrój i zbiory miastem poza limitem; to jedyne zbiory tej tury |
| Teatr i Muzyka | raz na turę | nastrój na kulturę albo odwrotnie |
| Handel Wymienny | raz na turę | dowolna karta z ręki (akcji, celu, cudu, zatrzymane wydarzenie) za złoto lub kulturę |
| Władza Absolutna | raz na turę | 2 nastroju za czwartą akcję |
| Pańszczyzna | raz na turę | 1 nastrój: rozgniewane miasta działają jak neutralne (nadal raz) |
| Wielki Posąg | raz na turę | karta celu odrzucona z ręki za czwartą akcję |

**Szlaki Handlowe** działają na początku Twojej tury: 1 żywność (z Walutą żywność albo złoto) za każdego osadnika lub
statek, który w 2 polach po odkrytych polach dosięga innego nierozgniewanego miasta przeciwnika (po jednym mieście
na jednostkę, najwyżej 4). Gdy nie ma czego wybierać, dochód wpływa sam. Gdy jest wybór (Waluta, Targowisko
przeciwnika, Alfabet, Dobrobyt), panel z lewej pokazuje + i − przy każdym towarze i przy złocie dla każdego
przeciwnika, a trasy wybieranych szlaków są narysowane na mapie przerywanymi strzałkami – do zatwierdzenia. Towar, na który nie ma już
miejsca, stoi z podpisem **magazyn pełny**. Na start proponuje wszystko,
co zmieści się w magazynach (najpierw złoto), i płaci tylko tyle targowisk, ile musi; ostrzega o niewykorzystanych
szlakach i o najmniejszej zapłacie. Do zatwierdzenia nie można robić akcji. **Statki piratów** (statki barbarzyńców) blokują szlaki i zbiory na swoim polu
morza i sąsiednich. Targowisko IBO nie liczy się w tym wyborze: IBO nie bierze za nie złota, więc szlak do jego miasta
jest jak do miasta bez Targowiska.

Rozwinięcia w ruchu:

- **Drogi** – w panelu ruchu zaznacz „Drogi” (1 żywność i 1 ruda za grupę): jednostki lądowe z Twojego miasta lub do
  niego idą do 2 pól i bez kar lasu i gór. Po ataku z drogi wycofuje się o jedno pole.
- **Nawigacja** – statek dopływa też brzegiem mapy, w obie strony, do najbliższego innego morza albo pod zakryty
  kafel na brzegu (dalej niż na niego – nie).
- **Kartografia** – ruch statkiem daje ideę, a z użyciem Nawigacji także kulturę.

### Walka

Wejście wojska lub statków na pole wroga (albo do jego miasta) to bitwa, podobnie jak zwerbowanie statków na morze
z wrogimi statkami. Do jej końca nie można robić nic innego. Panel z lewej prowadzi ją rundami; bitwa stoi w nim na
samej górze, pod nazwą gracza, a panel sam się do niej przewija i na czas bitwy jest szerszy – zawsze na tyle, by obie
karty akcji stały obok siebie w zwykłej szerokości (w oknie węższym niż 716 px kładzie się na planszy):

- przed rzutem: **Stalowa Broń** i **Machiny Oblężnicze** (płatne przy pierwszym rzucie) oraz karta akcji (tylko
  z Taktyką, jedna na rundę): zagrana z ręki; aplikacja sama liczy, co daje, i pisze to w uwagach pod nazwą strony.
  Gdy obrońca zdecyduje się na Stalową Broń, atakujący nie zmienia już swojego wyboru, a po zagraniu przez niego
  karty nie da się już zadeklarować Machin,
- gdy walczy ze sobą dwóch ludzi, a obrońca ma co wybrać (kartę akcji przy Taktyce, Stalową Broń, zdolność
  cywilizacji albo zapłatę przy Oblężeniu), **Rzuć kośćmi** czeka, aż potwierdzi przyciskiem **Obrona gotowa** w swoim
  kolorze. Atakujący wybiera pierwszy: każda jego zmiana (karta, Stalowa Broń itp.) pyta obronę jeszcze raz,
- **bot atakujący człowieka** robi to samo: gdy nie ma już czego wyłożyć, oddaje wybór obronie, a po **Obrona gotowa**
  rzuca. Po rundzie czeka też, aż obrońca z Dido albo Wiriatusem zdecyduje lub naciśnie **Obrona nic tu nie robi**,
- gdy walczy ze sobą dwóch ludzi, zagrana karta **leży zakryta do rzutu**: nie mówią o niej uwagi, liczba kości,
  podsumowanie strony, dymek ani historia. **Oblężenie** pyta obrońcę o zapłatę dopiero po odsłonięciu, więc wtedy
  pierwsze **Rzuć kośćmi** tylko odkrywa karty, a po decyzji obrońcy drugie rzuca (gdy obrońcy na to nie stać, kości
  lecą od razu). W walce z IBO lub Barbarzyńcami nie ma przed kim kryć,
- na dole każdej strony stoi **Zagraj kartę akcji** (wyszarzone z powodem w dymku, np. bez Taktyki albo bez kart):
  otwiera na dole ekranu odkryte karty tego, kto gra za tę stronę. Po zagraniu karty albo po **Schowaj karty** (lub
  ikonie kart akcji) chowają się z powrotem. Po zagraniu zamiast przycisku stoi w tym miejscu sama karta, odkryta –
  a dopóki jest zakryta, pojedynczy rewers. Kliknięta przed rzutem (karta albo rewers), wraca na rękę i otwiera karty od
  nowa, żeby wybrać inną (**Cofnij** kładzie ją z powrotem). Przy IBO przed kartą stoi sama ikona: kolorowa, gdy
  w tej rundzie dobierze kartę, szara, gdy nie; dobrana karta leży potem odkryta tak samo – także wtedy, gdy nie pasuje
  do tej bitwy (z dopiskiem pod nią),
- pod nim suma tego, co strona ma poza kośćmi, jako dwie ikony z liczbą (nazwy w dymkach): miecz – **Siła** (bonusy do
  CV), tarcza – **Blokady** (ile trafień blokuje). Przed rzutem liczy wszystko, co już pewne (np. Fortecę i Machiny
  Oblężnicze), poza kartą zakrytą i poza kartą IBO; po rzucie wszystko, co się liczyło, także symbole na kościach,
- strony stoją obok siebie (atakujący po lewej), każda pod paskiem w swoim kolorze, pod nimi duże wartości walki
  obu; każda kość pokazuje wartość i symbol,
- **Rzuć kośćmi** rzuca za obie strony. Aplikacja sama stosuje symbole na kościach (piechota +1 CV, kawaleria +2,
  słoń blokuje trafienie kosztem wartości kości, przywódca przerzuca jedną kość), Fortecę, Fanatyzm, Wielki Mur,
  Okręty Wojenne i Wielką Arenę (pyta o żeton, gdy da dodatkowe trafienie). Przeciwnik Hannibala dostaje
  w pierwszej rundzie z bonusów (symbole, karty, budynki, przywódcy) łącznie najwyżej +2 CV,
- **kość Słonia** można po rzucie **odkliknąć** (jest obwiedziona przerywaną linią) i kliknąć z powrotem: odklikniętej
  liczy się wartość, a trafienia nie blokuje. Aplikacja pyta o to tylko wtedy, gdy wybór zmienia straty przeciwnika,
  i czeka na **Dalej**; u Barbarzyńców i IBO słoń blokuje zawsze,
- straty: gracz wskazuje, które jego jednostki giną (gdy nie ma wyboru, znikają same) – także te, które zabierają
  karty *Łucznicy*, *Napór* i *Poświęcenie*; kości lecą dopiero po tym wyborze. Wskazuje je klikając figurki wprost na
  mapie (obrysowane na pomarańczowo) albo przyciskami w panelu; tak samo wskazuje się ładunek, który nie mieści się na
  statkach, i jednostki zabierane przez wydarzenia. *Zwiadowców* nie da się zagrać
  przeciw Barbarzyńcom, którzy nie grają kart (chyba że ktoś robi to za nich),
- po rundzie **Walcz dalej** albo **Wycofaj się**. Wojsko wycofane na statek może nim jeszcze popłynąć
  w tej samej akcji ruchu, o ile statek sam się nie ruszał.

Po bitwie aplikacja zdejmuje osadników pokonanego, oddaje zdobyte miasto zwycięzcy (budynki, cud, złoto, gniew; bez
wolnej osady miasto znika, a złoto należy się też za każdy jego element), przyznaje złoto za Barbarzyńców i piratów,
liczy 2 punkty za pokonanego przywódcę i pyta o to, co należy się po przegranej (osadnik po utraconym mieście,
piechota z Fanatyzmu), o żeton za piratów i o ładunek, który przestał się mieścić na statkach. Pilnuje też, że po walce
wojsko stoi do końca tury, a kto wszedł w tej turze do lasu, nie atakuje (Ogrody: podobnie po wejściu na równinę).
Osadnicy bez wojska giną bez rzutu.

Przeciągnięcie na wroga bierze samo wojsko; po wskazaniu pola widać całą grupę i można ją zmienić. Do pierwszego
rzutu **Cofnij** wraca sprzed ataku, po rzucie nic się już nie cofnie.

Kość bitewna ma 12 ścianek, tak jak ta z pudełka:

| Wartość | 1 | 2 | 3 | 4 | 5 | 6 |
| --- | --- | --- | --- | --- | --- | --- |
| Symbole (po 2 ścianki) | przywódca, przywódca | kawaleria, słoń | słoń, piechota | kawaleria, słoń | kawaleria, piechota | piechota, piechota |

### Karty wydarzeń

Dobrana karta stoi w przypomnieniu po lewej tak, jak wygląda: zawsze tej samej wielkości, w barwach talii, a dłuższy
tekst przewija się w niej. Akapit o tym, kto może ją zignorować dzięki **Irygacji** albo **Higienie**, ma tło
w kolorze grupy tego rozwinięcia, a akapit o zatrzymaniu karty – fioletowe.

Najpierw to, co każe znak w rogu karty (Barbarzyńcy, Piraci, złoto, jałowa ziemia), potem treść: przycisk
**Rozpatrz** pod kartą. Dopóki znak nie jest załatwiony, karty nie da się zatrzymać ani odłożyć
(**Gotowe**). Przy **Jałowej Ziemi** wskaż na mapie puste pole obok swojego miasta.
Ofiara z Ludzi (Aztekowie) anuluje kartę razem ze złotem z jej rogu, ale nie po rozpoczęciu najazdu; działa też przy
karcie, którą przyniosło darmowe rozwinięcie w Fazie Podsumowania. Skutki bez wyboru dzieją się od razu; tam, gdzie
ktoś wybiera, panel pyta po kolei graczy (zaczynając od dobierającego), a do tego czasu nic innego nie można zrobić.
Rozpatrzenia nie da się cofnąć. Elementy miast zabrane przez wulkan i trzęsienia ziemi zostają na kartach i nie
wracają do zapasu gracza.

Karty, które zostają przed graczem i są warte punkty (Anarchia, Powstanie, Czarna Śmierć, Brutus, trzęsienia ziemi
i wulkan, Zaćmienie Słońca, Koń Trojański), doliczają się do punktów gracza. Karta Brutusa liczy się też jako
zrealizowany cel przy remisie.

Kartę **Wielkiej osoby** można zatrzymać i zagrać jako akcję: daje darmowe rozwinięcie ze swojej dziedziny (bez
kostki z toru), a potem odkrycie obszaru, zadowolone miasto, świątynię albo budynek bez aktywacji, akcję ruchu,
dochód ze szlaków, idee, karty albo wymianę żetonów. Gdy w dziedzinie nie ma już czego rozwinąć, działa sama druga
część.

Część kart działa później, a panel pokazuje, co na którą czeka:

- **Zaćmienie Słońca** skraca najbliższą bitwę lądową armii dwóch graczy do jednej rundy; kartę dostaje atakujący,
  jeśli w niej wygra, a w przeciwnym razie obrońca (atakujący się wtedy wycofuje),
- **Konia Trojańskiego** można w szturmie miasta wystawić z panelu bitwy za 1 kulturę i 1 drewno,
- karty **Architekta** i **Dyplomaty** leżą przed graczem, póki działają: nie da się ich odrzucić ani zabrać z ręki,
- **Wielki Architekt** kładzie na karcie żetony kultury na cud i zastępuje rozwinięcie tego cudu,
- **Wielki Dyplomata** pozwala zawrzeć układ, który trzeba opłacić, zanim się zaatakuje,
- **Wielka Wyrocznia** rozdaje zawczasu karty celów,
- karta cudu od **Emisariuszy** leży odkryta i można ją wziąć zamiast dobierania,
- **Wielki Dowódca** daje po marszu +2 CV w bitwie, która z niego wyniknie.

### Barbarzyńcy i piraci

Karta wydarzenia leży na stole, a w aplikacji wybierasz w przypomnieniu o niej, co z niej wynika. Dopóki coś czeka
na wskazanie (podświetlone na mapie), nic innego nie można robić; kroki da się cofnąć.

- **Przybycie Barbarzyńców** – wskaż pole dla nowej osady (2 pola lądu od Twojego miasta, gdy się nie da – obok
  niego; gdy takie pole jest tylko jedno, osada staje od razu), potem miasto Barbarzyńców, które rośnie o jednostkę. Słonia i kawalerię dostaje tylko miasto z piechotą.
- **Ruch Barbarzyńców** – wskazujesz kolejno armie w zasięgu 2 pól od Twoich miast i pole o krok bliżej. Wejście na
  jednostki lub miasto to od razu bitwa (Barbarzyńcy się nie wycofują). Zdobyte miasto dostaje osadę Barbarzyńców,
  budynki zostają w swoich kolorach, a cud przechodzi do Barbarzyńców. Potem rosną ich miasta w pobliżu. Bez armii
  w zasięgu jest sama osada.
- **Przybycie Piratów** – wskaż morze dla 2 statków (gdy brakuje ich w pudełku, najpierw zdejmij z mapy), potem
  każdy gracz z miastem przy piratach oddaje surowiec lub żeton, a gdy nie ma nic – nastrój jednego z takich miast.

Celtowie z Plemiennymi Sojusznikami mogą przy Ruchu Barbarzyńców zatrzymać wybrane armie, płacąc 1 żywność za każdą.

Dopóki dobrana karta wydarzenia leży na stole (**Rozpatrz**, zatrzymanie albo **Gotowe**), nie można wykonać akcji
ani zakończyć tury.

**Sojusz z Piratami** (Kartagina): statki Piratów dzielące pole z jej jednostką liczą się jak jej własne. Płyną z
grupą (w panelu ruchu wybiera się ile), po wpłynięciu na ich pole aplikacja pyta, czy dzielić je, czy zaatakować, a z
dzielonego pola atakuje się ich przyciskiem w panelu ruchu. Takich statków nie dotyczą wydarzenia Piratów ani
blokady.

Karty, cuda i cywilizacje aplikacja rozlicza sama; **Administracja** zostaje do poprawek.

### Odkrywanie

Jak w instrukcji. Kafel leży zakryty, dopóki jednostka na niego nie wejdzie; wtedy gra losuje jeden z 16 kafli z
pudełka (przepisanych ze zdjęcia; bez powtórzeń, aż się wyczerpią) i kładzie go zgodnie z zasadami:

- jednostka lądowa zawsze staje na lądzie,
- morze ma sąsiadować z odkrytym już morzem, a gdy się nie da – stykać z brzegiem mapy,
- statek płynie pod kafel, który sąsiaduje z morzem w jego zasięgu (z Nawigacją także brzegiem mapy); kafel
  kładzie się tak, żeby mógł wpłynąć na jego morze, a gdy się nie da – statek zostaje, skąd płynął.

Gdy kafel pasuje na dwa sposoby albo statek ma do wyboru kilka pól morza, w panelu z lewej pojawiają się przyciski
**Obróć kafel**, **Przestaw statek na inne pole morza** (można też kliknąć to pole na mapie) i **Zatwierdź
ułożenie**. Do zatwierdzenia nic innego nie da się zrobić. Drogami nie odkrywa się, a teren nowego pola (góry, las)
zaczyna działać po położeniu kafla. Odkrytego obszaru nie da się cofnąć.

Teren pomalowany ręcznie pod mgłą zostaje taki, jaki jest – losowane są tylko pola **Nieznane**.

**Obszary.** Mapa dzieli się na kafle po 4 pola. Odkryty kafel ma wytłoczone obrzeże, jak kartonowa płytka, a pola
w nim dzieli cienka kreska; po nieodkrytej części mapy granice kafli biegną jasnym szwem. Po nich liczą się zdolności, które mówią
o obszarach (Aleksander, August, Cyrus, Eryk). Układy standardowe mają kafle jak na rysunkach w
instrukcji, także po obrocie. Mapę rysowaną po swojemu gra tnie sama: najpierw kafle startowe,
potem całe czwórki, gdzie się mieszczą, a reszta trafia do mniejszych kawałków. Dzieje się to po kliknięciu
**Podziel na kafle**, a bez tego – przy zatwierdzeniu mapy. Zmiana terenu zostawia podział, dodanie albo usunięcie
pola go kasuje.

## Cywilizacje

Cywilizacje są opcjonalne. W przygotowaniu mapy (sekcja **Gracze i pola startowe**) wybiera się jeden z trzech trybów:
**Brak**, **Wybrana** – każdy gracz (także dodany później) od razu dostaje wylosowaną cywilizację, którą można
zmienić na kaflu pod jego kolorem – albo **Losowa**, z przydziałem przy zatwierdzeniu mapy. Każde kolejne kliknięcie
**Wybrana** losuje cywilizacje wszystkim od nowa. Jedną cywilizację ma najwyżej jeden
gracz. W Administracji można ją zmienić w nagłówku kolumny cywilizacji.

Gracza z cywilizacją gra nazywa wszędzie jej nazwą zamiast nazwą koloru: w panelach, w historii, w dymkach na mapie
i przy wyborach (pierwszy gracz, wydarzenia, karty, akcje). Przycisk, którym wybiera się gracza albo który należy do
konkretnego gracza, ma jego kolor.

**Miasta** cywilizacji mają nazwy jej historycznych miast, po 14 na cywilizację (listy są w
`src/CoC.Shared/Game/Civilizations.cs`). Pierwsze to zawsze stolica, a kolejne losują się w każdej rozgrywce z pozostałych
(kilka nazw dodanych na końcu list to rezerwa, losowana po reszcie). Miasto **zachowuje nazwę**, gdy zmienia
właściciela – podbite w bitwie, zajęte przez Barbarzyńców albo przemalowane w Administracji – więc jego założyciel nie
dostanie tej nazwy drugi raz. Nowe miasto bierze najniższy wolny numer: nazwa wraca dopiero po zburzeniu miasta, także
stolicy. Wioska Barbarzyńców nie ma nazwy – nadaje ją ten, kto ją zdobędzie. Po ostatniej nazwie są M15, M16…, a bez
cywilizacji miasta to M1, M2…

Planszetka gracza to ostatnia kolumna drzewka rozwinięć, rozwijanego też ikonami proporca i przywódcy na pasku
zasobów. Na górze leży karta przywódcy z opisem jego umiejętności i zakładkami po inicjałach (● to ten na mapie – jego karta
ma poświatę w kolorze gracza; przekreślony – stracony, z wyszarzonym opisem), wielkości grupy rozwinięć – dłuższy opis przewija się w niej pod nazwą; pod nią rozwinięcia cywilizacji, w kolorze rozwinięcia, przy którym stoją, z opisami
w dymkach. Jeszcze niezdobyte mają za skrótem opisu nazwę tego, czego wymagają (u IBO: liczbę rozwinięć i znak ich grupy):

- **4 rozwinięcia cywilizacji** – każde odblokowuje się samo razem z rozwinięciem, przy którym stoi (rozwinięcie
  rządów: z dowolną formą rządów), i liczy się do punktów (½ punktu).
- **3 przywódców** – przy werbunku gracz wybiera jednego z tych, których jeszcze nie miał (w wariancie Losowi przywódcy
  losuje go aplikacja); stracony nie wraca.
  Losowania nie da się cofnąć. W Administracji karta przywódcy ma w rogu najwyżej jeden mały przycisk: ✓ przy
  przywódcy z puli, gdy figurka stoi na mapie (przejmuje ją, a dotychczasowy jest stracony), ✕ przy wybranym, którego
  figurki nie ma na mapie (odrzuca go jako straconego), albo strzałkę cofania przy straconym (wraca do puli). Zdjęcie
  figurki z mapy nie jest stratą – przywódca zostaje wybrany i wraca razem z nią. Przy Losowych przywódcach figurka
  postawiona, gdy nikt nie jest wybrany, losuje przywódcę z puli, jak przy werbunku. Gdy wszyscy trzej są straceni,
  figurki nie da się dodać.

**Efekty stosuje aplikacja.** To, co dzieje się samo (koszty, zbiory, ruch, bitwy, wpływ, punkty), nie wymaga niczego.
To, o czym się decyduje, pojawia się tam, gdzie zapada decyzja: pole wyboru przy zbiorach, budowie i werbunku,
przyciski w panelu bitwy, a nauczanie przez przywódcę – obok ceny rozwinięcia. Pozostałe zdolności mają własne
przyciski w panelu z lewej pod akcjami; te, które ruszają coś po mapie (Hegemonia, Ekspansywność, Łucznicy Konni,
Bokserzy, flota Hanno, zejście Eryka), prowadzą przez wskazanie pól. Miasto Nomadów rusza się zwykłym ruchem: w
panelu ruchu zaznacz „Miasto …” (samo, bez jednostek, można je po prostu przeciągnąć).

Przy **Hegemonii**, gdy jest z czego wybierać, po wskazaniu pola lądu ustawiasz, kto schodzi ze statku do nowego
miasta, i zatwierdzasz **Załóż miasto**; reszta zostaje na pozostałych statkach tego pola. Kto nie ma na czym zostać,
musi zejść, więc z jedynego statku schodzą wszyscy (bez pytania). Bot wysadza tylu, ilu się da.

Zdolności, które czekają na czyjąś decyzję, pytają o nią w panelu z lewej:

- **Fortel** (Japonia): rywal w zasięgu może odrzucić kartę akcji i anulować zagrywaną, zanim zadziała,
- **Kalendarz** (Majowie): pokazuje wierzchnią kartę wydarzeń i pozwala odłożyć ją za kulturę na spód,
- **Aleksander**: za kulturę i aktywację jego miasta następna karta „Jako Akcja” nie kosztuje akcji,
- **Marqzen**: po wydarzeniu można przywrócić nastrój i jednostki jego miasta,
- **cesarz Jimmu**: po bitwie, którą przeżył, można za kulturę odzyskać użytą w niej kartę.

Opisy wszystkich cywilizacji (rozwinięcia i przywódcy) są przepisane słowo w słowo z planszetek i kart, z ikonami
zapisanymi słowami. Mają pierwszeństwo przed aneksem instrukcji; różnice poprawia się w
`src/CoC.Shared/Game/Civilizations.cs`.

## Karty

Na pasku zasobów, za żetonami, stoją karty akcji, celów, cudów i wydarzeń aktywnego koloru z ich liczbami: ikona akcji
to słońce z ich rewersu (dwanaście promieni), celów – korona, cudów – piramida, wydarzeń – romb, w kolorach frontów
kart. Ikona wydarzeń liczy zatrzymane karty do zagrania i te, które dają punkty. Gdy cele, cuda albo wydarzenia
przyniosły już punkty zwycięstwa, ich ikona ma w prawym górnym rogu tarczę z ich liczbą. Kliknięcie którejkolwiek ikony
rozwija rękę tam, gdzie drzewko rozwinięć, przewiniętą do kart tego rodzaju (a gdy ich nie ma, tam, gdzie by leżały:
dla wydarzeń na koniec). Rząd dzieli się na sekcje, rozdzielone pionowymi liniami z nazwą: najpierw ręka (akcje, cele,
cuda i wydarzenia), za linią **Stół** to, co leży przed graczem – karty, które stamtąd jeszcze działają (np. „Wielki
Architekt”), i wyszarzone, już zużyte, które nadal się liczą (zrealizowane cele, wydarzenia, wzniesione cuda) – a za
linią **Wspólne** cuda i wydarzenia dla wszystkich („Zaćmienie Słońca”, „Koń Trojański”). Cele i cuda mają
tarczę z liczbą punktów w rogu, a wydarzenia – w prawym dolnym rogu po tarczy w kolorze każdego gracza, któremu dały
punkty. Między dwoma celami karty stoi tarcza z liczbą punktów, jak na oryginale. Karta cudu ma obok nazwy inicjały
wymaganego rozwinięcia (np. MO – Machiny Oblężnicze; w kolorze jego kategorii, póki go brakuje, a szare z zielonym ✓
w prawym górnym rogu, gdy gracz już je ma; pełna nazwa w dymku), pod nią koszt w jednym rzędzie, a tarczę z liczbą
punktów w prawym dolnym rogu, zawsze widoczną; działanie cudu stoi na beżowym tle z bladym znakiem tego cudu z mapy.
Opis wydarzenia stoi
na jasnym tle, a Wielkiego Człowieka – na beżowym z bladym złotym słońcem. Karty stoją w jednym rzędzie i wszystkie
mają ten sam rozmiar (rewersy są mniejsze); te, które się nie mieszczą, przewija się w bok – także zwykłym kółkiem
myszy w górę i w dół, gdziekolwiek nad panelem kart, poza opisem, który sam się nie mieści w karcie (tam kółko
przewija opis). W oknie dość wysokim, by wyższy panel nie zabrał mapie więcej niż połowy miejsca (od 850 px,
a w węższym niż 700 px od 950 px), karty są węższe i wyższe, więc widać ich więcej. W niższym panel kart jest tak
wysoki jak drzewko rozwinięć, a karty są szersze. Dłuższa treść przewija się w samej karcie, pod tytułem, który stoi
w miejscu (tak samo nazwa na karcie przywódcy).

W grze karty gracza, który nie ma tury, widać tylko od strony rewersu – liczbę i rodzaj, bez treści. Karty
leżące na stole i zużyte są jawne dla wszystkich. Gdy gra w cudzej turze pyta rywala o jego karty (np. czy
anuluje zagraną), ich nazwy odsłania dopiero **Pokaż karty – decydujesz**. Gdy ten gracz bierze udział w bitwie,
rękę odkrywa **Zagraj kartę akcji** w panelu bitwy albo przycisk **Pokaż karty** nad nią. W **Administracji** wszystko
widać.

**„✕”** w rogu karty zdejmuje ją z ręki. W **Administracji** jest zawsze (po potwierdzeniu), a w grze pojawia się
tylko wtedy, gdy kartę można oddać: po wybraniu **Handlu Wymiennego** albo **Wielkiego Posągu** (ręka otwiera się
sama, a wybór karty kończy zdolność; **Cofnij** ją oddaje) i po dobraniu kart przez Augusta – wtedy tury nie da się
skończyć, póki po karcie każdego rodzaju nie zostanie odrzucone.

W grze karty dobierają się same, losowo z talii:

- po karcie akcji i celu dla każdego gracza na początku gry i w Fazie Podsumowania (po darmowych rozwinięciach),
- karta akcji i celu za Pismo, karta akcji za Obserwatorium,
- karta cudu za Inżynierię i za Pomniki, karta celu za wzniesienie Wielkiego Posągu,
- karta akcji za Manewr Taktyczny, który coś dał, za Pobór z Szogunatem oraz – z Kodeksem – za udany
  Wpływ Kulturowy (gdy masz ich najwyżej 4),
- karta akcji i celu Augusta – po jednej z każdego rodzaju trzeba potem odrzucić z ręki („✕”).

Dobrania nie da się cofnąć, razem z tym, co je dało. Losuje się spośród kart, których w tej rozgrywce jeszcze nikt nie
miał, a gdy takich brak – spośród tych, których nikt nie trzyma. Karta cudu, który stoi na mapie, nie wraca do
dobierania. Do poprawek ręka w **Administracji** ma przyciski **Dobierz kartę akcji**, **Dobierz kartę celu**
i **Dobierz kartę cudu**.

Talie to 42 karty akcji, 38 kart celów (po jednym wpisie na każdy numer), 8 kart cudów i 58 kart wydarzeń,
wszystkie z przepisaną treścią.

Karta wydarzenia dobiera się sama, gdy tor wydarzeń się opróżni, i stoi w przypomnieniu po lewej; złoto z jej rogu
gracz dostaje od razu. **Rozpatrz** wykonuje jej treść (patrz „Karty wydarzeń”), a kartę bez skutku w aplikacji
odkłada **Gotowe**. Kartę, którą można zatrzymać jako kartę akcji, bierze się
przyciskiem, po wykonaniu znaku z rogu: dobierający za 1 kulturę, ktoś z pozostałych za 2.

Kartę akcji ze znanym skutkiem zagrywa się z ręki, klikając w jej treść. Część, której można teraz użyć, ma zieloną
ramkę, a ta, której nie można – szarą przerywaną i w dymku powód:

- **górna** (we własnej turze) – karta opłaca się sama i schodzi z ręki, a **Cofnij** ją oddaje. Karta „jako akcja”
  zajmuje jedną z trzech akcji (z Szogunatem raz na turę nie).
- **dolna, pod linią „Taktyka”** – w walce, przed rzutem w rundzie, z Taktyką, jedna karta na stronę. Do rzutu można
  ją cofnąć.

Po zajęciu **Miasta** panel z lewej, pod bitwą, nazywa karty z ręki, które zagrywa się właśnie wtedy (**Nauczaj Nas!**
po mieście gracza, **Dobre Pomysły**), i pozwala je stamtąd zagrać – dopóki nie zrobisz następnego ruchu ani akcji.
Po jednym zwycięstwie czy jednym zajętym **Mieście** nie zagrasz dwóch kart o tej samej nazwie – druga czeka na
następne zdarzenie.
Żadna darmowa karta zagrana w środku akcji ruchu jej nie kończy: pozostałe grupy ruszają dalej.

Wszystkie 42 karty akcji mają obie części opisane w talii i obie działają.

| `effect` | Karta | Jak się gra |
| --- | --- | --- |
| `Leadership` | Przywództwo | dodatkowa akcja |
| `Assassination` | Zabójstwo | wskazany gracz ma w następnej turze akcję mniej |
| `Negotiations` | Negocjacje | do końca tury bez bitew ze wskazanym graczem |
| `GoodIdeas` | Dobre Pomysły | 2 idee po zdobyciu miasta lub wygranej bitwie |
| `HeroicGeneral` | Bohaterski Generał | po wygranej bitwie lepszy nastrój w mieście |
| `Militia` | Milicja | darmowa piechota we wskazanym mieście |
| `CityDevelopment` | Rozwój Miasta | budynek bez surowców |
| `BigHarvest` | Wielkie Zbiory | przy zbiorach dwa surowce więcej |
| `SeasonalHarvest` | Sezonowe Zbiory | przy zbiorach to samo pole lądu może dać surowiec kilka razy („Jeszcze raz”) |
| `IdeaSynergy` | Synergia Pomysłów | rozwinięcie bez kostki z toru i 2 idee |
| `TechSynergy` | Synergia Technologii | dwa rozwinięcia jednej grupy bez kostek z toru – zagrać można, gdy stać na oba |
| `FreeAdvance` | Rozwój | rozwinięcie bez żywności i bez kostki |
| `Inspiration`, `TeachUs` | Inspiracja, Nauczaj Nas! | rozwinięcie skopiowane od innego gracza |
| `TechExchange` | Wymiana Technologii | jak wyżej od sąsiada, który potem w lewym panelu kopiuje jedno od Ciebie |
| `AcademyIdeas` | Gwałtowny Rozwój | idea za każdą akademię |
| `Explorers` | Odkrywcy | darmowy osadnik w mieście i/lub odkrycie obszaru obok |
| `Spies` | Szpiedzy | karty wskazanego gracza w lewym panelu, z wymianą jednej na jedną tego samego typu |
| `NewGoals` | Nowe Cele | dwie dobrane karty celów, jedną można wziąć w miejsce posiadanej |
| `CulturalDelight` | Kulturowy Zachwyt | Wpływ Kulturowy na osadę Barbarzyńców rozmiaru 1: po sukcesie jest Twoja |
| `Mercenaries` | Najemnicy | armie Barbarzyńców w 2 polach ruszasz o pole, płacąc za każdą |

| `battle` | Taktyka | `battle` | Taktyka |
| --- | --- | --- | --- |
| `HighMorale` | Wysokie Morale | `Provocation` | Prowokacja |
| `Flanking` | Flankowanie | `Push` | Napór |
| `WedgeFormation` | Formacja Klina | `Sacrifice` | Poświęcenie |
| `TacticalManeuver` | Manewr Taktyczny | `Scouts` | Zwiadowcy |
| `TacticalRetreat` | Taktyczny Odwrót | `Siege` | Oblężenie |
| `Archers` | Łucznicy | `Peltasts` | Peltaści |
| `BetterPosition` | Lepsza Pozycja | `PreparedDefense` | Przygotowana Obrona |
| `ForThePeople` | Dla Ludzi | `ImprovedDefense` | Ulepszona Obrona |

Co dokładnie robi taktyka, mówi treść karty.

### Cele

Karty celów aplikacja rozlicza sama. Każdy zrealizowany cel to 2 punkty; karta schodzi z ręki, leży przed graczem
(wyszarzona, na końcu jego ręki) i nie wraca do dobierania, a w historii zostaje wpis. Z dwóch celów na karcie
realizuje się tylko jeden.

- Cele **„Faza Podsumowania”** są sprawdzane, gdy ta się zaczyna.
- W trakcie tur spełniony już cel, który czeka na tę fazę, ma na karcie w ręce zielony **✓** przy nazwie: tak byłoby,
  gdyby do Fazy Podsumowania nic się nie zmieniło. Dymek mówi, co trzeba jeszcze zapłacić i z którym celem się
  wyklucza.
- Cele **„Natychmiast”** są zaliczane w chwili spełnienia: po bitwie albo po akcji, która spełniła warunek.
- Cele, za które płaci się surowcami, czekają na zgodę: w Fazie Podsumowania lewy panel pyta przy każdym
  **Zrealizuj** albo **Zachowaj**. Na końcu gry płacą się same.
- Gdy ten sam cel jest na dwóch kartach w ręce, a drugi cel jednej z nich jest spełniony, schodzi ta druga, więc obie
  dają punkty. Gdy drugie cele obu kart są różne i żaden nie jest spełniony, w Fazie Podsumowania to gracz wskazuje
  kartę dla celu, który ma w nazwie jedną ze swoich (np. „Rządy” z „Asymilatorem” albo z „Agresorem”). Cele
  „Natychmiast” na dwóch kartach aplikacja przydziela sama. Druga karta z celem „Podżegacz” wymaga kolejnych dwóch
  bitew.
- Gracz wybiera też wtedy, gdy spełnia dwa cele, które się wykluczają („Handlarz” i „Szlaki Morskie” albo „Armia
  w Gotowości” i „Potęga Militarna”). Wybiera przyciskiem w lewym panelu albo kliknięciem w kartę; **Rezygnuję** nie
  bierze żadnej. Gdy inny cel zajmie jedną z tych kart, wyboru nie ma. Na końcu gry aplikacja wybiera sama.
- W **Administracji** zrealizowana karta ma w rogu **↩**: po potwierdzeniu wraca na rękę, jej punkty przepadają,
  a zapłacone za cel surowce wracają. Każdy z dwóch celów karty z ręki można tam zaliczyć kliknięciem, jeśli gracz go
  spełnia.

Aplikacja zna wszystkie cele z 38 kart, a warunki są te wypisane na kartach. Lista wartości `goal` i `bottomGoal`,
z opisem każdej, jest w `ObjectiveGoal` (`src/CoC.Shared/Game/GameState.Objectives.cs`).

Działająca aplikacja widzi zmiany w plikach kart od razu:

- `src/CoC.Web/Decks/*.json` – talie, część projektu i wspólne dla rozgrywek (`actions.json`, `objectives.json`,
  `wonders.json`, `events.json`),
- `src/CoC.Web/saves/cards/hands/<nazwa rozgrywki>.json` – ręce, wydarzenie na stole i stos odrzuconych (poza gitem).

```json
{
  "cards": [
    { "id": "akcja-przyklad", "kind": "Action", "name": "…", "bottomName": "…", "top": "…", "bottom": "…",
      "asAction": true, "cost": { "CultureToken": 1 }, "effect": "CityDevelopment", "battle": "TacticalRetreat" },
    { "id": "cud-przyklad", "kind": "Wonder", "name": "…", "raises": "Gardens",
      "cost": { "Food": 3, "Wood": 4, "CultureToken": 2 }, "top": "…" },
    { "id": "wydarzenie-przyklad", "kind": "Event", "name": "…", "icon": "Przybycie i Najazd Piratów", "top": "…" }
  ]
}
```

```json
{ "hands": { "Blue": ["akcja-przyklad"] }, "event": "wydarzenie-przyklad", "discarded": [] }
```

Pusta karta to samo `id` i `kind`. `kind` to `Action`, `Objective`, `Wonder` albo `Event`. W karcie akcji `top` to efekt poza walką, a `bottom` w walce;
w karcie celów to dwa cele. `name` to nazwa górnej części, a `bottomName` dolnej – w treściach już się ich nie
powtarza. Numeru karty w nazwie też nie ma: pokazuje go dymek po najechaniu na kartę.

W treściach `**słowo**` to słowo kluczowe (pogrubione, z wielkiej litery), `*nazwa*` to nazwa innej karty (kursywa),
a `{…}` to ikona: `{CV}` (miecz z instrukcji), `{Barbarians}` (hełm z rogami), surowiec lub żeton (`{Food}`,
`{Ideas}`, `{CultureToken}`…), jednostka (`{Settler}`, `{Ship}`…), budynek (`{Academy}`…) albo nastrój miasta
(`{Angry}`, `{Happy}`). Ikona zastępuje słowo –
nazwa jest w jej dymku. Taktykę, która zaczyna się od tego, kto może jej użyć („(**Armia**/**Statek**) …”), karta
pokazuje z tym dopiskiem obok nazwy, małą kursywą. Warunek, od którego zaczyna się treść taktyki („Natychmiast:”,
„Po odkryciu, jako Obrońca:”, „Jako Atakujący:”), jest pisany kursywą bez pogrubienia, a na karcie celu moment jej
spełnienia („Faza Podsumowania:”, „Natychmiast:”, „Po …:”) jest pogrubiony, bez kursywy. Zdanie o koszcie
(„Zapłać …, aby zagrać”) albo o momencie zagrania („Zagraj w swojej Turze po …”), od którego zaczyna się treść karty
akcji, stoi osobno pod tytułem, w jego kolorze.
To, jaką akcją jest zagranie
(„Jako Akcja” z `asAction` na karcie akcji, o ile treść sama tego nie mówi, albo „Jako Darmowa Akcja:”,
„Dodatkowa Akcja:” na początku treści), stoi pogrubione i w kolorze na początku pierwszej linii.

Surowce w `cost`: `Food`, `Ore`, `Wood`, `Ideas`, `Gold`, `MoodToken`, `CultureToken`.
`effect` i `battle` mają tylko te karty akcji, których skutki zna aplikacja (tabela wyżej). Karta celu z przepisaną
treścią ma `goal` i `bottomGoal` (lista wartości w [Celach](#cele)).

## IBO – przeciwnik solo

Przy tworzeniu mapy każdy kolor ma swoją kolumnę: kafel z liczbą pól startowych, pod nim **Gracz** albo **IBO**
(Inteligentny Barbarzyński Przeciwnik z nieoficjalnych zasad solo, wersja 1.6) i – przy wybieranych cywilizacjach –
jej nazwę. Kafel **IBO** rozwija listę poziomów od 2 do 6, osobno dla każdego koloru: poziom to liczba celów, które
IBO ma zrealizowane na koniec gry (w skróconej o jeden mniej), a za dwukropkiem stoją akcje, które ma w turze
w kolejnych Wiekach (np. „5: 1/2/2/2/3/3”). Dymek pozycji i wybranego kafla dodaje cele z punktami i Wieki, po
których je realizuje. Dopóki poziom nie jest wybrany, kafel nie ma liczby; wybranie go oddaje kolor IBO. Gdy gra IBO, Cuda
są Wspólne (przełącznik jest włączony i zablokowany), a pierwszy rusza gracz.

**Cele IBO** przypadają mu po równo w kolejnych Wiekach: po Wieku `a` z `n` ma ich zrealizowanych `a × poziom / n`,
zaokrąglone w dół, liczone od początku Fazy Podsumowania. W grze na 6 Wieków poziom 6 daje cel po każdym Wieku,
poziom 5 po II–VI, 4 po II, III, V i VI, 3 po II, IV i VI, a 2 po III i VI. Gdy gra się skończy, dostaje od razu
wszystkie pozostałe. IBO nie dobiera kart celów: spełnione widać jako zakryte karty z punktami w jego kartach i w
liczniku celów pod mapą, liczą się do jego punktów (także przy remisie), a w historii zostaje wpis.

**Akcje w grze na 4 Wieki** – tyle, ile w pierwszych czterech Wiekach tabeli zasad solo:

| Poziom | I | II | III | IV |
| --- | --- | --- | --- | --- |
| 2 | 1 | 1 | 1 | 2 |
| 3 | 1 | 1 | 2 | 2 |
| 4 | 1 | 1 | 2 | 2 |
| 5 | 1 | 2 | 2 | 2 |
| 6 | 1 | 2 | 2 | 3 |

**Dodatkowa akcja za 3. i 4. rozwinięcie grupy** kosztuje IBO kartę akcji. Gdy akcja nie miałaby czego zrobić (np.
nie ma na co wywrzeć wpływu), IBO zatrzymuje kartę.

IBO gra ze wszystkimi wariantami:

| Wariant | Co robi IBO |
| --- | --- |
| **Sam znak** | wykonuje znak z rogu karty; treść nie dotyczy nikogo |
| **Do wyboru** | o swojej karcie rozstrzyga kością: 1–3 sam znak, 4–6 cała karta (zasady solo tego nie mówią) |
| **4 Wieki** | jedna Budowa zaraz po przygotowaniu mapy, przed pierwszą turą gry, w Podsumowaniu dwa darmowe rozwinięcia (drugie z kostką z zapasu), o jeden cel mniej, własna liczba akcji (niżej) |
| **Rzut**, **Cud** | w VII Wieku bierze tyle akcji co w VI |
| **Losowi przywódcy**, **Historia Alternatywna** | przywódcę zawsze losuje – z trzech swojej cywilizacji albo z trzech rozdanych |

**Pierwszy gracz** – gdy wskazuje go IBO, każdy ma równą szansę: przy dwóch graczach rzuca kością (1–3 drugi gracz,
4–6 on sam), a przy trzech i więcej losuje spośród wszystkich.

Zasadę solo „IBO wykonuje tylko znak z rogu, żadna treść karty wydarzenia go nie dotyczy, a to, co dotyczy Ciebie,
jest wykonywane” aplikacja czyta tak:

- IBO niczego z treści karty nie dostaje. Gdy kartę dobierasz Ty, to, co dałaby „innemu graczowi”, którym jest tylko
  IBO, przepada.
- Gdy kartę dobiera IBO, nie wykonuje się poleceń dla dobierającego, a to, co karta daje innemu graczowi, wybranemu
  przeciwnikowi albo wszystkim, przypada Tobie (np. Osadnik z „Wyżu Demograficznego”, świątynia IBO z „Reformacji”,
  pożar idący od jego miasta).
- To, co treść robi Tobie, dzieje się też na korzyść IBO: przy „Reformacji” przejmuje Twoją świątynię (którą –
  rozstrzyga kość).
- Przeciw IBO działa pełna treść: „Koń Trojański” zabiera mu kartę akcji w 1. rundzie, a po „Wielkim Dyplomacie” płaci
  za atak tak jak Ty – opłatę dostaje zaatakowany, IBO też.
- „Zaćmienie Słońca” działa w bitwie z IBO; gdy kartę miałby dostać IBO, jest odrzucana.
- W „Dostatnim Roku” miasta IBO liczą się przy porównaniu.

W turze IBO w miejscu **Zakończ turę** stoją dwa przyciski, **Kontynuuj** i **Przewiń**, a pod nimi kafle kroków
samych:

- **Kontynuuj** – jeden krok: karta razem ze wszystkim, co z niej wynika (w historii pod jej numerem); osobnymi
  krokami są następna karta, koniec tury, bitwa i to, co idzie po decyzji gracza,
- **Przewiń** (dwie strzałki w prawo, jak na odtwarzaczu) – kroki jeden za drugim, bez żadnego czekania,
- **1s**, **3s**, **5s**, **10s** (pod podpisem **Tempo**) – następny krok sam co tyle sekund.

Na zielono jest to, czym idzie tura: włączone tempo albo przewijanie, a gdy nic z tego nie jest wybrane,
**Kontynuuj**. W trakcie przewijania na miejscu **Przewiń** stoi **Zatrzymaj** – kończy je bez robienia kroku.
Przewinięta tura trwa chwilę, więc dopóki przewijanie jest włączone (IBO albo botów), **Zatrzymaj** stoi też w turze
gracza, po prawej od **Zakończ turę**, i wszędzie indziej, gdzie gra czeka na gracza.

Pod tempem, pod podpisem **Akcje**, stoi sześć małych kafli (w skróconej grze cztery) z liczbą akcji IBO w kolejnych
wiekach na jego poziomie trudności; bieżący wiek ma kolor IBO, a od VI wieku jest to ostatni kafel.

Kółka przy nazwie IBO to jego akcje w tej turze: tyle, ile kart daje mu poziom w tym wieku (z dodatkowymi od
przywódcy czy cywilizacji), a każda odkryta karta zapełnia jedno. „Zamach” zagrany przeciw IBO zabiera mu jedną kartę.

Niżej jest Skala IBO z tym, co dają mu cywilizacja i przywódca. Pola Skali to kafle; budynek, który IBO postawi
następny, ma jego kolor (tak samo na Skali pod mapą). Na zwiniętym panelu Skala stoi pionowo na całą szerokość,
a kafle cywilizacji i przywódcy po jednym w rzędzie (na rozwiniętym po dwa).

W Fazie Podsumowania tura IBO pokazuje też listę jej etapów z wyróżnionym bieżącym, opisanych tym, co IBO w nich robi
(zamiast burzenia miasta poprawia nastrój, zamiast zmiany rządów bierze kulturę za Tradycje).

Tryb można zmienić w każdej chwili. Automat staje, gdy gracz ma coś do zrobienia (bitwa, najazd, wybór z wydarzenia,
karta do zatrzymania), i rusza dalej w tym samym tempie, gdy to zrobi – przewijanie tak samo. Wybrane tempo albo
przewijanie zostaje na następne tury IBO, aż do naciśnięcia **Kontynuuj** albo **Zatrzymaj**, otwarcia innej
rozgrywki albo przeładowania strony. Losowania robi aplikacja. Każdy krok jest w historii, a dymek po najechaniu mówi,
skąd się wziął.

Karty na ręce IBO w grze widać zawsze tylko od rewersu, także w jego turze (w Administracji są odkryte). Treść karty,
którą IBO zagrywa w bitwie, widać w panelu bitwy i w dymku w historii; karta odrzucana za dodatkową akcję zostaje
zakryta.

**Skala IBO** w jego turze stoi w lewym panelu pod przyciskami (na wąskim panelu pionowo, lewym końcem u góry). Poza tym
rozwija się pod mapą, tam gdzie plansza rozwinięć i karty: po wybraniu koloru IBO wystarczy kliknąć dowolny jego
surowiec albo żeton (drugie kliknięcie chowa).

Rzutu w bitwie, w której bierze udział gracz, automat nie robi: gracz wybiera, co chce przed nim, i sam klika
„Rzuć kośćmi”.

**Zasięg ataku IBO** widać na mapie, gdy w dolnym pasku wybrany jest jego kolor (w jego turze wybiera się sam, w
swojej wystarczy kliknąć jego zakładkę):

- cień w kolorze IBO i obrys – pola, do których dojdzie armia z któregoś z jego zadowolonych miast; obrys przerywany –
  morze w zasięgu jego flot,
- skrzyżowane miecze na cudzym polu – może tam uderzyć; zielona tarcza – sięga, ale ma za mało jednostek albo
  wstrzymuje go pakt. Oba znaki stoją przy miastach, armiach i flotach graczy, Barbarzyńców, piratów i innych IBO;
  Osadnik – przy samotnych Osadnikach graczy, których usunie jego atak,
- dymek pola mówi, skąd przyszłoby uderzenie i jakimi siłami (np. „2 przeciw 3”).

Po kliknięciu miasta, armii albo floty IBO widać tylko to, co wychodzi z tego pola; gdy wojsko stamtąd nie ruszy,
legenda w rogu mapy mówi dlaczego (miasto niezadowolone albo bez wojska, armia w polu sama nie atakuje). Zasięg liczy
ten sam kod, którym IBO wybiera cel, ale pokazuje, gdzie może uderzyć – sam atak wymaga jeszcze karty z akcją Ataku.
W bitwie, którą zaczął IBO, legendy nie ma.

Po „Wymianie technologii” z IBO dostaje ono swój Rozwój na początku własnej tury.

IBO z cywilizacją ma jej nakładkę zamiast zdolności z plansz: każdą dostaje, gdy ma dość Rozwojów w danej kategorii
(albo formę rządów), a Przywódca działa, póki stoi na mapie. Przy Skali widać te zdolności jako kafle takie jak na
planszy Rozwojów: świecące już ma i w drugim wierszu mają skrót działania ze znakami, pozostałe mówią, czego im
brakuje, a dymek opisuje działanie w całości. Kafel Przywódcy zajmuje całą szerokość panelu. Dolny panel też pokazuje
IBO jego wersje zdolności i Przywódcy, a nie te z plansz. Aplikacja stosuje też wyjątki z zasad solo dla zdolności
cywilizacji i Przywódców gracza przeciw IBO.

**Fortel IBO-Japonii** rzuca kością, gdy zagrywasz kartę akcji (nie w bitwie) w pobliżu jego miast; na 5 albo 6
karta zawsze wraca na rękę, nigdy nie jest odrzucana. Przy karcie zagrywanej z przycisku i przy karcie, która sama
daje Rozwinięcie, przepadają za to akcja i cena. Przy karcie dokładanej do innej akcji (Żniwa przy Zbiorach, Rozbudowa Miasta, synergie przy
Rozwinięciu, Zachwyt Kulturowy) akcja się nie wykonuje i nic nie kosztuje – robisz ją od nowa bez karty. Anulowanej
karty nie można użyć ponownie do końca tury. Rzutu kością nie da się cofnąć.

## Bot – komputerowy gracz

W kolumnie koloru przy tworzeniu mapy można wybrać **Bot** (obok **Gracz** i **IBO**), a z listy jego rodzaj:

- **szybki** – rusza się od razu: ocenia każdy ruch po tym, co daje (opisany niżej),
- **myślący** – próbuje ruchów na kopii gry i planuje całą turę (też niżej); myśli zwykle do sekundy,
- **dworski** – wyrósł z myślącego, ma wagi dobrane grą, mocniej pilnuje nastroju i pokazuje swoje **rozeznanie** w
  położeniu (też niżej); początek kolejnej generacji.

Nie mają wspólnego kodu. W jednej partii można postawić je przeciwko sobie i porównać; rodzaj widać na kaflu koloru i
po najechaniu na ikonę robota na liście graczy. W przeciwieństwie do
IBO bot gra na tych samych zasadach i ma te same możliwości co człowiek: te same akcje, karty, cele i wydarzenia, własne
surowce i rękę. Wie tylko to, co wiedziałby człowiek przy stole – nie zagląda w cudze karty, w kolejność talii ani w
nieodkryty teren. Kolorów botów może być dowolnie wiele, także same boty, i można je mieszać z ludźmi i IBO. Na liście
graczy bot ma ikonę robota.

Skąd się wzięły te trzy, jakie boty były wcześniej i co można w nich jeszcze zrobić, opisuje [Bots.md](Bots.md).

Zapis gry trzyma bota jako **wersję** (`1.0.0` – szybki, `5.2.0` – myślący, `6.2.0` – dworski), więc nazwy można kiedyś zmienić bez
psucia zapisów. O tym, który to bot, mówi pierwsza liczba (jego generacja); druga rośnie, gdy zmienia się jego gra.
Bot, którego już nie ma, oddaje kolor szybkiemu.

Na czas myślenia bota myślącego strona uruchomiona na komputerze, która kazała mu się ruszyć, nie reaguje na
kliknięcia. W przeglądarce oddaje on stronie sterowanie w trakcie myślenia.

**Kiedy się rusza:** zawsze, gdy stół czeka na bota – w jego turze, w Fazie Podsumowania, a w cudzej turze w bitwie,
przy wymianie czy pytaniu karty. W miejscu **Zakończ turę** pojawiają się wtedy przyciski jak przy IBO:

- **Kontynuuj** – jeden ruch bota,
- **Przewiń** – ruchy jeden za drugim, bez czekania na nic poza myśleniem bota; trwa, aż gracz ma coś do zrobienia
  (po jego decyzji idzie dalej sam) albo gra się skończy, a **Zatrzymaj** w tym samym miejscu je wyłącza,
- **1s**, **3s**, **5s**, **10s** (pod podpisem **Tempo bota**) – następny ruch sam co tyle sekund.

W trakcie przewijania (botów i IBO) lewy panel nie pokazuje tego, co i tak by tylko mignęło – karty wydarzenia,
bitwy, najazdu, listy etapów ani tarcz z wartościami dla bota – i nie zmienia szerokości, więc **Zatrzymaj** stoi w
jednym miejscu. Wszystko, co się stało, jest w historii.

Tempo i przewijanie bota należą do partii, nie do karty przeglądarki: włączone w jednej, działają też w drugiej, a
tempo nie przyspiesza przez to gry.
Ręka bota leży zakryta, a tego, o co gra pyta bota, człowiek nie może kliknąć. Gdy w turze bota decyzję ma podjąć
człowiek, bot czeka. Ruchy bota są w historii tak jak ruchy graczy.

Gdy przy stole nie ma żadnego człowieka, to, co karta IBO każe komuś rozstawić (najazd Barbarzyńców), i rzuty w bitwie
Barbarzyńców z IBO wykonuje bot: ten, którego jest tura, a w turze IBO pierwszy w kolejce.

**Gdy grają same boty** (przy stole nie ma człowieka, IBO może być), nie ma przed kim niczego ukrywać, więc w turze
bota jego panel wygląda jak panel gracza: akcje, miasta, budynki, plansza rozwinięć, a jego karty leżą odkryte (karty
pozostałych botów zakryte). W lewym górnym rogu akcji, zdolności, czynności miasta, budynku, Cudu i rozwinięcia stoi
tarcza z wartością, jaką ma to dla bota, w PZ: biała z brzegiem w jego kolorze, a zapełniona tym kolorem tam, gdzie nic
nie jest warte więcej. Po wybraniu jednostek do ruchu taka tarcza stoi też na każdym polu, na które mogą iść: tyle wart
jest dla bota ruch właśnie tej grupy, także takiej, jakiej sam by nie złożył. `✕` – zasady na to pozwalają, ale bot teraz tego nie zrobi (np. obniżyłoby to nastrój miasta); `?` – bot
jeszcze tego nie liczy, bo najpierw czeka co innego (np. karta Wydarzenia). Dopóki tempo nie jest włączone, akcje można
rozwijać i wskazywać miasta na mapie, żeby obejrzeć wartości, ale nic nie da się w ten sposób zrobić za bota:
zatwierdzenie po prostu nie działa. Stan gry poprawia się jak zawsze w Administracji.

**Jak gra bot szybki:** nie przeszukuje drzewa gry, tylko ocenia każdy możliwy ruch po tym, co daje od razu, według rad z
[Strategy.md](Strategy.md): zakłada kolejne miasta i szuka dla nich dobrych pól, buduje, rozwija się, podnosi nastrój,
werbuje obrońców, gdy zagraża mu cudze wojsko, atakuje, gdy to się opłaca, zbiera to, czego mu brakuje. Za
najcenniejsze uważa akcje, bo tych jest najmniej, a surowce liczy jako akcje potrzebne, żeby je zebrać. Dlatego
dodatkowo waży, o ile akcji ruch przybliża go do **celu** z własnej karty albo do **cudu**, którego kartę ma: woli
Rozwinięcie domykające cel, zbiera to, czego cel wymaga, i niechętnie wydaje to, co jest mu potrzebne na cud.
Liczy w ten sposób cele o rozwinięciach, budynkach, miastach, liczbie jednostek i zapasach. Cele wymagające bitew albo
ustawienia jednostek na mapie spełnia tylko przy okazji. Poziomów trudności nie ma.

Z własnej woli robi tylko to, co coś daje: ruch, którego tarcza pokazywałaby 0,0 lub mniej, pomija i kończy turę.
Na odpowiedzi, których żąda stół, odpowiada zawsze. Przy **Handlu Wymiennym** porównuje to, co dostanie, z tym, co
oddana karta może jeszcze przynieść.

**Karty, Podatki, zdolności przywódców i cywilizacji** wycenia według tego, co dają w tej chwili, po odjęciu kosztu
i wartości samej karty. Na przykład Dobrych Pomysłów nie zagrywa, gdy nie ma już miejsca na pomysły, a Bohaterski
Generał jest wart tyle, ile zyska nastrój wskazanych miast. Szpiegów i Kalendarza nie używa, bo nie korzysta z tego,
co by zobaczył. Podatki bierze w tym, czego ma najmniej.

**Kartę w bitwie** kładzie tylko wtedy, gdy zmienia ona wynik rzutu na tyle, że warto ją teraz oddać: liczy szanse
rundy z nią i bez niej oraz to, co jest do zdobycia lub do stracenia. Karty przeciwnika leżącej zakrytej nie zna.

**Karty celu** nie oddaje – za Wielki Posąg, w Handlu Wymiennym ani w wymianie z graczem – gdy cel jest spełniony albo
bliski spełnienia (zostają mu mniej więcej do 4 akcji). Gdy musi którąś odrzucić, wybiera najmniej obiecującą.

- **Rozbudowa miast** liczy się tym bardziej, im więcej tur zostało: większe miasto daje więcej przy każdym zbiorze
  i werbunku. Kolejną osadę bot ceni wyżej, gdy bez niej żadne miasto nie urośnie, a niżej, gdy jest co rozbudować.
- **Nastrój:** nie aktywuje miasta drugi raz w turze, bo to obniża nastrój – chyba że tak ratuje miasto przed
  prawdopodobną utratą (werbunek obrońców, Forteca), stawia w nim cud albo to ostatnia tura gry.
- **Dwa główne miasta** (największe) są przed resztą: rozbudowuje je i utrzymuje Zadowolone, nastrój podnosi przed
  rozbudową (mniejsze miasto kosztuje mniej żetonów), trzyma dla nich żetony nastroju, a gdy karta każe komuś
  obniżyć nastrój, wybiera mniej ważne miasto.
- **Barbarzyńcy:** obok każdej ich armii, która sąsiaduje z jego miastami, chce mieć choć jedno miasto zdolne ją
  odeprzeć – werbuje tam, przesuwa wojsko albo stawia Fortecę. Gdy sam rozstrzyga o ich marszu, na swoje miasta
  kieruje je tam, gdzie przegrają, a na cudze tam, gdzie wygrają.
- **Osadników** rozsyła w różne strony, żeby odkrywać więcej pól. Przez pierwsze dwa Wieki nigdy nie prowadzi dwóch na
  to samo pole; później tylko z eskortą w razie zagrożenia albo po Szlaki Handlowe.
- **Odkrywanie:** woli wejść na nieodkryty kafel niż iść na znane pole, zwłaszcza gdy kafel leży przy jego największym
  mieście – chyba że pilnie potrzebuje kolejnej osady: ma już czym zapłacić za budynek, a żadne miasto nie może urosnąć.
- **Miejsce dla największego miasta:** nowa osada tuż obok jest łatwiejsza do obrony, ale zabiera pole. Bot zagląda,
  czy temu miastu zostaje 4–6 pól do zbierania (z Hodowlą także o 2 dalej) i czy nie straci żadnego surowca, przede
  wszystkim Żywności, ale rozstrzyga tym tylko między miejscami poza tym podobnymi – pomiar nie pokazał, żeby
  większa waga pomagała.
- **Niszczenie** (np. Trzęsienie Ziemi) waży to, co karta płaci, przeciw temu, co dany element dałby do końca gry. Na
  początku oddaje tylko tyle, ile musi. Za element pod cudzym Wpływem Kulturowym płaci się temu, pod czyim jest wpływem,
  więc to liczy przeciw sobie.
- **Bitwę** liczy przed atakiem dokładnie (wszystkie wyniki rzutów): straty jednostek przelicza na surowce potrzebne,
  żeby je odtworzyć, i uwzględnia, co stanie się z miastem, które opuści.
- **Punkty przeciwnika:** zdobycie miasta albo budynku to także jego strata. W grze dwuosobowej waży tyle co własny
  zysk, przy większej liczbie graczy mniej, a najwięcej wobec tego, kto ma szansę wygrać (punkty i cele, które jeszcze
  może spełnić – zgadywane tylko z tego, co widać na stole).
- **Darmowe akcje:** marsz kilku grup za jedną akcję, akcje ponad trzy i Rozwinięcia, które dają je później, mają
  dodatkową wartość.

**Wymiana:** bot sam nie proponuje wymiany, a na cudzą zgadza się tylko wtedy, gdy dostaje co najmniej dwa razy tyle,
ile oddaje.

**Karta wydarzenia:** własną bot zatrzymuje, gdy go na to stać; cudzą, której dobierający nie zatrzymał, tylko gdy ma
co najmniej 4 żetony kultury. Jeśli bot dobrał kartę, której nie zatrzymuje, a może to zrobić człowiek, czeka na jego
decyzję: przycisk zatrzymania albo **Rozpatrz**.

**Bot myślący** działa inaczej:

- **Ocenia stoły, nie ruchy:** każdy ruch, jaki może wykonać, robi na kopii gry i ocenia, co z niego wyszło – punkty
  na stole plus to, co jeszcze może je przynieść (zbiory, miasta, rozwinięcia, wojsko, karty, bliskość celów i cudów),
  z innymi wagami na początku i na końcu gry. W kopii nie ma cudzych kart, talia jest przetasowana, a zakryte kafle
  losowe.
- **Planuje całą turę:** szuka najlepszego ciągu ruchów na wszystkie akcje naraz (14 najlepszych planów na każdym
  kroku). Ruch zależny od kości, talii albo zakrytego kafla próbuje kilka razy i bierze średnią, a dalszy ciąg planuje
  dopiero, gdy wynik jest znany.
- **Liczy ocenione stoły, nie czas,** więc gra tak samo na szybkim i na wolnym komputerze. Zegar (5 s) przerywa
  myślenie tylko na bardzo wolnym, a bot ma wtedy i tak zaplanowaną całą turę.
- **Nie przeczekuje tur:** nie kończy tury, póki ma akcję, z której coś wynika i której nie zabraniają mu zasady.
  Tury nie odpuszcza też w całości: gdy przed pierwszą akcją zasady nic nie zostawiają, bierze to, co inaczej
  pominąłby (np. drugą aktywację miasta albo ruch bez celu), byle nie atak bez przewagi.
- **Cele płacone surowcami** („Drewno!”, „Żywność!” itd.) spełnia od razu, gdy tylko może – 2 PZ są warte więcej niż
  to, co się za nie płaci.
- **Droga do celu z ręki:** rozwinięcie, które dopiero otwiera taką drogę (budynek liczony w celu, port dla floty,
  targowisko dla słoni i jazdy, dwa rozwinięcia przed formą rządów), jest dla niego warte więcej.
- **Miasta nie burzy** za sztukę złota w Fazie Podsumowania, także zagrożonego.
- **Cud w zasięgu:** cud z karty, który da się wznieść akcjami tej i następnej tury (brakujące rozwinięcia, nastrój,
  zbiory, sama budowa; żetonów kultury musi już starczać), jest coś wart już teraz – tym więcej, im mniej akcji brakuje
  – więc bot robi pierwsze kroki do niego.

Trzyma się też zasad gracza:

- **Zapas w obronie i w ataku:** gdy do miasta może dojść cudze wojsko (gracza z Taktyką z odległości do 2 pól,
  Barbarzyńców z sąsiedniego), chce mieć w nim o 1 obrońcę więcej, niż ono liczy (Forteca liczy się za jednego), i nie
  osłabiać go dla ataku. Atakować chce co najmniej o 1 jednostką więcej, niż stoi na polu (o 2 przy Fortecy), i wysyła
  tylu, ilu może odejść bez osłabiania miasta.
- **Miasta:** nowe ceni wysoko, a dobre miejsce na miasto liczy tylko dla jednego osadnika, więc drugiego nie trzyma
  po to samo.
- **Miejsce na nowe miasta:** trzecie i każde następne zakłada tylko tam, gdzie sięga lądu spoza kafli startowych, przy
  którym nie ma jeszcze jego miasta, a największemu miastu zostawia obok co najmniej 2 wolne pola do zbierania. W
  ostatniej turze gry obu ograniczeń nie ma, a pierwszego nie ma też na mapie, na której od początku nie było czego
  odkrywać.
- **Nastrój:** nie obniża nastroju największego miasta drugą aktywacją (także postawieniem cudu) ani odpowiedzią na
  kartę, gdy ma inną możliwość – chyba że miasto jest zagrożone utratą, a ruch je broni, albo to ostatnia tura gry.
  Drugą aktywację mniejszego miasta robi tylko wtedy, gdy daje ona wyraźnie więcej niż cokolwiek innego, albo gdy w
  turze nie zrobił jeszcze nic.
- **Osadników** prowadzi osobno: w pierwszych Wiekach nigdy dwóch na to samo pole, później tylko z eskortą.
- **Pierwszy gracz:** wskazuje siebie, a przed ostatnim Wiekiem – tak, żeby grać jako ostatni. Czasem (z Irygacją,
  Higieną i Mitami, z bezpieczną przewagą żetonów i czymś do zrobienia) gra ostatni także wcześniej, by potem wykonać
  6 akcji z rzędu.

**Bot dworski** planuje turę tak jak myślący (ma własną kopię jego kodu), a różni się tym:

- **Wagi dobrane grą** (`BotArena breed`): wyżej ceni miasta, budynki, zbiory, spełnione cele i to, że sam wskazuje
  pierwszego gracza, a niżej zapasy surowców i wojsko.
- **Nastrój:** żadnego miasta, nie tylko największego, nie aktywuje drugi raz w turze – chyba że werbuje żołnierzy
  albo stawia Fortecę w mieście zagrożonym utratą, albo to ostatnia tura gry; cud wolno postawić kosztem nastroju
  mniejszego miasta. Na kartę gniewa miasto tylko, gdy nie ma innej odpowiedzi, a największe w ostateczności.
- **Desanty:** za zagrożenie miasta uważa też wojsko, które mogą pod nie podwieźć cudze statki.
- **Dalsze zyski:** widzi wartość swoich szlaków handlowych i z góry gromadzi surowce na cud z karty.
- **Tura naprzód:** sześć najlepszych planów rozgrywa jeszcze o swoją następną turę (pozostali w niej nic nie robią) i
  dolicza to, co by mu przyniosła. Gdy kończy mu się czas na myślenie, pomija ten krok.

Liczy też o pozycji kilka rzeczy, na których mają się później opierać jego cele. Gdy przy stole jest taki bot, w
prawym panelu, nad historią, stoi **Rozeznanie** dla koloru wybranego na dolnym panelu – także
gracza, żeby dało się sprawdzić, czy liczy dobrze. Nagłówek je zwija; w wąskim oknie jest zwinięte od początku.

- **Tempo:** tury do końca (z tą, która trwa), akcje ekstra za żeton (ile z nich opłacają posiadane żetony i ile ich
  jest) i surowce ze szlaków co turę.
- **Zbieranie:** najwięcej każdego surowca z jednej akcji, najwięcej w sumie z jednej akcji i z całej tury (trzy akcje,
  żadne miasto dwa razy, Podatki jako jedna z nich).
- **Do celów i cudów:** ile akcji brakuje – budowy, werbunki, ruchy, rozwinięcia i zbiory na nie. `✔` – spełnione,
  `?` – nie da się policzyć, `⚔` – tyle, żeby móc stoczyć bitwę. Tylko dla kart, które wolno widzieć.
- **Państwo:** miasta i ich nastroje, dobre miejsca na miasto (na odkrytych polach, do 3 od miast i osadników) i żetony
  do wskazania pierwszego gracza wobec najlepszego rywala.
- **Zagrożenia miast:** kto i za ile akcji może podejść z co najmniej równą siłą (Barbarzyńcy: z ilu pól).
- **Armie w pobliżu:** cudze wojska poza miastami, do 2 pól od jego miast, i ile akcji trzeba, żeby pobić je jedną
  jednostką więcej.
- **Najlepszy podbój:** cudze miasto dające najwięcej punktów (z uwzględnieniem szansy) na akcję: akcje, werbunek,
  szansa, straty i złoto, punkty.

Wojsko idzie lądem (o pole na ruch) albo morzem: wsiada na statki swojego morza, płynie i wysiada (z Nawigacją także
dookoła mapy); bez statków liczy się port, w którym da się je zwerbować. Morzem dojdzie tylko tyle jednostek, ile
mieszczą statki, i taka droga jest oznaczona `⚓`. To szacunki: pomijają drogi i teren, który zatrzymuje marsz,
nieodkryte pola uchodzą za ląd, a te same surowce mogą być policzone dwa razy.

## Zapis gry

Każda rozgrywka ma nazwę i własny plik w `src/CoC.Web/saves` (poza gitem). Otwarta zapisuje się sama po każdej
zmianie i wraca po odświeżeniu strony oraz po restarcie aplikacji. Pierwsza nazywa się `game`.

Przycisk **Nowa gra** w górnym pasku otwiera pole na nazwę z przyciskami nowej rozgrywki i kopii, a **Wczytaj** – listę
rozgrywek w dwóch zwijanych częściach: **Wczytaj** (rozwinięta na start) i pod nią **Zakończone**. Przy zakończonej grze widać, kto grał (od zwycięzcy w dół, w kolorze
gracza ludzik, hełm IBO albo znak bota; po najechaniu jego punkty, a u IBO także poziom), ikony włączonych wariantów i puchar z wynikiem zwycięzcy w jego kolorze
(opisy po najechaniu). Przyciski:

- **Wczytaj** przy rozgrywce na liście przełącza na nią,
- **Nowa gra** zaczyna od standardowego układu pod podaną nazwą, nie ruszając pozostałych,
- **Zapisz jako** robi kopię otwartej pod nową nazwą i dalej gra się na kopii,
- **Od nowa** (w rozgrywce) wraca do tworzenia mapy: po scenariuszu układa ten sam scenariusz, inaczej standardowy
  układ dla tylu graczy, ilu grało; ich kolory i cywilizacje, to, co stoi na polach startowych, i przełącznik
  ograniczeń zostają,
- **kosz** obok rozgrywki usuwa jej plik po potwierdzeniu, bez możliwości odzyskania (otwartej nie da się
  usunąć – najpierw wczytaj inną).
- Przycisk ze strzałką przy rozgrywce pobiera ją razem z kartami do pliku `<nazwa>.json`. **Importuj z pliku** pod
  listą dodaje taki plik, a także zwykły zapis z folderu `saves` (wtedy bez kart), jako nową rozgrywkę: niczego nie
  nadpisuje, a zajęta nazwa dostaje numer. Kroki do cofnięcia nie przechodzą.

Poza tym:

- **Od nowa**, układy **2**/**3**/**4** i **Wyczyść mapę** zmieniają tylko otwartą rozgrywkę.
- Obok pliku rozgrywki leży plik `.undo` z krokami do cofnięcia (do 50). Pasuje tylko do zapisu, przy którym
  powstał – po ręcznej zmianie pliku rozgrywki jest pomijany.
- Zapisów sprzed odkrywania mapy kaflami (formaty 1–3) aplikacja już nie wczytuje.
- Historia zapisuje się jako kody wpisów z parametrami (np. `{"code":"FoundsCity","args":["M2"]}`), a polskie zdanie
  powstaje dopiero przy wyświetlaniu, w jednym miejscu (`src/CoC.Shared/Game/LogPolish.cs`). Wpisy z rozgrywek
  zapisanych wcześniej gotowymi zdaniami wczytują się i pokazują bez zmian. Kody (`LogCode`) i wartości list
  w parametrach są w zapisie po nazwie, więc nie zmienia się ich nazw. Wpis, którego mimo to nie da się
  odczytać, pokazuje się jako „(wpis, którego nie da się odczytać)”: gra wczytuje się normalnie, a jego zapis
  zostaje w pliku bez zmian. Starsza wersja aplikacji nie otworzy rozgrywki zapisanej przez nowszą.
- Wszystkie karty przeglądarki (także na różnych ekranach) pracują na tej samej rozgrywce w pamięci, więc ruch
  jednego gracza widać od razu u pozostałych.
- Rozgrywka usunięta w jednej karcie znika też z pozostałych: te, które miały ją otwartą, przechodzą na aktualną,
  a usunięta nie wraca na dysk.
- Pliku, którego nie da się wczytać, aplikacja nie usuwa ani nie nadpisuje nową rozgrywką o tej nazwie. Jeśli
  to ostatnio otwarta, przy starcie odkłada go obok jako `….unreadable-….json`.
- Inną lokalizację można wskazać ustawieniem `SavePath` (plik pierwszej rozgrywki; pozostałe stoją obok niego):

```powershell
dotnet run --project src/CoC.Web -- --SavePath C:\gry\coc.json
```

### Zapis w przeglądarce

W wersji w przeglądarce rozgrywki i karty leżą w jej pamięci (IndexedDB): na tym komputerze i w tej przeglądarce.
Przetrwają odświeżenie i zamknięcie, ale znikną z wyczyszczeniem danych witryny, a przeglądarka może je też usunąć,
gdy brakuje miejsca – ważną rozgrywkę warto pobrać do pliku. Tak samo przenosi się grę między serwerem
a przeglądarką: pobranie w jednym, import w drugim. Karty przeglądarki z otwartą grą widzą swoje zmiany po chwili.
Gdy przeglądarka odmówi zapisu (np. brak miejsca albo zablokowane dane witryn), u góry stoi
„Nie udało się zapisać rozgrywki.”.

## Gra we dwóch przez Google Drive

Tylko w wersji w przeglądarce (np. na GitHub Pages). Każdy gra na swoim urządzeniu, a rozgrywka leży w jednym pliku
na Dysku Google gospodarza. Żaden serwer gry nie jest potrzebny: strona rozmawia z Google prosto z przeglądarki
i prosi tylko o zakres `drive.file`, czyli widzi te pliki, które sama utworzyła albo które jej wskazano. Bez
wpisanych kluczy nic się nie zmienia, a skrypty Google w ogóle się nie ładują.

### Konfiguracja w Google Cloud

Robi to raz gospodarz; przeciwnik nic nie konfiguruje.

1. W <https://console.cloud.google.com/> utwórz projekt i zanotuj jego **numer** (*Project number*, same cyfry – na
   stronie głównej projektu).
2. **APIs & Services → Library**: włącz **Google Drive API** i **Google Picker API**.
3. **Google Auth platform** (dawniej *OAuth consent screen*): w **Branding** nazwa aplikacji i adres do kontaktu,
   w **Audience** typ **External** i **publikacja** aplikacji (*Publish app*) – w trybie testowym zalogują się tylko
   konta wpisane jako testerzy. W **Data Access** dodaj zakres `.../auth/drive.file`; nie wymaga on weryfikacji
   przez Google.
4. **Clients → Create client**, typ **Web application**: w **Authorized JavaScript origins** wpisz
   `https://imrihil.github.io` (do prób na swoim komputerze także `http://localhost:5293`). Sekret klienta nie jest
   potrzebny; zanotuj **Client ID**.
5. **APIs & Services → Credentials → Create credentials → API key**, i ogranicz klucz:
   - *Application restrictions → Websites*: `https://imrihil.github.io/*` **oraz** `https://docs.google.com/*` – bez
     tego drugiego okno wyboru pliku mówi „API developer key is invalid” (do prób lokalnych dodaj
     `http://localhost:5293/*`),
   - *API restrictions*: **Google Picker API** (gdyby okno wyboru pliku mimo to odmawiało, dodaj Google Drive API).

**Client ID**, **klucz API** i **numer projektu** wpisuje się w aplikacji (przycisk **Drive** w górnym pasku). Zostają
w pamięci przeglądarki (`localStorage`); w repozytorium ich nie ma i nie powinno być.

### Jak grać

1. Gospodarz zatwierdza mapę rozgrywki z co najmniej dwoma graczami (ludźmi), otwiera **Drive**, wpisuje klucze,
   zaznacza kolory przeciwnika, wpisuje jego adres Google i naciska **Zaloguj i udostępnij**. Na jego Dysku powstaje
   plik „*nazwa gry* – Clash of Cultures.json”, a przeciwnik dostaje od Google wiadomość o udostępnieniu.
2. Gospodarz kopiuje **link zaproszenia** i wysyła go przeciwnikowi. Link niesie klucze gospodarza i wskazanie pliku
   w części po `#`, której przeglądarka nie wysyła do żadnego serwera.
3. Przeciwnik otwiera link (część z kluczami od razu znika z paska adresu), wybiera **Przyjmij** – klucze zapisują
   się u niego – potem **Zaloguj i wybierz plik**: loguje się kontem, któremu udostępniono grę, i wskazuje plik
   w oknie Google.
4. Dalej każdy gra swoimi. Przy cudzym ruchu panel mówi „Ruch: …”. Kropka na przycisku **Drive**: zielona – Twój
   ruch, szara – ruch przeciwnika, pomarańczowa – coś przeszkadza (powód stoi w komunikacie pod paskiem). Gdy ruch
   jest Twój, tytuł karty przeglądarki zaczyna się od „●”. Zmiany przychodzą po kilku sekundach.

Na dwóch urządzeniach:

- Każde pokazuje tylko swoje karty i pozwala działać tylko za swoje kolory – także poza swoją turą (obrona w bitwie,
  wymiana, zatrzymanie karty wydarzenia; o kartę pytani są po kolei). Po rundzie bitwy atakujący czeka, aż obrońca
  z Dido albo Wiriatusem zdecyduje albo powie, że nic nie robi. Boty i IBO prowadzi przeglądarka gospodarza, więc
  żeby ruszały, musi być otwarta. Administracja też jest tylko u gospodarza.
- **Cofnij** działa, dopóki przeciwnik nic nie zrobił. Gdy obaj zrobią coś naraz, zostaje to, co pierwsze trafiło do
  pliku, a drugi stan odkłada się jako osobna rozgrywka „… – odłożone”.
- Logowanie Google wygasa mniej więcej po godzinie, a także po odświeżeniu strony – wtedy **Zaloguj**. Do tego czasu,
  tak samo jak bez sieci, ruchy czekają w przeglądarce i nic nie ginie. Kopia gry zostaje w przeglądarce każdego,
  a **Odłącz grę** tylko przerywa synchronizację.
- Przed zapisem strona sprawdza, czy plik się nie zmienił, ale Drive nie ma zapisu warunkowego: przy dwóch ruchach
  w tej samej sekundzie jeden może nadpisać drugi.
- **Plik zawiera całą grę razem z kartami przeciwnika** – to gra na zaufaniu.

### Próby bez Google

`tools/FakeDrive.cs` udaje Drive'a na własnym komputerze (pliki trzyma w pamięci, wpuszcza każdego):

```powershell
dotnet run tools/FakeDrive.cs -- --urls http://localhost:5310
```

W konsoli strony gry wpisz `localStorage.setItem('coc.drive.fake', 'http://localhost:5310')` – działa tylko pod
`localhost` i `127.0.0.1`, które są dla przeglądarki dwoma osobnymi „urządzeniami”. Zamiast prawdziwych kluczy
wystarczą wyglądające jak klucze.

## Język

Przycisk **PL / EN** w górnym pasku przełącza aplikację między polskim (domyślnym) a angielskim. Wybór pamięta
przeglądarka (ciasteczko `coc.lang`), a strona po przełączeniu wczytuje się od nowa – rozgrywka zostaje, ginie tylko
niezatwierdzony wybór, np. w połowie składana akcja, więc gdy taki jest, przycisk najpierw pyta. Język nie należy do rozgrywki: w zapisie stoją te same kody
i polskie nazwy bez względu na to, w jakim języku się gra, więc każdy zapis otwiera się w obu. Wyjątkiem są
wpisy historii z rozgrywek sprzed zapisywania kodami – to gotowe polskie zdania i takie zostają. Imiona rozgrywek
są, jakie je nadano.

Dla piszących kod: każdy napis ma obie wersje obok siebie, `Tr("polski", "English")`, a w tabelach tworzonych raz –
`Both("polski", "English")` (`src/CoC.Shared/Lang.cs`). Karty w `Decks` mają angielskie brzmienie w polu `en`.
Terminy trzyma [`src/CoC.Shared/Glossary.md`](src/CoC.Shared/Glossary.md), a `TranslationTests` nie przepuszcza
napisu bez angielskiej wersji ani karty bez `en`.

## Publikacja na GitHub Pages

Akcja `.github/workflows/deploy.yml` po wypchnięciu do `main` zmian w katalogu `src` (poza samymi plikami `.md`) uruchamia
testy, publikuje `CoC.WebAssembly` z kompilacją AOT (boty liczą w niej kilka razy szybciej) i wstawia wynik na gałąź
`gh-pages`. Całość trwa ok. 10 minut; lokalnie publikuje się bez niej, a z nią po
`dotnet workload install wasm-tools` (SDK 10) i z `-p:RunAOTCompilation=true`. Można ją też uruchomić ręcznie (**Actions →
Deploy to GitHub Pages → Run workflow**). Raz, po pierwszym udanym przebiegu, trzeba w repozytorium na GitHubie:

1. wejść w **Settings → Pages**,
2. w **Build and deployment → Source** wybrać **Deploy from a branch**,
3. w **Branch** wybrać `gh-pages` i folder `/ (root)`, po czym nacisnąć **Save**.

Gra będzie pod <https://imrihil.github.io/CoC/>, a pierwsze wejście pobiera ok. 9 MB. Strona jest
publiczna (repozytorium prywatne ma Pages tylko w płatnym planie). Jeśli akcja nie może zapisać gałęzi,
w **Settings → Actions → General → Workflow permissions** trzeba wybrać **Read and write permissions**.

## Struktura

- `src/CoC.Shared/Game` – model planszy, ograniczenia ustawiania, logika rozgrywki i zapis gry; `GameState` jest
  podzielony na pliki według tematów (`GameState.Setup.cs`, `.Pieces.cs`, `.Recruiting.cs`, `.Battle.cs`, `.Chores.cs`…), a
  `ActionFlow` (składanie akcji z kliknięć) tak samo. Na co czeka stół i kto ma zdecydować, mówi jedno
  miejsce: `GameState.Pending.cs` – nowy rodzaj wyboru dopisuje się tam
- `src/CoC.Shared/wwwroot/css` – style, po pliku na temat; kolejność dołączania ma znaczenie i jest wypisana w dwóch
  miejscach: `src/CoC.Web/Components/App.razor` i `src/CoC.WebAssembly/wwwroot/index.html`
- `src/CoC.Shared/Components` – interfejs (plansza w SVG, panele); panele działające przez `ActionFlow` dziedziczą po
  `FlowPanel`
- `src/CoC.Shared` to biblioteka Razor ze wszystkim, co wspólne; `src/CoC.Web` uruchamia ją na serwerze (Blazor
  Server; tu też talie w `Decks` i zapisy w `saves`), a `src/CoC.WebAssembly` – w przeglądarce (te same talie
  wbudowane w program, zapisy w IndexedDB przez `BrowserFiles.cs` i `wwwroot/storage.js`)
- `src/CoC.Shared/Online` – gra przez plik na Google Drive: wywołania Drive, plik gry i synchronizacja, klucze
  i zaproszenie; po stronie przeglądarki `wwwroot/drive.js` i `BrowserDrive.cs` w `src/CoC.WebAssembly`
- `tools/BotArena` – całe partie botów bez interfejsu, do mierzenia zmian w botach (opis w jej `README.md`)
- `tools/FakeDrive.cs` – atrapa Google Drive do prób na własnym komputerze
- `tests/CoC.Tests` – testy modelu. W `Fixtures` leżą zapisy z wcześniejszych wersji, które łapią zgubioną właściwość
  i przemianowaną wartość w zapisie; nie generuje się ich od nowa po to, żeby test przeszedł
