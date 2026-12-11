---
title: 'Headless Edge w testach startuje bez __COMPAT_LAYER'
type: bugfix
ticket: '25'
created: '2026-12-11'
status: built
baseline_revision: '9d38bbe76600976c0047cab1a92844dc524d87e7'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: true
context: []
warnings: []
deferred:
  - summary: >-
      `openServiceProfile` w `tools/cdp.mjs` usuwa `__COMPAT_LAYER` z kopii środowiska z rozróżnieniem wielkości liter, więc zmienna o nazwie w innej wielkości liter dotarłaby do Edge.
    evidence: |-
      `tools/cdp.mjs` l.404-405: `const env = { ...process.env }; delete env.__COMPAT_LAYER`. Nazwy zmiennych w Windows nie rozróżniają wielkości liter, a kopia zachowuje zapis nazwy. Stan sprzed tego ticketu; intencja wyłącza ten plik ze zmian. Windows ustawia nazwę wielkimi literami.
    location: >-
      tools/cdp.mjs:404
    severity: low
  - summary: >-
      DW-NEW-4.25-2: `Start-CheckBrowser` (żywe checki `check-hotfix-driver`, `check-supervise`) i `tools/check-shell-long-title.ps1` startują Edge z `__COMPAT_LAYER`.
    evidence: |-
      Niezależny przegląd 2026-12-11 (soczewka adversarial). Ticket poprawił tylko launchery testów i bramki; po włączeniu `live_checks` na ALDER te launchery padną z `Edge exited (code 0)`.
    location: >-
      tools/MediaStation.Checks.psm1 (Start-CheckBrowser), tools/check-shell-long-title.ps1:277
    severity: medium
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
- [x] `web/page/edge/harness.edge.test.ts` -- nowy `describe('L3 harness: the environment of Edge (ticket 4.25)')` z jednym przypadkiem: zapis poprzedniej wartości `process.env.__COMPAT_LAYER`, ustawienie `DetectorsAppHealth`; `vi.doMock('node:child_process', …)` z `spawn`, który zapisuje `(command, args, options)` i woła prawdziwy `spawn`; `vi.resetModules()`, dynamiczny `import('./harness')`; `const starting = launchEdge({ tempRoot: newRoot() })` i od razu `starting.then(…, …)` (brak nieobsłużonego odrzucenia); asercje w tej kolejności: jedno wywołanie, polecenie to `msedge.exe`, klucze efektywnego środowiska (`options.env ?? process.env`) równe `__COMPAT_LAYER` bez względu na wielkość liter to `[]`, `process.env.__COMPAT_LAYER` to `DetectorsAppHealth`; potem `run = await starting`, `openFixture` (`browse.html`, `REPO_FIXTURES`), `run.errors` puste; `finally`: przywrócenie zmiennej, `vi.doUnmock('node:child_process')`, `vi.resetModules()` -- Verify 1 dla harnessu
- [x] `tools/check-checks-module.ps1` -- przed `Invoke-EdgeHeadlessCases` funkcja skryptu `Start-HeadlessEdgeProcess` (`-FilePath`, `-ArgumentList [string[]]`), która zwraca proces; w tym kroku jej ciało to dzisiejsze wywołanie (`Start-Process -FilePath $FilePath -ArgumentList $ArgumentList -PassThru -WindowStyle Hidden`), a l.375 woła tę funkcję. Po `edge-only-runs-the-seven-cases` (l.1989), w tym samym bloku, przypadek `edge-start-drops-compat-layer`: folder ASCII `check-compat-<guid>` w `GetTempPath()`; zapis `$env:__COMPAT_LAYER` i `$env:MS_COMPAT_PROBE`, ustawienie `DetectorsAppHealth` i `reached`; zaślepka: host tej edycji (`(Get-Process -Id $PID).Path`) z `-NoProfile -NonInteractive -ExecutionPolicy Bypass -File <skrypt w folderze> <plik wyniku>`, skrypt zapisuje obie zmienne środowiska swojego procesu do pliku; czekanie na wyjście najwyżej 30 s; PASS, gdy zaślepka widzi brak `__COMPAT_LAYER` i `reached`, a `$env:__COMPAT_LAYER` po wywołaniu to `DetectorsAppHealth`; szczegół z trzema wartościami; `finally`: przywrócenie obu zmiennych (albo ich braku), usunięcie folderu; przypadek biegnie zawsze (bez gałęzi `-NoDesktop`, bez `SKIP`) -- szew dla Verify 1 w PowerShellu (Design Notes)
- [x] (dowód czerwieni) -- commit obu testów na starej logice; biegi: `npx vitest run --config vitest.edge.config.ts page/edge/harness.edge.test.ts -t "environment of Edge"` (w `web/`, zmienna ustawiona) i `tools/check-checks-module.ps1 -NoDesktop` w pwsh 7 (zmienna usunięta w tej samej komendzie: przypadek ustawia ją sam); oba czerwone jako asercja; nazwy testów, komunikaty asercji, SHA commitu i logi w `## Verification` -- Verify 1, przypadek ujemny
- [x] `web/page/edge/harness.ts` -- przed `spawn` (l.371) kopia `process.env` bez każdego klucza, którego `toUpperCase()` to `__COMPAT_LAYER`; `spawn(edgePath, args, { env, stdio: 'ignore', windowsHide: true })`; `process.env` bez zmian; jedno zdanie w nagłówku (l.1-24): proces Edge dostaje środowisko wywołującego bez `__COMPAT_LAYER`, bo z nią Edge uruchamia się ponownie, a pierwszy proces kończy się kodem 0 (4.25) -- poprawka harnessu
- [x] `tools/check-checks-module.ps1` -- ciało `Start-HeadlessEdgeProcess`: `ProcessStartInfo` z `FileName`, `Arguments` = `$ArgumentList -join ' '` (jak dziś `Start-Process`; argumenty bez spacji), `UseShellExecute = $false`, `CreateNoWindow = $true`, `EnvironmentVariables.Remove('__COMPAT_LAYER')` gdy klucz jest (słownik bez względu na wielkość liter), `[System.Diagnostics.Process]::Start`; komentarz jak w `Start-TrialEdge`; w `.DESCRIPTION` (l.80-91) opis `Start-HeadlessEdgeProcess` i przypadku `edge-start-drops-compat-layer` -- poprawka launchera PowerShell
- [x] ten plan -- komendy, kody wyjścia, commit i liczby w `## Implementation Notes` i `## Verification`; logi pełnych biegów w `C:/Users/fpiec/AppData/Local/Temp/mediastation-briefs/4.25-dev-test-<k>.log` z nazwami czerwonych testów

