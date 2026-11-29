# Przegląd adwersarza: wpis 14.14 (AD-17, „Koniec sesji Windows”)

Data: 2026-11-29. Recenzent: niezależny, soczewka „adwersarz”. Ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), tylko odczyt, bez uruchamiania kodu.

Zakres: diff `architecture-mediastation.md` (nowy punkt „Koniec sesji Windows”, zmiany w „Gotowość” i „Kody wyjścia”), cały AD-17 i jednostki o poziom niżej: `SupervisorRun.cs` (`RunAsync`, `WaitForChildAsync`, `NoteReady`, `OnFailedStart`, `TryRollbackAsync`, `TryHandoffAsync`, `SwitchAsync`), `SuperviseMode.cs`, `CompositionRoot.cs` (ścieżka `--supervise`), `App.xaml(.cs)`, `ProbationFile.cs`, `RollbackPolicy.cs`, `SupervisorBackoff.cs` i ticket 14.14.

Źródła zewnętrzne (sprawdzone):

- Kod `SystemEvents` w dotnet/runtime (main, net10).
- `Application.cs` w dotnet/wpf.
- Dokumentacja `SetProcessShutdownParameters`, `WM_QUERYENDSESSION` i „Shutdown Changes for Windows Vista”.

## Werdykt

Reguła zamyka główny przypadek z ticketu: restart w czasie startu 3 przy poprawnej kolejności zamykania nie zmienia licznika. Ma jednak jedną lukę wysoką i pięć średnich:

- Tekst obiecuje, że prośba o handoff przepada. Koniec sesji w czasie obserwacji nowego supervisora zostawia jednak zadanie na nowej wersji bez dowodu życia. To cofa gwarancję DW-357.
- Zdanie o gotowości po sygnale przeczy zakazowi zmiany pliku próby.
- Port nie daje sposobu na przerwanie backoffu, który reguła wymaga.
- Droga bez kolejności daje rollback i odrzucenie, a nie „jeden nieudany start”.
- Opis anulowanego zamknięcia jest nieprawdziwy.
- Użytkownik, który restartuje komputer przy zawieszonej wersji, może zablokować rollback na zawsze.

Każdą lukę zamyka zmiana tekstu w AD-17. Decyzji (SystemEvents, poziom `0x3FF`) nie trzeba zmieniać.

## Sprawdzone i poprawne (bez luki)

| Twierdzenie AD | Dowód |
| --- | --- |
| Handler biegnie w wątku `.NET System Events`, gdy subskrypcja powstaje w wątku z `Task.Run` | `SystemEvents.EnsureSystemEvents` zawsze tworzy osobny wątek (komentarz: „even if the current thread is STA”). `SystemEventInvokeInfo` zapamiętuje `AsyncOperationManager.SynchronizationContext` i woła przez `Send`. W wątku puli to domyślny kontekst, więc handler biegnie w wątku okna. Kryterium „bez `SynchronizationContext`” jest więc właściwe. |
| W procesie supervisora nikt inny nie dotyka `SystemEvents` | `CompositionRoot.cs:131-136`: `--supervise` kończy `Start` przed `SystemEventsDisplayChangeSource` (linia 466) i `PowerNotifications` (linia 578), które działają tylko w trybie głównym. |
| WPF woła `Shutdown`, gdy `SessionEnding` nie jest anulowane | `Application.WmQueryEndSession`: `if (!secEventArgs.Cancel) { Shutdown(); ... }`. Okno parkujące tworzy `EnsureHwndSource` w `RunInternal`, więc ma je też supervisor bez okna. |
| `SessionEnded` tylko przy `wParam` różnym od 0 | `OnSessionEnded`: `if (wParam != 0)`. |
| Poziomy i `0x280` | Dokumentacja: „All processes start at shutdown level 0x280”, zakres `300-3FF` to „Application reserved first shutdown range”. |

## Luki

### H1. Koniec sesji w czasie kroku `Switch` zostawia zadanie na wersji bez dowodu życia (wysoka)

