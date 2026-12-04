---
title: 'Testy MoonlightHostTests bywają czerwone na runnerze CI: Rig.AdvanceUntil ma 10 s deadline zegarowy (DW-420)'
type: bugfix
ticket: 32
created: '2026-12-04'
status: ready-for-dev
baseline_revision: '53068e122dfe2cf5de5408a9c0561f94457dd9c4'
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

**Problem:** `MoonlightHostTests.Rig.AdvanceUntil` przesuwa sztuczny zegar o 100 ms na krok, czeka `Task.Delay(2)` po każdym kroku i kończy test przez `Assert.Fail`, gdy minie 10 s czasu zegarowego (`Wait`). Na Windows krok trwa około 15,6 ms (rozdzielczość timera), więc 40 s czasu testowego to około 6,4 s zegarowo: na wolnym runnerze CI limit 10 s mija przed warunkiem i dwa testy są czerwone (CI run 47373998021, commit `0775b4157f0b14b1f5088de8ee7b295b7246d2d0`).

**Approach:** Pomocnik `Rig.AdvanceUntil` ogranicza pętlę czasem testowym (sztuczny zegar), nie zegarowym; `AdvanceFor` przekazuje swój odcinek jako limit. Nowy seam `Rig.WallClock` (źródło czasu rzeczywistego dla `WaitLog`, `WaitPosted`, `WaitCompleted`) pozwala dowieść poprawki testem z atrapą wolnej maszyny. Siedem testów z asercją górnej granicy czasu od `Stop` dostaje `WaitLog("moonlightQuit")` przed przesunięciem zegara (kształt DW-405).

## Boundaries & Constraints

**Always:** Zmiany tylko w `tests/MediaStation.Core.Tests/MoonlightHostTests.cs` (klasa `MoonlightHostTests` i jej `Rig`) oraz w plikach ticketu i we wpisach `deferred-work.md` (DW-420, nowe `DW-NEW-backlog-32-<k>`). Krok pętli zostaje: `Time.Advance(100 ms)`, potem `await Task.Delay(2, Ct)`. Pętla ma gwarantowany koniec: limit czasu testowego. Komunikat porażki podaje limit czasu testowego i listę faktów (`Posted`). `dotnet test` tylko z `--filter "Category!=Desktop"`.

**Never:** Zmiana w `src/`. Zmiana w innych klasach testów (także w ich własnych pomocnikach `AdvanceUntil`: `MoonlightQuitLoopTests`, `MoonlightFailedStartLoopTests`, `MoonlightAppModeLoopTests`, `NativeAppHostTests`, `BrowserHostTests.*`; to idzie do `DW-NEW-backlog-32-1`). Luzowanie asercji czasu albo zmiana ich granic. Dłuższy `Wait` jako poprawka. Zmiana `.nimbalyst/trackers/*` albo innych plików `_bmad-output/backlog/`. Uruchomienie aplikacji, Edge, sprawdzenia `tools/check-*` (poza `-SelfTest` w bramce) albo testów `Category=Desktop`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Wolna maszyna | `AdvanceFor(15 s)` i `WallClock` atrapy, który rośnie o 1 s przy każdym odczycie | sztuczny zegar przesuwa się o dokładnie 15 s, test zielony | brak błędu |
| Warunek nigdy nie zachodzi | `AdvanceUntil(() => false, 1 s)` | porażka asercji (`Assert.Fail`) po dokładnie 1 s czasu testowego (10 kroków), bez wiszenia | komunikat z limitem i faktami |
| Długi odcinek | test „root survives the kill” (40 s testowych) pod obciążeniem CPU | zielony | brak błędu |
| Domyślny limit | `AdvanceUntil(done)` bez limitu | limit `AdvanceLimit` = 2 min czasu testowego (3 × `MoonlightHost.StopBudget`) | porażka asercji po 2 min czasu testowego |

</intent-contract>

## Code Map