**Acceptance Criteria:**
- Given drzewo na `baseline_revision` z samymi nowymi testami, when biegną oba testy (harness ze zmienną, `check-checks-module.ps1 -NoDesktop`), then oba są czerwone jako asercja, a plan ma ich nazwy i komunikaty.
- Given drzewo po zmianie i `__COMPAT_LAYER=DetectorsAppHealth` w powłoce wywołującej, when biegnie `npm run test:edge` (w `web/`), then kod 0, 0 failed, 0 skipped, `passed` = liczba z biegu bazy bez zmiennej + 1, linia `EDGE version=`.
- Given to samo, when biegnie `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.25`, then `GATE PASS`, krok `node` (w tym `l3-mutation`) PASS, `CHECKS … failed=0 … deferred=0`, w logach `check-checks-module` obu edycji `CASE PASS` siedmiu przypadków Edge i `edge-start-drops-compat-layer`, a czas `check-checks-module` w obu edycjach nie rośnie więcej niż o 10 s wobec bramki merge'a 4.23 (`4.23-m-gate/`).
- Given drzewo po zmianie, when biegną `node --test tools/*.test.mjs`, `npm run typecheck`, `npm test` i `dotnet test MediaStation.slnx --filter "Category!=Desktop"`, then kod 0, 0 failed, `passed` nie mniejsze od bazy (`tools/cdp.test.mjs` zielony bez zmian).
- Given dowolny bieg testów, when test się kończy, then `__COMPAT_LAYER` i `MS_COMPAT_PROBE` w procesie testu mają wartości sprzed testu.

## Implementation Notes