**Przebieg (handoff):**

1. Eliza naciska aktualizację. Dziecko B kończy się kodem 15, a sygnału jeszcze nie ma.
2. Stary supervisor pisze plik próby `(C, B, 0)`, przepina zadanie na C i startuje supervisora C.
3. Wydanie C jest złe: jego supervisor ginie przed eventem albo wisi. Stary czeka do 30 s, a w tym czasie nie działa żadne dziecko, więc Eliza widzi pulpit.
4. Eliza restartuje komputer, bo widzi pulpit. Stary supervisor (`0x3FF`, pierwszy w kolejności) dostaje zapytanie. WPF kończy go zaraz (`Shutdown`). Proces bez widocznego okna Windows i tak kończy po 5 s („Shutdown Changes for Windows Vista”). Stary nie dochodzi więc do `RestoreTask`.
5. Po logowaniu zadanie startuje C. Gdy supervisor C nie startuje (przypadek DW-357), MediaStation nie wraca przy żadnym logowaniu. Nikt nie robi rollbacku, bo okres próbny ma tylko działający supervisor C.

**Dlaczego tekst na to pozwala:**

- „Zachowanie” mówi tylko o kroku po końcu dziecka. O sygnale, który przychodzi w trakcie handoffu albo rollbacku, nie mówi nic.
- „Wznowienie” twierdzi: „Prośba o handoff z chwili końca sesji przepada”. To prawda tylko dla kodu 15 po sygnale. Po przepięciu zadania prośba nie przepada, tylko kończy się bez dowodu życia.
- Zdanie „po sygnale supervisor nie robi już żadnego kroku po końcu dziecka” czytane dosłownie pozwala też przerwać `SwitchAsync` bez `RestoreTask` w samym kodzie. Każdy krok handoffu jest krokiem po końcu dziecka.
- Dwie zgodne z tekstem jednostki nie pasują do siebie. `SupervisorRun` A przerywa obserwację po sygnale. `SupervisorRun` B kończy ją według reguły porażki z 14.2. Testy z „fałszywym źródłem w dowolnej chwili” nie mają dla tej chwili oczekiwanego wyniku.
- Reguła pogarsza to, co było przed nią. Przed 14.14 kolejność starego i nowego była dowolna. Teraz stary jest pierwszy, więc ginie, zanim nowy zdąży przejść obserwację.

**Wariant w rollbacku:**

- Stary ginie przed `RestoreTask`. Zadanie zostaje na wersji powrotu, która sama zrobiła handoff, więc to bezpieczne. Plik złej wersji usuwa jej start jako nieaktualny.
- Inaczej: nowy (wersja powrotu, start w czasie wylogowania) kończy się przed eventem, a stary jeszcze żyje. Wtedy `newSupervisorExited`, przyczyna przejściowa, zadanie wraca na złą wersję, a plik ma `(zła, powrót, 3)`. Koniec sesji cofa więc rollback i kosztuje jeden nieudany start po logowaniu.

**Poprawka:** dodać pod „Zachowanie” punkt:

> **W czasie kroku `Switch`:** sygnał nie przerywa kroku. Supervisor dalej obserwuje nowego i idzie za regułą sukcesu albo porażki, jeśli zdąży. Koniec sesji kończy jednak zwykle starego supervisora przed końcem obserwacji (WPF `Shutdown` przy zapytaniu, proces bez okna kończy Windows po 5 s). Zadanie zostaje wtedy na celu, a plik próby zostaje. W rollbacku to bezpieczne, bo cel to wersja, która sama zrobiła handoff. W handoffie nowa wersja startuje z zadania po logowaniu bez dowodu życia. Ryzyko przyjęte: gdy jej supervisor nie startuje, MediaStation nie wraca po logowaniu, a naprawa to `install.ps1`.

Zmienić w „Wznowienie”:

> Prośba o handoff, której supervisor nie zaczął przed sygnałem (kod 15 po sygnale), przepada: rozpakowana wersja zostaje w katalogu instalacji, a Updater zaoferuje ją znowu. Handoff przerwany po przepięciu zadania kończy się przy następnym logowaniu startem nowej wersji z okresem próbnym.

Mocniejsza opcja, którą zapisać jako DW dla osobnego wpisu: w `Switch` zadanie przepinać dopiero po dowodzie życia. Wtedy koniec sesji w czasie obserwacji zostawia zadanie na bieżącej wersji. To zmiana reguły 14.2, więc nie należy do tego wpisu.

### M1. Gotowość po sygnale: tekst każe usunąć plik próby i zabrania go zmieniać (średnia)

**Przebieg:**

1. Okres próbny trwa. Restart: supervisor dostaje sygnał.
2. Dziecko ustawia event gotowości w ułamku sekundy przed swoim zapytaniem. Albo `WaitForChildAsync` widzi gotowość dopiero po końcu dziecka (`SupervisorRun.cs:407`).
3. `NoteReady` kończy okres próbny, usuwa plik próby, czyści listę odrzuconych i robi `Cleanup`.

**Dlaczego tekst na to pozwala:** w tym samym akapicie stoją dwa zdania, które sobie przeczą:

- „Supervisor nie zmienia pliku próby ani listy odrzuconych”, bez zawężenia do końca bez gotowości.
- „Gotowość przed sygnałem i po nim działa jak dziś”, a dziś gotowość zmienia oba pliki.

Jednostka A pomija `DeleteProbation` i `ClearRejected` po sygnale. Wtedy plik zostaje i wersja, która zgłosiła gotowość, wraca po logowaniu do okresu próbnego. Jej trzy późniejsze awarie bez gotowości dają rollback, a tego zakazuje DW-325. Test B (kryterium 4 ticketu i „jak dziś”) oczekuje usunięcia pliku.

Druga sprawa: `Cleanup` po sygnale robi zapytanie WMI i rekurencyjne usuwanie katalogów w czasie zamykania. Proces może skończyć się w środku usuwania.

**Poprawka:** zamienić zdanie w „Zachowanie”:

> Koniec bez gotowości nie zmienia pliku próby ani listy odrzuconych. Gotowość po sygnale kończy okres próbny jak dziś: plik próby znika, a lista jest czyszczona (DW-325). Sprzątanie katalogów wersji po sygnale nie biegnie; robi je pierwsza gotowość następnego przebiegu.

### M2. Port `SessionEndReason? Reason` nie pozwala przerwać backoffu, a reguła nie mówi, co przerywa sygnał (średnia)

**Dwie jednostki zgodne z tekstem, które do siebie nie pasują:**

- **Para 1:**
  - Core sprawdza `Reason` po `Task.Delay` backoffu, bo port ma tylko właściwość.
  - Test (fałszywe źródło, `FakeTimeProvider`) ustawia sygnał w backoffie i czeka na koniec `RunAsync` bez przesuwania zegara, bo reguła mówi: „Sygnał w czasie backoffu kończy przebieg bez startu dziecka”.
  - Wynik: test wisi. Albo Core dodaje do portu `Task`, którego adapter App nie ma.
- **Para 2:**
  - `RunAsync` A po sygnale wraca od razu, a dziecko dalej żyje. Za tą wersją przemawia zdanie „0, gdy żadne dziecko się nie skończyło”.
  - `RunAsync` B czeka na koniec bieżącego dziecka.
  - Test z sygnałem w czasie pracy fałszywego dziecka ma dla A i B inny oczekiwany wynik. Tekst nie mówi też, czy po sygnale działa zabicie po 120 s i po `ConfigBlocked`.

Drobna sprawa: `SessionEndReason?` to struktura dwóch pól. Zwykły zapis z wątku `.NET System Events` i odczyt z wątku przebiegu nie są atomowe. „Pierwszy z nich wygrywa” też wymaga operacji atomowej.

**Poprawka:** zmienić w „Sygnał” i „Zachowanie”:

> `ISessionEndSignal` ma `SessionEndReason? Reason` i `Task Signaled`, który kończy się przy sygnale. Adapter zapisuje wartość raz (`Interlocked.CompareExchange`, pierwsza wygrywa).
>
> Sygnał przerywa backoff i odczyt pliku próby, a supervisor sprawdza go jeszcze tuż przed `Launcher.Start`.
>
> Sygnał nie przerywa czekania na bieżące dziecko: przebieg czeka na jego koniec (zabicie po 120 s i po `ConfigBlocked` działa jak dziś) i potem kończy się bez kroku po końcu dziecka.
>
> Supervisor sprawdza sygnał raz po końcu dziecka, przed handoffem i przed `OnFailedStart`.

### M3. Droga bez kolejności daje rollback i odrzucenie, a nie „jeden nieudany start” (średnia)

**Przebieg:**

1. Licznik w pliku to 2, trwa start 3.
2. Kolejność nie działa, bo:
   - `SetProcessShutdownParameters` zwraca błąd, albo
   - zamknięcie nie idzie po poziomach. Na przykład Restart Manager zamyka procesy z `ENDSESSION_CLOSEAPP` („the application is using a file that must be replaced, the system is being serviced”). `SystemEvents` zgłasza to jako `SystemShutdown`, bo sprawdza tylko bit `ENDSESSION_LOGOFF`.
3. Dziecko dostaje zapytanie pierwsze i kończy się kodem 0.
4. Supervisor jeszcze bez sygnału robi `OnFailedStart`: licznik 3, `Reject`, rollback w czasie zamykania.
5. Supervisor wersji powrotu startuje w czasie wylogowania. Często kończy się przed eventem (np. `0xC0000142`). Wtedy przyczyna przejściowa, zadanie wraca na złą wersję, a plik ma `(zła, powrót, 3)`.
6. Wersja jest na liście odrzuconych z powodu, który nie leży w niej. To dokładnie scenariusz ticketu.

Bez kolejności backoff (1–30 s) może też wystartować nowe dziecko w czasie długiego zamykania, gdy inna aplikacja trzyma ekran blokady. To dziecko kończy się drugi raz bez sygnału. „Jeden” nie jest więc granicą.

**Dlaczego tekst na to pozwala:** „Ryzyko przyjęte” mówi: „może dodać jeden nieudany start, jak przed 14.14”. Przy liczniku 2 jeden nieudany start to rollback i odrzucenie. Odrzucenie jest krokiem nieodwracalnym do zmiany listy. Tekst nie zna też drogi przez Restart Managera.

**Poprawka:** dodać pod „Zachowanie”:

> Trzeci nieudany start w okresie próbnym (ten, który daje rollback) supervisor liczy po `SessionEndGrace` = 5 s: czeka, sprawdza sygnał jeszcze raz i dopiero potem zapisuje licznik i robi rollback. Sygnał w tym czasie kończy przebieg bez zapisu. Starty 1 i 2 liczą się od razu, jak dziś.

Zmienić w „Ryzyko przyjęte”:

> Bez kolejności (błąd `SetProcessShutdownParameters`, zamknięcie przez Restart Managera z `ENDSESSION_CLOSEAPP`, które `SystemEvents` zgłasza jako `SystemShutdown`) koniec sesji może dodać nieudane starty 1 i 2. Trzeci tylko wtedy, gdy sygnał nie przyjdzie w 5 s.

Odpowiedź na „Odrzucone: odczekanie”: czekanie obejmuje tylko trzeci start, więc nie opóźnia startów 1 i 2. Kosztuje 5 s raz na złą wersję, a Eliza czekała już wtedy kilka minut.

### M4. Anulowane zamknięcie nie kończy obu procesów: dziecko zostaje bez nadzoru (średnia)

**Przebieg:**

