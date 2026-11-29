# Walidacja (intencja Validate `bmad-architecture`): AD-17, „Koniec sesji Windows”, wpis 14.14

- Data: 2026-11-29 (auto).
- Maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series). Sprawdziłem ją poleceniem z AGENTS.md.
- Tryb: tylko odczyt. Spine i inne pliki bez zmian. Bez aplikacji, Edge i kontroli na żywo.

## Zakres

- `git diff` spine'u w worktree `warm-condor`, tylko AD-17 (l. 816–886): `Prevents` (l. 819), zdanie o operacjach, które nie rzucają (l. 826), dwa zdania w „Gotowość” (l. 834), pierwsze zdanie „Kody wyjścia” (l. 842), nowy punkt „Koniec sesji Windows” (l. 847–862).
- Porównanie z: całym AD-17, AD-2 (l. 120), AD-3, AD-4, AD-5, AD-10, AD-11, AD-13, tabelą Consistency Conventions i regułą „Zmiana AD w budowie” (l. 887–907), `EXPERIENCE.md`, ticketem 14.14 (kryteria 1–5, Boundaries), retro epic-daily-use (lista odbioru, punkt 2).
- Kod jako tło: `SupervisorRun.cs` (`RunAsync`, `WaitForChildAsync`, `TryHandoffAsync`), `SuperviseMode.cs`, `CompositionRoot.cs:313`, `ApplyUpdateExecutor.cs:66`.
- Wcześniejsze recenzje: `review-rubric-14.14.md`, `review-adversary-14.14.md`, `review-reality-14.14.md`.

## Werdykt

4 sprzeczności: 0 krytycznych, 0 wysokich, 0 średnich, 4 niskie. Każdą zamyka zmiana tekstu w AD-17. Decyzja (sygnał z `SystemEvents`, poziom `0x3FF`) zostaje.

## Sprzeczności

| # | Waga | Miejsce | Tekst | Tekst w konflikcie | Poprawka |
| --- | --- | --- | --- | --- | --- |
| C1 | niska | (a) AD-17, „Kody wyjścia i błąd configu w okresie próbnym”, podpunkt „W okresie próbnym” (l. 844) | „W okresie próbnym ustawiony `ConfigBlocked` to od razu nieudany start” (bez warunku). | „Zachowanie po sygnale” (l. 852): `ConfigBlocked` po sygnale nie jest nieudanym startem. Zdanie z l. 842 („reszta punktu mówi o końcu bez sygnału”) stoi w podpunkcie „Kody wyjścia”, więc nie obejmuje podpunktów „Błąd configu” i „W okresie próbnym”. To ta sama luka co rubryka M4, w sąsiednim podpunkcie. | Przenieść zdanie z l. 842 do nagłówka punktu (l. 841) i pisać „reszta punktu „Kody wyjścia i błąd configu w okresie próbnym””. Albo dopisać w l. 844 „bez sygnału końca sesji”. |
| C2 | niska | (a) AD-17, „Gotowość” (l. 834), zdanie 5 | „Jeśli nowa wersja 3 razy z rzędu nie zgłosi gotowości, supervisor robi rollback”. | Ten sam akapit, definicja nieudanego startu (l. 834), i „Zachowanie po sygnale” (l. 852): koniec bez gotowości po sygnale nie liczy się, więc 3 starty bez gotowości nie zawsze dają rollback. Zdanie było nieścisłe już po 14.4 (kod 3). | Zamienić na „Jeśli nowa wersja ma 3 nieudane starty z rzędu (definicja niżej), supervisor robi rollback”. |
| C3 | niska | (c) Consistency Conventions, „Nazwy komponentów” (l. 891), wobec AD-17 l. 848 i l. 856 | Tabela: `SystemEvents` to komponent (wykonawca AD-4, „power, procesy”, raportuje do Orchestratora). | AD-17 l. 848: `SystemEvents.SessionEnding` i `SystemEvents.SessionEnded` to klasa .NET `Microsoft.Win32.SystemEvents` w procesie supervisora, bez Orchestratora. Jedno słowo, dwa znaczenia (STE). Wykonawca może dać sygnał przez komponent SystemEvents dziecka. | Przy pierwszym użyciu w l. 848 pisać `Microsoft.Win32.SystemEvents` i dodać: „klasa .NET, nie komponent SystemEvents”. |
| C4 | niska | (a) AD-17, „Krok `Switch` w toku” (l. 853) | „WPF kończy jednak starego supervisora (…) zwykle przed końcem obserwacji. Zadanie zostaje wtedy na celu (…). W handoffie po logowaniu startuje z zadania nowa wersja z okresem próbnym.” | „Plik próby”, „Zapis” (1) (l. 836): plik nowej wersji powstaje przed przepięciem zadania. Gdy stary kończy się po zapisie pliku, a przed przepięciem, zadanie zostaje na bieżącej wersji. Jej start usuwa plik nowej wersji jako nieaktualny (`superviseProbationStale`, l. 838), a handoff przepada. „Przed końcem obserwacji” obejmuje też tę chwilę. | Rozdzielić: „Gdy stary kończy się po przepięciu zadania, zadanie zostaje na celu (…). Gdy przed przepięciem, zadanie zostaje na bieżącej wersji, jej start usuwa plik nowej wersji (`superviseProbationStale`), a Updater zaoferuje wersję znowu.” |