- 2026-12-11, ALDER (`ALDER`, `B760 Pro RS/D4`), Dev 4.25. Commity: `ea45fdde` (testy i szew `Start-HeadlessEdgeProcess` z dzisiejszym `Start-Process`; czerwone), `131ac6e9` (poprawka obu launcherów).
- Pliki: `web/page/edge/harness.ts` (kopia `process.env` bez `__COMPAT_LAYER`, jedno zdanie w nagłówku), `web/page/edge/harness.edge.test.ts` (nowy `describe`), `tools/check-checks-module.ps1` (`Start-HeadlessEdgeProcess`, przypadek `edge-start-drops-compat-layer`, `.DESCRIPTION`).
- `vi.doMock('node:child_process')` obejmuje import harnessu, więc wariant zapasowy z Design Notes (pole `spawn`) nie jest potrzebny.
- Decision (2026-12-11 (auto), Dev 4.25): test harnessu ustawia nazwę w mieszanej wielkości liter (`__Compat_Layer`), bo tylko wtedy dowodzi reguły „bez względu na wielkość liter”.
- Decision (2026-12-11 (auto), Dev 4.25): test harnessu czeka na koniec `launchEdge` przed asercjami (środowisko potomka jest zapisane w chwili `spawn`), więc czerwony bieg nie zostawia startu w toku. Ten sam przypadek sprawdza też wiersz macierzy „zmiennej brak” (Node zamiast Edge), więc liczba testów rośnie o 1.
- Decision (2026-12-11 (auto), Dev 4.25): środowiska porównywane jako całość, a asercja dostaje tylko wynik prawda/fałsz, żeby czerwony test nie wypisał zmiennych maszyny do logu.
- Ryzyko z Design Notes (dziedziczone uchwyty przy `UseShellExecute = $false`): nie wystąpiło; `edge-only-runs-the-seven-cases` kończy się, a czas kroku się nie zmienił.
- Commity robione `git commit` po ścieżkach: etap działa bez człowieka.
- Po przeglądzie (`dac23400`): `Start-HeadlessEdgeProcess` czyta i odrzuca stdout i stderr dziecka (pierwsza bramka miała 7 linii stderr Edge w logu `check-checks-module` w pwsh 7; bramka 4.23 miała 0); `edge-only-runs-the-seven-cases` odrzuca linię `DevTools listening on`; `edge-start-drops-compat-layer` używa nazwy w mieszanej wielkości liter i sprawdza w AST, że `Invoke-EdgeHeadlessCases` startuje Edge tą funkcją, bez `Start-Process`.

## Plan Change Log

## Review Triage Log

