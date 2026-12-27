---
title: 'Kafelek zostaje, gdy programu nie da się zamknąć'
type: bugfix
ticket: '12'
created: '2026-12-27'
status: ready-for-dev
baseline_revision: ''
route: full
route_source: pinned
risk: high
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-mediastation-mvp/deferred-work.md
  - src/MediaStation.App/Hosts/ProcessAppHost.cs
  - src/MediaStation.App/Hosts/ProcessTreeStop.cs
  - src/MediaStation.App/Hosts/SystemHostProcess.cs
  - src/MediaStation.App/Hosts/Native/NativeAppHost.cs
  - src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs
  - src/MediaStation.Core/Orchestrator/Orchestrator.Settings.cs
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Traces:** E02-REQ-13, INV-5, INV-8

**Problem:** Host aplikacji zgłasza koniec programu po każdym stopie, także wtedy, gdy Windows odmówił zakończenia albo czekanie przekroczyło limit. Usunięcie i ukrycie kafelka udają się więc na ekranie, a program dalej działa (DW-608).

**Approach:** Host zgłasza koniec tylko wtedy, gdy wie, że proces programu się skończył. W innym przypadku stop kończy się błędem, a host pamięta proces: ponowny stop próbuje go zakończyć, start nie uruchamia drugiej kopii, a późniejszy koniec procesu wraca do Orchestratora.

## Boundaries & Constraints

**Always:**
- INV-5, INV-8. Reguły AD-4, AD-10 i AD-25 z `master` obowiązują.
- Program kafelka to proces korzenia sesji (`HostSession.Process`): proces z `exe`, a dla programu ze Sklepu proces z aktywacji. Właściciel okna (np. `ApplicationFrameHost`) i procesy potomne nie decydują o końcu.
- Wątpliwość rozstrzyga się na stronę „program działa”.
- Po nieudanym `StopApp` aplikacja zostaje w `Stopping` do końca procesu albo do terminu `Stopping`, a dopiero termin daje `Failed` i `appCloseFailed` (AD-10, AD-25).
- `ProcessExited` wychodzi najwyżej raz na proces (DW-58).
- `hitl` zostaje `false`. Testy .NET idą tylko z filtrem `Category!=Desktop`.

**Never:**
- Zmiana limitów czasu stopu, terminu `Stopping` i budżetu zamykania MediaStation.
- Zmiana przejęcia procesu (2.11) i drogi `quit` klienta Moonlight.
- Stop w `Hosts/Browser/` i zachowanie kafelków `web` i `website` (DW-634). DW-609.
- Ticket 2.13 (`E02-REQ-07`, klawiatura w shadow DOM) i jego pliki.
- Nowy `ErrorCode`, nowe pole w kontrakcie Shella, zmiana w `web/`, nowy wpis `warn` w hostach.
- Nieudany start, po którym Windows odmówił zabicia programu: host dalej go nie pamięta (granica, Design Notes).
- Live checki, sondy, start aplikacji, Edge z oknem i konto Netflix.

## I/O & Edge-Case Matrix

