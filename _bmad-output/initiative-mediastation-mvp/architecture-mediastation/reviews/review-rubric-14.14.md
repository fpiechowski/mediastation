# Recenzja (rubryka + walidacja sprzeczności): AD-17, „Koniec sesji Windows”, wpis 14.14

- Data: 2026-11-29 (auto). Recenzent niezależny (Reviewer Gate `bmad-architecture`). Ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series).
- Zakres: `git diff` spine'u w worktree `warm-condor`: AD-17 `Prevents` (l. 819), „Gotowość” (l. 834: definicja nieudanego startu, zdanie o restarcie Windows), „Kody wyjścia” (l. 842: zdanie o kodzie 0), nowy punkt „Koniec sesji Windows” (l. 847–853).
- Źródła: ticket `bug-restart-windows-albo-wylogowanie-w-okresie-probnym-nie-liczy.md` (kryteria 1–5, Boundaries), `tickets.toml` `id = 14`, `SupervisorRun.cs`, `SuperviseMode.cs`, `App.xaml.cs`, `App.xaml`, `SupervisorBackoff.cs`, `Updater.cs` (`Place`), `Platform/System/*`, EXPERIENCE.md, `.memlog.md` (wpisy 14.14).

## Werdykt

Zmiana jest poprawna co do kierunku i pokrywa kryteria 1–4 oraz granice ticketu. Nie ma sprzeczności krytycznej z innym AD. Główna słabość: jedyna gwarancja w produkcji to niepotwierdzona kolejność zapytań `WM_QUERYENDSESSION`, a tańsze drugie źródło sygnału jest odrzucone ze słabym powodem. Do poprawy przed budową: 1 wysoki, 4 średnie, reszta niska.

## Rubryka (good spine)

| Pytanie | Ocena |
| --- | --- |
| Punkty rozjazdu dla kodu (Core `SupervisorRun`, adapter w App, testy z fałszywym portem) | Port, jego miejsce (`SupervisorPorts.SessionEnd`), typ (`ISessionEndSignal`, `SessionEndReason?`), folder adaptera, wątek subskrypcji, wpisy logu: ustalone. Brak: miejsca odczytu sygnału w `RunAsync` (M2) i drogi błędów konfiguracji adaptera do logu (M1). |
| Egzekwowalność | Reguły zachowania są testowalne fałszywym źródłem i `FakeTimeProvider`. Kolejność zamykania nie jest testowalna jednostkowo; sprawdza ją tylko odbiór na UM760 (H1). |
| Czy zapobiega temu, co mówi `Prevents` | Tylko przy założeniu kolejności albo gdy supervisor kończy się pierwszy (H1). |
| Kryteria 1–4 | 1: tak (bez `OnFailedStart`, `TryRollbackAsync`, zmiany pliku, restartu). 2: tak (plik zostaje, `superviseProbationResumed` z 14.3). 3: tak („Koniec dziecka bez sygnału liczy się jak dziś”). 4: tak, z niejasnością słów (L2). |
| Kryterium 5 | Wykonalne: jeden punkt budowy `new SupervisorPorts` w testach; atrapa portu na bazie daje czerwoną asercję licznika. |
| Granice | Udany handoff bez sygnału: bez zmian, ale tekst tego nie mówi (L3). Rollback po 3 startach z innym powodem: bez zmian. Adopcja: bez zmian. `superviseProbationResumed`, `superviseProbationEnded`: zostają. Zmiana tylko w AD-17: tak. |

## Zgodność z kodem dziś

