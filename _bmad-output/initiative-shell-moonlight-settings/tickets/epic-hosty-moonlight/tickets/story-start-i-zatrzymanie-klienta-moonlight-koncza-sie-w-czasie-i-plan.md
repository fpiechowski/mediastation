---
title: 'Start i zatrzymanie klienta Moonlight kończą się w czasie i prawdziwym wpisem'
type: bugfix
ticket: '5'
created: '2026-12-26'
status: built
baseline_revision: '8e74251d4787dc05b345263049bdef951219ecac'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment, adversarial]
review_loop_iteration: 0
followup_review_recommended: false
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-mediastation-mvp/deferred-work.md
  - src/MediaStation.App/Hosts/ProcessAppHost.cs
  - src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs
  - tests/MediaStation.Core.Tests/adr-test-waits-hang-guard-or-fake-time.md
warnings: []
deferred:
  - summary: >-
      AD-10 opisuje stały limit 30 s dla `quit` i stare czasy startu i stopu; po tickecie 3.5 krótszy `stoppingTimeout` skraca te limity.
    evidence: |-
      Brief etapu dev: tekst AD dla nowego zachowania jest obsługiwany nad biletem. `HostStopBudget` w `Hosts/HostTimes.cs`.
    location: >-
      _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-10)
    severity: low
  - summary: >-
      DW-NEW-3.5-1: Stop w czasie szukania procesu do przejęcia nie przerywa startu; program otwiera się po Stop.
    evidence: |-
      Start rejestruje sesję dopiero w `RegisterForStartAsync`, po szukaniu z WMI. Zachowanie starsze niż 3.5.
    location: >-
      src/MediaStation.App/Hosts/ProcessAppHost.cs (TryReportExisting, RegisterForStartAsync)
    severity: medium
  - summary: >-
      DW-NEW-3.5-2: praca Windows bez limitu (WMI, start procesu, zabicie drzewa, log `quit`) może przegrać z krótkim terminem.
    evidence: |-
      Limity obejmują tylko czekanie na timerach; testy mają sztuczny czas.
    location: >-
      src/MediaStation.App/Platform/System/ProcessCommandLines.cs; src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs
    severity: low
  - summary: >-
      DW-NEW-3.5-3: kontrola czasu nieudanego startu Moonlighta nie ma dolnej granicy ani krótkiego terminu (reszta DW-304).
    evidence: |-
      `Get-FailTimingProblems` ma tylko górną granicę; M2 nie ma wariantu z `startingTimeout` 10.
    location: >-
      tools/check-moonlight-host.ps1 (Get-FailTimingProblems, M2)
    severity: low
---

<intent-contract>

## Intent

**Traces:** E03-REQ-22, INV-5, INV-7, INV-8

**Problem:** Host Moonlight ma osiem małych wad w starcie i zatrzymaniu (DW-304, DW-305, DW-320, DW-385, DW-387, DW-389, DW-391, DW-607). Start i stop mogą przegrać z terminem Orchestratora, fakt okna może przyjść po końcu procesu, a wpis `appStopped` może podać `quit`, którego nie było.

**Approach:** Host zgłasza przyczynę nieudanego startu przed czytaniem logu klienta, a czekanie w Stop mieści w `stoppingTimeout`. Fakt okna i stan sesji zmieniają się w jednej sekcji pod `_gate`. Host zwalnia pomocnicze obiekty procesu.

## Boundaries & Constraints

**Always:**
- INV-5, INV-7, INV-8. Każdy `stoppingTimeout` 1–600 i każdy `startingTimeout`, który walidacja przyjmuje dziś, zostaje przyjęty.
- Przy domyślnych czasach (`startingTimeout` 30, `stoppingTimeout` 45) limity się nie zmieniają: okno 20 s, `quit` 30 s, cisza po zniknięciu okna 3 s, `WM_CLOSE` 5 s, czekanie po zabiciu 5 s.
- Jeden proces daje najwyżej jeden `ProcessExited`, a `ProcessExited` stopu stoi przed jego `CommandCompleted` (DW-58).
- Nieudany start daje jeden `warn` z pętli (`commandFailed`); wpis hosta `moonlightStartFailed` zostaje na `info`.
- Klucz klienta, adresy i nazwy komputerów nie trafiają do nowych pól logu ani do nowych fixture'ów. Nowe pole ma tylko liczbę.
- Pod `_gate` host nie czyta procesu, okien ani plików. Pod nim wolno: zmienić stan, zapisać wpis i wywołać `_post`, który tylko wkłada fakt do kolejki.
- `hitl` zostaje `false`. Testy .NET idą tylko z filtrem `Category!=Desktop`.

**Never:**
- Zmiana w `src/MediaStation.App/Hosts/Browser/`, `src/MediaStation.Core/`, `web/`, `apps.json`, `input.json`, `settings.json` i w walidacji konfiguracji.
- Zapis w danych Moonlight.
- Zmiana tego, co Stop mówi o procesie, którego Windows nie pozwala zabić (DW-608, DW-609, backlog).
- Tabela końca sesji, „Rozłącz” i `gameResult` (3.6, 3.7), jeden klient Moonlight dla dwóch hostów (3.6, 3.8), kafelki komputerów (3.2).
- Zwalnianie procesu żywej sesji: używa go obserwator wyjścia.
- W `CompositionRoot` nic poza dwoma argumentami z listy zadań (3.2 zmienia ten plik równolegle).
- Live checki, sondy, start aplikacji i Moonlight, konto Netflix.

## I/O & Edge-Case Matrix

„Zapas” to różnica między terminem Orchestratora a końcem czekania hosta.

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E03-REQ-22 (DW-304) | Najkrótszy termin | `startingTimeout` 1 albo 2, brak okna strumienia | `starting>failed` z przyczyną `CommandFailed` przed terminem; jeden `warn commandFailed {windowNotFound}` | Bez `TimerElapsed` |
| E03-REQ-22 (DW-305) | Wolny log klienta | Czytanie logu trwa 3 s, `startingTimeout` 1, 2 albo 10 | Jak wyżej; `moonlightStartFailed` przychodzi później, z pełną diagnostyką | Wyjątek z logu: `moonlightDiagnosticsFailed`, bez drugiego `CommandFailed` |
| E03-REQ-22 (DW-305) | Pomiar | Wolny log 3 s | `diagnosticsMs` co najmniej 3000 | — |
| E03-REQ-22 (DW-305) | Start bez diagnostyki | `clientNotFound`, `unknownApp`, `processStartFailed`, `stoppedDuringStart` | `diagnosticsMs: 0` | — |
| E03-REQ-22 (DW-320) | Stop po znalezieniu okna, start procesu | Stop kończy się, zanim host zgłosi okno | Brak `AppWindowAttached`; `CommandFailed` startu, powód `stoppedDuringStart`; proces zabity | Jeden `ProcessExited` |
| E03-REQ-22 (DW-320) | Stop w czasie sondy | Stop kończy się w czasie szukania okna własnej sesji | Brak faktu okna po `ProcessExited` | — |
| E03-REQ-22 (DW-607) | Koniec procesu w czasie sondy | Obserwator zgłosił wyjście, zanim sonda użyła okna | Brak `AppWindowAttached` po `ProcessExited` | — |
| E03-REQ-22 (DW-607) | Koniec procesu w starcie z adopcją | To samo w `StartApp` przejętej sesji | Brak faktu okna martwego procesu; start uruchamia nowy proces | — |
| E03-REQ-22 (DW-385) | Krótki termin, uparty klient | `stoppingTimeout` 1, 5, 10 albo 40; klient ignoruje `quit` i `WM_CLOSE` | `stopping>notRunning` z przyczyną `ProcessExited` przed terminem | Drzewo zabite |
| E03-REQ-22 (DW-385) | Krótki termin, proces przeżywa zabicie | `stoppingTimeout` 10, korzeń nie kończy się | `ProcessExited` przed terminem | Jeden `warn processKillTimedOut` z użytym limitem |
| E03-REQ-22, INV-7 (DW-385) | Domyślny termin | `stoppingTimeout` 45, uparty klient | Zabicie po 35 s, jak dziś | — |
| E03-REQ-22 (DW-387) | Wyjątek zabicia drzewa | `KillTree` rzuca `AggregateException` | Stop kończy się `ProcessExited` i `CommandCompleted` | Bez `CommandFailed` |
| E03-REQ-22 (DW-389) | Martwy korzeń przy Stop | `HasExited` prawda, obserwator jeszcze milczy | `appStopped {graceful: true, stage: "none"}`; brak `quit` i `WM_CLOSE` | — |
| E03-REQ-22 (DW-391) | Proces `quit` | Koniec Stop, także gdy `quit` przeżył zabicie | Obiekt `quit` zwolniony raz; obiekt korzenia nie | — |
| E03-REQ-22 (DW-391) | Odrzucony kandydat | Aplikacja dostała sesję w czasie szukania albo kandydat już się skończył | Obiekt kandydata zwolniony raz | — |