Każdy wiersz dotyczy obu hostów, NativeAppHost i MoonlightHost (BUG-08). „Błąd stopu” znaczy: jeden `CommandFailed{ cmdId stopu, Unexpected }`, bez `ProcessExited`, bez `CommandCompleted` i bez wpisu `appStopped`.

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| BUG-01 (E02-REQ-13) | Przekroczony czas | `KillTree` nic nie kończy, czekanie mija | Błąd stopu przed terminem `Stopping` | `warn processKillTimedOut` jak dziś i `info appStopFailed` |
| BUG-01 | Odmowa | `KillTree` rzuca, proces działa dalej | Błąd stopu | jw. |
| BUG-02 | Nieznany stan | Czekanie na koniec rzuca, `HasExited` nie potwierdza końca | Błąd stopu | `info appStopFailed` |
| BUG-02 | Windows odmawia odczytu | Prawdziwy proces bez prawa odczytu | `SystemHostProcess.HasExited` daje `false` | — |
| BUG-03 | Ukrycie i usunięcie | Stop kończy się błędem, mija termin `Stopping` | Kafelek w stanie `Failed`, `appCloseFailed` z nazwą, brak zapisu | Komunikat w ustawieniach |
| BUG-04 | Ponowna próba, program działa | Drugie ukrycie albo usunięcie | Drugi `KillTree` na tym samym procesie, drugi błąd stopu, drugie `appCloseFailed` | jw. |
| BUG-05 | Prawdziwy stan | `Failed` po nieudanym stopie, brak pliku programu w `AvailabilityRead` | Zostaje `Failed` | — |
| BUG-06 | Start przy działającym programie | `StartApp`, a host pamięta proces | Żaden nowy proces. Gdy ponowne zamknięcie się uda, start idzie dalej | `CommandFailed` startu |
| BUG-06 | Poprzednia sesja nie daje się zamknąć | Drugi start przy żywej sesji | Żaden nowy proces, host dalej pamięta poprzedni | `CommandFailed`, powód `previousStillRuns` |
| BUG-07 | Koniec przed terminem | Proces kończy się w `Stopping` po błędzie stopu | Jeden `ProcessExited`, `NotRunning`, czekające ukrycie albo usunięcie się zapisuje | — |
| BUG-07 | Koniec po terminie | Proces kończy się w `Failed` | Jeden `ProcessExited`, `NotRunning`, ponowione usunięcie zapisuje się bez `StopApp` | — |
| BUG-09 | Odmowa części drzewa | `KillTree` rzuca, ale korzeń się kończy | `ProcessExited`, potem `CommandCompleted` | — |
| BUG-09 | Zwykły stop | Proces kończy się sam albo po zabiciu | Bez zmian | — |

</intent-contract>

## Code Map

