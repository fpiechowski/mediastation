---
title: 'DW-395 i DW-406: dwa flaky testy (NativeAppHost, SupervisorRun) nie są czerwone w pełnym biegu'
type: bugfix
ticket: '12'
created: '2026-12-02'
status: ready-for-dev
baseline_revision: ''
route: full
route_source: pinned
risk: medium
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** Dwa testy bywają czerwone w pełnym `dotnet test --filter "Category!=Desktop"`, choć osobno przechodzą, więc bramka (ticket 2.4) dałaby losowy werdykt. Plan (ran on ALDER, B760 Pro RS/D4, 2026-12-02) ustalił dwie różne przyczyny:
- **DW-395 to błąd produktu.** `ProcessAppHost.TryReportExisting` (`src/MediaStation.App/Hosts/ProcessAppHost.cs:368-413`) czyta mapę sesji dwa razy: najpierw `ReportAdoptedSession` (brak sesji), potem `lock { ContainsKey }`. Gdy sonda zarejestruje adopcję między tymi odczytami, start bierze sesję sondy za „własną albo startującą” (komentarz w linii 381), wraca `false` i idzie zwykłym startem. `RegisterForStartAsync` zamyka adoptowany proces (`PostClose(7001)`), potem `_startProcess` (w teście `null`) daje `processStartFailed` → `CommandFailed Unexpected` (`NativeAppHost.cs:195-198`, `:242`). Na żywym systemie ten sam wyścig zamyka adoptowanego Plexa albo Moonlight i startuje drugą instancję, czyli dokładnie to, czego zabrania F1 (`NativeAppHost.cs:158`). `MoonlightHost.cs:189` woła tę samą metodę.
- **DW-406 to wyścig w helperze testu (lost wakeup).** `CountingTimeProvider.CreateTimer` (`tests/MediaStation.Core.Tests/SupervisorRunTests.cs:494-514`) zwiększa licznik **przed** `base.CreateTimer`. `SettleTimer` widzi licznik, `AdvanceThroughFailure` woła `time.Advance(30 s)`, zanim timer backoffu jest zarejestrowany. Timer liczy się wtedy od nowego „teraz”, nikt już nie przesuwa zegara, a `WaitUntil` po 10 s daje `timed out waiting for the supervisor`. Kod produktu jest poprawny. Odtworzone: 48 biegów klasy `SupervisorRunTests` po 4 równolegle, 2 porażki z tym samym śladem w innym teście tej klasy.

**Approach:** DW-395: jeden odczyt mapy w `TryReportExisting` (minimalna poprawka produktu w klasie bazowej, wspólna dla `NativeAppHost` i `MoonlightHost`) oraz test wyścigu bez czekania na czas. DW-406: licznik timerów rośnie dopiero po rejestracji timera (tylko test). Oba wpisy DW dostają ustaloną przyczynę i status `done`.

## Boundaries & Constraints

**Always:** Kod, komentarze i git po angielsku; plan i wpisy DW po polsku. Zmiana `src/` tylko w `ProcessAppHost.TryReportExisting` (błąd nazwany wyżej). Testy czekają na stan (fakty, licznik, event), nie na czas; budżet `Wait`/`Patience` zostaje tylko jako siatka bezpieczeństwa. `deferred-work.md` zachowuje końce linii CRLF (commit `d417dbc`). Commit po ścieżkach, bez `git add -A`. Testy .NET tylko z filtrem `Category!=Desktop`.