### 2026-12-11 — Review pass
- verdicts: 20 findings — high 0, medium 5, low 8, false 6, maybe-false 1
- findings:
  - `[medium]` `[patch]` Blind Hunter: stderr Edge trafia do wyjścia skryptu (`UseShellExecute = $false` bez przekierowania) — potwierdzone: 7 linii w `4.25-gate/check-checks-module-7.log`, 0 w `4.23-m-gate/`; łatka: przekierowanie i odrzucanie obu strumieni, asercja w `edge-only-runs-the-seven-cases`.
  - `[medium]` `[patch]` Blind Hunter: żaden test nie pilnuje miejsca wywołania w PowerShellu — potwierdzone: przywrócony `Start-Process` zostawiał bramkę zieloną; łatka: reguła AST w `edge-start-drops-compat-layer`.
  - `[low]` `[patch]` Blind Hunter: przypadek PowerShell nie sprawdza nazwy w innej wielkości liter — przypadek ustawia teraz `__Compat_Layer`.
  - `[low]` `[patch]` Blind Hunter: komentarz „runs in every run” przeczy `.DESCRIPTION` („not with -EdgeOnly”) — komentarz poprawiony.
  - `[low]` `[reject]` Blind Hunter: argumenty bez cudzysłowów (ścieżka temp ze spacją) — stan sprzed zmiany (`Start-Process` łączył tak samo); na znanych maszynach temp nie ma spacji, a poprawka dodaje logikę cytowania.
  - `[low]` `[patch]` Blind Hunter: `$liveEdgeProcess` nie jest czytany, a komentarz uzasadnia zwracanie procesu — usunięta ta część komentarza; zmienna istniała przed zmianą.
  - `[low]` `[reject]` Blind Hunter: czerwone porównanie środowisk nie mówi, co się różni — rzadkie przy debugowaniu; poprawka dodaje kod porównujący nazwy.
  - `[low]` `[reject]` Blind Hunter: jeden `it` dla dwóch scenariuszy — kryterium 2 liczy bazę + 1; rozdzielenie to przebudowa bez szkody do usunięcia.
  - `[low]` `[defer]` Blind Hunter: `tools/cdp.mjs` usuwa zmienną z rozróżnieniem wielkości liter — stan sprzed zmiany, plik wyłączony intencją; wpis na liście `deferred` (low, bez DW).
  - `[false]` `[reject]` Blind Hunter: brak zapisu o usunięciu pułapki z `AGENTS.md` — prośba `process:` idzie w handoffie tego etapu i była w handoffie planu; sam wpis w `AGENTS.md` mówi, kiedy go usunąć.
  - `[maybe-false]` `[patch]` Edge Case Hunter: proces Edge, który przeżyje `Stop-ProcessesUnder`, trzymałby odziedziczony potok i blokował rodzica — nie pokazano takiego procesu (`fetch-interceptor-live-cleanup` przechodzi); rozstrzygnąłby to proces Edge pozostawiony po sprzątaniu. Wspólna przyczyna z wyciekiem stderr, więc ma jego trasę; łatka usuwa wyciek, a nie dziedziczenie uchwytów (ryzyko w `## Auto Run Result`).
  - `[low]` `[reject]` Edge Case Hunter: spacja w ścieżce temp dzieli `--user-data-dir` — jak wiersz 5 (stan sprzed zmiany).
  - `[medium]` `[patch]` Verification Gap: przypadki Edge nie są przypięte do `Start-HeadlessEdgeProcess` — ta sama łatka AST.
  - `[false]` `[reject]` Verification Gap: `tools/check-shell-long-title.ps1:277` startuje headless Edge przez `Start-Process` — to żywy check (bramka biegnie tylko jego `-SelfTest`, bez Edge), a intencja wyłącza żywe checki; czeka na port, nie na proces, więc zmienna go nie psuje.
  - `[medium]` `[patch]` Intent Alignment: test PowerShell obejmuje funkcję, nie miejsce startu przypadków Edge — ta sama łatka AST.
  - `[false]` `[reject]` Intent Alignment: harness jest pokryty pełniej niż PowerShell — opis bez złego skutku ponad wiersz wyżej.
  - `[false]` `[reject]` Intent Alignment: `Start-CheckBrowser` bez zmian — intencja zostawia to planowi („gdy plan go poprawia”) i wyłącza żywe checki.
  - `[false]` `[reject]` Intent Alignment: `check-shell-long-title.ps1` poza listą launcherów — jak wiersz 14.
  - `[medium]` `[patch]` Intent Alignment: zmiana PowerShella robi więcej niż zmianę środowiska (dziedziczone uchwyty) — ta sama łatka co wyciek stderr; ukryte okno nie ma znaczenia przy `--headless=new`.
  - `[false]` `[reject]` Intent Alignment: diff sam nie dowodzi punktów (2) i (3) `verify` — dowody są w `## Verification` z komendami i logami.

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

Biegi dev (2026-12-11, ALDER; logi w `C:/Users/fpiec/AppData/Local/Temp/mediastation-briefs/`; „zmienna” = `__COMPAT_LAYER=DetectorsAppHealth` w powłoce wywołującej):