- `src/MediaStation.App/Hosts/ProcessAppHost.cs` -- wspólna droga obu hostów. `StopCoreAsync` (752) wyjmuje sesję z `_sessions` i zawsze zgłasza koniec: tu jest błąd. `RegisterForStartAsync` (248) zamyka poprzednią sesję i idzie dalej bez sprawdzenia. `WatchExit` (574) milczy, gdy `session.Stopping`. `Unregister` (279), `TryAdopt` (359), `TryReportExisting` (431), `ProbeOwnSession` (691), `ReportAdoptedSession` (719) czytają tę samą mapę.
- `src/MediaStation.App/Hosts/ProcessTreeStop.cs` -- etapy `WM_CLOSE`, zabicie, czekanie. Zostaje bez zmian.
- `src/MediaStation.App/Hosts/SystemHostProcess.cs` -- `HasExited` (43) zamienia `Win32Exception` na `true`, czyli nieznany stan na koniec. `WaitForExitAsync` (73) woła `Process.WaitForExitAsync`. Używa go też BrowserHost, ale tylko dla procesów, które sam uruchomił, więc odmowa go nie dotyczy.
- `src/MediaStation.App/Hosts/HostProcess.cs` -- kontrakt `IHostProcess`. Bez nowych składowych.
- `src/MediaStation.App/Hosts/HostSession.cs` -- flagi sesji. `Stopping` zostaje `true` po nieudanym stopie.
- `src/MediaStation.App/Hosts/Native/NativeAppHost.cs` -- dwa wywołania `RegisterForStartAsync` (244, 326); `FailWith` daje `warn nativeStartFailed`.
- `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs` -- jedno wywołanie `RegisterForStartAsync` (371); skróty `HasExited: true` w stopie (302, 558) są poprawne, gdy `HasExited` mówi prawdę.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Failures.cs` -- `OnCommandFailed` (18) zostawia `Stopping`: nie zmieniaj. `OnProcessExited` w `Failed` (106) tylko zdejmuje regułę audio. Użyj ponownie `EnterNotRunning` (134).
- `src/MediaStation.Core/Orchestrator/Orchestrator.Timers.cs` -- gałąź `_stopTimers` (93): termin `Stopping` daje `Failed`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Availability.cs` -- `OnAvailabilityRead` (109) przenosi `Failed` bez `RootPid` do `Unavailable`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Settings.cs` -- `AfterClose` i `SettleCloses` już działają dobrze. Nie zmieniaj.
- `src/MediaStation.Core/Orchestrator/Orchestrator.cs` -- `AppState.State` (503): setter już kasuje `UnavailableReason`; to wzór dla nowej flagi.
- `src/MediaStation.App/TeardownSequence.cs` -- nie zna hostów i nie czeka na stop. Nie zmieniaj.
- Tekst `settings.closeFailed` w `strings.pl.json` i jego droga w Shellu już są. Nie zmieniaj.
- Testy: `Rig` i `FakeProcess` (`IgnoreKill`, `KillThrows`, `ThrowOnTimedWait`) w `NativeAppHostTests.cs` i `MoonlightHostTests.cs`; `World` dla obu hostów w `HostSessionRaceTests.cs`; pętla z hostem w `NativeAppLoopTests.cs` i `MoonlightQuitLoopTests.cs`; `OrchestratorSettingsTests.cs`, `OrchestratorRemoveTileTests.cs`, `OrchestratorAvailabilityTests.cs`.

## Tasks & Acceptance

**Execution:** (kolejność jest ważna)

Krok 1, testy czerwone na kodzie bez poprawki:
- [ ] `tests/MediaStation.Core.Tests/HostSessionRaceTests.cs` -- dodaj do `RaceProcess` ustawienia `IgnoreKill` i `ThrowOnTimedWait`; dodaj testy hosta z tabeli w Design Notes, każdy dla `native` i `moonlight` -- BUG-08 z jednego kodu testu.
- [ ] `tests/MediaStation.Core.Tests/NativeAppHostTests.cs` -- test `HasExited` na prawdziwym procesie `System` (pid 4) -- BUG-02 na prawdziwym wrapperze.
- [ ] `tests/MediaStation.Core.Tests/NativeAppLoopTests.cs`, `MoonlightQuitLoopTests.cs` -- testy pętli z ukryciem i usunięciem (Design Notes); `Fixture` dostaje opcjonalny `IPreferencesPort`, odbiór `SettingResult` i wpis własny (`own`) -- dowód od żądania użytkownika do odpowiedzi.
- [ ] `tests/MediaStation.Core.Tests/OrchestratorSettingsTests.cs`, `OrchestratorRemoveTileTests.cs`, `OrchestratorAvailabilityTests.cs` -- testy Orchestratora z tabeli -- BUG-05, BUG-07.
- [ ] Ten plan, `## Implementation Notes` -- uruchom nowe testy na bazie; zapisz nazwę i komunikat asercji każdego czerwonego testu -- BUG-10.

Krok 2, poprawka:
- [ ] `src/MediaStation.App/Hosts/SystemHostProcess.cs`, `HostProcess.cs` -- `HasExited`: `Win32Exception` daje `false`, `InvalidOperationException` (zwolniony obiekt) dalej `true`. `WaitForExitAsync`: gdy czekanie .NET rzuci `Win32Exception`, czytaj koniec procesu co 250 ms do końca albo do anulowania; gdy i ten odczyt rzuci, przepuść wyjątek. Pętlę wydziel do metody `internal static` z funkcją czekania i funkcją odczytu. Popraw opisy kontraktu -- koniec programu z wyższymi prawami jest widoczny.
- [ ] `src/MediaStation.App/Hosts/ProcessAppHost.cs` -- (a) `StopCoreAsync`: po `StopSessionAsync`, gdy sesja ma proces, a `HasExited` jest `false`, zapisz `info appStopFailed {appId, cmdId, pid, …pola etapu}`, zachowaj sesję i wyślij `CommandFailed{ Unexpected }`; w gałęzi wyjątku też zachowaj sesję przed `Fail`. (b) Nowa metoda zachowania sesji (Design Notes). (c) `RegisterForStartAsync` zwraca `false`, gdy poprzedni proces dalej działa. (d) `WatchExit`: wydziel czekanie na koniec, z regułą z Design Notes. (e) `Unregister` nie usuwa sesji ze `StopRequested`. Popraw opis klasy -- BUG-01, 02, 04, 06, 07, 09.
- [ ] `src/MediaStation.App/Hosts/Native/NativeAppHost.cs`, `Moonlight/MoonlightHost.cs` -- gdy `RegisterForStartAsync` zwróci `false`, zakończ start przez `FailWith(command, "previousStillRuns")` bez startu procesu i bez aktywacji; popraw opisy klas -- BUG-06.
- [ ] `src/MediaStation.Core/Orchestrator/Orchestrator.cs`, `Orchestrator.Timers.cs`, `Orchestrator.Failures.cs`, `Orchestrator.Availability.cs` -- flaga `AppState.StopFailed`: kasuje ją setter `State`, ustawia ją gałąź `_stopTimers` po `EnterFailed`, tylko dla `Native` i `Moonlight`. `OnProcessExited` w `Failed` z flagą woła `EnterNotRunning(app, wasForeground: false)`. `OnAvailabilityRead` pomija `Failed` z flagą. Popraw opisy -- BUG-05, BUG-07.

