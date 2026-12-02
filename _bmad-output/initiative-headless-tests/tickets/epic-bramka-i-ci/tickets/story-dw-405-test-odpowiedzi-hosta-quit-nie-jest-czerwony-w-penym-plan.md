---
title: 'DW-405: test odpowiedzi hosta (quit) nie jest czerwony w pełnym biegu'
type: bugfix
ticket: '11'
created: '2026-12-02'
status: built
baseline_revision: '9072cdf916dadbdafd13185a2971a71dcb976ea5'
route: full
route_source: pinned
risk: low
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad/custom/languages.toml'
warnings: []
deferred:
  - summary: >-
      `MoonlightHostTests.A_probe_racing_a_start_gives_one_session_and_no_process_start` bywa czerwony w pełnym biegu klasy; nie ma własnego wpisu DW (DW-395 opisuje wersję w `NativeAppHostTests`).
    evidence: |-
      Bieg 3 z 5 osobnych biegów `MoonlightHostTests` (ten sam commit `2e3024d`, bez zmiany kodu): kod 2, 1 porażka z 97, "The start did not complete." w `MoonlightHostTests.cs:1647` po 15 s. Log: `%TEMP%\mediastation-briefs\2.11-dev-moonlight-3.log`. Blokuje kryterium 2 ticketu 2.11 (5 z 5 zielonych biegów klasy).
    location: >-
      tests/MediaStation.Core.Tests/MoonlightHostTests.cs:1647
    severity: medium
---

<intent-contract>

## Intent

**Problem:** `MoonlightHostTests.The_answer_of_the_host_kills_quit_at_once_and_a_client_that_waited_for_it_ends_the_stop_at_the_quit_stage` jest czasem czerwony w pełnym `dotnet test`: `Assert.All` w `MoonlightHostTests.cs:781` oczekuje `12:00:00.0` (`stoppedAt`), a dostaje `12:00:00.1`. Ustalona przyczyna (plan, ALDER): `Port.Stop` uruchamia zatrzymanie przez `Task.Run` (`ProcessAppHost.cs:122`), a test od razu woła `AdvanceUntil`, który przesuwa zegar testowy o 100 ms przed pierwszym sprawdzeniem warunku. Gdy pula wątków jest zajęta (pełny bieg), wątek hosta czyta `_time.GetUtcNow()` (`MoonlightHost.cs:347`, `quitStartedAt`) dopiero po tym przesunięciu. To wyścig testu, nie produkcji: host podaje każdemu odczytowi logu `quit` ten sam czas własnego startu `quit`, a to jest kontrakt.

**Approach:** Test czeka (czasem rzeczywistym, bez ruchu zegara testowego) na wpis `moonlightQuit` przez istniejący `rig.WaitLog`, zanim woła `AdvanceUntil`. Host pisze ten wpis po odczycie `quitStartedAt` i po starcie `quit`, więc odczyt jest zawsze równy `stoppedAt`. Asercje testu zostają bez zmian. Zmiana tylko w teście.

## Boundaries & Constraints

**Always:**
- Kod zmienia się tylko w `tests/MediaStation.Core.Tests/MoonlightHostTests.cs`, w jednym teście (linie 753-789).
- Czekanie używa istniejącego `Rig.WaitLog(string)` (limit `Wait`, komunikat `No log entry …`), nie nowej pętli.
- Asercja `Assert.All(reads, since => Assert.Equal(stoppedAt, since))` i pozostałe asercje testu zostają bez zmian.
- Wpis DW-405 w `_bmad-output/initiative-mediastation-mvp/deferred-work.md` dostaje przyczynę i poprawkę wg konwencji pliku (patrz Tasks). Plik ma końce linii CRLF i musi je zachować (commit `d417dbc`).
- Test zostaje bez cechy `Desktop`.
- Commit po ścieżce, nigdy `git add -A`. Komunikat commitu po angielsku; komentarz w kodzie po angielsku.