| Komenda | Commit | Zmienna | Kod | Wynik | Log |
|---|---|---|---|---|---|
| `npm run contracts`, `build:shell`, `build:page` (w `web/`) | `1a91ac06` | usunięta | 0 | — | `4.25-dev-baseline-setup.log` |
| baza: `npm run test:edge` (w `web/`) | `1a91ac06` | usunięta | 0 | 110 passed, 9 plików | `4.25-dev-test-1.log` |
| `npx tsc -p tsconfig.edge.json --noEmit` (w `web/`, nowe testy, stara logika) | `1a91ac06` + testy | ustawiona | 0 | testy się kompilują | — |
| czerwień: `npx vitest run --config vitest.edge.config.ts page/edge/harness.edge.test.ts -t "environment of Edge"` | `ea45fdde` | ustawiona | 1 | 1 failed (niżej) | `4.25-dev-red-harness.log` |
| czerwień: `pwsh -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` | `ea45fdde` | usunięta | 1 | 206 PASS, 1 FAIL (niżej), 8 SKIP | `4.25-dev-red-module.log` |
| to samo `npx vitest run … -t "environment of Edge"` | `131ac6e9` | ustawiona | 0 | 1 passed | `4.25-dev-green-harness.log` |
| `powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` (5.1) | `131ac6e9` | ustawiona | 0 | 207 PASS, 0 FAIL, 8 SKIP (desktop) | `4.25-dev-green-module-51.log` |
| `npm run typecheck` (w `web/`) | `131ac6e9` | ustawiona | 0 | — | `4.25-dev-typecheck.log` |
| `npm test` (w `web/`) | `131ac6e9` | ustawiona | 0 | 2477 passed (baza 4.23: 2477) | `4.25-dev-test-2.log` |
| `node --test tools/*.test.mjs` | `131ac6e9` | ustawiona | 0 | 131 pass, 0 fail, 0 skipped | `4.25-dev-node-test.log` |
| `npm run test:edge` (w `web/`) | `131ac6e9` | ustawiona | 0 | 111 passed (baza + 1), 0 skipped, `EDGE version=158.0.4370.61` | `4.25-dev-test-3.log` |
| `dotnet test MediaStation.slnx --filter "Category!=Desktop"` | `131ac6e9` | ustawiona | 0 | 6377 passed, 0 failed | `4.25-dev-test-4.log` |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.25` | `131ac6e9` | ustawiona | 0 | `GATE PASS`; `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=0`; `RUNNER vitest-edge passed=111`, `node passed=131` | `4.25-dev-test-5-gate.log`, `4.25-gate/` |
| `git diff --stat 9d38bbe7 -- . ':(exclude)_bmad-output'` | `131ac6e9` | — | 0 | tylko 3 pliki z planu, 0 samotnych LF | — |

Czerwone testy na starej logice (oba jako asercja):
- `L3 harness: the environment of Edge (ticket 4.25) > starts Edge without __COMPAT_LAYER, with every other variable, and leaves the environment of the caller as it was`: `AssertionError: the variables of Edge named __COMPAT_LAYER: expected [ '__Compat_Layer' ] to deeply equal []`.
- `edge-start-drops-compat-layer`: `CASE FAIL edge-start-drops-compat-layer` — `the child saw [__COMPAT_LAYER=DetectorsAppHealth; MS_COMPAT_PROBE=reached] (exited within 30 s: True), the caller has __COMPAT_LAYER=DetectorsAppHealth after the call`.

Bramka: `l3-mutation` PASS (5 testów w `4.25-gate/inventory`); w obu edycjach `check-checks-module` 7 przypadków Edge i `edge-start-drops-compat-layer` to `CASE PASS`; czas kroku 71,2 s (5.1) i 62,3 s (7) wobec 69,5 s i 61,9 s w `4.23-m-gate/` (limit +10 s). Po bramce 0 procesów Edge z testów i 0 folderów `check-compat-*`.

Po łatkach z przeglądu (2026-12-11, ALDER; zmienna ustawiona; zmienił się tylko `tools/check-checks-module.ps1`):

| Komenda | Commit | Kod | Wynik | Log |
|---|---|---|---|---|
| czerwień nowej asercji: `check-checks-module.ps1 -EdgeOnly` jako dziecko z `2>&1` (zmienna usunięta) | `131ac6e9` | 0 | pwsh 7: 1 linia `DevTools listening on` w wyjściu (nowy warunek byłby czerwony); 5.1: 0 | — |
| reguła AST na kopii w pamięci z `Start-Process` w l. startu Edge | `131ac6e9` + łatki | — | kopia: odrzucona; drzewo: przyjęte | — |
| `pwsh … tools/check-checks-module.ps1 -NoDesktop` | `dac23400` | 0 | 207 PASS, 0 FAIL, 8 SKIP, 0 linii od Edge | `4.25-dev-patched-module-7.log` |
| `powershell.exe … tools/check-checks-module.ps1 -NoDesktop` | `dac23400` | 0 | 207 PASS, 0 FAIL, 8 SKIP, 0 linii od Edge | `4.25-dev-patched-module-51.log` |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.25-b` (drugi i ostatni bieg) | `dac23400` | 0 | `GATE PASS`; `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=0`; `vitest-edge passed=111 skipped=0`, `node passed=131`, `DOTNET passed=6377`; `check-checks-module` 70,4 s (5.1) i 60,2 s (7); w obu logach 7 przypadków Edge i `edge-start-drops-compat-layer` PASS, 0 linii od Edge | `4.25-dev-test-6-gate.log`, `4.25-b-gate/` |

