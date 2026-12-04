---
title: 'Inwentarz Vitest i node --test oraz liczenie pominięć każdego runnera'
type: feature
ticket: 6
created: '2026-12-04'
status: built
baseline_revision: 'dd464292a45ffd242a7fa25dc15389c4377c6995'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** Bramka ma inwentarz tylko dla `dotnet`, `selftest` i `check` (3.5). Test mapy daje „no inventory for runner” dla każdej nazwy `vitest:`, `vitest-edge:` i `node:`. Bramka liczy pominięcia tylko z TRX: pominięty test Vitest, `todo` `node --test` albo `CASE SKIP` z dowolnym powodem dają dziś `GATE PASS` (AD-20, „Pominięcia każdego runnera”). Nic nie porównuje linii `CASE SKIP` z `NODESKTOP excluded=<n>` (DW-428).

**Approach:** Krok `npm-test` uruchamia Vitest z reporterem JSON, a runner self-testów uruchamia `node --test` z reporterem JUnit. Bramka zamienia te raporty w `vitest.jsonl` i `node.jsonl`, liczy pominięcia każdego runnera (FAIL kroku poza dwoma dozwolonymi powodami) i drukuje jedną linię `RUNNER` na runner. Test mapy czyta nowe pliki i sprawdza formę nazw `vitest`, `vitest-edge`, `node`.

## Boundaries & Constraints

**Always:**
- Kod, komentarze i wyjście po angielsku, ASD-STE100, tylko ASCII w `.ps1`. Każdy zmieniony skrypt działa w Windows PowerShell 5.1 i w pwsh 7.
- Pliki inwentarza jak w 3.5: tylko z tego biegu, UTF-8 bez BOM, jeden obiekt JSON w linii (`ConvertTo-Json -Compress` z `[ordered]@{...}`), klucze w kolejności z Design Notes.
- Nazwy testów i ich porównania są porządkowe (`StringComparer::Ordinal`, `-ceq`). Zwykła tablica `@{}` porównuje bez wielkości liter i łączy `/WATCH/1` z `/watch/1` (bieg bazowy: 2 fałszywe duplikaty).
- Dozwolone pominięcia w bramce to tylko rekordy `check` checku `check-checks-module` z powodem `-NoDesktop` albo `deferred DW-409` (jedna lista w skrypcie). Każdy inny `SKIP` to FAIL kroku, który go przeczytał.
- Strażnik, który nic nie znajduje, pada: brak raportu Vitest albo JUnit, raport bez testu i plik spoza folderu runnera to FAIL kroku.
- Każdy krok biegnie dalej mimo porażki inwentarza; bramka idzie do następnych kroków.
- Nowy wpis w `deferred-work.md` nie dostaje numeru: `DW-NEW-3.6-<k>` (k od 1).

**Never:**
- Bez nowego kroku bramki, bez zmiany kolejności tabeli kroków, bez nowego uruchomienia testów (tylko reportery). Bez kroku `npm-test-edge` (epic-kontrakt-strony-headless): tylko miejsce na `vitest-edge`.
- Linie `DOTNET ...`, `CHECKS ...`, `MAP ...` i `GATE ...` zostają bez zmian. Pominięcie `dotnet` zostaje jak dziś (`DOTNET skipped>0` daje `GATE FAIL`, krok `dotnet-test` nie pada).
- Bez zmiany `tools/coverage-map.json`, `tools/MediaStation.Checks.psm1`, checków `tools/check-*.ps1`, plików `web/`, `.github/workflows/*.yml`, `_bmad/custom/*`, `AGENTS.md` i architektury. Bez podziału list `-NoDesktop` (3.21) i bez linii `DEFERRED` w `check-checks-module`.
- Bez `check-checks-module` bez `-NoDesktop`, bez żywego checku, aplikacji i Edge z oknem: live checks off.

## I/O & Edge-Case Matrix

Bramka (przypadki `tools/run-gates.ps1 -SelfTest` na krokach zastępczych; zaślepka `npm-test` pisze raport JSON Vitest, zaślepka `selftests` pisze `node-test.junit.xml`, zaślepka `check-checks-module` drukuje 15 linii `CASE SKIP stub-skipped-case-<k>: -NoDesktop` i `NODESKTOP excluded=15`):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `all-pass` (rozszerzony) | po jednym zaliczonym teście Vitest i `node` | `GATE PASS`; linie `RUNNER dotnet passed=3 failed=0 skipped=0`, `RUNNER vitest passed=1 failed=0 skipped=0`, `RUNNER node passed=1 failed=0 skipped=0`, `RUNNER selftest passed=2 failed=0 skipped=0`, `RUNNER check passed=14 failed=0 skipped=30` między `DOTNET` a `CHECKS`; brak linii `RUNNER vitest-edge`; `inventory\vitest.jsonl` i `inventory\node.jsonl` mają rekord `PASS` | Brak |
| `vitest-skipped` (verify 2) | raport: 1 `passed`, 1 `skipped` | `FAIL npm-test`, powód z `skipped`, `RUNNER vitest passed=1 failed=0 skipped=1`, rekord `SKIP` w `vitest.jsonl`, `GATE FAIL` | Krok FAIL, inne kroki biegną |
| `vitest-pending-todo` | raport: 1 `pending`, 1 `todo` | `FAIL npm-test`, `RUNNER vitest passed=0 failed=0 skipped=2`, `GATE FAIL` | jw. |
| `vitest-file-error` | plik raportu ze `status` `failed` i bez testów (błąd ładowania) | `FAIL npm-test`, powód z nazwą pliku, `GATE FAIL` | jw. |
| `no-vitest-report` | zaślepka nie pisze raportu | `FAIL npm-test`, powód `no Vitest JSON report`, `RUNNER vitest passed=n/a failed=n/a skipped=n/a`, brak `vitest.jsonl` | jw. |
| `node-todo` (verify 2) | JUnit: 1 zaliczony, 1 `<skipped type="todo">` | `FAIL selftests`, `RUNNER node passed=1 failed=0 skipped=1`, `GATE FAIL` | jw. |
| `no-node-report` | zaślepka nie pisze `node-test.junit.xml` | `FAIL selftests`, powód `no node --test report`, brak `node.jsonl` | jw. |
| `case-skip` (verify 2) | plik self-testu 7 ma `CASE SKIP stub-selftest-skip: why`; `check-dpad-verdict [5.1]` drukuje `CASE SKIP stub-skip: pwsh is not installed` | `FAIL selftests`, `FAIL check-dpad-verdict [5.1]` (powód z `not an allowed skip`), `PASS check-checks-module [5.1]` i `[7]`, `GATE FAIL` | jw. |
| `nodesktop-count-mismatch` (DW-428) | `check-checks-module [7]` drukuje 14 linii `-NoDesktop` i `NODESKTOP excluded=15` | `FAIL check-checks-module [7]`, powód z `14` i `15`; `[5.1]` PASS; `GATE FAIL` | jw. |
| `deferred-skip` | `check-checks-module` w obu edycjach dodaje `CASE SKIP stub-deferred: deferred DW-409`; tylko `[5.1]` drukuje `DEFERRED excluded=1` | `PASS check-checks-module [5.1]`, `FAIL check-checks-module [7]` (1 linia `deferred DW-409`, 0 w linii `DEFERRED`), `GATE FAIL` | jw. |

