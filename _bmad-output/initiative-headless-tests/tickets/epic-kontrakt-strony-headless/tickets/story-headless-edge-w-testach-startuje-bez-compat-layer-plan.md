---
title: 'Headless Edge w testach startuje bez __COMPAT_LAYER'
type: bugfix
ticket: '25'
created: '2026-12-11'
status: ready-for-dev
baseline_revision: '9d38bbe76600976c0047cab1a92844dc524d87e7'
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

**Problem:** Gdy powłoka wywołująca ma `__COMPAT_LAYER=DetectorsAppHealth` (powłoki agentów na ALDER od restartu 2026-12-11 07:30), `msedge.exe` uruchamia się ponownie, a pierwszy proces kończy się kodem 0. Harness L3 czeka na ten proces, więc każdy start daje `Edge exited (code 0) before DevToolsActivePort appeared`: `npm run test:edge` i `l3-mutation` są czerwone.

**Approach:** Oba launchery Edge, których używają testy i bramka (harness L3 w `web/page/edge/harness.ts` i przypadki Edge w `tools/check-checks-module.ps1`), dają procesowi Edge kopię środowiska bez `__COMPAT_LAYER`. Środowisko wywołującego zostaje bez zmian. Test na każdy launcher ustawia zmienną i sprawdza środowisko procesu potomnego.

## Boundaries & Constraints

**Always:**
- Maszyna: ALDER (sprawdzone 2026-12-11: `ALDER`, `B760 Pro RS/D4`). Live checks off, verification stage off.
- Najpierw test, potem poprawka: każdy nowy test biegnie raz na starej logice i jest czerwony jako asercja (nie błąd kompilacji, nie błąd importu). Plan zapisuje nazwę testu i komunikat asercji.
- Dowody `npm run test:edge` i bramki biegną ZE zmienną `__COMPAT_LAYER=DetectorsAppHealth` w powłoce wywołującej (nie usuwaj jej przed tymi komendami). Przed poprawką każda inna komenda z Edge usuwa zmienną w tej samej komendzie (PowerShell `Remove-Item Env:\__COMPAT_LAYER -ErrorAction SilentlyContinue; ...`, Bash `unset __COMPAT_LAYER; ...`).
- Każdy test, który ustawia zmienną, przywraca jej poprzednią wartość (albo jej brak) w `finally`.
- Nazwa zmiennej bez względu na wielkość liter (nazwy zmiennych w Windows).
- Kod L3 przechodzi `npm run typecheck` (`web/tsconfig.edge.json`); nowe sygnatury bez `any`.
- `tools/check-checks-module.ps1` biegnie w Windows PowerShell 5.1 i w pwsh 7 (bramka, krok 10): bez API tylko z pwsh 7 (np. `Start-Process -Environment`, `ProcessStartInfo.ArgumentList`).
- Pliki są CRLF. Edytuj narzędziem PowerShell albo skryptem w pliku; po każdej edycji `git diff --stat` i sprawdzenie, że zmieniły się tylko twoje linie (AGENTS.md, „Known pitfalls”).
- Nowy wpis DW dostaje placeholder `DW-NEW-4.25-<k>` (k od 1) w nagłówku i w każdym odwołaniu.

