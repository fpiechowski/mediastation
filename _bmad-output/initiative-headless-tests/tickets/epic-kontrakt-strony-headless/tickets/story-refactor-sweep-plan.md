---
title: 'Refactor sweep'
type: refactor
ticket: '15'
created: '2026-12-11'
status: ready-for-dev
baseline_revision: ''
route: full
route_source: pinned
risk: low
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

**Problem:** Epika zostawiła sprzątanie: zdublowane pomocniki w testach L3 (`web/page/edge/*.edge.test.ts`), dosłowny adres arkusza `layout.css` w testach, zdublowane pomocniki w `tools/run-gates.ps1` i liczby w nazwach przypadków `check-dpad-verdict` (DW-454 (a), (c)), dwa przypadki testu mapy zależne od mapy repo, nieaktualne komentarze i jeden niestabilny test C# bez wpisu DW.

**Approach:** Tylko sprzątanie, bez zmiany zachowania: jeden wspólny moduł pomocników Netflixa dla testów L3, jeden pomocnik liczący linię `<Name> excluded=<n>` i jedno grupowanie wyników w bramce, stałe nazwy przypadków, przypadki fixture w teście mapy, poprawione komentarze i jeden nowy wpis DW. Liczby `passed` każdego biegacza przed i po są równe.

## Boundaries & Constraints

**Always:**
- Maszyna: ALDER (sprawdzone 2026-12-11: `ALDER`, `B760 Pro RS/D4`). Live checks off, verification stage off.
- Liczby `passed` po zmianie równe bazie z 2026-12-11 (commit `8854a9b8e50e4a6ea4ffbee8369d8bb6c69a9a46`): `npm test` 2477, `npm run test:edge` 106, `node --test tools/*.test.mjs` 115, `dotnet test MediaStation.slnx --filter "Category!=Desktop"` 6367. Żaden test nie przybywa i nie znika.
- Pomocnik przechodzi do wspólnego modułu tylko wtedy, gdy jego ciało jest takie samo w każdym pliku, który go bierze (JSDoc może się różnić). Wariant o innym ciele zostaje lokalny.
- Teksty asercji `expectRing` zostają słowo w słowo: `tools/l3-mutation.test.mjs` (linie 184, 220, 256) dopasowuje `the ring is not on one element`, `the ring is not on a play`, `the ring is not on a playPause`. Nazwy plików `*.edge.test.ts` zostają (`l3-mutation.test.mjs:25-35`).
- Rekordy `dotnet.jsonl`, `vitest.jsonl`, `vitest-edge.jsonl`, `node.jsonl` i linie raportu bramki są takie same jak przed zmianą (te same klucze, kolejność kluczy i kolejność rekordów).
- Pliki CRLF edytuj narzędziem PowerShell albo skryptem w pliku; po każdej edycji `git diff --stat` i sprawdzenie, że zmieniły się tylko twoje linie (AGENTS.md, „Known pitfalls”).
- Nowy wpis DW ma placeholder `DW-NEW-4.15-1` w nagłówku i w każdym odwołaniu. Tekstów starszych wpisów DW nie zmieniaj.