</intent-contract>

## Code Map

Numery linii są z bazy `5dafeba8`.

**App, do zmiany** (`src/MediaStation.App/`)
- `Hosts/HostTimes.cs:19` -- `HostWindow.Timeout(int)`: `clamp(s − 2, 1, 20)`. Używają go oba hosty; `MoonlightCli.WindowTimeout` (`Moonlight/MoonlightCli.cs:52`) tylko go woła i powtarza opis.
- `Hosts/ProcessAppHost.cs` -- `_gate` (:41); `Stop` (:119) i `StopCoreAsync` (:680); `MarkStopping` (:229); `RegisterForStartAsync` (:242); `CloseAndKillAsync` (:288); `ReportStarted` (:324, bez zamka); `TryAdopt` (:340, rejestracja i fakt w dwóch sekcjach); `OpenCandidate` (:450); `PostWindow` (:474, dziś zamek na sesji); `WatchExit` (:515, wzór jednej sekcji); `TryReportWindowChange` (:589, wzór sprawdzenia); `ProbeOwnSession` (:635) i `ReportAdoptedSession` (:659, oba bez zamka).
- `Hosts/Moonlight/MoonlightHost.cs` -- stałe limitów (:56–68); `StopSessionAsync` (:288); gałąź nieudanego startu (:412–426); `TimeoutDiagnostics` (:466); `StopSessionWithQuitAsync` (:506, martwy korzeń :514, `finally` :582); `KillTreeAndWaitAsync` (:773); `FailWith` (:776).
- `Hosts/Native/NativeAppHost.cs` -- konstruktor (:59), `StopSessionAsync` (:116), `RegisterForStartAsync` (:188), gałąź nieudanego startu (:247–259).
- `Hosts/ProcessTreeStop.cs:63` -- `KillTreeAndWaitAsync`, wywołanie `KillTree` bez osłony.
- `Hosts/HostProcess.cs`, `Hosts/SystemHostProcess.cs:87` -- `IHostProcess` i `KillTree`; `CloseMainWindow` ma taki sam `catch`.
- `Hosts/HostSession.cs` -- opis `Elevated` mówi o zamku sesji.
- `CompositionRoot.cs:722`, `:743` -- argument `windowTimeout` obu hostów.

**App i Core, tylko do odczytu**
- `Core/Orchestrator/Orchestrator.Attach.cs:24` -- `AppWindowAttached` w `NotRunning` to adopcja. Dlatego spóźniony fakt ożywia kafelek.
- `Core/Orchestrator/Orchestrator.Stop.cs:86` -- termin `Stopping` rusza w tym samym kroku co `StopApp`.
- `Hosts/Browser/BrowserHost.Launch.cs:127`, `BrowserHost.Stop.cs:134` -- wołają `KillTree`, więc poprawka w `SystemHostProcess` obejmuje je bez zmiany pliku.
- `tools/check-moonlight-host.ps1` -- M2 czeka na `moonlightStartFailed`, potem na `failed`; M3 (`clientNotFound`) czeka tylko na `failed`. Obie kolejności po zmianie są dobre, a skrypt zostaje bez zmian.

**Testy** (`tests/MediaStation.Core.Tests/`)
- `MoonlightHostTests.Rig` (:2374): `ClientLog`, `StartDelay` (wzór wolnego szwu, który przesuwa `Time`), `FakeWindows.OnNextEnumeration` (:3018), `BlockFirstProcessListing`. Wzór wyścigu: `App_mode_observer_drops_a_change_when_the_client_exits_during_the_read` (:450).
- `NativeAppHostTests.Rig` (:1423): `ReadElevated` to szew między znalezieniem okna a faktem. `FakeWindows` nie ma `OnNextEnumeration`.
- `HostSessionRaceTests.World` -- wspólna powierzchnia hostów `native` i `moonlight`. Test źródłowy zamyka tam listę wpisów `warn`; nie dodawaj nowego.
- `MoonlightFailedStartLoopTests`, `MoonlightQuitLoopTests`, `NativeAppLoopTests` -- prawdziwa pętla i termin Orchestratora na sztucznym zegarze.
- `TestWait.AdvanceUntilLimit` -- zatrzymuje zegar przed terminem. Użyj go w każdym teście terminu.
- `CompositionRootStartupOrderTests.cs:141`, `:229` -- sprawdza argumenty na tekście źródła; `NativeExe.Find, ProcessElevation.Read);` musi dalej kończyć konstruktor.
- `IHostProcess` mają cztery zaślepki: `MoonlightHostTests`, `NativeAppHostTests`, `ProcessTreeStopTests`, `BrowserHostTests.Support.cs`. Konstruktor `NativeAppHost` woła też `tests/MediaStation.App.Tests/NativeAdoptionProcessTests.cs:157`.

## Tasks & Acceptance

**Execution:** (kolejność jest ważna)

Krok 1, szwy bez zmiany zachowania:
- [x] `src/MediaStation.App/Hosts/HostProcess.cs`, `SystemHostProcess.cs` -- `IHostProcess : IDisposable`; `Dispose` zwalnia `Process`, a proces działa dalej; po nim właściwości i `KillTree` nie rzucają -- DW-391.
- [x] `src/MediaStation.App/Hosts/ProcessAppHost.cs`, `Moonlight/MoonlightHost.cs`, `Native/NativeAppHost.cs` -- dodaj parametr konstruktora `TimeSpan stoppingTimeout` zaraz po `windowTimeout`, z tą samą kontrolą `> 0`; jeszcze go nie używaj -- host zna swój termin.
- [x] `src/MediaStation.App/CompositionRoot.cs` -- w obu hostach podaj `TimeSpan.FromSeconds(config.Settings.StoppingTimeout)` zaraz po limicie okna -- to jedyne źródło wartości.
- [x] `tests/MediaStation.Core.Tests/MoonlightHostTests.cs`, `NativeAppHostTests.cs`, `ProcessTreeStopTests.cs`, `BrowserHostTests.Support.cs`, `tests/MediaStation.App.Tests/NativeAdoptionProcessTests.cs` -- zaślepki dostają `Dispose` (z licznikiem `DisposeCalls` w dwóch pierwszych) i `KillThrows` (wyjątek z `KillTree`); `Rig` dostaje `stoppingTimeout` (domyślnie 45 s), a rig Moonlight `ClientLogDelay` (przesuwa `Time` w szwie logu); `FakeWindows` hosta `native` dostaje `OnNextEnumeration` -- szwy z biletu.

Krok 2, testy czerwone:
- [x] Pliki testów z tabeli w Design Notes -- dodaj testy z tabeli; dostosuj cztery dotychczasowe miejsca opisane pod tabelą -- wiersze macierzy.
- [x] Ten plan, `## Verification` -- uruchom nowe testy na kodzie z kroku 1; zapisz nazwę i komunikat asercji każdego czerwonego testu -- wymaga tego `Verify` biletu.

Krok 3, poprawki:
- [x] `src/MediaStation.App/Hosts/HostTimes.cs`, `Moonlight/MoonlightCli.cs` -- `HostWindow.Timeout`: dla 1 i 2 s połowa terminu, dla reszty `min(s − 2, 20)`; dodaj czyste funkcje budżetu stopu (Design Notes, „Budżet stopu”); popraw opisy -- DW-304, DW-385.
- [x] `src/MediaStation.App/Hosts/ProcessAppHost.cs`, `HostSession.cs` -- jedna sekcja faktu okna, oznaczenie sesji w sekcji jej usunięcia, budżet w `CloseAndKillAsync` i `RegisterForStartAsync`, zwalnianie kandydata (Design Notes) -- DW-320, DW-385, DW-391, DW-607.
- [x] `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs` -- kolejność nieudanego startu, `diagnosticsMs`, limity `quit` z budżetu, etap `none`, zwolnienie `quit` w `finally`; popraw opis klasy i `StopBudget` -- DW-304, DW-305, DW-385, DW-389, DW-391.
- [x] `src/MediaStation.App/Hosts/Native/NativeAppHost.cs` -- użyj nowych metod bazy w Stop i w starcie -- ten sam kontrakt w obu hostach.
- [x] `src/MediaStation.App/Hosts/SystemHostProcess.cs`, `ProcessTreeStop.cs` -- `AggregateException` nie wychodzi z `SystemHostProcess.KillTree`, a `KillTreeAndWaitAsync` po wyjątku z `KillTree` (`AggregateException`, `InvalidOperationException`, `Win32Exception`) dalej czeka na korzeń; bez nowego wpisu w logu -- DW-387.