**Never:**
- Zmiana flag Edge, kodu w `src/`, żywych checków, `Start-CheckBrowser` i innych funkcji `tools/MediaStation.Checks.psm1` (Design Notes).
- Zmiana `tools/cdp.mjs`, `tools/cdp.test.mjs` (`openServiceProfile` już usuwa zmienną; ticket tylko potwierdza, że test jest zielony), `tools/run-gates.ps1`, `tools/coverage-map.json`, `.github/workflows/*.yml`, architektury, ADR, `AGENTS.md`.
- Nowy eksport modułu `MediaStation.Checks` (przypadek `import` porównuje eksporty ze stałą listą, l.1157-1163).
- Edge z oknem; uruchomienie aplikacji; żywy check `tools/check-*` (przebieg `tools/check-checks-module.ps1` to czysty check, nie żywy).
- Wpis DW-410 (budżet bramki, limity). Teksty starszych wpisów DW.
- `oversized` w `warnings`. Scalanie gałęzi.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Harness, zmienna ustawiona | `process.env.__COMPAT_LAYER = 'DetectorsAppHealth'`, `launchEdge({ tempRoot })` | `spawn` dostaje `options.env` bez klucza `__COMPAT_LAYER` (żadna wielkość liter); `process.env.__COMPAT_LAYER` po starcie to dalej `DetectorsAppHealth`; Edge startuje, `openFixture` działa, `errors` puste | — |
| Harness, stara logika | to samo na `baseline_revision` | test czerwony jako asercja: efektywne środowisko potomka (`options.env ?? process.env`) ma klucz `__COMPAT_LAYER` | wynik `launchEdge` (odrzucenie po wyjściu Edge z kodem 0) jest przechwycony, nie zostaje nieobsłużone odrzucenie |
| Harness, zmiennej brak | dziś w CI i na UM760 | te same polecenia i flagi Edge co dziś; środowisko potomka = środowisko wywołującego | — |
| Launcher PowerShell, zmienna ustawiona | `$env:__COMPAT_LAYER = 'DetectorsAppHealth'`, `$env:MS_COMPAT_PROBE = 'reached'`, zaślepka zamiast Edge | zaślepka nie widzi `__COMPAT_LAYER`, widzi `MS_COMPAT_PROBE=reached`; po wywołaniu `$env:__COMPAT_LAYER` to dalej `DetectorsAppHealth` | brak pliku zaślepki w 30 s to FAIL z powodem |
| Launcher PowerShell, stara logika | to samo na launcherze ze `Start-Process` | `CASE FAIL edge-start-drops-compat-layer`, szczegół: potomek widział `__COMPAT_LAYER=DetectorsAppHealth` | — |
| Bramka i `test:edge` ze zmienną | ALDER, zmienna w powłoce wywołującej | `GATE PASS`; `test:edge` 0 failed, 0 skipped | `FAIL gate-mutex` albo `gate-logdir` to could-not-run: nowy `-Ref` |

</intent-contract>

## Code Map

- `web/page/edge/harness.ts` -- nagłówek l.1-24 (co robi harness); `launchEdge` l.325-…: `spawn(edgePath, args, { stdio: 'ignore', windowsHide: true })` l.371 bez `env`, więc potomek dziedziczy `process.env`. Do `spawn` nie ma `await` (l.325-371): wywołanie `launchEdge` woła `spawn` synchronicznie. `execFileSync('powershell.exe', …)` w `edgeProcessesOf` (l.242) i `taskkill` (l.249) nie startują Edge: bez zmian.
- `web/page/edge/harness.edge.test.ts` -- `run`, `newRoot`, `afterEach` (l.19-36); `withVariable` dla `MS_FIXTURE_DIR` (l.39-49, wzór na zapis i przywrócenie zmiennej); `describe('L3 harness: a start that cannot work is a failure, and it cleans up')` (l.235-284); wzór podmiany modułu: `vi.doMock('vitest', …)`, `vi.resetModules()`, dynamiczny `import('./fixture-cases')`, w `finally` `vi.doUnmock` i `vi.resetModules()` (l.324-348, 4.23).
- `tools/check-checks-module.ps1` -- `.DESCRIPTION` z opisem przypadków Edge (l.80-91); `Wait-DevToolsActivePort` (l.339-354); `Invoke-EdgeHeadlessCases` (l.356-443): `Start-Process -FilePath $liveEdge -ArgumentList $liveArguments -PassThru -WindowStyle Hidden` (l.375), argumenty bez spacji (folder ASCII `check-fetch-live-<guid>`, l.366), sprzątanie po folderze `Stop-ProcessesUnder` w `finally` (l.432-438); przypadki `-EdgeOnly` jako dziecko tej edycji z wyjściem przez potok `2>&1 | ForEach-Object` (l.1949-1989), ostatni `edge-only-runs-the-seven-cases` (l.1983-1989); przypadek `import` (l.1157-1163).
- Wzór launchera bez zmiennej: `tools/bug23-monitor.ps1:1469-1479` (`Start-TrialEdge`: `ProcessStartInfo`, `UseShellExecute = $false`, `EnvironmentVariables.Remove('__COMPAT_LAYER')`) i `src/MediaStation.App/Hosts/Browser/BrowserProcess.cs:50-54`. Wzór w Node: `tools/cdp.mjs:404-406` (kopia `process.env`, `delete env.__COMPAT_LAYER`, `spawn(…, { env })`) i asercja `tools/cdp.test.mjs:1075`.
- `tools/MediaStation.Checks.psm1` -- `Join-CheckCommandLine` (l.1091-1095) nie jest eksportowany; `Start-CheckBrowser` (l.1145-…, `Start-Process` l.1159) startuje Edge z oknem tylko dla żywych checków. Bez zmian.
- Inne launchery sprawdzone (bez zmian): `tools/netflix-probe-common.mjs:246`, `tools/netflix-dump-screens.mjs:207`, `tools/osk-overlay-probe/run.mjs:772` już usuwają zmienną; `tools/l3-mutation.test.mjs` startuje `test:edge`, więc poprawka harnessu go obejmuje; `tools/probe-slow-netflix.test.mjs` ma zaślepkę przeglądarki; testy .NET nie startują Edge (`BrowserProcess` usuwa zmienną).