Brak sprzeczności w punktach (b) i (e):

- (b) AD-2 (l. 120): sygnał decyduje, czy koniec dziecka to awaria i czy jest rollback. To część „restartuje dziecko po awarii (…) z rollbackiem”. AD-3: port i `SessionEndReason` są w Core bez referencji do Windows. AD-4: adapter nie przepuszcza wyjątków (l. 850). AD-10: restart po awarii i adopcja bez zmian. AD-11: wyjątek od ekranu błędu configu (l. 844) bez zmian. AD-13: zadanie „at logon” daje wznowienie (l. 854).
- (d) EXPERIENCE: komunikat po rollbacku (l. 74, l. 160) pojawia się rzadziej, bo koniec sesji nie daje rollbacku. Pulpit po anulowanym zamknięciu (l. 392, „wyjście na pulpit”) to ryzyko przyjęte w l. 859. Był też przed 14.14, bo dziecko zostaje na `0x280`.
- (e) Kryteria 1–4 mają regułę w l. 851–854. Kryterium 5 ma fałszywe źródło (l. 848). Boundaries: handoff bez sygnału, rollback po 3 startach i adopcja bez zmian (l. 852). Wpisy `superviseProbationResumed` i `superviseProbationEnded` zostają. Zmiana jest tylko w AD-17.

## Reguły, które dwie jednostki mogą zbudować niezgodnie

