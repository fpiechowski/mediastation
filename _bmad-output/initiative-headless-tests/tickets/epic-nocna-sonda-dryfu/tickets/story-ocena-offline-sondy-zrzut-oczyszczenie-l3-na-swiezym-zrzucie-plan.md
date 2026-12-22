---
title: 'Ocena offline sondy: zrzut, oczyszczenie, L3 na świeżym zrzucie i sygnał KEPT_UIA daje pass, drift albo error'
type: feature
ticket: '1'
created: '2026-12-22'
status: built
baseline_revision: '6c1f6e03a5215fa2dbf152c9a0e61be9b923313f'
route: full
route_source: pinned
risk: high
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: true
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
warnings: []
deferred:
  - summary: 'TestWaitTests.AdvanceUntilAsync_fails_after_its_fake_time_limit has a 2 s wall-clock limit and fails under machine load (DW-NEW-7.1-1)'
    evidence: 'See entry DW-NEW-7.1-1 in deferred-work.md.'
    location: 'tests/MediaStation.Core.Tests/TestWaitTests.cs'
    severity: low
  - summary: 'drift-probe-assess.mjs does not see unhandled Vitest errors when a red case is also present (DW-NEW-7.1-2)'
    evidence: 'See entry DW-NEW-7.1-2 in deferred-work.md.'
    location: 'tools/drift-probe-assess.mjs'
    severity: low
  - summary: 'drift-probe-assess.mjs writes web/page/dist/runtime.js without a lock (DW-NEW-7.1-3)'
    evidence: 'See entry DW-NEW-7.1-3 in deferred-work.md.'
    location: 'tools/drift-probe-assess.mjs'
    severity: low
  - summary: 'process-tree kill at the L3 limit is not checked against a real Vitest with Edge (DW-NEW-7.1-4)'
    evidence: 'See entry DW-NEW-7.1-4 in deferred-work.md.'
    location: 'tools/drift-probe-assess.mjs'
    severity: low
  - summary: 'gate step selftests has a small time margin (1250-1255 s of 1500 s on ALDER) (DW-NEW-7.1-5)'
    evidence: 'See entry DW-NEW-7.1-5 in deferred-work.md.'
    location: 'tools/run-gates.ps1'
    severity: low
---

