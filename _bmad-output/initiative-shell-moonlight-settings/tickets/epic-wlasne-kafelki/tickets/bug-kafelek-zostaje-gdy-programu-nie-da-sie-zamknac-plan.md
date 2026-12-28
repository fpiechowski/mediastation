---
title: 'Kafelek zostaje, gdy programu nie da się zamknąć'
type: bugfix
ticket: '12'
created: '2026-12-27'
status: built
baseline_revision: '7e4692a5d0d6ec9c5078f70f21c2bcc2280ea985'
route: full
route_source: pinned
risk: high
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: true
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
deferred:
  - summary: >-
      DW-NEW-2.12-1: drugi stop w czasie trwającego stopu nie widzi sesji i zgłasza koniec, choć program może działać.
    evidence: |-
      StopCoreAsync wyjmuje sesję z mapy przed stopem i oddaje ją dopiero po nim. Orchestrator wysyła drugi stop dopiero po terminie Stopping, więc trzeba stopu dłuższego niż termin (DW-614). Układ jest starszy niż 2.12.
    location: >-
      src/MediaStation.App/Hosts/ProcessAppHost.cs (StopCoreAsync)
    severity: medium
  - summary: >-
      DW-NEW-2.12-2: po restarcie MediaStation przejęcie może nie zobaczyć programu z prawami administratora.
    evidence: |-
      Pamięć o programie po nieudanym stopie ginie z restartem. Rozstrzygnie próba na UM760 z programem uruchomionym jako administrator.
    location: >-
      src/MediaStation.App/Hosts/SystemHostProcess.cs (Open)
    severity: medium (unverified)
  - summary: >-
      DW-NEW-2.12-3: nikt nie sprawdził na żywo stopu programu z prawami administratora.
    evidence: |-
      Testy udają odmowę zabicia i czekania. Zachowanie programu z podniesionym tokenem tego samego użytkownika jest wnioskiem z pomiaru. Rozstrzygnie akceptacja na UM760.
    location: >-
      src/MediaStation.App/Hosts/SystemHostProcess.cs (HasExited, WaitOrReadExitAsync)
    severity: medium (unverified)
  - summary: >-
      DW-NEW-2.12-4: host czyta koniec obcego procesu po numerze PID, bez własnego uchwytu.
    evidence: |-
      Gdy Windows odmawia pełnych praw, .NET otwiera proces po numerze PID przy każdym odczycie. Znalezisko niezależnego przeglądu.
    location: >-
      src/MediaStation.App/Hosts/SystemHostProcess.cs (HasExited, ExitCode, WaitOrReadExitAsync, KillTree)
    severity: low
  - summary: >-
      DW-NEW-2.12-5: stop mówi o końcu programu, gdy przeżyła go kopia z prawami administratora.
    evidence: |-
      O wyniku stopu decyduje tylko proces korzenia sesji (BUG-09). Wniosek z kodu; nikt nie uruchomił tego na żywo.
    location: >-
      src/MediaStation.App/Hosts/ProcessAppHost.cs (StopCoreAsync, RegisterForStartAsync)
    severity: medium
  - summary: >-
      DW-NEW-2.12-6: przypadek idle-facts-reads-after-window pada, gdy ktoś używa komputera w czasie bramki.
    evidence: |-
      Czerwony krok check-checks-module [5.1] w 2.12-review-gate-2.log; ten sam przypadek w edycji 7 przeszedł.
    location: >-
      tools/check-checks-module.ps1 (idle-facts-reads-after-window)
    severity: low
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
- [x] `tests/MediaStation.Core.Tests/HostSessionRaceTests.cs` -- dodaj do `RaceProcess` ustawienia `IgnoreKill` i `ThrowOnTimedWait`; dodaj testy hosta z tabeli w Design Notes, każdy dla `native` i `moonlight` -- BUG-08 z jednego kodu testu.
- [x] `tests/MediaStation.Core.Tests/NativeAppHostTests.cs` -- test `HasExited` na prawdziwym procesie `System` (pid 4) -- BUG-02 na prawdziwym wrapperze.
- [x] `tests/MediaStation.Core.Tests/NativeAppLoopTests.cs`, `MoonlightQuitLoopTests.cs` -- testy pętli z ukryciem i usunięciem (Design Notes); `Fixture` dostaje opcjonalny `IPreferencesPort`, odbiór `SettingResult` i wpis własny (`own`) -- dowód od żądania użytkownika do odpowiedzi.
- [x] `tests/MediaStation.Core.Tests/OrchestratorSettingsTests.cs`, `OrchestratorRemoveTileTests.cs`, `OrchestratorAvailabilityTests.cs` -- testy Orchestratora z tabeli -- BUG-05, BUG-07.
- [x] Ten plan, `## Implementation Notes` -- uruchom nowe testy na bazie; zapisz nazwę i komunikat asercji każdego czerwonego testu -- BUG-10.