- `tests/MediaStation.Core.Tests/MoonlightHostTests.cs:31` -- `Wait` = 10 s; zostaje dla czekań zegarowych (`WaitLog`, `WaitPosted`, `WaitCompleted`, pętla w teście przy linii 1361).
- `tests/MediaStation.Core.Tests/MoonlightHostTests.cs:2449-2504` -- `WaitLog`, `WaitPosted`, `WaitCompleted`: deadline `DateTime.UtcNow + Wait`; zmieniają tylko źródło czasu na `WallClock()`.
- `tests/MediaStation.Core.Tests/MoonlightHostTests.cs:2506-2527` -- `AdvanceUntil` (deadline zegarowy, linia 2509-2515) i `AdvanceFor` (woła `AdvanceUntil`). Tu jest przyczyna.
- `tests/MediaStation.Core.Tests/MoonlightHostTests.cs:2238` -- `Rig.Time` (`FakeTimeProvider`); `Rig` jest `internal sealed` i dzielą go `MoonlightQuitLoopTests`, `MoonlightFailedStartLoopTests`, `MoonlightAppModeLoopTests` (tylko konstruktor i świat, ich własne `AdvanceUntil` są osobne) oraz `HostSessionRaceTests` (woła `Rig.AdvanceUntil` w liniach 230, 279; zyskuje bez zmiany).
- `tests/MediaStation.Core.Tests/MoonlightHostTests.cs:1274-1276` -- wzór `WaitLog("moonlightQuit")` z komentarzem (commit `2e3024da0b14256c6a72c1a2c7ef7078ecbfd684`, DW-405); kopiuj ten komentarz.
- `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs:701` -- wpis `moonlightQuit` powstaje tylko, gdy `quit` wystartował (nie przy `QuitThrows`, `QuitReturnsNull`, trybie aplikacji ani `Stop` w oczekiwaniu na okno). Tylko do odczytu.
- `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs:56-68` -- `QuitTimeout` 30 s, `StopBudget` 40 s. Tylko do odczytu.
- 22 miejsca kształtu DW-420 (komenda `rg` z DW-420, linie wywołań `Advance*` na bazie): 221, 910, 969, 989, 1018, 1041, 1094, 1130, 1155, 1190, 1215, 1248, 1311, 1337, 1356, 1396, 1424, 1440, 1463, 1496, 1515, 1580. Wszystkie wołają `Rig.AdvanceUntil` lub `Rig.AdvanceFor`, więc poprawka pomocnika obejmuje je wszystkie.
- `WaitLog("moonlightQuit")` dostaje 7 testów (start `quit` i asercja górnej granicy czasu od `stoppedAt` albo stan w trakcie stopu, który psuje spóźniony start `quit`): `A_client_that_ends_after_two_seconds_closes_the_stop_after_two_seconds_without_waiting_for_the_limit` (968), `A_client_that_ignores_quit_gets_wm_close_after_the_thirty_second_limit` (988), `A_client_that_ignores_quit_and_wm_close_is_killed_after_thirty_five_seconds` (1017), `A_client_that_stays_after_its_window_is_gone_is_killed_after_the_settle_time_and_the_stop_is_the_quit_stage` (1214), `After_the_answer_a_client_that_stays_with_its_window_is_closed_by_wm_close_at_the_limit` (1310), `A_window_that_goes_just_before_the_limit_ends_the_stop_at_the_quit_stage_inside_the_stop_budget` (1336), `An_answer_during_the_settle_time_kills_quit_once_and_the_root_still_ends_at_the_settle_time` (1395).
- Pozostałe 15 miejsc bez `WaitLog`, powód: brak `quit` (221 tryb aplikacji, 910 `Stop` w oczekiwaniu na okno, 1094 i 1440 `quit` nie startuje), brak asercji czasu (1130, 1155, 1190, 1248, 1463, 1515, 1580), tylko dolna granica lub stan, który spóźnienie hosta tylko wzmacnia (1041, 1356, 1424, 1496).

## Tasks & Acceptance

