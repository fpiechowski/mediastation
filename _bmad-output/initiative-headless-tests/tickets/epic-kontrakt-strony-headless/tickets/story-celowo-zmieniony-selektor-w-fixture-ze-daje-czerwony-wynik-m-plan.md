---
title: "Celowo zmieniony selektor w fixture'ze daje czerwony wynik (MS_FIXTURE_DIR)"
type: feature
ticket: '5'
created: '2026-12-06'
status: ready-for-dev
baseline_revision: 'd0db03b945a26c744c0135181a181ca343f96ea9'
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

**Problem:** Harness L3 (4.3, 4.4) czyta fixture'y tylko z `web/page/drivers/<driver>/fixtures`. Nie ma zmiennej `MS_FIXTURE_DIR` (AD-19, „Świeży zrzut”), nie ma liczby wykonanych przypadków na plik i nie ma dowodu, że zmieniony selektor drivera daje czerwony test (Done when 2, R9).

**Approach:** Harness bierze pliki HTML z `MS_FIXTURE_DIR`, gdy zmienna jest ustawiona; arkusz `layout.css` zostaje z repo. Przypadek L3 deklaruje swoje pliki w `task.meta.fixtures`; przy zmiennej przypadek bez swojego pliku nie powstaje. Czysta funkcja i CLI w `tools/` liczą wykonane przypadki na plik z raportu JSON Vitest. Test mutacji L4 (`node --test`) zmienia `data-uia="nav-home"` w kopii `browse.html` i uruchamia przypadek tracera 4.4 jako proces potomny: kopia zmieniona daje czerwień, kopia bez zmiany zieleń, folder bez pliku `probe: true` daje 0 przypadków na tym pliku.

## Boundaries & Constraints