Krok 4, dokumenty:
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- osiem wpisów: `status: done <data>` i `resolution` z commitem i nazwami testów; DW-607 ma też właściciela `ticket 3.5`; w DW-304 zapisz, że wariant żywy M2 nie biegł (`live checks off`) -- wzór: DW-604.

**Acceptance Criteria:**
- **E03-REQ-22-A (DW-304, DW-305):** IF okno strumienia nie powstanie, THEN MoonlightHost shall wysłać `CommandFailed{windowNotFound}` przed terminem `Starting`, także gdy czytanie logu klienta trwa dłużej niż zapas.
- **E03-REQ-22-B (DW-305):** Wpis `moonlightStartFailed` shall mieć pole `diagnosticsMs`.
- **E03-REQ-22-C (DW-320):** IF Stop przyjdzie między znalezieniem okna a zgłoszeniem, THEN host shall nie wysłać `AppWindowAttached` tej sesji.
- **E03-REQ-22-D (DW-607):** IF proces skończył się przed zgłoszeniem okna z sondy albo ze startu z adopcją, THEN host shall nie wysłać `AppWindowAttached` po `ProcessExited`.
- **E03-REQ-22-E (DW-385):** WHEN `stoppingTimeout` jest krótszy niż budżet zamknięcia, host shall wysłać `ProcessExited` przed terminem `Stopping`.
- **E03-REQ-22-F, INV-7 (DW-385):** MediaStation shall przyjmować każdy `stoppingTimeout` od 1 do 600.
- **E03-REQ-22-G (DW-387):** IF zabicie drzewa rzuci `AggregateException`, THEN host shall wysłać `ProcessExited`, a potem `CommandCompleted`.
- **E03-REQ-22-H (DW-389):** IF proces klienta nie żyje w chwili Stop, THEN `appStopped` shall mieć `stage: "none"`.
- **E03-REQ-22-I (DW-391):** WHEN Stop się kończy, MoonlightHost shall mieć zwolniony obiekt procesu `quit`.
- **E03-REQ-22-J (DW-391):** WHEN host odrzuci otwartego kandydata adopcji, host shall zwolnić jego obiekt procesu.
- **INV-8:** WHILE czasy są domyślne, host shall zachować dotychczasowe limity startu i stopu.

## Implementation Notes

Dev, ALDER (płyta `B760 Pro RS/D4`), baza `8e74251d`.

**Decyzje (auto):**
- `HostStopBudget` (`Hosts/HostTimes.cs`) ma dwie czyste funkcje: `Left` (czas na etapy) i `Limit` (limit jednego etapu). Testy tabeli są w `MoonlightCliTests`.
- Testy krótkiego terminu używają nowego zegara `SteppedTime` (`tests/MediaStation.Core.Tests/SteppedTime.cs`). `StepUntil` przesuwa zegar tylko do timerów kodu przed terminem. Stałe kroki `TestWait.AdvanceUntil` są za duże dla terminu 1 s.
- Nieudany start strumienia ma jedną metodę `MoonlightHost.FailStartedProcess`. `FailWith` zostaje dla startu bez diagnostyki (`diagnosticsMs: 0`).
- `ProcessTreeStop.CloseThenKillAsync` ma drugie przeciążenie z `Func<TimeSpan>` na czekanie po zabiciu. `BrowserHost` woła stare przeciążenie, więc jego plik się nie zmienia.

**Odstępstwa od planu i niespodzianki:**
- Zaślepka `IHostProcess` w `BrowserHostTests.Support.cs` dostała tylko pusty `Dispose`. Żaden test przeglądarki nie potrzebuje `KillThrows`.
- Testy `MoonlightHostTests` i `MoonlightFailedStartLoopTests`, które czytają `moonlightStartFailed` po `CommandFailed`, czekają teraz na ten wpis.
- Wiersz `stoppingTimeout` 40 w `MoonlightQuitLoopTests` przechodził też na kodzie z kroku 1, bo stary stop kończy się po 35 s. Tabela w Design Notes oznaczała go jako czerwony. To straż, nie dowód błędu.
- W `MediaStation.Core` jest kontrakt `Action`, więc osłona w `SystemHostProcess` ma parametr `System.Action`.
- Po przeglądzie: `ReportAdoptedSession` kończy powodem `stoppedDuringStart` start, któremu Stop zabrał przejętą sesję (nowa metoda `FailStoppedStart` w obu hostach). Bez tego start uruchamiał nowego klienta po Stop.
- Po przeglądzie: etap `none` obejmuje też tryb aplikacji. To odstępstwo od Design Notes („tylko w ścieżce strumienia”), bo E03-REQ-22-H nie ogranicza trybu.

**Pliki:** `Hosts/HostProcess.cs`, `HostSession.cs`, `HostTimes.cs`, `ProcessAppHost.cs`, `ProcessTreeStop.cs`, `SystemHostProcess.cs`, `Moonlight/MoonlightCli.cs`, `Moonlight/MoonlightHost.cs`, `Native/NativeAppHost.cs`, `CompositionRoot.cs` (tylko dwa argumenty `stoppingTimeout`), testy w `tests/MediaStation.Core.Tests/` i jeden argument w `tests/MediaStation.App.Tests/NativeAdoptionProcessTests.cs`.

## Plan Change Log

## Review Triage Log