Test mapy (przypadki `tools/test-coverage-map.ps1 -SelfTest`):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `no-inventory-vitest`, `-vitest-edge`, `-node` (zmienione) | kopia; nazwa dochodzi do `#2`; plik runnera usunięty z inwentarza | `FAIL check-release-package#2: no inventory for runner <runner>` | exit 1 |
| `inventory-vitest-pass`, `inventory-vitest-edge-pass`, `inventory-node-pass` (verify 4) | atrapa `check-fake` (1 krok); nazwa `vitest:shell/src/a.test.ts#a > b` (albo `vitest-edge:` tej samej formy, albo `node:tools/a.test.mjs#a`) z rekordem `PASS` | `MAPTEST PASS` | Brak |
| `inventory-vitest-missing`, `inventory-node-missing` (verify 4) | jw.; plik runnera jest, bez tej nazwy | `FAIL check-fake#1: ... is not in the inventory` | exit 1 |
| `inventory-vitest-skipped`, `inventory-node-skipped` | jw.; rekord `SKIP` | `FAIL check-fake#1: ... did not pass` | exit 1 |
| `inventory-bad-vitest-name`, `inventory-bad-node-name` | `vitest:C:/x/a.test.ts#a` i `vitest:a.test.ts` (bez `#`); `node:/tools/a.test.mjs#a` | `FAIL check-fake#1: the test name ... is not vitest:<path>#<name>` (dla `node` tak samo) dla każdej nazwy | exit 1 |
| `inventory-runner-file-mismatch` | `vitest.jsonl` z rekordem `"runner":"node"` | `FAIL inventory: vitest.jsonl line 1 ...` | exit 1 |

Przypadek bez własnego inwentarza dostaje inwentarz wygenerowany z mapy przed zmianą: teraz zawsze pięć plików (`dotnet`, `cases`, `vitest`, `vitest-edge`, `node`), także pustych.

</intent-contract>

## Code Map

