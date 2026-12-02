---
title: 'DW-395 i DW-406: dwa flaky testy (NativeAppHost, SupervisorRun) nie są czerwone w pełnym biegu'
type: bugfix
ticket: '12'
created: '2026-12-02'
status: built
baseline_revision: '9b1070fae153baf41f146def819bda02684cd0de'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred:
  - summary: >-
      Bliźniaczy MoonlightHostTests.A_probe_racing_a_start_gives_one_session_and_no_process_start ma kształt usunięty z testu Native (Task.Delay(20) i Stop w teście wyścigu).
    evidence: |-
      Istniał przed zmianą; plan zakazuje zmiany MoonlightHostTests.cs; ścieżka sonda kontra Stop zapisana w DW-408.
    location: >-
      tests/MediaStation.Core.Tests/MoonlightHostTests.cs:1632
    severity: low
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

Dev 2.12, 2026-12-02 (auto), ran on ALDER (B760 Pro RS/D4, Windows 11 Home). Baza worktree `a9e06fa3263bdf092963fb6c3ec8437329b4a524` sprawdzona (`git merge-base --is-ancestor`, kod 0). `baseline_revision` = `9b1070fae153baf41f146def819bda02684cd0de`.

**Pliki:**
- `src/MediaStation.App/Hosts/ProcessAppHost.cs` -- `TryReportExisting`: jeden odczyt mapy sesji (`lock { hasSession = ContainsKey }`), gdy sesja jest: `return ReportAdoptedSession(command)`; gdy jej nie ma: `adopt` jak dotąd. Fallback i obsługa wyjątków bez zmian.
- `tests/MediaStation.Core.Tests/NativeAppHostTests.cs` -- test wyścigu bez `Task.Delay` i bez `Stop` (asercje: `Starts` i `PostedCloses` puste, brak `CommandFailed`, jeden `CommandCompleted`, każdy `AppWindowAttached` równy `(AppId, 7001, 700, Adopted: true)`, ich liczba 1..2, `adopted.HasExited` fałsz); nowy test `A_probe_that_adopts_while_a_start_is_searching_gives_the_start_that_session_and_no_process_start` (start trzymany w `ImagePaths`, sonda adoptuje pierwsza, fallback; `Posted == [Attached, Attached, CommandCompleted(1)]`).
- `tests/MediaStation.Core.Tests/SupervisorRunTests.cs` -- `CountingTimeProvider.CreateTimer`: najpierw `base.CreateTimer`, potem licznik (DW-406).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-395 i DW-406: `status: done 2026-12-02` i linia `Update` z przyczyną; nowy DW-408 (sonda kontra `Stop`, decyzja Ticket Leada: poza zakresem). CRLF zachowane.

**Commity:** `424e2e0483e4e8a557c63475f309ee0ae87909c9` (poprawka kodu i testów), `8b545738685a417e55b09eb872f7ebda06833c24` (dwa komentarze po przeglądzie i wpisy DW; zmiana tylko komentarzy w kodzie).

**Decyzje (auto):** Dawnej szczeliny między dwoma odczytami nie da się wymusić istniejącymi seamami, więc nie ma testu, który byłby czerwony na starym kodzie; dowodem są diff, test fallbacku (b) i stres. Nowego seamu w produkcie nie dodano (reguła planu). Stres przed poprawką na `a9e06fa` nie był uruchamiany (punkt informacyjny planu; DW-406 odtworzono już w planowaniu: 2 z 48).

**Dowody.** Komendy z `## Verification`, każda z kodem wyjścia. Zestaw 1 biegł na `424e2e0` (logi zestawu 1 zostały nadpisane zestawem 2; wyniki poniżej z zapisu sesji). Zestaw 2 biegł na `8b54573` (zmiana tylko komentarzy w kodzie i wpisy DW).

| Komenda | Zestaw 1 (`424e2e0`) | Zestaw 2 (`8b54573`) |
|---|---|---|
| `dotnet build MediaStation.slnx` | kod 0, 0 błędów | kod 0, 0 błędów (`/tmp/mediastation-briefs/2.12-dev-build.log`) |
| `NativeAppHostTests` osobno, 5 biegów (`--project tests/MediaStation.Core.Tests --no-build --filter "FullyQualifiedName~NativeAppHostTests&Category!=Desktop"`) | 5 z 5 kod 0 (45 testów) | 5 z 5 kod 0 |
| `SupervisorRunTests` osobno, 5 biegów | 5 z 5 kod 0 | 5 z 5 kod 0 |
| `MoonlightHostTests` osobno, 5 biegów (bliźniak DW-395, dowód dodatkowy) | nie uruchamiano | 5 z 5 kod 0 |
| Stres po poprawce, 48 biegów klasy po 4 równolegle (12 tur), `SupervisorRunTests` | 0 porażek z 48 | 0 porażek z 48 |
| Stres po poprawce, 48 biegów klasy po 4 równolegle, `NativeAppHostTests` | 0 porażek z 48 | 0 porażek z 48 |
| `dotnet test MediaStation.slnx --filter "Category!=Desktop"`, 5 pełnych biegów (5805 testów) | kody 0, 0, 0, 0, 0 | kody 0, 0, **2**, 0, 0 |