### 2026-12-26 — Review pass
- verdicts: 33 findings — high 0, medium 3, low 25, false 5, maybe-false 0
- findings:
  - `[medium]` `[patch]` (blind) Stop w czasie zgłaszania przejętej sesji przez start uruchamia nowego klienta — potwierdzone w `ReportAdoptedSession`: `TryPostWindow` zwraca `false` i start idzie dalej. Poprawka: taki start kończy się `stoppedDuringStart`. Zastosowano: `ReportAdoptedSession` po zabraniu sesji woła `FailStoppedStart`; test `A_stop_during_a_start_that_adopts_fails_the_start_and_starts_nothing` (oba hosty, czerwony przed poprawką).
  - `[low]` `[patch]` (blind) Tryb aplikacji przy martwym korzeniu nie daje etapu `none` — sprawdzenie `HasExited` obejmuje teraz też tryb aplikacji. Zastosowano: gałąź trybu aplikacji w `MoonlightHost.StopSessionAsync`; test `App_mode_stop_of_a_root_that_already_exited_has_no_stage` (czerwony przed poprawką).
  - `[low]` `[reject]` (blind) Limit 0 daje zabicie bez czekania i `processKillTimedOut` — limit 0 jest tylko wtedy, gdy wcześniejsze etapy zużyły cały termin; plan mówi „nie mniej niż 0”, a poprawka dodaje dolny próg.
  - `[low]` `[patch]` (blind) Zamknięcie poprzedniej sesji przy restarcie nie ma testu i nie zostawia rezerwy — dodany test. Rezerwa odrzucona: przy `startingTimeout` < 12 taki restart kończył się dotąd `TimerElapsed`, teraz ma przyczynę. Zastosowano: test `A_restart_with_a_short_window_limit_shortens_the_close_of_the_old_session`.
  - `[low]` `[patch]` (blind) Opis klasy obiecuje zwalnianie każdego nietrzymanego procesu — opis poprawiony. Zastosowano: opis klasy `ProcessAppHost`.
  - `[false]` `[reject]` (blind) Zwolniony wrapper mówi, że żywy proces się skończył — nikt nie czyta zwolnionego wrappera: `quit` jest zwalniany w `finally` po `KillQuit`, a kandydat od razu znika.
  - `[low]` `[patch]` (blind) `SteppedTime.StepUntil` nie ma testu w `TestWaitTests`, a komentarz obiecuje za dużo — dodany test i poprawiony komentarz. Zastosowano: test `StepUntil_goes_to_the_deadline_after_the_guard_and_fails_when_the_condition_never_holds` w `TestWaitTests`, komentarz `SteppedTime`.
  - `[low]` `[defer]` (blind) AD-10 dalej podaje stały limit `quit` 30 s — brief zostawia tekst AD warstwie nad biletem.
  - `[low]` `[patch]` (blind) DW-320 nie ma bezpośredniego testu dla Moonlighta — dodany test. Test zamka w `TryAdopt` odrzucony: szew wewnątrz zamka zakleszcza test. Zastosowano: test `A_stop_between_the_window_and_its_report_fails_the_start`.
  - `[low]` `[reject]` (blind) DW-387 połyka odmowę zabicia bez śladu — plan i bilet nie chcą nowego wpisu; proces z prawami administratora to DW-608 i DW-609.
  - `[low]` `[reject]` (blind) Reszty DW-304 i DW-305 nie mają wpisu — brief każe zapisać je w `resolution` DW-304; live checki są wyłączone.
  - `[low]` `[reject]` (blind) Diagnostyka po `CommandFailed` może pochodzić z nowego klienta — wymaga restartu w czasie czytania logu, dotyczy tylko wskazówek we wpisie; poprawka dodaje górną granicę czasu. Ryzyko jest w Design Notes.
  - `[false]` `[reject]` (blind) Zapis weryfikacji w planie jest niepełny — to uwaga o planie bez wady kodu; bramka i `## Auto Run Result` są na końcu buildu.
  - `[medium]` `[patch]` (edge) Stop w czasie zgłaszania przejętej sesji: start uruchamia nowy proces — jak pierwszy wiersz. Zastosowano: `ReportAdoptedSession` po zabraniu sesji woła `FailStoppedStart`; test `A_stop_during_a_start_that_adopts_fails_the_start_and_starts_nothing` (oba hosty, czerwony przed poprawką).
  - `[low]` `[reject]` (edge) Restart z upartym poprzednim procesem zużywa cały limit okna — start kończy się przyczyną przed terminem; dotąd był to `TimerElapsed`.
  - `[low]` `[reject]` (edge) Zerowy czas etapu — jak trzeci wiersz.
  - `[low]` `[reject]` (edge) Log nowszego uruchomienia we wpisie — jak dwunasty wiersz.
  - `[low]` `[patch]` (edge) Proces nieudanego startu nie jest zwalniany, wbrew opisowi klasy — opis poprawiony; DW-391 obejmuje tylko `quit` i kandydata. Zastosowano: opis klasy `ProcessAppHost`.
  - `[low]` `[patch]` (edge) Tryb aplikacji loguje etap zamknięcia dla martwego procesu — jak drugi wiersz. Zastosowano: gałąź trybu aplikacji w `MoonlightHost.StopSessionAsync`; test `App_mode_stop_of_a_root_that_already_exited_has_no_stage` (czerwony przed poprawką).
  - `[low]` `[patch]` (gap) Brak testu Moonlighta dla Stop między znalezieniem okna a zgłoszeniem — dodany test. Zastosowano: test `A_stop_between_the_window_and_its_report_fails_the_start`.
  - `[low]` `[patch]` (gap) Brak testu skróconego zamknięcia poprzedniej sesji przy restarcie — dodany test. Zastosowano: test `A_restart_with_a_short_window_limit_shortens_the_close_of_the_old_session`.
  - `[low]` `[patch]` (gap) Brak testu krótkiego `stoppingTimeout` na ścieżce „okno znikło, klient żyje” — dodany test. Zastosowano: test `A_client_left_without_its_window_is_ended_before_a_short_stopping_deadline` (2 przypadki).
  - `[medium]` `[patch]` (gap) Stop w czasie zgłaszania przejętej sesji pozwala startowi uruchomić nowego klienta — jak pierwszy wiersz. Zastosowano: `ReportAdoptedSession` po zabraniu sesji woła `FailStoppedStart`; test `A_stop_during_a_start_that_adopts_fails_the_start_and_starts_nothing` (oba hosty, czerwony przed poprawką).
  - `[low]` `[reject]` (intent) Lista procesów, lista okien i `KillTree` dalej stoją przed `CommandFailed` — to te same odczyty, które czekanie na okno robi co 100 ms; decyzja planu.
  - `[low]` `[reject]` (intent) DW-387 sprawdzony częściami, a zmiana sięga `BrowserHost` — prawdziwy `AggregateException` wymaga procesu z wyższymi prawami; przeglądarka przestaje dostawać wyjątek, zgodnie z kontraktem `KillTree`.
  - `[low]` `[patch]` (intent) DW-320 ma bezpośredni test tylko dla `native` — dodany test Moonlighta. Zastosowano: test `A_stop_between_the_window_and_its_report_fails_the_start`.
  - `[low]` `[reject]` (intent) Tryb aplikacji i „proces przeżywa zabicie” mają testy tylko na poziomie hosta, na sztucznym czasie — live checki są wyłączone.
  - `[low]` `[patch]` (intent) Reguła zamknięcia poprzedniej sesji nie ma testu — dodany test. Zastosowano: test `A_restart_with_a_short_window_limit_shortens_the_close_of_the_old_session`.
  - `[low]` `[patch]` (intent) Proces nieudanego startu nie jest zwalniany — intencja tego nie żąda; poprawiony opis klasy. Zastosowano: opis klasy `ProcessAppHost`.
  - `[low]` `[defer]` (intent) AD-10 nie ma nowej reguły czasów — jak ósmy wiersz.
  - `[false]` `[reject]` (intent) Punkty żywe nie są sprawdzone — intencja oznacza je `not-applicable`.
  - `[false]` `[reject]` (intent) Funkcje budżetu i osłona procesu nie mają czerwonego biegu — plan zapisuje, że to nowy kod.
  - `[false]` `[reject]` (intent) Sekcja faktu okna nie czyta `HasExited` — wymaganie dotyczy kolejności, a `ExitReported` i `ProcessExited` powstają w jednej sekcji pod `_gate`.
## Design Notes

Każda decyzja niżej jest `(auto)`, 2026-12-26.

**Nieudany start (DW-304, DW-305).** Kolejność dla `windowTimeout` i `exitedBeforeWindow`:
1. Odczytaj drzewo procesów i listę okien. Zabicie drzewa usuwa okna, więc ten odczyt idzie pierwszy. To te same dwa odczyty, które host robi co 100 ms w czekaniu na okno.
2. Zabij drzewo i wyślij `CommandFailed`. Jak dziś host nie czeka tu na koniec procesu.
3. Odczytaj log klienta (skan `%TEMP%` i plik) i zapisz `moonlightStartFailed`.

Wolna praca z plikami nie opóźnia już przyczyny, więc nie potrzebuje limitu ani timera. Limit czasu odrzucony: gubi diagnostykę i wymaga porzuconego zadania. `CommandFailed` przed zabiciem odrzucony: szybkie „Uruchom ponownie” spotkałoby żywego klienta. Pozostałe powody zachowują kolejność wpis, potem fakt.

`diagnosticsMs` to suma czasu kroków odczytu 1 i 3 na `_time`, bez zabicia drzewa. Bez diagnostyki ma wartość 0. Wyjątek po kroku 2 nie może dać drugiego `CommandFailed`.

**Jedna sekcja (DW-320, DW-607).** Jest jedna metoda, która wysyła fakt okna. Host czyta `elevated` przed zamkiem. Potem pod `_gate`:

```csharp
if (session.Stopping || session.ExitReported || !IsCurrent(appId, session)) return false;
session.Hwnd = window.Hwnd;      // LogAttached tam, gdzie jest dziś
_post(new AppWindowAttached(...));
completed?.Invoke();             // CommandCompleted startu
return true;
```

- Używają jej: start (`TryReportStarted`, dziś `ReportStarted`), sonda, start przejętej sesji i `TryReportWindowChange`.
- `TryAdopt` rejestruje sesję, zapisuje wpis i wysyła fakty w tej samej sekcji. Między rejestracją a faktem nie ma już miejsca na Stop.
- Zamek na sesji znika, bo `Elevated` zmienia się tylko pod `_gate`. Reguła „tylko z `false` na `true`, jeden wpis `programElevated`” zostaje.
- `StopCoreAsync` ustawia `Stopping` i `StopRequested` w sekcji, która usuwa sesję, jak robi to `RegisterForStartAsync`. `MarkStopping` jest wtedy zbędne.
- Gdy `TryReportStarted` zwróci `false`, start idzie w dotychczasową gałąź nieudanego startu z powodem `stoppedDuringStart`.
- Granica bez zmian: Stop w czasie szukania procesu do przejęcia nie przerywa startu. Start uruchamia wtedy nowy proces i zgłasza jego okno, więc Orchestrator o nim wie.

**Budżet stopu (DW-385).** `Stop` zapisuje chwilę przyjścia, jak `Start`. `pozostało = stoppingTimeout − min(2 s, stoppingTimeout / 2) − czas od przyjścia`. Limit etapu to `pełny × min(1, pozostało / budżet)`, nie mniej niż 0, gdzie budżet to suma etapów od tej chwili:

| Kiedy host liczy | Budżet | Limity |
| --- | --- | --- |
| Przed `quit` | 40 s | `quit` 30 s, cisza po zniknięciu okna 3 s |
| Przed `WM_CLOSE` | 10 s | `WM_CLOSE` 5 s, czekanie po zabiciu 5 s |
| Zabicie po zniknięciu okna | 5 s | czekanie po zabiciu 5 s |