**Never:**
- Nie zmienia `src/` (`MoonlightHost.cs`, `ProcessAppHost.cs`): wyścigu w produkcji nie ma.
- Nie zmienia klasy `Rig` ani innych testów klasy (te same wzorce `stoppedAt` w innych testach mają tolerancję, np. `elapsed < 4.6 s`, i nie są w zakresie DW-405).
- Nie poluzowuje asercji (np. tolerancja 100 ms) i nie zastępuje czekania `Task.Delay`.
- Nie uruchamia aplikacji, Edge ani `tools/check-*` (live checks off); nie uruchamia testów `Category=Desktop`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Wolna pula wątków | `Stop` zaczyna się od razu | Wpis `moonlightQuit` jest; każdy `since` = `stoppedAt` | No error expected |
| Zajęta pula wątków (pełny bieg) | `StopCoreAsync` startuje z opóźnieniem | Test czeka na `moonlightQuit` bez ruchu zegara; każdy `since` = `stoppedAt` | No error expected |
| Host nie startuje `quit` | Regresja w produkcji | Test czerwony po `Wait` z komunikatem `No log entry moonlightQuit.` | `Assert.Fail` w `WaitLog` |

</intent-contract>

## Code Map

- `tests/MediaStation.Core.Tests/MoonlightHostTests.cs:751-789` -- test DW-405: `stoppedAt` (763), `rig.Port.Stop` (765), `AdvanceUntil` (766), `Assert.All` na `QuitLogReads` (779-781). Tu, między 765 a 766, dochodzi `await rig.WaitLog("moonlightQuit");` z krótkim komentarzem.
- `tests/MediaStation.Core.Tests/MoonlightHostTests.cs:1908-1920` -- `Rig.WaitLog`: czeka czasem rzeczywistym (`Task.Delay(5)`), nie rusza `Time`. Do użycia, bez zmian.
- `tests/MediaStation.Core.Tests/MoonlightHostTests.cs:1936-1950` -- `Rig.AdvanceUntil`: `Time.Advance(100 ms)` przed pierwszym `Task.Delay`, gdy warunek jeszcze nie jest spełniony. Źródło przesunięcia o 0,1 s. Bez zmian.
- `tests/MediaStation.Core.Tests/MoonlightHostTests.cs:2017-2041, 2099-2119` -- seamy `StartQuit` i `QuitLog` rigu (`_quitLogSince`). Tylko do odczytu.
- `src/MediaStation.App/Hosts/ProcessAppHost.cs:116-128` -- `Stop`: `Task.Run(() => StopCoreAsync(command))`. Tylko do odczytu.
- `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs:347-376, 510-538` -- `quitStartedAt = _time.GetUtcNow()` przed `StartQuit`; `StartQuit` pisze `moonlightQuit` po `_startProcess`; każdy odczyt logu dostaje `quitStartedAt`. Tylko do odczytu.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:4414-4422` -- wpis DW-405 (`status: open`). Wzór zamknięcia: DW-348 linie 3843 (`status: done 2026-12-02`) i 3847 (`Update 2026-12-02 (auto), Ticket lead 2.3 (epic-bramka-i-ci), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): zamknięte. Przyczyna ustalona: … Poprawka (tylko test, <sha>): … Dowód: …`).

## Tasks & Acceptance

**Execution:**
- [ ] `tests/MediaStation.Core.Tests/MoonlightHostTests.cs` -- w teście `The_answer_of_the_host_kills_quit_at_once_…` po `rig.Port.Stop(new StopApp(2, AppId));` dodaj `await rig.WaitLog("moonlightQuit");` z komentarzem po angielsku (np. „Stop runs on the thread pool: wait until the host has read its clock and started quit before the fake clock moves (DW-405).”) -- usuwa wyścig `Task.Run` z pierwszym `Time.Advance`.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- wpis DW-405: dopisz linię `Update 2026-12-02 (auto), Dev 2.11 (epic-bramka-i-ci), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): …` z przyczyną (wyścig `Task.Run` w `ProcessAppHost.Stop` z pierwszym `Time.Advance` w `AdvanceUntil`; nie produkcja), poprawką (sha commitu testu) i dowodem (biegi z Verification). Gdy kryterium 1 i 2 są spełnione: `status: done 2026-12-02` i słowo `zamknięte.` jak w DW-348; inaczej `status` zostaje `open`, a linia zapisuje przyczynę i wynik. Zachowaj CRLF. Nie zmieniaj innych wpisów -- ticket zapisuje przyczynę w rejestrze (verify 5).

**Acceptance Criteria:**
- Given gałąź z poprawką, when pełny `dotnet test --filter "Category!=Desktop"` biegnie 5 razy z rzędu bez zmiany kodu między biegami, then żaden bieg nie jest czerwony przez `MoonlightHostTests`; każdy bieg z kodem różnym od 0 ma w planie nazwę każdego czerwonego testu, a każdy z nich to DW-395 (`NativeAppHostTests…probe…`), DW-406 (`SupervisorRunTests…`) albo inny nazwany flaky test z wpisem DW. Plan ma 5 kodów wyjścia, ścieżki logów i commit.
- Given gałąź z poprawką, when `MoonlightHostTests` biegną osobno 5 razy, then 5 z 5 biegów ma kod 0 i 0 porażek.
- Given diff od `baseline_revision`, when czytasz test DW-405, then między `Port.Stop` a `AdvanceUntil` stoi czekanie na `moonlightQuit`, a asercja `since` = `stoppedAt` zostaje bez zmian.
- Given diff od `baseline_revision`, when `git diff --stat 9072cdf916dadbdafd13185a2971a71dcb976ea5 -- ':(exclude)_bmad-output/initiative-headless-tests'`, then pokazuje tylko `tests/MediaStation.Core.Tests/MoonlightHostTests.cs` i `_bmad-output/initiative-mediastation-mvp/deferred-work.md`.
- Given `deferred-work.md`, when czytasz DW-405, then ma linię `Update 2026-12-02 (auto), …, ran on ALDER …` z przyczyną i odwołaniem do ticketu 2.11.

## Implementation Notes

Dev 2.11, 2026-12-02 (auto), ran on ALDER (B760 Pro RS/D4, Windows 11 Home). Worktree on base `9072cdf` (`git merge-base --is-ancestor` exit 0). Live checks off, verification stage off.

- Zmiana w teście: `tests/MediaStation.Core.Tests/MoonlightHostTests.cs`, jedna linia `await rig.WaitLog("moonlightQuit");` z komentarzem po angielsku między `rig.Port.Stop(...)` a `rig.AdvanceUntil(...)`. Commit `2e3024da0b14256c6a72c1a2c7ef7078ecbfd684`. Asercje bez zmian. `src/` bez zmian. Plik zachował CRLF.
- Rejestr: `_bmad-output/initiative-mediastation-mvp/deferred-work.md`, jedna dopisana linia `Update` w DW-405 (CRLF zachowane, 1 wstawka). `status` zostaje `open`: kryterium 2 nie jest spełnione (patrz niżej).
- Pętla `moonlightQuit`: `MoonlightHost.StartQuit` pisze wpis po `_startProcess`, po odczycie `quitStartedAt`; `WaitLog` czeka czasem rzeczywistym (`Task.Delay(5)`), więc zegar testowy stoi do tego czasu.

### Runs (ran on ALDER, commit `2e3024da0b14256c6a72c1a2c7ef7078ecbfd684`, bez zmiany kodu między biegami)

| Komenda | Bieg | Kod wyjścia | Log | Czerwone testy |
|---|---|---|---|---|
| `dotnet build MediaStation.slnx` | 1 | 0 (0 błędów, 14 ostrzeżeń sprzed zmiany) | `%TEMP%\mediastation-briefs\2.11-dev-build.log` | brak |
| `dotnet test --filter "Category!=Desktop"` | 1 | 0 (5759 testów, 0 porażek) | `%TEMP%\mediastation-briefs\2.11-dev-test-1.log` | brak |
| `dotnet test --filter "Category!=Desktop"` | 2 | 0 (5759, 0) | `%TEMP%\mediastation-briefs\2.11-dev-test-2.log` | brak |
| `dotnet test --filter "Category!=Desktop"` | 3 | 0 (5759, 0) | `%TEMP%\mediastation-briefs\2.11-dev-test-3.log` | brak |
| `dotnet test --filter "Category!=Desktop"` | 4 | 0 (5759, 0) | `%TEMP%\mediastation-briefs\2.11-dev-test-4.log` | brak |
| `dotnet test --filter "Category!=Desktop"` | 5 | 0 (5759, 0) | `%TEMP%\mediastation-briefs\2.11-dev-test-5.log` | brak |
| `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~MoonlightHostTests&Category!=Desktop"` | 1 | 0 (97, 0) | `%TEMP%\mediastation-briefs\2.11-dev-moonlight-1.log` | brak |
| (ta sama) | 2 | 0 (97, 0) | `%TEMP%\mediastation-briefs\2.11-dev-moonlight-2.log` | brak |
| (ta sama) | 3 | **2** (97 testów, 1 porażka) | `%TEMP%\mediastation-briefs\2.11-dev-moonlight-3.log` | `MediaStation.Core.Tests.MoonlightHostTests.A_probe_racing_a_start_gives_one_session_and_no_process_start` ("The start did not complete.", `MoonlightHostTests.cs:1647`, 15 s) |
| (ta sama) | 4 | 0 (97, 0) | `%TEMP%\mediastation-briefs\2.11-dev-moonlight-4.log` | brak |
| (ta sama) | 5 | 0 (97, 0) | `%TEMP%\mediastation-briefs\2.11-dev-moonlight-5.log` | brak |

