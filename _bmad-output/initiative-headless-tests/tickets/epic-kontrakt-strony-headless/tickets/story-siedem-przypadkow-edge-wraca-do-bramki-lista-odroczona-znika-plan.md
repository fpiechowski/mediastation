---
title: 'Siedem przypadków Edge wraca do bramki: lista odroczona znika, SKIP = FAIL (zamyka DW-409)'
type: feature
ticket: '7'
created: '2026-12-06'
status: ready-for-dev
baseline_revision: 'b635c44149c3d7fc6878a8124ac880864b6415f7'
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

**Problem:** Bramka dalej pomija 7 przypadków Edge headless z `tools/check-checks-module.ps1`: pod `-NoDesktop` dostają `CASE SKIP <przypadek>: deferred DW-409`, `run-gates.ps1` uznaje ten powód za dozwolony, a `deferred=14` w linii `CHECKS` nie jest FAIL. Ticket 4.6 naprawił te przypadki (port 0, `Select-CdpPageTarget`), więc odroczenie nie ma już powodu, a DW-409 jest dalej `open`.

**Approach:** Lista `$deferredEdgeCases` zostaje pustym literałem `@()`, a 7 przypadków biegnie pod `-NoDesktop` jak przypadki czyste. Brak `msedge.exe` to `CASE FAIL`, nigdy `SKIP`. `run-gates.ps1` usuwa powód `deferred DW-409` z `$allowedSkipReasons` i daje FAIL kroku przy `DEFERRED excluded` większym od 0. Zaślepki self-testu bramki dostają 0, wpis DW-409 dostaje `status: resolved`.

## Boundaries & Constraints