Czerwonych testów w pełnych biegach po poprawce nie było. Komendy `npm run typecheck`, `npm test`, `npm run test:edge` i `dotnet test` po łatkach biegły jako kroki tej bramki.

Live (not-applicable: live checks off): żadna pozycja tego ticketu nie potrzebuje aplikacji, okna, Edge z oknem, konta Netflix ani żywego checku `tools/check-*`. Headless Edge na fixture'ach w `npm run test:edge` i w przypadkach Edge `tools/check-checks-module.ps1` to nie żywy check (AD-18, AD-19). `Start-CheckBrowser` (żywe checki) się nie zmienia.

## Auto Run Result

- Status: `built`. Maszyna ALDER (`ALDER`, `B760 Pro RS/D4`), worktree `gliding-fern`, gałąź `ticket/4.25-headless-edge-w-testach-startuje-bez-compat-layer`, `baseline_revision` `9d38bbe76600976c0047cab1a92844dc524d87e7`. Commity: `ea45fdde` (testy czerwone), `131ac6e9` (poprawka), `dac23400` (łatki z przeglądu).
- Zmiana: harness L3 i przypadki Edge w `check-checks-module.ps1` dają procesowi Edge środowisko bez `__COMPAT_LAYER`; środowisko wywołującego się nie zmienia. Ze zmienną `DetectorsAppHealth` w powłoce `npm run test:edge` i bramka są zielone.
- Pliki:
  - `web/page/edge/harness.ts` -- `spawn` dostaje kopię `process.env` bez `__COMPAT_LAYER`.
  - `web/page/edge/harness.edge.test.ts` -- przypadek na środowisko procesu Edge.
  - `tools/check-checks-module.ps1` -- `Start-HeadlessEdgeProcess`, przypadek `edge-start-drops-compat-layer`, warunek w `edge-only-runs-the-seven-cases`, `.DESCRIPTION`.
- Przegląd (`thorough`, 4 soczewki, 20 pozycji): załatane 5 wpisów (medium 2: wyciek stderr z dziedziczonymi uchwytami, brak strażnika miejsca wywołania; low 3: wielkość liter w teście, dwa komentarze); odroczona 1 pozycja `low` (`tools/cdp.mjs`, bez wpisu DW); odrzucone z powodami w `## Review Triage Log`.
- Follow-up review: `true` (załatane dwa wpisy `medium`). Niesprawdzone ryzyko: z `UseShellExecute = $false` proces Edge przypadków modułu dziedziczy uchwyty wywołującego; żaden test nie dowodzi, że potok dziecka `-EdgeOnly` zamyka się, gdy proces Edge przeżyje sprzątanie (wtedy krok bramki by czekał). Łatka z przekierowaniem strumieni nie miała niezależnego przeglądu.
- Weryfikacja: `## Verification` (obie bramki `GATE PASS` ze zmienną). Live: `not-applicable`, powód `live checks off`.
- Ryzyka pozostałe: `tools/check-hotfix-driver.ps1` i `tools/check-supervise.ps1` (żywe checki) startują Edge przez `Start-CheckBrowser` bez usunięcia zmiennej; poza zakresem ticketu.

## Independent review

Sesja „Review 4.25” (`bmad-review`, pełny przegląd), 2026-12-11 (auto). Maszyna: ALDER (`ALDER`, `B760 Pro RS/D4`). Baza `7f366839` jest przodkiem `HEAD` (sprawdzone). Soczewki: adversarial, edge-case-hunter, verification-gap (diff to kod; structure i prose dotyczą dokumentów, nie biegły). Sekcja przeglądu z budowy nie była brana pod uwagę.

### Główne ustalenie (potwierdzone pomiarem)