Wynik kryteriów: (1) spełnione: 5 z 5 pełnych biegów z kodem 0, brak czerwonych testów. (2) **niespełnione: 4 z 5**: bieg 3 ma jedną porażkę w innym teście klasy, `A_probe_racing_a_start_gives_one_session_and_no_process_start` w `MoonlightHostTests` (bliźniak DW-395, który nazywa wersję w `NativeAppHostTests`; `MoonlightHostTests` nie ma własnego wpisu DW). Test DW-405 (`The_answer_of_the_host_kills_quit_at_once_…`) zielony we wszystkich 10 biegach. Ta porażka nie ma związku ze zmianą (inny test, ta sama klasa, wyścig sondy ze startem w pętli 100 rund); Dev nie bada jej ani nie obchodzi (reguła stopu briefu). (3), (4) i (5): patrz diff i `git diff --stat` w `## Auto Run Result`.

Matrix Test Audit: wiersze 1 i 2 pokrywa test DW-405 (uruchomiony i zielony w 10 biegach); wiersz 3 (regresja produkcji, `No log entry moonlightQuit.`) pokrywa `WaitLog` (`Assert.Fail`) i nie ma osobnego testu; to ścieżka błędu istniejącego helpera, nie nowa logika.

Live (not-applicable: live checks off): brak punktów żywych w tickecie.