- `tools/run-gates.ps1` -- `.DESCRIPTION` (6–80): kroki 6 i 7, akapit inwentarza (55–66: zdanie „no file yet (ticket 3.6)” wypada), raport (68–73). `$stepTable` (136–145): wiersz `npm-test` dostaje `Args = 'test -- --reporter=default --reporter=json --outputFile.json="{vitestreport}"'`. Nowe stałe obok `$casePassFailPattern` (149–150): `$allowedSkipReasons = @('-NoDesktop', 'deferred DW-409')`, `$vitestStepRunners = [ordered]@{ 'npm-test' = 'vitest'; 'npm-test-edge' = 'vitest-edge' }`, kolejność runnerów raportu. `Get-TrxCounts` (233–284): wzór agregacji rekordów (wiersze, `Ordinal`, PASS/FAIL/SKIP) do powtórzenia dla Vitest i JUnit. `Get-CaseRecords` (286–312): zwraca też listę pominięć tego wyjścia (obiekty `Case`, `Reason` dla każdej linii `CASE SKIP`), z której biorą regułę pominięć i porównanie DW-428. `Write-InventoryFile`, `Join-Problems` (314–335): użyć. `Get-NoDesktopCount` (347–353): wzór dla linii `DEFERRED excluded=<n>` (brak linii = 0). `Get-StubScript` (371–461): `npm-test` pisze raport JSON (nowy parametr ścieżki raportu), `selftests` (423–432) pisze `node-test.junit.xml` i linię `CASE SKIP` w przypadku `case-skip`, czyste checki (448–459): 15 linii `-NoDesktop` i przypadki macierzy. `Get-GateSteps` (499–525): `{vitestreport}` = `<LogDir>\<step>.vitest.json` dla kroków z `$vitestStepRunners` (gałąź `npm`, dziś tylko `{trx}`, 519); funkcja dostaje `-LogDir`. `Invoke-GateStep` (557–660): nowa gałąź dla kroków Vitest (raport → `<runner>.jsonl`, pominięcia → FAIL); gałąź `selftests` (610–629): JUnit → `node.jsonl`, `SKIP` self-testu → FAIL; gałąź `$noDesktopCheck` (638–645): porównanie liczby linii `-NoDesktop` z `NODESKTOP` i `deferred DW-409` z `DEFERRED`; blok `$Step.Pure` (646–654): `SKIP` z powodem spoza listy albo w innym checku → FAIL. Raport (1008–1030): linie `RUNNER` po `DOTNET`, przed `CHECKS`, liczone z plików inwentarza (regex `"result":"(PASS|FAIL|SKIP)"` na linię, filtr `runner` w `cases.jsonl`); `vitest-edge` tylko gdy tabela ma krok `npm-test-edge`. Przypadki self-testu (822–874). Komentarze: bez tekstu `msedge` i bez `check-<nazwa>.ps1` (`RunGatesScriptTests`, 100–114).
- `tools/run-all-check-selftests.ps1` -- bieg `node --test` (183–195, argumenty 190): `--test-reporter=spec --test-reporter-destination=stdout --test-reporter=junit --test-reporter-destination="<tempDir>\node-test.junit.xml"`; `.DESCRIPTION` (22–24) i `-OutputDir` (35–38): plik JUnit. Kod wyjścia i konsola bez zmian.
- `tools/test-coverage-map.ps1` -- nagłówek (22–30): trzy nowe pliki i forma nazw. `$testNamePattern` (70) zostaje; nowy wzór `<path>#<name>` obok `$dotnetIdPattern` (76). `Test-InventoryRecord` (200–208): rodzaj `test` (runner równy runnerowi pliku, pole `test`). `Get-Inventory` (262–287): czyta `vitest.jsonl`, `vitest-edge.jsonl`, `node.jsonl` jak `dotnet.jsonl`. `Get-InventoryNameProblem` (289–317): reguła `dotnet` dla trzech runnerów; tekst „no inventory file yet (ticket 3.6)” (306) wypada. `New-InventoryFromMap` (448–472) i zapis inwentarza (602–619): pięć plików; `Inventory` przypadku jako słownik `<plik bez .jsonl>` → tekst; nowy klucz przypadku do usunięcia pliku. Przypadki (563–565 zmienione, 10 nowych).
- `tools/coverage-map.schema.md` -- „Tests” (35): forma `vitest`, `vitest-edge`, `node` sprawdzana (bez ścieżki absolutnej, bez `\`, `#` między ścieżką a nazwą); „Inventory” (47–64): trzy pliki, rekord, reguła pominięć bramki, zdanie „until ticket 3.6” wypada.
- `tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs` -- `MinimumCases` (18–20) = 86 i komentarz; `MapTestNames` (117–130) i `WriteInventoryOfTheMap` (132–158) z parametrem ścieżki mapy i gałęzią `vitest`, `vitest-edge`, `node` (DW-428 z briefu, ryzyko 3.5); nowy test: kopia mapy z nazwami trzech runnerów przy `check-release-package#2` w folderze tymczasowym, `-MapPath` i `-InventoryDir` → exit 0, `MAPTEST PASS`.
- `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` -- nowe testy: wiersz `npm-test` ma `--reporter=json` i `--outputFile.json="{vitestreport}"`; literał `'RUNNER {0} passed={1} failed={2} skipped={3}'` po `'DOTNET passed={0}` i przed `'CHECKS runs={0}`; literał `$allowedSkipReasons = @('-NoDesktop', 'deferred DW-409')`; `'npm-test-edge' = 'vitest-edge'`. `ExpectedSteps` (12) bez zmian.
- `tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs` -- `MinimumCases` (16) = 43 i komentarz (14).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-428 (4643–4650): `status: done` i linia `Update ... Dev 3.6 ..., ran on <maszyna>` z commitem.
- Nie zmieniać: `tools/coverage-map.json`, `tools/MediaStation.Checks.psm1`, `tools/check-*.ps1`, `web/` (konfiguracja Vitest bez zmian: reporter idzie argumentem).

## Tasks & Acceptance

**Execution:**
- [ ] `tools/run-all-check-selftests.ps1` -- reporter JUnit `node --test` w folderze wyjścia; opis -- źródło inwentarza `node`.
- [ ] `tools/run-gates.ps1` -- reporter JSON w wierszu `npm-test`; rekordy `vitest` (i miejsce `vitest-edge`) oraz `node`; reguła pominięć i DW-428; linie `RUNNER`; zaślepki i 9 nowych przypadków macierzy oraz rozszerzony `all-pass`; `.DESCRIPTION` -- verify 1, 2, 3, DW-428.
- [ ] `tools/test-coverage-map.ps1` -- trzy pliki inwentarza, forma nazw, generator pięciu plików, 3 zmienione i 10 nowych przypadków, nagłówek -- verify 4.
- [ ] `tools/coverage-map.schema.md` -- „Tests” i „Inventory” -- spójność schematu z testem i bramką.
- [ ] `tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs`, `RunGatesScriptTests.cs`, `RunGatesSelfTestTests.cs` -- jak w Code Map -- testy tekstu bramki dopasowane (opis ticketu), DW-428 z briefu.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-428 zamknięty.

**Acceptance Criteria:**
- Given gałąź z tą zmianą, when bramka biegnie raz w pwsh ze świeżym `-Ref`, then exit 0, ostatnia linia `GATE PASS`; `DOTNET ... failed=0 skipped=0 desktopExcluded=110`, `CHECKS runs=14 failed=0 desktopExcluded=30`, `MAP covered=2 live-only=4 gap=0` bez zmian formy; między `DOTNET` a `CHECKS` dokładnie pięć linii `RUNNER` w kolejności `dotnet`, `vitest`, `node`, `selftest`, `check`, każda z `failed=0`, `skipped=0` poza `RUNNER check ... skipped=30`, bez `RUNNER vitest-edge`; `RUNNER selftest passed=54`, `RUNNER check passed=1212`, `RUNNER node passed=44`.
- Given ten sam bieg, when czytać `<LogDir>\inventory\`, then folder ma tylko `cases.jsonl`, `dotnet.jsonl`, `node.jsonl`, `vitest.jsonl`; liczba linii każdego pliku runnera równa się sumie `passed+failed+skipped` jego linii `RUNNER` (dla `cases.jsonl` suma `selftest` i `check`); `vitest.jsonl` ma tyle linii, ile różnych nazw `<ścieżka od web/>#<nazwy>` ma raport JSON tego biegu (bieg bazowy: 2452 przy 2453 testach), a rekord z `test` zaczynającym się od `shell/src/` ma `PASS`; `node.jsonl` ma rekord `tools/netflix-probe-common.test.mjs#resumeFromModel: a movie and an episode give their bookmark, a show goes through its current episode` z `PASS`.
- Given ten sam bieg, when porównać czasy z biegiem `3.5-dev-2-gate.log` (suma kroków 1040,9 s, `npm-test` 17,6 s, `selftests` 434,2 s, `coverage-map` 2,1 s), then suma kroków rośnie najwyżej o ok. 60 s, `npm-test` najwyżej o 10 s, `coverage-map` trwa najwyżej 10 s; wynik ponad to dev zapisuje w planie dla Epic Leada (nie porażka ticketu).
- Given gałąź z tą zmianą, when `run-gates.ps1 -SelfTest` i `test-coverage-map.ps1 -SelfTest` biegną w 5.1 i w pwsh, then odpowiednio `SELFTEST PASS (43 cases)` i `SELFTEST PASS: 86 cases`, każdy exit 0.
- Given gałąź z tą zmianą, when `npm test` w `web/` i `node --test tools/netflix-probe-common.test.mjs tools/probe-slow-netflix.test.mjs` biegną, then oba exit 0, 0 failed, 0 skipped, 0 todo.
- Given gałąź z tą zmianą, when `dotnet test MediaStation.slnx --filter "Category!=Desktop"` biegnie, then exit 0, 0 failed, 0 skipped.

## Implementation Notes

Etap dev, 2026-12-04, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), w worktree `liquid-gale`, baza `dd464292a45ffd242a7fa25dc15389c4377c6995`.