**Never:** Zmiana `ReportAdoptedSession`, `TryAdopt`, `RegisterForStartAsync`, `NativeAppHost.cs`, `MoonlightHost.cs`, `SupervisorRun.cs`; nowe API ani seam w produkcie tylko dla testów; zmiana architektury (AD); zmiana `MoonlightHostTests.cs` (bliźniaczy test zostaje bez zmian, poprawka bazy obejmuje go sama); `Task.Delay` jako synchronizacja w dwóch testach ticketu; uruchamianie aplikacji, Edge, `tools/check-*`, testów `Category=Desktop`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Sonda pierwsza | sonda zarejestrowała adopcję 700, potem `StartApp(1)` | start raportuje sesję: `AppWindowAttached(700, Adopted)` + `CommandCompleted(1)`; brak startu i zamknięcia | — |
| Sonda w szczelinie (DW-395) | sonda rejestruje adopcję między odczytami startu | jak wyżej (po poprawce nie ma drugiego odczytu) | dawniej `CommandFailed Unexpected` |
| Start pierwszy, sonda w trakcie szukania startu | start czeka w `_imagePaths`, sonda adoptuje 700 | rejestracja startu przegrywa, start raportuje sesję sondy (fallback, linie 403-406) | — |
| Sesja własna albo startująca | `_sessions` ma sesję `Adopted=false` albo `Stopping` | `TryReportExisting` zwraca `false`, zwykły start jak dotąd | — |
| Adoptowana sesja bez okna | sesja `Adopted=true`, okno zniknęło | `false`, zwykły start zamyka starą sesję jak dotąd | — |
| Backoff supervisora (DW-406) | licznik `TimersCreated` widoczny | timer jest już zarejestrowany, `Advance` go odpala | — |

</intent-contract>

## Code Map