- Supervisor to WPF `Application` (`App.OnStartup` → `CompositionRoot.Start` → `SuperviseMode.Start`), a przebieg biegnie w `Task.Run`. Porty powstają w lambdzie `Task.Run` (`SuperviseMode.cs:28-43`), więc reguła „subskrypcja przed pierwszym startem dziecka, w wątku przebiegu” pasuje do dzisiejszej struktury.
- `Application.Run` tworzy ukryte okno WPF (top-level), które obsługuje `WM_QUERYENDSESSION` i woła `Shutdown()`, gdy `SessionEnding` nie jest anulowane. Spine to opisuje (l. 849). Skutek: w produkcji proces supervisora zwykle kończy się przy własnym zapytaniu, zanim `RunAsync` zobaczy koniec dziecka. Wpis `superviseSessionEnded` zwykle nie powstaje; spine to przyznaje („proces może skończyć się przed wpisem”).
- `App.xaml` ma `ShutdownMode="OnMainWindowClose"` (zgodne z l. 842). Kod nie obsługuje dziś `SessionEnding` ani `SetProcessShutdownParameters` (zgodne z `.memlog.md`).
- `Platform/System` ma już `SystemEvents.PowerModeChanged` (dziecko) i `NativeMethods.txt` CsWin32. Nowy adapter tam pasuje do konwencji „Interop Win32 tylko w `Platform/*`, przez CsWin32”.
- `Updater.Place` przenosi istniejący katalog wersji na bok, więc zdanie „Updater zaoferuje ją znowu” (l. 851) jest prawdziwe także przy rozpakowanym już katalogu.

## Ustalenia

### H1 (wysoki) — l. 849, 852, 853: jedyna gwarancja to niepotwierdzona kolejność zapytań, a drugie źródło sygnału jest odrzucone ze słabym powodem

- **Problem.** Sygnał supervisora chroni licznik tylko wtedy, gdy Windows zapyta supervisora przed dzieckiem. Spine sam mówi, że dokumentacja tego nie obiecuje (l. 853). Gdy kolejność nie działa, dziecko (WPF, `Shutdown` przy zapytaniu) kończy się w milisekundach, `RunAsync` widzi koniec bez sygnału i liczy nieudany start. Przy trzecim to rollback i odrzucenie wersji w czasie zamykania, czyli dokładnie błąd z ticketu (DW-328). Zdanie ryzyka „może dodać jeden nieudany start, jak przed 14.14” zaniża ten skutek. Wiąże je też tylko z błędem `SetProcessShutdownParameters`, a nie z błędnym założeniem o kolejności. Testy jednostkowe tego nie wykryją, a odbiór na UM760 to jeden przebieg wyścigu.
- **Słaby powód odrzucenia (l. 852).** „Sygnał od dziecka (zmienia dziecko, a dziecko zawieszone albo zakończone bez zapytania nie daje sygnału)” to argument przeciw dziecku jako *jedynemu* źródłu. Dziecko i supervisor to ten sam exe tej samej wersji, więc zmiana dziecka nie daje problemu zgodności (jak `ConfigBlocked` z 14.4). Dziecko ustawia event w `Application.SessionEnding` synchronicznie, zanim WPF woła `Shutdown`, więc sygnał nie zależy od kolejności procesów.
- **Poprawka (zalecana).** Dodać drugie źródło, wzór `ConfigBlocked`: supervisor tworzy `Local\MediaStation.SessionEnding.<pid supervisora>` (ManualReset, `Reset` przed każdym startem dziecka). Dziecko ustawia go raz w `Application.SessionEnding` (bez `Cancel`, bez I/O poza `Set`). Supervisor traktuje koniec dziecka jako koniec po sygnale, gdy ma własny sygnał albo event dziecka jest ustawiony. Własny sygnał i poziom `0x3FF` zostają dla dziecka zawieszonego. Zmienić punkt „Odrzucone”: odrzucony jest sygnał dziecka jako jedyne źródło.
- **Poprawka (minimum, gdy decyzja zostaje).** Przepisać „Ryzyko przyjęte”: „Gdy Windows zapyta dziecko przed supervisorem (założenie kolejności nie działa albo `SetProcessShutdownParameters` padło), koniec sesji liczy nieudany start jak przed 14.14; trzeci daje rollback i odrzucenie wersji”. Dodać wpis DW z `owner: architecture`.

### M1 (średni) — l. 848, 849 (oraz l. 826): błędy konfiguracji adaptera nie mają reguły „nie rzuca” i nie mają drogi do logu