| # | Waga | Miejsce | Jednostka A | Jednostka B | Poprawka |
| --- | --- | --- | --- | --- | --- |
| I1 | niska | l. 852, `superviseSessionEnded` i kod `RunAsync` | `SupervisorRun`: w punkcie odczytu (3) po backoffie i w (2) po wcześniejszym dziecku daje `pid` i `exitCode` tego dziecka i jego kod („kod ostatniego dziecka”). | Test z fałszywym portem: w (2) i (3) oczekuje `null`, `null` i kodu 0 („Bez dziecka”), bo w tym kroku nie ma dziecka. | Napisać jedno: „`pid`, `exitCode` i kod to ostatnie dziecko tego przebiegu; gdy przebieg nie miał dziecka, `null`, `null` i 0”. |
| I2 | niska | l. 824 („brak supervisora”) i l. 859 (anulowane zamknięcie) | Kod 11.11 (`CompositionRoot.cs:313`, `ApplyUpdateExecutor.cs:66`): „brak supervisora” to brak zmiennej `MEDIASTATION_SUPERVISOR_PID`. Po anulowanym zamknięciu supervisor nie żyje, a dziecko ma zmienną. OK na przycisku aktualizacji daje kod 15 bez odbiorcy, a Eliza widzi pulpit do następnego logowania. | Czytelnik l. 824 i l. 859 („bez handoffu”): „brak supervisora” to martwy supervisor, więc `UpdateApplyRejected` i proces żyje. Wynik A łamie `Prevents` („aktualizacja, która zostawia Elizę przed pulpitem”) i EXPERIENCE l. 101 („MediaStation wraca na Home”). Od 14.14 ten stan jest regułą po każdym anulowanym zamknięciu, w którym Windows nie zapytał dziecka. | W ryzyku l. 859 dopisać skutek: „Przycisk aktualizacji kończy wtedy dziecko kodem 15 bez odbiorcy: Eliza widzi pulpit do następnego logowania, a Updater zaoferuje wersję znowu.” Wpis DW (`owner: architecture`): sprawdzenie, czy supervisor żyje, przed kodem 15. Kod dziecka jest poza 14.14 (Boundaries). |
| I3 | niska | l. 848, „pierwszy wygrywa, `Interlocked`” | Zasadę „pierwszy wygrywa” ma tylko adapter w App. Testów nie ma, bo kod z Win32 nie trafia do testów (Conventions, „Testy kodu App”). | Fałszywe źródło w testach nadpisuje `Reason` (np. `Logoff`, potem `Shutdown`), a test sprawdza `reason` we wpisie. | Wydzielić zatrzask (np. `SessionEndLatch`, bez Win32) do Core albo do pliku App linkowanego do testów. Adapter i fałszywe źródło go używają. |
| I4 | niska | l. 850, „Po błędzie supervisor działa dalej bez tej warstwy” | Adapter po błędzie `SetProcessShutdownParameters` dalej subskrybuje `SessionEnding`. | Adapter po tym błędzie nie subskrybuje („bez tej warstwy”). | Napisać: „Każdy z dwóch kroków adaptera działa niezależnie od błędu drugiego.” Dopisać format pola `level` (liczba czy tekst `0x3FF`), bo odbiór czyta „poziom `0x3FF`” (l. 855). |

## Status wcześniejszych ustaleń