**Never:**
- Zmiana zachowania produktu, harnessu (`web/page/edge/harness.ts`), `tools/cdp.mjs`, `tools/MediaStation.Checks.psm1` albo reguł bramki.
- Nowy test, nowy przypadek self-testu, nowy strażnik (zmieniają liczby `passed`).
- DW-410, DW-445, DW-446, DW-464, DW-465, skanowanie `.tsx` strażnika 4.13, zmiany w architekturze, w ADR, w `AGENTS.md` i w `_bmad/custom/` (te idą pod `Open`).
- Nazwa nowej funkcji albo zmiennej w `tools/run-gates.ps1` z ciągiem `edge` (strażnik `RunGatesScriptTests.cs:84-91`). Ciągi `import.meta.env` i `process.env.NODE_ENV` w nowym pliku `web/` (strażnik `ConfigurationPlaceGuardTests`).
- Scalanie gałęzi.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Linia NODESKTOP | log `check-checks-module` z `NODESKTOP excluded=8` i `DEFERRED excluded=0` | te same liczby i ten sam werdykt kroku; przypadki self-testu `no-nodesktop-line`, `no-deferred-line`, `deferred-above-zero`, `deferred-skip-line` przechodzą | brak linii: `$null` i FAIL kroku jak dziś |
| Grupowanie TRX | pliki TRX z `Passed`, `NotExecuted`, `NotRunnable`, `Failed`, teoria z kilkoma wierszami | `dotnet.jsonl` bajt w bajt jak przed zmianą; liczby `Results`, `Passed`, `Failed`, `Skipped`, `FailedNames` jak dziś; przypadki `trx-*`, `two-trx` przechodzą | wynik bez TestMethod: ten sam problem jak dziś |
| Nazwy `check-dpad-verdict` | bieg na drzewie repo | linie `CASE PASS map-list` i `CASE PASS split-files`, kod 0 | `-BreakCase split-files`: `CASE FAIL split-files`, szczegół zaczyna się od liczby i listy plików, potem problemy; kod 1 |
| Test mapy bez inwentarza | `-SelfTest`, przypadki `no-inventory-vitest`, `no-inventory-node` jako `fixture` z mapą jednej pozycji | każdy przechodzi: FAIL `check-fake#1` z tekstem `no inventory for runner vitest` / `node`, kod 1 | wynik nie zależy od `tools/coverage-map.json` |
| Testy L3 po przeniesieniu | `npm run test:edge`, `node --test tools/l3-mutation.test.mjs` | 106 passed; testy mutacji zielone z tymi samymi komunikatami | czerwony wynik: przeniesienie zmieniło zachowanie, cofnij ten pomocnik |

</intent-contract>

## Code Map

Zakres (Verify 1) i źródła:

| # | Pozycja | Źródło | Decyzja |
|---|---|---|---|
| S1 | DW-454 (a): `Get-NoDesktopCount` = `Get-CountLine -Name NODESKTOP`; grupowanie w `Get-TrxCounts` = `Get-RunnerRecords` | `deferred-work.md` DW-454; retro epic-mapa-pokrycia D7–D9; plan 4.8 Boundaries (l.46) | biorę |
| S2 | DW-454 (c): liczby i listy w nazwach `map-list (…)`, `split-files (…)` | DW-454; opis ticketu | biorę |
| S3 | zdublowane pomocniki testów L3 Netflixa | plan 4.10 Design Notes (l.155) i Implementation Notes (l.97); plan 4.11 Review Triage Log (l.144); plan 4.16 Review Triage Log (l.112), Code Map (l.37, l.42); plany 4.17 i 4.18 (l.38) | biorę: funkcje bez stanu modułu |
| S4 | „wspólne stałe `layout.css`”: dosłowny adres arkusza w testach; komentarz „grid” przy regule `flex-wrap` | opis ticketu; plan 4.9 Review Triage Log (l.128) | biorę |
| S5 | `no-inventory-vitest`, `no-inventory-node` kopiują mapę repo | plan 4.14 Implementation Notes (l.79), Open (l.179) | biorę |
| S6 | nieaktualny komentarz reportera `verbose` | plan 4.8 Review Triage Log (l.117), Open (3) (l.195) | biorę |
| S7 | przegląd komentarzy (lista odroczona, „no Edge step yet”) | opis ticketu, Verify (2); plan 4.7 Review Triage Log (l.113, l.126) | biorę |
| S8 | niestabilny `MoonlightAppModeLoopTests.A_swap_of_the_qt_and_sdl_windows_…` (bramka dev 4.17) | plan 4.17 Verification (l.194), Review Triage Log (l.113), ryzyka (l.221) | biorę: tylko wpis DW |
| N1 | `openShell` nie zeruje nadpisania okna | plan 4.18 Review Triage Log (l.113) | nie biorę: nadpisanie to kontrakt `openShell` (`harness.ts:116-120`), a `shell-long-title.edge.test.ts:259` sprawdza je po powrocie; zerowanie w `openShell` zmienia zachowanie, zerowanie w `shutdown` przed `Browser.close` nic nie daje |
| N2 | test zgodności `Select-CdpPageTarget` i `selectPageTarget` | plan 4.6 Review Triage Log (l.116), ryzyko (2) (l.207) | nie biorę: nowy test zmienia liczby `passed`; reguły różnią się na wejściu `null` (JS: „must be an array”, PowerShell: „no page target”, `MediaStation.Checks.psm1:1125-1143`, `cdp.mjs:56-62`), więc to nie jest sprzątanie |
| N3 | strażnik wywołania `Invoke-EdgeHeadlessCases` | plan 4.7 Review Triage Log (l.121), ryzyko (1) (l.202) | nie biorę: nowy sprawdzian, nie sprzątanie; plan 4.7 sam mówi „osobny ticket” |
| N4 | wspólny cykl biegu (`run`, `roots`, `newRoot`, `afterEach`, `start`) | jak S3 | nie biorę: piszą stan modułu; fabryka zmienia budowę 8 plików, to nie jest mała zmiana |
| N5 | brak nowej linii na końcu `tools/l3-mutation.test.mjs` | plan 4.16 Review Triage Log (l.110) | nie trzeba: plik kończy się `\r\n` na `8854a9b8` |
| N6 | `AGENTS.md` „Web tests”: `npm test` też potrzebuje `npm run contracts` | plan 4.1 `deferred` | nie biorę: plik Process Leada (`Open`, `process:`) |
| N7 | ADR `tools/adr-gate-nodesktop-skips-headless-edge-cases.md` opisuje listę odroczoną | plan 4.7 Review Triage Log (l.113) | nie biorę: dokument decyzji architektury (`Open`) |
| N8 | komentarze 4.18 poza ASD-STE100 | plan 4.18 Review Triage Log (l.118) | nie biorę: zakres otwarty |
| N9 | lista flag w `startSession` i sondzie zrzutu | plan 4.12 Review Triage Log (l.122, l.140) | nie biorę: start żywych sond, epic-nocna-sonda-dryfu |
| N10 | DW-464, DW-465, DW-445, DW-446, DW-410, `.tsx` w strażniku 4.13, `l3-mutation` w kroku `selftests` (4.5) | plany 4.3, 4.5, 4.13; brief | nie biorę: zmiana zachowania albo poza epiką |

Pliki:

- `tools/run-gates.ps1` -- `Get-TrxCounts` (`:294-345`): grupowanie po nazwie `className.name` w `:327-342` (słownik Ordinal, lista kolejności, `{Rows; Passed; Bad}`, werdykt `:341`, rekord `runner='dotnet'` `:342`). `Get-RunnerRecords` (`:389-411`) robi to samo na wierszach `(Test, Result)` z `Result` w PASS/FAIL/SKIP. `Get-NoDesktopCount` (`:535-541`) i `Get-CountLine` (`:543-549`) mają ten sam regex; wywołania `:979`, `:980`. Wynik `Get-TrxCounts` na poziomie wyniku (`Results`, `Passed`, `Failed`, `Skipped`, `FailedNames` po `testName`, `Problems`) zostaje. Self-testy: `:1188-1236`; uruchamia je `RunGatesSelfTestTests` w `dotnet test`.
- `tools/check-dpad-verdict.ps1` -- `:231` `map-list ({0} entries: {1})`, `:237` `split-files ({0} files: {1})`; `Report` `:199-203` drukuje szczegół tylko przy FAIL; `-BreakCase split-files` `:234`, `:820`. Odwołań do tych nazw nie ma w `tools/coverage-map.json`, w `tests/` ani w plikach repo (grep 2026-12-11), więc mapy i `RunGatesScriptTests` nie zmieniasz; nazwy trafiają tylko do inwentarza biegu (`<LogDir>\inventory\cases.jsonl`).
- `tools/test-coverage-map.ps1` -- `:1321` i `:1324` (`Kind='copy'`); wzór: `:1323` (`Kind='fixture'`, `Checks=@{'check-fake.ps1'=$oneStep}`, `MapText=(& $oneNameMap $edgeName)`, `Fail=@('check-fake#1')`) i komentarz `:1322`; nazwy `$vitestName`, `$nodeName` `:1215-1217`. Komentarz `:48` („the Edge cases of DW-409”).
- `web/page/edge/netflix-detail.edge.test.ts` -- wzór ciał do przeniesienia: `FIXTURES_DIR`, `MANIFEST_FILE` (`:24-25`), `CARD` (`:28`), `RING_LIMIT_MS` (`:41`), `listedScreen` (`:76-81`), `startUrl` (`:83-85`), `pageUrl` (`:88-90`), `screenOf` (`:101-103`), `describeRing` (`:111-113`), `expectRing` (`:116-121`), `key` (`:124-128`), `ringWhenSet` (`:134-154`), `countOf` (`:168-170`), `clicksOn` (`:173-175`).
- `web/page/edge/netflix-browsing.edge.test.ts`, `netflix-watch.edge.test.ts`, `netflix-errors.edge.test.ts`, `netflix-playback.edge.test.ts`, `netflix.edge.test.ts` -- te same pomocniki (browsing `:21-123`, watch `:25-26`, `:106-181`, errors `:28-29`, `:66-80`, `:195`, playback `:26-27`, `:55-62`, netflix `:85-90`). Warianty zostają lokalne: errors `expectRing` (`:114-119`, bez `kind`), `key` (`:122`, stały `PROBE`), `ringWhenSet` (`:132`, na `waitInPage`), `start` (`:90`); watch `start` (`:118`); `countClicks` (detail `:180` z `cancel`, inne zawsze anulują); netflix.edge `CARD` (`:18`, inny selektor); `bodyOf` browsing (`:113-118`) i detail (`:156-165`) tylko po porównaniu ciał.
- `web/page/edge/page-steps.ts` -- wspólny moduł kroków (nie zmieniaj jego eksportów); `harness.ts:150` `LAYOUT_PATH` (nie zmieniaj harnessu).
- `web/page/edge/harness.edge.test.ts` (`:55`, `:184`) i `netflix.edge.test.ts` (`:108`, `:124`) -- dosłowny `'https://www.netflix.com/__ms-l3/layout.css'`. Literały `x.test` w `harness.edge.test.ts:292-294` to dane testu jednostkowego: zostają.
- `web/page/drivers/netflix/fixtures/layout.css` -- komentarz `:1-5` („the results lie in a grid”), reguła `[data-uia="gallery"]` to `flex-wrap` (`:14`). `fixture-guard.test.ts` odrzuca w arkuszu m.in. podwójny ukośnik: komentarz go nie ma.
- `web/vitest.edge.config.ts` -- `:15-16`: komentarz mówi, że tylko reporter `verbose` drukuje linię `EDGE version=<x>`; bramka podaje `--reporter=default --reporter=json` (`tools/run-gates.ps1:193`) i linię i tak ma. Wartość `reporters: ['verbose']` zostaje.
- `tests/MediaStation.Core.Tests/CiWorkflowTests.cs` -- `:200` wejście mutacji `edge-stale-comment` z tekstem „no Edge step yet”; reguła `:511-514` szuka „no Edge step”.
- `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` -- komentarz `:245` mówi, że lista „holds the Edge cases that the gate does not run”.
- `tools/coverage-map.schema.md` -- `:61` dozwolone powody `-NoDesktop` albo `deferred DW-409`; w kodzie `$allowedSkipReasons = @('-NoDesktop')` (`run-gates.ps1:206`). `:96` „the Edge cases that wait for DW-409”.
- `tests/MediaStation.Core.Tests/MoonlightAppModeLoopTests.cs` -- test `:62`, `WaitFor` 10 s (`:134-146`), `AdvanceUntil` 20 s (`:149-162`) na zegarze ściany; kod bez zmian.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- nowe wpisy na końcu pliku (ostatni: DW-465, l.4937); wzór pól: DW-463.