- **Problem.** Adapter powstaje w `try` lambdy `Task.Run` (`SuperviseMode.cs:31-53`). Wyjątek z subskrypcji `SystemEvents` (np. wątek okna nie powstaje) kończy przebieg wpisem `superviseFailed` i kodem 1, czyli bez dziecka i z Elizą przed pulpitem. Reguła 14.2 „Nowe operacje AD-17 (...) nie rzucają poza swój krok” (l. 826) wymienia tylko start procesu, event, plik próby i listę. Spine nie mówi też, kto loguje `superviseShutdownOrderFailed`: adapter (wtedy test z fałszywym portem tego nie sprawdzi) czy `RunAsync`. Dwa zespoły zrobią to inaczej.
- **Poprawka.** Dopisać: „Subskrypcja i `SetProcessShutdownParameters` nie rzucają poza adapter. Port podaje wynik konfiguracji (np. `int? ShutdownOrderError`, `bool Subscribed`), a `RunAsync` raz, przed pierwszym startem dziecka, loguje `superviseShutdownOrderFailed {win32Error}` i `superviseSessionEndUnavailable` (`warn`). Supervisor działa dalej bez sygnału.” Dopisać obie operacje do listy w l. 826.

### M2 (średni) — l. 850: miejsca odczytu sygnału w `RunAsync` nie są ustalone

- **Problem.** Port ma tylko właściwość `Reason` (odczyt, bez `Task` ani tokenu). Reguły mówią o skutkach, ale nie mówią, gdzie przebieg czyta wartość. Zdanie „Sygnał w czasie backoffu kończy przebieg bez startu dziecka” jeden zespół zrobi jako przerwanie `Task.Delay` (wymaga zmiany portu), inny jako odczyt po backoffie. Nie wiadomo też, czy przebieg czyta sygnał przed `TryRollbackAsync`, gdy licznik jest już zapisany. Zapis i odczyt idą w różnych wątkach (`.NET System Events` i wątek przebiegu), a spine nie wymaga widoczności między nimi.
- **Poprawka.** Dopisać: „`RunAsync` czyta `Reason` w trzech miejscach: (1) po końcu dziecka, przed gałęzią handoffu i przed `OnFailedStart`; (2) w gałęzi wyjątku startu, przed `OnFailedStart`; (3) po backoffie, przed `Launcher.Start`. Backoff nie jest przerywany. Adapter ustawia wartość raz (`Interlocked.CompareExchange`), a przebieg czyta ją `Volatile.Read`.” Dopisać też, czy rollback rozpoczęty przed sygnałem idzie do końca (zalecane: tak).

### M3 (średni) — l. 853: anulowane zamknięcie opisane jako „jak dziś”, a poziom `0x3FF` to zmienia

- **Problem.** Przed 14.14 supervisor i dziecko mają `0x280`, jak większość aplikacji, więc aplikacja, która blokuje zamknięcie, może dostać zapytanie przed nimi i oba procesy żyją po Anuluj. Z `0x3FF` supervisor dostaje zapytanie prawie zawsze przed aplikacją, która blokuje, i WPF go kończy. Dziecko (`0x280`) może przeżyć Anuluj bez supervisora: jego następna awaria nie ma restartu do następnego logowania. Zdanie „kończy oba procesy już przy zapytaniu, jak dziś; MediaStation wraca przy następnym logowaniu” jest więc nieścisłe. Pomija też skutek: Eliza przed pulpitem, a EXPERIENCE (l. 392) odrzuca „wyjście na pulpit”. `.memlog.md` ma ten temat jako `(question)`, ale spine go nie wskazuje.
- **Poprawka.** Przepisać: „Anulowane zamknięcie (inna aplikacja blokuje, użytkownik wybiera Anuluj): supervisor z `0x3FF` jest już zakończony przez WPF. Dziecko kończy się, gdy dostało zapytanie, a inaczej działa bez supervisora do następnego logowania. Eliza może zostać przed pulpitem (EXPERIENCE, „wyjście na pulpit”). Poza zakresem 14.14, DW-<nr>.” Dodać wpis DW.

### M4 (średni) — l. 842: wyjątek dla końca sesji stoi tylko przy kodzie 0