Przykłady: 45 daje pełne limity, 10 daje `quit` 6 s. Host liczy limity na nowo przed każdym etapem, więc spóźniony etap skraca następny. `moonlightQuitTimedOut` i `processKillTimedOut` podają użyty limit w `timeoutSeconds`. Obejmuje to też `native` i tryb aplikacji (budżet 10 s), bo `CloseAndKillAsync` jest w bazie. `RegisterForStartAsync` zamyka poprzednią sesję w czasie, który zostaje z limitu okna, bo ten stop należy do terminu `Starting`.

**Etap (DW-389).** Martwy korzeń daje `{graceful: true, stage: "none"}`: nikt go nie zabił i nikt nie wysłał `quit`. `StopOutcome` zna już `none`; popraw jego opis. Zmiana jest tylko w ścieżce strumienia.

**Zwalnianie (DW-391).** `quit` host zwalnia w `finally`, po `ReportQuitFailure` i `KillQuit`. Kandydata zwalnia w `OpenCandidate`, gdy proces już się skończył albo odczyt rzucił, i w `TryAdopt`, gdy aplikacja ma już sesję.

**Testy z kroku 2:**

| Test | Plik | Czerwony na kodzie z kroku 1 |
| --- | --- | --- |
| `A_slow_client_log_does_not_hide_the_cause_of_a_failed_start` (1, 2, 10) | `MoonlightFailedStartLoopTests` | tak: przyczyna `TimerElapsed` |
| `The_start_failure_entry_says_how_long_the_diagnostics_took` | `MoonlightHostTests` | tak: brak pola |
| `A_start_failure_without_diagnostics_reports_zero` (4 powody) | `MoonlightHostTests` | tak: brak pola |
| `A_client_log_that_throws_after_the_failure_posts_no_second_failure` | `MoonlightHostTests` | nie, straż |
| `A_stop_between_the_window_and_its_report_leaves_no_window_fact` (szew `ReadElevated`) | `NativeAppHostTests` | tak |
| `A_stop_during_a_probe_leaves_no_window_fact_after_the_exit` (oba hosty) | `HostSessionRaceTests` | tak |
| `An_exit_during_a_probe_leaves_no_window_fact_after_the_exit` (oba hosty) | `HostSessionRaceTests` | tak |
| `An_exit_during_a_start_that_adopts_starts_a_new_process` (oba hosty) | `HostSessionRaceTests` | tak |
| `A_short_stopping_timeout_ends_the_stop_with_the_exit_before_the_deadline` (1, 5, 10, 40) | `MoonlightQuitLoopTests` | tak |
| To samo dla `native` (1, 5) i trybu aplikacji (5) | `NativeAppLoopTests`, `MoonlightHostTests` | tak |
| `A_root_that_survives_the_kill_still_ends_a_short_stop_in_time` | `MoonlightHostTests` | tak |
| Tabela funkcji budżetu: 1, 2, 10, 40, 42, 45, 600 i pozostały czas poniżej 0 | nowe testy obok `MoonlightCliTests` | nowa funkcja, bez czerwonego biegu |
| `A_kill_that_throws_still_ends_the_stop_with_the_exit` (oba hosty) | `HostSessionRaceTests` | tak: `CommandFailed` |
| `A_tree_kill_that_throws_still_waits_for_the_root` | `ProcessTreeStopTests` | tak |
| `The_quit_process_is_released_when_the_stop_ends` (także `QuitIgnoresKill`) | `MoonlightHostTests` | tak: `DisposeCalls` 0 |
| `A_rejected_adoption_candidate_is_released` (sesja już jest; kandydat skończony) | `MoonlightHostTests` | tak: `DisposeCalls` 0 |
| `A_released_process_keeps_running_and_its_wrapper_does_not_throw` (prawdziwy `cmd.exe`, wzór `A_process_opened_by_its_pid_gives_its_exit_code`) | `NativeAppHostTests` | nie, straż |

Prawdziwego `AggregateException` z Windows test nie wywoła bez procesu z wyższymi prawami. Wydziel w `SystemHostProcess` wspólną osłonę dla `CloseMainWindow` i `KillTree` i sprawdź ją operacją, która rzuca.

**Dotychczasowe testy, które się zmieniają:**
- `A_root_that_already_exited_at_stop_…_at_the_quit_stage` (:1341): oczekuje `none`; zmień nazwę na `…_and_the_stop_has_no_stage`.
- `The_window_timeout_ends_before_the_starting_deadline_…` (`MoonlightCliTests.cs:478`): dla 1 oczekuje 0,5 s; dodaj wiersz 2 → 1 s.
- Testy, które po `CommandFailed` czytają `moonlightStartFailed` (`MoonlightHostTests`, `MoonlightFailedStartLoopTests`): najpierw czekają na ten wpis, bo teraz przychodzi po fakcie. `Settled` nie jest barierą.
- `CompositionRootStartupOrderTests`: wymagaj `TimeSpan.FromSeconds(config.Settings.StoppingTimeout)` w obu hostach; stałe `:142` i `:144` zostają.
- `ConfigValidationTests`: dodaj wiersz `stoppingTimeout` 1 obok istniejących 10 i 600.

**Ryzyka, które zostają:** praca Windows bez limitu (lista procesów z WMI, start procesu, zabicie drzewa) musi zmieścić się w zapasie. Przy terminie 1 s zapas to 0,5 s. Ryzyko wskazówek z logu nowego klienta usunął niezależny przegląd (`## Independent review`).

## Verification