**Execution:**
- [ ] `tests/MediaStation.Core.Tests/MoonlightHostTests.cs` -- Krok A (stan „przed”, na bazie): dodaj do `Rig` właściwość `public Func<DateTime> WallClock { get; set; } = () => DateTime.UtcNow;` z komentarzem XML (źródło czasu rzeczywistego dla limitów zegarowych `Rig`); w `WaitLog`, `WaitPosted`, `WaitCompleted` i `AdvanceUntil` zamień `DateTime.UtcNow` na `WallClock()`. Dodaj test `AdvanceFor_moves_the_fake_clock_whatever_the_speed_of_the_machine`: atrapa `WallClock` rośnie o 1 s przy każdym odczycie, `await rig.AdvanceFor(TimeSpan.FromSeconds(15))`, `Assert.Equal(TimeSpan.FromSeconds(15), rig.Time.GetUtcNow() - start)`. Uruchom ten jeden test: ma paść na `Assert.Fail` („The condition did not hold”), nie na kompilacji. Zapisz wynik -- dowód czerwieni AC3 na kodzie sprzed poprawki.
- [ ] `tests/MediaStation.Core.Tests/MoonlightHostTests.cs` -- Krok B (poprawka): `AdvanceUntil(Func<bool> done, TimeSpan? limit = null)` liczy limit od `Time.GetUtcNow()` (domyślnie stała `AdvanceLimit` = 2 min z komentarzem: 3 × `MoonlightHost.StopBudget`), sprawdza `done()` przed limitem i nie czyta `WallClock`; porażka przez `Assert.Fail` z limitem i faktami. `AdvanceFor(span)` przekazuje `span` jako limit. Zaktualizuj komentarze XML obu metod. -- usuwa zależność od szybkości maszyny we wszystkich 22 miejscach DW-420.
- [ ] `tests/MediaStation.Core.Tests/MoonlightHostTests.cs` -- Dodaj test `AdvanceUntil_fails_with_an_assertion_after_its_fake_time_limit`: `AdvanceUntil(() => false, TimeSpan.FromSeconds(1))` rzuca wyjątek `Assert.Fail` (xUnit v3: `Xunit.Sdk.FailException`, sprawdź typ), a sztuczny zegar przesunął się o dokładnie 1 s. -- przypina gwarantowany koniec pętli.
- [ ] `tests/MediaStation.Core.Tests/MoonlightHostTests.cs` -- W 7 testach z Code Map wstaw `await rig.WaitLog("moonlightQuit");` zaraz po `rig.Port.Stop(...)`, z komentarzem jak w linii 1275 (DW-405, DW-420). Asercje bez zmian. -- kształt DW-405/DW-414.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-420: dopisz linię `Update`, jak przy DW-414 (data, `(auto)`, `Dev backlog-32`, nazwa maszyny z komendy w AGENTS.md „Current machine”), z przyczyną, commitem i dowodem; `status: done`. Dodaj wpis `DW-NEW-backlog-32-1`: ten sam limit zegarowy przy przesuwaniu sztucznego zegara w osobnych pomocnikach `MoonlightQuitLoopTests`, `MoonlightFailedStartLoopTests`, `MoonlightAppModeLoopTests` (`Fixture.AdvanceUntil`, 20 s, `Thread.Sleep(5)`), `NativeAppHostTests`, `NativeAppLoopTests` i `BrowserHostTests.*` (lista z `rg` w Design Notes), severity low, poza zakresem AC4. -- AC6.