**Always:**
- `tools/check-checks-module.ps1`: jedna linia `$deferredEdgeCases = @()` na najwyższym poziomie (jedno przypisanie; strażnik AST i test potykacza `RunGatesScriptTests` czytają ten literał). Lista `$edgeHeadlessCases` (7 nazw) zostaje bez zmian i jest jedynym źródłem nazw przypadków Edge.
- `Invoke-EdgeHeadlessCases` nie ma gałęzi `$NoDesktop` ani wywołania `Write-CaseResult … -Result SKIP`. Brak `msedge.exe` (wynik `Get-CheckEdgeExe` równy `''`) to `Report -Name <przypadek> -Ok $false -Detail 'msedge.exe not found'` dla każdej z 7 nazw, w każdym biegu (zwykły, `-NoDesktop`, `-EdgeOnly`). Przełącznik `-MissingEdgeIsFailure` znika. Na końcu funkcji każda z 7 nazw bez linii w `$caseLedger` dostaje `CASE FAIL` z powodem `no result` (dziś robi to tylko gałąź `-EdgeOnly`; przenieść do funkcji). Start Edge, port 0, `DevToolsActivePort`, `Select-CdpPageTarget` i sprzątanie zostają jak po 4.6.
- Gałąź `if ($NoDesktop)` przed strażnikiem AST wypisuje tylko 8 linii `CASE SKIP <przypadek>: -NoDesktop`. Linie końcowe pod `-NoDesktop` zostają obie: `NODESKTOP excluded=8` i `DEFERRED excluded=0` (`$deferredEdgeCases.Count`).
- `-EdgeOnly` działa jak po 4.6 (7 linii `CASE`, kod 0 albo 1). `-EdgeOnly -NoDesktop` dalej odmawia (kod 1, bez linii `CASE`, linia zaczyna się od `FAILED: -EdgeOnly and -NoDesktop`), ale z prawdziwym powodem: `-EdgeOnly` nie ma przypadków pulpitu, więc `-NoDesktop` nic nie zmienia.
- Nowe przypadki self-testu (biegną zawsze, także pod `-NoDesktop`): `edge-cases-never-skip` (AST funkcji `Invoke-EdgeHeadlessCases`: brak wywołania `Write-CaseResult` i brak zmiennej `$NoDesktop`); próbka strażnika `empty-deferred-list` w `$branchProbes` (`$desktopCases = @('a')`, `$deferredEdgeCases = @()` i wywołanie `a` w gałęzi: 0 problemów).
- Przypadek `write-case-result-form` bierze w miejsce powodu `deferred DW-409` powód neutralny (np. `some reason`), bo ten powód nie jest już powodem kodu.
- `tools/run-gates.ps1`: `$allowedSkipReasons = @('-NoDesktop')`. Linia `CASE SKIP <przypadek>: deferred DW-409` to więc FAIL kroku (komunikat „not an allowed skip”). `DEFERRED excluded=<n>` z n > 0 to FAIL kroku z powodem, który zawiera `DEFERRED excluded=<n>` i słowa `no Edge case may be deferred`; brak linii `DEFERRED` dalej daje FAIL. Porównanie DW-428 dla `deferred DW-409` (dziś `:978`) znika; porównanie dla `-NoDesktop` zostaje. Linia `CHECKS` dalej drukuje sumę `deferred=`.
- Zaślepki self-testu bramki: domyślnie `DEFERRED excluded=0` i 0 linii `deferred DW-409`. Przypadki `all-pass`, `pure-fail`, `no-nodesktop-line`, `case-fail-exit-zero` oczekują `deferred=0`; `all-pass` i `case-fail-exit-zero` oczekują `RUNNER check … skipped=16`; `all-pass` traci `FileHas` z `stub-deferred-case-1`. `deferred-count-mismatch` zamienia się na `deferred-above-zero` (`[7]` drukuje `DEFERRED excluded=1`). Nowy przypadek `deferred-skip-line` (`[7]` drukuje jedną linię `CASE SKIP stub-deferred-case-1: deferred DW-409` i `DEFERRED excluded=0`). `no-deferred-line` i `no-host` bez zmian oczekiwań.
- Teksty pomocy obu skryptów i komentarze zgadzają się z kodem (opis `-NoDesktop`, przypadków `fetch-interceptor-live-*`, `$allowedSkipReasons`, linii `CHECKS`, DW-428). Zdanie „Exit code 0 = …” w pomocy `run-gates.ps1` i jego kopia w `RunGatesScriptTests` mówią tylko o powodzie `-NoDesktop`.
- `RunGatesScriptTests`: asercja literału `$allowedSkipReasons = @('-NoDesktop')` i nowe zdanie pomocy. Testy potykacza (`The_deferred_list_*`) bez zmian i zielone. `RunGatesSelfTestTests`: `MinimumCases = 50` z komentarzem o 4.7.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`, wpis DW-409: `status: open` → `status: resolved` i nowa linia `Update 2026-12-06 (auto), Dev 4.7 (epic-kontrakt-strony-headless), ran on ALDER (…): zamknięte …` z odsyłaczem do ticketu 4.7 i do pełnego hasha commitu kodu. Inne linie wpisu i wpis DW-419 bez zmian.
- Pliki `.ps1` zostają ASCII, CRLF w drzewie roboczym, bez BOM. `run-gates.ps1` nie ma słowa `msedge` (test `The_script_starts_no_app_no_browser_and_no_live_check`). Edycje przez narzędzie PowerShell albo skrypt w pliku poza repo; po każdej edycji `git diff --stat` (AGENTS.md, „Known pitfalls”).

**Never:**
- Krok `npm-test-edge`, `Invoke-EdgeStep`, linia `EDGE`, `$vitestStepRunners`, `$runnerOrder` (ticket 8). Wpis DW-410 (budżet bramki i limity). DW-464, DW-465.
- Pliki ticketu 4.5 (`web/page/edge/*`, `tools/l3-*.mjs`), `tools/cdp.mjs`, `tools/MediaStation.Checks.psm1`, `tools/coverage-map.json`, `tools/test-coverage-map.ps1`, `tools/coverage-map.schema.md`, ADR `tools/adr-gate-nodesktop-skips-headless-edge-cases.md`, architektura.
- Drugi test potykacza; podział list `-NoDesktop` (zrobił 3.21); zmiana `Get-NoDesktopBranchProblems`.
- Tekst innych wpisów DW niż DW-409.
- Edge z oknem, konto Netflix, żywy check `tools/check-*`, aplikacja MediaStation, bieg `check-checks-module.ps1` bez `-NoDesktop` i bez `-EdgeOnly` (przypadki pulpitu), testy `Category=Desktop`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Bramka, Edge jest | `check-checks-module.ps1 -NoDesktop`, 5.1 i 7, ALDER z Edge 158 | 7 × `CASE PASS` nazw `$edgeHeadlessCases`, 8 × `CASE SKIP …: -NoDesktop`, 0 linii `deferred DW-409` i `msedge.exe not found`, `NODESKTOP excluded=8`, `DEFERRED excluded=0`, kod 0 | — |
| Bramka, brak Edge | `-NoDesktop` w procesie z `ProgramFiles`, `ProgramFiles(x86)`, `LOCALAPPDATA` na pustym katalogu | 7 × `CASE FAIL` z `msedge.exe not found`, 0 `CASE SKIP` z innym powodem niż `-NoDesktop`, kod 1 | — |
| Edge pada w trakcie | wyjątek w bloku Edge po części przypadków | `CASE FAIL fetch-interceptor-live` i `CASE FAIL <nazwa>` z linią szczegółu `no result` dla każdej z 7 nazw bez linii; sprzątanie w `finally` | — |
| `-EdgeOnly -NoDesktop` | oba przełączniki | linia `FAILED: -EdgeOnly and -NoDesktop …` z nowym powodem, 0 `CASE`, kod 1 | — |
| Strażnik AST | `$deferredEdgeCases = @()` | 0 problemów (`nodesktop-cases-in-branch`, próbka `empty-deferred-list`) | — |
| Strażnik AST, lista usunięta | brak przypisania `$deferredEdgeCases` | problem `missing-list` (próbka bez zmian) | — |
| Bramka, `deferred` > 0 | zaślepka `[7]`: `DEFERRED excluded=1` | `FAIL check-checks-module [7]` z `DEFERRED excluded=1`, `PASS … [5.1]`, `CHECKS … deferred=1`, `GATE FAIL` | — |
| Bramka, linia odroczenia | zaślepka `[7]`: `CASE SKIP stub-deferred-case-1: deferred DW-409`, `DEFERRED excluded=0` | `FAIL check-checks-module [7]`, `is not an allowed skip`, `GATE FAIL` | — |
| Bramka, brak linii | zaślepka bez `NODESKTOP` albo bez `DEFERRED` w `[5.1]` | FAIL kroku `[5.1]` jak dziś | — |
| Bramka, zielona | zaślepka `all-pass` | `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=0`, `RUNNER check passed=14 failed=0 skipped=16`, `GATE PASS` | — |

</intent-contract>

## Code Map

- `tools/check-checks-module.ps1` (2125 linii, ASCII, CRLF) -- pomoc: przypadki `fetch-interceptor-live-*` `:81-87`, `select-cdp-page-target-*`/`edge-cases-list` `:88-91`, strażnik `:122-126`, `-EdgeOnly` `:130-133`, `-NoDesktop` `:135-141`, `.PARAMETER NoDesktop` `:145-147`, `.PARAMETER EdgeOnly` `:155-156`. Listy `:177-195` (`$deferredEdgeCases` `:184-189`; `$edgeHeadlessCases` `:190-195` bez zmian). `Get-ConstantStringList` `:245-261` daje pustą tablicę dla `@()`; `Get-NoDesktopBranchProblems` `:263-320` bez zmian. `Invoke-EdgeHeadlessCases` `:347-437` (gałąź `$NoDesktop` `:353`, `SKIP`/`-MissingEdgeIsFailure` `:350-358`). `-EdgeOnly` `:439-452` (uzupełnienie `no result` `:448` przenieść do funkcji). `-NoDesktop` `:453-456` (usunąć `:455`). `edge-cases-list` `:464-477`. `$branchProbes` `:480-498`. `write-case-result-form` `:1530-1538` (powód `deferred DW-409` w `:1533`, `:1538`). Przypadki `-EdgeOnly` `:1800-1831` (oczekiwanie linii `FAILED: -EdgeOnly and -NoDesktop*` zostaje). Wywołanie `Invoke-EdgeHeadlessCases` `:1881-1882` (komentarz „With -NoDesktop it starts nothing” poprawić). Linie końcowe `:2117-2121`.
- `tools/run-gates.ps1` (1439 linii, ASCII, CRLF) -- pomoc `:9`, `:57-60`, `:86-89`, `:97-98`, `:102`; `$allowedSkipReasons` `:200-202`; komentarz `$noDesktopCheck` `:220`; zaślepka czystych checków `:684-695`; `Invoke-GateStep`: linie końcowe `:946-960` (tu FAIL dla `deferred` > 0), pominięcia i DW-428 `:966-979` (usunąć `:978`); przypadki self-testu `:1152` (`all-pass`), `:1167`, `:1168`, `:1199-1202`, `:1205`; linia `CHECKS` `:1415-1421` (komentarz `:1419`). `Invoke-EdgeStep` `:1396` i `$vitestStepRunners` `:203-207`: nie zmieniać.
- `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` -- zdanie pomocy `:135`, `:146`; literał `$allowedSkipReasons` `:191`; potykacz `:199-247` bez zmian (przypadki `l3-and-names`, `l3-and-empty-list`, `l3-and-empty-list-in-one-line`).
- `tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs:18-20` -- `MinimumCases` 49 → 50 (jeden nowy przypadek, `deferred-skip-line`).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:4460-4468` -- wpis DW-409 (LF, `eol=lf`). Rejestr nie ma czytnika `status` w kodzie (`dw_number.py` liczy tylko numery).
- Tylko do odczytu: `tools/MediaStation.Checks.psm1` (`Get-CheckEdgeExe`, `Select-CdpPageTarget`, `Write-CaseResult`), `tools/adr-gate-nodesktop-skips-headless-edge-cases.md`, plan 4.6 (`story-dw-409-…-plan.md`).

## Tasks & Acceptance

**Execution:**
- [ ] `tools/check-checks-module.ps1` -- `$deferredEdgeCases = @()` z nowym komentarzem; `Invoke-EdgeHeadlessCases` bez gałęzi `$NoDesktop` i bez `SKIP`, brak Edge = FAIL, uzupełnienie `no result` na końcu funkcji; `-EdgeOnly` bez `-MissingEdgeIsFailure`; nowy powód odmowy `-EdgeOnly -NoDesktop`; gałąź `-NoDesktop` tylko z liniami pulpitu; przypadki `edge-cases-never-skip` i próbka `empty-deferred-list`; neutralny powód w `write-case-result-form`; pomoc i komentarze. -- verify (1), (3), (4), (5).
- [ ] `tools/run-gates.ps1` -- `$allowedSkipReasons = @('-NoDesktop')`; FAIL kroku przy `DEFERRED excluded` > 0; bez porównania DW-428 dla `deferred DW-409`; zaślepki z 0; przypadki `deferred-above-zero` i `deferred-skip-line`; oczekiwania `deferred=0` i `skipped=16`; pomoc i komentarze. -- verify (1), (2), (5).
- [ ] `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs`, `tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs` -- literał, zdanie pomocy, `MinimumCases = 50`. -- verify (4), (6).
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-409 `status: resolved` i linia `Update` z hashem commitu kodu (osobny commit po commicie kodu). -- verify (6).
- [ ] Ten plan -- zapis komend, kodów, commitu, czasów kroków i logów w `## Verification`. -- dowód i czas bramki (AD-20).

**Acceptance Criteria:**
- Given gałąź z całą zmianą na ALDER, when biegnie `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.7`, then `GATE PASS`, kod 0, linia `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=0`, linia `RUNNER check passed=… failed=0 skipped=16`, a logi `check-checks-module-5.1.log` i `check-checks-module-7.log` mają po 7 linii `CASE PASS` nazw `$edgeHeadlessCases` i 0 linii z `deferred DW-409` lub `SKIP fetch-interceptor-live`.
- Given gałąź z całą zmianą, when biegnie `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` i to samo w `pwsh`, then `SELFTEST PASS` w obu, z przypadkami `deferred-above-zero`, `deferred-skip-line`, `no-deferred-line` i `no-nodesktop-line` jako `PASS selftest <case>`.
- Given proces `pwsh` z `ProgramFiles`, `ProgramFiles(x86)` i `LOCALAPPDATA` na pustym katalogu, when biegnie w nim `tools/check-checks-module.ps1 -NoDesktop`, then kod 1, 7 linii `CASE FAIL <nazwa>` nazw `$edgeHeadlessCases` z `msedge.exe not found` pod nimi i 0 linii `CASE SKIP` z powodem innym niż `-NoDesktop`; `git status` bez zmian.
- Given gałąź z całą zmianą, when biegnie `git grep -n "deferred DW-409" -- tools`, then każde trafienie to komentarz historyczny albo przypadek ujemny self-testu bramki (`deferred-skip-line`), a `git grep -n "^\$deferredEdgeCases = @()" -- tools/check-checks-module.ps1` daje jedno trafienie.
- Given gałąź z całą zmianą, when wpis DW-409 jest czytany w `deferred-work.md`, then ma `status: resolved` i linię `Update 2026-12-06` z `4.7` i pełnym hashem commitu kodu, a reszta pliku poza tym wpisem jest bez zmian (`git diff`).

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

- Decision (2026-12-06 (auto), Plan 4.7): brak `msedge.exe` to FAIL w każdym biegu, nie tylko w bramce (AD-19: „brak `msedge.exe` to FAIL bramki, a nie pominięcie”; AD-20 wiąże tę regułę z przypadkami Edge). Jedna ścieżka bez `SKIP` jest prostsza i daje się sprawdzić z AST (`edge-cases-never-skip`); przełącznik `-MissingEdgeIsFailure` z 4.6 traci sens.
- Decision (2026-12-06 (auto), Plan 4.7): `-EdgeOnly -NoDesktop` dalej odmawia (kontrakt 4.6 i przypadek `edge-only-refuses-nodesktop` bez zmian), tylko z nowym powodem: po 4.7 `-NoDesktop` nie pomija przypadków Edge, a `-EdgeOnly` nie ma przypadków pulpitu.
- Decision (2026-12-06 (auto), Plan 4.7): uzupełnienie `no result` biegnie w każdym biegu, bo w bramce wyjątek przy starcie Edge zostawiłby dziś 6 nazw bez linii; każda z 7 nazw ma więc zawsze jedną linię `CASE` w `cases.jsonl`.
- Decision (2026-12-06 (auto), Plan 4.7): wpis DW-409 dostaje `status: resolved`, jak każe ticket (e) i brief, choć rejestr ma zwykle `done` (259) albo `closed` (20); żaden skrypt nie czyta pola `status`.
- Decision (2026-12-06 (auto), Plan 4.7): obok `deferred-above-zero` (opis (d)) nowy przypadek `deferred-skip-line`, bo verify (2) wymaga dowodu, że linia `CASE SKIP <przypadek>: deferred DW-409` daje FAIL kroku; bez porównania DW-428 dla tego powodu nic innego tego nie sprawdza.
- Czas kroku (AD-20, „Czas bramki”; zatwierdzony (auto) w Notes epiki): kroki `check-checks-module [5.1]` i `[7]` rosną o jeden bieg przypadków Edge. Plan 4.6 zmierzył `-EdgeOnly` 7 s (5.1) i 10 s (7); wynik planu 4.7 w `## Verification` (Record, plan). Dev zapisuje czas obu kroków z biegu bramki i porównuje z 4.6 (44,4 s i 39,2 s).
- Szkic progu w `Invoke-GateStep` (szczegóły należą do dev):
  ```powershell
  elseif ($deferred -gt 0) {
      $ok = $false
      $reason = (@($reason) + ('the line "DEFERRED excluded={0}": no Edge case may be deferred (DW-409 is closed)' -f $deferred) | Where-Object { $_ -ne '' }) -join '; '
  }
  ```

## Verification

**Commands:**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` i `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` -- expected: kod 0; 7 × `CASE PASS` nazw `$edgeHeadlessCases`; `CASE PASS` dla `edge-cases-never-skip`, `edge-cases-list`, `nodesktop-cases-in-branch`, `nodesktop-branch-rule`, `edge-only-refuses-nodesktop`, `edge-only-without-edge-fails`, `write-case-result-form`; 8 × `CASE SKIP …: -NoDesktop` i żadnego innego `SKIP`; `NODESKTOP excluded=8`, `DEFERRED excluded=0`; zapisać czas każdej edycji.
- `powershell … -File tools/check-checks-module.ps1 -EdgeOnly` i to samo w `pwsh` -- expected: kod 0, 7 × `CASE PASS`, 0 `SKIP`/`FAIL`.
- `pwsh -NoProfile -Command "$e = Join-Path $env:TEMP ('no-edge-' + [guid]::NewGuid()); New-Item -ItemType Directory $e | Out-Null; $env:ProgramFiles = $e; ${env:ProgramFiles(x86)} = $e; $env:LOCALAPPDATA = $e; & ./tools/check-checks-module.ps1 -NoDesktop; exit $LASTEXITCODE"` -- expected: kod 1, 7 × `CASE FAIL <nazwa Edge>` z `msedge.exe not found`, 0 `CASE SKIP` z powodem innym niż `-NoDesktop`. Inne `CASE FAIL` w tym biegu (przez zmienione `LOCALAPPDATA`) zapisać, ale nie są celem.
- Po biegach z Edge: `@(Get-CimInstance Win32_Process -Filter "Name='msedge.exe'" | Where-Object CommandLine -like '*check-fetch-live-*').Count` -- expected: `0`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` i `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` -- expected: `SELFTEST PASS (50 cases)` w obu.
- `git grep -n "deferred DW-409" -- tools`, `git grep -n "^\$deferredEdgeCases = @()" -- tools/check-checks-module.ps1`, `git grep -n "msedge" -- tools/run-gates.ps1` -- expected: jak w AC; ostatnie bez trafień.
- `git diff --stat b635c44149c3d7fc6878a8124ac880864b6415f7` -- expected: tylko `tools/check-checks-module.ps1`, `tools/run-gates.ps1`, oba pliki testów, `deferred-work.md` i ten plan; pliki `.ps1` ASCII, bez BOM (bajty).
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.7` -- expected: jak w AC 1; zapisać czas kroków `check-checks-module [5.1]` i `[7]`. Bramka biegnie `dotnet test MediaStation.slnx --filter "Category!=Desktop"` raz (krok `dotnet-test`, w nim `RunGatesScriptTests` i części `RunGatesSelfTest*`), więc osobnego `dotnet test` nie ma.
- Każdy pełny bieg testów: całe wyjście do `%TEMP%\mediastation-briefs\4.7-<etap>-test-<k>.log`; ścieżkę, kod wyjścia, commit i nazwę każdego czerwonego testu zapisać w planie.

**Record (plan, ALDER B760 Pro RS/D4, Windows 11 Home, 2026-12-06, commit `b635c44149c3d7fc6878a8124ac880864b6415f7`, stan bazowy bez zmian kodu; logi w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\`):**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop`: kod 0, 46,2 s; 190 `CASE PASS`, 15 `CASE SKIP` (8 `-NoDesktop`, 7 `deferred DW-409`), 0 `CASE FAIL`; `4.7-plan-test-1.log`. Brak czerwonych testów.
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop`: kod 0, 40,9 s; te same liczby; `4.7-plan-test-2.log`. Brak czerwonych testów.
- `powershell … -File tools/check-checks-module.ps1 -EdgeOnly`: kod 0, 6,6 s; 7 `CASE PASS`, 0 `SKIP`, 0 `FAIL`; `4.7-plan-test-3.log`. `pwsh … -EdgeOnly`: kod 0, 8,6 s; tak samo; `4.7-plan-test-4.log`. Szacunek czasu kroku po zmianie: `[5.1]` ok. 53 s, `[7]` ok. 50 s (bieg `-NoDesktop` plus bieg przypadków Edge), przyrost bramki ok. 15 s.
- Po biegach z Edge: 0 procesów `msedge.exe` z `check-fetch-live-` w linii poleceń.

**Live (not-applicable: live checks off):**
- Przypadki pulpitu `check-checks-module.ps1` (bieg bez `-NoDesktop` i bez `-EdgeOnly`): `not-applicable`, powód `live checks off`. Żywe checki z `Start-FetchInterceptor` (`check-hotfix-driver`, `check-smoke`, `check-supervise`): `not-applicable`, powód `live checks off`. Headless Edge w przypadkach Edge to L4 na profilu tymczasowym, nie żywy check (AD-18, AD-19).

## Auto Run Result

Status: ready-for-dev. Etap plan (bmad-build-auto, route `full`, `Halt after planning.`), ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `b635c44149c3d7fc6878a8124ac880864b6415f7`, 2026-12-06.

- Plan sprawdzony wobec standardu „Ready for Development”: zadania z plikami i akcjami, kolejność według zależności (check, bramka, testy C#, rejestr, plan), AC w Given/When/Then na wyjściu bramki, self-testu bramki, `check-checks-module.ps1` i `git grep`, bez TBD.
- Ticket sprawdzony wobec AD-19, AD-20 i AD-22 (stan 2026-12-06): zgodny (AD-19 „brak `msedge.exe` to FAIL bramki”; AD-20 „`deferred` większe od 0 to FAIL” od tej epiki, dozwolone pominięcia tylko `-NoDesktop`). Braki tekstu AD: (1) AD-20 („`-NoDesktop`”, „Pominięcia każdego runnera”, linia `CHECKS`) opisuje dalej stan przejściowy (`deferred=14`, powód `deferred DW-409`); po scaleniu 4.7 to historia. (2) AD nie mówi, czy brak Edge poza bramką (bieg z oknem) to FAIL; plan wybiera FAIL w każdym biegu (auto). (3) AD-20 i AD-22 nie nazywają przełącznika `-EdgeOnly` (jak w 4.6).
- Testy bazowe: `check-checks-module.ps1 -NoDesktop` kod 0 w 5.1 (46,2 s) i 7 (40,9 s), `-EdgeOnly` kod 0 w 5.1 (6,6 s) i 7 (8,6 s), 0 `CASE FAIL`; logi `4.7-plan-test-1.log` do `-4.log`. Kod produktu bez zmian.
- W świeżym worktree brakowało ignorowanego `_bmad/custom/config.user.toml` (`tickets.py find 4.7`: „no active initiative”); `find` przeszedł z folderem i plikiem ticketu, a plik skopiowany z głównego checkoutu (poza gitem).
- `followup_review_recommended: false` (ustawia go tylko Finalize kroku 4). `warnings`: brak. `deferred`: brak.
