# Przegląd zgodności z rzeczywistością: wpis 14.14 (AD-17, „Koniec sesji Windows”)

Data: 2026-11-29. Recenzent: niezależny (soczewka „reality check”). Maszyna: UM760 (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`, Windows 11 Pro 10.0.26300).
Zakres: `git diff` pliku `architecture-mediastation.md` (L819 „Prevents”, L834 „Gotowość”, L842 „Kody wyjścia”, L847–L853 „Koniec sesji Windows”) i 5 ostatnich wpisów `.memlog.md`.
Sprawdzone w kodzie: `SuperviseMode.cs`, `App.xaml`, `App.xaml.cs`, `CompositionRoot.cs`, `PowerNotifications.cs`, `SystemEventsDisplayChangeSource.cs`, `NativeMethods.txt`, `MediaStation.App.csproj`, `tools/install.ps1`.
Źródła: learn.microsoft.com, źródło .NET 10 (`dotnet/runtime` `release/10.0`, `dotnet/wpf` `release/10.0`), Old New Thing, metadane CsWin32 z cache NuGet.
Uruchomione: dwa skrypty PowerShell w osobnych, tymczasowych procesach. Wołają `Set/GetProcessShutdownParameters` tylko na sobie. Bez aplikacji, Edge, kontroli `tools/check-*` i wylogowania (kontrole na żywo są wyłączone).

Skala: **potwierdzone** (źródło albo test mówi to wprost), **częściowo** (źródło mówi mniej niż AD), **niepotwierdzone** (brak źródła), **sprzeczne** (źródło mówi inaczej).

## Werdykt

Fakty techniczne nowego punktu są prawdziwe dla .NET 10, WPF 10 i CsWin32 0.3.363. Autor sprawdził je w sieci, a ja potwierdziłem je w źródle i testem na UM760. Nie ma ustaleń krytycznych ani wysokich.
Dwa zdania z „Ryzyko przyjęte” (L853) są jednak nieścisłe: (1) anulowane zamknięcie nie kończy zawsze obu procesów, (2) kolejność zapytań ma więcej źródeł, niż mówi tekst. Do tego jest 5 niskich luk w opisie. Poprawki to zmiany tekstu. Decyzja zostaje.

## A. Twierdzenia potwierdzone

| Twierdzenie (linia) | Wynik | Źródło |
| --- | --- | --- |
| Windows zamyka procesy od wyższego poziomu do niższego; start `0x280`; `0x300–0x3FF` to pierwszy zakres aplikacji; `SHUTDOWN_NORETRY` = 1, bez okna ponowienia (L849) | potwierdzone | https://learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/nf-processthreadsapi-setprocessshutdownparameters |
| Proces bez uprawnień administratora może ustawić `0x3FF` (L849) | potwierdzone testem na UM760: `elevated=False`, `SetProcessShutdownParameters(0x3FF, 1)` → `ok=True`, odczyt `0x3FF`, flagi 1. Funkcja nie sprawdza zakresu: `0x4FF` i `0x500` też przechodzą. | test (skrypt tymczasowy) |
| Dziecko zostaje na `0x280`, poziom się nie dziedziczy (L849) | potwierdzone: dokumentacja „All processes start at shutdown level 0x280”. Test na UM760: rodzic `0x3FF`, dziecko z `Process.Start` (`UseShellExecute=false`, jak `ProcessChildLauncher`) czyta `0x280`, flagi 0. | dokumentacja jw. i test |
| `SystemEvents` w .NET 10 zawsze tworzy własny wątek `.NET System Events` (także z wątku STA), `IsBackground = true` (L848) | potwierdzone: `EnsureSystemEvents`, komentarz „We always create one even if the current thread is STA” | https://github.com/dotnet/runtime/blob/release/10.0/src/libraries/Microsoft.Win32.SystemEvents/src/Microsoft/Win32/SystemEvents.cs |
| Okno `SystemEvents` dostaje `WM_QUERYENDSESSION` | potwierdzone: `CreateWindowExW(0, …, WS_POPUP, 0,0,0,0, IntPtr.Zero, …)`, czyli ukryte okno najwyższego poziomu, nie message-only | jw. |
| `SessionEnding` przy `WM_QUERYENDSESSION`, synchronicznie, przed odpowiedzią (`Cancel ? 0 : 1`); `SessionEnded` tylko przy `WM_ENDSESSION` z `wParam != 0` (L848) | potwierdzone: `WindowProc`, `OnSessionEnding`, `OnSessionEnded` | jw. |
| Handler biegnie przez `SynchronizationContext.Send` kontekstu z chwili subskrypcji (L848) | potwierdzone, z niuansem (N5) | jw., `SystemEventInvokeInfo` |
| `SystemEvents` jest dostępne w aplikacji WPF `net10.0-windows` | potwierdzone: `Microsoft.Win32.SystemEvents.dll` leży w `Microsoft.WindowsDesktop.App\10.0.13` na UM760; projekt już subskrybuje `PowerModeChanged` (`PowerNotifications.cs:66`) i `DisplaySettingsChanged` (`SystemEventsDisplayChangeSource.cs:32`) | system plików, kod |
| Supervisor bez okna też ma ukryte okno WPF, które dostaje `WM_QUERYENDSESSION` | potwierdzone: `RunInternal` zawsze woła `EnsureHwndSource()`, a ta tworzy `HwndWrapper` (styl 0, rodzic `IntPtr.Zero`) | https://github.com/dotnet/wpf/blob/release/10.0/src/Microsoft.DotNet.Wpf/src/PresentationFramework/System/Windows/Application.cs |
| WPF woła `Shutdown`, gdy `SessionEnding` nie jest anulowane (L849) | potwierdzone: `WmQueryEndSession` → `Shutdown()` = `Shutdown(0)`; `CriticalShutdown` wysyła `ShutdownCallback` przez `BeginInvoke`, więc zamknięcie idzie po odpowiedzi na zapytanie | jw. |
| `Application.SessionEnding` obsługuje tylko `WM_QUERYENDSESSION` i biegnie w dispatcherze (L852, „Odrzucone”) | potwierdzone: `AppFilterMessage` obsługuje tylko `WM_ACTIVATEAPP` i `WM_QUERYENDSESSION`; okno należy do wątku dispatchera | jw. |
| Proces bez widocznego okna dostaje zapytanie, ale nie może zablokować zamknięcia | potwierdzone: Windows kończy taki proces, gdy odmówi albo nie odpowie w 5 s | https://learn.microsoft.com/en-us/windows/win32/shutdown/shutdown-changes-for-windows-vista |
| Sesja może się skończyć po powrocie wszystkich aplikacji z `WM_ENDSESSION` („proces może skończyć się przed wpisem”, L850) | potwierdzone | https://learn.microsoft.com/en-us/windows/win32/shutdown/wm-endsession ; https://devblogs.microsoft.com/oldnewthing/?p=3973 |
| CsWin32 0.3.363 generuje `SetProcessShutdownParameters` i `SHUTDOWN_NORETRY` (L849) | potwierdzone w `Windows.Win32.winmd` z `Microsoft.Windows.SDK.Win32Metadata` 71.0.30-preview (zależność 0.3.363): `Windows.Win32.System.Threading.Apis.SetProcessShutdownParameters(uint dwLevel, uint dwFlags)`, `KERNEL32.dll`, `SetLastError`; stała `Windows.Win32.System.WindowsProgramming.Apis.SHUTDOWN_NORETRY = 1` (uint); jest też `GetProcessShutdownParameters` | odczyt metadanych (System.Reflection.Metadata) |
| Zadanie i supervisor działają w sesji interaktywnej użytkownika, bez podniesienia | potwierdzone: `New-ScheduledTaskPrincipal -LogonType Interactive -RunLevel Limited` (`tools/install.ps1:158`) | kod |

## B. Ustalenia

### M1. Anulowane zamknięcie nie kończy zawsze obu procesów (średnia, **sprzeczne**)

- Twierdzenie (L853): „Anulowane zamknięcie (inna aplikacja blokuje, użytkownik wybiera Anuluj) kończy oba procesy już przy zapytaniu, jak dziś”.
- Co mówi źródło: Windows wysyła zapytania po kolei i przestaje je wysyłać, gdy jedna aplikacja odpowie zero: „The system stops sending WM_QUERYENDSESSION messages as soon as one application returns zero” (https://learn.microsoft.com/en-us/windows/win32/shutdown/wm-queryendsession). Windows pyta aplikacje „in turn” i każdą zamyka po `WM_ENDSESSION`, zanim zapyta następną (https://learn.microsoft.com/en-us/previous-versions/windows/desktop/mpc/application-shutdown-changes-in-windows-vista).
- Skutek: od 14.14 supervisor (`0x3FF`) dostaje zapytanie przed każdą zwykłą aplikacją. Dziecko ma `0x280`, ten sam poziom co typowa aplikacja, która blokuje (np. Notatnik z niezapisanym tekstem), a kolejność w jednym poziomie nie jest określona. Gdy aplikacja blokuje przed dzieckiem, supervisor już nie żyje, a dziecko dalej działa. Shell zostaje przed Elizą, ale bez nadzorcy: bez restartu po awarii i bez handoffu do następnego logowania. Przed 14.14 kolejność obu procesów była losowa, więc „jak dziś” też nie jest dokładne.
- Naprawa L853: zamień ostatnie zdanie na: „Anulowane zamknięcie (inna aplikacja blokuje, użytkownik wybiera Anuluj): supervisor dostaje zapytanie pierwszy, więc zawsze się kończy (WPF `Shutdown`). Dziecko kończy się tylko wtedy, gdy Windows zapytał je przed aplikacją, która blokuje. Inaczej dziecko działa bez supervisora (bez restartu po awarii i bez handoffu) do następnego logowania. Supervisor wraca przy następnym logowaniu.” Popraw też wpis `(question)` w memlogu, bo opisuje tylko jeden z dwóch wyników.

### M2. Kolejność zapytań ma więcej źródeł, niż mówi „Ryzyko przyjęte” (średnia, **częściowo**)

- Twierdzenie (L853): „dokumentacja `SetProcessShutdownParameters` mówi o kolejności zamykania procesów, a nie wprost o kolejności zapytań `WM_QUERYENDSESSION`”. Memlog: kolejność zapytań „opisuje tylko stary wpis grupy Microsoft”.
- Co mówią źródła:
  - Microsoft (archiwum, Vista): „the system sends WM_QUERYENDSESSION and WM_ENDSESSION serially to applications”; po `WM_ENDSESSION` Windows zamyka aplikację, a potem pyta następne „in turn”. https://learn.microsoft.com/en-us/previous-versions/windows/desktop/mpc/application-shutdown-changes-in-windows-vista
  - Microsoft (ADK, ocena „Shutdown Processes Duration”): po odpowiedzi na zapytanie Windows wysyła `WM_ENDSESSION` „to the same threads” i mierzy czas każdego procesu osobno. https://learn.microsoft.com/en-us/windows-hardware/test/assessments/shutdown-processes-duration
  - `ExitWindowsEx`: priorytet zamykania aplikacji względem innych aplikacji ustawia `SetProcessShutdownParameters`. https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-exitwindowsex
  - Raymond Chen (2020, 2025): programy dostają pytanie po kolei, następny dopiero po poprzednim. https://devblogs.microsoft.com/oldnewthing/20200414-00/?p=103671 ; https://devblogs.microsoft.com/oldnewthing/?p=111026
  - Wpis grupy z 2011 r. (https://groups.google.com/g/microsoft.public.vstudio.development/c/eqd63rFPhlo) to cytat z „Windows Internals” (Microsoft Press): Csrss przechodzi procesy sesji „in reverse order of their shutdown level” i każdemu wysyła parę `WM_QUERYENDSESSION`/`WM_ENDSESSION`, a potem go kończy.
- Co dalej jest niepotwierdzone: żadna bieżąca strona learn.microsoft.com nie mówi wprost „zapytania idą w kolejności poziomów” dla Windows 10/11. To potwierdzi tylko obserwacja (UM760, punkt 2 odbioru).
- Naprawa L853: zamień pierwsze zdanie na: „Strony Microsoft mówią, że zapytania i `WM_ENDSESSION` idą po kolei, proces po procesie (archiwum „Application Shutdown Changes in Windows Vista”, ADK „Shutdown Processes Duration”), a `SetProcessShutdownParameters` ustala kolejność procesów. Kolejność zapytań według poziomu opisuje „Windows Internals” (Csrss), a nie bieżąca dokumentacja API.” W memlogu zamień „stary wpis grupy Microsoft” na „cytat z Windows Internals (Microsoft Press) i archiwalna strona Microsoft o Vista”.

### N1. Wymuszony i krytyczny restart nie mają opisu (niska, **częściowo**)

- Twierdzenie (L849): „supervisor dostaje sygnał, zanim Windows zapyta dziecko, albo kończy się przed dzieckiem”. Tekst nie mówi, co dzieje się przy restarcie wymuszonym.
- Co mówi źródło: przy zamknięciu krytycznym („Shut down now”) Windows dalej wysyła `WM_QUERYENDSESSION`, z `ENDSESSION_CRITICAL`, i daje 1 s na odpowiedź (https://learn.microsoft.com/en-us/previous-versions/windows/desktop/mpc/application-shutdown-changes-in-windows-vista). `EWX_FORCE` pomija zapytanie tylko wtedy, gdy usługi terminalowe są wyłączone: „This flag has no effect if terminal services is enabled. Otherwise, the system does not send the WM_QUERYENDSESSION message” (https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-exitwindowsex). Bez zapytania gałąź „kończy się przed dzieckiem” zależy od tego, czy Windows kończy procesy w kolejności poziomów. Mówi to dokumentacja `SetProcessShutdownParameters` („shuts down processes from high dwLevel values to low”).
- Naprawa L849: dopisz po „W obu przypadkach nie zapisuje licznika.”: „Zamknięcie krytyczne też wysyła zapytanie (z `ENDSESSION_CRITICAL`, 1 s na odpowiedź); handler odpowiada od razu. Gdy Windows nie wysyła zapytania (`EWX_FORCE` bez usług terminalowych), supervisor kończy się przed dzieckiem tylko dzięki kolejności poziomów.”

### N2. Sygnał przychodzi też bez końca sesji (Restart Manager) (niska, **częściowo**)

- Twierdzenie (L848): `SessionEndReason` to `Logoff` albo `Shutdown`, a sygnał oznacza restart Windows albo wylogowanie (L847).
- Co mówi źródło: Restart Manager wysyła `WM_QUERYENDSESSION` z `ENDSESSION_CLOSEAPP`, gdy aplikacja trzyma plik do wymiany, a sesja się nie kończy (https://learn.microsoft.com/en-us/windows/win32/shutdown/wm-queryendsession). `SystemEvents.OnSessionEnding` sprawdza tylko `ENDSESSION_LOGOFF`, więc `CLOSEAPP` i `CRITICAL` dają `SystemShutdown` (źródło `SystemEvents.cs`, .NET 10). WPF `WmQueryEndSession` też woła `Shutdown` bez względu na `CLOSEAPP`, więc supervisor kończy się już dziś. Produkt jest self-contained (`tools/package.ps1:63`), więc aktualizacje .NET nie dotykają jego plików. Ryzyko jest małe.
- Naprawa L848: dopisz: „`Shutdown` obejmuje też `ENDSESSION_CLOSEAPP` (Restart Manager) i `ENDSESSION_CRITICAL`, bo `SystemEvents` ich nie rozróżnia. Przy `CLOSEAPP` sesja się nie kończy, ale WPF i tak kończy supervisora, jak dziś.”

### N3. Kod wyjścia procesu supervisora to 0 z WPF (niska, **częściowo**)

- Twierdzenie (L850): „`RunAsync` kończy się kodem ostatniego dziecka (0, gdy żadne dziecko się nie skończyło)”.
- Co mówi źródło: WPF przy zapytaniu woła `Shutdown()`, czyli `Shutdown(0)`. Późniejsze `app.Shutdown(code)` w `SuperviseMode.cs:55` nic nie zmienia, bo `CriticalShutdown` wraca od razu przy `IsShuttingDown` (`Application.cs`, WPF 10). `Dispatcher.InvokeAsync` po zamknięciu dispatchera daje operację przerwaną. Zdanie o `RunAsync` jest prawdziwe, ale proces (i „Last Run Result” zadania) ma zawsze kod 0.
- Naprawa L850: dopisz: „Proces supervisora kończy się wtedy kodem 0, bo WPF woła `Shutdown()` już przy zapytaniu; kod z `RunAsync` nie trafia do procesu.”

### N4. `superviseShutdownOrderFailed` jest prawie nieosiągalny; dowód ustawienia poziomu jest tani (niska, **potwierdzone z uwagą**)

- Twierdzenie (L849): „Błąd wywołania to `superviseShutdownOrderFailed {win32Error}` (`warn`)”.
- Co pokazał test na UM760: funkcja przyjmuje bez błędu nawet `0x4FF` i `0x500` z procesu bez podniesienia. Błąd zdarza się więc prawie nigdy, a sam wpis błędu nie dowodzi, że poziom działa. `SHUTDOWN_NORETRY` niewiele zmienia: supervisor nie ma widocznego okna, więc Windows i tak nie pokazuje dla niego okna blokady i kończy go po 5 s (strona Vista w M2). Flaga nie szkodzi.
- Naprawa L849: dopisz: „Po wywołaniu adapter czyta poziom przez `GetProcessShutdownParameters` (CsWin32) i loguje go raz w `superviseShutdownOrder {level, flags}` (`info`).” Dowód dla ticketu: test bez kategorii `Desktop`, który woła adapter i czyta `0x3FF` z flagą 1 (bez okna i pierwszego planu, więc działa przy wyłączonych kontrolach na żywo).

### N5. „Wątek bez `SynchronizationContext`” zmienia się przy subskrypcji (niska, **częściowo**)

- Twierdzenie (L848): „Subskrypcja powstaje … w wątku bez `SynchronizationContext` … Handler biegnie wtedy w wątku `.NET System Events`”.
- Co mówi źródło: `SystemEventInvokeInfo` bierze `AsyncOperationManager.SynchronizationContext`. Gdy `SynchronizationContext.Current` to `null`, ten getter ustawia na wątku subskrypcji nowy bazowy `SynchronizationContext` i go zwraca (`AsyncOperationManager.cs`, .NET 10). `Send` bazowego kontekstu woła handler od razu w wątku, który wysyła, czyli w `.NET System Events`. Wynik w AD jest więc prawdziwy. Ale po subskrypcji wątek z `Task.Run` ma już kontekst bazowy (`await` go pomija, a metoda `async` przywraca stary kontekst po pierwszym `await`).
- Naprawa L848: zamień „w wątku bez `SynchronizationContext`” na „w wątku bez własnego `SynchronizationContext` (`SystemEvents` ustawia wtedy kontekst bazowy, którego `Send` woła handler od razu w wątku `.NET System Events`)”. Test nie powinien sprawdzać, że `SynchronizationContext.Current` jest `null` po subskrypcji.

## C. Czego nie sprawdziłem

- Rzeczywistej kolejności zapytań na Windows 11 26300 przy wylogowaniu i restarcie. Kontrole na żywo są wyłączone, a wylogowanie przerywa pracę maszyny. Zostaje punkt 2 odbioru epiki na UM760.
- Czy Task Scheduler sam kończy instancję zadania przy wylogowaniu (job zadania), zanim Csrss dojdzie do procesów. Nie znalazłem źródła. Skutek byłby taki sam (oba procesy kończą się razem), ale nie jest wykluczone, że supervisor zobaczy koniec dziecka przed swoim końcem.
