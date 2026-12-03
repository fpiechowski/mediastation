---
title: 'tools/run-gates.ps1: L0–L2, raport i kod wyjścia (tracer)'
type: feature
ticket: '4'
created: '2026-12-03'
status: ready-for-dev
baseline_revision: '4f0e24542f6880b73c99bf76f7d0e6a962906575'
route: full
route_source: pinned
risk: medium
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/tools/run-all-check-selftests.ps1'
  - '{project-root}/tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs'
warnings: []
deferred: []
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
- [ ] `tools/run-gates.ps1` -- nowy skrypt według Boundaries i macierzy I/O: blok pomocy (`.SYNOPSIS`, `.DESCRIPTION` z krokami, raportem, kodem wyjścia i mutexem, `.PARAMETER`, `.EXAMPLE`), parametry, mutex, jedna uporządkowana tabela kroków, runner kroków, parser TRX, parser listy, `Invoke-EdgeStep` i `Invoke-MapStep`, raport, kod wyjścia, `-SelfTest` z 11 przypadkami macierzy -- tracer AD-20, R8, R10.
- [ ] `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` -- nowa klasa (bez cechy `Desktop`), czyta `tools/run-gates.ps1` i sprawdza: (a) polecenie kroku `dotnet-test` ma `--filter "Category!=Desktop"`, a każde polecenie z `Category=Desktop` ma `--list-tests`; (b) nazwy kroków w kolejności deklaracji to dokładnie `dotnet-test`, `dotnet-list-desktop`, `npm-ci`, `npm-contracts`, `npm-typecheck`, `npm-test`; (c) `Invoke-EdgeStep` i `Invoke-MapStep` mają po jednej definicji i po jednym wywołaniu, w tej kolejności, oba po deklaracji ostatniego kroku i przed literałem `DOTNET passed=`; (d) trzy literały raportu: `'{0} {1} {2} s'`, `'DOTNET passed={0} failed={1} skipped={2} desktopExcluded={3}'`, `GATE PASS` i `GATE FAIL`; (e) domyślna nazwa mutexu to `Local\MediaStation.Gate`; (f) plik to czyste ASCII; (g) w skrypcie nie ma `msedge`, `MediaStation.exe`, `MediaStation.App.exe`, `run-all-check-selftests` ani wywołania `check-<nazwa>.ps1` -- Verify 3 i 5, wzór `ReleaseWorkflowTests`.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- pod DW-347 dopisać jedną linię `Update` w formie istniejących linii (data dnia biegu, `(auto)`, `Dev 2.4`, maszyna z polecenia identyfikacji z AGENTS.md): bramka `tools/run-gates.ps1` liczy pominięcia z TRX i daje kod różny od 0 przy `skipped>0`; wpis zostaje `open` do ticketu 7 (`merge_checks` woła bramkę) -- ślad częściowego zamknięcia.
- [ ] `_bmad-output/initiative-headless-tests/tickets/epic-bramka-i-ci/tickets/story-tools-run-gates-ps1-l0l2-raport-i-kod-wyjscia-tracer-plan.md` (`## Implementation Notes`, `## Verification`) -- zapisać rekord poleceń (polecenie, exit, commit, liczby, ścieżka logu) i każdy czerwony test pełnego biegu z jego wpisem DW (nowy wpis DW dla testu czerwonego, który nie ma wpisu).

**Acceptance Criteria:**
- Given drzewo z zadaniami, when biegnie `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest`, a potem `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest`, then każdy bieg daje exit 0, `PASS selftest <przypadek>` dla 11 przypadków i `SELFTEST PASS (11 cases)`, a wynik przypadku all-pass zawiera `GATE PASS`, a przypadków skipped i step-fail `GATE FAIL` i exit ≠ 0 (Verify 1, 4).
- Given drzewo z zadaniami na ALDER, when biegnie raz `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.4`, then wynik ma `PASS <krok>` dla 6 kroków, `DOTNET passed=<n> failed=0 skipped=0 desktopExcluded=110` (110 = liczba policzona w Code Map; inna wartość tylko wtedy, gdy zmieniła się liczba testów Desktop, z wyjaśnieniem w planie), `GATE PASS`, exit 0, a `-LogDir` ma 6 logów kroków i pliki TRX obu projektów (Verify 2).
- Given zbudowane drzewo, when biegnie `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~RunGatesScriptTests"`, then exit 0 i wszystkie testy klasy zielone; przy tymczasowej zmianie filtra w skrypcie na `Category!=Foo` ten sam bieg pada z komunikatem o filtrze, a po `git checkout -- tools/run-gates.ps1` przechodzi (Verify 3; zmiana nie zostaje w commicie).
- Given `tools/run-gates.ps1`, when polecenie AST z `## Verification` porównuje jego funkcje z listą `$moved` z `tools/check-checks-module.ps1:125`, then wynik jest pusty (reguła `single-source` przejdzie przy kontroli scalenia).

## Implementation Notes

## Plan Change Log

## Review Triage Log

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

**Live (not-applicable: live checks off):**
- Brak pozycji żywych w tym tickecie: bramka nie dotyka pulpitu ani konta. Testy `Category=Desktop`, `run-all-check-selftests.ps1` i `tools/check-*` żywe -- `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: ready-for-dev (halt po planowaniu, zgodnie z poleceniem `2.4 full. Halt after planning.`). Sesja planu ran on ALDER (B760 Pro RS/D4, Windows 11 Home), 2026-12-03, na `4f0e24542f6880b73c99bf76f7d0e6a962906575` (przodek HEAD, sprawdzone). Route `full` (pinned), risk `medium` (z ticketu; badanie nie dało powodu do podniesienia).

- Bez zmian kodu. Bez pełnego biegu testów, więc bez logów `2.4-plan-test-<k>.log` i bez czerwonych testów do zapisania. Biegi tej sesji: `dotnet build` dwóch projektów testów (exit 0), listowania `--list-tests` (bez wykonania testów), jeden bieg celowany `FullyQualifiedName~ReleaseWorkflowTests` z `--report-xunit-trx` (13 passed, exit 0) i projekt próbny xUnit poza repo w `%TEMP%\mediastation-briefs\2.4-plan-probe\skipproj` (wynik TRX pominięć). Fakty w Code Map.
- Render skilla: pierwszy `render_skill.py` dał `[WinError 5]` przy publish rename; powtórzony przez `tools/render-skill-retry.py` (AGENTS.md).
- Decyzje `(auto)`: w Design Notes (domyślny `-Ref local`, każdy krok biegnie mimo FAIL wcześniejszego, limity 60 min kroku i 120 min mutexu, `NotRunnable` liczy się jako `skipped`, `failed>0` daje kod 1, nazwy kroków). `check-checks-module.ps1` nie biegnie w etapie dev (przypadki pulpitu do ticketu 6); zastępuje go polecenie AST na liście `$moved`.