Krok 2, poprawka:
- [x] `src/MediaStation.App/Hosts/SystemHostProcess.cs`, `HostProcess.cs` -- `HasExited`: `Win32Exception` daje `false`, `InvalidOperationException` (zwolniony obiekt) dalej `true`. `WaitForExitAsync`: gdy czekanie .NET rzuci `Win32Exception`, czytaj koniec procesu co 250 ms do końca albo do anulowania; gdy i ten odczyt rzuci, przepuść wyjątek. Pętlę wydziel do metody `internal static` z funkcją czekania i funkcją odczytu. Popraw opisy kontraktu -- koniec programu z wyższymi prawami jest widoczny.
- [x] `src/MediaStation.App/Hosts/ProcessAppHost.cs` -- (a) `StopCoreAsync`: po `StopSessionAsync`, gdy sesja ma proces, a `HasExited` jest `false`, zapisz `info appStopFailed {appId, cmdId, pid, …pola etapu}`, zachowaj sesję i wyślij `CommandFailed{ Unexpected }`; w gałęzi wyjątku też zachowaj sesję przed `Fail`. (b) Nowa metoda zachowania sesji (Design Notes). (c) `RegisterForStartAsync` zwraca `false`, gdy poprzedni proces dalej działa. (d) `WatchExit`: wydziel czekanie na koniec, z regułą z Design Notes. (e) `Unregister` nie usuwa sesji ze `StopRequested`. Popraw opis klasy -- BUG-01, 02, 04, 06, 07, 09.
- [x] `src/MediaStation.App/Hosts/Native/NativeAppHost.cs`, `Moonlight/MoonlightHost.cs` -- gdy `RegisterForStartAsync` zwróci `false`, zakończ start przez `FailWith(command, "previousStillRuns")` bez startu procesu i bez aktywacji; popraw opisy klas -- BUG-06.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.cs`, `Orchestrator.Timers.cs`, `Orchestrator.Failures.cs`, `Orchestrator.Availability.cs` -- flaga `AppState.StopFailed`: kasuje ją setter `State`, ustawia ją gałąź `_stopTimers` po `EnterFailed`, tylko dla `Native` i `Moonlight`. `OnProcessExited` w `Failed` z flagą woła `EnterNotRunning(app, wasForeground: false)`. `OnAvailabilityRead` pomija `Failed` z flagą. Popraw opisy -- BUG-05, BUG-07.

Krok 3, testy, które dziś pilnują błędu, i dokumenty:
- [x] `tests/MediaStation.Core.Tests/NativeAppHostTests.cs`, `MoonlightHostTests.cs`, `MoonlightQuitLoopTests.cs`, `HostSessionRaceTests.cs` -- popraw oczekiwania pięciu testów (Design Notes, „Testy do zmiany”); nie zmieniaj innych asercji.
- [x] `tests/MediaStation.Core.Tests/NativeAppHostTests.cs` -- testy wydzielonej pętli `WaitForExitAsync`: koniec, anulowanie, odczyt, który rzuca, i brak odczytów, gdy zwykłe czekanie działa.
- [x] `tests/MediaStation.Core.Tests/NativeAppLoopTests.cs` -- test zamykania MediaStation w czasie nieudanego stopu -- sprawdzenie ponad kryteria, ryzyko high.
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` i `.memlog.md` w tym samym folderze -- AD-10: nowy punkt „Program, którego nie da się zamknąć” obok „Martwy korzeń przy Stop”, i wyjątek przy `ProcessExited` w `Failed`; AD-25: jedno zdanie przy „Ukrycie i pokazanie”; oba z `[zbudowane, ticket 2.12, <data> (auto)]`.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-608: `status: done <data>` i `resolution` z nazwami testów. DW-634 i DW-609 bez zmian.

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