## Tasks & Acceptance

**Execution:**
- [ ] `tools/run-gates.ps1` -- usuń `Get-NoDesktopCount`; w `:979` wywołaj `Get-CountLine -Text $excludedText -Name 'NODESKTOP'`; w `Get-TrxCounts` zbuduj wiersze `(Test = className.name, Result)` z mapą `Passed`→PASS, `NotExecuted`/`NotRunnable`→SKIP, inne→FAIL i weź `Records` z `Get-RunnerRecords -Runner 'dotnet'`; liczniki na poziomie wyniku zostają; popraw komentarze, które nazywają usuniętą funkcję -- DW-454 (a), jeden pomocnik i jedno grupowanie
- [ ] `tools/check-dpad-verdict.ps1` -- nazwy `map-list` i `split-files`; liczba i lista przechodzą na początek szczegółu przypadku (widać je przy FAIL) -- DW-454 (c), nazwa przypadku to id w inwentarzu
- [ ] `tools/test-coverage-map.ps1` -- `no-inventory-vitest` i `no-inventory-node` jako `Kind='fixture'` jak `:1323` (`$vitestName`, `$nodeName`, `Fail=@('check-fake#1')`), komentarz przy nich; komentarz `:48`: lista jest pusta od 4.7 -- S5, S7
- [ ] `web/page/edge/netflix-cases.ts` (nowy) -- pomocniki z S3 o takim samym ciele, przeniesione z `netflix-detail.edge.test.ts`; nagłówek: po co moduł, że nie jest plikiem testu i że jest poza `tsc` jak cały folder; eksport adresu arkusza `new URL(LAYOUT_PATH, startUrl()).href` (funkcja, nie wartość liczona przy imporcie) -- S3, S4
- [ ] `web/page/edge/netflix-browsing.edge.test.ts`, `netflix-detail.edge.test.ts`, `netflix-watch.edge.test.ts`, `netflix-errors.edge.test.ts`, `netflix-playback.edge.test.ts`, `netflix.edge.test.ts` -- import pomocników z `./netflix-cases`, usuń lokalne kopie, warianty zostają; zbędne importy usuń -- S3
- [ ] `web/page/edge/harness.edge.test.ts`, `netflix.edge.test.ts` -- adres arkusza z `LAYOUT_PATH` zamiast literału (`:55`, `:184`, `:108`, `:124`) -- S4
- [ ] `web/page/drivers/netflix/fixtures/layout.css` -- komentarz: wyniki zawijają się w linie (`flex-wrap`), nie „grid” -- S4
- [ ] `web/vitest.edge.config.ts` -- komentarz `:15` zgodny z kodem (jedna linia w miejsce jednej): `verbose` dla zwykłego `npm run test:edge`, bramka podaje swoje reportery, a linia `EDGE version=<x>` jest w logu z każdym z nich -- S6
- [ ] `tests/MediaStation.Core.Tests/CiWorkflowTests.cs` -- wejście `edge-stale-comment` (`:200`) z tekstem, który ma „no Edge step”, ale nie „no Edge step yet” (np. `# The gate runs no Edge step.`); oczekiwanie wiersza bez zmian -- Verify (2)
- [ ] `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` -- komentarz `:245`: lista trzymała przypadki Edge do 4.7, teraz jest pustym literałem -- S7
- [ ] `tools/coverage-map.schema.md` -- `:61`: jedyny dozwolony powód to `-NoDesktop`; linia `deferred DW-409` to FAIL; linia `DEFERRED excluded=<n>` musi być i `n` = 0 (sprawdź w `run-gates.ps1:975-1010`); `:96`: lista jest pusta od 4.7 -- S7
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- wpis `### DW-NEW-4.15-1:` o niestabilnym `MoonlightAppModeLoopTests.A_swap_of_the_qt_and_sdl_windows_leaves_the_tile_in_foreground_and_the_shell_hidden` (origin: bramka dev 4.17, data i maszyna z planu 4.17 l.194; location `MoonlightAppModeLoopTests.cs:62`, `:134-162`; source_spec: plan 4.17; severity medium; reason: limit zegara ściany pod obciążeniem bramki, sam test zielony; powiązane DW-434, DW-463; owner: epic-luki-mapy; status open) -- S8, bez zmian kodu
- [ ] ten plan -- komendy, kody wyjścia, commit i liczby `passed` po zmianie pod `## Implementation Notes`; logi pełnych biegów w `%TEMP%\mediastation-briefs\4.15-dev-test-<k>.log` z czerwonymi testami