Krok 3, testy, które dziś pilnują błędu, i dokumenty:
- [ ] `tests/MediaStation.Core.Tests/NativeAppHostTests.cs`, `MoonlightHostTests.cs`, `MoonlightQuitLoopTests.cs`, `HostSessionRaceTests.cs` -- popraw oczekiwania pięciu testów (Design Notes, „Testy do zmiany”); nie zmieniaj innych asercji.
- [ ] `tests/MediaStation.Core.Tests/NativeAppHostTests.cs` -- testy wydzielonej pętli `WaitForExitAsync`: koniec, anulowanie, odczyt, który rzuca, i brak odczytów, gdy zwykłe czekanie działa.
- [ ] `tests/MediaStation.Core.Tests/NativeAppLoopTests.cs` -- test zamykania MediaStation w czasie nieudanego stopu -- sprawdzenie ponad kryteria, ryzyko high.
- [ ] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` i `.memlog.md` w tym samym folderze -- AD-10: nowy punkt „Program, którego nie da się zamknąć” obok „Martwy korzeń przy Stop”, i wyjątek przy `ProcessExited` w `Failed`; AD-25: jedno zdanie przy „Ukrycie i pokazanie”; oba z `[zbudowane, ticket 2.12, <data> (auto)]`.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-608: `status: done <data>` i `resolution` z nazwami testów. DW-634 i DW-609 bez zmian.

**Acceptance Criteria:**
- BUG-03 (E02-REQ-13): WHEN użytkownik potwierdzi usunięcie albo ukrycie kafelka, a jego program nie daje się zakończyć, MediaStation shall zostawić kafelek i shall wysłać `settingResult{ ok: false, errorCode: appCloseFailed }` z nazwą kafelka.
- BUG-04: WHEN użytkownik ponowi to żądanie, a program dalej działa, MediaStation shall ponownie zabić to samo drzewo procesu i ponownie wysłać `appCloseFailed`.
- BUG-06: WHILE program działa po nieudanym stopie, WHEN użytkownik wybierze „Uruchom ponownie”, MediaStation shall nie uruchomić drugiego procesu.
- BUG-07: WHEN program skończy się po nieudanym stopie, MediaStation shall pokazać kafelek jako `NotRunning`, a ponowione usunięcie shall się zapisać.
- BUG-08: NativeAppHost i MoonlightHost (strumień i tryb aplikacji) shall przejść te same testy hosta.
- BUG-10: WHEN nowe testy biegną na kodzie bez poprawki, testy oznaczone „czerwony” shall padać asercją, a nie błędem kompilacji ani limitem czasu.
- INV-8: WHEN MediaStation się zamyka w czasie nieudanego stopu, zamknięcie shall nie czekać na ten stop.
- INV-8: WHEN stop się nie uda, błąd stopu shall wyjść przed terminem `Stopping`, także przy krótkim `stoppingTimeout`.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

Wszystkie decyzje: 2026-12-27 (auto), Plan 2.12. Maszyna: ALDER (`$env:COMPUTERNAME` = ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`, Windows 11 Home).

**Pomiar (ALDER, .NET 10.0.13, tylko odczyt, bez praw administratora, 347 procesów).** To program jednorazowy poza repo.