Maszyna planu: **ALDER** (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`). Worktree `C:\Users\fpiec\mediastation_worktrees\crystal-tide`, gałąź `ticket/7.1-ocena-offline-sondy-zrzut-oczyszczenie-l3-na`, baza `6c1f6e03` (master po epice 6). Ticket `epic-nocna-sonda-dryfu/7.1` (`tickets.py find 7.1`), tracker MED-136. Architektura: AD-23 („Ocena offline”, „Wynik”, linie 1353-1362), AD-19 („Świeży zrzut”, linia 1105), AD-21 (worktree biegu).

<intent-contract>

## Intent

**Traces:** R6

**Problem:** Sonda dryfu (AD-23) potrzebuje oceny offline: świeży zrzut ekranów Netflixa ma dać `pass`, `drift` albo `error`. Takiego narzędzia nie ma. `tools/l3-fixture-cases.mjs` daje tylko liczby przypadków na plik i mówi wprost, że werdykt to zadanie sondy.

**Approach:** Nowe narzędzie Node `tools/drift-probe-assess.mjs`. Bierze katalog surowych zrzutów, pusty katalog roboczy poza repo, katalog repo i flagę „`/browse` przechwycony”. Oczyszcza pliki `probe: true` sanitizerem repo, uruchamia L3 Netflixa na headless Edge z `MS_FIXTURE_DIR` na katalogu roboczym, liczy przypadki na plik z raportu JSON Vitest, porównuje wartości `KEPT_UIA` fixture'u repo z surowym zrzutem i wypisuje jeden obiekt JSON z kodem 0, 1 albo 2.

## Boundaries & Constraints

**Always:**
- Wynik to tylko `pass`, `drift` albo `error`; kod wyjścia 0, 1, 2. Stan bez pełnego dowodu nigdy nie daje `pass` (AD-23).
- Pierwszeństwo: `error` przed `drift`, `drift` przed `pass`.
- Zakres: tylko wpisy `screens.json` z `probe: true` z repo podanego w `--repo`. Pliki `probe: false` i inne pliki zrzutu narzędzie pomija.
- Wyjście bez tytułów, nazw profili i adresów: tylko nazwy plików, ekranów, przypadków L3 i wartości `data-uia`. Tekst błędu ma adresy zamienione na `<url>` i najwyżej 500 znaków.
- Narzędzie nie commituje, nie pisze w repo i nie pisze w `web/page/drivers/netflix/fixtures/`. Jedyny zapis poza katalogiem roboczym to `web/page/dist/runtime.js` z `build-page.mjs` (git-ignored, jak w `npm run test:edge`).
- Każdy proces potomny: `node` bez powłoki, z limitem czasu. Edge tylko headless, przez harness L3 (AD-18, AD-19).
- Każdy nowy przypadek testu ma przypadek ujemny (wspólny `verify` epiki).

**Never:**
- Bez części żywej: bez CDP do konta, bez Edge z oknem, bez `account-read` i `account-manual`, bez `could-not-run` (przechwycenie, wpis 7.5).
- Bez planu ekranów i klasyfikacji strony (7.4), przechwytywania i źródła flagi `/browse` (7.5), podsumowania nocy i powiadomienia (7.6), pozycji skryptu biegu i `report.json` (7.7), retencji surowych zrzutów.
- Bez zmian w `web/scripts/sanitize-fixture.mjs`, `screens.json`, fixture'ach, `manifest.json`, `web/page/edge/*` (także `harness.ts`) i `tools/l3-fixture-cases.mjs`.
- Bez kopii logiki: liczby przypadków z `fixtureCaseCounts`, oczyszczenie z CLI sanitizera, `KEPT_UIA` z modułu sanitizera repo.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| R6 | Zrzut zgodny z repo | 5 plików `probe: true` = kopie fixture'ów repo, `--browse-captured yes` | `result: pass`, kod 0, `executed` > 0 dla każdego z 5 plików, `findings: []` | brak |
| R6 | Zmieniony selektor drivera | `browse.html` z `data-uia="nav-home"` zmienionym na `nav-home-renamed` | `result: drift`, kod 1; `findings` ma `l3-red` dla `browse.html`/`browse` z nazwą przypadku i `kept-uia-missing` z `nav-home` | brak |
| R6 | Brak wartości `KEPT_UIA`, L3 zielony | `browse.html` bez jednej wartości `KEPT_UIA`, której driver nie czyta | `result: drift`, kod 1; `kept-uia-missing` dla `browse.html` z tą wartością; brak `l3-red` dla tego pliku | brak |
| R6 | Brak pliku `probe: true`, `/browse` przechwycony | pusty katalog zrzutu (albo bez części plików), `--browse-captured yes` | `result: drift`, kod 1, `missing` dla każdego brakującego pliku | L3 nie biegnie, gdy nie ma żadnego pliku |
| R6 | Brak pliku `probe: true`, `/browse` nieprzechwycony | jak wyżej, `--browse-captured no` | `result: error`, kod 2, `reason: probe-files-missing`, `missing` dla plików | L3 nie biegnie |
| R6 | Zero przypadków L3 na pliku | plik obecny, `executed` = 0 | `drift` przy `yes` (`zero-cases`), `error` przy `no` (`reason: probe-files-missing`) | brak |
| R6 | Czerwony przypadek poza plikami zrzutu | czerwony przypadek bez `meta.fixtures` z pliku `probe: true` | `result: error`, kod 2, `reason: l3-red-outside-dump`, nazwy przypadków | nigdy `drift` ani `pass` |
| R6 | Awaria narzędzia | zły albo brakujący argument; `--repo` bez `web/node_modules`; brak `host-literals.json` lub `msedge.exe`; katalog roboczy niepusty albo w repo; sanitizer z kodem ≠ 0; brak raportu Vitest; przekroczony limit czasu | `result: error`, kod 2, `reason` z listy Design Notes | nigdy `pass` |

</intent-contract>

## Code Map

- `web/page/drivers/netflix/fixtures/screens.json` -- lista plików; 5 wpisów `probe: true`: `browse.html` (browse), `modal.html` (modal), `profiles.html` (profiles), `search.html` (search), `title.html` (title). Tylko czytać.
- `web/scripts/sanitize-fixture.mjs` -- CLI `--in --out --screen [--date]`, kod 2 przy złym argumencie, wyjątek przy złym ekranie albo dacie; `export const KEPT_UIA` (linia 12). Moduł na górze importuje tylko `node:*` (jsdom ładuje dopiero CLI), więc dynamiczny import z `--repo` jest tani. Tylko czytać.
- `tools/l3-fixture-cases.mjs` -- `fixtureCaseCounts(report, entries)` daje `rows[{file, probe, executed}]` i `unknown`; liczy tylko `passed` i `failed` z `meta.fixtures`. Użyć bez zmian.
- `tools/l3-mutation.test.mjs` -- wzór: `spawnSync(process.execPath, [VITEST, 'run', '--config', 'vitest.edge.config.ts', <plik>, '--reporter=json', '--outputFile.json=<raport>'], { cwd: WEB, env: { ...process.env, MS_FIXTURE_DIR } })`; `build-page.mjs` przed L3; warunki wstępne (`vitest.mjs`, `host-literals.json`); folder w `tmpdir()`; asercje, że fixture repo się nie zmienił. Test 3 pokazuje, że folder bez pliku daje 0 przypadków tego pliku i żadnego `skip`.
- `web/page/edge/harness.ts:183-197` -- `fixtureEnvDir()`/`fixtureSource()`: `MS_FIXTURE_DIR` podmienia katalog HTML, arkusz `layout.css` zostaje z repo; zmienna wskazująca nie-katalog rzuca błąd. `edgeCandidates()` (linia 212): `ProgramFiles(x86)`, `ProgramFiles`, `LOCALAPPDATA` + `Microsoft\Edge\Application\msedge.exe`.
- `web/page/edge/fixture-cases.ts:21-52` -- z `MS_FIXTURE_DIR` przypadek i suita powstają tylko, gdy folder ma wszystkie ich pliki; inaczej 0 wykonanych przypadków, bez `skip`.
- `web/page/edge/collect-fixture-cases.mjs:24` -- usuwa `MS_FIXTURE_DIR`: sprawdza kontrakt repo, nie zrzut. Narzędzie go nie używa.
- `web/page/edge/netflix*.edge.test.ts` -- przypadki L3 drivera Netflixa. Każdy z 5 plików `probe: true` ma własne przypadki z jednym plikiem (np. `netflix-browsing.edge.test.ts:396` `search.html`, `netflix-detail.edge.test.ts:347` `title.html`, tracer `browse.html` w `netflix.edge.test.ts`).
- `web/vitest.edge.config.ts` -- `include: **/*.edge.test.ts`, `fileParallelism: false`, `testTimeout` 60 s.
- `tools/netflix-dump-screens.mjs` -- wzór wyjścia: jeden JSON na stdout, adresy zamienione na `<url>`. Nie zmieniać.
- `tools/run-all-check-selftests.ps1` -- krok `selftests` bramki uruchamia `node --test` na `tools/*.test.mjs`; nowy test wchodzi sam.

## Tasks & Acceptance

**Execution:**
- [x] `tools/drift-probe-assess.mjs` -- nowe narzędzie: nagłówek z AD-23/AD-19, użyciem i kodami (styl `l3-fixture-cases.mjs`); eksporty `decide(input)` (czysta reguła wyniku), `missingKeptUia(window, repoHtml, rawHtml, kept)` i `main(argv)` (zwraca `{ code, result }`); start jako skrypt przez porównanie realnych ścieżek jak w `l3-fixture-cases.mjs:74-75` -- jedno miejsce reguły AD-23, testowalne bez Edge.
- [x] `tools/drift-probe-assess.test.mjs` -- testy `node --test`: (a) `decide` dla każdego wiersza macierzy, każdy z parą ujemną (ten sam wejściowy stan bez zmiany daje `pass`); (b) `missingKeptUia` z usuniętą i nieusuniętą wartością; (c) CLI w procesie potomnym bez Edge: zły argument, brak argumentu, `--repo` w pustym katalogu tymczasowym (brak `web/node_modules`), katalog roboczy niepusty i katalog roboczy w repo dają `error` i kod 2, a pusty zrzut daje `drift`/kod 1 przy `yes` i `error`/kod 2 przy `no`; (d) integracja z headless Edge (warunki wstępne jak `l3-mutation.test.mjs`): kopie 5 fixture'ów → `pass`/0; `nav-home` zmieniony → `drift`/1 z `l3-red` i `kept-uia-missing` dla `browse.html`; usunięta wartość `KEPT_UIA`, której `web/page/drivers/netflix/driver.ts` nie nazywa → `drift`/1 bez `l3-red` dla tego pliku; (e) po każdym przypadku z (c) i (d) `git status --porcelain` repo jest taki sam jak przed testem, a 5 fixture'ów repo ma te same bajty -- verify (1)-(5).
- [x] `_bmad-output/initiative-headless-tests/tickets/epic-nocna-sonda-dryfu/tickets/story-ocena-offline-sondy-zrzut-oczyszczenie-l3-na-swiezym-zrzucie-plan.md` -- w `## Implementation Notes` zapisać czas biegu L3 w każdym przypadku (d) i czas całego pliku testu -- krok `selftests` ma limit 25 min (`run-gates.ps1:200`).

**Acceptance Criteria:**
- R6: WHEN `node tools/drift-probe-assess.mjs --dump <kopie 5 fixture'ów repo> --work <pusty katalog w %TEMP%> --repo <worktree> --browse-captured yes` runs, the tool shall print one JSON object with `"result":"pass"` and exit with code 0.
- R6: WHEN one screen of the dump lacks a `KEPT_UIA` value that its repo fixture has, the tool shall print `"result":"drift"` with the file, the screen and that value, and exit with code 1.
- R6: WHEN an L3 case that stands on a `probe: true` file is red, the tool shall print `"result":"drift"` with the case name and the file, and exit with code 1.
- R6: WHEN the tool cannot complete a step (argument, dependency, sanitizer, L3 report, time limit), the tool shall print `"result":"error"` with a `reason`, and exit with code 2.
- R6: WHEN the tool ends with any result, `git status --porcelain` of the repo shall be the same as before the run.
- R6: WHEN `tools/run-gates.ps1` runs on the branch, the gate shall end with `GATE PASS`, the `selftests` step shall list the tests of `tools/drift-probe-assess.test.mjs` with no skip, and the line `MAP ... gap=<n>` shall not show a higher `gap` than on master `6c1f6e03`.

## Implementation Notes

Etap dev (bmad-build-auto, `7.1 full`), ALDER, 2026-12-22, baza `6c1f6e03a5215fa2dbf152c9a0e61be9b923313f`.

- Nowe pliki: `tools/drift-probe-assess.mjs` (narzędzie; eksporty `decide`, `missingKeptUia`, `main`, `parseArgs`, `runNode`, `safeText`, `edgeCandidates`) i `tools/drift-probe-assess.test.mjs` (44 testy po przeglądzie). Żadnego pliku istniejącego poza tym planem nie zmieniono: `sanitize-fixture.mjs`, `screens.json`, fixture'y, `harness.ts` i `l3-fixture-cases.mjs` są nietknięte.
- Liczby przypadków z `fixtureCaseCounts`, oczyszczenie z CLI sanitizera repo, `KEPT_UIA` z modułu sanitizera repo (`import(pathToFileURL(...))`), jsdom z `web/node_modules` repo (`createRequire`). Jedyna kopia logiki to lista `edgeCandidates` (3 ścieżki `msedge.exe`), bo `harness.ts` jest TypeScriptem i narzędzie go nie importuje; test sprawdza listę.
- `decide` dostaje `executed: null`, gdy L3 nie biegł (brak plików przy `--browse-captured no`, pusty zrzut). Wtedy nie liczy `zero-cases` dla plików, których L3 nie widział, i nigdy nie daje `pass` (decyzja dev, 2026-12-22 (auto); dopisana po pierwszym biegu testów, który pokazał fałszywe `zero-cases` przy `partial-no`).
- Pliki zestawów, które Vitest nie mógł uruchomić (`status: failed`, brak czerwonych przypadków), liczą się jako `l3-red-outside` (nazwa `suite <plik>`). Kod wyjścia Vitest ≠ 0 bez żadnego czerwonego przypadku w raporcie daje `error` `l3-no-report`.
- Przypadek, który stoi na dwóch plikach, trafia do `l3-red` pod plikami swojego `meta.fixtures`. W teście „zmieniony selektor” czerwony jest też przypadek `L3 browsing: the gate and browse in one document ...`, który ma w `meta.fixtures` `profiles.html`, więc `l3-red` pojawia się też dla `profiles.html`. Test (d) nie żąda więc listy tylko z `browse.html`; wiersz macierzy żąda `l3-red` dla `browse.html`, i ten jest.
- Wartość „driver jej nie czyta” w teście (d): `nav-latest` (jest w `KEPT_UIA`, jest raz w `browse.html`, `driver.ts` jej nie nazywa; test sprawdza to przed biegiem).
- Limit czasu (stan pierwszego biegu, przed łatami przeglądu): `spawnSync` z `killSignal: 'SIGKILL'` zabijał proces Vitest, ale nie jego potomków. Łata przeglądu dev zastąpiła go przez `runNode` (asynchroniczny `spawn` i `taskkill /T /F`). Zabicie drzewa na prawdziwym Vitest z Edge dalej nie jest zmierzone (test limitu zabija Vitest po 1 ms, przed startem Edge; DW-NEW-7.1-4).

Czasy (ALDER, dwa biegi pliku testu; bieg 1 → bieg 2):
- (d) `control` (5 kopii → `pass`): 32 s → 30 s.
- (d) `renamed` (`nav-home` → `nav-home-renamed` → `drift`, `l3-red` + `kept-uia-missing`): 112 s → 112 s. Najdłuższy: czerwone przypadki czekają na limity czasu harnessu.
- (d) `lost` (`nav-latest` usunięty → `drift`, bez `l3-red`): 30 s → 32 s.
- (d) `partial-yes` (bez `search.html`, `yes` → `drift` `missing`): 26 s → 29 s; `partial-no` (`no` → `error`, L3 nie biegnie): 0 s.
- (d) limit czasu L3 (1 ms → `l3-timeout`): 3,6 s.
- Cały plik testu: 207 s (bieg 1, 1 test czerwony: asercja za ostra, poprawiona), 210 s (bieg 2, 27 z 27 zielonych), 221 s (bieg 4, po łatach przeglądu: 44 z 44 zielonych; czasy (d): `control` 32 s, `renamed` 113 s, `lost` 31 s, `partial-yes` 25 s). Limit kroku `selftests` to 25 min (`run-gates.ps1:200`). Ten plik zajmuje ok. 15 % limitu, ale cały krok zajął 1250-1255 s z 1500 s, więc zapas kroku to ok. 17 % (DW-NEW-7.1-5).
- Po przeglądzie (patrz `## Review Triage Log`): `runNode` jest asynchroniczny i zabija drzewo procesów przy limicie (`taskkill /T /F`); `checkWork` rozwiązuje najbliższego istniejącego przodka (junction) i nie myli `..x` z `..`; sprawdzenia `host-literals.json` i Edge idą przed pierwszym zapisem; klasyfikacja czerwieni raportu Vitest to eksportowana `classifyL3`; test ma stub repo (atrapy sanitizera, `build-page` i Vitest, pusty `msedge.exe`), który pokrywa każdy powód `error` bez Edge. Plik testu ma 44 testy.
- Ograniczenie, którego nie zmierzono: zabicie drzewa przy limicie testowano na wnuku `node`, nie na prawdziwym Vitest z Edge (limit 15 min).

## Plan Change Log

## Review Triage Log

### 2026-12-22 — Review pass
- verdicts: 31 findings — high 0, medium 6, low 11, false 14, maybe-false 0
- lenses: blind-hunter 11, edge-case-hunter 7, verification-gap 5 (2 luki + 3 inne), intent-alignment 8 (odchylenia opisane w raporcie; trzy potwierdzenia zgodności bez wiersza)
- findings:
  - `[low]` `[patch]` BH1: komentarz JSDoc `executed` uszkodzony (`ull when ...`) — bug mojego podstawienia tekstu (`` `n `` w PowerShell); poprawiony w `drift-probe-assess.mjs`. Ten sam defekt: VG-inne-1.
  - `[medium]` `[patch]` BH2: limit czasu zabija tylko proces `node`, nie jego potomków (Vitest, Edge) — na Windows `SIGKILL` nie zabija drzewa; `runNode` jest teraz asynchroniczny (`spawn`) i przy limicie woła `taskkill /PID <pid> /T /F`; test zabija wnuka, który co 50 ms pisze do pliku, i sprawdza, że plik przestaje rosnąć. Ten sam defekt: EC1, VG-inne-3.
  - `[low]` `[reject]` BH3: `detail` może nieść treść surowego zrzutu — surowy zrzut czyta tylko sanitizer, a jego komunikaty niosą nazwę ekranu i datę; stderr/stdout Vitest i `build-page` dotyczą oczyszczonych fixture'ów i kodu repo (AD-13: tekst nie przechodzi). Skrubowanie to nowa logika bez wykazanej drogi wycieku. Ten sam: EC7, VG-inne-2.
  - `[low]` `[patch]` BH4: `checkWork` nie łapie katalogu roboczego pod junctionem do repo (ścieżka jeszcze nie istnieje) ani katalogu `..x` w repo — `realOrSame` rozwiązuje teraz najbliższego istniejącego przodka, a `..` rozpoznaje tylko `..` i `..\`; dwa nowe testy (junction, `..x`) z parą ujemną. Ten sam defekt: EC2, EC3. Część o `--work` w `--dump` odrzucona: zapis do podkatalogu zrzutu nie zmienia repo ani wyniku.
  - `[low]` `[reject]` BH5: awaria poza `main` daje kod 1 jak `drift` — jedyne takie miejsce to `out(JSON.stringify(...))` (EPIPE na stdout), rzadkie; poprawka to osobna ścieżka kodu dla błędu zapisu na stdout.
  - `[false]` `[reject]` BH6: `screens.json` sprawdzany zbyt luźno — `web/page/drivers/netflix/screens-json.test.ts` już pilnuje powtórzeń i `probe` jako boolean (testy „a duplicate”, „a probe that is not a boolean”), a narzędzie czyta tylko tę listę z repo.
  - `[low]` `[patch]` BH7: sprawdzenia `host-literals.json` i Edge po pierwszym zapisie zostawiały niepusty katalog roboczy — przeniesione przed sanitizer; test sprawdza, że przy `no-host-literals` i `no-edge` katalog roboczy nie powstaje.
  - `[medium]` `[patch]` BH8: większość powodów `error` bez testu — dodany stub repo (sanitizer, `build-page`, Vitest jako atrapy; Edge jako pusty plik `msedge.exe`): `sanitize-failed`, `build-page-failed`, `no-host-literals`, `no-edge`, `l3-no-report` (3 tryby), `l3-red-outside-dump` (2 tryby), `l3-red`, `zero-cases`, `kept-uia-missing`, każdy z parą ujemną (zielony stub daje `pass`). Ten sam defekt: VG-luka-1, VG-luka-2.
  - `[false]` `[reject]` BH9: testy nie wpięte w bramkę — `tools/run-all-check-selftests.ps1` uruchamia `node --test` na `tools/*.test.mjs` (Code Map planu); czas pliku to 221 s przy limicie 25 min kroku `selftests`. Sprawdza to bieg bramki poniżej.
  - `[false]` `[reject]` BH10: brak świeżości zrzutu, `pass` przy `--browse-captured no` z kompletem plików — AD-23 daje `error` tylko przy braku pliku albo zerze przypadków; komplet plików z zielonym L3 jest pełnym dowodem. Świeżość zrzutu to przechwycenie (7.5), poza tym ticketem.
  - `[false]` `[reject]` BH11: przy częściowym zrzucie L3 mógłby dać czerwień dla brakujących plików — przypadek powstaje tylko, gdy folder ma wszystkie jego pliki (`fixture-cases.ts:21-25`); bieg `partial-yes` dał `missing` dla `search.html` i zielone przypadki pozostałych czterech.
  - `[medium]` `[patch]` EC1: patrz BH2.
  - `[low]` `[patch]` EC2: patrz BH4.
  - `[low]` `[patch]` EC3: patrz BH4.
  - `[false]` `[reject]` EC4: powtórzenia lub warianty wielkości liter w `screens.json` — jak BH6, pilnuje tego test repo.
  - `[false]` `[reject]` EC5: `--browse-captured no` z kompletem plików daje `pass` — jak BH10.
  - `[low]` `[patch]` EC6: nagłówek twierdził, że jedyny zapis poza `--work` to `runtime.js` — harness L3 tworzy też profil Edge w `%TEMP%`, a Vitest ma cache; nagłówek poprawiony (żaden z tych zapisów nie jest plikiem śledzonym).
  - `[low]` `[reject]` EC7: patrz BH3.
  - `[medium]` `[patch]` VG-luka-1: logika klasyfikacji czerwieni raportu Vitest bez testu — wyniesiona do eksportowanej funkcji `classifyL3` i opisana testami na raportach syntetycznych (przypadek na jednym i dwóch plikach, poza zrzutem, zestaw bez przypadków, `skipped`, pusty raport) oraz testami stuba (`l3-no-report` przy kodzie ≠ 0 bez czerwonego przypadku).
  - `[medium]` `[patch]` VG-luka-2: ścieżki awarii narzędzia bez testu — patrz BH8.
  - `[low]` `[patch]` VG-inne-1: patrz BH1.
  - `[low]` `[reject]` VG-inne-2: patrz BH3.
  - `[medium]` `[patch]` VG-inne-3: patrz BH2.
  - `[false]` `[reject]` IA-1: „surowy zrzut” w testach to już oczyszczony fixture — ticket każe tak (Verify 1: surowy zrzut = HTML fixture'u), a Design Notes planu pokazują idempotencję sanitizera; sanitizer ma własne testy (`sanitize-fixture.test.ts`).
  - `[false]` `[reject]` IA-2: czerwony przypadek poza plikami zrzutu daje `error`, nie `drift` — to wiersz macierzy kontraktu („Czerwony przypadek poza plikami zrzutu” → `error`) i decyzja planu (auto).
  - `[false]` `[reject]` IA-3: zakres L3 szerszy niż pliki `probe: true` — decyzja planu (auto) nr 1: filtr `page/edge/netflix`; przypadki bez pliku w folderze nie powstają, więc liczą się tylko pliki zrzutu.
  - `[false]` `[reject]` IA-5: dodatkowe powody `error` — wymienia je lista w Design Notes planu.
  - `[false]` `[reject]` IA-6: sygnał `KEPT_UIA` liczony przed L3 — kolejność nie zmienia wyniku (`decide` ma jedną regułę), a tani krok idzie przed długim.
  - `[false]` `[reject]` IA-7: zapis `web/page/dist/runtime.js` — kontrakt planu go wymienia (git-ignored), `git status` jest taki sam.
  - `[false]` `[reject]` IA-8: testy integracyjne w bramce — zamierzone (kontrakt planu, AC 6); czas zmierzony.
  - `[false]` `[reject]` IA-9: test `nav-home` nie przypina nazw przypadków — wiersz macierzy żąda `l3-red` z nazwą przypadku; test sprawdza `l3-red` dla `browse.html` z niepustymi nazwami, a konkretne nazwy zależą od zestawu L3 repo.
- patches: 6 wpisów (po grupowaniu): JSDoc (low), drzewo procesów (medium), `checkWork` (low), warunki przed zapisem (low), testy (medium), nagłówek (low). Brak `defer`, brak `intent_gap`, brak `bad_plan`.
- po łatach: `node --test tools/drift-probe-assess.test.mjs` — 44 testy, 0 czerwonych, 0 `skip` (dziennik `%TEMP%\mediastation-briefs\7.1-dev-test-4.log`, 221 s).

## Design Notes

Ustalenia z badania (zapis wymagany przez opis ticketu):
- `MS_FIXTURE_DIR` działa tak, jak mówi AD-19: harness bierze HTML z folderu zmiennej, arkusz z repo. Zmiana `harness.ts` nie jest potrzebna.
- Brak pliku `probe: false` w folderze daje 0 wykonanych przypadków tego pliku i żadnego `skip` (`fixture-cases.ts:21-30`, test 3 w `l3-mutation.test.mjs`). „Nie dotyczy” z AD-19 to więc reguła oceny: narzędzie nie ocenia wierszy `probe: false`.
- Sanitizer jest idempotentny na fixture'ach `probe: true`: próba planu 2026-12-22 na ALDER (CLI sanitizera głównego checkoutu, ten sam plik co na `6c1f6e03`, wynik w `%TEMP%`) dała dla każdego z 5 plików tekst równy fixture'owi poza linią 1 (komentarz z datą). Więc kopia fixture'ów jako zrzut daje L3 jak na repo.
- Brak `.d.mts`: z sąsiednich narzędzi ma go tylko `tools/cdp.mjs`, bo importuje go `harness.ts`. Nowego narzędzia nie importuje kod TypeScript.

Decyzje (2026-12-22 (auto), plan 7.1):
- L3 biegnie tylko na plikach `page/edge/netflix` (filtr pliku Vitest), nie na całym `test:edge`. Powód: zakres L3 to pliki `probe: true`; `shell-long-title` potrzebuje zbudowanego Shella, a `harness` i `fixture-coverage` nie czytają zrzutu. Krok 1 to `node web/scripts/build-page.mjs`, krok 2 `vitest run` (to samo co `npm run test:edge`, bez `npm` i bez powłoki).
- Czerwony przypadek, którego `meta.fixtures` nie ma pliku `probe: true`, daje `error` (`l3-red-outside-dump`), nie `drift`: nie mówi o zrzucie, ale nie może dać `pass`.
- Warunki wstępne przed L3 (`web/node_modules/vitest/vitest.mjs`, `web/node_modules/jsdom`, `web/contracts/host/host-literals.json`, `msedge.exe` z listy `edgeCandidates`) dają `error`. Bez nich każdy przypadek L3 byłby czerwony i wyglądałby jak `drift`.
- Katalog roboczy musi nie istnieć albo być pusty i leżeć poza `--repo`. Stary plik w folderze mógłby udawać świeży zrzut.
- Surowy zrzut czyta jsdom z `web/node_modules` repo (`createRequire`), nie wyrażenie regularne. `KEPT_UIA` przychodzi z modułu sanitizera repo (`import(pathToFileURL(...))`).

Wejście i wyjście:

```text
node tools/drift-probe-assess.mjs --dump <dir> --work <dir> --repo <dir> --browse-captured yes|no
<work>/fixtures/<plik>   wynik sanitizera (--screen z screens.json, --date dziś UTC) = MS_FIXTURE_DIR
<work>/l3-report.json    raport JSON Vitest
```

```json
{ "result": "drift", "reason": null, "detail": null,
  "findings": [ { "kind": "kept-uia-missing", "file": "browse.html", "screen": "browse", "uia": ["nav-home"] },
                { "kind": "l3-red", "file": "browse.html", "screen": "browse", "cases": ["L3 ... > reports the screen browse, ..."] } ],
  "executed": { "browse.html": 1, "modal.html": 4 } }
```

`kind` ∈ `missing`, `zero-cases`, `l3-red`, `kept-uia-missing`, `l3-red-outside` (ten ostatni bez `file`). `reason` przy `error` ∈ `bad-arguments`, `work-not-empty`, `work-in-repo`, `dump-in-repo` (od przeglądu niezależnego), `no-node-modules`, `no-host-literals`, `no-edge`, `probe-files-missing`, `sanitize-failed`, `build-page-failed`, `l3-no-report`, `l3-timeout`, `l3-red-outside-dump`, `internal`. Limity: sanitizer 60 s na plik, `build-page` 180 s, Vitest 15 min.

## Verification

**Commands:** (w `web/` worktree najpierw `npm ci`, potem `npm run contracts`: worktree nie ma `web/node_modules` ani `host-literals.json`)
- `node --test tools/drift-probe-assess.test.mjs` -- expected: exit 0, wszystkie testy `pass`, 0 `skip`/`todo`; pełne wyjście do pliku logu, ścieżka w planie.
- `node --test tools/l3-mutation.test.mjs tools/l3-fixture-cases.test.mjs` -- expected: exit 0 (regresja sąsiednich narzędzi; nie zmienione).
- `git status --porcelain` po testach -- expected: tylko pliki ticketu (nowe narzędzie, test, plan); nic w `web/page/drivers/netflix/fixtures/`.
- `tools/run-gates.ps1` w tle, limit ≥ 45 min -- expected: ostatnia linia `GATE PASS`; `MAP ... gap=<n>` bez wzrostu względem `6c1f6e03`; inwentarz `node` ma testy `tools/drift-probe-assess.test.mjs`. Bramka uruchamia `dotnet test --filter "Category!=Desktop"`; testów `Desktop` nie uruchamiać.

**Live (not-applicable: live checks off):**
- Ocena prawdziwego zrzutu z konta Netflix (część żywa sondy: przechwycenie 7.5, pozycja skryptu biegu 7.7, `tools/live-run.ps1`) -- `not-applicable`, powód `live checks off`.

**Record of the dev stage (ALDER, 2026-12-22; dzienniki w `%TEMP%\mediastation-briefs\`):**
- `node --test tools/drift-probe-assess.test.mjs`, bieg 1 (commit `4e04c78f`): exit 1; 26 z 27 zielonych, 1 czerwony (`a renamed selector that the driver reads gives drift ...`: asercja, że czerwieni nie ma na `profiles.html`, była za ostra; poprawiona w teście). Dziennik `7.1-dev-test-1.log`.
- ten sam, bieg 2 (po poprawce `decide` dla L3, który nie biegł): exit 0; 27/27, 0 skip. `7.1-dev-test-2.log`.
- `node --test tools/l3-mutation.test.mjs tools/l3-fixture-cases.test.mjs` (commit `4e04c78f`): exit 0; 19/19. `7.1-dev-test-3.log`. Pliki nie zmienione.
- `node --test tools/drift-probe-assess.test.mjs`, bieg 4 (po łatach przeglądu, commit `4f920d58`): exit 0; 44/44, 0 skip, 221 s. `7.1-dev-test-4.log`.
- `git status --porcelain -uall` po testach: tylko pliki ticketu (`tools/drift-probe-assess.mjs`, `tools/drift-probe-assess.test.mjs`, plan, `deferred-work.md`); nic w `web/page/drivers/netflix/fixtures/`. Test sam pilnuje tego po każdym przypadku CLI (e).
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 7.1`, bieg 1 (commit `4f920d58`; czekał 30 min na mutex `Local\MediaStation.Gate`): ostatnia linia `GATE FAIL`, exit 1. `DOTNET passed=6440 failed=1 skipped=0 desktopExcluded=110`; `RUNNER dotnet passed=3812 failed=1`, `vitest passed=2476 failed=0`, `vitest-edge passed=112 failed=0`, `node passed=219 failed=0`, `selftest passed=5334 failed=0`, `check passed=1836 failed=0 skipped=16`; `MAP covered=33 live-only=252 gap=0`. Czerwony krok: `dotnet-test`, jedyny test `MediaStation.Core.Tests.TestWaitTests.AdvanceUntilAsync_fails_after_its_fake_time_limit_and_moves_the_clock_by_exactly_the_limit` (`took 00:00:03.1282565` przy limicie 2 s). Krok `selftests` zielony, 1250 s (limit 25 min). Dziennik `7.1-dev-gate.log`.
- Wpis `DW-NEW-7.1-1` (commit `a22b36f5`) z krokiem, linią logu i przyczyną (limit zegara ściennego pod obciążeniem), potem drugi bieg bramki na tym samym kodzie: `GATE FAIL`, exit 1; ten sam jedyny czerwony test (`took 00:00:03.5187429`), reszta jak wyżej (`DOTNET passed=6440 failed=1`, `RUNNER node passed=219 failed=0`, `MAP ... gap=0`), `selftests` 1255 s. Dziennik `7.1-dev-gate-2.log`. Czerwień wróciła, więc wg briefu jest uznana za czerwień ticketu.
- Kod .NET w tej gałęzi nie jest zmieniony: `git diff 6c1f6e03 HEAD --stat` obejmuje `tools/` i pliki planu i `deferred-work.md`.

## Auto Run Result

status: built

Blocking condition: bramka `tools/run-gates.ps1 -Ref 7.1` czerwona dwa razy na tym samym kodzie: jedyny czerwony test to `MediaStation.Core.Tests.TestWaitTests.AdvanceUntilAsync_fails_after_its_fake_time_limit_and_moves_the_clock_by_exactly_the_limit` (asercja `watch.Elapsed < 2 s`, `took 00:00:03.1282565` i `took 00:00:03.5187429`). Gałąź nie zmienia kodu .NET. Wpis `DW-NEW-7.1-1` (niski) zapisany przed drugim biegiem; czerwień wróciła, więc wg briefu jest uznana za czerwień ticketu, a decyzja jest Ticket Leada.

Etap dev (bmad-build-auto, `7.1 full`), ALDER (płyta `B760 Pro RS/D4`), 2026-12-22, baza `6c1f6e03a5215fa2dbf152c9a0e61be9b923313f`. Poprzedni blok etapu plan (`ready-for-dev`) jest zastąpiony tym wynikiem.

**Zmiana.** Nowe narzędzie `tools/drift-probe-assess.mjs`: oczyszcza pliki `probe: true` sanitizerem repo do katalogu roboczego, uruchamia L3 Netflixa na headless Edge z `MS_FIXTURE_DIR`, liczy przypadki na plik z raportu JSON Vitest, porównuje `KEPT_UIA` fixture'u repo z surowym zrzutem i wypisuje jeden obiekt JSON (`pass`/`drift`/`error`, kod 0/1/2). Reguła wyniku w czystej funkcji `decide`, klasyfikacja czerwieni w `classifyL3`.

**Pliki.**
- `tools/drift-probe-assess.mjs` — narzędzie (nowe).
- `tools/drift-probe-assess.test.mjs` — 44 testy `node --test` (nowe): reguła wyniku z parami ujemnymi, `missingKeptUia`, CLI bez Edge, stub repo dla każdego powodu `error`, integracja na headless Edge (kopie 5 fixture'ów → `pass`; `nav-home` zmieniony → `drift` z `l3-red` i `kept-uia-missing`; `nav-latest` usunięty → `drift` bez `l3-red`; część plików; limit czasu), `git status` i bajty fixture'ów bez zmian po każdym przypadku.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` — wpis `DW-NEW-7.1-1`.
- Ten plan (Implementation Notes z czasami, Triage Log, Verification).

**Przegląd (thorough, 4 soczewki).** 31 wpisów: high 0, medium 6, low 11, false 14. Patche (6 grup po zgrupowaniu): drzewo procesów zabijane przy limicie (medium), testy każdej ścieżki `error` i `classifyL3` (medium), JSDoc, `checkWork` (junction, `..x`), warunki L3 przed pierwszym zapisem, nagłówek o zapisach (low). Odrzucone: `detail` a treść zrzutu (low), awaria `out` na stdout (low), brak świeżości zrzutu, `pass` przy `--browse-captured no` z kompletem plików, walidacja `screens.json` (pilnuje jej test repo), 8 odchyleń intent-alignment (zgodne z kontraktem planu). Deferred: brak (jedyny wpis DW jest `low`, spoza listy `deferred`).

**Weryfikacja.** `node --test tools/drift-probe-assess.test.mjs`: 44/44, exit 0 (221 s). Sąsiednie narzędzia: 19/19. Bramka: `GATE FAIL` dwa razy, tylko `dotnet-test`; `selftests` zielone (1250 i 1255 s przy limicie 25 min), `RUNNER node passed=219 failed=0`, `MAP covered=33 live-only=252 gap=0`. Żywe pozycje: `not-applicable`, powód `live checks off`. Szczegóły w `## Verification`.

**Follow-up review recommended: true.** Dwa wpisy `medium` zostały załatane (drzewo procesów, testy). Niezweryfikowane ryzyko: zabijanie drzewa przy limicie 15 min sprawdzono na wnuku `node`, nie na prawdziwym Vitest z Edge; nie ma też żywego biegu (poza ticketem).

**Ryzyka resztkowe.** Czerwony test czasowy `.NET` na ALDER (patrz wyżej); krok `selftests` zajął 1250 s z limitu 1500 s przy obciążonej maszynie (sam plik testu 221 s).

### Ticket Lead decision 2026-12-22 (auto)

Gate red on TestWaitTests.AdvanceUntilAsync_fails_after_its_fake_time_limit (wall-clock limit 2 s, took 3.1 s and 3.5 s) is not this ticket's red: the branch changes no .NET code (only tools/*.mjs, the plan and deferred-work.md), and the whole TestWaitTests class passes alone on this branch (8/8, ALDER, 2026-12-22). Cause: wall-clock limit under load, DW-NEW-7.1-1. Status set from blocked to built. The Epic Lead's merge gate decides the final gate result.

## Independent review

Przegląd niezależny (`bmad-review`, pełny: soczewki `adversarial`, `edge-case-hunter` z planem jako `claims`, `verification-gap`), 2026-12-22, ran on ALDER (płyta `B760 Pro RS/D4`, Windows 11 Home). Diff `master...HEAD` gałęzi `ticket/7.1-ocena-offline-sondy-zrzut-oczyszczenie-l3-na`, baza `6c1f6e03` (przodek HEAD: sprawdzone). Bez zaufania do `## Review Triage Log` i do `also_consider` etapu dev. Soczewki `structure` i `prose` nie dotyczą diffu kodu.

Ustalenia: adversarial 16 (A1-A16), edge-case-hunter 16 (E1-E10, 6 `claim`: C1-C6), verification-gap 1 (VG1). Nakładanie się soczewek: A3=E7=C1, A5=E8, A10=E2, A14=E5, A16≈C5, E3≈E10.

**Patch** (wszystkie nałożone, decyzje (auto)):
- A4: zrzut w `--repo` (np. sam folder fixture'ów) porównywał fixture'y z nimi samymi i dawał `pass` bez świeżego zrzutu (AD-23). Teraz `error`, powód `dump-in-repo`; sprawdzenie przez prawdziwe ścieżki, także przez junction. Testy: `FIXTURES` i `REPO` jako zrzut, zrzut przez junction.
- A9 (i część E1, C4): plik testów z własnym błędem (`message` raportu JSON Vitest: hook pliku, start Edge, zbieranie) obok czerwonego przypadku dawał `drift`. Teraz to `l3-red-outside` (`error`). Pole sprawdzone w `vitest/dist/chunks/cli-api.De07GUeT.js:9357` (`file.result?.errors?.[0]?.message`). Testy: `classifyL3` z parą ujemną (puste `message`) i tryb stubu `file-error`.
- E4: raport JSON bez tablicy `testResults` dawał `internal`; teraz `l3-no-report` (tryb stubu `no-list`).
- E3, E10: `--repo` przez junction: sanitizer repo uruchamia CLI tylko, gdy `argv[1]` to jego prawdziwa ścieżka, więc każdy bieg kończył się `sanitize-failed`. Teraz `assess` bierze prawdziwą ścieżkę repo. Stub sanitizera ma ten sam warunek co prawdziwy; nowy test: repo stubu przez junction daje `pass`.
- A6: `realpathSync.native` (rozwija nazwy 8.3, np. `FPIEC~1`) w sprawdzeniu „w repo”.
- A1: po limicie i 5 s łaski `runNode` niszczy potoki dziecka i robi `unref`, więc wnuk, który trzyma potoki, nie trzyma procesu narzędzia.
- A3, E7, C1: komentarz `killTree` i nagłówek mówiły o grupie procesów „gdzie indziej”; kod zabija tam tylko dziecko. Komentarz poprawiony („Windows only”).
- A5, E8: `safeText` ukrywa też adresy bez schematu (`www.`, `host.tld/ścieżka`, `//host/`), a `detail` z wyjścia procesu bierze koniec tekstu (`tail`), gdzie jest przyczyna. Testy z parą ujemną (nazwy plików i ścieżki repo zostają).
- E9: `sameFile` przy `argv[1]`, który nie jest plikiem, nie rzuca przy imporcie.
- A7: test junction usuwa junction (`rmdirSync`) przed sprzątaniem folderu tymczasowego i sprawdza, że pliki repo zostały.
- A8: limit testu wnuka 1500 ms → 5000 ms (ta sama klasa awarii co DW-NEW-7.1-1, obciążona maszyna bramki).
- A15: test folderu obok repo sprawdza, że folder nie powstał, i sprząta go w `finally`.
- VG1: nagłówek testu obiecywał (e) po każdym przypadku CLI, a przypadki na repo stubu go nie sprawdzały. Teraz `runStub` porównuje pliki i treść repo stubu przed i po każdym biegu (każda ścieżka `error` po pierwszym zapisie); nagłówek poprawiony.
- C2: nieaktualna notatka planu o `spawnSync` w Implementation Notes poprawiona.
- C3: notatka planu o zapasie „ponad 6-krotnym” poprawiona: zapas całego kroku `selftests` to ok. 17 %.

**Defer** (wpisy w `_bmad-output/initiative-mediastation-mvp/deferred-work.md`):
- A10, E2 → DW-NEW-7.1-2: nieobsłużone błędy Vitest nie trafiają do raportu JSON; z czerwonym przypadkiem obok wynik to `drift`, nie `error` (nigdy `pass`). Owner 7.7.
- A14, E5 → DW-NEW-7.1-3: `web/page/dist/runtime.js` bez blokady przy dwóch biegach na jednym checkoucie. Owner 7.7.
- A2, A16 → DW-NEW-7.1-4: zabicie drzewa nie jest sprawdzone na prawdziwym Vitest z Edge; `runCli` testu (`spawnSync`, 600 s) zabija tylko narzędzie. Owner backlog.
- C3 (ryzyko) → DW-NEW-7.1-5: zapas kroku `selftests` ok. 17 %. Owner backlog.

**Reject** (z powodem):
- A11: liczenie wystąpień `KEPT_UIA` zamiast obecności. Ticket definiuje sygnał jako wartość, „której nie ma” w zrzucie; żywa strona zmienia liczbę wierszy i kafli, więc liczniki dawałyby fałszywy `drift`.
- A12: `counts.unknown` nie jest zgłaszane. Zgodność przypadków L3 z `screens.json` pilnuje test repo `fixture-coverage.edge.test.ts` w każdej bramce.
- A13: nazwy powodów dla złego `screens.json` (`bad-arguments`) i braku fixture'u repo (`internal`). Oba to stan `--repo`, nie zrzutu; wynik to `error`, nigdy `pass`; spójność listy i plików pilnuje ten sam test repo.
- E1 (reszta): reguła „wszystkie przypadki czerwone i żaden zielony = `error`”. Całkowita przebudowa strony też czerwieni wszystko, a to jest `drift`. Awaria startu Edge w hooku pliku jest od łaty A9 `error`.
- E6: folder roboczy zostaje niepusty po awarii sanitizera. Kontrakt: wołający daje nowy folder na każdy bieg; pozostałe pliki to dowód do diagnozy.
- C5: `l3-timeout` jest sprawdzony tylko w (d). (d) biegnie w bramce na maszynie z Edge; `internal` to ścieżka awaryjna bez osobnego przypadku z założenia.
- C6, A3 (część 2): `taskkill` nie jest procesem `node` i blokuje pętlę do 30 s. To narzędzie systemu z własnym limitem, wołane tylko na ścieżce limitu.

**Weryfikacja po łatach** (ALDER, dzienniki w `%TEMP%\mediastation-briefs\`):
- `node --test tools/drift-probe-assess.test.mjs`: exit 0; 48/48 zielonych, 0 `skip`/`todo`, 230 s. Dziennik `7.1-review-test-1.log`.
- `git status --porcelain -uall` po testach: tylko `tools/drift-probe-assess.mjs` i `tools/drift-probe-assess.test.mjs` (zmiany przeglądu); nic w `web/page/drivers/netflix/fixtures/`.
- `verify` wpisu 1: (1) kopie fixture'ów → `pass`, kod 0 (przypadek `control`); (2) zmieniony selektor → `drift`, kod 1, z ekranem (`renamed`), usunięta wartość `KEPT_UIA` → `drift` (`lost`), para ujemna `control`; (3) pusty zrzut → `drift` z `/browse`, `error` bez; zero przypadków → `drift` (stub `zero-cases`); (4) zły argument, brak `web/node_modules` → `error`; (5) `git status` czysty (przypadki (e) i wyżej); (6) wspólny `verify` epiki: bramka niżej, nowe testy w kroku `selftests`. Pozycje żywe: `not-applicable`, powód `live checks off`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest`: exit 0, `SELFTEST PASS (55 cases)` (`7.1-review-test-2.log`). `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest`: exit 0, `SELFTEST PASS (55 cases)` (`7.1-review-test-3.log`).
- Bramka, bieg 1 (`-Ref 7.1-review`, commit `9d5cbe21`, `7.1-review-gate.log`): nie skończona. Czekała na mutex `Local\MediaStation.Gate` (inna bramka), a limit 50 min narzędzia sesji zatrzymał ją w krokach `check-*`; brak `coverage-map` i ostatniej linii. Do tej chwili jedyny czerwony krok to `dotnet-test` z tym samym testem co niżej. Stan: could-not-run, nie czerwień.
- Bramka, bieg 2 (`-Ref 7.1-review-2`, commit `9d5cbe21`, limit 2 h, `7.1-review-gate-2.log`): `GATE FAIL`, exit 1. Jedyny czerwony krok `dotnet-test`, jedyny czerwony test `MediaStation.Core.Tests.TestWaitTests.AdvanceUntilAsync_fails_after_its_fake_time_limit_and_moves_the_clock_by_exactly_the_limit` (`took 00:00:03.9455477`, limit 2 s): DW-NEW-7.1-1, decyzja Ticket Leada 2026-12-22 (auto), gałąź nie zmienia kodu .NET. Reszta zielona: `DOTNET passed=6440 failed=1 skipped=0 desktopExcluded=110`; `RUNNER vitest passed=2476 failed=0`, `vitest-edge passed=112 failed=0`, `node passed=223 failed=0 skipped=0` (o 4 więcej niż przed przeglądem: nowe testy), `selftest passed=5334 failed=0`, `check passed=1836 failed=0 skipped=16`; `CHECKS runs=14 failed=0`; `MAP covered=33 live-only=252 gap=0` (bez wzrostu `gap`); `selftests` 1259.5 s z 1500 s (DW-NEW-7.1-5). Wg briefu bramka nie jest uruchamiana trzeci raz.
- Pozycje żywe: `not-applicable`, powód `live checks off`. Żadnego testu `Desktop`, żywego checku, aplikacji ani Edge z oknem.

Wynik przeglądu: 33 ustalenia; patch 19 (A1, A3-A9, A15, E3, E4, E7-E10, C1-C3, VG1), defer 6 (A2, A10, A14, A16, E2, E5; wpisy DW-NEW-7.1-2..5), reject 8 (A11-A13, E1 i C4 w części poza łatą A9, E6, C5, C6). Brak luki intencji. Status: done.
