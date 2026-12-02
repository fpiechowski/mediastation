---
title: 'DW-405: test odpowiedzi hosta (quit) nie jest czerwony w pełnym biegu'
type: bugfix
ticket: '11'
created: '2026-12-02'
status: ready-for-dev
baseline_revision: '9072cdf916dadbdafd13185a2971a71dcb976ea5'
route: full
route_source: pinned
risk: low
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad/custom/languages.toml'
warnings: []
deferred: []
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

## Plan Change Log

## Review Triage Log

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

Status: ready-for-dev (halt po planowaniu, zgodnie z poleceniem `2.11 full. Halt after planning.`). Sesja planu ran on ALDER (B760 Pro RS/D4, Windows 11 Home), 2026-12-02, na `9072cdf916dadbdafd13185a2971a71dcb976ea5`. Bez zmian kodu i bez biegów `dotnet test` w tej sesji (brak logów `2.11-plan-test-<k>.log`, brak czerwonych testów do zapisania). Przyczyna DW-405 ustalona czytaniem kodu (Design Notes): wyścig testu między `Task.Run` w `ProcessAppHost.Stop` a pierwszym `Time.Advance(100 ms)` w `AdvanceUntil`; w produkcji wyścigu nie ma, więc `src/` zostaje bez zmian.