2026-12-27 (auto), Dev 2.12. Maszyna: ALDER (`$env:COMPUTERNAME` = ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`). Baza kodu: `7e4692a5`.

**Testy na kodzie bez poprawki (BUG-10).** Log: `%TEMP%\mediastation-briefs\2.12-dev-test-1.log`, siedem klas z `## Verification` i `Category!=Desktop`, `7e4692a5` ze zmienionymi tylko testami. Wynik: kod 2, 351 testów, 39 czerwonych, 312 zielonych. Każdy czerwony padł asercją (bez błędu kompilacji i bez limitu czasu):

| Test (z wariantami) | Czerwone | Komunikat |
| --- | --- | --- |
| `HostSessionRaceTests.A_stop_that_the_process_survives_fails_and_reports_no_exit` | 9 | `Assert.Equal()`: oczekiwane `CommandFailed { CmdId = 2 }`, jest `CommandCompleted { CmdId = 2 }` |
| `HostSessionRaceTests.A_second_stop_kills_the_same_process_again_and_fails_again` | 3 | jak wyżej |
| `HostSessionRaceTests.A_start_after_a_failed_stop_starts_no_second_process` | 6 | jak wyżej |
| `HostSessionRaceTests.A_start_after_a_failed_stop_goes_on_when_the_process_can_be_closed_now` | 3 | jak wyżej |
| `HostSessionRaceTests.A_start_whose_previous_process_survives_the_close_starts_nothing` | 3 | `Assert.Contains() Failure: Item not found in collection` |
| `HostSessionRaceTests.A_process_that_ends_after_a_failed_stop_reports_one_exit` | 3 | `CommandFailed` oczekiwane, jest `CommandCompleted` |
| `HostSessionRaceTests.A_stop_after_the_late_exit_only_completes` | 3 | jak wyżej |
| `NativeAppHostTests.A_process_that_windows_does_not_let_read_is_not_reported_as_ended` | 1 | `Assert.False() Failure`: jest `True` |
| `NativeAppLoopTests.A_hide_of_a_program_that_cannot_be_closed_keeps_the_tile` | 1 | `Assert.IsType()`: oczekiwane `CommandFailed`, jest `CommandCompleted` |
| `NativeAppLoopTests.A_removal_of_a_program_that_cannot_be_closed_keeps_the_tile` | 1 | jak wyżej |
| `NativeAppLoopTests.A_program_that_ends_before_the_deadline_lets_the_waiting_hide_write` | 1 | jak wyżej |
| `MoonlightQuitLoopTests.A_hide_of_a_client_that_cannot_be_closed_keeps_the_tile` | 1 | jak wyżej |
| `OrchestratorSettingsTests.A_program_that_ends_after_a_failed_hide_or_removal_is_not_running_and_the_retry_writes` (`plex`, `moonlight-pc`) | 2 | `Assert.NotNull() Failure: Value is null` |
| `OrchestratorRemoveTileTests.A_program_that_ends_after_a_failed_hide_or_removal_is_not_running_and_the_retry_writes` | 1 | jak wyżej |
| `OrchestratorAvailabilityTests.A_missing_program_file_does_not_hide_a_program_that_survived_its_stop` | 1 | oczekiwane `(Failed, null)`, jest `(Unavailable, ProgramMissing)` |

Testy BUG-09 i test zamykania MediaStation były zielone na bazie, jak przewiduje plan.

**Różnice od planu.**
- Testy hosta mają trzy warianty, nie dwa: `native`, `moonlight` i `moonlight-app` (BUG-08 wymienia tryb aplikacji).
- Doszedł test `A_start_after_a_failed_stop_goes_on_when_the_process_can_be_closed_now` (BUG-06, ścieżka zielona po błędzie).
- Test `A_kill_that_throws_still_ends_the_stop_with_the_exit` usunięty; zastępuje go test BUG-09.

**Poprawka.** Zmienione pliki produkcyjne: `Hosts/SystemHostProcess.cs`, `HostProcess.cs`, `ProcessAppHost.cs`, `HostSession.cs` (tylko komentarz), `Native/NativeAppHost.cs`, `Moonlight/MoonlightHost.cs`, `Core/Orchestrator/Orchestrator.cs`, `.Timers.cs`, `.Failures.cs`, `.Availability.cs`. Żaden inny istniejący test nie wymagał zmiany asercji.

**Po review.** Test z „Testów do zmiany” o krótkim terminie nazywa się teraz `A_client_left_without_its_window_gets_an_answer_before_a_short_stopping_deadline`.

## Plan Change Log

## Review Triage Log

### 2026-12-27 — Review pass
- verdicts: 30 findings — high 0, medium 10, low 17, false 1, maybe-false 2
- findings (BH = blind-hunter, EC = edge-case-hunter, VG = verification-gap, IA = intent-alignment):
  - `[low]` `[reject]` BH1: nieudany start `previousStillRuns` zostawia `Failed` bez `StopFailed` — Orchestrator wysyła `StartApp` tylko z `NotRunning` (`Orchestrator.Launch.cs:60`) i po udanym stopie restartu, więc nie ma zwykłej drogi do startu przy pamiętanej sesji; poprawka to nowy stan w Core.
  - `[medium]` `[defer]` BH2: drugi stop w czasie stopu nie widzi sesji — prawdziwe, układ starszy niż 2.12, wymaga stopu dłuższego niż termin; DW-NEW-2.12-1.
  - `[maybe-false]` `[defer]` BH3: po restarcie usunięcie może się udać przy działającym programie — rozstrzygnie próba na UM760; DW-NEW-2.12-2.
  - `[low]` `[reject]` BH4: przyjęte granice bez wpisów DW — uwaga o planie bez wady kodu; granice są w Design Notes i w AD-10.
  - `[low]` `[patch]` BH5: AD-10 obiecuje więcej, niż kod daje — do „Granica” dopisane: restart MediaStation i odmowa odczytu.
  - `[low]` `[reject]` BH6: przejęta zachowana sesja nie dostaje ponownego zamknięcia przy starcie — Design Notes wybrały tę drogę, start niczego nie uruchamia, a Orchestrator nie ma drogi do takiego startu; poprawka zmienia gałąź i test.
  - `[medium]` `[patch]` BH7: brak testu „Uruchom ponownie” — dodany `NativeAppLoopTests.A_restart_of_a_program_that_cannot_be_closed_starts_no_second_copy`.
  - `[medium]` `[patch]` BH8: brak testu kasowania `StopFailed` — rozszerzony `A_missing_program_file_does_not_hide_a_program_that_survived_its_stop`.
  - `[medium]` `[patch]` BH9: brak testu programu ze Sklepu — dodany `A_start_whose_previous_program_of_the_store_survives_the_close_activates_nothing`.
  - `[low]` `[reject]` BH10: ścieżki wyjątku `Retain` bez testu — obronne gałęzie, test wymaga nowych zaślepek błędu.
  - `[low]` `[reject]` BH11: czekania na koniec się mnożą — jedno na nieudany stop z woli użytkownika; drugie czekanie nie daje drugiego faktu; poprawka dodaje stan.
  - `[low]` `[patch]` BH12: komentarz `HostSession.Stopping` nieaktualny — poprawiony.
  - `[low]` `[reject]` BH13: test INV-8 nie przechodzi przez `TeardownSequence` — hosty nie są `IDisposable`, zamykanie o nich nie wie; poprawka wymaga testu całej aplikacji.
  - `[low]` `[patch]` BH14: nazwa testu przeczy wariantowi — `…_gets_an_answer_before_a_short_stopping_deadline`.
  - `[low]` `[reject]` BH15: plan bez dowodu dla poprawki — uwaga o planie; Finalize go wpisuje.
  - `[low]` `[reject]` EC1: proces bez prawa odczytu kończy czekanie wyjątkiem — sesje hosta mają czytelny proces (własny start ma pełny uchwyt, `Open` odrzuca nieczytelny); przyjęta granica planu.
  - `[medium]` `[defer]` EC2: drugi `StopApp` w czasie stopu — jak BH2; DW-NEW-2.12-1.
  - `[low]` `[reject]` EC3: `StopApp` w czasie zamykania poprzedniej sesji przez start — potrzebuje startu przy pamiętanej sesji (brak drogi) i terminu `Starting`.
  - `[low]` `[reject]` EC4: przejęta sesja po błędzie zawsze `stoppedDuringStart` — jak BH6.
  - `[low]` `[reject]` EC5: koniec nieczytelnego procesu nie wraca — jak EC1.
  - `[medium]` `[patch]` VG1: gałąź ze Sklepu bez testu — test jak przy BH9.
  - `[medium]` `[patch]` VG2: kasowanie `StopFailed` bez testu — test jak przy BH8.
  - `[medium]` `[defer]` VG3: drugie żądanie w czasie nieudanego stopu — jak BH2; DW-NEW-2.12-1.
  - `[low]` `[reject]` IA-a: BUG-06 dla przejętej sesji inaczej niż w macierzy — jak BH6; żaden drugi proces nie startuje.
  - `[medium]` `[patch]` IA-b: „Uruchom ponownie” testowane tylko na hoście — test jak przy BH7.
  - `[medium]` `[defer]` IA-c: host może zgłosić koniec, którego nie zna, przy drugim stopie — jak BH2; DW-NEW-2.12-1.
  - `[low]` `[reject]` IA-d: koniec nieczytelnego procesu nie wraca — jak EC1.
  - `[maybe-false]` `[defer]` IA-e: dowód z zaślepek, nikt nie sprawdził programu z prawami administratora — rozstrzygnie UM760; DW-NEW-2.12-3.
  - `[low]` `[patch]` IA-f: pokrycie węższe od kryteriów — program ze Sklepu i BUG-07 po terminie w pętli pokryte nowymi testami; krótki termin i tryb aplikacji w pętli idą tym samym kodem co strumień i nie dostają testu.
  - `[false]` `[reject]` IA-g: `web` i `website` mają zmienione opakowanie procesu — `Open` dalej odrzuca proces nieczytelny, a Edge jest procesem tego samego użytkownika, więc ich zachowanie się nie zmienia.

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

Poprawka po niezależnym przeglądzie (2026-12-28 (auto)): pierwszych trzech punktów nie da się wykonać z programem, który wymaga administratora. Start z kafelka pada (błąd 740), a przejęcie takiego programu nie widzi. Próba, którą da się wykonać, to program, który sam uruchamia swoją kopię z prawami. Dziś jego kafelek znika, a okno zostaje (DW-NEW-2.12-5, DW-609).

### Merge of master 2026-12-28

Etap dev #2 (auto), ran on ALDER (płyta i model `B760 Pro RS/D4`, Windows 11 Home).

**Commity merge.**

- `0acfbe49`: `17aa3edd` i `master` `d1a7d881`.
- `73cfc0c9`: `8fa12422` i `master` `61bf92ff`. Gdy etap czekał na mutex, `master` przesunął się o 23 commity (backlog-65).

**Konflikty.**

| Merge | Plik | Rozstrzygnięcie |
| --- | --- | --- |
| `0acfbe49` | `deferred-work.md` | Obie strony zostały. Najpierw DW-639 z `master` bez zmian, potem DW-NEW-2.12-1 do 6 z gałęzi. Zmiana DW-608 z gałęzi została. |
| `0acfbe49` | `NativeAdoptionProcessTests.cs` | Konflikt tylko w `using`. Zostały wszystkie trzy wiersze. W pliku jest zmiana backlog-66 (prawa administratora) i nowy test 2.12. |
| `73cfc0c9` | `deferred-work.md` | Najpierw DW-640 do 643 z `master` bez zmian, potem DW-NEW-2.12-1 do 6. |

Po każdym rozstrzygnięciu `git diff --name-only --diff-filter=U` nic nie wypisał, `git diff --cached --check` dał kod 0, a `git grep` nie znalazł znaczników.

**Przegląd.** Skill `bmad-review`, soczewki `adversarial` (A) i `edge-case-hunter` (E), na `git show --remerge-diff 0acfbe49`. Wynik: 10 znalezisk A i 1 znalezisko E. Drugi merge ma konflikt tylko w `_bmad-output/`, więc nie ma przeglądu.

| Znaleziska | Trasa | Co |
| --- | --- | --- |
| A2, E1, A3, A4 | patch | Token z włączonym `SeDebugPrivilege` omija DACL procesu potomnego. Runner CI może mieć taki token. Test wyłącza przywilej przez `Process.LeaveDebugMode()` i pomija błąd 1300 (token nie ma przywileju). |
| A1 | patch | Czekanie, które ma rzucić wyjątek, ma limit `TestWait.HangGuard`. |
| A5 | patch | `resolution` wpisu DW-608 wskazuje DW-NEW-2.12-5 i DW-609. |
| A6 | patch | DW-NEW-2.12-6 ma `source_spec`. |
| A7 | reject | Asercja w delegacie startu: test i tak pada, gorszy jest tylko komunikat. |
| A8 | reject | `Facts[0]` nie ma asercji: ten test sprawdza stop, a prawa procesu sprawdza test obok. |
| A9 | reject | Sprzątanie czeka na `Ct`: ten sam wzór ma test obok, a skutek jest tylko po anulowaniu. |
| A10 | reject | Pełna bramka na scalonym drzewie biegnie przy scaleniu biletu (decyzja użytkownika, 2026-12-28). |

Poprawki są w `8fa12422`. Nowych odroczeń nie ma. Nikt nie uruchomił testu z tokenem, który ma przywilej, bo sesja na ALDER nie ma praw administratora. Pierwszy taki przebieg to CI.

**Weryfikacja.** Jeden proces pod mutexem bramki. Logi są w `%TEMP%\mediastation-briefs\`.

| Polecenie | Kod | Commit | Wynik |
| --- | --- | --- | --- |
| `dotnet build MediaStation.slnx` (`2.12-dev-2-build-1.log`) | 0 | `8fa12422` | 0 błędów; 19 ostrzeżeń, żadne w plikach, które zmienia gałąź |
| `dotnet test tests/MediaStation.Core.Tests` z filtrem dziesięciu klas i `Category!=Desktop` (`2.12-dev-2-test-1.log`) | 0 | `8fa12422` | 1646/1646 |
| `dotnet test --filter "Category!=Desktop"` (`2.12-dev-2-test-2.log`) | 0 | `8fa12422` | 8257/8257, pominięte 0 |

`src/` i `tests/` są takie same w `8fa12422` i `73cfc0c9`.

Nie uruchomiono:

- Checków `web/` i `tools/`. Po `73cfc0c9` poza `_bmad-output/` od `master` różnią się tylko `src/` i `tests/`, więc `web/` i `tools/` są takie jak na `master`.
- Polecenia `git diff --stat bc39de1c …` z listy wyżej. Ma sens tylko przed scaleniem `master`.
- `tools/run-gates.ps1`. Pełna bramka biegnie przy scaleniu.
- Punktów `Live`: `not-applicable`, `live checks off`.

Pierwszy przebieg testów czekał na mutex od 07:03 i skończył się, gdy Ticket Lead przerwał sesję, żeby bramka `backlog-65` poszła pierwsza. Nie uruchomił builda ani testów. Drugi przebieg ruszył o 07:37 i wziął mutex o 09:01.

## Auto Run Result

Status: built

Etap dev, 2026-12-27 (auto), ALDER (płyta i model `B760 Pro RS/D4`).

**Zmiana.** NativeAppHost i MoonlightHost zgłaszają koniec programu tylko po końcu procesu korzenia sesji. Stop, który program przeżył, daje `CommandFailed` i `appStopFailed`. Host pamięta proces: ponowny stop zabija to samo drzewo, start nie uruchamia drugiej kopii, a późniejszy koniec procesu daje `ProcessExited`. Po terminie `Stopping` ten fakt daje `NotRunning`, a brakujący plik programu nie chowa takiego kafelka. `DW-608` zamknięty.

**Pliki.**
- `Hosts/SystemHostProcess.cs`, `HostProcess.cs`: odmowa odczytu nie jest końcem; czekanie przy odmowie czyta koniec co 250 ms.
- `Hosts/ProcessAppHost.cs`: wynik stopu z końca procesu, zachowanie sesji, start po nieudanym zamknięciu.
- `Hosts/Native/NativeAppHost.cs`, `Moonlight/MoonlightHost.cs`: `previousStillRuns`.
- `Hosts/HostSession.cs`: komentarz.
- `Core/Orchestrator/Orchestrator.cs`, `.Timers.cs`, `.Failures.cs`, `.Availability.cs`: flaga `StopFailed`.
- Testy: `HostSessionRaceTests`, `NativeAppHostTests` (i `.Store`), `NativeAppLoopTests`, `MoonlightHostTests`, `MoonlightQuitLoopTests`, `OrchestratorSettingsTests`, `OrchestratorRemoveTileTests`, `OrchestratorAvailabilityTests`.
- Dokumenty: AD-10 i AD-25 z `.memlog.md`, `deferred-work.md`.

**Review.** Jedno przejście, `thorough`, cztery soczewki, 30 znalezisk (szczegóły w `## Review Triage Log`).
- Poprawki (patch): 3 pozycje `medium` (test programu ze Sklepu; test kasowania `StopFailed`; test „Uruchom ponownie” w pętli) i 3 `low` (komentarz `HostSession.Stopping`; nazwa testu; zdanie „Granica” w AD-10).
- Odroczone (defer): DW-NEW-2.12-1 (drugi stop w czasie stopu), DW-NEW-2.12-2 (przejęcie po restarcie, niesprawdzone), DW-NEW-2.12-3 (brak próby z programem z prawami administratora).
- Odrzucone, z powodem w logu: BH1, BH4, BH6, BH10, BH11, BH13, BH15, EC1, EC3, EC4, EC5, IA-a, IA-d, IA-g.

**Niezależne review: zalecane (`followup_review_recommended: true`).** Poprawiono trzy pozycje `medium`. Żaden test nie uruchamia prawdziwej drogi `SystemHostProcess` przy programie z prawami administratora: czekanie odrzucone przez Windows i odczyt co 250 ms działają w testach tylko na podstawionych funkcjach.

**Weryfikacja.** Logi są w `%TEMP%\mediastation-briefs\`.

| Polecenie | Kod | Commit | Wynik |
| --- | --- | --- | --- |
| testy siedmiu klas na kodzie bez poprawki (`2.12-dev-test-1.log`) | 2 | `7e4692a5` + same testy | 39 czerwonych z 351, każdy asercją (lista w `## Implementation Notes`) |
| testy dziesięciu klas z poprawką, `Category!=Desktop` (`2.12-dev-test-3.log`) | 0 | `0d86b401` + poprawki po review w drzewie | 1641/1641 |
| `dotnet build MediaStation.slnx` (`2.12-dev-build-1.log`) | 0 | jak wyżej | 0 błędów |
| `dotnet test --filter "Category!=Desktop"` (`2.12-dev-test-4.log`) | 0 | jak wyżej | 8034/8034 |
| `git diff --stat bc39de1c -- <ścieżki poza zakresem>` | 0 | przed scaleniem `master` | puste |
| `dotnet build tests/MediaStation.Core.Tests -p:SkipWebBuild=true --no-incremental` (`2.12-dev-build-3.log`) | 0 | `7de9c606` + poprawka testu | bez ostrzeżeń w zmienionych plikach |
| `NativeAppLoopTests` (`2.12-dev-test-5.log`) | 0 | jak wyżej | 13/13 |
| `tools/run-gates.ps1 -SelfTest` w 5.1 i 7 (`2.12-dev-selftest-51.log`, `-7.log`) | 0, 0 | `7de9c606` | `SELFTEST PASS (55 cases)` w obu |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.12` (`2.12-dev-gate-1.log`) | 0 | `3c4db107` | `GATE PASS`; .NET 8125/8125, pominięte 0 |
| `dotnet build MediaStation.slnx -p:SkipWebBuild=true --no-incremental` (`2.12-dev-build-5.log`) | 0 | `0ce67b15` | 0 błędów, bez ostrzeżeń w zmienionych plikach |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.12` (`2.12-dev-gate-2.log`) | 0 | `d650c2a0` | `GATE PASS`; .NET 8210/8210, pominięte 0 |

Czerwony test w którymkolwiek przebiegu po poprawce: żaden. Kroki `Live`: `not-applicable`, `live checks off`; nic nie uruchomiono na żywo.

**Kod po drugim scaleniu `master`.** Po pierwszej bramce scalono `master` jeszcze raz (`0ce67b15`, nowy kod innych ticketów, bez konfliktów; wspólny plik kodu: `Orchestrator.cs`). Druga bramka biegła na `d650c2a0`, który zawiera to scalenie. Commity po `d650c2a0` zmieniają tylko ten plan.

**Matrix Test Audit.** Wyniki z plików `trx` drugiej bramki na `d650c2a0` (`2.12-dev-matrix-audit.log`): 8210 wyników, 0 innych niż `Passed`. Każdy wiersz macierzy ma test, który pobiegł i przeszedł.

| Wiersz | Testy (przeszły / pobiegły) |
| --- | --- |
| BUG-01 czas i odmowa | `HostSessionRaceTests.A_stop_that_the_process_survives_fails_and_reports_no_exit` 9/9 |
| BUG-02 nieznany stan i odmowa odczytu | ten sam test, wariant `unreadable`; `NativeAppHostTests.A_process_that_windows_does_not_let_read_is_not_reported_as_ended` 1/1 |
| BUG-03 ukrycie i usunięcie | `NativeAppLoopTests.A_hide_of_a_program_that_cannot_be_closed_keeps_the_tile` 1/1, `…A_removal_of_a_program_that_cannot_be_closed_keeps_the_tile` 1/1, `MoonlightQuitLoopTests.A_hide_of_a_client_that_cannot_be_closed_keeps_the_tile` 1/1 |
| BUG-04 ponowna próba | `HostSessionRaceTests.A_second_stop_kills_the_same_process_again_and_fails_again` 3/3 |
| BUG-05 prawdziwy stan | `OrchestratorAvailabilityTests.A_missing_program_file_does_not_hide_a_program_that_survived_its_stop` 1/1 |
| BUG-06 start przy działającym programie | `HostSessionRaceTests.A_start_after_a_failed_stop_starts_no_second_process` 6/6, `…goes_on_when_the_process_can_be_closed_now` 3/3, `NativeAppLoopTests.A_restart_of_a_program_that_cannot_be_closed_starts_no_second_copy` 1/1 |
| BUG-06 poprzednia sesja nie daje się zamknąć | `HostSessionRaceTests.A_start_whose_previous_process_survives_the_close_starts_nothing` 3/3, `NativeAppHostTests.A_start_whose_previous_program_of_the_store_survives_the_close_activates_nothing` 1/1 |
| BUG-07 koniec przed terminem | `NativeAppLoopTests.A_program_that_ends_before_the_deadline_lets_the_waiting_hide_write` 1/1, `HostSessionRaceTests.A_process_that_ends_after_a_failed_stop_reports_one_exit` 3/3 |
| BUG-07 koniec po terminie | `OrchestratorSettingsTests` i `OrchestratorRemoveTileTests` `.A_program_that_ends_after_a_failed_hide_or_removal_is_not_running_and_the_retry_writes` 2/2 i 1/1, `HostSessionRaceTests.A_stop_after_the_late_exit_only_completes` 3/3 |
| BUG-09 odmowa części drzewa | `HostSessionRaceTests.A_kill_that_throws_while_the_root_ends_reports_the_exit` 3/3 |
| BUG-09 zwykły stop | `NativeAppHostTests.Stop_posts_wm_close_to_the_attached_window_and_reports_the_exit_once` 1/1, `…Stop_kills_the_tree_when_the_window_ignores_wm_close_for_five_seconds` 1/1, `MoonlightHostTests.App_mode_stop_closes_the_qt_window_without_quit` 1/1, `…An_adopted_session_whose_window_goes_ends_the_stop_at_the_quit_stage_with_one_exit` 1/1 |

Dwa wiersze nie mają wariantu Moonlight, bo nie może on wystąpić: sprawdzanie dostępności pomija kafelki Moonlight (BUG-05), a usunąć można tylko kafelek własny, czyli `native` albo `website` (usunięcie w BUG-03).

**Ryzyka, które zostają.**
- Program z prawami administratora nie był sprawdzony na żywo (DW-NEW-2.12-3, UM760).
- Drugi stop w czasie trwającego stopu (DW-NEW-2.12-1) i pamięć po restarcie (DW-NEW-2.12-2).
- Przejęta, zachowana sesja kończy każdy start powodem `stoppedDuringStart`, bez próby zamknięcia. Orchestrator nie ma dziś drogi do takiego startu.
- Koniec procesu, którego Windows nie pozwala odczytać, host widzi dopiero przy następnym stopie.

## Independent review

2026-12-28 (auto), sesja Review 2.12, ran on ALDER (płyta i model `B760 Pro RS/D4`). Skill `bmad-review` na diffie gałęzi (`29029158..dda17ebb`), soczewki `adversarial` (A), `edge-case-hunter` (E) i `verification-gap` (V). Soczewki redakcyjne pominięte, bo treść to kod. Baza `bc39de1c` jest przodkiem HEAD.

Wynik: 32 znaleziska. Kod produkcyjny nie wymagał zmiany zachowania. Zmiany to 3 nowe testy, 1 komentarz, 2 zdania w AD-10 i wpisy DW.

**Sprawdzone na ALDER, bez praw administratora:**
- Proces potomny z DACL, który daje tylko `PROCESS_QUERY_LIMITED_INFORMATION` i `SYNCHRONIZE`: `Process.WaitForExitAsync` rzuca `Win32Exception(5)`, `KillTree` nic nie kończy, `HasExited` daje `false`. Odczyt co 250 ms widzi koniec po ok. 260 ms. `ExitCode` to `null`.
- WMI nie podaje ścieżki ani linii poleceń takiego procesu, więc przejęcie go pomija.
- Program z manifestem `requireAdministrator` uruchomiony przez `Process.Start` bez powłoki: `Win32Exception(740)`, program nie startuje.

**Poprawione (patch):**

| Znaleziska | Co | Poprawka |
| --- | --- | --- |
| V1, E12, A14 | Żaden test nie szedł prawdziwą drogą `SystemHostProcess` przy odmowie | `NativeAdoptionProcessTests.A_program_that_windows_does_not_let_end_fails_each_stop_and_its_later_end_is_reported`: prawdziwy proces, wrapper i host; dwa nieudane stopy, późniejszy koniec, stop po końcu |
| V2 | Warunek `StopRequested` w `Unregister` bez testu | `HostSessionRaceTests.A_start_that_a_failed_stop_ended_leaves_the_kept_process_to_the_next_stop` (3 warianty) |
| V3 | Reguła `Retain`, że nowsza sesja zostaje, bez testu | `HostSessionRaceTests.A_failed_stop_does_not_replace_the_session_of_a_newer_start` (2 warianty) |
| A2 (opis) | Komentarz i AD-10 podawały zły powód odmowy czekania | Czekanie .NET prosi o pełne prawa; poprawione oba opisy |
| E13 | Kroku `Live` nie da się wykonać z programem, który wymaga administratora | Dopisek przy `Live`, poprawione DW-NEW-2.12-2 i DW-NEW-2.12-3 |

**Odroczone (defer):**

| Znaleziska | Wpis |
| --- | --- |
| E2, E3, E4, E15, A7, A8: nakładające się stopy i starty | DW-NEW-2.12-1, rozszerzony o dwa układy |
| A1, A2 (kod), A3, A4, E6: brak własnego uchwytu, numer PID, kod wyjścia, .NET 11 | DW-NEW-2.12-4 |
| E1, E14, A5: korzeń się kończy, a kopia z prawami administratora i jej okno zostają | DW-NEW-2.12-5 |

**Odrzucone (reject):**
- A6 (nieudany start, po którym Windows odmówił zabicia): przyjęta granica planu i AD-10. Proces, który MediaStation uruchomiło, ma pełny uchwyt.
- A9, E10 (`previousStillRuns` daje `Failed` bez `StopFailed`): sprawdzone w kodzie. `StartApp` wychodzi tylko z `NotRunning` i po udanym stopie restartu (`Orchestrator.Launch.cs`, `Orchestrator.Stop.cs`), a wtedy host nie ma zachowanej sesji.
- A10, E9 (przejęta zachowana sesja daje `stoppedDuringStart` bez próby zamknięcia): ta sama brakująca droga. Druga kopia nie startuje.
- A11, E8 (każdy nieudany stop dodaje czekanie): jedno lekkie czekanie na jedno żądanie użytkownika, do końca programu. Fakt końca wychodzi raz.
- A12, E5 (jeden odczyt, który rzuca, kończy obserwatora): sesję z odmową odczytu odrzuca już `Open`, a prawa działającego procesu się nie zmieniają. Granica jest w AD-10.
- A13 (błąd dopiero po terminie `Stopping`): reguła AD-10; bilet nie zmienia limitów.
- E7 (brak odczytu przy końcu limitu): o wyniku stopu i tak decyduje późniejszy `HasExited`. Skutek to najwyżej zbędny wpis w logu.
- E11 (`HasMoonlightClient` sprawdza tylko `RootPid`): potrzebuje klienta bez zgłoszonego okna, a skutek to jeden odczyt rejestru Moonlight za wcześnie.

**Uwaga o intencji.** Kod spełnia kryteria BUG-01 do BUG-10. Przypadek, od którego zaczął się bilet (program z prawami administratora), dochodzi jednak do hosta głównie jako kopia, którą uruchamia program bez praw. Ten przypadek bilet wyłączył (BUG-09, DW-609), więc E02-REQ-13 zostaje dla niego niespełnione.

**Weryfikacja przeglądu.** Logi są w `%TEMP%\mediastation-briefs\`.

| Polecenie | Kod | Commit | Wynik |
| --- | --- | --- | --- |
| `NativeAdoptionProcessTests` (`2.12-review-test-1.log`) | 0 | `a20b8a1c` (przed commitem) | 9/9 |
| `HostSessionRaceTests` (`2.12-review-test-2.log`) | 0 | jak wyżej | 59/59 |
| to samo bez warunku `StopRequested` w `Unregister` (`2.12-review-test-mut-unregister.log`) | 2 | mutacja, cofnięta | 3 czerwone: `CommandCompleted { CmdId = 3 }` zamiast `CommandFailed` |
| to samo bez ochrony nowszej sesji w `Retain` (`2.12-review-test-mut-retain.log`) | 2 | mutacja, cofnięta | 2 czerwone: `CommandFailed { CmdId = 4 }` zamiast `CommandCompleted` |
| `dotnet build MediaStation.slnx` (`2.12-review-build-1.log`) | 0 | `92cf31c9` | 0 błędów |
| testy dziesięciu klas z `## Verification`, `Category!=Desktop` (`2.12-review-test-3.log`) | 0 | `92cf31c9` | 1646/1646 |
| `tools/run-gates.ps1 -SelfTest` w 5.1 i 7 (`2.12-review-selftest-51.log`, `-7.log`) | 0, 0 | przed `a20b8a1c` | `SELFTEST PASS (55 cases)` w obu |

Punkty `Live`: `not-applicable`, `live checks off`. Pełna bramka po przeglądzie (`pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.12`, `2.12-review-gate-2.log`, `40071be8`): kod 1, `GATE FAIL`. Jedyny czerwony krok to `check-checks-module [5.1]`, przypadek `idle-facts-reads-after-window`. Zależy on od klawiatury i myszy komputera, a gałąź nie zmienia `tools/` (DW-NEW-2.12-6). Reszta jest zielona: .NET 8216/8216, pominięte 0, vitest 2869, testy Edge 178, node 394, self-testy 5588. Bramki nie powtórzono, bo od 2026-12-28 pełna bramka biegnie tylko przy scaleniu (decyzja użytkownika, `83e6fce9`). Przebieg `2.12-review-gate-1.log` się nie liczy: Ticket Lead zatrzymał go, gdy czekał na mutex.

Przebiegi pełnej bramki (kod wyjścia; ostatnia linia; suma czasów kroków z logu): `2.12-dev-gate-1.log`: 0; `GATE PASS`; 2570 s. `2.12-dev-gate-2.log`: 0; `GATE PASS`; 2424 s. `2.12-review-gate-2.log`: 1; `GATE FAIL`; 2517 s.