| Recenzja | Id | Waga | Status | Dowód w spine |
| --- | --- | --- | --- | --- |
| rubryka | H1 | wysoki | ryzyko przyjęte | l. 858: bez kolejności „przy liczniku 2 to rollback i odrzucenie wersji”. Drugie źródło od dziecka odrzucone (l. 856). Uwaga: powód odrzucenia opiera się na tej samej kolejności, którą l. 858 nazywa niepotwierdzoną. Brak wpisu DW. Sprawdza odbiór (l. 855). |
| rubryka | M1 | średni | zamknięte | l. 826 (adapter na liście), l. 850 (adapter pisze wpisy, nie rzuca). |
| rubryka | M2 | średni | zamknięte | l. 851 (trzy miejsca odczytu, backoff bez przerwania), l. 848 (`Interlocked`), l. 853 (rollback w toku idzie dalej). |
| rubryka | M3 | średni | ryzyko przyjęte | l. 859 (supervisor zawsze kończy się, dziecko bez nadzoru, Eliza może widzieć pulpit). Brak wpisu DW; memlog: „Otwarte: nowe wpisy rejestru”. Skutek dla przycisku aktualizacji: I2. |
| rubryka | M4 | średni | zamknięte w „Kody wyjścia” | l. 842. Ta sama luka zostaje w podpunkcie „W okresie próbnym”: C1. |
| rubryka | L1 | niski | zamknięte | l. 849 (`Application.SessionEnding`). |
| rubryka | L2 | niski | zamknięte | l. 852 (zakaz tylko dla końca bez gotowości; trzy zdania). |
| rubryka | L3 | niski | zamknięte | l. 852 („Bez sygnału handoff (…) jak dziś”), l. 854 (plik prośby zostaje bez skutku). |
| rubryka | L4 | niski | zamknięte | l. 855 wskazuje retro, sekcja (2), punkt 2; ten punkt istnieje. |
| rubryka | L5 | niski | zamknięte | l. 847 („w okresie próbnym i poza nim”). |
| rubryka | L6 | niski | zamknięte | l. 852 („Bez dziecka `pid` i `exitCode` to `null`”). Nowa niejasność: I1. |
| rubryka | L7 | niski | zamknięte | l. 848, l. 862. |
| rubryka | L8 | niski | zamknięte | l. 819, l. 834, l. 847 w brzmieniu z poprawki. |
| rubryka | L9 | niski | zamknięte | l. 856. |
| rubryka | Info AD-2 | — | zamknięte (memlog) | Brak sprzeczności. Zdanie o AD-2 jest tylko w `.memlog.md`, nie w spine. |
| adwersarz | H1 | wysoka | zamknięte + ryzyko przyjęte | l. 853 („Krok `Switch` w toku”), l. 860. Nieścisłość chwili przed przepięciem: C4. |
| adwersarz | M1 | średnia | zamknięte | l. 852. Sprzątanie katalogów po sygnale zostaje „jak dziś”; powód (przerwane usuwanie jest nieszkodliwe) jest tylko w memlogu. |
| adwersarz | M2 | średnia | zamknięte (decyzja) | l. 851: port bez `Task`, backoff bez przerwania, czekanie na dziecko, zabicie po 120 s i `ConfigBlocked` jak dziś. Pary P3 i P4 mają jeden wynik. |
| adwersarz | M3 | średnia | ryzyko przyjęte | l. 858 (licznik 2 → rollback i odrzucenie). `SessionEndGrace` odrzucone (l. 856). |
| adwersarz | M4 | średnia | ryzyko przyjęte | l. 859 w brzmieniu z poprawki, z warunkiem czyszczenia sygnału po anulowaniu. |
| adwersarz | M5 | średnia | ryzyko przyjęte | l. 861 (wariant minimalny). |
| adwersarz | L1 | niska | zamknięte (odrzucone) | l. 852: zabicie po 120 s po sygnale nie jest liczone. Tekst jest jednoznaczny. |
| adwersarz | L2 | niska | zamknięte | l. 849 (kod 0 z WPF), l. 852 (`null`, `logoff`/`shutdown`), l. 854 (plik prośby). |
| adwersarz | L3 | niska | zamknięte | l. 855 (co odbiór ma zobaczyć). |
| fakty | M1 | średnia | zamknięte + ryzyko przyjęte | l. 859. |
| fakty | M2 | średnia | zamknięte | l. 858 (archiwum Vista i „Windows Internals”). |
| fakty | N1 | niska | zamknięte | l. 849 (zamknięcie krytyczne). Zdanie o `EWX_FORCE` bez usług terminalowych pominięte; na Windows 11 bez skutku. |
| fakty | N2 | niska | zamknięte | l. 848, l. 862. |
| fakty | N3 | niska | zamknięte | l. 849 („kodem 0 z WPF”). |
| fakty | N4 | niska | zamknięte | l. 850 (`superviseShutdownOrder {level, flags}`). Test adaptera bez kategorii `Desktop` nie jest wymagany; zgadza się to z „Testy kodu App”. |
| fakty | N5 | niska | zamknięte | l. 848 („nie ma własnego `SynchronizationContext`”). |

Otwarte z wcześniejszych recenzji: brak ustaleń krytycznych, wysokich i średnich. Dwie luki w tekście zostają w nowej postaci (C1 po rubryce M4, I1 po rubryce L6).

## Uwagi pozostałe