**Pliki zmienione:**
- `tools/run-all-check-selftests.ps1` -- `node --test` dostaje drugi reporter `junit` do `<OutputDir>\node-test.junit.xml` (konsola zostaje `spec`); opis.
- `tools/run-gates.ps1` -- wiersz `npm-test` z `--reporter=default --reporter=json "--outputFile.json={vitestreport}"`; stałe `$allowedSkipReasons`, `$vitestStepRunners`, `$runnerOrder`; nowe funkcje `Get-PathBelow`, `Get-RunnerRecords`, `Get-ResultProblems`, `Get-VitestInventory`, `Get-NodeInventory`, `Get-InventoryCounts`, `Get-CountLine`, `Get-StubVitestReport`; `Get-CaseRecords` zwraca też `Skips`; `Get-GateSteps` dostaje `-LogDir` i podstawia `{vitestreport}`; `Invoke-GateStep`: gałąź Vitest, JUnit w `selftests`, reguła pominięć w `selftests` i w czystych checkach, porównania DW-428; linie `RUNNER` po `DOTNET`; zaślepki (raport JSON, JUnit, 15 linii `-NoDesktop`, przypadki macierzy); 9 nowych przypadków, `all-pass` rozszerzony; `.DESCRIPTION`.
- `tools/test-coverage-map.ps1` -- pięć plików inwentarza (`dotnet`, `vitest`, `vitest-edge`, `node`, `cases`), `$pathNamePattern`, reguła nazw dla trzech runnerów, `RemoveFiles` w przypadkach, 3 zmienione i 10 nowych przypadków (86).
- `tools/coverage-map.schema.md`, `tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs`, `RunGatesScriptTests.cs`, `RunGatesSelfTestTests.cs`, `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (DW-428 done).

**Decyzje dev (auto, 2026-12-04):**
- Argument reportera to `"--outputFile.json={vitestreport}"` (cały argument w cudzysłowie), nie `--outputFile.json="{vitestreport}"` z Code Map: ta forma przeszła sondę planu (`3.6-plan-npmprobe.ps1`, ścieżka ze spacją w 5.1 i w pwsh). Test xUnit sprawdza tę formę.
- Plik inwentarza Vitest i `node` powstaje, gdy raport da się odczytać, także przy problemach (np. plik testowy bez testu): mapa widzi wtedy „is not in the inventory”, nie „no inventory”. Brak raportu albo raport nie-JSON/nie-XML: brak pliku, `RUNNER ... n/a`.
- Linie `RUNNER` liczone z plików inwentarza po wszystkich krokach (rekordy z linii pliku; `selftest` i `check` z filtrem `"runner"` w `cases.jsonl`).
- `Get-CaseRecords` zwraca `Skips`; reguła pominięć stoi w `Invoke-GateStep` (blok `selftests` i blok `$Step.Pure`), liczniki `-NoDesktop` i `deferred DW-409` w tym samym bloku, po odczycie `NODESKTOP` z poprzedniej gałęzi.

## Plan Change Log

## Review Triage Log

### 2026-12-04 — Review pass
- verdicts: 29 findings — high 0, medium 0, low 20, false 8, maybe-false 1
- lenses: blind-hunter (12), edge-case-hunter (6), verification-gap (5 + 2 inne), intent-alignment (4 odchylenia opisowe)
- findings:
  - `[low]` `[patch]` blind-hunter: `<SHA>` w zamkniętym DW-428 — wpisano SHA `0876f09f6e32c3be2c81012b00b1f7bde9149201` (commit `8fc0fcc`).
  - `[low]` `[reject]` blind-hunter: brak testu na prawdziwym wyjściu reporterów — prawdziwy bieg bramki (`RUNNER vitest passed=2452`, `RUNNER node passed=44`, GATE PASS) jest dowodem ścieżki zielonej; test automatyczny wpisany jako DW-NEW-3.6-2.
  - `[low]` `[patch]` blind-hunter: zdanie „console lines do not change” w `run-all-check-selftests.ps1` za mocne — poprawione: bez zmiany zostają kod wyjścia i linia `PASS|FAIL node --test`.
  - `[low]` `[reject]` blind-hunter: część strażników (status `failed`, plik poza `web/`, raport bez `testResults`, `<failure>`, powtórzona nazwa i inne) nie ma przypadku self-testu — macierz ticketu przypina 9 przypadków i liczby 43 i 86, dodanie przypadków zmienia kontrakt; zapisane jako DW-NEW-3.6-1.
  - `[low]` `[reject]` blind-hunter: reguła pominięć w `check-checks-module` testowana tylko po stronie dozwolonej — jak wyżej, DW-NEW-3.6-1. Porażka bramki na maszynie bez Edge albo pwsh to zamierzony skutek DW-428.
  - `[false]` `[reject]` blind-hunter: pomocnik mapy zawsze pisze `vitest-edge.jsonl`, bramka nie — Design Notes i plan każą generatorowi pisać pięć plików, a bramce nie pisać pliku bez kroku `npm-test-edge`; to dwie różne rzeczy.
  - `[low]` `[patch]` blind-hunter: testy tekstu `RunGatesScriptTests` — wymaga ich opis ticketu; poprawiony tylko komunikat asercji o `npm-test-edge` (wskazuje epik, który dodaje krok).
  - `[low]` `[reject]` blind-hunter: wzór ścieżki przepuszcza `../x`, `a//b` — bramka nie tworzy takich nazw, nazwa dałaby „is not in the inventory”; poprawka dodaje wzór i przypadki (liczba 86 przypięta).
  - `[low]` `[reject]` blind-hunter: ` > ` w nazwie testu scala dwa testy — forma nazwy to AD-22, a scalenie w jeden rekord (`rows`) jest zasadą planu.
  - `[false]` `[reject]` blind-hunter: linia `RUNNER` miesza jednostki — jednostka każdego runnera jest w Design Notes i w `.DESCRIPTION`; klucze rekordu piszą `[ordered]`, więc kolejność kluczy jest stała.
  - `[low]` `[reject]` blind-hunter: test xUnit z `JsonNode` ciężki i tylko po stronie PASS — przypadki ujemne są w self-teście mapy (86 przypadków, `MinimumCases` pilnuje liczby); koszt testu to dwa biegi po kilka sekund.
  - `[low]` `[reject]` blind-hunter: drobne niespójności dokumentacji (przykład z `...`, kolejność `RUNNER` w nagłówku) — kosmetyka, bez szkody.
  - `[low]` `[patch]` edge-case-hunter: `<SHA>` w DW-428 — jak wyżej.
  - `[low]` `[patch]` edge-case-hunter: kod nazywa tak samo zagnieżdżone `<testcase>` (podtest dostaje nazwę rodzica), a dokumentacja mówiła tylko o `<testsuite>` — poprawiono `.DESCRIPTION` i schemat.
  - `[maybe-false]` `[reject]` edge-case-hunter: junction, dowiązanie albo nazwa 8.3 w `$repoRoot` — nie rozstrzygnięte; gdyby prawdziwe, to `low` (głośna porażka kroku z nazwą pliku); bieg bramki w worktree przeszedł.
  - `[low]` `[reject]` edge-case-hunter: wzór ścieżki a `..` i puste segmenty — duplikat wiersza o wzorze ścieżki.
  - `[low]` `[reject]` edge-case-hunter: brak statusu w raporcie Vitest daje ogólny komunikat „failed” — kosmetyka komunikatu.
  - `[false]` `[reject]` edge-case-hunter: cytowanie `--test-reporter-destination="<ścieżka>"` psuje się przy końcowym `\` albo cudzysłowie — wartość to pełna ścieżka pliku `node-test.junit.xml`, bez końcowego `\`, a cudzysłów nie występuje w nazwie pliku Windows.
  - `[low]` `[reject]` verification-gap: JUnit prawdziwego runnera sprawdza tylko zaślepka — DW-NEW-3.6-2; prawdziwy bieg bramki jest w Verification.
  - `[low]` `[reject]` verification-gap: prawdziwy kształt raportu Vitest tylko w zaślepce — DW-NEW-3.6-2; ten sam dowód.
  - `[low]` `[reject]` verification-gap: scalanie powtórzonej nazwy (`rows=2`) bez przypadku — DW-NEW-3.6-1; prawdziwy bieg ma jedną powtórzoną nazwę (2453 testy, 2452 rekordy).
  - `[low]` `[reject]` verification-gap: strażnicy i mapowanie statusu bez przypadków — DW-NEW-3.6-1.
  - `[low]` `[reject]` verification-gap: niedozwolone pominięcie w samym `check-checks-module` bez przypadku — DW-NEW-3.6-1.
  - `[false]` `[reject]` verification-gap (inne): `check-checks-module` nie drukuje `DEFERRED excluded` ani `deferred DW-409` — zamierzone: brak linii znaczy 0, a przypadek `deferred-skip` sprawdza regułę na zaślepce.
  - `[low]` `[patch]` verification-gap (inne): `<SHA>` w DW-428 — jak wyżej.
  - `[false]` `[reject]` intent-alignment: osobne zaślepki zamiast jednej z trzema pominięciami — macierz planu przypina osobne przypadki, każdy daje `GATE FAIL`.
  - `[false]` `[reject]` intent-alignment: zakres szerszy niż opis (DW-428, FAIL dla `failed`, forma nazw) — DW-428 to carry-over z briefu, a forma nazw i FAIL dla `failed` są w Boundaries planu.
  - `[false]` `[reject]` intent-alignment: jednostki `RUNNER` a `DOTNET` — decyzja w Design Notes (linia `DOTNET` zostaje bez zmian).
  - `[false]` `[reject]` intent-alignment: dowód na prawdziwym biegu — jest w `## Verification` (bramka, `npm test`, `node --test`, `dotnet test`).