## Plan Change Log

## Review Triage Log

### 2026-12-02 — Review pass
- verdicts: 9 findings — high 0, medium 1, low 3, false 5, maybe-false 0
- findings:
  - `[false]` `[reject]` (Blind Hunter) Fix may be fragile: `moonlightQuit` may be logged before the clock read — `MoonlightHost.cs:347` reads `quitStartedAt`, `StartQuit` logs `moonlightQuit` at `:528` after it; the clock read always comes first.
  - `[false]` `[reject]` (Blind Hunter) `WaitLog` may hang with no timeout — `Rig.WaitLog` (`MoonlightHostTests.cs:1910`) has a deadline (`Wait`) and ends with `Assert.Fail("No log entry …")`.
  - `[low]` `[reject]` (Blind Hunter) Other tests with `Stop` then `AdvanceUntil` may share the race — true but pre-existing and outside the intent ("Nie zmienia … innych testów klasy"); they compare against ranges wider than 100 ms (e.g. `elapsed < 1.5 s`), so a shift does not turn them red; the fix would touch many tests.
  - `[false]` `[reject]` (Blind Hunter) Production code is unchanged and may hide a production race — the host gives every log read the time its own `quit` started; this is the contract, and the 0,1 s shift comes from the test clock moving, not from `src/`.
  - `[low]` `[defer]` (Blind Hunter) The DW-405 entry does not say who closes it and the new flake has no DW entry — the entry has the status `open` with its reason; a new DW entry is outside this ticket ("Nie zmienia innych wpisów"); grouped with the next medium row, deferred to the Ticket Lead (see `deferred`).
  - `[low]` `[reject]` (Blind Hunter) Style: one long paragraph, mixed Polish and English fragments, `(DW-405)` in the code comment — the line follows the form of the neighbouring `Update` lines (DW-348); the comment text was prescribed by the plan; no named harm.
  - `[false]` `[reject]` (Intent Alignment) The diff implements "wait for the clock state" (R1), not "assert from one read" (R2) — the intent says "albo", so both readings are allowed; the diff follows one of them.
  - `[false]` `[reject]` (Intent Alignment) The run evidence is not in the diff — the diff excludes the plan folder by the plan's own command; the runs are in `## Implementation Notes` and in the DW-405 line.
  - `[medium]` `[defer]` (Intent Alignment) `MoonlightHostTests` has 4 of 5 green runs, not 5 of 5 — real (run 3, `A_probe_racing_a_start_gives_one_session_and_no_process_start`, `MoonlightHostTests.cs:1647`), but a different test with another cause, not caused by this change; recorded in `deferred` and in `## Auto Run Result`.