Maszyna planu: ALDER (`$env:COMPUTERNAME` = ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`). Dev zapisuje maszynę jeszcze raz. Etap planu nie uruchomił builda ani testów.

**Commands:**
- `dotnet test tests/MediaStation.Core.Tests --filter "(FullyQualifiedName~MoonlightHostTests|FullyQualifiedName~MoonlightFailedStartLoopTests|FullyQualifiedName~MoonlightQuitLoopTests|FullyQualifiedName~NativeAppHostTests|FullyQualifiedName~NativeAppLoopTests|FullyQualifiedName~HostSessionRaceTests|FullyQualifiedName~ProcessTreeStopTests)&Category!=Desktop"` na kodzie z kroku 1 -- expected: padają asercją testy z „tak” w tabeli; zapisz nazwy i komunikaty.
- To samo polecenie po kroku 3 -- expected: 0 błędów.
- `dotnet build MediaStation.slnx` -- expected: kod 0, bez nowych ostrzeżeń w zmienionych plikach.
- `dotnet test --filter "Category!=Desktop"` -- expected: 0 błędów; całe wyjście w `%TEMP%\mediastation-briefs\3.5-dev-test-<k>.log`.
- `git diff --stat 5dafeba86acd77acb67f160f6fe3d1cc958dffe8 -- src/MediaStation.App/Hosts/Browser src/MediaStation.Core web` -- expected: puste wyjście.
- `git diff 5dafeba86acd77acb67f160f6fe3d1cc958dffe8 -- src/MediaStation.App/CompositionRoot.cs` -- expected: tylko dwa nowe argumenty.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.5`, w tle, z limitem co najmniej 60 min -- expected: ostatnia linia `GATE PASS`.

**Live (not-applicable: live checks off):**
- `not-applicable`, `live checks off`: `tools/check-moonlight-host.ps1`, kroki M1–M5 i M10; uruchamia go tylko żywy bieg.
- `not-applicable`, `live checks off`: ustaw `startingTimeout` 10 i uruchom kafelek hosta, który nie istnieje. Kafelek przechodzi w `Failed` przed 10 s, `commandFailed` ma `windowNotFound`, a `moonlightStartFailed` ma `diagnosticsMs`.
- `not-applicable`, `live checks off`: ustaw `stoppingTimeout` 10 i zamknij działający strumień. Kafelek wraca do `NotRunning` przed 10 s, nie do `Failed`.
- `not-applicable`, `live checks off`: przy domyślnych czasach zamknij działający strumień. `appStopped` ma `stage: quit`.

Te punkty są best-effort w akceptacji epiki na UM760.

**Zapis biegów (ALDER, kod jak w commicie `c56852f5`; biegi poszły na `8e74251d` z niezatwierdzonymi zmianami, przed commitem):**

| Polecenie | Kod wyjścia | Wynik | Całe wyjście w `%TEMP%\mediastation-briefs\` |
| --- | --- | --- | --- |
| Filtr z pierwszego polecenia plus `MoonlightCliTests`, pierwszy bieg po kroku 3 | 1 | błąd kompilacji testu (`Win32Exception`), żaden test nie biegł | `3.5-dev-test-2.log` |
| To samo po poprawce `using` | 1 | błędy kompilacji (`System.Action`, `HostStopBudget`), żaden test nie biegł | `3.5-dev-test-3.log` |
| To samo po poprawkach | 0 | 412 testów, 0 czerwonych | `3.5-dev-test-4.log` |
| `dotnet build MediaStation.slnx` | 0 | 0 błędów, 11 ostrzeżeń, żadne w zmienionych plikach | `3.5-dev-build-1.log` |
| `dotnet test --filter "Category!=Desktop"` | 0 | 7547 testów, 0 czerwonych | `3.5-dev-test-5.log` |
| `git diff --stat 5dafeba8… -- src/MediaStation.App/Hosts/Browser src/MediaStation.Core web` | 0 | puste wyjście | — |
| `git diff 5dafeba8… -- src/MediaStation.App/CompositionRoot.cs` | 0 | tylko dwa argumenty `stoppingTimeout` | — |

**Biegi po poprawkach z przeglądu (ALDER).** Między biegiem czerwonym a poprawkami maszyna zrestartowała się (13:48); żaden bieg nie był wtedy w trakcie.

| Polecenie | Commit | Kod wyjścia | Wynik | Całe wyjście w `%TEMP%\mediastation-briefs\` |
| --- | --- | --- | --- | --- |
| Testy z przeglądu przed poprawkami kodu | `36caf952` z niezatwierdzonymi testami | 2 | 8 testów, 3 czerwone | `3.5-dev-test-6.log` |
| Filtr z pierwszego polecenia plus `MoonlightCliTests` i `TestWaitTests` | `ebc69edd` | 0 | 432 testy, 0 czerwonych | `3.5-dev-test-7.log` |
| `dotnet build MediaStation.slnx` | `ebc69edd` | 0 | 0 błędów, 11 ostrzeżeń, żadne w zmienionych plikach | `3.5-dev-build-2.log` |
| `dotnet test --filter "Category!=Desktop"` | `ebc69edd` | 0 | 7555 testów, 0 czerwonych | `3.5-dev-test-8.log` |
| `git diff --stat 5dafeba8… -- src/MediaStation.App/Hosts/Browser src/MediaStation.Core web` | `ebc69edd` | 0 | puste wyjście | — |
| `git diff 5dafeba8… -- src/MediaStation.App/CompositionRoot.cs` | `ebc69edd` | 0 | tylko dwa argumenty `stoppingTimeout` | — |

Czerwone przed poprawkami:

| Test | Komunikat asercji |
| --- | --- |
| `HostSessionRaceTests.A_stop_during_a_start_that_adopts_fails_the_start_and_starts_nothing` (`moonlight`) | `Assert.Equal()`: ostatni fakt to `CommandFailed { CmdId = 3, WindowNotFound }` (start uruchomił nowego klienta), nie `Unexpected` |
| Ten sam test (`native`) | `Assert.Equal()`: po Stop przyszły `AppWindowAttached { RootPid = 500 }` i `CommandCompleted { CmdId = 3 }` |
| `MoonlightHostTests.App_mode_stop_of_a_root_that_already_exited_has_no_stage` | `Assert.Empty() Failure: Collection was not empty` (`WM_CLOSE` do martwego procesu) |

**Audyt macierzy I/O:** każdy wiersz ma test, który biegł i przeszedł. Domyślny termin (zabicie po 35 s) sprawdzają dotychczasowe testy w `MoonlightHostTests` i `MoonlightQuitLoopTests`. Wiersz „Stop po znalezieniu okna” ma bezpośredni test dla obu hostów.

**Czerwony bieg (kod z kroku 1 i testy z kroku 2):** ALDER, commit `8e74251d` z niezatwierdzonymi zmianami, filtr z pierwszego polecenia plus `MoonlightCliTests`. Kod wyjścia 2: 401 testów, 33 czerwone, 368 zielonych. Całe wyjście: `%TEMP%\mediastation-briefs\3.5-dev-test-1.log`. Testy są w `MediaStation.Core.Tests`.

| Test (wiersze) | Komunikat asercji |
| --- | --- |
| `ProcessTreeStopTests.A_tree_kill_that_throws_still_waits_for_the_root` (3 typy) | `the tree kill threw out of the wait: <typ>` |
| `MoonlightCliTests.The_window_timeout_ends_before_the_starting_deadline_and_within_twenty_seconds` (1, 0.5) | `Expected: 00:00:00.5000000`, `Actual: 00:00:01` |
| `MoonlightHostTests.A_root_that_already_exited_at_stop_gets_no_quit_and_the_stop_has_no_stage` | `Expected: none`, `Actual: quit` |
| `HostSessionRaceTests.A_kill_that_throws_still_ends_the_stop_with_the_exit` (`native`, `moonlight`) | `Assert.DoesNotContain()`: jest `CommandFailed { CmdId = 2, Unexpected }` |
| `HostSessionRaceTests.An_exit_during_a_probe_leaves_no_window_fact_after_the_exit` (oba) | `Expected: 3`, `Actual: 4` |
| `HostSessionRaceTests.A_stop_during_a_probe_leaves_no_window_fact_after_the_exit` (oba) | `Assert.Equal()`: kolekcje różne, dodatkowy `AppWindowAttached` po `ProcessExited` |
| `HostSessionRaceTests.An_exit_during_a_start_that_adopts_starts_a_new_process` (oba) | `Assert.Equal()`: kolekcje różne, jest `AppWindowAttached` z `RootPid = 700`, `Adopted = True` |
| `NativeAppHostTests.A_stop_between_the_window_and_its_report_leaves_no_window_fact` | `Assert.DoesNotContain()`: jest `AppWindowAttached` po `ProcessExited` |
| `MoonlightFailedStartLoopTests.A_slow_client_log_does_not_hide_the_cause_of_a_failed_start` (1, 2, 10) | `Expected: CommandFailed`, `Actual: TimerElapsed` |
| `NativeAppLoopTests.A_short_stopping_timeout_ends_the_stop_with_the_exit_before_the_deadline` (1, 5) | `Expected: NotRunning`, `Actual: Failed` |
| `MoonlightQuitLoopTests.A_short_stopping_timeout_ends_the_stop_with_the_exit_before_the_deadline` (1, 5, 10) | `Expected: NotRunning`, `Actual: Failed` |
| `MoonlightHostTests.A_root_that_survives_the_kill_still_ends_a_short_stop_in_time` | `The condition did not hold by the deadline; log: appLaunch, appWindowAttached, moonlightQuit.` |
| `MoonlightHostTests.A_rejected_adoption_candidate_is_released` (2) | `The rejected candidate was not released.` |
| `MoonlightHostTests.The_quit_process_is_released_when_the_stop_ends` (2) | `Expected: 1`, `Actual: 0` |
| `MoonlightHostTests.The_start_failure_entry_says_how_long_the_diagnostics_took` | `Assert.Contains()`: brak `diagnosticsMs` |
| `MoonlightHostTests.A_start_failure_without_diagnostics_reports_zero` (4) | `Assert.Contains()`: brak `diagnosticsMs` |
| `MoonlightHostTests.App_mode_stop_with_a_short_stopping_timeout_reports_the_exit_before_the_deadline` | `ProcessExited came 00:00:00 after the deadline` |

Zielone już na kodzie z kroku 1, zgodnie z planem (straże): `A_client_log_that_throws_after_the_failure_posts_no_second_failure`, `A_released_process_keeps_running_and_its_wrapper_does_not_throw`. Poza planem zielony był też `stoppingTimeout` 40 (patrz Implementation Notes). Testy nowych funkcji (`HostStopBudget`, osłona procesu) powstały w kroku 3 i nie mają czerwonego biegu.

**Bramka (ALDER, commit `58a9a40b`):** `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.5`, kod wyjścia 0, ostatnia linia `GATE PASS`. `DOTNET passed=7555 failed=0 skipped=0`, `CHECKS runs=14 failed=0`, `MAP covered=33 live-only=263 gap=0`. Logi kroków: `%TEMP%\mediastation-briefs\3.5-gate\`; wyjście bramki: `%TEMP%\mediastation-briefs\3.5-dev-gate-1.log`. Żaden krok nie był czerwony. Czas kroków: 2299 s.

### Merge of master 2026-12-26

ALDER (płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`), etap dev #2. Commit scalający: `4b81cb99` (rodzice `207ab02f` i `master` `40fff832`).