## Tasks & Acceptance

**Execution:**
- [ ] `web/page/edge/harness.edge.test.ts` -- nowy `describe('L3 harness: the environment of Edge (ticket 4.25)')` z jednym przypadkiem: zapis poprzedniej wartości `process.env.__COMPAT_LAYER`, ustawienie `DetectorsAppHealth`; `vi.doMock('node:child_process', …)` z `spawn`, który zapisuje `(command, args, options)` i woła prawdziwy `spawn`; `vi.resetModules()`, dynamiczny `import('./harness')`; `const starting = launchEdge({ tempRoot: newRoot() })` i od razu `starting.then(…, …)` (brak nieobsłużonego odrzucenia); asercje w tej kolejności: jedno wywołanie, polecenie to `msedge.exe`, klucze efektywnego środowiska (`options.env ?? process.env`) równe `__COMPAT_LAYER` bez względu na wielkość liter to `[]`, `process.env.__COMPAT_LAYER` to `DetectorsAppHealth`; potem `run = await starting`, `openFixture` (`browse.html`, `REPO_FIXTURES`), `run.errors` puste; `finally`: przywrócenie zmiennej, `vi.doUnmock('node:child_process')`, `vi.resetModules()` -- Verify 1 dla harnessu
- [ ] `tools/check-checks-module.ps1` -- przed `Invoke-EdgeHeadlessCases` funkcja skryptu `Start-HeadlessEdgeProcess` (`-FilePath`, `-ArgumentList [string[]]`), która zwraca proces; w tym kroku jej ciało to dzisiejsze wywołanie (`Start-Process -FilePath $FilePath -ArgumentList $ArgumentList -PassThru -WindowStyle Hidden`), a l.375 woła tę funkcję. Po `edge-only-runs-the-seven-cases` (l.1989), w tym samym bloku, przypadek `edge-start-drops-compat-layer`: folder ASCII `check-compat-<guid>` w `GetTempPath()`; zapis `$env:__COMPAT_LAYER` i `$env:MS_COMPAT_PROBE`, ustawienie `DetectorsAppHealth` i `reached`; zaślepka: host tej edycji (`(Get-Process -Id $PID).Path`) z `-NoProfile -NonInteractive -ExecutionPolicy Bypass -File <skrypt w folderze> <plik wyniku>`, skrypt zapisuje obie zmienne środowiska swojego procesu do pliku; czekanie na wyjście najwyżej 30 s; PASS, gdy zaślepka widzi brak `__COMPAT_LAYER` i `reached`, a `$env:__COMPAT_LAYER` po wywołaniu to `DetectorsAppHealth`; szczegół z trzema wartościami; `finally`: przywrócenie obu zmiennych (albo ich braku), usunięcie folderu; przypadek biegnie zawsze (bez gałęzi `-NoDesktop`, bez `SKIP`) -- szew dla Verify 1 w PowerShellu (Design Notes)
- [ ] (dowód czerwieni) -- commit obu testów na starej logice; biegi: `npx vitest run --config vitest.edge.config.ts page/edge/harness.edge.test.ts -t "environment of Edge"` (w `web/`, zmienna ustawiona) i `tools/check-checks-module.ps1 -NoDesktop` w pwsh 7 (zmienna usunięta w tej samej komendzie: przypadek ustawia ją sam); oba czerwone jako asercja; nazwy testów, komunikaty asercji, SHA commitu i logi w `## Verification` -- Verify 1, przypadek ujemny
- [ ] `web/page/edge/harness.ts` -- przed `spawn` (l.371) kopia `process.env` bez każdego klucza, którego `toUpperCase()` to `__COMPAT_LAYER`; `spawn(edgePath, args, { env, stdio: 'ignore', windowsHide: true })`; `process.env` bez zmian; jedno zdanie w nagłówku (l.1-24): proces Edge dostaje środowisko wywołującego bez `__COMPAT_LAYER`, bo z nią Edge uruchamia się ponownie, a pierwszy proces kończy się kodem 0 (4.25) -- poprawka harnessu
- [ ] `tools/check-checks-module.ps1` -- ciało `Start-HeadlessEdgeProcess`: `ProcessStartInfo` z `FileName`, `Arguments` = `$ArgumentList -join ' '` (jak dziś `Start-Process`; argumenty bez spacji), `UseShellExecute = $false`, `CreateNoWindow = $true`, `EnvironmentVariables.Remove('__COMPAT_LAYER')` gdy klucz jest (słownik bez względu na wielkość liter), `[System.Diagnostics.Process]::Start`; komentarz jak w `Start-TrialEdge`; w `.DESCRIPTION` (l.80-91) opis `Start-HeadlessEdgeProcess` i przypadku `edge-start-drops-compat-layer` -- poprawka launchera PowerShell
- [ ] ten plan -- komendy, kody wyjścia, commit i liczby w `## Implementation Notes` i `## Verification`; logi pełnych biegów w `C:/Users/fpiec/AppData/Local/Temp/mediastation-briefs/4.25-dev-test-<k>.log` z nazwami czerwonych testów