**Always:**
- Zmienna: `process.env['MS_FIXTURE_DIR']` czytana przy każdym `openFixture` i w pomocniku przypadków, nie przy imporcie. Pusta albo z samych spacji = brak zmiennej. Ścieżka względna: `path.resolve` (dla `npm run test:edge` od `web/`). Zmienna ustawiona na ścieżkę, która nie jest folderem: wyjątek `MS_FIXTURE_DIR is not a folder: <ścieżka>`, nie pominięcie.
- Kolejność źródeł w `openFixture`: opcja `fixturesDir` (pliki HTML i `layout.css` z tego folderu, zachowanie 4.4 bez zmian), potem `MS_FIXTURE_DIR` (pliki HTML z niego, `layout.css` z `fixtures/` drivera w repo, AD-19: „ten sam arkusz działa dla fixture'ów z repo i dla świeżych zrzutów”), potem `fixtures/` drivera.
- Przypadek na pliku fixture'u powstaje przez jeden pomocnik (seed: `fixtureCase(files, title, fn)` w `web/page/edge/fixture-cases.ts`). Pierwsza instrukcja przypadku: `task.meta.fixtures = [...files]`. Bez zmiennej przypadek powstaje zawsze (brak pliku w repo to czerwień z `ENOENT`). Ze zmienną przypadek powstaje tylko, gdy każdy jego plik jest w folderze zmiennej; inaczej nie powstaje (0 wykonanych, nie `skip`).
- Liczba wykonanych przypadków pliku = liczba wpisów `assertionResults` raportu JSON Vitest ze `status` `passed` albo `failed` i z tym plikiem w `meta.fixtures`. `skipped`, `pending`, `todo` i wpis bez `meta.fixtures` nie liczą się.
- CLI liczenia: `node tools/l3-fixture-cases.mjs <raport.json> [<screens.json>]` (domyślnie `web/page/drivers/netflix/fixtures/screens.json` od folderu skryptu). Wypisuje po jednej linii na wpis listy, w kolejności listy: `L3 FIXTURE file=<file> probe=<true|false> executed=<n>`; potem `L3 FIXTURE-UNKNOWN file=<file>` dla pliku z `meta.fixtures`, którego nie ma na liście. Kod 0; 1 przy pliku nieznanym albo raporcie, który nie jest czytelnym JSON z `testResults`; 2 przy złych argumentach.
- Test mutacji uruchamia potomka bez powłoki: `process.execPath` z `web/node_modules/vitest/vitest.mjs run --config vitest.edge.config.ts page/edge/netflix.edge.test.ts [-t <wzorzec>] --reporter=json --outputFile.json=<plik w folderze tymczasowym>`, `cwd` = `web/`, `env` z `MS_FIXTURE_DIR`, limit czasu na potomka. Przed biegami: `node web/scripts/build-page.mjs` (kod 0), a brak `web/contracts/host/host-literals.json` to FAIL z poleceniem `npm run contracts`. Raporty i kopie fixture'ów tylko w folderze tymczasowym testu, usuwanym w `after`; nic w `-LogDir` bramki.
- Mutacja: dokładnie jedno wystąpienie `data-uia="nav-home"` w kopii `browse.html` zmienione na `data-uia="nav-home-renamed"` (test sprawdza liczbę 1 przed zamianą). Pliki w `web/page/drivers/netflix/fixtures/` po teście bez zmian (test porównuje treść `browse.html` przed i po).
- Przypadki testu mutacji wypisują dowód przez `t.diagnostic`: selektor, kod wyjścia potomka, status i komunikat przypadku tracera, linie `L3 FIXTURE`.
- Kod, komentarze i nazwy testów po angielsku; każdy plik ma komentarz nagłówka z AD-19 i ticketem 4.5. Czekanie na zdarzenie albo stan z limitem, nie na stały czas (DW-463).

**Never:**
- Zmiana plików HTML fixture'ów, `layout.css`, `screens.json`, `driver.ts` ani innego kodu produktu (`src/`, `web/page/runtime/`, `web/page/drivers/**/*.ts`).
- `tools/MediaStation.Checks.psm1`, `tools/check-checks-module.ps1` (ticket 4.6), `tools/run-gates.ps1`, `tools/run-all-check-selftests.ps1`, `.github/workflows/ci.yml`, krok `npm-test-edge` i inwentarz `vitest-edge` (ticket 8), `tools/coverage-map.json` (ticket 14), wpis DW-410, DW-464, DW-465.
- Ocena „nie dotyczy”, `drift` albo werdykt sondy (epic-nocna-sonda-dryfu): ten ticket tylko wypisuje liczby.
- `it.skip`, `skipIf`, `ctx.skip()`, `test.skip`/`todo` w `node:test`; Edge z oknem, konto Netflix, `tools/check-*`, aplikacja.
- Nowa zależność npm; `import.meta.env` i `process.env.NODE_ENV` w `web/page/edge` (także w komentarzu).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Mutacja | folder tymczasowy z kopią `browse.html`, `nav-home` → `nav-home-renamed`; `MS_FIXTURE_DIR` na folder; `-t` tracera | kod potomka ≠ 0; w raporcie przypadek `reports the screen browse, answers the action and puts the ring on a visible card` ma `failed`, komunikat zawiera `name: 'browse'` (sonda: `expected { name: 'error', root: true } to match object { name: 'browse' }`); `browse.html` `executed=1` | brak raportu albo brak przypadku w raporcie: FAIL testu z wyjściem potomka |
| Kontrola | ten sam folder z kopią bez zmiany | kod 0; przypadek tracera `passed`; `browse.html` `executed=1` | jak wyżej |
| Folder bez pliku `probe: true` | folder tylko z kopią `browse-progress-row.html` (`probe: false`); cały `netflix.edge.test.ts` bez `-t` | kod 0; każdy przypadek raportu `passed` (tylko przypadek folderu biegu); każdy wpis `screens.json` `executed=0`; brak `FIXTURE-UNKNOWN`; Edge nie startuje | brak |
| Bez zmiennej (bramka, `npm run test:edge`) | `MS_FIXTURE_DIR` nieustawione | te same przypadki co w 4.4 plus przypadek folderu biegu; wszystkie `passed`; `browse.html` `executed=4`, `browse-progress-row.html` `executed=1`, reszta 0 | brak |
| Zmienna na nie-folder | `MS_FIXTURE_DIR` = ścieżka, której nie ma | wyjątek `MS_FIXTURE_DIR is not a folder: …`; plik testów czerwony | FAIL, nie pominięcie |
| Liczenie (czysta funkcja) | raporty syntetyczne | `passed` i `failed` liczą się; `skipped`/`pending`/`todo` i wpis bez `meta` nie; dwa pliki w jednym `meta` liczą się dla obu; plik spoza listy trafia do `unknown`; plik bez przypadku ma 0 | raport bez `testResults` albo nie JSON: CLI kod 1; brak argumentu: kod 2 |

</intent-contract>

## Code Map

- `web/page/edge/harness.ts` -- `DRIVERS_DIR` (l. 121), `OpenFixtureOptions.fixturesDir` (l. 46-47), `openFixture` (l. 513-561: `folder = fixturesDir ?? join(driverDir, 'fixtures')`, l. 516; `sheetFile = join(folder, 'layout.css')`, l. 520). Tu: nowy eksport `fixtureSource(driver)` → `{ dir, fromEnv }` (zmienna albo `fixtures/` drivera, walidacja folderu) i dwa foldery w `openFixture`: HTML z opcji / zmiennej / repo, arkusz z opcji / repo. Komentarz nagłówka (l. 1-16) dostaje zdanie o `MS_FIXTURE_DIR`. Reszta bez zmian.
- `web/page/edge/fixture-cases.ts` (nowy) -- `fixtureCase(files, title, fn)`: `it` z Vitest; `fn` dostaje kontekst testu; reguły z Always. Poza `tsc` (`web/tsconfig.json` wyklucza `page/edge`), poza `npm test` (nie `*.test.ts`).
- `web/page/edge/netflix.edge.test.ts` (4.4) -- cztery przypadki przez `fixtureCase`: tracer `['browse.html']` (l. 90), bez arkusza `['browse.html']` (l. 110; `cpSync` z `fixtureSource('netflix').dir` zamiast `FIXTURES_DIR`), drugi fixture `['browse.html', 'browse-progress-row.html']` (l. 128), `trustedKey` `['browse.html']` (l. 147). Tytuły `describe` i `it` bez zmian (test mutacji szuka tytułu tracera). `FIXTURES_DIR` zostaje dla `manifest.json` i `screens.json` (lista z repo). Nowy `describe('L3 fixtures: the folder of the run')` z jednym przypadkiem bez Edge i bez `meta`: folder z `fixtureSource` istnieje, a `fromEnv` odpowiada zmiennej. Dzięki niemu plik nigdy nie ma zera przypadków.
- `web/page/edge/harness.edge.test.ts` -- `openFixture` w l. 42 i l. 92 dostaje jawne `fixturesDir` = `fixtures/` Netflixa w repo: testy harnessu nie zależą od zmiennej. Nowe przypadki harnessu (bez Edge, `process.env` przywracane w `finally`): kolejność źródeł i walidacja `fixtureSource`; `openFixture` ze zmienną bierze arkusz z repo (przypadek z Edge: folder zmiennej z samym `browse.html`, żądanie `…/__ms-l3/layout.css` ma `fulfill`).
- `tools/l3-fixture-cases.mjs` (nowy) -- eksport `fixtureCaseCounts(report, entries)` → `{ rows: [{ file, probe, executed }], unknown: string[] }` i CLI z Always (`import.meta.url` = `process.argv[1]` jak inne skrypty `tools/*.mjs`).
- `tools/l3-fixture-cases.test.mjs` (nowy) -- czysta funkcja i CLI (raport w folderze tymczasowym, `spawnSync(process.execPath, …)`): wiersz „Liczenie” macierzy.
- `tools/l3-mutation.test.mjs` (nowy) -- trzy przypadki macierzy (mutacja, kontrola, folder bez `probe: true`); `before`: `build-page.mjs`, sprawdzenie `host-literals.json`; `after`: folder tymczasowy usunięty. Liczy przez `fixtureCaseCounts`.
- `web/page/drivers/netflix/driver.ts:68` -- `MEMBER_PAGE = 'a[data-uia="nav-home"]'`; `recognizeScreen` (l. 566, 569): bez tego elementu nie ma ekranu `browse`. `web/page/runtime/screen.ts:13,81-84` -- nierozpoznany ekran zgłasza się jako `error` po `UNRECOGNIZED_AFTER_MS` = 10 s. Tylko do odczytu.
- `web/page/drivers/netflix/fixtures/browse.html` -- jedno wystąpienie `data-uia="nav-home"`; `screens.json` -- 19 wpisów, `probe: true` dla `browse.html`, `modal.html`, `profiles.html`, `search.html`, `title.html`. Tylko do odczytu.
- `tools/run-all-check-selftests.ps1:148,186-198` -- krok bramki `selftests` uruchamia każdy `tools/*.test.mjs` w jednym `node --test` (raport JUnit → inwentarz `node`); skip i todo to FAIL (AD-20). Kroki `npm-ci` i `npm-contracts` biegną przed nim, więc `web/node_modules` i `host-literals.json` są. Tylko do odczytu.
- `web/node_modules/vitest` 5.0.5 -- reporter JSON zapisuje `meta` każdego przypadku (sprawdzone sondą); opcja `--outputFile.json=<plik>`.

## Tasks & Acceptance

**Execution:**
- [ ] `web/page/edge/harness.ts` -- `fixtureSource(driver)` i dwa foldery w `openFixture` (Always, Code Map); komentarz nagłówka. -- verify (1), (2).
- [ ] `web/page/edge/fixture-cases.ts` -- nowy pomocnik `fixtureCase`. -- verify (2).
- [ ] `web/page/edge/netflix.edge.test.ts` -- cztery przypadki przez `fixtureCase`, `cpSync` ze źródła biegu, przypadek folderu biegu. -- verify (1), (2), (3).
- [ ] `web/page/edge/harness.edge.test.ts` -- jawne `fixturesDir` w l. 42 i 92; przypadki `fixtureSource` i arkusza z repo przy zmiennej. -- verify (2), (3).
- [ ] `tools/l3-fixture-cases.mjs` -- funkcja i CLI liczenia. -- verify (2).
- [ ] `tools/l3-fixture-cases.test.mjs` -- przypadki wiersza „Liczenie”. -- verify (2), (3).
- [ ] `tools/l3-mutation.test.mjs` -- trzy przypadki: mutacja, kontrola, folder bez `probe: true`; diagnostyka z dowodem. -- verify (1), (2).

**Acceptance Criteria:**
- Given ALDER z Edge 158, `npm ci` i `npm run contracts` w `web/`, when w katalogu repo biegnie `node --test tools/l3-mutation.test.mjs`, then kod 0, 3 testy `pass`, 0 `skip`/`todo`, a wyjście ma selektor `nav-home`, kod potomka mutacji różny od 0 z komunikatem przypadku tracera, kod 0 kontroli i linie `L3 FIXTURE file=browse.html probe=true executed=0` biegu bez pliku `probe: true`.
- Given gałąź z całą zmianą, when w `web/` biegnie `npm run test:edge -- --reporter=verbose --reporter=json --outputFile.json=<plik>` bez `MS_FIXTURE_DIR`, a potem `node tools/l3-fixture-cases.mjs <plik>`, then oba kod 0; każdy przypadek `passed`, 0 `skipped`; CLI daje `browse.html` `executed=4`, `browse-progress-row.html` `executed=1`, inne 0, bez `FIXTURE-UNKNOWN`.
- Given gałąź z całą zmianą, when biegną `node --test` na wszystkich `tools/*.test.mjs`, `npm test` i `npm run typecheck` w `web/`, then każde kod 0.
- Given gałąź z całą zmianą na ALDER, when biegnie `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.5`, then ostatnia linia `GATE PASS` (w kroku `dotnet-test` `dotnet test --filter "Category!=Desktop"`), a krok `selftests` ma nowe testy w inwentarzu `node`.
- Given gałąź z całą zmianą, when biegnie `git diff --stat d0db03b945a26c744c0135181a181ca343f96ea9 -- web/page/drivers web/page/runtime src`, then brak zmian.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

- Sonda planu (2026-12-06, ALDER B760 Pro RS/D4, Edge `158.0.4370.61`, plik tymczasowy `web/page/edge/probe45.edge.test.ts`, usunięty; log i raport `%TEMP%\mediastation-briefs\4.5-plan-probe\probe-1.log`, `probe-1.json`): `browse.html` z `nav-home` → `nav-home-renamed` przez `edit` harnessu. Po 10,2 s strona zgłosiła `screen` `{ name: 'error', root: true }` (fallback nierozpoznanego ekranu); `deliver` dał `handled`, `actionResult` `{ target: 'none' }`; asercja tracera: `AssertionError: expected { name: 'error', root: true } to match object { name: 'browse' }`. Bieg potomka 12 s, kod 1. Raport JSON (`--reporter=json --outputFile.json=…`) miał przypadek ze `status: failed` i `meta: { fixtures: ['browse.html'] }` ustawionym w ciele testu.
- Decision (2026-12-06 (auto), plan): mutowany selektor to `MEMBER_PAGE = 'a[data-uia="nav-home"]'` w `web/page/drivers/netflix/driver.ts:68`, od którego `recognizeScreen` wybiera ekran przeglądania (ticket: „atrybut `data-uia`, od którego driver wybiera ekran”). Nowa wartość `nav-home-renamed` dalej pasuje do `a[data-uia^="nav-"]` nagłówka i arkusza, więc zmienia się tylko rozpoznanie ekranu. Czerwień to asercja ekranu, nie limit czasu (10 s strony < 15 s `waitMessage`).
- Decision (2026-12-06 (auto), plan): przy `MS_FIXTURE_DIR` arkusz pochodzi z `fixtures/` drivera w repo. AD-19 mówi, że jeden arkusz drivera działa też dla świeżych zrzutów, a ticket kopiuje tylko `browse.html`. Opcja `fixturesDir` zostaje jak w 4.4 (arkusz z tego folderu), bo przypadek „bez arkusza” na niej stoi.
- Decision (2026-12-06 (auto), plan): przypisanie przypadku do pliku to `task.meta.fixtures` (reporter JSON Vitest je zapisuje), a nie konwencja nazw. Tytuły 4.4 zostają, a przypadek z dwoma plikami liczy się dla obu.
- Decision (2026-12-06 (auto), plan): plik brakujący w folderze zmiennej daje przypadek, który nie powstaje (0 wykonanych), a nie `skip`: AD-20 liczy każdy `skip` Vitest jako FAIL, a ocena „nie dotyczy” i `drift` należy do sondy (AD-23).
- Decision (2026-12-06 (auto), plan): testy `harness.edge.test.ts` biorą fixture'y z repo jawnie. To testy harnessu, a nie kontrakt strony, więc bieg na świeżym zrzucie nie może ich zaczerwienić z powodu brakującego pliku.
- Decision (2026-12-06 (auto), plan): liczby wypisuje CLI na raporcie JSON, a nie własny reporter Vitest: jedno źródło (raport JSON, AD-19), a krok `npm-test-edge` (ticket 8) i sonda mogą wołać CLI albo funkcję.
- Czas: test mutacji to trzy biegi potomka (kontrola ok. 5 s, mutacja ok. 13 s, folder bez `probe: true` ok. 3 s, bez Edge) plus `build-page.mjs`; razem ok. 25 s w kroku `selftests`, równolegle z innymi plikami `node --test`. Plan zapisuje zmierzony czas kroku `selftests` i całej bramki (baza 1026 s na `ef3c2d2`, Notes epiki).

## Verification

Maszyna: ALDER (`B760 Pro RS/D4`, Windows 11 Home), sprawdzona 2026-12-06 w sesji planu. Każdy pełny bieg testów: całe wyjście do `%TEMP%\mediastation-briefs\4.5-<etap>-test-<k>.log`; w planie ścieżka, kod wyjścia, commit i nazwa każdego czerwonego testu.

**Commands:**
- `npm ci`, `npm run contracts` w `web/` -- expected: kod 0.
- `node --test tools/l3-fixture-cases.test.mjs tools/l3-mutation.test.mjs` w katalogu repo -- expected: kod 0, 0 `skipped`/`todo`; wyjście z diagnostyką mutacji (selektor, kody, komunikat asercji, linie `L3 FIXTURE`); zapisać czas.
- `node --test` na wszystkich `tools/*.test.mjs` -- expected: kod 0.
- `npm run test:edge -- --reporter=verbose --reporter=json --outputFile.json=%TEMP%\mediastation-briefs\4.5-<etap>-edge.json` w `web/`, potem `node tools/l3-fixture-cases.mjs <ten plik>` -- expected: oba kod 0; liczby jak w AC 2; linia `EDGE version=`.
- Po biegach z Edge: `powershell -NoProfile -Command "@(Get-CimInstance Win32_Process -Filter \"Name='msedge.exe'\" | Where-Object CommandLine -like '*ms-l3-edge-*').Count"` -- expected: `0`.
- `npm test` i `npm run typecheck` w `web/` -- expected: kod 0; 0 trafień `edge.test` w logu `npm test`.
- `git grep -nE "\.skip\(|skipIf|todo\(|import\.meta\.env|NODE_ENV" -- web/page/edge tools/l3-*.mjs` -- expected: kod 1 (pliki nieśledzone: `grep -rnE` przed commitem).
- `git diff --stat d0db03b945a26c744c0135181a181ca343f96ea9 -- web/page/drivers web/page/runtime src` -- expected: pusto.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.5` -- expected: `GATE PASS`, kod 0; `dotnet test` z `--filter "Category!=Desktop"` biegnie raz w kroku `dotnet-test`, więc osobnego `dotnet test` nie ma; zapisać czas kroku `selftests` i bramki.

**Live (not-applicable: live checks off):**
- Brak pozycji żywych: headless Edge na fixture'ach to L3/L4 (AD-18, AD-19). Edge z oknem, konto Netflix, `tools/check-*` i aplikacja: `not-applicable`, powód `live checks off`.

**Record (plan, ALDER B760 Pro RS/D4, 2026-12-06, baza `d0db03b945a26c744c0135181a181ca343f96ea9`; logi w `%TEMP%\mediastation-briefs\`):**
- `npm ci` kod 0 (`4.5-plan-npmci.log`); `npm run contracts` kod 0 (`4.5-plan-contracts.log`); `npm run build:page` kod 0 (`4.5-plan-buildpage.log`).
- `npm run test:edge`: kod 0, 2 pliki, 18 testów passed, 12 s, `EDGE version=158.0.4370.61` (`4.5-plan-test-1.log`). Brak czerwonych testów.
- `npm test`: kod 0, 64 pliki, 2477 testów passed (`4.5-plan-test-2.log`). Brak czerwonych testów.
- `node --test tools/cdp.test.mjs tools/netflix-probe-common.test.mjs tools/probe-slow-netflix.test.mjs`: kod 0, 65 testów pass, 0 skipped, 0 todo, 16 s (`4.5-plan-test-3.log`). Brak czerwonych testów.
- Sonda planu (nie test, plik usunięty): `4.5-plan-probe\probe-1.log`, kod 1 (oczekiwana czerwień mutacji).

## Auto Run Result

Status: ready-for-dev. Etap plan (bmad-build-auto, route `full`, `Halt after planning.`), ALDER (B760 Pro RS/D4, Windows 11 Home), baza `d0db03b945a26c744c0135181a181ca343f96ea9`, 2026-12-06.

- Plan sprawdzony wobec standardu „Ready for Development”: 7 zadań z plikiem i działaniem, kolejność według zależności (harness, pomocnik, testy L3, narzędzia liczenia, test mutacji), 5 AC w Given/When/Then na `node --test`, `npm run test:edge` z CLI, `npm test`, `typecheck`, bramce i `git diff`, bez TBD.
- Mutowany selektor: `MEMBER_PAGE = 'a[data-uia="nav-home"]'` (`web/page/drivers/netflix/driver.ts:68`), w kopii `browse.html` `nav-home` → `nav-home-renamed`. Dowód czerwieni z sondy planu: `AssertionError: expected { name: 'error', root: true } to match object { name: 'browse' }` (Design Notes).
- Ticket sprawdzony wobec AD-19, AD-20 i AD-22 na master (`d0db03b`): zgodny. AD-19 nie podaje źródła arkusza przy `MS_FIXTURE_DIR`, sposobu przypisania przypadku do pliku ani formy „nie dotyczy”; plan rozstrzyga je jako `(auto)` w Design Notes. Brak w AD-20: krok `selftests` (L4, `node --test`) uruchamia od tego ticketu headless Edge przez test mutacji i potrzebuje `web/node_modules` i `host-literals.json` z kroków `npm-ci` i `npm-contracts`; AD-20 opisuje Edge tylko w kroku L3 (`npm-test-edge`). Zgłoszone w handoffie pod Open.
- Testy bazowe: `npm run test:edge` kod 0 (18), `npm test` kod 0 (2477), `node --test` kod 0 (65). Kod produktu bez zmian.
- `followup_review_recommended: false` (ustawia go tylko Finalize kroku 4). `warnings`: brak. Nowe wpisy DW: brak.
