---
title: 'tools/run-gates.ps1: L0–L2, raport i kod wyjścia (tracer)'
type: feature
ticket: '4'
created: '2026-12-03'
status: built
baseline_revision: '4f0e24542f6880b73c99bf76f7d0e6a962906575'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/tools/run-all-check-selftests.ps1'
  - '{project-root}/tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs'
warnings: []
deferred:
  - summary: >-
      When the solution has no Desktop test at all, the step dotnet-list-desktop may print no "Discovered" line and the gate goes red.
    evidence: |-
      The plan fixes the rule "no Discovered line is a FAIL of dotnet-list-desktop". Today 110 Desktop tests exist and the real run printed the line. Whether the test platform prints "Discovered 0 tests" or another text when the last Desktop test is removed was not checked; if it prints none, the gate fails for a valid state. Settle it by listing a filter that matches no test (for example Category=NoSuchTrait) and reading the last lines.
    location: >-
      tools/run-gates.ps1 (Get-DiscoveredCount, Invoke-GateStep)
    severity: medium (unverified)
---

<intent-contract>

## Intent

**Problem:** `merge_checks`, `ci.yml` i `release.yml` nie mają jednego wejścia do bramki L0–L4 (AD-20). Dzisiejszy `dotnet test` daje exit 0 także przy pominiętych testach, więc bramka nie widzi pominięć (DW-347). Liczby wykluczonych testów `Desktop` nikt nie drukuje (R8).

**Approach:** Tracer bullet AD-20: nowy skrypt `tools/run-gates.ps1` (Windows PowerShell 5.1 i pwsh 7) bierze mutex `Local\MediaStation.Gate`, uruchamia kroki L0–L2 jako procesy potomne z pełnym wynikiem w `-LogDir`, liczy `passed/failed/skipped` z TRX i `desktopExcluded` z listy testów platformy testów, drukuje raport i daje kod 0 tylko przy samych PASS i `skipped=0`. `-SelfTest` dowodzi tego na stubach kroków, bez dotnet i npm. Test w `MediaStation.Core.Tests` czyta skrypt i pilnuje filtra, kolejności kroków i linii raportu.

## Boundaries & Constraints

**Always:**
- Kroki, w tej kolejności, każdy jako proces potomny z własnym logiem `<LogDir>\<krok>.log` (stdout i stderr) i limitem czasu `-StepTimeoutMinutes` (domyślnie 60; po limicie skrypt zatrzymuje drzewo własnego dziecka, krok to FAIL):
  1. `dotnet-test`: `dotnet test MediaStation.slnx --filter "Category!=Desktop" --report-xunit-trx --results-directory <LogDir>\trx --results-directory-layout per-module`, raz, w katalogu repo.
  2. `dotnet-list-desktop`: `dotnet test MediaStation.slnx --no-build --list-tests --filter "Category=Desktop" --ignore-exit-code 8` (kod 8 = projekt bez testów Desktop, dziś Core.Tests).
  3. `npm-ci`, 4. `npm-contracts` (`npm run contracts`), 5. `npm-typecheck` (`npm run typecheck`), 6. `npm-test` (`npm test`), wszystkie w `web/`.
- Każdy krok biegnie bez względu na werdykt kroków wcześniejszych (pełny obraz w jednym biegu).
- Po kroku 6, tuż przed raportem, po jednym wywołaniu `Invoke-EdgeStep` i `Invoke-MapStep`, w tej kolejności. Obie funkcje są puste i nic nie drukują; komentarz nad każdą mówi, co dojdzie (`npm run test:edge` z epic-kontrakt-strony-headless; test mapy pokrycia, ostatni krok, z epic-mapa-pokrycia).
- Raport na konsoli, literały formatu w skrypcie:
  - `'{0} {1} {2} s'` = `PASS|FAIL <krok> <s> s` po każdym kroku (sekundy `0.0`, kultura niezmienna, jak `Format-Seconds` w `run-all-check-selftests.ps1`); przy FAIL ostatnie 20 linii logu kroku, a przy `dotnet-test` także linia `     failed: <testName>` dla każdego wyniku `Failed` z TRX;
  - `'DOTNET passed={0} failed={1} skipped={2} desktopExcluded={3}'`; wartość, której skrypt nie zna, to `n/a`;
  - `GATE PASS` albo `GATE FAIL` jako ostatnia linia.