**Acceptance Criteria:**
- Given drzewo po sweepie, when `grep -rn -e "no Edge step yet" -e "Invoke-EdgeStep" tools .github tests`, then brak trafień (kod 1), a `$deferredEdgeCases = @()` stoi w `check-checks-module.ps1` i jego strażnik AST przechodzi.
- Given `tools/run-gates.ps1`, when szukasz `function Get-NoDesktopCount`, then jej nie ma, a linia `<Name> excluded=<n>` ma jeden czytnik i rekordy TRX oraz inwentarza jedno grupowanie.
- Given bieg `check-dpad-verdict.ps1`, when czytasz linie `CASE`, then nazwy `map-list` i `split-files` nie mają liczb ani list.
- Given cztery biegacze i bramka po sweepie, when porównujesz z bazą, then `passed` są równe (2477, 106, 115, 6367), `failed` = 0, a bramka kończy się `GATE PASS`.
- Given `deferred-work.md`, when szukasz `DW-NEW-4.15-1`, then jest jeden nowy wpis z polami jak DW-463, a teksty starszych wpisów się nie zmieniły.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

- Moduł `netflix-cases.ts`, nie `page-steps.ts`: `page-steps.ts` trzyma kroki niezależne od drivera (`page-steps.ts:1-3`); nowy moduł trzyma fixture'y, manifest i selektory Netflixa oraz asercje pierścienia tych testów. Pliku nie zbiera żaden Vitest (`vitest.edge.config.ts:11` bierze `**/*.edge.test.ts`, `vitest.config.ts:16,18` wyklucza `page/edge`), więc liczby testów się nie zmieniają. `expect` z `vitest` w module działa, bo moduł wołają tylko przypadki.
- `FIXTURES_DIR` z `import.meta.url` (`'../drivers/netflix/fixtures/'`) daje tę samą ścieżkę z tego samego folderu.
- Grupowanie w `run-gates.ps1`: `Get-RunnerRecords` już jest pomocnikiem grupującym; `Get-TrxCounts` tylko tłumaczy wynik TRX na PASS/FAIL/SKIP. Werdykt `Bad > 0 → FAIL`, `Passed = Rows → PASS`, inaczej SKIP jest ten sam, bo `Bad` w TRX to każdy wynik poza `Passed`, `NotExecuted`, `NotRunnable`.
- „Wspólne stałe `layout.css`”: żaden test nie powtarza wartości w pikselach z arkusza (rozmiar sceny już idzie z `shell/src/stage.ts`); powtarza się tylko adres arkusza, więc wspólna stała to ten adres.

## Verification

Baza (2026-12-11, ALDER, commit `8854a9b8e50e4a6ea4ffbee8369d8bb6c69a9a46`, przed zmianą):