- **Problem.** Nawias „(poza końcem po sygnale końca sesji Windows ...)” stoi tylko w zdaniu o kodzie 0. Dalsze zdania punktu nadal mówią bez wyjątku, że kod 6, kody 2 i 10, każdy inny kod, wyjątek startu i 120 s „zostają nieudanym startem”. Nowy punkt (l. 850) zwalnia każdy kod. Kto czyta tylko „Kody wyjścia”, policzy kod 6 po sygnale jako `configErrors`.
- **Poprawka.** Usunąć nawias przy kodzie 0. Na początku punktu „Kody wyjścia” dodać jedno zdanie: „Po sygnale końca sesji Windows żaden koniec dziecka nie jest nieudanym startem (punkt „Koniec sesji Windows” niżej); reszta punktu mówi o końcu bez sygnału.”

### L1 (niski, język) — l. 849: jedno słowo, dwa znaczenia; strona bierna

- `SessionEnding` w l. 848 to `SystemEvents.SessionEnding`, a w l. 849 to `Application.SessionEnding` (WPF). To łamie zasadę „jedno znaczenie słowa”. „gdy `SessionEnding` nie jest anulowane” to strona bierna, a zdanie ma trzy człony.
- **Poprawka.** „WPF w każdym z dwóch procesów woła `Shutdown`, gdy nikt nie anuluje `Application.SessionEnding`. Dziecko kończy się więc po swoim zapytaniu, z dowolnym kodem. Supervisor kończy się zaraz po swoim zapytaniu.”

### L2 (niski) — l. 850: „Supervisor nie zmienia pliku próby ani listy odrzuconych” bez warunku

- Zdanie jest bezwarunkowe, a następne mówi „Gotowość przed sygnałem i po nim działa jak dziś”. Gotowość po sygnale usuwa plik próby i czyści listę (`NoteReady`). To nie jest sprzeczność z kryterium 4, ale tekst jej nie wyklucza.
- **Poprawka.** „Po końcu dziecka bez gotowości supervisor nie zmienia pliku próby ani listy odrzuconych.” Zdanie ma też trzy zakazy; rozdzielić je na trzy zdania (jedna instrukcja w zdaniu).

### L3 (niski) — l. 850, 851: handoff po sygnale; granica ticketu i plik prośby

- „nie robi handoffu (także po kodzie 15)” to nowa reguła w obszarze, którego granica ticketu („udany handoff”) nie pozwala zmieniać. Zmiana dotyczy tylko końca sesji, ale tekst nie mówi, że handoff bez sygnału zostaje. Nieprzeczytany `staging\handoff-<pid>.json` ma w nazwie `pid` tego supervisora, więc nikt go już nie przeczyta ani nie usunie.
- **Poprawka.** Dopisać: „Handoff bez sygnału działa jak dziś.” Dopisać, kto usuwa plik prośby (np. supervisor usuwa go po sygnale przez `ReadRequest` bez działania) albo że zostaje jako ślad (ryzyko przyjęte).

### L4 (niski) — l. 853: „odbiór epiki na UM760 (punkt 2)” nie wskazuje dokumentu

- Plan odbioru `epic-daily-use-um760-acceptance.md` jeszcze nie istnieje, a `verify` wpisu mówi „punkt 2 listy”. Odnośnik nie wskazuje dokumentu.
- **Poprawka.** „Sprawdza to odbiór epic-daily-use na UM760 (Done when 7, restart Windows w okresie próbnym; plan `epic-daily-use-um760-acceptance.md`).”

### L5 (niski) — l. 850: zasięg reguły poza okresem próbnym

- „nie restartuje dziecka” działa też poza okresem próbnym. Dziś awaria dziecka po sygnale (kod inny niż „intended”) daje restart z backoffem. To rozsądna zmiana, ale nagłówek stoi pod „Gotowość” i okresem próbnym.
- **Poprawka.** „Reguła działa w okresie próbnym i poza nim.”

### L6 (niski) — l. 850: `superviseSessionEnded {pid, ...}` bez dziecka