- patch: `[low]` ×4 (SHA, zdanie o konsoli, komunikat asercji, opis zagnieżdżonych testów), commit `8fc0fcc`; po poprawkach powtórzono self-testy bramki, `dotnet test` i bramkę (patrz `## Verification`).
- defer: DW-NEW-3.6-1 i DW-NEW-3.6-2 w `deferred-work.md`.

## Design Notes

**Rekordy nowych plików** (klucze w tej kolejności; ten sam kształt co `dotnet.jsonl`):

```json
{"runner":"vitest","test":"shell/src/focus.test.ts#createFocusEngine > move > recover","result":"PASS","rows":1}
{"runner":"node","test":"tools/probe-slow-netflix.test.mjs#a detach ends the polling of that session and the final Fetch.disable skips it","result":"PASS","rows":1}
```

Vitest: `test` = ścieżka `testResults[].name` względem `<repo>/web/` (prefiks porównany bez wielkości liter, reszta bez zmian, `/`) + `#` + `ancestorTitles` i `title` złączone `' > '`. Status `passed` = PASS, `failed` = FAIL, `skipped`, `pending`, `todo` = SKIP, inny = FAIL. `node`: `<testcase>` raportu JUnit; `test` = atrybut `file` względem katalogu repo (`/`) + `#` + nazwy `<testsuite>` nad nim i `name` złączone `' > '`; dziecko `<skipped>` = SKIP, `<failure>` albo `<error>` = FAIL, brak = PASS. Kilka wyników z tą samą nazwą to jeden rekord (`rows`): PASS, gdy każdy PASS; FAIL, gdy któryś FAIL; inaczej SKIP.