1. Restart. Supervisor (`0x3FF`) dostaje zapytanie pierwszy, odpowiada TRUE, a WPF go kończy.
2. Inna aplikacja na `0x280` (np. edytor z niezapisanym tekstem), zapytana przed dzieckiem, blokuje. Eliza wybiera Anuluj.
3. Dokumentacja: „The system stops sending WM_QUERYENDSESSION messages as soon as one application returns zero”. Dziecko nie dostaje więc zapytania i działa dalej, bez supervisora, do następnego logowania.
4. Gdy dziecko padnie, nikt go nie restartuje: Eliza widzi pulpit.
5. W okresie próbnym gotowość dziecka trafia w nieistniejący event (`readySignalFailed`). Plik próby zostaje i kończy go pierwsza gotowość po logowaniu, co jest zgodne.

**Dlaczego tekst na to pozwala:**

- „Ryzyko przyjęte” mówi: „Anulowane zamknięcie [...] kończy oba procesy już przy zapytaniu, jak dziś”. Przy nowej kolejności to nieprawda.
- Przed 14.14 kolejność była dowolna. Teraz stan „supervisor martwy, dziecko żyje” jest regułą przy każdym anulowaniu po zapytaniu supervisora.
- Zdanie „Sygnał [...] zostaje do końca procesu” jest bezpieczne tylko dlatego, że WPF kończy supervisora przy zapytaniu. Bez tej zależności supervisor po anulowaniu nigdy więcej nie restartuje dziecka. `SystemEvents` nie zgłasza `WM_ENDSESSION` z `wParam` 0, więc adapter nie zobaczy anulowania.

**Poprawka:** zamienić ostatnie zdanie „Ryzyko przyjęte”:

> Anulowane zamknięcie: supervisor, pierwszy w kolejności, kończy się już przy swoim zapytaniu (WPF `Shutdown`). Dziecko, którego Windows nie zdążył zapytać, działa dalej bez nadzoru do następnego logowania: nikt go nie restartuje, a jego gotowość nie kończy okresu próbnego (plik próby zostaje; kończy go pierwsza gotowość po logowaniu).
>
> Sygnał może zostać do końca procesu tylko dlatego, że supervisor kończy się przy zapytaniu. Zmiana, która trzyma supervisora przy życiu po zapytaniu, musi też czyścić sygnał po anulowaniu.

### M5. Restart przy zawieszonej wersji może blokować rollback bez końca (średnia)

**Przebieg:**

1. Wersja B wisi bez gotowości. Starty 1 i 2 trwają po 120 s i kończą się zabiciem, więc licznik to 2. Eliza patrzy na zawieszony ekran około 4 minuty.
2. W starcie 3, po 60 s, Eliza restartuje komputer. Reguła nie liczy tego startu.
3. Po logowaniu licznik to 2, start 3 znów trwa i Eliza znów restartuje.
4. Dopóki Eliza przerywa każdy trzeci start przed 120 s, rollback nie przychodzi. Przed 14.14 ten restart dawał rollback.

**Dlaczego tekst na to pozwala:** reguła nie liczy żadnego końca sesji, niezależnie od tego, jak długo dziecko pracowało bez gotowości. Koniec sesji nie leży w wersji, ale brak gotowości przez 60 s już tak.

**Poprawka (jedna z dwóch):**

1. Minimalna, dopisać do „Ryzyko przyjęte”:

   > Użytkownik, który kończy sesję w każdym trzecim starcie zawieszonej wersji przed 120 s, opóźnia rollback do pierwszego startu, którego nie przerwie.

2. Mocniejsza, dopisać do „Zachowanie”:

   > Po 60 s bez gotowości w okresie próbnym supervisor zapisuje w pliku licznik + 1 z wyprzedzeniem. Koniec bez gotowości po tej chwili nie zapisuje go drugi raz, a koniec sesji go nie cofa. Rollback zostaje przy końcu dziecka.

   Ta opcja zmienia kryterium 1 ticketu dla końca sesji po 60 s, więc to decyzja Winstona i Sofii.

### L1. Zabicie, o którym supervisor zdecydował przed sygnałem, nie jest liczone (niska)