Edge Case Hunter: no findings (`[]`). Verification Gap Reviewer: no gaps.

## Design Notes

Dowód przyczyny (plan, ran on ALDER, B760 Pro RS/D4, Windows 11 Home, 2026-12-02, czytanie kodu na `9072cdf`): różnica 0,1 s to dokładnie jeden krok `AdvanceUntil`. Test czyta `stoppedAt` przed `Port.Stop`; `Stop` wraca od razu (`Task.Run`); `AdvanceUntil` sprawdza `Posted.Count >= 4` (false) i woła `Time.Advance(100 ms)`, zanim wątek z puli dojdzie do `MoonlightHost.cs:347`. Wtedy `quitStartedAt` = `stoppedAt + 0,1 s`, a każdy odczyt logu dostaje tę wartość. W produkcji `since` to czas startu `quit` na tym samym wątku, więc logika produktu jest poprawna. Osobno test przechodzi, bo pula jest wolna.

Dlaczego `moonlightQuit`, a nie `QuitStarts`: rig dodaje `QuitStarts` wewnątrz seamu, przed powrotem do hosta, a log `moonlightQuit` pada po starcie; oba są po odczycie zegara, ale wpis logu ma gotowy helper `WaitLog`. Między odczytem zegara a wpisem host nie czeka na zegar testowy, więc nic nie przesuwa czasu.

```csharp
rig.Port.Stop(new StopApp(2, AppId));
// Stop runs on the thread pool: wait until the host has read its clock and started quit before the fake clock moves (DW-405).
await rig.WaitLog("moonlightQuit");
await rig.AdvanceUntil(() => rig.Posted.Count >= 4);
```

## Verification

Zapisz każdy bieg w `## Implementation Notes`: komendę jak uruchomiona, kod wyjścia, commit, ścieżkę logu i nazwę każdego czerwonego testu. Pełny wynik każdego pełnego biegu idzie do pliku logu z briefu budowy (domyślnie `%TEMP%\mediastation-briefs\2.11-dev-test-<k>.log`, k = 1..5).