**Acceptance Criteria:**
- Given test `AdvanceFor_moves_the_fake_clock_whatever_the_speed_of_the_machine` z kroku A, when biegnie na kodzie sprzed kroku B, then pada na asercji „The condition did not hold”, a po kroku B przechodzi.
- Given cała klasa `MoonlightHostTests` po poprawce, when biegnie raz bez obciążenia i 3 razy przy N procesach `while ($true) { }` (N = liczba rdzeni logicznych), then każdy bieg ma kod 0 i 0 porażek.
- Given poprawiony `Rig`, when czytamy `AdvanceUntil`, `AdvanceFor` i ich wywołania w klasie, then żaden warunek końca pętli przesuwania zegara nie zależy od limitu zegarowego, a 22 miejsca DW-420 wołają poprawiony pomocnik.
- Given diff ticketu względem `53068e122dfe2cf5de5408a9c0561f94457dd9c4`, when `git diff --stat` biegnie, then zmienione są tylko `tests/MediaStation.Core.Tests/MoonlightHostTests.cs`, `deferred-work.md` i pliki tego ticketu (plan); nic w `src/`.
- Given gałąź ticketu, when `pwsh -NoProfile -File tools/run-gates.ps1 -Ref backlog-32` biegnie raz, then wynik to `GATE PASS`.
- Given `deferred-work.md`, when ticket jest gotowy, then DW-420 ma `status: done` z datą, a nowy wpis ma znacznik `DW-NEW-backlog-32-1`.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

Pomiar przed zmianą (ran on ALDER: host `ALDER`, płyta `B760 Pro RS/D4`, Windows 11 Home, 20 rdzeni logicznych; baza `53068e122dfe2cf5de5408a9c0561f94457dd9c4`):
- Bieg 1: `dotnet test tests/MediaStation.Core.Tests --filter "(…|…)&Category!=Desktop"` -- kod 5, zero testów (filtr z nawiasami nie działa z Microsoft.Testing.Platform); log `%TEMP%\mediastation-briefs\backlog-32-plan-test-1.log`. Brak czerwonych testów.
- Bieg 2: `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~MoonlightHostTests&Category!=Desktop" --report-xunit-trx` -- kod 0, 125 z 125 zielonych, 1 min 38 s; log `%TEMP%\mediastation-briefs\backlog-32-plan-test-2.log`. Brak czerwonych testów. Czas z TRX: `A_root_that_survives_the_kill_logs_a_warning_after_forty_seconds` 6,39 s (40 s testowych, około 400 kroków, ok. 16 ms na krok), `A_stream_window_that_cannot_be_picked_is_classified_as_a_window_attach_failure` 3,26 s (20 s okna, około 200 kroków). To potwierdza hipotezę: czas zegarowy rośnie liniowo z liczbą kroków, a limit 10 s daje zapas tylko 1,6× dla testu 40 s. Runner CI wolniejszy o ten współczynnik daje porażkę.
- Bieg 3: 3 najdłuższe testy (`--filter-method`, `--no-build`) przy 20 procesach `while ($true) { }` -- kod 0, 3 z 3 zielone, 16,8 s; log `%TEMP%\mediastation-briefs\backlog-32-plan-test-3.log`. Brak czerwonych testów. ALDER jest za szybki, aby obciążenie odtworzyło czerwień; dlatego dowód „przed” daje atrapa `WallClock` (krok A), nie obciążenie (AC3 ticketu, dowód zastępczy).

AC7 ticketu („poprawka nie jest potrzebna”) nie dotyczy: pomiar pokazuje zapas tylko 1,6× na ALDER, a CI ma dowód czerwieni.

Dlaczego czas testowy, nie dłuższy `Wait`: dłuższy limit zegarowy tylko przesuwa próg. Limit czasu testowego jest deterministyczny i nadal gwarantuje koniec: maks. 1200 kroków przy domyślnym limicie. `done()` jest sprawdzany przed limitem, więc `AdvanceFor(span)` z limitem `span` kończy się dokładnie na `span`.

Dlaczego `WaitLog("moonlightQuit")` tylko w 7 testach: `Stop` biegnie w `Task.Run`; gdy pętla przesunie zegar, zanim host odczyta czas startu `quit`, czas od `stoppedAt` rośnie o 100 ms na krok (DW-405). To psuje tylko górną granicę czasu albo stan w trakcie stopu zależny od startu `quit`. Dolnej granicy nie psuje. Wpis `moonlightQuit` istnieje tylko, gdy `quit` startuje.