**Acceptance Criteria:**
- Given drzewo na `baseline_revision` z samymi nowymi testami, when biegną oba testy (harness ze zmienną, `check-checks-module.ps1 -NoDesktop`), then oba są czerwone jako asercja, a plan ma ich nazwy i komunikaty.
- Given drzewo po zmianie i `__COMPAT_LAYER=DetectorsAppHealth` w powłoce wywołującej, when biegnie `npm run test:edge` (w `web/`), then kod 0, 0 failed, 0 skipped, `passed` = liczba z biegu bazy bez zmiennej + 1, linia `EDGE version=`.
- Given to samo, when biegnie `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.25`, then `GATE PASS`, krok `node` (w tym `l3-mutation`) PASS, `CHECKS … failed=0 … deferred=0`, w logach `check-checks-module` obu edycji `CASE PASS` siedmiu przypadków Edge i `edge-start-drops-compat-layer`, a czas `check-checks-module` w obu edycjach nie rośnie więcej niż o 10 s wobec bramki merge'a 4.23 (`4.23-m-gate/`).
- Given drzewo po zmianie, when biegną `node --test tools/*.test.mjs`, `npm run typecheck`, `npm test` i `dotnet test MediaStation.slnx --filter "Category!=Desktop"`, then kod 0, 0 failed, `passed` nie mniejsze od bazy (`tools/cdp.test.mjs` zielony bez zmian).
- Given dowolny bieg testów, when test się kończy, then `__COMPAT_LAYER` i `MS_COMPAT_PROBE` w procesie testu mają wartości sprzed testu.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