Wszystkie trzy soczewki: `Start-HeadlessEdgeProcess` startował Edge przez `ProcessStartInfo` z `UseShellExecute = $false`, więc Edge dziedziczył każdy dziedziczony uchwyt wywołującego, w tym koniec zapisu potoku, który czyta rodzic dziecka `-EdgeOnly` (i log kroku bramki). Edge, który przeżyje sprzątanie, trzymałby potok, a krok bramki czekałby do `StepTimeoutMinutes` (60 min); bieg ręczny bez limitu. Pomiar (dziecko startuje `PING -n 15` i kończy się; czas do EOF potoku rodzica): `ProcessStartInfo` 14 s, `Start-Process -WindowStyle Hidden` 0 s, w 5.1 i w 7. Regresja wprowadzona przez ten ticket.

Łatka: `Start-HeadlessEdgeProcess` wraca do `Start-Process -PassThru -WindowStyle Hidden`; `__COMPAT_LAYER` jest usuwana z procesu (`Remove-Item Env:\__COMPAT_LAYER`) tylko na czas startu i przywracana w `finally`. Nowy przypadek `edge-start-holds-no-caller-pipe`: dziecko tej edycji z wyjściem w potoku startuje przez tę funkcję `PING` (ok. 30 s) i kończy się; potok musi się zamknąć w 20 s, gdy `PING` jeszcze działa. Dowód czerwieni (kod przypadku na funkcji z `HEAD` `7e5624f3`, skrypt `%TEMP%\mediastation-briefs\4.25-review-redproof.ps1`): 5.1 i 7 `CASE FAIL edge-start-holds-no-caller-pipe -- the pipe closed within 20 s: False, the stand-in (PING pid …) still ran: True, output [<pipe still open>]`; na nowej funkcji `CASE PASS` w obu edycjach (0 s).

Druga rzecz wykryta przez bramkę po pierwszej wersji łatki: w pwsh 7 `[Environment]::SetEnvironmentVariable('__COMPAT_LAYER', $null)` ustawia pustą wartość zamiast usunąć zmienną (PowerShell podaje `$null` do parametru typu string jako pusty napis). Bramka `4.25-review`: `FAIL check-checks-module [7]`, `CASE FAIL edge-start-drops-compat-layer` („the child saw [__COMPAT_LAYER=; MS_COMPAT_PROBE=reached]”). Poprawione na `Remove-Item Env:\…`; przypadek `edge-start-drops-compat-layer` złapał to sam.

### Triage

| # | Soczewka | Ustalenie | Decyzja |
|---|---|---|---|
| 1 | adv 1, 3, 4; ech 1, 2, claim 1-2; vg 1, 2 | Edge dziedziczy uchwyty wywołującego; brak testu, że potok `-EdgeOnly` się zamyka | patch (opis wyżej) |
| 2 | ech 3 | `ProcessStartInfo.EnvironmentVariables` rzuca przy dwóch nazwach różniących się wielkością liter (np. `TMP`/`tmp`) | patch: znika razem z `ProcessStartInfo` |
| 3 | adv 5 | Wyjście Edge zrzucane bez diagnostyki | patch: znika; Edge nie dostaje strumieni wywołującego (jak przed 4.25) |
| 4 | ech claim 3 | Komentarz o zgodności z `Start-Process` | patch: komentarz przepisany |
| 5 | ech 5; adv 7 | Strażnik AST nie widzi aliasów `saps`/`start` ani `[Process]::Start` | patch: aliasy i wywołanie metody `Start` liczone jako start; `& $exe` pominięte (taki start blokowałby przypadek, widać to od razu) |
| 6 | ech 4; adv 13 | `$compatProcess` bez `Dispose` | patch: `Dispose` w `finally`; reject części o zapisie nazwy przy przywracaniu (nazwy w Windows bez wielkości liter) |
| 7 | ech 9 | Atrapa `spawn` pada bez `options` | patch: `options?`, `options ?? {}` |
| 8 | ech 10; adv 10 | Porównanie środowisk z `process.env` po `await` | patch: zdjęcie `process.env` w chwili `spawn` (`caller`); reject wypisywania różnic (asercja i tak pokazuje wynik bez wartości maszyny, celowo) |
| 9 | ech 6, 7; adv 6 | Strażnik wycieku zna tylko linię `DevTools listening on`; bieg główny bez asercji | reject: po łatce dziecko nie dostaje żadnego uchwytu wywołującego, a `edge-start-holds-no-caller-pipe` dowodzi tego wprost; obie ścieżki używają tej samej funkcji |
| 10 | ech 1 (część), adv 2 | Wynik `Stop-ProcessesUnder` pomijany | reject: stan sprzed ticketu; `fetch-interceptor-live-cleanup` raportuje ocalały proces, a bez dziedziczonego potoku FAIL dociera do rodzica |
| 11 | ech 2 (część) | Brak limitu czasu odczytu dziecka `-EdgeOnly` | reject: przyczyna (dziedziczony potok) usunięta; zawieszone dziecko kończy limit kroku bramki |
| 12 | ech 8; adv 8 | Test zależy od Windows i puli `forks` | reject: L3 działa tylko na Windows (`msedge.exe`); `vitest.edge.config.ts` nie ustawia puli, domyślna to `forks`; zmiana dałaby czerwień, nie fałszywą zieleń |
| 13 | adv 9 | Node jako zaślepka Edge w drugiej części testu | reject: odmowa nieznanej flagi przez Node jest stabilna; test przechodzi |
| 14 | adv 14 | `Arguments` łączone spacją, bez cudzysłowów | reject: tak samo przed 4.25 (`Start-Process` łączy tak samo); po łatce znów `Start-Process` |
| 15 | adv 11 | Trzy kopie reguły; `cdp.mjs` z wielkością liter | defer: `DW-NEW-4.25-1` (low) |
| 16 | adv 12 | `Start-CheckBrowser`, `check-shell-long-title.ps1:277` dalej przekazują zmienną; wpis pitfall w `AGENTS.md` ma zniknąć po scaleniu | defer: `DW-NEW-4.25-2` (medium, w `deferred`); prośba `process:` w handoffie (przeformułować wpis, nie usuwać) |