- Sygnał przed pierwszym startem albo w gałęzi wyjątku startu nie ma `pid`. „kod ostatniego dziecka (0, gdy żadne dziecko się nie skończyło)” nie mówi, jaki `pid` idzie do wpisu.
- **Poprawka.** „`pid` i `exitCode` to `null`, gdy żadne dziecko się nie skończyło; `RunAsync` zwraca wtedy 0.”

### L7 (niski) — l. 848: Restart Manager (`ENDSESSION_CLOSEAPP`)

- Instalator z Restart Manager wysyła `WM_QUERYENDSESSION` z `ENDSESSION_CLOSEAPP` bez końca sesji. `SystemEvents` daje wtedy powód `SystemShutdown`, więc sygnał zostaje do końca procesu, a WPF i tak kończy supervisora. Skutek jest bezpieczny (start nie jest policzony), ale `reason: Shutdown` w logu wprowadza w błąd.
- **Poprawka.** Jedno zdanie w „Ryzyko przyjęte”: „Zamknięcie aplikacji przez Restart Manager też daje sygnał (`Shutdown`).”

### L8 (niski, język) — l. 819 (`Prevents`), l. 834, l. 847

- l. 819: „nieudany start, rollback albo odrzucenie wersji policzone z końca sesji Windows” jest niejasne („policzone z”; rollbacku się nie liczy). **Poprawka:** „nieudany start policzony przy końcu sesji Windows (restart, wylogowanie) oraz rollback i odrzucenie wersji, które z niego wynikają”.
- l. 834: „i nie dodają nieudanego startu” jest bezwarunkowe, a l. 853 mówi o wyjątku. **Poprawka:** „i nie dodają nieudanego startu, gdy supervisor ma sygnał (punkt „Koniec sesji Windows” niżej, ryzyko przyjęte tam)”.
- l. 847: „kończą dziecko bez gotowości” jest nieścisłe (kończą też dziecko gotowe), a „to” w „Dlatego to nie jest nieudany start” nie ma jasnego odniesienia. **Poprawka:** „Restart Windows i wylogowanie kończą dziecko, także dziecko bez gotowości. Przyczyna nie leży w wersji. Dlatego koniec dziecka po sygnale końca sesji nie jest nieudanym startem.”

### L9 (niski) — l. 852: powód odrzucenia `Application.SessionEnding`

- „handler w dispatcherze” nie jest wadą: dispatcher supervisora nic innego nie robi, a WPF woła handler synchronicznie przed `Shutdown`. Prawdziwy powód to brak `WM_ENDSESSION` (zamknięcie wymuszone bez zapytania).
- **Poprawka.** Zostawić tylko „(tylko `WM_QUERYENDSESSION`, więc zamknięcie wymuszone bez zapytania nie daje sygnału)”.

### Info (bez akcji dla 14.14)

- AD-2 (l. 120, „Nie ma żadnej innej logiki”): brak sprzeczności. Sygnał decyduje, czy koniec dziecka to awaria i czy jest rollback, więc należy do „restartuje dziecko po awarii ... z rollbackiem”. Można to dopisać jednym zdaniem w nowym punkcie, jak `.memlog.md` 14.1 („AD-2 bez zmian”).
- Konwencja „Interop Win32 tylko w `Platform/*`”: nowy adapter ją spełnia. `Supervise/NewSupervisorProcess.cs` (14.2) już woła `PInvoke` poza `Platform/*`. To stan sprzed tej zmiany, nie ustalenie wobec 14.14.
- AD-10 (adopcja), AD-11 (ekran błędu configu), AD-13 (zadanie „at logon”): brak sprzeczności. Zachowanie po wznowieniu idzie regułami 14.3.
- `SystemEvents` trzyma handlery w polu statycznym. Adapter powinien być `IDisposable` i stać w `using` w `SuperviseMode`, jak eventy gotowości.
- Prywatne nazwy `OnFailedStart` i `TryRollbackAsync` (l. 850) zestarzeją się przy refaktorze. Lepiej nazwać skutek (licznik w pliku próby, rollback).