| Dostęp Windows | `Process.HasExited` | `Process.WaitForExitAsync` | Przykład |
| --- | --- | --- | --- |
| Pełny | `False` | czeka | 185 zwykłych procesów |
| Tylko ograniczony odczyt i `SYNCHRONIZE` | `False` | od razu `Win32Exception(5)` | `ctfmon`, `uihost` |
| Brak albo za mało | `Win32Exception(5)` | `Win32Exception(5)` | `csrss`, `audiodg` |

Wnioski:
- Sam wyjątek z czekania nie mówi, czy proces działa. Dlatego o wyniku stopu decyduje `HasExited` na końcu, a nie wynik czekania.
- Obserwator końca przejętego programu z drugiego wiersza dziś od razu pada (`nativeWatchFailed`) i nigdy nie zgłasza końca. Bez odpytywania w `WaitForExitAsync` BUG-07 nie działa dla przypadku, od którego zaczął się ten ticket.
- Skutek uboczny: przejęty program z drugiego wiersza dostaje teraz pełne 5 s po `WM_CLOSE`, jak każdy inny. Dziś host zabija go od razu, bo czekanie rzuca. Budżet stopu się nie zmienia.
- Na ALDER nie działał żaden program z podniesionym tokenem tego samego użytkownika. To, że taki program należy do drugiego wiersza, jest wnioskiem z `ctfmon` i `uihost`. Sprawdza to akceptacja na UM760.

**Zachowanie sesji po nieudanym stopie.** Sesja wraca do tej samej mapy `_sessions`, a `Stopping` i `StopRequested` zostają `true`:

```
pod _gate: gdy mapa nie ma wpisu albo ma sesję tego nieudanego startu → _sessions[appId] = sesja
potem: nowe czekanie na koniec procesu (bez OnSessionWatched)
koniec procesu, pod _gate:
  Stopping i sesja nie jest bieżąca w mapie → cisza (zgłasza stop albo start, który ją wziął)
  inaczej → jak dziś: ExitReported, usunięcie z mapy, _exitsReported, ProcessExited
```

Skutki, bez dodatkowego kodu:
- Następny `StopApp` bierze sesję z mapy i zabija ten sam proces (BUG-04).
- `TryPostWindow` odrzuca sesję ze `Stopping`, więc sonda nie zgłosi okna, a adopcja widzi zajęty wpis.
- Start przejętej sesji kończy się przez `FailStoppedStart`, a start własnej sesji idzie przez `RegisterForStartAsync` (BUG-06).
- Dwa obserwatory jednego procesu dają jeden fakt, bo pierwszy usuwa sesję z mapy.

Kolejność jest ważna: najpierw mapa, potem nowe czekanie, na końcu `CommandFailed`. Koniec procesu między odczytem `HasExited` a wpisem do mapy łapie wtedy nowe czekanie. `HasExited` czytaj poza `_gate`.

**Orchestrator zostaje w `Stopping` do terminu.** AD-10 mówi, że nieudany `StopApp` daje `Failed` z limitem `stoppingTimeout`, a AD-25 nazywa nieudanym zamknięciem termin `Stopping`. Pilnuje tego też test `Command_failed_for_stop_keeps_stopping_and_later_process_exit_closes_it`. Zysk: program, który skończy się przed terminem, dalej daje udane usunięcie. Koszt: przy domyślnych 45 s użytkownik widzi komunikat po 45 s, choć host programu wie o błędzie po ok. 10 s. Skrócenie tego czekania to zmiana AD-10, więc nie należy do tego ticketu.

**Flaga `StopFailed` tylko dla `Native` i `Moonlight`.** Test `Stop_result_after_stop_timeout_is_ignored` pilnuje dzisiejszego zachowania kafelka `web`, a ticket wyłącza BrowserHost. Flaga powstaje z terminu, a nie z `CommandFailed`, więc działa też wtedy, gdy host przekroczy krótki termin (DW-614).

**Wpis `appStopFailed` jest `info`.** Pętla pisze już jeden `warn commandFailed` na nieudany stop, a test hostów pilnuje listy wpisów `warn`. Tak samo rozstrzygnięto `moonlightStartFailed` (ticket 10.4).