### Weryfikacja (ALDER, `__COMPAT_LAYER=DetectorsAppHealth` w powłoce wywołującej)

- `npm run contracts`, `npm run build:shell` (z `typecheck`): exit 0 (`%TEMP%\mediastation-briefs\4.25-review-contracts.log`, `4.25-review-buildshell.log`).
- `npm run test:edge`: exit 0, `Test Files 9 passed (9)`, `Tests 111 passed (111)`, bez pominiętych; przypadek „starts Edge without __COMPAT_LAYER…” zielony. Log: `%TEMP%\mediastation-briefs\4.25-review-test-1.log`. Czerwone: brak.
- `tools/check-checks-module.ps1 -NoDesktop`: pwsh 7 exit 0 (`4.25-review-test-2.log`), 5.1 exit 0 (`4.25-review-test-3.log`), `All module cases passed.`, w tym `edge-only-runs-the-seven-cases`, `edge-start-drops-compat-layer`, `edge-start-holds-no-caller-pipe`. Czerwone: brak.
- Bramka 1 (`-Ref 4.25-review`, przed poprawką `Remove-Item`): `GATE FAIL`, jedyny czerwony krok `FAIL check-checks-module [7]` (`CASE FAIL edge-start-drops-compat-layer`, opis wyżej); `DOTNET passed=6377 failed=0 skipped=0 desktopExcluded=110`. Log: `%TEMP%\mediastation-briefs\4.25-review-gate.log`.
- Bramka 2 (`pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.25-review-b`, po poprawce, kod jak w commicie przeglądu): exit 0, ostatnia linia `GATE PASS`. Wszystkie kroki `PASS`, w tym `npm-typecheck`, `npm-test`, `npm-test-edge` (149.3 s), `selftests` (z `node --test tools/*.test.mjs` i `l3-mutation`, 534.4 s), `check-checks-module [5.1]` 70.6 s, `[7]` 61.3 s; `DOTNET passed=6377 failed=0 skipped=0 desktopExcluded=110` (`dotnet test --filter "Category!=Desktop"`). Log: `%TEMP%\mediastation-briefs\4.25-review-b-gate.log`. Czerwone: brak.
- `tools/run-gates.ps1 -SelfTest`: Windows PowerShell 5.1 exit 0, `SELFTEST PASS (52 cases)` (`4.25-review-selftest-51.log`); pwsh 7 exit 0, `SELFTEST PASS (52 cases)` (`4.25-review-selftest-7.log`).
- Żywe pozycje `verify`: `not-applicable`, powód `live checks off`.