**Linia runnera:** `RUNNER <runner> passed=<n> failed=<n> skipped=<n>`, liczby = rekordy pliku inwentarza z tym wynikiem (nazwy, nie wiersze: `RUNNER dotnet` liczy nazwy `TestMethod`, `DOTNET` dalej wiersze TRX). Brak pliku = `n/a` we wszystkich trzech polach.

**Decyzje (2026-12-04 (auto), Plan 3.6, ran on ALDER):**
- Format linii `RUNNER ...` (architektura nie podaje seeda) i pięć linii także dla `dotnet`: ticket mówi „linia na każdy runner” i „linia `DOTNET` zostaje”, a liczby mają się zgadzać z plikami inwentarza, czego `DOTNET` (wiersze TRX) nie daje. Pole liczby dozwolonych pominięć nie dochodzi: `RUNNER check skipped=30` równa się `CHECKS desktopExcluded=30`.
- Liczby linii `RUNNER` pochodzą z plików inwentarza po wszystkich krokach, więc zgadzają się z plikami z definicji.
- Surowe raporty leżą poza `inventory\`: `<LogDir>\npm-test.vitest.json` (placeholder `{vitestreport}`, nazwa od kroku, więc `npm-test-edge` dostanie swój plik) i `<LogDir>\selftests\node-test.junit.xml` (pisze go runner self-testów, który już woła `node --test`). Reporter idzie argumentem, bez zmiany `web/vitest.config.ts`.
- `node --test` przez wbudowany reporter `junit` (ma `file`, zagnieżdżenie i `<skipped type="skip|todo">`, Node 24.22), a nie własny moduł reportera: mniej kodu do testowania.
- Reguła pominięć: FAIL kroku `npm-test` (Vitest), `selftests` (`node` i `SKIP` self-testu) i czystego checku (`SKIP` z powodem spoza `$allowedSkipReasons` albo w checku innym niż `check-checks-module`). `dotnet` bez zmian, bo self-test `skipped` przypina dziś `PASS dotnet-test` z `GATE FAIL`.
- DW-428 zamyka porównanie w kroku `check-checks-module`: liczba rekordów `SKIP` z `-NoDesktop` = `NODESKTOP excluded=<n>`, z `deferred DW-409` = `DEFERRED excluded=<n>` (brak linii = 0); gałęzie bez Edge i bez pwsh (`msedge.exe not found`, `port 9228 is busy`, `pwsh is not installed`) dają teraz FAIL przez regułę pominięć. Carry-over z briefu: `WriteInventoryOfTheMap` zna `vitest`, `vitest-edge`, `node`.
- Miejsce na `vitest-edge`: wpis `'npm-test-edge' = 'vitest-edge'` w `$vitestStepRunners`; linia `RUNNER vitest-edge` tylko wtedy, gdy tabela kroków ma `npm-test-edge`. Krok dodaje epic-kontrakt-strony-headless.
- Mapa (`tools/coverage-map.json`) bez nazw nowych runnerów: pozycje mapy należą do ticketów checków; nowy test xUnit dowodzi zgodności formatu na kopii mapy.

**Liczby bazowe** (ran on ALDER, `dd46429`): `npm test` z reporterem JSON: 2453 testy, wszystkie `passed`, 62 pliki, 2452 różne nazwy porządkowo (1 nazwa dwa razy w `runtime.test.ts`), raport 858 605 B, odczyt `ConvertFrom-Json` ok. 0,2 s w 5.1 i w pwsh. `node --test` dwóch plików: 44 testy, 0 `skip`, 0 `todo`, 44 `<testcase>` bez `<testsuite>`, bez powtórzonych nazw.

## Verification

**Commands:** (każde z kodem wyjścia i commitem w planie; logi w `%TEMP%\mediastation-briefs\`)
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` i `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` -- expected: `SELFTEST PASS (43 cases)`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/test-coverage-map.ps1 -SelfTest` i to samo w `pwsh` -- expected: `SELFTEST PASS: 86 cases`.
- `npm test` w `web/` (po `npm ci`) i `node --test tools/netflix-probe-common.test.mjs tools/probe-slow-netflix.test.mjs` -- expected: AC 5.
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- expected: AC 6; całe wyjście do `%TEMP%\mediastation-briefs\3.6-dev-test-<k>.log`; ścieżkę i każdy czerwony test zapisać w planie. Jeden bieg na stan kodu.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.6-dev *> $env:TEMP\mediastation-briefs\3.6-dev-gate.log` -- raz, po ostatnim commicie kodu; świeży `-Ref` (folder `<ref>-gate` nie istnieje przed biegiem, DW-421) -- expected: AC 1 i AC 3. `FAIL gate-mutex` to could-not-run: powtórzyć raz z nowym `-Ref`.
- Po biegu bramki, w pwsh: `$i = "$env:TEMP\mediastation-briefs\3.6-dev-gate\inventory"; Get-ChildItem $i -Name; foreach ($f in 'dotnet','vitest','node','cases') { '{0} {1}' -f $f, (Get-Content "$i\$f.jsonl").Count }; Get-Content "$i\node.jsonl" | ConvertFrom-Json | Where-Object test -like 'tools/netflix-probe-common.test.mjs#resumeFromModel: a movie*'; @(Get-Content "$i\vitest.jsonl" | ConvertFrom-Json | Where-Object { $_.test -like 'shell/src/*' -and $_.result -eq 'PASS' }).Count` -- expected: AC 2 (nazwy z `>` i polskimi literami czytać przez `ConvertFrom-Json`, bo 5.1 zapisuje je jako `\uXXXX`).

**Live (not-applicable: live checks off):**
- Żaden punkt ticketu nie wymaga aplikacji, okna ani żywego checku: `not-applicable`, powód `live checks off`. Etap weryfikacji też wyłączony.

**Record of the runs (plan stage, ran on ALDER, B760 Pro RS/D4, Windows 11 Home, na `dd464292a45ffd242a7fa25dc15389c4377c6995`):**