Logi zestawu 2: `/tmp/mediastation-briefs/2.12-dev-test-<k>.log` (k = 1..5), biegi klas `2.12-dev-class-<klasa>-<k>.log`, stres `2.12-dev-stress-<klasa>-<n>.log`, zbiorczy wynik `2.12-dev-verify2.out`.

**Czerwony test w zestawie 2, bieg 3 (kod 2, 1 z 5805):** `MoonlightHostTests.The_answer_of_the_host_kills_quit_at_once_and_a_client_that_waited_for_it_ends_the_stop_at_the_quit_stage` (`MoonlightHostTests.cs:781`, `Assert.All` 10 z 10: oczekiwany czas `12:00:00.0`, jest `12:00:00.1`). To jest **DW-405** (inny ticket epiki, `story-dw-405-test-odpowiedzi-hosta-quit-nie-jest-czerwony-w-penym`), nie DW-395 ani DW-406; ticket 2.12 go nie dotyka. Log biegu 3: `/tmp/mediastation-briefs/2.12-dev-test-3.log`. Weryfikacja (1) wprost („zielony 5 razy z rzędu”) jest więc spełniona na `424e2e0` (zestaw 1) i niespełniona na `8b54573` (4 z 5) z powodu DW-405; reguła weryfikacji każe nazwać czerwony test innego DW z jego DW, co zrobiono. Dwa testy ticketu nie padły w żadnym z 10 pełnych biegów.

**Punkty żywe (not-applicable: live checks off):** F1 na żywym systemie -- `not-applicable`, powód `live checks off`.

**Audyt macierzy I/O:** wiersze 1 i 2 (sonda pierwsza, sonda w szczelinie): `A_probe_racing_a_start_...` (50 rund) i `Probe_adopts_...`; wiersz 3 (start pierwszy, sonda w trakcie szukania): nowy test `A_probe_that_adopts_while_a_start_is_searching_...` oraz `A_start_that_adopts_while_a_probe_is_still_searching_...`; wiersze 4 i 5 (sesja własna/startująca, adoptowana bez okna): bez zmiany zachowania, pokrywają istniejące testy (`Probe_of_a_live_own_session_reports_its_window_again_...`, `Probe_is_silent_when_the_matching_process_has_no_window_...`); wiersz 6 (backoff): `SupervisorRunTests` (w tym test DW-406). Każdy z tych testów biegł i przeszedł w pełnych biegach.

## Plan Change Log

## Review Triage Log