- `Prevents` a ryzyka przyjęte. `Prevents` (l. 819) obiecuje brak nieudanego startu przy końcu sesji i brak wersji bez nadzorcy po handoffie. Ryzyka l. 858 i l. 860 dopuszczają oba skutki w wąskich przypadkach. To ten sam wzór co ryzyko 14.2 (l. 833), więc nie liczę tego jako sprzeczność.
- Reguła „Zmiana AD w budowie” (l. 905): zmiana `Prevents` idzie przez architekturę. Tak jest (decyzja Winstona). Edycje w punktach 14.2 i 14.4 tylko dodają warunek, a nie odwracają reguły.
- Znaczniki: zdanie z l. 842 nie ma odnośnika do 14.14. Inne edycje go mają („od 14.14”, „od wpisu 14.14”). Dopisać „(od wpisu 14.14)”.
- Słowo „przebieg” ma dwa znaczenia: lambda `Task.Run` w `SuperviseMode` (l. 848: „w `using` przebiegu”, „w wątku przebiegu”) i `RunAsync` w Core (l. 851). Dla adaptera pisać „lambda `Task.Run` w `SuperviseMode`”.
- Nazwa `SessionEndReason` (Core) jest bliska `Microsoft.Win32.SessionEndReasons`. Core nie może użyć typu .NET (AD-3). Warto to napisać jednym zdaniem w l. 848.
- „Dowód w odbiorze” (l. 855) mówi tylko o restarcie. Retro, punkt 2, mówi też o wylogowaniu. Dopisać „restart i wylogowanie”.
- Job zadania przy wylogowaniu: po pierwszym restarcie Windows supervisor i dziecko są w jobie zadania. Nie ma źródła, czy Task Scheduler kończy ten job przed zapytaniami Csrss (recenzja faktów, sekcja C). Skutek mieści się w ryzyku „bez kolejności” (l. 858). Prawdopodobnie Windows wysyła powiadomienie o wylogowaniu dopiero po zamknięciu aplikacji. Sprawdza odbiór, punkt 2.
- Handoff z wersji w okresie próbnym zastępuje jej plik próby (l. 836). Koniec sesji przed przepięciem (C4) gubi wtedy okres próbny bieżącej wersji. To reguła 14.3 i pozycja RM4 retro, nie 14.14.
- Memlog: wpis `(assumption)` 14.14 dalej mówi „może dodać jeden nieudany start”. Spine (l. 858) mówi o rollbacku przy liczniku 2. Dopisać wpis korekty.

## Zastosowane poprawki (Winston, 2026-11-29 (auto), po walidacji)

- C1: zdanie o sygnale stoi teraz w nagłówku punktu „Kody wyjścia i błąd configu w okresie próbnym” i obejmuje `ConfigBlocked`. Sub-punkt „Kody wyjścia” go już nie ma.
- C2: „Gotowość” mówi „3 nieudane starty z rzędu (definicja niżej)”.
- C3: pierwsze użycie to `Microsoft.Win32.SystemEvents.SessionEnding`.
- C4: „Krok `Switch` w toku” rozdziela stan przed przepięciem zadania i po nim, w handoffie i w rollbacku.
- I1: wpis i kod biorą ostatnie dziecko tego `RunAsync`; bez niego `null` i 0.
- I2: skutek dodany do ryzyka „Anulowane zamknięcie” (przycisk aktualizacji daje kod 15 bez odbiorcy). Zmiana dziecka jest poza granicami 14.14; idzie pod `Open` handoffu jako kandydat na wpis rejestru.
- I3: zatrzask sygnału to czysta klasa w Core, której używają adapter i fałszywe źródło.
- I4: dwie części adaptera są niezależne; `level` i `flags` to liczby.
- Uwagi: dowód w odbiorze obejmuje wylogowanie; „wątek przebiegu” zastąpiony „wątek `Task.Run` z `SuperviseMode`”; nieaktualny wpis `(assumption)` w `.memlog.md` poprawiony nowym wpisem (memlog tylko dopisuje).
- Bez zmian, z powodem: event od dziecka i `SessionEndGrace` (memlog, wpis decyzji Reviewer Gate 14.14); nazwa `SessionEndReason` zostaje (enum Core, inny niż `SessionEndReasons` z .NET, który zostaje w adapterze).