| Komenda (w `web/` dla npm) | Kod | Wynik | Log |
|---|---|---|---|
| `npm ci` | 0 | — | `%TEMP%\mediastation-briefs\4.15-plan-npm-ci.log` |
| `npm run contracts` | 0 | — | `4.15-plan-contracts.log` |
| `npm test` | 0 | 64 plików, 2477 passed | `4.15-plan-test-1.log` |
| `npm run test:edge` (bez `build:shell`) | 1 | 104 passed, 2 failed: `shell-long-title.edge.test.ts` × 2, „index.html of the built Shell not found” (świeży worktree, brak `web/shell/dist`) | `4.15-plan-test-2.log` |
| `node --test tools/*.test.mjs` (w korzeniu) | 0 | 115 pass, 0 fail | `4.15-plan-test-3.log` |
| `dotnet test MediaStation.slnx --filter "Category!=Desktop"` (w korzeniu) | 0 | 6367 succeeded, 0 failed, 0 skipped | `4.15-plan-test-4.log` |
| `npm run build:shell` | 0 | — | `4.15-plan-build-shell.log` |
| `npm run test:edge` | 0 | 9 plików, 106 passed; `EDGE version=158.0.4370.61` | `4.15-plan-test-5.log` |

Bazą `test:edge` jest 106 (bieg po `build:shell`). Czerwień bez `build:shell` to brak kroku przygotowania, nie błąd kodu: bramka buduje Shell przed `npm-test-edge` (`run-gates.ps1:190`).

**Commands:**
- `grep -rn -e "no Edge step yet" -e "Invoke-EdgeStep" tools .github tests` -- expected: brak trafień, kod 1
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-dpad-verdict.ps1` -- expected: kod 0, `CASE PASS map-list`, `CASE PASS split-files`
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-dpad-verdict.ps1 -BreakCase split-files` -- expected: kod 1, `CASE FAIL split-files` z liczbą i listą plików w szczególe
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/test-coverage-map.ps1 -SelfTest` -- expected: kod 0, `no-inventory-vitest` i `no-inventory-node` PASS
- `npm run contracts`, potem `npm run typecheck` (w `web/`) -- expected: kod 0
- `npm test` (w `web/`) -- expected: kod 0, 2477 passed
- `npm run build:shell`, potem `npm run test:edge` (w `web/`) -- expected: kod 0, 106 passed, linia `EDGE version=`
- `node --test tools/*.test.mjs` -- expected: kod 0, 115 pass (w tym `l3-mutation.test.mjs`)
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- expected: kod 0, 6367 succeeded (w tym `RunGatesSelfTestTests`, `RunGatesScriptTests`, `CiWorkflowTests`, `ConfigurationPlaceGuardTests`)
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.15` (najwyżej dwa razy w całej budowie, ok. 1160 s) -- expected: kod 0, `GATE PASS`, `CHECKS … deferred=0`
- `git diff --stat` -- expected: tylko pliki z Tasks; bez zmian końców linii w całych plikach

**Manual checks (if no CLI):**
- `deferred-work.md`: jeden nowy wpis `DW-NEW-4.15-1` na końcu, starsze wpisy bez zmian (`git diff` pokazuje tylko dodane linie).

Live (not-applicable: live checks off): żadna pozycja tego ticketu nie potrzebuje aplikacji, okna ani żywego checku; verification stage off.

## Auto Run Result

- Status: `ready-for-dev` (HALT po planowaniu, zgodnie z wywołaniem `4.15 full. Halt after planning.`). Ran on ALDER (`ALDER`, `B760 Pro RS/D4`), worktree `soaring-comet`, gałąź `ticket/4.15-refactor-sweep`, baza `8854a9b8e50e4a6ea4ffbee8369d8bb6c69a9a46` (`git merge-base --is-ancestor` kod 0).
- Route `full` (pinned), risk `low` (z ticketu; badanie go nie podnosi: każda zmiana ma test, który ją pilnuje, i liczby `passed` są bramą).
- Zakres: S1–S8 wzięte, N1–N10 niewzięte z powodem (Code Map). Liczby bazy w `## Verification`.
- `followup_review_recommended: false` (ustawia go tylko step-04).
- Uwaga dla dev: w świeżym worktree `npm run test:edge` potrzebuje wcześniej `npm ci`, `npm run contracts` i `npm run build:shell`; `_bmad/custom/config.user.toml` skopiowany z głównego checkoutu (git-ignored), bo `tickets.py find` go wymaga.