### 2026-12-02 -- Review pass
- verdicts: 15 findings -- high 0, medium 0, low 10, false 4, maybe-false 1
- findings:
  - `low` `patch` Blind: komentarz „One read of the session map” przecenia poprawkę, bo `ReportAdoptedSession` czyta mapę jeszcze raz -- prawda co do komentarza; drugi odczyt po `hasSession == true` kończy się `false` i zwykłym startem jak dotąd (Design Notes). Poprawiono komentarz w `ProcessAppHost.cs` (jeden odczyt rozstrzyga, czy sesja jest; późniejszą sesję sondy łapie fallback), `8b54573`.
  - `low` `reject` Blind: brak deterministycznego testu dla naprawionej ścieżki -- między dwoma starymi odczytami nie ma wywołania rigu, więc test wymagałby seamu w produkcie (zakaz planu); pokrywają diff, test fallbacku (b) i stres 0 z 48; poprawka byłaby większa niż korekta.
  - `low` `reject` Blind: test wyścigu traci `Stop`, a praca w tle może przeżyć asercje -- stop adoptowanej sesji pokrywa `An_adopted_session_stops_like_a_started_one`; każdy `Rig` jest lokalny dla rundy, więc nic nie przecieka między rundami; droga sonda kontra stop jest w DW-408.
  - `false` `reject` Blind: Moonlight bez dowodu -- `MoonlightHostTests` 5 z 5 osobno i w 5 pełnych biegach (poza DW-405, bieg 3) kod 0.
  - `false` `reject` Blind: `CountingTimeProvider` nieudowodniony -- ten sam zestaw biegów `SupervisorRunTests` (5 z 5, stres 0 z 48, 10 pełnych biegów) przechodzi; `base.CreateTimer` nie rzuca w `FakeTimeProvider`.
  - `false` `reject` Blind: szczegóły wpisów DW (hash, `closed_by`, `(auto)` w DW-408) -- hash `424e2e0` istnieje; konwencja DW-348 nie ma `closed_by`; `origin` DW-408 ma datę i `(auto)`.
  - `low` `patch` Edge: ta sama przyczyna co pierwszy wiersz (twierdzenie „one read”) -- naprawione tym samym komentarzem.
  - `maybe-false` `reject` Edge: dwa równoległe `StartApp` tej samej aplikacji zamykają sesje nawzajem -- istniało przed zmianą (zwykły start zamyka sesję własną), zmiana tego nie dotyka; do rozstrzygnięcia trzeba by sprawdzić, czy pętla orkiestratora serializuje polecenia; gdyby prawda, `low`.
  - `low` `reject` Edge: 50 zadań `WatchExit` czeka na wyjście procesu atrapy -- zadania należą do lokalnego `Rig` i znikają z nim; brak szkody w teście.
  - `low` `reject` Edge: usunięto sprawdzenie `Stop`/`ProcessExited` po wyścigu -- pokrywa je test `:478`; droga sonda kontra stop to DW-408.
  - `low` `patch` Edge: komentarz testu (b) opisuje inną kolejność niż kod -- prawda; przepisano na „start trzymany w ImagePaths, sonda adoptuje pierwsza, rejestracja startu przegrywa”, `8b54573`.
  - `low` `reject` Verification gap: brak testu, który byłby czerwony na starym kodzie -- jak drugi wiersz; seam w produkcie zakazany planem, szczelina niewymuszalna.
  - `low` `defer` Verification gap (inne): bliźniaczy `MoonlightHostTests.A_probe_racing_a_start_...` ma kształt usunięty z testu Native (`Task.Delay(20)`, `Stop`) -- istniał przed zmianą, plan zakazuje zmiany `MoonlightHostTests.cs`; dopisano do DW-408 i do `deferred`.
  - `false` `reject` Intent: zmiana `src/` poza „tylko testy” -- ticket i Requirements (4) dopuszczają ją, gdy plan nazwał błąd w produkcji; plan go nazwał (Intent, DW-395).
  - `low` `reject` Intent: nowy DW-408 i dowód Moonlight poza listą wpisów -- DW-408 to zapis zakresu, o który prosił Ticket Lead; nie zmienia kodu.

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

Status: built (Dev 2.12, 2026-12-02 (auto), ran on ALDER: B760 Pro RS/D4). Zastępuje wpis „ready-for-dev” z planowania.

**Zmiana:** DW-395 to błąd produktu (`ProcessAppHost.TryReportExisting` czytał mapę sesji dwa razy); poprawka to jeden odczyt, wspólna dla `NativeAppHost` i `MoonlightHost`. DW-406 to wyścig w pomocniku testu (licznik timerów przed rejestracją timera); poprawka tylko w teście. Oba wpisy DW zamknięte z przyczyną i commitem.

**Pliki:** `src/MediaStation.App/Hosts/ProcessAppHost.cs` (jeden odczyt mapy), `tests/MediaStation.Core.Tests/NativeAppHostTests.cs` (test wyścigu bez czasu, nowy test fallbacku), `tests/MediaStation.Core.Tests/SupervisorRunTests.cs` (kolejność w `CreateTimer`), `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (DW-395, DW-406 done; nowy DW-408), ten plan.

**Przegląd (4 soczewki, 15 ustaleń):** patch: 3 (dwa komentarze w kodzie, wszystkie `low`); odroczone: 1 (bliźniak Moonlight, w DW-408 i w `deferred`); odrzucone: 11 z powodami w `## Review Triage Log`. Zalecany kolejny przegląd: `false` (brak patcha `high` ani dwóch `medium`).

**Weryfikacja:** tabela w `## Implementation Notes`. Zestaw 1 (`424e2e0`): 5 z 5 pełnych biegów kod 0. Zestaw 2 (`8b54573`): 4 z 5 pełnych biegów kod 0, bieg 3 czerwony na `MoonlightHostTests.The_answer_of_the_host_kills_quit_at_once_...` (DW-405, inny ticket, 1 z 5805). Oba testy ticketu zielone w 10 z 10 pełnych biegów, 10 z 10 biegów klas, stres 0 z 96 na klasę. Punkty żywe: `not-applicable`, powód `live checks off`.

**Ryzyka resztkowe:** (1) Poprawka bazy nie ma testu czerwonego na starym kodzie (szczelina niewymuszalna bez seamu); dowodem są diff, test fallbacku i stres. (2) Droga sonda kontra `Stop` i bliźniaczy test Moonlight: DW-408. (3) Weryfikacja (1) wprost („5 razy z rzędu”) nie jest spełniona na ostatnim commicie przez DW-405; ten test czeka na własny ticket epiki.