**Pliki z konfliktem** (`%TEMP%\mediastation-briefs\3.5-dev-2-conflicts.txt`):
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`, dwa miejsca:
  - DW-607: zostało zamknięcie z gałęzi (`status: done 2026-12-26` z `resolution`). Zmiana z `master` (`owner: ticket 3.5`) jest w tym wpisie.
  - Koniec pliku: najpierw DW-610 i DW-611 z `master` bez zmian (DW-611, `owner: epic-instalator`), potem `DW-NEW-3.5-1` do `DW-NEW-3.5-3` z gałęzi.
  - Kontrola po scaleniu: żaden wpis nie zginął. DW-304, 305, 320, 385, 387, 389, 391 i 607 mają dalej `status: done 2026-12-26`.

`build-metrics.jsonl` scalił się bez konfliktu i ma wiersze obu stron (po jednym). Przed commitem `git diff --name-only --diff-filter=U`, `git diff --check` i `git grep` znaczników konfliktu nie dały wyniku.

**Przegląd scalenia: nie biegł.** Jedyny plik z konfliktem jest w `_bmad-output/`. Poza `_bmad-output/` scalenie wnosi tylko pięć plików w `tests/MediaStation.App.Tests/`, których ten ticket nie zmienił.

**Biegi** (commit `4b81cb99`, całe wyjście w `%TEMP%\mediastation-briefs\`; scalenie nie zmieniło lockfile w `web/`, więc `npm ci` nie biegł):

| Polecenie | Commit | Kod wyjścia | Wynik | Wyjście |
| --- | --- | --- | --- | --- |
| `dotnet test tests/MediaStation.Core.Tests` z filtrem: klasy testów biletu, `MoonlightCliTests`, `TestWaitTests`, `CompositionRootStartupOrderTests`, `Category!=Desktop` | `4b81cb99` | 0 | 466 testów, 0 czerwonych | `3.5-dev-2-test-1.log` |
| `dotnet build MediaStation.slnx` | `4b81cb99` | 0 | 0 błędów, 11 ostrzeżeń, żadne w zmienionych plikach | `3.5-dev-2-build-1.log` |
| `dotnet test --filter "Category!=Desktop"` | `4b81cb99` | 0 | 7588 testów, 0 czerwonych, 0 pominiętych | `3.5-dev-2-test-2.log` |

Pełna bramka nie biegła w tym etapie (brief).

**Drugie scalenie.** W czasie biegów `master` doszedł do `50e4a748` (dwa commity). Commit scalający `a12184bb` przeszedł bez konfliktu. Zmienia tylko pliki w `_bmad-output/` i jeden w `.agents/skills/fp-ticket-lead/`; nic w `src/`, `tests/`, `tools/` ani `web/`. Przegląd i testy nie biegły drugi raz: wyniki z tabeli są z `4b81cb99`.

### Merge of master 2026-12-26 (3)

ALDER (płyta `B760 Pro RS/D4`), etap dev #3. Dwa commity scalające:
- `23dead08` (rodzice `ab5b0a8b` i `master` `c2ea5ab3`),
- `96241247` (rodzice `23dead08` i `master` `acdff6fc`). `master` doszedł do `acdff6fc` po pierwszym scaleniu.

**Konflikt** (`%TEMP%\mediastation-briefs\3.5-dev-3-conflicts.txt`) był tylko w `23dead08`, w jednym miejscu: koniec pliku `_bmad-output/initiative-mediastation-mvp/deferred-work.md`. Rozwiązanie: najpierw DW-612 z `master` bez zmian, potem `DW-NEW-3.5-1` do `DW-NEW-3.5-3` z gałęzi. Zamknięcie DW-595 z `master` i osiem zamknięć DW z gałęzi zostały. `96241247` przeszedł bez konfliktu.

**Kontrole** (ALDER):

| Polecenie | Kod wyjścia | Wynik |
| --- | --- | --- |
| `git merge-base --is-ancestor 5dafeba8 HEAD` przed scaleniem | 0 | gałąź na bazie |
| `git merge --no-edit master` (do `c2ea5ab3`) | 1 | jeden plik z konfliktem |
| `git diff --name-only --diff-filter=U` po rozwiązaniu | 0 | brak wyniku |
| `git diff --cached --check` przed commitem | 0 | brak wyniku |
| `git grep` znaczników konfliktu w `deferred-work.md` | 1 | brak trafień |
| `git merge --no-edit master` (do `acdff6fc`) | 0 | bez konfliktu |
| `git diff --name-only ab5b0a8b..HEAD -- src tests` | 0 | brak wyniku |

**Przegląd scalenia i testy: nie biegły.** Jedyny plik z konfliktem jest w `_bmad-output/`. Scalenia nie wnoszą zmian w `src/` ani w `tests/`. Poza `_bmad-output/` wnoszą tylko cztery pliki w `tools/` (kontrole), dwa w `.agents/skills/fp-lead-core/references/` i `_bmad/custom/bmad-build-auto.toml`. Pełna bramka nie biegła w tym etapie (brief). Epic Lead uruchamia ją na scalonym drzewie.

## Auto Run Result

Status: built

**Zmiana (ALDER).** Host Moonlight wysyła przyczynę nieudanego startu przed czytaniem logu klienta, a `moonlightStartFailed` ma `diagnosticsMs`. Fakt okna wychodzi w jednej sekcji pod `_gate`. Limity stopu kurczą się przy krótkim `stoppingTimeout`. Stop kończy się także po wyjątku z zabicia drzewa. Martwy proces daje etap `none`. Host zwalnia proces `quit` i odrzuconego kandydata. Stop w czasie zgłaszania przejętej sesji nie uruchamia już nowego klienta.

**Commity:** `c56852f5` (zmiana), `ebc69edd` (poprawki z przeglądu) i commity `docs(3.5)`.

**Pliki:**
- `Hosts/ProcessAppHost.cs` -- jedna sekcja faktu okna, budżet stopu, zwalnianie kandydata, koniec startu po Stop.
- `Hosts/Moonlight/MoonlightHost.cs` -- kolejność nieudanego startu, `diagnosticsMs`, limity `quit`, etap `none`, zwolnienie `quit`.
- `Hosts/Native/NativeAppHost.cs` -- ten sam kontrakt startu i stopu.
- `Hosts/HostTimes.cs`, `Moonlight/MoonlightCli.cs` -- czekanie na okno dla 1–2 s i `HostStopBudget`.
- `Hosts/ProcessTreeStop.cs`, `SystemHostProcess.cs`, `HostProcess.cs`, `HostSession.cs` -- wyjątek zabicia drzewa, `Dispose`, opisy.
- `CompositionRoot.cs` -- tylko dwa argumenty `stoppingTimeout` (ticket 3.2 zmienia ten plik równolegle).
- `tests/MediaStation.Core.Tests/` -- testy i nowy zegar `SteppedTime.cs`; `tests/MediaStation.App.Tests/NativeAdoptionProcessTests.cs` -- jeden argument.
- `deferred-work.md` -- DW-304, 305, 320, 385, 387, 389, 391 i DW-607 mają `status: done 2026-12-26`.

**Przegląd (thorough, cztery soczewki):** 33 znaleziska; 16 wierszy `patch`, 2 `defer`, 15 `reject`. Poprawione wpisy: 1 `medium`, 6 `low`.
- Poprawki: start po Stop przy przejętej sesji (`medium`); etap `none` w trybie aplikacji; opis klasy `ProcessAppHost`; testy restartu, `StepUntil`, DW-320 dla Moonlighta i ścieżki „okno znikło”.
- Odłożone (`low`, jeden wpis w `deferred`): tekst AD-10 o nowych limitach.
- Odrzucone `low`:
  - zabicie bez czekania przy zużytym terminie (dwa razy): plan mówi „nie mniej niż 0”;
  - uparta poprzednia sesja zużywa limit okna: start kończy się przyczyną przed terminem;
  - odmowa zabicia bez śladu w logu: plan nie chce nowego wpisu, DW-608 i DW-609;
  - reszty DW-304 i DW-305 bez wpisu: brief każe zapisać je w `resolution`;
  - log nowszego klienta we wpisie (dwa razy): ryzyko z Design Notes, poprawka dodaje złożoność;
  - odczyty i `KillTree` przed `CommandFailed`: decyzja planu;
  - DW-387 sprawdzony częściami i zmiana w `BrowserHost`: prawdziwy wyjątek wymaga wyższych praw;
  - tryb aplikacji i „proces przeżywa zabicie” tylko na poziomie hosta: live checki są wyłączone.
- Odrzucone `false`:
  - zwolniony wrapper mówi, że proces się skończył: nikt nie czyta zwolnionego wrappera;
  - niepełny zapis weryfikacji: uwaga o planie, bez wady kodu;
  - punkty żywe niesprawdzone: intencja oznacza je `not-applicable`;
  - brak czerwonego biegu dla budżetu i osłony: to nowy kod;
  - sekcja faktu okna nie czyta `HasExited`: `ExitReported` i `ProcessExited` powstają w jednej sekcji.

**Niezależny przegląd: wykonany 2026-12-26** (`## Independent review`); etap dev go zalecił. Same liczby poprawek go nie wymagają. Powodem są dwa zachowania z ryzyk planu, których żaden test nie uruchamia:
- praca Windows bez limitu (lista procesów z WMI, start procesu, zabicie drzewa) przy krótkim terminie; testy mają tylko sztuczny czas;
- szybkie ponowne uruchomienie w czasie wolnego czytania logu; wpis może wtedy wziąć wskazówki z logu nowego klienta.