Komenda do `DW-NEW-backlog-32-1`: `rg -l -U 'deadline[^\n]*\n(?:[^\n]*\n){0,8}?[^\n]*Time\.Advance\(' tests/MediaStation.Core.Tests tests/MediaStation.App.Tests` (na bazie: `BrowserHostTests.Cdp.cs`, `.DocumentReload.cs`, `.ForeignDocument.cs`, `.Reconnect.cs`, `.Smoke.cs`, `.Transport.cs`, `MoonlightAppModeLoopTests.cs`, `MoonlightFailedStartLoopTests.cs`, `MoonlightHostTests.cs`, `MoonlightQuitLoopTests.cs`, `NativeAppHostTests.cs`, `NativeAppLoopTests.cs`).

Decyzje:
- Decision: seam `Rig.WallClock` jako „minimalny zalążek” stanu „przed” (AC3, `verify` ticketu); zostaje w kodzie, bo używają go `WaitLog`, `WaitPosted`, `WaitCompleted` (2026-12-04 (auto)).
- Decision: zmiany w `deferred-work.md` (zamknięcie DW-420, wpis `DW-NEW-backlog-32-1`) są w zakresie, bo wymaga ich AC6 ticketu i brief (znacznik `DW-NEW-backlog-32-<k>`) (2026-12-04 (auto)).
- Decision: pełny bieg `dotnet test --filter "Category!=Desktop"` to krok `dotnet-test` bramki (ta sama komenda, liczby z TRX); osobnego pełnego biegu nie ma, bo AGENTS.md każe uruchomić go raz (2026-12-04 (auto)).
- Decision: `-Ref backlog-32` dla bramki; jeśli folder `backlog-32-gate` bez znacznika istnieje, `FAIL gate-logdir` to could-not-run (DW-421): użyj `-Ref backlog-32-b` (2026-12-04 (auto)).
- Decision: pomocniki `AdvanceUntil` innych klas zostają (AC4 ticketu); idą do `DW-NEW-backlog-32-1` (2026-12-04 (auto)).

## Verification

**Commands:**
- Krok A: `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~AdvanceFor_moves_the_fake_clock_whatever_the_speed_of_the_machine&Category!=Desktop"` -- expected: kod różny od 0, 1 porażka na „The condition did not hold”.
- Po kroku B: to samo dla obu nowych testów -- expected: kod 0, 2 z 2 zielone.
- `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~MoonlightHostTests&Category!=Desktop"` raz bez obciążenia -- expected: kod 0, 0 porażek.
- Ta sama komenda 3 razy przy N = `[Environment]::ProcessorCount` procesach `pwsh -NoProfile -Command 'while ($true) { }'` (zatrzymaj je w `finally`) -- expected: każdy bieg kod 0, 0 porażek.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref backlog-32` raz -- expected: `GATE PASS`, linia `DOTNET` z `failed=0 skipped=0`.
- `git diff --stat 53068e122dfe2cf5de5408a9c0561f94457dd9c4 -- src` -- expected: pusto.
- Każdy bieg: cały wynik do `%TEMP%\mediastation-briefs\backlog-32-dev-test-<k>.log`; w planie komenda, kod wyjścia, commit, ścieżka logu i nazwa każdego czerwonego testu.

**Manual checks (if no CLI):**
- `AdvanceUntil` i `AdvanceFor` nie czytają `WallClock` ani `DateTime.UtcNow`.

**Live (not-applicable: live checks off):**
- Bieg na runnerze CI (`ci.yml`, job `gate`) -- `not-applicable`, powód `live checks off`; potwierdza go bramka CI po merge, nie ta sesja.
- Sprawdzenie na UM760 -- `not-applicable`, powód `live checks off` (sam test, bez sprzętu).

## Auto Run Result

Status: ready-for-dev (halt po planowaniu, zgodnie z wywołaniem `32 full. Halt after planning.`). Plan, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `53068e122dfe2cf5de5408a9c0561f94457dd9c4`. Kod bez zmian; trzy biegi pomiarowe w Design Notes, bez czerwonych testów.