**Przebieg:**

1. Upływa 120 s albo przychodzi `ConfigBlocked`. Supervisor zabija dziecko.
2. Między `Kill` a odczytem końca przychodzi sygnał.
3. Według „Zachowanie” to koniec po sygnale, więc nie jest liczony. Wersja miała jednak pełne 120 s i nie zgłosiła gotowości.

Kierunek jest łagodny (fałszywe „nie”), ale tekst nie mówi, w której chwili supervisor sprawdza sygnał.

**Poprawka:**

> Koniec po zabiciu, o którym supervisor zdecydował przed sygnałem (120 s, `ConfigBlocked`), to nieudany start.

### L2. Dwóch właścicieli końca supervisora przy zapytaniu; pola wpisu; plik prośby (niska)

- WPF kończy proces supervisora kodem 0 (`Shutdown()` w `WmQueryEndSession`). Zdanie „`RunAsync` kończy się kodem ostatniego dziecka” dotyczy więc tylko wyniku `RunAsync`, a nie kodu procesu, który widzi Task Scheduler.
- Wpis `superviseSessionEnded {pid, exitCode, reason}` nie ma określonego `pid`, gdy żadne dziecko się nie skończyło. Nie ma też określonej pisowni `reason` (`logoff` czy `Logoff`).
- Kod 15 po sygnale zostawia `staging\handoff-<pid>.json`. Nikt go już nie przeczyta, bo `pid` następnego supervisora jest inny.

**Poprawka:**

> Kod procesu supervisora przy końcu sesji daje WPF (0); wynik `RunAsync` trafia tylko do wpisu. `superviseSessionEnded` ma `pid` i `exitCode` równe `null`, gdy żadne dziecko się nie skończyło, a `reason` to `logoff` albo `shutdown`. Plik prośby po kodzie 15 po sygnale zostaje w `staging\` (bez skutku, bo nazwę niesie `pid`).

### L3. „Odbiór epiki na UM760 (punkt 2)” nie ma celu (niska)

Planu odbioru epic-daily-use jeszcze nie ma. W `epic-daily-use.md` nie ma punktu 2 o końcu sesji.

**Poprawka:** w AD napisać, co odbiór ma zobaczyć:

> Restart w czasie startu bez gotowości: `failedStarts` w `probation.json` bez zmiany, po logowaniu `superviseProbationResumed` z tym licznikiem i brak `superviseRollback`. Dodatkowo anulowane zamknięcie (punkt M4).

## Pary jednostek, które budują się niezgodnie

| Para | Jednostka A | Jednostka B | Luka |
| --- | --- | --- | --- |
| P1 | `SupervisorRun` przerywa `SwitchAsync` po sygnale, bez `RestoreTask` | `SupervisorRun` kończy obserwację według reguły porażki z 14.2 | H1 |
| P2 | `NoteReady` po sygnale usuwa plik próby i czyści listę („jak dziś”) | `NoteReady` po sygnale niczego nie zmienia („nie zmienia pliku próby ani listy”) | M1 |
| P3 | Core sprawdza `Reason` po `Task.Delay` | Test z `FakeTimeProvider` oczekuje końca w backoffie bez przesuwania zegara | M2 |
| P4 | `RunAsync` wraca od razu po sygnale | `RunAsync` czeka na koniec bieżącego dziecka | M2 |
| P5 | Adapter i `RunAsync` dają kod i wpis `superviseSessionEnded` | WPF kończy proces kodem 0 przy zapytaniu | L2 |

## Poza zakresem (nie zgłaszam jako luki tej reguły)

Handoff z wersji w okresie próbnym, której dziecko kończy się kodem 15 bez gotowości (`--apply-version` autora), zastępuje plik próby. Nieudany handoff usuwa potem nowy plik i okres próbny bieżącej wersji ginie. To reguła 14.3 („Usunięcie”). Koniec sesji tylko zwiększa szansę na nieudany handoff. Warto ją dopisać do DW-397 (brzegi supervisora).