| Polecenie (jak uruchomione) | Exit | Wynik |
|---|---|---|
| `git merge-base --is-ancestor dd464292a45ffd242a7fa25dc15389c4377c6995 HEAD` | 0 | worktree na bazie |
| `npm ci --no-audit --no-fund` w `web/` | 0 | `node_modules` w worktree |
| `npm test -- --reporter=default --reporter=json "--outputFile.json=%TEMP%\mediastation-briefs\3.6-plan-vitest-probe.json"` w `web/` (pełne wyjście `3.6-plan-test-1.log`) | 0 | 2453 passed, 0 failed, 0 skipped; czerwonych testów brak |
| `node --test --test-reporter=spec --test-reporter-destination=stdout --test-reporter=junit --test-reporter-destination=%TEMP%\mediastation-briefs\3.6-plan-node-probe.junit.xml tools/netflix-probe-common.test.mjs tools/probe-slow-netflix.test.mjs` (pełne wyjście `3.6-plan-test-2.log`) | 0 | 44 pass, 0 fail, 0 skipped, 0 todo; czerwonych testów brak |
| `3.6-plan-probe.ps1` (odczyt raportu JSON Vitest) w `powershell` i w `pwsh` | 0, 0 | 2453 testy, ok. 0,2 s; `@{}` daje 3 „duplikaty” zamiast 1 (porównanie bez wielkości liter) |
| `3.6-plan-npmprobe.ps1` (`Start-Process npm.cmd` z argumentami reportera, ścieżka ze spacją) w `powershell` i w `pwsh` | 0, 0 | raport JSON zapisany, 9 testów |
| sonda `node --test` z `skip`, `todo`, `describe` i podtestem w folderze tymczasowym | 0 | JUnit: `file`, zagnieżdżone `testsuite`, `<skipped type="skipped">` i `<skipped type="todo">`; kod 0 mimo pominięć |

Etap planu nie uruchomił `dotnet test` ani bramki; czasy bazowe bramki pochodzą z `3.5-dev-2-gate.log` (commit `2fa88a0`, ten sam kod narzędzi co baza).