- Próba planu (2026-12-11, ALDER, `baseline_revision`, zmienna `DetectorsAppHealth` w powłoce): harness L3 jest czerwony ze zmienną (`Edge exited (code 0) before DevToolsActivePort appeared`) i zielony bez niej. Przypadki Edge w PowerShellu (`-EdgeOnly`) są zielone ze zmienną w pwsh 7.7.1 i w Windows PowerShell 5.1: Edge uruchomiony ponownie pisze `DevToolsActivePort` w tym samym profilu, przypadki czekają na plik, nie na proces, a sprzątanie idzie po folderze. Logi w `## Verification`.
- Decision (2026-12-11 (auto), Plan 4.25): launcher PowerShell też dostaje poprawkę i test, choć zmienna go dziś nie psuje. Powód: Verify 1 każe objąć testem „co najmniej harness L3 i launcher w PowerShellu”; po poprawce zapisany proces (`$liveEdgeProcess`) to korzeń Edge, a nie proces, który już się skończył.
- Decision (2026-12-11 (auto), Plan 4.25): `Start-CheckBrowser` bez zmian. Edge przez nią startują tylko żywe checki (`check-browserhost-adopt`, `check-hotfix-driver`, `check-smoke`, `check-supervise`), a testy wołają ją tylko w przypadkach odmowy; ticket nie zmienia żywych checków. `check-hotfix-driver.ps1` i `check-supervise.ps1` nie usuwają zmiennej na starcie (inne żywe checki to robią): to uwaga do handoffu, nie zakres ticketu.
- Decision (2026-12-11 (auto), Plan 4.25): szew PowerShell to funkcja skryptu `Start-HeadlessEdgeProcess`, nie eksport modułu: przypadek `import` porównuje eksporty ze stałą listą, a `Join-CheckCommandLine` nie jest eksportowany. Pierwszy krok wydziela funkcję z dzisiejszym `Start-Process` (bez zmiany zachowania), więc nowy przypadek kompiluje się na starej logice i jest czerwony jako asercja. `ProcessStartInfo` zamiast `Start-Process`, bo `Start-Process -Environment` jest tylko w pwsh 7.4+, a krok 10 bramki biegnie też w 5.1; tymczasowe usunięcie zmiennej z procesu wywołującego odrzucone (zmienia środowisko wywołującego na czas startu).
- Decision (2026-12-11 (auto), Plan 4.25): test harnessu idzie przez istniejący interfejs `launchEdge`, z `vi.doMock('node:child_process')`, który zapisuje wywołanie i woła prawdziwy `spawn` (wzór `vi.doMock('vitest')` z 4.23); bez nowego API. Gdy zapis nie dostaje wywołania (podmiana nie obejmuje importu harnessu), dev dodaje opcjonalne pole `spawn` do `EdgeLaunchOptions` (jak `launcher.spawn` w `tools/cdp.mjs:373`), najpierw jako zaślepkę na starej logice, i zapisuje to w `## Implementation Notes`.
- Ryzyko: z `UseShellExecute = $false` Edge dziedziczy uchwyty procesu wywołującego, także potok, przez który `edge-only-runs-the-seven-cases` czyta wyjście dziecka (l.1983-1986). Edge kończy się w `finally` (`Stop-ProcessesUnder`) przed końcem dziecka, więc potok się zamyka. Dowód: czas kroku `check-checks-module` w bramce (kryterium 3).
- `tools/coverage-map.json:220` (`reason` o teście `__COMPAT_LAYER` dla launchera hosta) dotyczy `BrowserProcess` w `src/`, nie launcherów testów: bez zmian.

## Verification

Próba planu (2026-12-11, ALDER, `9d38bbe76600976c0047cab1a92844dc524d87e7`, bez zmian kodu; logi w `C:/Users/fpiec/AppData/Local/Temp/mediastation-briefs/`). Pełnych biegów testów w planie nie było.

| Komenda | Kod | Wynik | Log |
|---|---|---|---|
| `npm ci` (w `web/`) | 0 | — | `4.25-plan-npm-ci.log` |
| `npm run contracts` (w `web/`) | 0 | — | `4.25-plan-contracts.log` |
| `npm run build:shell` (w `web/`) | 0 | — | `4.25-plan-build-shell.log` |
| `npm run build:page` (w `web/`) | 0 | — | `4.25-plan-build-page.log` |
| `npx vitest run --config vitest.edge.config.ts page/edge/harness.edge.test.ts -t "records the file of every fixture"` (zmienna ustawiona) | 1 | 1 failed: `Edge exited (code 0) before DevToolsActivePort appeared` | `4.25-plan-probe-harness-with-var.log` |
| to samo po `Remove-Item Env:\__COMPAT_LAYER` | 0 | 1 passed, 20 skipped (filtr `-t`) | `4.25-plan-probe-harness-without-var.log` |
| `pwsh -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -EdgeOnly` (zmienna ustawiona) | 0 | 7 `CASE PASS` | `4.25-plan-probe-edgeonly-with-var.log` |
| to samo bez zmiennej | 0 | 7 `CASE PASS` | `4.25-plan-probe-edgeonly-without-var.log` |
| `powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -EdgeOnly` (5.1, zmienna ustawiona) | 0 | `All module cases passed.` | `4.25-plan-probe-edgeonly-51-with-var.log` |