- Liczby z TRX: wszystkie pliki `*.trx` pod `<LogDir>\trx` (rekurencyjnie, folder czyszczony przed krokiem 1). `passed` = wynik `Passed`; `failed` = `Failed`, `Error`, `Timeout`, `Aborted`; `skipped` = `NotExecuted` (`Assert.Skip`, `[Fact(Skip=…)]`) plus `NotRunnable` (niewykonany `Explicit`). Zero plików TRX albo zero wyników to FAIL kroku `dotnet-test` (strażnik, który nic nie znalazł, pada).
- `desktopExcluded` = liczba z linii `Discovered <n> tests in <m> assemblies.` wyniku kroku 2. Brak tej linii to FAIL kroku `dotnet-list-desktop` i `desktopExcluded=n/a`.
- Kod wyjścia 0 tylko wtedy, gdy każdy krok to PASS, `failed=0` i `skipped=0`; inaczej 1.
- Parametry: `-Ref` (domyślnie `local`), `-LogDir` (domyślnie `%TEMP%\mediastation-briefs\<Ref>-gate\`), `-StepTimeoutMinutes`, `-MutexName` (domyślnie `Local\MediaStation.Gate`), `-MutexWaitMinutes` (domyślnie 120, ułamek dozwolony), `-SelfTest`, oraz parametr stubu tylko dla self-testu (nazwę wybiera dev).
- Mutex: skrypt bierze go przed pierwszym krokiem i oddaje w `finally`. Gdy jest zajęty, drukuje raz `waiting for <name>: another gate run holds it` i czeka. Mutex porzucony (`AbandonedMutexException`) jest wzięty z linią `info:`. Po `-MutexWaitMinutes` bez mutexu: `FAIL gate-mutex <s> s`, `GATE FAIL`, kod 1, żaden krok nie biegnie.
- Tryb stubu idzie tą samą ścieżką co bieg prawdziwy (runner kroków, parsery TRX i listy, raport, kod wyjścia); różnią się tylko polecenia kroków: każde to krótki proces PowerShell (ten sam host co rodzic), który pisze fixture (TRX, wynik listy) i kończy się wybranym kodem.
- `-SelfTest` uruchamia skrypt jako proces potomny (ten sam host) dla każdego przypadku macierzy I/O z unikalną nazwą mutexu (`Local\MediaStation.Gate.SelfTest.<guid>`) i własnym `-LogDir` w `%TEMP%`, sprawdza kod wyjścia i linie wyniku, drukuje `PASS|FAIL selftest <przypadek>: exit <kod dziecka>, <ostatnia linia dziecka>` (np. `PASS selftest all-pass: exit 0, GATE PASS`; przy FAIL także ogon wyniku dziecka) i na końcu `SELFTEST PASS|FAIL (<n> cases)`; kod 0 tylko przy samych PASS. Nie bierze mutexu bramki, nie woła `dotnet`, `npm` ani `run-all-check-selftests.ps1` (rekurencja).
- Plik skryptu jest czystym ASCII (Windows PowerShell 5.1 czyta plik bez BOM jako ANSI) i parsuje się w 5.1 i 7. `$ErrorActionPreference = 'Continue'` jak w `run-all-check-selftests.ps1`. Kod, komentarze i komunikaty po angielsku.

**Never:**
- Nie definiować funkcji o nazwie z listy `$moved` w `tools/check-checks-module.ps1:125` (np. `Note`, `Complete-Step`, `Get-Mark`, `Invoke-ToolScript`); test `single-source` tego pliku pada na takiej kopii.
- Nie wybierać kroków po zmienionych ścieżkach i nie czytać żadnego przełącznika (`live_checks`, `live_run`).
- Skrypt bramki nie uruchamia aplikacji, Edge (także headless; L3 dojdzie w `Invoke-EdgeStep`), konta, `tools/check-*`, `run-all-check-selftests.ps1` ani testów `Category=Desktop`.
- Nie zmieniać `merge_checks` w `_bmad/custom/fp-lead-core.toml`, `.github/workflows/*`, `tools/run-all-check-selftests.ps1`, `src/**` ani csproj (tickety 5–10).
- Nie dodawać kroków self-testów checków ani czystych testów `check-*` (tickety 5 i 6) ani reportera JSON Vitest (test mapy).

## I/O & Edge-Case Matrix

Przypadki `-SelfTest` (stub, bez dotnet i npm); każdy to bieg skryptu jako proces potomny.

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| all-pass | każdy stub exit 0; TRX: 3 `Passed`; lista: `Discovered 2 tests in 1 assemblies.` | 6 linii `PASS <krok>`, `DOTNET passed=3 failed=0 skipped=0 desktopExcluded=2`, `GATE PASS`, exit 0 | brak |
| skipped | jak all-pass, TRX: 2 `Passed` + 1 `NotExecuted` | wszystkie kroki PASS, `skipped=1`, `GATE FAIL`, exit ≠ 0 | brak |
| not-runnable | TRX: 2 `Passed` + 1 `NotRunnable` | `skipped=1`, `GATE FAIL`, exit ≠ 0 | brak |
| step-fail | stub `npm-test` exit 1, reszta jak all-pass | `FAIL npm-test` z ogonem logu, `GATE FAIL`, exit ≠ 0 | brak |
| failed-test | stub `dotnet-test` exit 2; TRX: 2 `Passed` + 1 `Failed` (nazwa `Probe.Breaks`) | `FAIL dotnet-test`, linia `failed: Probe.Breaks`, `failed=1`, `GATE FAIL`, exit ≠ 0 | brak |
| no-trx | stub `dotnet-test` exit 0, bez pliku TRX | `FAIL dotnet-test`, `passed=n/a`, `GATE FAIL`, exit ≠ 0 | brak |
| no-list-line | stub listy bez linii `Discovered` | `FAIL dotnet-list-desktop`, `desktopExcluded=n/a`, `GATE FAIL`, exit ≠ 0 | brak |
| two-trx | dwa pliki TRX w dwóch podfolderach (per-module) | liczby to suma obu plików | brak |
| mutex-wait | proces trzymacz bierze mutex na ok. 4 s, potem go oddaje; bramka all-pass z `-MutexWaitMinutes 1` | linia `waiting for`, czas biegu ≥ 3 s, `GATE PASS`, exit 0 | brak |
| mutex-timeout | trzymacz trzyma mutex 60 s; bramka z `-MutexWaitMinutes 0.05` | `FAIL gate-mutex`, `GATE FAIL`, exit ≠ 0, brak linii `PASS dotnet-test` | self-test zatrzymuje trzymacza w `finally` |
| mutex-abandoned | trzymacz bierze mutex i kończy się bez oddania | linia `info:` o porzuconym mutexie, `GATE PASS`, exit 0 | brak |

</intent-contract>

## Code Map

- `tools/run-all-check-selftests.ps1` -- wzór stylu i pomocników do skopiowania (nie importować): `Format-Seconds`, `Invoke-TimedChild` (proces z wynikiem w plikach, uchwyt `$process.Handle` dla kodu w 5.1, limit czasu), `Stop-OwnTree` (drzewo własnego dziecka), wybór `powershell.exe`/`pwsh.exe`, `$ErrorActionPreference = 'Continue'`, ASCII bez BOM. Nazwy tych funkcji nie są w `$moved`.
- `tools/check-checks-module.ps1:125` (`$moved`) i `:164-185` -- parsuje każdy `tools/*.ps1` w 5.1 i 7 (błąd parsowania = FAIL) i odrzuca kopie funkcji z `$moved`.
- `tools/check-run-entries.ps1:170` -- skanuje `tools/*.ps1` tylko pod `Get-RunEntries`; nie definiować tej funkcji.
- `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs` -- wzór testu na pliku repo; `FindRepoRoot()` (ok. linii 318) skopiować jako prywatną metodę (każda klasa Core.Tests ma własną). Komunikaty asercji jako zdania.
- `MediaStation.slnx` -- 4 projekty; testy to `tests/MediaStation.Core.Tests` (net10.0) i `tests/MediaStation.App.Tests` (net10.0-windows). `global.json`: runner Microsoft.Testing.Platform, xUnit v3 4.0.2. Brak pakietu `Microsoft.Testing.Extensions.TrxReport`; TRX daje `--report-xunit-trx` xUnit.
- Fakty z planowania (ALDER, `4f0e245`, listowanie i próbka, bez pełnego biegu):
  - `--report-xunit-trx --results-directory <d> --results-directory-layout per-module` daje `<d>\<projekt>\<tfm>_x64\<user>_<host>_<czas>.trx`, jeden na moduł; moduł bez testów po filtrze daje TRX z `total="0"`.
  - Projekt próbny poza repo: `Assert.Skip` i `[Fact(Skip=…)]` = `NotExecuted`, niewykonany `[Fact(Explicit = true)]` = `NotRunnable`; `dotnet test` dał przy tym exit 0 (stąd DW-347).
  - `dotnet test MediaStation.slnx --no-build --list-tests --filter "Category=Desktop"`: exit 8 (Core.Tests: 0 testów), ostatnia linia z liczbą `Discovered 110 tests in 2 assemblies.`; wiersze teorii są rozwinięte. Niezależnie: lista bez filtra 5854, lista `Category!=Desktop` 5744, różnica 110. Natywny runner xUnit (`MediaStation.App.Tests.exe -list full/json -trait "Category=Desktop"`) daje 86 metod (teorie nierozwinięte), w tym `Dw301_burst_measurement_opt_in` (Explicit).
  - Konsola `dotnet test` łamie długie linie przy przekierowaniu; linia sumy jest krótka, ale parser czyta ją wyrażeniem regularnym na całym logu, nie po pozycji.
- `web/package.json` -- `contracts` = `contracts:export` (`dotnet test --project ../tests/MediaStation.Core.Tests --filter Category=SchemaExport`) + `contracts:generate`; `typecheck` = `tsc`; `test` = `vitest run`. Na Windows polecenie to `npm.cmd`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:3826` -- DW-347, `status: open`, właściciel `initiative-headless-tests`.
- Nie zmieniać: `src/**`, csproj, `global.json`, `_bmad/custom/fp-lead-core.toml`, `.github/workflows/*`, inne `tools/*.ps1`.

## Tasks & Acceptance

**Execution:**
- [x] `tools/run-gates.ps1` -- nowy skrypt według Boundaries i macierzy I/O: blok pomocy (`.SYNOPSIS`, `.DESCRIPTION` z krokami, raportem, kodem wyjścia i mutexem, `.PARAMETER`, `.EXAMPLE`), parametry, mutex, jedna uporządkowana tabela kroków, runner kroków, parser TRX, parser listy, `Invoke-EdgeStep` i `Invoke-MapStep`, raport, kod wyjścia, `-SelfTest` z 11 przypadkami macierzy -- tracer AD-20, R8, R10.
- [x] `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` -- nowa klasa (bez cechy `Desktop`), czyta `tools/run-gates.ps1` i sprawdza: (a) polecenie kroku `dotnet-test` ma `--filter "Category!=Desktop"`, a każde polecenie z `Category=Desktop` ma `--list-tests`; (b) nazwy kroków w kolejności deklaracji to dokładnie `dotnet-test`, `dotnet-list-desktop`, `npm-ci`, `npm-contracts`, `npm-typecheck`, `npm-test`; (c) `Invoke-EdgeStep` i `Invoke-MapStep` mają po jednej definicji i po jednym wywołaniu, w tej kolejności, oba po deklaracji ostatniego kroku i przed literałem `DOTNET passed=`; (d) trzy literały raportu: `'{0} {1} {2} s'`, `'DOTNET passed={0} failed={1} skipped={2} desktopExcluded={3}'`, `GATE PASS` i `GATE FAIL`; (e) domyślna nazwa mutexu to `Local\MediaStation.Gate`; (f) plik to czyste ASCII; (g) w skrypcie nie ma `msedge`, `MediaStation.exe`, `MediaStation.App.exe`, `run-all-check-selftests` ani wywołania `check-<nazwa>.ps1` -- Verify 3 i 5, wzór `ReleaseWorkflowTests`.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- pod DW-347 dopisać jedną linię `Update` w formie istniejących linii (data dnia biegu, `(auto)`, `Dev 2.4`, maszyna z polecenia identyfikacji z AGENTS.md): bramka `tools/run-gates.ps1` liczy pominięcia z TRX i daje kod różny od 0 przy `skipped>0`; wpis zostaje `open` do ticketu 7 (`merge_checks` woła bramkę) -- ślad częściowego zamknięcia.
- [x] `_bmad-output/initiative-headless-tests/tickets/epic-bramka-i-ci/tickets/story-tools-run-gates-ps1-l0l2-raport-i-kod-wyjscia-tracer-plan.md` (`## Implementation Notes`, `## Verification`) -- zapisać rekord poleceń (polecenie, exit, commit, liczby, ścieżka logu) i każdy czerwony test pełnego biegu z jego wpisem DW (nowy wpis DW dla testu czerwonego, który nie ma wpisu).

**Acceptance Criteria:**
- Given drzewo z zadaniami, when biegnie `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest`, a potem `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest`, then każdy bieg daje exit 0, `PASS selftest <przypadek>` dla 11 przypadków i `SELFTEST PASS (11 cases)`, a wynik przypadku all-pass zawiera `GATE PASS`, a przypadków skipped i step-fail `GATE FAIL` i exit ≠ 0 (Verify 1, 4).
- Given drzewo z zadaniami na ALDER, when biegnie raz `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.4`, then wynik ma `PASS <krok>` dla 6 kroków, `DOTNET passed=<n> failed=0 skipped=0 desktopExcluded=110` (110 = liczba policzona w Code Map; inna wartość tylko wtedy, gdy zmieniła się liczba testów Desktop, z wyjaśnieniem w planie), `GATE PASS`, exit 0, a `-LogDir` ma 6 logów kroków i pliki TRX obu projektów (Verify 2).
- Given zbudowane drzewo, when biegnie `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~RunGatesScriptTests"`, then exit 0 i wszystkie testy klasy zielone; przy tymczasowej zmianie filtra w skrypcie na `Category!=Foo` ten sam bieg pada z komunikatem o filtrze, a po `git checkout -- tools/run-gates.ps1` przechodzi (Verify 3; zmiana nie zostaje w commicie).
- Given `tools/run-gates.ps1`, when polecenie AST z `## Verification` porównuje jego funkcje z listą `$moved` z `tools/check-checks-module.ps1:125`, then wynik jest pusty (reguła `single-source` przejdzie przy kontroli scalenia).

## Implementation Notes

Dev 2.4, 2026-12-03, ran on ALDER (B760 Pro RS/D4), on the baseline `4f0e24542f6880b73c99bf76f7d0e6a962906575` (ancestor of HEAD, checked).

- Files: [tools/run-gates.ps1](../../../../../tools/run-gates.ps1) (new, ASCII, 5.1 and 7), [RunGatesScriptTests.cs](../../../../../tests/MediaStation.Core.Tests/RunGatesScriptTests.cs) (new, 6 tests), a `Update` line under DW-347 in `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (open, partial closure).
- The step table is one ordered `$stepTable` (each row on one line: `Name = '<step>'; Tool = ...; Args = ...`). The test reads those lines, so a step added later must keep that shape.
- Stub mode (`-StubCase <case>`, for `-SelfTest` only): each step is `<same host> -EncodedCommand <script>` that writes the fixture (TRX or the `Discovered` line) and exits with the code of the case. It runs the same runner, parsers, report and exit code as a real run; only the commands differ.
- Self-test holder (mutex cases): a child process of the same host takes the mutex, writes a signal file, sleeps (4 s, 60 s, or 6 s for `abandon`) and releases it or ends without releasing it. The self-test stops the holder in `finally`.
- Decisions (auto, 2026-12-03, Dev 2.4): (1) a TRX outcome other than `Passed`, `NotExecuted` and `NotRunnable` counts as `failed` (so an unknown outcome shows up red with its name); (2) `dotnet-test` is a FAIL also when `failed>0` in the TRX files, even if the exit code is 0, so the `failed: <test>` lines print; (3) `skipped>0` leaves the step PASS and fails only the gate, as the matrix says; (4) `-MutexWaitMinutes` is `ValidateRange(0, 1440)`, `-StepTimeoutMinutes` is `ValidateRange(0.01, 600)`; (5) the C# test anchors on the report literal `'DOTNET passed={0}`, because `-SelfTest` also names `DOTNET passed=` in its expected lines.
- `Invoke-EdgeStep` and `Invoke-MapStep`: empty functions with a comment, one call each, in this order, after the step loop and before the `DOTNET` line.
- Not changed: `merge_checks`, `.github/workflows/*`, `tools/run-all-check-selftests.ps1`, `src/**`, csproj, other `tools/*.ps1`.

## Plan Change Log

## Review Triage Log

### 2026-12-03 — Review pass
- verdicts: 24 findings — high 0, medium 0, low 20, false 2, maybe-false 2
- findings:
  - `[false]` `[reject]` Blind 1: the real dotnet steps are never exercised — the real full run (`2.4-dev-test-1.log`, `GATE PASS`, `desktopExcluded=110`) ran all six real steps, so the flags and the TRX layout are proved.
  - `[maybe-false]` `[defer]` Blind 2: no Desktop test means no `Discovered` line and a red gate (the claim of several `Discovered` lines that need a sum is false: the real run shows one total line, 110) — what would settle it: list a filter that matches nothing and read the last lines; deferred with severity medium (unverified).
  - `[low]` `[reject]` Blind 3: the list step uses `--no-build`, so a failed build gives a second FAIL — the cause shows in step 1; the fix (a dependency between steps) adds a branch and the plan says every step runs.
  - `[low]` `[patch]` Blind 4: the help says failed = four outcomes but the code counts any other outcome as failed — header now says "and any other outcome" (also in Implementation Notes).
  - `[low]` `[reject]` Blind 5: self-test gaps (timeout, start failure, unreadable TRX, exit code with green TRX) — the matrix has 11 cases and AC 1 names `SELFTEST PASS (11 cases)`; the timeout code is a copy of the code that `run-all-check-selftests.ps1` already proves.
  - `[low]` `[reject]` Blind 6: skipped tests are counted but not named — the plan defines the `failed:` lines only; the TRX files in `-LogDir` hold the names.
  - `[low]` `[reject]` Blind 7: nothing runs `-SelfTest` automatically — the plan keeps the self-test a script mode and ticket 7 wires the gate into `merge_checks`; passed up under Open in the handoff.
  - `[low]` `[reject]` Blind 8: `Local\` is per logon session — the ticket names `Local\MediaStation.Gate`; the sessions that share the live machine run in one logon session.
  - `[low]` `[reject]` Blind 9: `-Ref` and `-LogDir` are not validated — a developer-chosen label; no harm shown beyond an error on an invalid name.
  - `[low]` `[patch]` Blind 10: an unexpected terminating error leaves no `GATE FAIL` line — the one reachable case (an invalid mutex name) is fixed with the Edge 4 patch: `Get-GateMutex` runs in a `try`, the failure prints `FAIL gate-mutex` with the reason and `GATE FAIL`.
  - `[low]` `[patch]` Edge 1: a relative `-LogDir` splits into two places (the children run in the repo folder) and the step falsely fails with "no TRX" — `-LogDir` is made a full path before use; checked with `-LogDir rel-gate-tmp` (GATE PASS, folder in the current directory).
  - `[low]` `[patch]` Edge 2: .NET file APIs and `Test-Path` read relative paths from different places — same root cause as Edge 1, fixed with it.
  - `[low]` `[reject]` Edge 3: a `-StubCase` in a normal run gives a green gate with no real step — the parameter is documented as self-test only; a caller has to type it.
  - `[low]` `[patch]` Edge 4: a mutex call that throws leaves `$lock` null and the `finally` dereferences it — `$lock` is checked for null, the failure goes to the report (checked with the name `Local\a\b\c`: `FAIL gate-mutex`, reason, `GATE FAIL`, exit 1).
  - `[low]` `[patch]` Edge 5: `FAIL gate-mutex` prints the configured wait, not the measured time — a stopwatch around the mutex call gives the real seconds.
  - `[maybe-false]` `[defer]` Edge 6: no Desktop tests means no `Discovered` line — same as Blind 2, one deferred item.
  - `[low]` `[reject]` Edge 7: `Invoke-EdgeStep` and `Invoke-MapStep` return no result that can change the verdict — the plan says they are empty and print nothing; the tickets that fill them wire the result.
  - `[low]` `[reject]` Edge 8: `Stop-OwnTree` leaves descendants when the root already ended — a copy of the proven helper of `run-all-check-selftests.ps1`; no case shown where the root ends and a descendant lives on in this gate.
  - `[low]` `[patch]` Edge 9: `Get-Content -Tail` reads the UTF-8 log as ANSI in Windows PowerShell 5.1 — `-Encoding UTF8` added.
  - `[low]` `[reject]` Verification gap 1: no normal run executes `-SelfTest` — same as Blind 7; the Epic Lead's merge check is the place (ticket 7), listed under Open.
  - `[low]` `[patch]` Verification gap 2: the test asserts the bare literals `'GATE PASS'` and `'GATE FAIL'`, which `-SelfTest` also contains — the test now asserts `Write-Host 'GATE PASS'` and `Write-Host 'GATE FAIL'`.
  - `[low]` `[reject]` Verification gap 3: no self-test case for the step timeout — same as Blind 5.
  - `[low]` `[patch]` Verification gap, other: `$lock` null in the `finally` when `Get-GateMutex` throws — same root cause as Edge 4, fixed with it.
  - `[false]` `[reject]` Intent alignment: the readings diverge in extra parameters (`-StepTimeoutMinutes`, `-MutexName`, `-MutexWaitMinutes`, `-StubCase`) and a sixth reported step — all are recorded plan decisions (Design Notes, the Boundaries); the full real run covers the surface the lens names as untested.

## Design Notes

Dlaczego TRX, a nie wynik konsoli: `dotnet test` daje exit 0 przy pominiętych testach i łamie linie przy przekierowaniu; TRX ma wynik każdego testu. `NotRunnable` liczy się jako pominięcie, bo niewykonany test `Explicit` w zestawie bramki też jest testem, którego bramka nie sprawdziła; dziś jedyny `Explicit` (DW-301) leży w klasie `Desktop`, więc poza filtrem.

Dlaczego `desktopExcluded` z linii `Discovered` listy `Category=Desktop`: AD-20 każe liczyć z listy platformy testów, nie z tekstu źródeł. Lista liczy wiersze teorii tak jak bieg, więc liczba pasuje do `passed` (110 dziś, nie 86 metod natywnego runnera).

Decyzje (2026-12-03 (auto), Plan 2.4): `-Ref` domyślnie `local`; każdy krok biegnie mimo FAIL wcześniejszego; limit kroku 60 min i limit czekania na mutex 120 min (wartość ticketu nie istnieje; bramka nie może wisieć bez końca); `failed>0` z TRX też daje kod 1; nazwy kroków `dotnet-test`, `dotnet-list-desktop`, `npm-ci`, `npm-contracts`, `npm-typecheck`, `npm-test`.

Kształt raportu (przykład):

```text
PASS dotnet-test 412.3 s
PASS dotnet-list-desktop 9.8 s
PASS npm-ci 21.0 s
PASS npm-contracts 18.4 s
PASS npm-typecheck 6.2 s
PASS npm-test 14.7 s
DOTNET passed=5804 failed=0 skipped=0 desktopExcluded=110
GATE PASS
```

## Verification

**Commands:**
- `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` -- expected: exit 0, 11 × `PASS selftest`, `SELFTEST PASS (11 cases)`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` -- expected: to samo w Windows PowerShell 5.1.
- `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~RunGatesScriptTests"` -- expected: exit 0, wszystkie zielone; potem dowód czerwieni z AC 3 i `git diff --quiet -- tools/run-gates.ps1` exit 0.
- `pwsh -NoProfile -Command '$a=[System.Management.Automation.Language.Parser]::ParseFile((Resolve-Path tools/run-gates.ps1).Path,[ref]$null,[ref]$null); $defs=@($a.FindAll({param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst]},$true) | ForEach-Object Name); $moved=Invoke-Expression ((Get-Content tools/check-checks-module.ps1)[124] -replace ''^\$moved\s*=\s*'',''''); "defs=$($defs.Count) moved=$($moved.Count)"; @($defs | Where-Object { $moved -contains $_ })'` (z PowerShell; sprawdzone w planowaniu na `run-all-check-selftests.ps1`: `moved=79`, a wstrzyknięte `Note` zostało wykryte) -- expected: jedna linia `defs=<n> moved=79` i nic więcej, exit 0. Dev nie uruchamia `tools/check-checks-module.ps1`: ma przypadki pulpitu (okno WinForms, zrzut ekranu) aż do `-NoDesktop` z ticketu 6; biegnie on w `merge_checks` przy scaleniu (Epic Lead). Parsowanie w 5.1 i 7 dowodzą biegi `-SelfTest` w obu edycjach.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.4 *> <log z briefu etapu, np. %TEMP%\mediastation-briefs\2.4-dev-test-<k>.log>` (raz; to jest pełny bieg `dotnet test --filter "Category!=Desktop"` tego etapu, inny bieg pełny nie jest potrzebny) -- expected: exit 0, 6 × PASS, `DOTNET … failed=0 skipped=0 desktopExcluded=110`, `GATE PASS`. Zapisać polecenie, exit, commit, liczby, ścieżkę logu i `-LogDir`; każdy czerwony test nazwać z jego wpisem DW.

**Record (Dev 2.4, ALDER, 2026-12-03; verification stage off, so this is the evidence):**
- `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` -- exit 0 (about 33 s), 11 × `PASS selftest`, `SELFTEST PASS (11 cases)`; ran on the working tree before commit `8f32775` (the script is unchanged since).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` -- exit 0, 11 × `PASS selftest`, `SELFTEST PASS (11 cases)`; same tree.
- `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~RunGatesScriptTests"` -- exit 0, 6 of 6 passed. Red proof: with `--filter "Category!=Foo"` in the script the same run exited 2, 1 failed with the message `Not found: "--filter "Category!=Desktop""`; the temporary edit was reversed by hand (the file is new, so `git checkout` did not apply) and the run was green again (6 of 6). Final `git diff --quiet -- tools/run-gates.ps1` exit 0 after the commit.
- AST command of `single-source` (see above) -- exit 0, output `defs=18 moved=79` and nothing else.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.4 *> %TEMP%\mediastation-briefs\2.4-dev-test-1.log` -- exit 0, on commit `8f32775789e119fc781821c63ebea5846e4df7b6`: `PASS dotnet-test 96.6 s`, `PASS dotnet-list-desktop 1.4 s`, `PASS npm-ci 2.4 s`, `PASS npm-contracts 3.6 s`, `PASS npm-typecheck 2.3 s`, `PASS npm-test 16.9 s`, `DOTNET passed=5811 failed=0 skipped=0 desktopExcluded=110`, `GATE PASS`. Log: `%TEMP%\mediastation-briefs\2.4-dev-test-1.log`; `-LogDir` `%TEMP%\mediastation-briefs\2.4-gate\` holds the 6 step logs and `trx\MediaStation.App.Tests`, `trx\MediaStation.Core.Tests`. Red tests: none. `desktopExcluded=110` is the number of the Code Map.
- After the review patches (commit `fc3958dc560ccedab25f9a55f9f4c197894999d3`; the runs above were before them): both `-SelfTest` runs again exit 0, 11 × `PASS selftest`, `SELFTEST PASS (11 cases)`; `RunGatesScriptTests` 6 of 6 green; the AST command `defs=18 moved=79`, exit 0; stub runs with `-LogDir rel-gate-tmp` (relative; `GATE PASS`) and `-MutexName 'Local\a\b\c'` (`FAIL gate-mutex`, `GATE FAIL`, exit 1).
- Second full run, because the code changed: `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.4 *> %TEMP%\mediastation-briefs\2.4-dev-test-2.log` -- exit 0, on commit `fc3958dc560ccedab25f9a55f9f4c197894999d3`: 6 × `PASS` (`dotnet-test 95.9 s`, `dotnet-list-desktop 1.4 s`, `npm-ci 2.7 s`, `npm-contracts 3.5 s`, `npm-typecheck 2.2 s`, `npm-test 17.1 s`), `DOTNET passed=5811 failed=0 skipped=0 desktopExcluded=110`, `GATE PASS`. Log: `%TEMP%\mediastation-briefs\2.4-dev-test-2.log`; `-LogDir` `%TEMP%\mediastation-briefs\2.4-gate\` (overwritten by this run). Red tests: none.
- `tools/check-checks-module.ps1` was not run in dev (see the note above); the Epic Lead's merge check runs it.

**Live (not-applicable: live checks off):**
- Brak pozycji żywych w tym tickecie: bramka nie dotyka pulpitu ani konta. Testy `Category=Desktop`, `run-all-check-selftests.ps1` i `tools/check-*` żywe -- `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: built (Dev 2.4, 2026-12-03, ran on ALDER (B760 Pro RS/D4); route `full`, review `thorough` with 4 lenses). Follow-up review recommended: `false` (0 high, 0 medium patched; 7 low patched).

- Implemented: `tools/run-gates.ps1` (gate L0-L2: mutex, 6 steps, TRX counts, `desktopExcluded` from the test list, report, exit code, `-SelfTest` with 11 cases on stubs), `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` (6 tests), an `Update` line under DW-347 (stays `open`, partial closure).
- Review: 24 findings (low 20, false 2, maybe-false 2); 7 patches applied by Dev 2.4 (relative `-LogDir`, null lock and mutex errors, measured wait seconds, UTF-8 log tail, help text, tighter `GATE` assertions); 1 deferred (no `Discovered` line when no Desktop test exists, medium unverified); 15 rejected with reasons in the triage log.
- Verification: see `## Verification` (Record): self-tests in 5.1 and 7, class tests 6 of 6 with red proof, AST check, two full runs (`2.4-dev-test-1.log` on `8f32775`, `2.4-dev-test-2.log` on `fc3958d`), both `GATE PASS`.
- Residual risks: `-SelfTest` runs by hand only until ticket 7 wires it into `merge_checks`; the Desktop-count rule for the case of zero Desktop tests (deferred item).
- Below: the notes of the earlier plan session (history). Its "bez zmian kodu" holds for that session only.
- Bez zmian kodu. Bez pełnego biegu testów, więc bez logów `2.4-plan-test-<k>.log` i bez czerwonych testów do zapisania. Biegi tej sesji: `dotnet build` dwóch projektów testów (exit 0), listowania `--list-tests` (bez wykonania testów), jeden bieg celowany `FullyQualifiedName~ReleaseWorkflowTests` z `--report-xunit-trx` (13 passed, exit 0) i projekt próbny xUnit poza repo w `%TEMP%\mediastation-briefs\2.4-plan-probe\skipproj` (wynik TRX pominięć). Fakty w Code Map.
- Render skilla: pierwszy `render_skill.py` dał `[WinError 5]` przy publish rename; powtórzony przez `tools/render-skill-retry.py` (AGENTS.md).
- Decyzje `(auto)`: w Design Notes (domyślny `-Ref local`, każdy krok biegnie mimo FAIL wcześniejszego, limity 60 min kroku i 120 min mutexu, `NotRunnable` liczy się jako `skipped`, `failed>0` daje kod 1, nazwy kroków). `check-checks-module.ps1` nie biegnie w etapie dev (przypadki pulpitu do ticketu 6); zastępuje go polecenie AST na liście `$moved`.