**Commands:**
- `dotnet build MediaStation.slnx` -- expected: kod 0, 0 błędów.
- `dotnet test --filter "Category!=Desktop"` (z katalogu głównego repo, 5 razy z rzędu, bez zmiany kodu między biegami; wyjątek od reguły „raz” z ticketu) -- expected: żaden bieg nie jest czerwony przez `MoonlightHostTests`; czerwone tylko DW-395, DW-406 albo inne nazwane flaky testy z wpisem DW (każdy nazwany w planie).
- `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~MoonlightHostTests&Category!=Desktop"` (5 razy) -- expected: kod 0 w każdym biegu, 0 porażek.
- `git diff --stat 9072cdf916dadbdafd13185a2971a71dcb976ea5 -- ':(exclude)_bmad-output/initiative-headless-tests'` -- expected: tylko `MoonlightHostTests.cs` i `deferred-work.md`.

**Manual checks (if no CLI):**
- Czytanie diffu `MoonlightHostTests.cs`: jedna nowa linia `await rig.WaitLog("moonlightQuit");` z komentarzem między `Port.Stop` a `AdvanceUntil`; asercje bez zmian.
- `deferred-work.md` ma nadal CRLF (`file` albo `git diff` bez zmiany końców linii poza dopisanymi liniami).

**Live (not-applicable: live checks off):**
- Brak żywych punktów w tickecie; każdy punkt żywy jest `not-applicable`, powód `live checks off`.

## Auto Run Result

### Dev 2.11, 2026-12-02 (auto), ran on ALDER (B760 Pro RS/D4, Windows 11 Home)

Status: built (kryterium 2 niespełnione; handoff `partial`).

- Zmieniona implementacja: test DW-405 czeka na wpis `moonlightQuit` (`rig.WaitLog`) między `Port.Stop` a `AdvanceUntil`, więc zegar testowy stoi, dopóki wątek z puli nie odczyta `quitStartedAt`. Commit testu `2e3024da0b14256c6a72c1a2c7ef7078ecbfd684`.
- Pliki: `tests/MediaStation.Core.Tests/MoonlightHostTests.cs` (+2 linie: komentarz i `WaitLog`); `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (+1 linia `Update` w DW-405, status `open`, CRLF zachowane); ten plan.
- Przegląd (4 soczewki, `review: thorough`): 9 znalezisk, 0 patchy, 1 odroczone (grupa: flaky bliźniak w `MoonlightHostTests`, medium), 8 odrzuconych z powodami w `## Review Triage Log`. Edge Case Hunter i Verification Gap: brak znalezisk.
- Weryfikacja: pełne biegi 5 z 5 kod 0 (5759 testów, 0 porażek); osobne biegi `MoonlightHostTests` 4 z 5: bieg 3 kod 2, 1 porażka w `A_probe_racing_a_start_gives_one_session_and_no_process_start`. Test DW-405 zielony w 10 z 10 biegów. Logi i komendy: `## Implementation Notes`, `### Runs`. `git diff --stat` od `9072cdf` bez `_bmad-output/initiative-headless-tests`: tylko `MoonlightHostTests.cs` i `deferred-work.md` (kryteria 3, 4 i 5 spełnione).
- Ryzyka: kryterium 2 (5 z 5 biegów klasy bez porażek) nie jest spełnione przez inny, wcześniej nieopisany flaky test w tej samej klasie (wyścig sondy ze startem, `MoonlightHostTests.cs:1647`); DW-405 zostaje `open` do decyzji Ticket Leada (nowy wpis DW albo wyjątek jak w tickecie 2.3). `followup_review_recommended`: `false` (0 patchy).

### Plan session (before dev)

Status: ready-for-dev (halt po planowaniu, zgodnie z poleceniem `2.11 full. Halt after planning.`). Sesja planu ran on ALDER (B760 Pro RS/D4, Windows 11 Home), 2026-12-02, na `9072cdf916dadbdafd13185a2971a71dcb976ea5`. Bez zmian kodu i bez biegów `dotnet test` w tej sesji (brak logów `2.11-plan-test-<k>.log`, brak czerwonych testów do zapisania). Przyczyna DW-405 ustalona czytaniem kodu (Design Notes): wyścig testu między `Task.Run` w `ProcessAppHost.Stop` a pierwszym `Time.Advance(100 ms)` w `AdvanceUntil`; w produkcji wyścigu nie ma, więc `src/` zostaje bez zmian.