**Testy, które powstają:**

| Test (nazwa robocza) | Plik | Kryterium | Na bazie |
| --- | --- | --- | --- |
| `A_stop_that_the_process_survives_fails_and_reports_no_exit` (czas, odmowa z wyjątkiem, brak odczytu) | `HostSessionRaceTests` | BUG-01, 02, 08 | czerwony |
| `A_second_stop_kills_the_same_process_again_and_fails_again` | `HostSessionRaceTests` | BUG-04 | czerwony |
| `A_start_after_a_failed_stop_starts_no_second_process` (sesja własna i przejęta) | `HostSessionRaceTests` | BUG-06 | czerwony |
| `A_start_whose_previous_process_survives_the_close_starts_nothing` | `HostSessionRaceTests` | BUG-06 | czerwony |
| `A_process_that_ends_after_a_failed_stop_reports_one_exit` | `HostSessionRaceTests` | BUG-07 | czerwony |
| `A_stop_after_the_late_exit_only_completes` | `HostSessionRaceTests` | BUG-07 | czerwony |
| `A_kill_that_throws_while_the_root_ends_reports_the_exit` | `HostSessionRaceTests` | BUG-09 | zielony |
| `A_process_that_windows_does_not_let_read_is_not_reported_as_ended` (pid 4) | `NativeAppHostTests` | BUG-02 | czerwony bez praw administratora |
| `A_hide_of_a_program_that_cannot_be_closed_keeps_the_tile`, to samo dla usunięcia, z ponowną próbą | `NativeAppLoopTests` | BUG-03, 04 | czerwony |
| `A_hide_of_a_client_that_cannot_be_closed_keeps_the_tile` | `MoonlightQuitLoopTests` | BUG-03, 08 | czerwony |
| `A_program_that_ends_after_a_failed_hide_or_removal_is_not_running_and_the_retry_writes` | `OrchestratorSettingsTests`, `OrchestratorRemoveTileTests` | BUG-07 | czerwony |
| `A_missing_program_file_does_not_hide_a_program_that_survived_its_stop` | `OrchestratorAvailabilityTests` | BUG-05 | czerwony |
| `Closing_MediaStation_does_not_wait_for_a_stop_that_cannot_end` | `NativeAppLoopTests` | INV-8 | zielony |

Każdy czerwony test czeka na `CommandCompleted` albo `CommandFailed` tego `cmdId`, a dopiero potem sprawdza fakty. Inaczej na bazie padłby limitem czasu, a nie asercją. Testy BUG-04, 06 i 07 sprawdzają najpierw błąd pierwszego stopu, więc na bazie padają już na nim; zapisz, która asercja padła. Test zamykania zwalnia pętlę i zegar w czasie stopu, bez ruchu sztucznego zegara. Test adopcji sesji Moonlight ma też wariant trybu aplikacji.

**Testy do zmiany.** Dziś wymagają `ProcessExited` od procesu, który działa:
- `NativeAppHostTests.A_root_that_survives_the_kill_logs_a_warning_after_five_more_seconds`
- `MoonlightHostTests.A_root_that_survives_the_kill_logs_a_warning_after_forty_seconds`
- `MoonlightHostTests.A_root_that_survives_the_kill_still_ends_a_short_stop_in_time` (teraz: `CommandFailed` przed terminem)
- `MoonlightQuitLoopTests.A_client_left_without_its_window_is_ended_before_a_short_stopping_deadline`, wariant `survivesTheKill: true` (teraz: `Failed`)
- `HostSessionRaceTests.A_kill_that_throws_still_ends_the_stop_with_the_exit` (zaślepka nie kończy procesu; zastępuje go test BUG-09, w którym korzeń się kończy)

Gdy padnie inny istniejący test, nie zmieniaj jego asercji bez powodu zapisanego w `## Implementation Notes`.