**Commands:**
- `npm ci`, `npm run contracts`, `npm run build:shell` (w `web/`) -- expected: kod 0 (świeży worktree; `typecheck` i `test:edge` ich wymagają)
- baza: `Remove-Item Env:\__COMPAT_LAYER -ErrorAction SilentlyContinue; npm run test:edge` (w `web/`, przed zmianą) -- expected: kod 0, 0 failed, 0 skipped; liczba `passed` to baza kryterium 2
- dowód czerwieni (zadanie 3): `npx vitest run --config vitest.edge.config.ts page/edge/harness.edge.test.ts -t "environment of Edge"` (w `web/`, zmienna ustawiona) i `Remove-Item Env:\__COMPAT_LAYER -ErrorAction SilentlyContinue; pwsh -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` -- expected: kod 1, czerwone tylko nowe testy, jako asercja
- `npm run typecheck` (w `web/`) -- expected: kod 0, dwa `tsc`
- `npm test` (w `web/`) -- expected: kod 0, `passed` równe bazie
- `node --test tools/*.test.mjs` (w korzeniu, zmienna ustawiona) -- expected: kod 0, 0 failed
- `npm run test:edge` (w `web/`, zmienna ustawiona, sprawdzona w tej samej komendzie: `"var=[$env:__COMPAT_LAYER]"; npm run test:edge`) -- expected: kryterium 2
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` (w korzeniu) -- expected: kod 0, 0 failed
- `"var=[$env:__COMPAT_LAYER]"; pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.25` (w korzeniu, zmienna ustawiona) -- expected: kryterium 3. Bramka trwa ok. 1200-1400 s: uruchom ją w tle i daj jej co najmniej 45 min; najwyżej dwa pełne biegi. `FAIL gate-mutex` albo `gate-logdir` to could-not-run: uruchom później z nowym `-Ref` (np. `4.25-b`), bez wpisu DW.
- `git diff --stat 9d38bbe76600976c0047cab1a92844dc524d87e7 -- . ':(exclude)_bmad-output'` -- expected: tylko `web/page/edge/harness.ts`, `web/page/edge/harness.edge.test.ts`, `tools/check-checks-module.ps1`; końce linii bez zmian w całych plikach

Uwagi do środowiska: `tickets.py find` nie działa w nowym worktree: użyj `uv run tools/tickets-sync.py --project-root . find _bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless 4.25`.

Live (not-applicable: live checks off): żadna pozycja tego ticketu nie potrzebuje aplikacji, okna, Edge z oknem, konta Netflix ani żywego checku `tools/check-*`. Headless Edge na fixture'ach w `npm run test:edge` i w przypadkach Edge `tools/check-checks-module.ps1` to nie żywy check (AD-18, AD-19). `Start-CheckBrowser` (żywe checki) się nie zmienia.

## Auto Run Result

- Status: `ready-for-dev` (halt after planning). Ran on ALDER (`ALDER`, `B760 Pro RS/D4`), worktree `gliding-fern`, branch `ticket/4.25-headless-edge-w-testach-startuje-bez-compat-layer`, `baseline_revision` `9d38bbe76600976c0047cab1a92844dc524d87e7` (base `7f3668392d1796ed947e538bbac04b631bcba80b` is an ancestor: `git merge-base --is-ancestor` exit 0).
- Próba planu: zmienna psuje harness L3; przypadki Edge w PowerShellu są z nią zielone w 5.1 i 7 (Design Notes). Plan poprawia oba launchery; `Start-CheckBrowser` bez zmian.
- Live: `not-applicable`, powód `live checks off`.
