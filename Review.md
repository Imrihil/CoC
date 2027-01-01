# Co zostało do zrobienia

Stan na 1.01.2027, tylko sprawy otwarte. Ścieżki są od `src/CoC.Shared`. „Mała” praca to pojedyncze godziny, „średnia” –
około dnia, „duża” – więcej. Pomysły na rozwój botów są w [Bots.md](Bots.md).

## Do sprawdzenia w grze

- **Gra we dwóch przez Google Drive** nigdy nie działała z prawdziwym Google, tylko z atrapą (`tools/FakeDrive.cs`).
  Trzeba założyć klucze (jak – w README) i rozegrać pierwszą partię na dwóch urządzeniach.
- **Zawieszenie strony na telefonie** pod koniec partii bota z IBO: poprawione to, co na to wyglądało (gra stawała, gdy
  przy stole nie było człowieka), ale nie ma pewności, że to było to. Jeśli wróci, potrzebny będzie zapis partii.
- **Bitwa człowieka z botem przy Dydonie i Wiriacie:** poprawka blokady panelu bitwy jest sprawdzona tylko testami.

## Do rozstrzygnięcia

- **Angielskie terminy** w `Glossary.md` czekają na potwierdzenie.
- **Potwierdzanie akcji** (12. propozycja interfejsu) – odłożone do przemyślenia.
- **Wąskie telefony:** poniżej 430 px strona przewija się w bok (tak jest ustawiona w `base.css`). Czy ma się mieścić
  bez przewijania?

## Porządki i ryzyka

| Co | Po co | Praca |
| --- | --- | --- |
| `TurnPanel` przy każdym odświeżeniu liczy, które akcje są możliwe, także przy przeciąganiu jednostek. Zapamiętać wynik do następnej zmiany. | płynność w dużej grze (nie mierzone) | mała |
| Dwie karty przeglądarki dzielą jeden `GameState` bez blokady; z włączonym tempem IBO w obu każda robi jego kroki (kroki bota się nie mnożą). | rzadki przypadek | średnia |
| `TurnState` miesza stan całej gry ze stanem tury, zerowanym ręcznie. | zapomniana flaga przecieka do następnej tury | średnia–duża |
| `SetupPanel`, `BattlePanel`, `Home` i `DriveMenu` mają po 600–850 linii. | wygoda | średnia |

## Drobne, znane błędy

- Surowiec, który zabierają Maruderzy, można wydać, zanim się go wskaże.
- `BattleOdds` (szanse, które liczy bot szybki) pomija przerzut kości przywódcy, więc armie z przywódcą są trochę
  niedoszacowane.
- Bot szybki czyta teren zakrytych pól na ręcznie narysowanych mapach.
- W kopii stołu bota myślącego rywale mogą „trzymać” spełnione już cele, co zawyżałoby ich wagę (do sprawdzenia).