**Weryfikacja:** pełny zapis w `## Verification`. Build bez błędów, 7555 testów .NET bez `Desktop` bez czerwonego, `GATE PASS`. Punkty żywe: `not-applicable`, `live checks off`.

**Ryzyka i sprawy otwarte:**
- AD-10 dalej podaje stały limit 30 s dla `quit` i stare czasy. Ticket prosi też o `[zbudowane, ...]` w AD. Brief zostawia architekturę warstwie nad biletem, więc ten build jej nie zmienił.
- Wariant żywy M2 i `-MinSeconds` w `tools/check-moonlight-host.ps1` nie są objęte (DW-304).
- `bmad-build-auto` jest wycofywany na rzecz `bmad-agent-dev` (Amelia) w trybie auto.

## Independent review

2026-12-26, ALDER (płyta `B760 Pro RS/D4`), skill `bmad-review`, diff `5dafeba8...82ea8cd8`. Soczewki: `adversarial` (15), `edge-case-hunter` (13), `verification-gap` (6). Razem 34 znaleziska: 16 `patch`, 8 `defer`, 10 `reject`. Poprawki są w commicie `fa27da0f`. Każda decyzja jest `(auto)`.

**Poprawione (`patch`):**

| Znalezisko | Waga | Soczewki | Poprawka | Test |
| --- | --- | --- | --- | --- |
| Poprawka `medium` z przeglądu dev była niepełna: Stop między dwoma odczytami sesji w `TryReportExisting` dawał `null`, a start uruchamiał nowego klienta | medium | A1, E1, E12, V3 | Jeden odczyt sesji; `ReportAdoptedSession` dostaje ten sam obiekt i widzi `StopRequested` | bez testu: między odczytami nie było szwu, a po poprawce nie ma drugiego odczytu |
| Odczyt okien rzuca, gdy Stop zabrał sesję: start uruchamiał nowego klienta | medium | A2, E3 | Wyjątek jest łapany w `ReportAdoptedSession`, przed sprawdzeniem `StopRequested` | `A_stop_during_a_start_that_adopts_starts_nothing_when_the_window_read_fails` (oba hosty) |
| Czas zabicia drzewa nie skracał czekania po zabiciu | low | A4, E5, V5 | `KillTreeAndWaitAsync` czyta limit po powrocie z `KillTree`, także po zniknięciu okna strumienia | `A_slow_tree_kill_shortens_the_wait_after_it` |
| Limit `quit` był sprawdzany na zegarze sprzed czytania logu | low | A11, E10, V4 | Zegar jest czytany jeszcze raz przy limicie. Samo czytanie dalej nie ma limitu (`DW-NEW-3.5-2`) | `A_slow_quit_log_does_not_carry_a_short_stop_past_its_deadline` |
| Szybki restart: wpis nieudanego startu brał wskazówki z logu nowego klienta | low | A8, E4, V1 | Host bierze tylko log utworzony do chwili tuż przed `CommandFailed`. `CompositionRoot` bez zmian | `The_log_of_a_client_started_after_the_failure_does_not_count_for_the_failure_entry`, `ReadClientLogLines_reads_the_newest_log_created_up_to_the_failure` |
| Żaden test nie pilnował, że okna są czytane przed zabiciem drzewa | low | V2 | Zabicie usuwa teraz okno w dwóch testach | `No_stream_window_in_20_seconds_…`, `A_stream_window_that_cannot_be_picked_…` |

**Odłożone (`defer`):**
- `DW-NEW-3.5-1` (medium; A3, E2): Stop w czasie szukania procesu albo tuż przed rejestracją nie przerywa startu. Zachowanie jest starsze niż 3.5, a naprawa zmienia kontrakt startu obu hostów.
- `DW-NEW-3.5-2` (low; A10, E8, E9, E13, V6): praca Windows bez limitu przy krótkim terminie. Wymaga pomiaru w żywym biegu.
- `DW-NEW-3.5-3` (low; A15): reszta DW-304 w `tools/check-moonlight-host.ps1`.

**Odrzucone (`reject`):**
- A5, E6: limit 0 po zabiciu może dać fałszywy `processKillTimedOut`. Zdarza się to tylko wtedy, gdy wcześniejsze etapy zużyły cały termin; plan mówi „nie mniej niż 0”, a `ProcessExited` w terminie jest ważniejszy.
- A6, E7: uparta poprzednia sesja zużywa limit okna przy restarcie. Start kończy się przyczyną przed terminem; przed 3.5 kończył się `TimerElapsed`.
- A7: wolne WMI skraca łagodne zamknięcie poprzedniej sesji. Gdy sesja istnieje, `TryReportExisting` nie szuka przez WMI, więc ten czas nie ubywa.
- A9: `diagnosticsMs` nie obejmuje zabicia drzewa. Bilet chce czasu diagnostyki, a zabicie nią nie jest.
- A12: Stop między znalezieniem okna a zgłoszeniem nie wysyła `quit`. Stop startu bez zgłoszonego okna zawsze pomijał `quit` (AD-10), a to okno czasu to jeden odczyt.
- A13: częściowa odmowa zabicia nie ma wpisu w logu. Bilet zostawia to DW-608 i DW-609.
- A14, E11: proces nieudanego startu nie jest zwalniany od razu. DW-391 i bilet obejmują tylko `quit` i kandydata; uchwyt zwalnia finalizator.

**Dwa zachowania z briefu:** szybki restart w czasie czytania logu jest naprawiony i ma testy. Praca Windows bez limitu jest naprawiona częściowo (czas zabicia i logu wchodzi do budżetu); reszta to `DW-NEW-3.5-2`.

**Czerwony bieg** (kod `82ea8cd8` z nowymi testami; `%TEMP%\mediastation-briefs\3.5-review-test-1.log`): 8 testów, 4 czerwone.

| Test | Komunikat |
| --- | --- |
| `ProcessTreeStopTests.A_slow_tree_kill_shortens_the_wait_after_it` | `Expected: 4`, `Actual: 7` |
| `MoonlightQuitLoopTests.A_slow_quit_log_does_not_carry_a_short_stop_past_its_deadline` | `the stop ended at … 12:00:06 …, the deadline is … 12:00:05 …` |
| `HostSessionRaceTests.A_stop_during_a_start_that_adopts_starts_nothing_when_the_window_read_fails` (`moonlight`) | `CommandFailed` z `WindowNotFound` zamiast `Unexpected` (start uruchomił klienta) |
| Ten sam test (`native`) | po Stop przyszły `AppWindowAttached { RootPid = 500 }` i `CommandCompleted { CmdId = 3 }` |

Testy czytania logu klienta używają nowej sygnatury, więc nie mają czerwonego biegu. Dwa testy z V2 to straż i były zielone.

**Weryfikacja (ALDER; kod z commitu `fa27da0f`, całe wyjście w `%TEMP%\mediastation-briefs\`):**

| Polecenie | Kod wyjścia | Wynik | Wyjście |
| --- | --- | --- | --- |
| Klasy testów biletu, `MoonlightCliTests`, `TestWaitTests`, `CompositionRootStartupOrderTests` (przed commitem, ten sam kod) | 0 | 466 testów, 0 czerwonych | `3.5-review-test-2.log` |
| `dotnet test --filter "Category!=Desktop"` (`4d2c8174`) | 0 | 7561 testów, 0 czerwonych, 0 pominiętych | `3.5-review-test-3.log` |
| `run-gates.ps1 -SelfTest`, Windows PowerShell 5.1 | 0 | `SELFTEST PASS (55 cases)` | `3.5-review-selftest-5.log` |
| `run-gates.ps1 -SelfTest`, pwsh 7 | 0 | `SELFTEST PASS (55 cases)` | `3.5-review-selftest-7.log` |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.5` (`4d2c8174`) | 0 | `GATE PASS`; `DOTNET passed=7561 failed=0 skipped=0`, `CHECKS runs=14 failed=0`, `MAP covered=33 live-only=263 gap=0` | `3.5-review-gate-1.log`, kroki w `3.5-gate\`; czas kroków 2245 s |

Pierwsza próba pełnego biegu nie ruszyła: bramka innego ticketu trzymała mutex przez 60 minut. Żaden test wtedy nie biegł. Zakres: `Hosts/Browser`, `MediaStation.Core` i `web` bez zmian od bazy; przegląd nie zmienił `CompositionRoot.cs`. Punkty żywe: `not-applicable`, powód `live checks off`.