**Record of the runs (dev stage, ran on ALDER, B760 Pro RS/D4, Windows 11 Home; logi w `%TEMP%\mediastation-briefs\`):**

Commit kodu funkcji: `0876f09f6e32c3be2c81012b00b1f7bde9149201`. Commit poprawek przeglądu (komentarze, dokumentacja, komunikat asercji, wpisy DW): `8fc0fcc2405ac2de4a2216db7fd573f5b8724629`. Pliki `tools/test-coverage-map.ps1`, `web/` i testy `node` nie zmieniły się między tymi commitami, więc biegi map-testu, `npm test` i `node --test` z `0876f09` dotyczą też `8fc0fcc`.

| Polecenie (jak uruchomione) | Commit | Exit | Wynik |
|---|---|---|---|
| `git merge-base --is-ancestor dd464292a45ffd242a7fa25dc15389c4377c6995 HEAD` | `3028c6b` | 0 | worktree na bazie |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/test-coverage-map.ps1 -SelfTest` (`3.6-dev-map-51.log`) | `0876f09` | 0 | `SELFTEST PASS: 86 cases` |
| `pwsh -NoProfile -File tools/test-coverage-map.ps1 -SelfTest` (`3.6-dev-map-7.log`) | `0876f09` | 0 | `SELFTEST PASS: 86 cases` |
| `npm test` w `web/` (`3.6-dev-test-1.log`) | `0876f09` | 0 | 2453 passed, 0 failed, 0 skipped; czerwonych testów brak |
| `node --test tools/netflix-probe-common.test.mjs tools/probe-slow-netflix.test.mjs` (`3.6-dev-test-2.log`) | `0876f09` | 0 | pass 44, fail 0, skipped 0, todo 0; czerwonych testów brak |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` (`3.6-dev-gst-51-b.log`) | `8fc0fcc` | 0 | `SELFTEST PASS (43 cases)` |
| `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` (`3.6-dev-gst-7-b.log`) | `8fc0fcc` | 0 | `SELFTEST PASS (43 cases)` |
| `dotnet test MediaStation.slnx --filter "Category!=Desktop"` (pełne wyjście `3.6-dev-test-4.log`; wcześniejszy bieg na `0876f09`: `3.6-dev-test-3.log`, ten sam wynik) | `8fc0fcc` | 0 | total 6084, failed 0, skipped 0; czerwonych testów brak |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.6-dev-2` (`3.6-dev-gate-2.log`; wcześniejszy bieg `-Ref 3.6-dev` na `0876f09`: `3.6-dev-gate.log`, ten sam wynik) | `8fc0fcc` | 0 | `GATE PASS` |

Wyniki biegu bramki (`3.6-dev-gate-2.log`): `DOTNET passed=6084 failed=0 skipped=0 desktopExcluded=110`; `RUNNER dotnet passed=3661 failed=0 skipped=0`, `RUNNER vitest passed=2452 failed=0 skipped=0`, `RUNNER node passed=44 failed=0 skipped=0`, `RUNNER selftest passed=54 failed=0 skipped=0`, `RUNNER check passed=1212 failed=0 skipped=30` (dokładnie pięć linii, bez `RUNNER vitest-edge`); `CHECKS runs=14 failed=0 desktopExcluded=30`; `MAP covered=2 live-only=4 gap=0`.

Inwentarz tego biegu (`3.6-dev-2-gate\inventory`): pliki `cases.jsonl`, `dotnet.jsonl`, `node.jsonl`, `vitest.jsonl`; linie 1296 (`cases` = 54 + 1212 + 30), 3661, 44, 2452 (równe sumom `passed+failed+skipped` linii `RUNNER`); `vitest.jsonl` ma 282 rekordy `PASS` z `shell/src/` i jeden rekord z `rows` 2 (raport ma 2453 testy, 2452 różne nazwy); `node.jsonl` ma rekord `tools/netflix-probe-common.test.mjs#resumeFromModel: a movie and an episode ...` z `PASS`.

Czas bramki (AC 3), `3.5-dev-2-gate.log` → `3.6-dev-gate-2.log`: suma kroków 1040,9 s → 1110,0 s (+69,1 s); `npm-test` 17,6 s → 18,2 s (+0,6 s); `selftests` 434,2 s → 437,2 s (+3,0 s); `coverage-map` 2,1 s → 3,3 s (+1,2 s); `dotnet-test` 202,0 s → 265,7 s (+63,7 s). Pierwszy bieg (`3.6-dev-gate.log`): suma 1105,7 s (+64,8 s), `dotnet-test` 263,6 s. Wzrost sumy leży w kroku `dotnet-test`: testy `RunGatesSelfTestTests` i `CoverageMapTestScriptTests` biegną teraz po 43 i 86 przypadków i dochodzi jeden test xUnit z dwoma hostami. Reportery (`npm-test`, `selftests`) kosztują poniżej 4 s. Sumy ponad ok. 60 s (AC 3: nie porażka ticketu): do decyzji Epic Leada.

**Live (not-applicable: live checks off):** żaden punkt ticketu nie wymaga aplikacji, okna ani żywego checku; każdy punkt `not-applicable`, powód `live checks off`. Etap weryfikacji wyłączony.

## Auto Run Result

Status: ready-for-dev. Etap planu (bmad-build-auto, `3.6 full`, `Halt after planning.`), ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `dd464292a45ffd242a7fa25dc15389c4377c6995` (przodek HEAD, sprawdzone). Plan przeszedł bramkę READY FOR DEVELOPMENT po jednej poprawce (niejasny opis `Get-CaseRecords` w Code Map). Bez zmian kodu, bez `dotnet test`, bez bramki; biegi bazowe w tabeli „Record of the runs (plan stage)”: `npm test` (2453 passed) i `node --test` (44 pass), oba exit 0, czerwonych testów brak.

**Decyzje (auto):** linia `RUNNER <runner> passed= failed= skipped=` dla `dotnet`, `vitest`, `node`, `selftest`, `check` (`vitest-edge` tylko z krokiem `npm-test-edge`), liczona z plików inwentarza, między `DOTNET` a `CHECKS`; `DOTNET` bez zmian. Pliki `vitest.jsonl` i `node.jsonl` w kształcie `dotnet.jsonl`; raport JSON Vitest argumentem `npm-test` (`{vitestreport}`), JUnit `node --test` z runnera self-testów. `SKIP` poza `-NoDesktop` i `deferred DW-409` w `check-checks-module` to FAIL kroku; `dotnet` bez zmian. DW-428: liczba linii `-NoDesktop` = `NODESKTOP excluded`, `deferred DW-409` = `DEFERRED excluded` (brak linii = 0); `WriteInventoryOfTheMap` zna trzy nowe runnery. Mapa bez zmian. Szczegóły: `## Design Notes`.

---

Status: built. Etap dev (bmad-build-auto, `3.6 full`), 2026-12-04, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `dd464292a45ffd242a7fa25dc15389c4377c6995`.

**Co zrobiono:** `npm-test` pisze raport JSON Vitest, a runner self-testów pisze raport JUnit `node --test`. Bramka zamienia je w `inventory\vitest.jsonl` i `inventory\node.jsonl`, liczy pominięcia każdego runnera (FAIL kroku poza `-NoDesktop` i `deferred DW-409` w `check-checks-module`), porównuje liczbę linii `CASE SKIP` z `NODESKTOP` i `DEFERRED` (DW-428) i drukuje pięć linii `RUNNER` między `DOTNET` a `CHECKS`. Test mapy czyta pięć plików inwentarza i sprawdza formę nazw `vitest`, `vitest-edge`, `node`. `vitest-edge`: tylko miejsce w `$vitestStepRunners`, bez kroku, pliku i linii.

**Pliki (commity `0876f09`, `8fc0fcc`):** `tools/run-gates.ps1`, `tools/run-all-check-selftests.ps1`, `tools/test-coverage-map.ps1`, `tools/coverage-map.schema.md`, `tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs`, `RunGatesScriptTests.cs`, `RunGatesSelfTestTests.cs`, `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (DW-428 `done`, DW-NEW-3.6-1 i DW-NEW-3.6-2), ten plan.

**Przegląd (thorough, 4 lensy):** 29 findings — high 0, medium 0, low 20, false 8, maybe-false 1. Poprawki (patch): 4 × low (SHA w DW-428, zdanie o konsoli `node --test`, komunikat asercji `npm-test-edge`, opis nazw zagnieżdżonych testów `node`). Odrzucone (reject): 25, każdy z powodem w `## Review Triage Log`; dwa wpisy `deferred-work.md` zbierają brakujące przypadki self-testu (DW-NEW-3.6-1) i test prawdziwego wyjścia reporterów (DW-NEW-3.6-2). Odroczone w frontmatter planu: brak.

**`followup_review_recommended: false`** (żaden `high`, żaden `medium` nie został poprawiony).

**Weryfikacja:** tabela w `## Verification`: self-testy map-testu (86) i bramki (43) w 5.1 i w pwsh, `npm test` (2453 passed), `node --test` (44 pass), `dotnet test --filter "Category!=Desktop"` (6084 passed, 0 failed, 0 skipped), bramka `GATE PASS` na `8fc0fcc` z pięcioma liniami `RUNNER` zgodnymi z plikami inwentarza. Live: `not-applicable`, powód `live checks off`.

**Do decyzji Epic Leada:** wzrost czasu bramki o ok. 69 s (AC 3: ok. 60 s) leży w `dotnet-test` (+63,7 s), nie w reporterach (+0,6 s `npm-test`, +3,0 s `selftests`); `coverage-map` 3,3 s. Bramka na maszynie bez Edge albo pwsh padnie na regule pominięć (zamierzony skutek DW-428). Argument reportera ma formę `"--outputFile.json={vitestreport}"` (cały argument w cudzysłowie), nie `--outputFile.json="{vitestreport}"` z Code Map.

**Ryzyka resztkowe:** brak automatycznego testu prawdziwego wyjścia reporterów (DW-NEW-3.6-2) i części strażników (DW-NEW-3.6-1); pełny bieg bramki jest dowodem dla ścieżki zielonej.