- `src/MediaStation.App/Hosts/ProcessAppHost.cs:368-413` -- `TryReportExisting`: dziś `ReportAdoptedSession` (374), potem `lock { ContainsKey → return false }` (379-386), potem `adopt`, potem fallback `ReportAdoptedSession` (403-406). Zmienić tylko 374-386.
- `src/MediaStation.App/Hosts/ProcessAppHost.cs:530-549` -- `ReportAdoptedSession`: sam czyta sesję pod `_gate` i zwraca `false` dla sesji nieadoptowanej, `Stopping`, martwej albo bez okna. Bez zmian, użyć ponownie.
- `src/MediaStation.App/Hosts/ProcessAppHost.cs:302-356` -- `TryAdopt`: `ContainsKey` pod `_gate` (339) daje „pierwsza rejestracja wygrywa”. Bez zmian.
- `src/MediaStation.App/Hosts/Native/NativeAppHost.cs:158-198, 242` -- wołający (F1) i źródło `Unexpected`. Bez zmian.
- `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs:189` -- drugi wołający. Bez zmian.
- `tests/MediaStation.Core.Tests/NativeAppHostTests.cs:702-725` -- test wyścigu (50 rund `Task.Run`); `:714` `Task.Delay(100)` przed `Stop`. `:683-700` test odwrotny (sonda trzymana w `_imagePaths`). Rig `:739-1034`: `Adoptable` (866) zwraca `FakeProcess`, `BlockFirstImagePaths`/`ImagePathsEntered`/`ReleaseImagePaths` (798-803, 963-978), `WaitPosted` (900), `WaitCompleted` (931), `PostedCloses` (829), `Starts` (818).
- `tests/MediaStation.Core.Tests/NativeAppHostTests.cs:478` -- `An_adopted_session_stops_like_a_started_one`: już pokrywa stop adoptowanej sesji.
- `tests/MediaStation.Core.Tests/SupervisorRunTests.cs:445-458, 484-514` -- `AdvanceThroughFailure`, `SettleTimer`, `AdvancePollsAsync`, `CountingTimeProvider.CreateTimer`. Wzorzec poprawnej kolejności: `tests/MediaStation.Core.Tests/BrowserHostTests.Support.cs:26-32`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:4316-4324` (DW-395) i `:4424-4431` (DW-406) -- wpisy do zamknięcia; wzorzec zamknięcia: DW-348 (`:3836`, linia `Update ... zamknięte. Przyczyna ustalona: ...` i `status: done <data>`).

## Tasks & Acceptance

**Execution:**
- [ ] `src/MediaStation.App/Hosts/ProcessAppHost.cs` -- w `TryReportExisting` zastąpić linie 374-386 jednym odczytem: pod `_gate` sprawdzić `_sessions.ContainsKey(command.AppId)`; gdy sesja jest, zwrócić `ReportAdoptedSession(command)` (poza lockiem); gdy jej nie ma, iść do `adopt` jak dziś. Fallback 403-406 i obsługa wyjątków bez zmian. Poprawić komentarz w linii 381 (sesja adoptowana jest raportowana, inna idzie zwykłym startem) -- usuwa szczelinę między dwoma odczytami (DW-395).
- [ ] `tests/MediaStation.Core.Tests/NativeAppHostTests.cs` -- (a) w `A_probe_racing_a_start_gives_one_session_and_no_process_start`: zachować `var adopted = rig.Adoptable(700)`; po `WaitCompleted(1)` usunąć `Task.Delay(100)` i część ze `Stop`; sprawdzić: `Starts` puste, `PostedCloses` puste, brak `CommandFailed`, jeden `CommandCompleted`, każdy `AppWindowAttached` równy `(AppId, 7001, 700, Adopted: true)`, ich liczba 1..2, `adopted.HasExited` fałsz. (b) nowy test `A_probe_that_adopts_while_a_start_is_searching_gives_the_start_that_session_and_no_process_start`: `BlockFirstImagePaths = true`, `Adoptable(700)`, `Start(1)`, czekać na `ImagePathsEntered`, `Probe(5)`, `WaitPosted(1)`, `ReleaseImagePaths.Set()`, `WaitCompleted(1)`; sprawdzić `Posted == [Attached(700,Adopted), Attached(700,Adopted), CommandCompleted(1)]`, `Starts` i `PostedCloses` puste; bez `Task.Delay` -- asercje (a) są prawdziwe przy każdej kolejności wątków i przy sondzie, która skończy się później (sonda nie startuje, nie zamyka, nie daje `CommandCompleted`, daje najwyżej jeden `AppWindowAttached` procesu 700), więc test nie czeka na czas; (b) przypina fallback, na którym opiera się poprawka.
- [ ] `tests/MediaStation.Core.Tests/SupervisorRunTests.cs` -- w `CountingTimeProvider.CreateTimer`: najpierw `var timer = base.CreateTimer(...)`, potem `Interlocked.Increment` właściwego licznika, potem `return timer`; komentarz: licznik jest widoczny dopiero, gdy timer czeka na zegar, więc `Advance` po odczycie licznika zawsze go odpala -- naprawia DW-406 i te same 18 miejsc (`SettleTimer`, `AdvancePollsAsync`, `ProbationRetryTimersCreated`, `ReadinessTimersCreated`) w `SupervisorRun*Tests`.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- po commicie poprawki: DW-395 i DW-406 dostają `status: done` z datą dnia zmiany i linię `Update` (wzorzec DW-348: data, `(auto)`, `Dev 2.12 (epic-bramka-i-ci)`, maszyna ustalona komendą z `AGENTS.md`, „zamknięte. Przyczyna ustalona:”) z przyczyną z Intent, commitem poprawki i dowodem (kody 5 pełnych biegów, biegi klas, stres). DW-395 mówi też, że poprawka bazy obejmuje `MoonlightHost` i bliźniaczy `MoonlightHostTests.A_probe_racing_a_start_gives_one_session_and_no_process_start` (czerwony w przeglądzie 2.2), bez osobnego dowodu. Zachować CRLF.

**Acceptance Criteria:**
- Given gałąź z poprawką, when pełny `dotnet test --filter "Category!=Desktop"` biegnie 5 razy z rzędu bez zmiany kodu, then każdy bieg kończy się kodem 0 (wyjątek od reguły „raz”: cel ticketu); plan ma 5 kodów, ścieżki logów, commit i nazwę każdego czerwonego testu.
- Given gałąź z poprawką, when klasa `NativeAppHostTests` i klasa `SupervisorRunTests` biegną osobno po 5 razy, then każdy bieg kończy się kodem 0.
- Given ta sama konfiguracja stresu co przed poprawką (48 biegów klasy, po 4 równolegle), when biegnie na gałęzi z poprawką dla `SupervisorRunTests` i dla `NativeAppHostTests`, then żaden bieg nie ma kodu różnego od 0.
- Given diff gałęzi względem `a9e06fa3263bdf092963fb6c3ec8437329b4a524`, when czytam `git diff --stat`, then zmienione są tylko `ProcessAppHost.cs` (błąd nazwany w planie), `NativeAppHostTests.cs`, `SupervisorRunTests.cs`, `deferred-work.md` i ten plan, a dwa testy ticketu nie mają `Task.Delay` jako synchronizacji.
- Given `deferred-work.md`, when czytam DW-395 i DW-406, then każdy ma ustaloną przyczynę, commit poprawki i `status: done`.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

Po poprawce `TryReportExisting` czyta mapę raz. Sesja, która pojawi się po tym odczycie, może pochodzić tylko z `TryAdopt` sondy; wtedy rejestracja startu w `TryAdopt` przegrywa na `ContainsKey` (339) i fallback raportuje sesję sondy. Sesja zastąpiona albo usunięta między `ContainsKey` a `ReportAdoptedSession` daje `false` i zwykły start, jak dotąd.

```csharp
bool hasSession;
lock (_gate) { hasSession = _sessions.ContainsKey(command.AppId); }
if (hasSession) { return ReportAdoptedSession(command); } // adopted: reported; own, starting, stopping: regular start
```

Dawnej szczeliny nie da się wymusić deterministycznie istniejącymi seamami (między dwoma odczytami nie ma wywołania rigu), a po poprawce jej już nie ma; dowodem są: czytanie diffu, test (b) i stres. Test wyścigu traci `Stop`: sonda, która skończy się po `CommandCompleted(1)`, mogłaby ścigać się ze `Stop` (osobna droga sonda kontra stop), a jedyne czekanie na jej koniec byłoby czekaniem na czas; stop adoptowanej sesji pokrywa test `:478`.

## Verification

**Commands:** (z katalogu worktree; każdy wpis w `## Implementation Notes`: komenda, kod wyjścia, commit, maszyna)
- `dotnet build MediaStation.slnx` -- expected: kod 0, 0 błędów.
- Stres przed poprawką (na `a9e06fa`, informacyjnie): 48 biegów `dotnet test --project tests/MediaStation.Core.Tests --no-build --filter "FullyQualifiedName~SupervisorRunTests&Category!=Desktop"`, po 4 równolegle (12 tur); to samo z `FullyQualifiedName~NativeAppHostTests` -- expected: zapisać liczbę porażek i nazwy testów (DW-406 odtworzono w planie: 2 z 48).
- `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~NativeAppHostTests&Category!=Desktop"`, 5 razy -- expected: kod 0 w każdym.
- `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~SupervisorRunTests&Category!=Desktop"`, 5 razy -- expected: kod 0 w każdym.
- Stres po poprawce, ta sama konfiguracja co przed -- expected: 0 porażek w obu klasach.
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"`, 5 razy z rzędu bez zmiany kodu; całe wyjście biegu k do `%TEMP%\mediastation-briefs\2.12-dev-test-<k>.log` (k = 1..5) -- expected: kod 0 w każdym; czerwony test innego DW nazwać w tabeli z jego DW.
- `git diff --stat a9e06fa3263bdf092963fb6c3ec8437329b4a524` -- expected: tylko pliki z kryterium diffu.