**Przyjęte granice:**
- Nieudany start, po którym Windows odmówił zabicia programu: host nie pamięta procesu, więc późniejsze usunięcie kafelka się uda. Program uruchomiony przez MediaStation ma jej prawa, więc odmowa jest mało prawdopodobna, a pamiętanie po każdym starcie dałoby zbędne fakty końca.
- Po restarcie MediaStation pamięć o procesie ginie. Działa wtedy zwykła reguła przejęcia (2.11).
- Program, którego stanu nigdy nie da się odczytać, daje jeden wpis `nativeWatchFailed` na każdy nieudany stop, a jego koniec widać dopiero przy następnym stopie.
- Stop, który przyjdzie w czasie innego stopu tej samej aplikacji, dalej nie widzi sesji. Orchestrator nie wysyła takiego stopu przed terminem `Stopping`.

**Merge:** tickety epic-hosty-moonlight zmieniają `MoonlightHost`. Dev scala `master` do gałęzi ticketu przed bramką i przed handoffem.

## Verification

Maszyna planu: ALDER. Dev zapisuje maszynę jeszcze raz. Etap planu nie uruchomił builda ani testów repo.

**Commands:**
- `dotnet test tests/MediaStation.Core.Tests --filter "(FullyQualifiedName~HostSessionRaceTests|FullyQualifiedName~NativeAppHostTests|FullyQualifiedName~NativeAppLoopTests|FullyQualifiedName~MoonlightQuitLoopTests|FullyQualifiedName~OrchestratorSettingsTests|FullyQualifiedName~OrchestratorRemoveTileTests|FullyQualifiedName~OrchestratorAvailabilityTests)&Category!=Desktop"` na kodzie z kroku 1 -- expected: padają asercją dokładnie testy „czerwony” z tabeli; zapisz nazwy i komunikaty.
- To samo polecenie po kroku 3, z dodanym `|FullyQualifiedName~MoonlightHostTests|FullyQualifiedName~ProcessTreeStopTests|FullyQualifiedName~BrowserHostTests` w nawiasie -- expected: 0 błędów.
- `dotnet build MediaStation.slnx` -- expected: kod 0, bez nowych ostrzeżeń w zmienionych plikach.
- `dotnet test --filter "Category!=Desktop"` -- expected: 0 błędów; całe wyjście w `%TEMP%\mediastation-briefs\2.12-dev-test-<k>.log`.
- `git diff --stat bc39de1c8f4b622cd9bf3cfb5b19b4adf13af0da -- src/MediaStation.App/Hosts/Browser src/MediaStation.App/Hosts/HostTimes.cs src/MediaStation.App/Hosts/Native/NativeAdoption.cs src/MediaStation.App/TeardownSequence.cs src/MediaStation.Core/Contracts web` przed scaleniem `master` -- expected: puste wyjście.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.12`, w tle, z limitem co najmniej 90 min i bez `NO_COLOR` -- expected: ostatnia linia `GATE PASS`.

**Live (not-applicable: live checks off):**
- `not-applicable`, `live checks off`: na UM760 uruchom z kafelka program, który działa jako administrator, wróć na ekran główny i usuń kafelek. Kafelek zostaje, a ustawienia pokazują „Nie udało się zamknąć aplikacji <nazwa>. Spróbuj jeszcze raz.”. Log ma `appStopFailed`, a po `StopApp` nie ma `processExited` tego `appId`.
- `not-applicable`, `live checks off`: zamknij potem ten program ręcznie. Kafelek przestaje być w stanie „Nie odpowiada”, log ma jeden `processExited`, a ponowione usunięcie się udaje.
- `not-applicable`, `live checks off`: przy działającym programie administratora wybierz na kafelku „Uruchom ponownie”. Druga kopia nie startuje.
- `not-applicable`, `live checks off`: `tools/check-native-tracer.ps1` i `tools/check-moonlight-host.ps1` (zwykły stop daje `appStopped` i `processExited`); uruchamia je tylko żywy bieg.

Te punkty są best-effort w akceptacji epiki na UM760 (retrospektywa, U6).

## Auto Run Result

Status: ready-for-dev

Etap planu, 2026-12-27, ALDER. Plan jest gotowy do budowy. Kod i testy bez zmian; etap nie uruchomił builda ani testów repo.