**Live (not-applicable: live checks off):**
- F1 na żywym systemie: sonda adopcji w trakcie startu Plexa albo Moonlight nie zamyka adoptowanego procesu i nie startuje drugiego -- `not-applicable`, powód `live checks off`; pokrywają to testy `NativeAppHostTests` i odbiór epiki na UM760.

## Auto Run Result

Status: ready-for-dev (Plan 2.12, 2026-12-02 (auto), ran on ALDER: COMPUTERNAME ALDER, board B760 Pro RS/D4). Halt po planowaniu, zgodnie z wywołaniem `2.12 full. Halt after planning.`; baza worktree `a9e06fa3263bdf092963fb6c3ec8437329b4a524` sprawdzona (`git merge-base --is-ancestor`, kod 0). Dochodzenie: dwa synchroniczne subagenty (DW-395 i DW-406), wnioski sprawdzone w kodzie. Decyzja (auto): DW-395 to błąd produktu w `ProcessAppHost.TryReportExisting`, ticket dopuszcza taką ocenę; poprawka zawężona do jednego odczytu mapy. `risk` podniesione z `low` do `medium`, bo zmiana dotyka drogi startu `NativeAppHost` i `MoonlightHost`. Planowanie nie uruchamiało pełnego `dotnet test` (brak logów `2.12-plan-test-<k>.log`); reprodukcję DW-406 (2 z 48 biegów `SupervisorRunTests`, 4 równolegle) zrobił subagent bez zapisu logu.
