---
title: 'Krok npm-test-edge w bramce i w ci.yml, linia EDGE i inwentarz vitest-edge'
type: feature
ticket: '8'
created: '2026-12-06'
status: built
baseline_revision: '36c599927df9a881e5b7f43c895759da14d443b3'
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

**Problem:** Bramka nie uruchamia L3: `npm run test:edge` (harness i przypadki 4.3–4.5) biegnie tylko ręcznie, `tools/run-gates.ps1` ma pustą funkcję `Invoke-EdgeStep`, nie pisze `inventory\vitest-edge.jsonl`, nie ma linii `RUNNER vitest-edge` ani `EDGE version=<x>`, a komentarz w `ci.yml` mówi „The gate has no Edge step yet”. Bez kroku zmiana selektora drivera nie daje czerwonej bramki (Done when 1 i 5, R9).

**Approach:** Nowy wiersz `npm-test-edge` w `$stepTable` po `npm-test` (ten sam szablon reportera JSON), czyli inwentarz `vitest-edge`, reguła „`skipped`/`pending`/`todo` = FAIL” i linia `RUNNER vitest-edge` z istniejącego kodu 3.6. Skrypt przepisuje ostatnią linię `EDGE version=<x>` z logu kroku do raportu (między `CHECKS` a `MAP`); brak linii to FAIL kroku. `Invoke-EdgeStep` znika (DW-454 (b)). Zaślepki, przypadki self-testu, `RunGatesScriptTests`, `CiWorkflowTests`, pomoc i komentarz `ci.yml` idą za tym.

## Boundaries & Constraints

**Always:**
- Wiersz tabeli: `[pscustomobject]@{ Name = 'npm-test-edge'; Tool = 'npm'; Dir = 'web'; Args = 'run test:edge -- --reporter=default --reporter=json "--outputFile.json={vitestreport}"' }`, bezpośrednio po wierszu `npm-test` i przed `selftests`; `coverage-map` zostaje ostatnim wierszem i ostatnim krokiem. `$vitestStepRunners` i `$runnerOrder` bez zmian (3.6 już je ma); pętla `RUNNER` bez zmian (linia `vitest-edge` pojawia się sama, bo wiersz jest w tabeli).
- Linia `EDGE`: w `Invoke-GateStep`, w gałęzi `$vitestStepRunners.Contains(...)`, tylko dla runnera `vitest-edge`: ostatnie dopasowanie `(?m)^EDGE version=(\S+)[ \t\r]*$` w tekście logu kroku (`Read-LogText`). Brak dopasowania: `$ok = $false` i powód `no line "EDGE version=<x>" in the log`, dopisany do innych powodów (jak `NODESKTOP`). Wynik kroku dostaje pole z wartością (`$null` bez linii); inne kroki mają `$null`. Raport: `Write-Host ('EDGE version={0}' -f ...)` jeden raz, po linii `CHECKS` i przed `MAP`; `n/a`, gdy krok nie dał wartości. Linia nie zmienia werdyktu sama (werdykt zmienia FAIL kroku).
- Nazwy w kodzie skryptu (funkcje, zmienne, klucze pól) nie mają słowa `edge` w żadnej wielkości liter, np. `Get-VersionLine`, `$browserVersion`, pole `Version`. Słowo `Edge` zostaje tylko w pomocy, komentarzach, tekstach powodów i w literałach `'EDGE version={0}'`, `'npm-test-edge'`, `'vitest-edge'`. Słowa `msedge` nie ma nigdzie (test `The_script_starts_no_app_no_browser_and_no_live_check`). Skrypt nie startuje Edge: robi to harness z `web/page/edge` przez `npm run test:edge`.
- `Invoke-EdgeStep`: funkcja, jej wywołanie i komentarz znikają; tekst `Invoke-EdgeStep` nie występuje w `run-gates.ps1`.
- Zaślepka self-testu: `Get-StubVitestReport` dostaje parametr kroku; dla `npm-test-edge` raport ma plik `<web>/page/edge/stub.edge.test.ts` i test `stub edge suite > passes` (`passed`), a w przypadku `edge-skipped` drugi test `is skipped` (`skipped`). `Get-StubScript` dla `npm-test-edge` pisze raport w każdym przypadku i drukuje `EDGE version=158.0.0.0-stub`, oprócz przypadku `edge-no-version-line`. Krok `npm-test` dalej używa swoich raportów (przypadki `vitest-*`, `no-vitest-report` bez zmian oczekiwań).
- Przypadki self-testu: `all-pass` dostaje `PASS npm-test-edge `, `RUNNER vitest-edge passed=1 failed=0 skipped=0`, `EDGE version=158.0.0.0-stub`, `Present` i `FileRecord` dla `inventory\vitest-edge.jsonl` (`runner = vitest-edge`, `test = page/edge/stub.edge.test.ts#stub edge suite > passes`, `result = PASS`, `rows = 1`) i kolejność `PASS npm-test ` < `PASS npm-test-edge ` < `PASS selftests ` < … < `PASS coverage-map `, `RUNNER vitest ` < `RUNNER vitest-edge ` < `RUNNER node `, `CHECKS runs=` < `EDGE version=` < `MAP covered=`; traci `Not = 'RUNNER vitest-edge'` i `Absent = inventory\vitest-edge.jsonl`. Nowe: `edge-no-version-line` i `edge-skipped` (macierz). `RunGatesSelfTest.MinimumCases` = 52 z komentarzem o 4.8.
- Pomoc `run-gates.ps1`: L3 jest krokiem 8 (`npm-test-edge`), `selftests` 9, czyste checki 10, `coverage-map` 11 (numery w liście i w akapitach „Step 8/9/10”); zdanie „L3 … has no step yet” znika; opis `vitest-edge.jsonl`, pominięć Vitest (`npm-test` i `npm-test-edge`), kolejności linii `RUNNER` i nowej linii `EDGE`; zdanie o przeglądarce wymienia headless Edge harnessu L3 w kroku 8. Komentarze przy `$vitestStepRunners` (`:204-205`) i pętli `RUNNER` (`:1415-1416`) zgodne z kodem. Zdanie „Exit code 0 = …” bez zmian.
- `RunGatesScriptTests`: `ExpectedSteps` z `npm-test-edge` po `npm-test` (test „nine” → „ten”); test `Invoke-EdgeStep` zastąpiony testem: brak `Invoke-EdgeStep`, wiersz `npm-test-edge` (`Tool = 'npm'`, `Dir = 'web'`, `Args` z `run test:edge -- --reporter=default --reporter=json "--outputFile.json={vitestreport}"`) jest tuż po `npm-test`, przed `selftests` i `coverage-map`; test „krok `npm-test-edge` nie istnieje” odwrócony (wiersz istnieje, mapa `'npm-test-edge' = 'vitest-edge'` zostaje); nowy test: literał `'EDGE version={0}'` raz, po `'CHECKS runs={0}` i przed `'MAP covered={0}`; brak `function` i zmiennej `$…` ze słowem `edge` (bez wielkości liter); przypadki `edge-no-version-line` i `edge-skipped` są w skrypcie. Test potykacza `DeferredListProblem` biegnie dalej na prawdziwej tabeli (krok L3 jest, lista `@()` pusta: brak problemu); jego komentarz `:200` bez „(ticket 8)”.
- `.github/workflows/ci.yml`: krok „Show the Edge version” bez zmian kodu; jego komentarz mówi, że krok `npm-test-edge` bramki startuje headless Edge obrazu runnera, a ten krok tylko drukuje wersję i daje czerwony job bez `msedge.exe` (AD-19). Komentarz czasu bramki: ok. 18 min na ALDER. Wywołanie bramki zostaje `./tools/run-gates.ps1 -Ref ci`.
- `CiWorkflowTests`: reguła `Edge` zgłasza tekst `no Edge step` w pliku (problem z tym tekstem); nowy wiersz macierzy `edge-stale-comment` (wstawia `# The gate has no Edge step yet.` nad krok Edge) oczekuje go. Wiersz `gate-extra-switch` zostaje (strażnik parametrów).
- Pliki `.ps1` zostają ASCII, CRLF w drzewie roboczym, bez BOM. Edycje przez narzędzie PowerShell albo skrypt w pliku poza repo; po każdej edycji `git diff --stat` (AGENTS.md, „Known pitfalls”).

**Never:**
- Wpis DW-410 (budżet bramki, limity kroków); zmiana `-StepTimeoutMinutes`. Zmiana `_bmad/custom/fp-lead-core.toml` (czas „about 16 min” w `merge_checks` należy do Process Leada: `Open`).
- Zmiana `web/` (harness, `vitest.edge.config.ts`, `package.json`), `tools/cdp.mjs`, `tools/check-checks-module.ps1`, `tools/coverage-map.json`, `tools/test-coverage-map.ps1`, ADR `tools/adr-*.md`, architektury, `release.yml`, innych wpisów DW (także DW-454 jako całości: części (a), (c) robi ticket 15).
- Własne wykrywanie Edge, `Start-Process` przeglądarki albo wersja z rejestru w `run-gates.ps1`; parametr bramki dla CI.
- Edge z oknem, konto Netflix, `tools/check-*` jako żywy check, aplikacja, testy `Category=Desktop`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Bramka zielona, ALDER | `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.8`, Edge 158 | `PASS npm-test-edge <s> s` po `PASS npm-test` i przed `PASS selftests`; `RUNNER vitest-edge passed=<n> failed=0 skipped=0` po `RUNNER vitest`; `EDGE version=158.x` równe wartości z `npm-test-edge.log`, między `CHECKS` a `MAP`; `PASS coverage-map` ostatnim krokiem; `GATE PASS` | — |
| Zaślepka `all-pass` | raport z jednym `passed`, linia `EDGE version=158.0.0.0-stub` | `PASS npm-test-edge`, `inventory\vitest-edge.jsonl` z rekordem PASS, linia `RUNNER vitest-edge passed=1 failed=0 skipped=0`, `EDGE version=158.0.0.0-stub`, `GATE PASS` | — |
| Brak linii `EDGE` | zaślepka `edge-no-version-line`: zielony raport, log bez `EDGE` | `FAIL npm-test-edge` z `no line "EDGE version=<x>" in the log`, `EDGE version=n/a`, `RUNNER vitest-edge passed=1 failed=0 skipped=0`, plik inwentarza jest, `GATE FAIL`; `npm-test` i `dotnet-test` PASS | krok FAIL, inne kroki biegną |
| Pominięty test L3 | zaślepka `edge-skipped`: raport z `passed` i `skipped` | `FAIL npm-test-edge` z `1 test(s) skipped, pending or todo`, `RUNNER vitest-edge passed=1 failed=0 skipped=1`, rekord `SKIP` w `vitest-edge.jsonl`, `GATE FAIL`; `npm-test` PASS | krok FAIL |
| Brak raportu JSON kroku L3 | kod istniejący (3.6) | `no Vitest JSON report`, FAIL kroku | bez nowego przypadku (ta sama gałąź co `no-vitest-report`) |
| Workflow | `ci.yml` | zero problemów każdej reguły; kopia z komentarzem `no Edge step` daje problem reguły `Edge`; kopia z `-SelfTest` przy bramce daje problem `Steps` | — |

</intent-contract>

## Code Map

- `tools/run-gates.ps1` (1449 linii, ASCII, CRLF) -- pomoc: L3 `:8`, lista kroków `:17-36`, „Step 8/9/10” `:51-63`, `vitest-edge.jsonl` `:78`, pominięcia `:86-90`, raport `:92-102` (kolejność `RUNNER` `:94-95`), przeglądarka `:104-106`. `$stepTable` `:183-193` (wiersz `npm-test` `:190`). `$vitestStepRunners`/`$runnerOrder` `:204-208` (tylko komentarz). `Get-CountLine` `:540-546` i `Get-MapCounts` `:548-555` (wzór dla odczytu linii `EDGE`). `Get-StubVitestReport` `:564-577`, `Get-StubScript` `:579-705` (gałąź `npm-test` `:660-667`; nowa gałąź `npm-test-edge` przed nią, bo `-eq 'npm-test'` nie łapie `npm-test-edge`). `Get-GateSteps` `:743-771` (`{vitestreport}` już podstawiany dla każdego wiersza `npm`). `Invoke-GateStep` `:839-997`: gałąź Vitest `:893-907`, obiekt wyniku `:849` i `:996` (nowe pole). `Invoke-EdgeStep` `:999-1001` i wywołanie `:1406` (usunąć). Przypadki self-testu `:1159-1238` (`all-pass` `:1160`). Raport: `CHECKS` `:1431`, `MAP` `:1433-1435`.
- `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` -- `ExpectedSteps` `:12`, test kolejności `:28-36`, test `Invoke-EdgeStep` `:38-54`, test listy pominięć i kroku L3 `:186-197`, komentarz potykacza `:199-201`, potykacz `:203-248` (bez zmian logiki), `msedge` `:259-273`, `StepLines()` `:404-405`.
- `tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs:15-20` -- `PartCount = 6`, `MinimumCases` 50 → 52 (komentarz z historią).
- `.github/workflows/ci.yml` -- komentarz czasu `:17`, komentarz kroku Edge `:39-40`.
- `tests/MediaStation.Core.Tests/CiWorkflowTests.cs` -- `Rules` `:29-39`, wiersze macierzy `:104-137`, `Break` `:161-200`, `Expect` `:202-238`, `EdgeProblems` `:504-547`.
- `tools/coverage-map.schema.md:55` -- wiersz tabeli `vitest-edge.jsonl` mówi „a later epic adds it”: zmienić na „since ticket 4.8”. Tylko ta linia.
- Tylko do odczytu: `web/package.json:15` (`test:edge` = `npm run build:page && vitest run --config vitest.edge.config.ts`; argumenty po `--` idą do `vitest`), `web/vitest.edge.config.ts` (`reporters: ['verbose']`, CLI go zastępuje; bieg planu potwierdził linie `EDGE` z reporterem `default`), `web/page/edge/harness.ts:527-529` (linia `EDGE version=` przy każdym starcie Edge: 9 linii w jednym biegu), `tools/test-coverage-map.ps1` (już czyta `vitest-edge.jsonl`, `:118`).
- Przypadek ticketu 4 w inwentarzu (verify 5): `page/edge/netflix.edge.test.ts#L3 tracer: the bundle and the Netflix driver on browse.html > reports the screen browse, answers the action and puts the ring on a visible card`.

## Tasks & Acceptance

**Execution:**
- [x] `tools/run-gates.ps1` -- wiersz `npm-test-edge`; odczyt linii `EDGE` i FAIL bez niej w gałęzi Vitest; pole wersji w wyniku kroku; linia raportu `EDGE version=` między `CHECKS` a `MAP`; usunięcie `Invoke-EdgeStep` i wywołania; zaślepka kroku L3 i parametr kroku w `Get-StubVitestReport`; przypadki `all-pass` (zmiana), `edge-no-version-line`, `edge-skipped`; pomoc i komentarze. -- verify (1), (2), (3).
- [x] `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs`, `tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs` -- `ExpectedSteps`, test wiersza L3 w miejscu testu `Invoke-EdgeStep`, odwrócony test kroku L3, test literału `EDGE` i nazw bez `edge`, test nazw przypadków, `MinimumCases = 52`. -- verify (3), (6).
- [x] `.github/workflows/ci.yml`, `tests/MediaStation.Core.Tests/CiWorkflowTests.cs` -- komentarze; problem `no Edge step` w regule `Edge` i wiersz `edge-stale-comment`. -- verify (4).
- [x] `tools/coverage-map.schema.md` -- linia 55. -- zgodność dokumentu z bramką.
- [x] Ten plan -- komendy, kody wyjścia, commity, czas kroku i bramki, logi i czerwone testy w `## Verification`. -- verify (1) i AD-20 „Czas bramki”.

**Acceptance Criteria:**
- Given gałąź z całą zmianą na ALDER, when biegnie `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.8`, then kod 0 i ostatnia linia `GATE PASS`; jest `PASS npm-test-edge <s> s` między `PASS npm-test` a `PASS selftests`, `PASS coverage-map` jest ostatnią linią kroku, `RUNNER vitest-edge passed=<n> failed=0 skipped=0` stoi po `RUNNER vitest`, a `EDGE version=<x>` stoi między `CHECKS` a `MAP` i `<x>` jest wartością ostatniej linii `EDGE version=` w `<LogDir>\npm-test-edge.log`.
- Given ten bieg, when czytamy `<LogDir>\inventory\vitest-edge.jsonl`, then ma rekord `"runner":"vitest-edge"` z `test` przypadku tracera ticketu 4 (Code Map) i `"result":"PASS"`, a każdy rekord pliku ma `PASS`.
- Given gałąź z całą zmianą, when biegną `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` i `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest`, then oba kończą `SELFTEST PASS (52 cases)`, z `PASS selftest all-pass`, `PASS selftest edge-no-version-line` i `PASS selftest edge-skipped`.
- Given gałąź z całą zmianą, when biegnie `git grep -n -i -e "msedge" -e "Invoke-EdgeStep" -- tools/run-gates.ps1` i `git grep -n "no Edge step" -- .github`, then brak trafień.

## Implementation Notes

- Dev (bmad-build-auto, krok 3), ALDER, 2026-12-06. Zmiany w commicie `d11bfa409f0ef5f9a881bfab5e65422d0b012da0`; jedna linia dokumentu po przeglądzie (patrz Review Triage Log).
- `tools/run-gates.ps1`: wiersz `npm-test-edge` po `npm-test`; w gałęzi Vitest `Invoke-GateStep` czyta ostatnią linię `EDGE version=<x>` (`$versionMatches`, `$browserVersion`), brak linii dopisuje powód `no line "EDGE version=<x>" in the log` i daje FAIL kroku; wynik kroku ma pole `Version`; raport pisze `EDGE version={0}` raz, po `CHECKS`, przed `MAP`. `Invoke-EdgeStep` i jego wywołanie usunięte (DW-454 (b)). Zaślepki: `Get-StubVitestReport` ma parametr `-Step` (plik `page/edge/stub.edge.test.ts`, zestaw `stub edge suite`), `Get-StubScript` ma gałąź `npm-test-edge`. Przypadki self-testu: `all-pass` zmieniony, nowe `edge-no-version-line` i `edge-skipped` (52 przypadki). Pomoc: kroki 8 do 11, linia `EDGE`, opis `vitest-edge.jsonl`.
- Testy: `RunGatesScriptTests` (`ExpectedSteps`, test wiersza L3 w miejscu testu `Invoke-EdgeStep`, test literału `EDGE`, test nazw bez `edge`, test przypadków, odwrócony test kroku L3), `RunGatesSelfTestTests` (`MinimumCases = 52`), `CiWorkflowTests` (`no Edge step` w regule `Edge`, wiersz `edge-stale-comment`). `ci.yml`: dwa komentarze. `coverage-map.schema.md`: linia 55 i (po przeglądzie) linia 68.
- Edycje przez skrypty poza repo (`4.8-dev-patch-gates.ps1`, `4.8-dev-patch-tests.ps1` w `mediastation-briefs`), z kontrolą, że każdy wzorzec trafia raz; CRLF zachowane, ASCII, bez BOM (sprawdzone), `git diff --stat` bez nieoczekiwanych plików.
- Brak odchyleń od planu. Szkic odczytu z Design Notes użyty bez zmian.

## Plan Change Log

## Review Triage Log

### 2026-12-06 — Review pass
- verdicts: 17 findings — high 0, medium 0, low 11, false 6, maybe-false 0
- findings:
  - `[low]` `[reject]` (Blind Hunter 1) Brak przypadków self-testu dla awarii kroku L3 (brak raportu, błąd ładowania, limit czasu) — ścieżki są wspólnym kodem z `npm-test` i mają przypadki `no-vitest-report`, `vitest-file-error`, `step-timeout`; plan (macierz, wiersz „Brak raportu JSON kroku L3”) wprost nie dodaje nowego przypadku; nowy przypadek to dodatkowa złożoność bez realnego ryzyka.
  - `[low]` `[reject]` (Blind Hunter 2) Ostatnia z wielu linii `EDGE` wygrywa, brak przypadku z dwiema wersjami — tak mówi ticket i plan (jak `Get-CountLine`); harness drukuje jedną wartość (9 linii `158.0.4370.61`); przypadek dodałby kod bez realnego ryzyka.
  - `[false]` `[reject]` (Blind Hunter 3) Format linii `EDGE` w prawdziwym logu nie jest sprawdzony — prawdziwy bieg bramki dał w `npm-test-edge.log` linię `EDGE version=158.0.4370.61` na początku linii, a raport miał tę samą wartość.
  - `[low]` `[reject]` (Blind Hunter 4) Krok „Show the Edge version” w CI i wersja z bramki nie są porównywane — ticket tego nie żąda (krok CI zostaje bez zmian kodu); porównanie to nowa funkcja poza zakresem.
  - `[low]` `[reject]` (Blind Hunter 5) Strażnik komentarza `no Edge step` jest wąski — plan wybiera dokładnie ten tekst, bo komentarz YAML nie jest w drzewie YAML; szerszy wzorzec dałby fałszywe alarmy.
  - `[low]` `[reject]` (Blind Hunter 6) Testy zależą od tekstu skryptu — tak działa cały `RunGatesScriptTests`; zachowanie sprawdza `-SelfTest`, a ten tekst jest tylko tropem pomocniczym.
  - `[false]` `[reject]` (Blind Hunter 7) Test „bez słowa edge w nazwach” jest sztuczny — to wymóg verify (3) ticketu; zdanie o literale `'vitest-edge'` nie łamie reguły, bo literał jest dozwolony wprost.
  - `[false]` `[reject]` (Blind Hunter 8) Numery kroków zmienione ręcznie i mogą być stare gdzie indziej — `grep` po `tools/run-gates.ps1`, `run-all-check-selftests.ps1`, `test-coverage-map.ps1` nie znalazł starych numerów; `release.yml` woła bramkę tylko z `-Ref release`.
  - `[false]` `[reject]` (Blind Hunter 9) Czas bramki i limit self-testu nie są zmierzone — zmierzono: krok `npm-test-edge` 12,7 s, bramka 1093 s (próg 1146 s), self-test 302 s i 342 s (limit xUnit 15 min).
  - `[low]` `[reject]` (Blind Hunter 10) Linia `EDGE` bez opisu `n/a` we wszystkich ścieżkach i brak `Not` o `RUNNER vitest-edge` w `all-pass` — gdy bramka kończy się przed krokami, nie ma też linii `CHECKS` ani `MAP`; zdanie „Exit code 0” z planu zostaje bez zmian; `all-pass` ma teraz asercje dodatnie dla `RUNNER vitest-edge`; pętla `continue` była przed zmianą.
  - `[low]` `[reject]` (Edge Case Hunter 1) Wzorzec `\$\w*edge` łapie np. `$knowledge` — taka nazwa nie istnieje w skrypcie; test pilnuje reguły ticketu; obejście (lista wyjątków) to dodatkowa złożoność bez realnego ryzyka teraz.
  - `[low]` `[patch]` (Edge Case Hunter 2) `tools/coverage-map.schema.md:68` mówi, że `vitest-edge` nie ma pliku, dopóki jego krok nie istnieje — po zmianie to zdanie myli — poprawka: „has no file when its step `npm-test-edge` did not run”, jedna linia, bez nowego kodu. Zastosowane przez dev.
  - `[low]` `[patch]` (Verification Gap 3, ta sama przyczyna co wiersz wyżej) ta sama linia `coverage-map.schema.md:68` — ta sama poprawka, jedna zmiana dla obu uwag.
  - `[low]` `[reject]` (Verification Gap 2) Komentarz `web/vitest.edge.config.ts:15-16` mówi, że reporter `verbose` zachowuje linię `EDGE`, a bramka podaje `--reporter=default` — plik jest w `web/` (Never: zmiana `web/`), harness drukuje linię przy starcie Edge niezależnie od reportera (bieg planu i bramki); komentarz zostaje do `Open`.
  - `[false]` `[reject]` (Verification Gap 1, brak luk) Zaślepka drukuje linię `EDGE` sama, więc self-test nie dowodzi prawdziwego logu — to dowodzi prawdziwy bieg bramki (`EDGE version=158.0.4370.61` zgodna z logiem); w razie błędu krok byłby FAIL z powodem.
  - `[false]` `[reject]` (Intent Alignment C1) Wersja czytana tylko przy czystym wyjściu kroku — gałąź `$vitestStepRunners.Contains(...)` biegnie zawsze, także po kodzie wyjścia różnym od 0; w `edge-skipped` linia `EDGE` jest w raporcie.
  - `[low]` `[reject]` (Intent Alignment: stub kontra prawdziwy harness, tylko `skipped` w L3) Różnica powierzchni jest opisem: prawdziwy bieg bramki na ALDER dał rekord tracera ticketu 4 i `EDGE version`; `pending` i `todo` to wspólny kod z `npm-test` (przypadek `vitest-pending-todo`).


## Design Notes

- Decision (2026-12-06 (auto), Plan 4.8): linia `EDGE` w raporcie stoi między `CHECKS` a `MAP`, bo tak wymienia ją lista linii raportu AD-20; zdanie AD-20 „Kolejność linii po krokach” jej nie wymienia (`Open`).
- Decision (2026-12-06 (auto), Plan 4.8): skrypt bierze ostatnią linię `EDGE version=` logu, jak `Get-CountLine` i `Get-MapCounts`. Harness drukuje ją przy każdym starcie Edge (9 razy w biegu planu, jedna wartość). Bez linii raport ma `EDGE version=n/a`, a krok jest FAIL, także gdy jest czerwony z innego powodu (powody się sumują).
- Decision (2026-12-06 (auto), Plan 4.8): verify (3) „nie zawiera słowa `Edge` poza opisem” czytam tak: kod (nazwy funkcji, zmiennych, pól) nie ma słowa `edge`; pomoc, komentarze, teksty powodów i trzy literały (`EDGE version=`, `npm-test-edge`, `vitest-edge`) to opis. Teksty powodów 4.7 („no Edge case may be deferred”) zostają. Test z regexem na `function` i `$zmienna` to sprawdza.
- Decision (2026-12-06 (auto), Plan 4.8): krok L3 dostaje szablon reportera kroku `npm-test` (ticket). CLI `--reporter` zastępuje `reporters: ['verbose']` z `vitest.edge.config.ts`; bieg planu (`4.8-plan-test-1.log`) dał z reporterem `default` 9 linii `EDGE version=158.0.4370.61` na początku linii i raport JSON z 22 testami.
- Decision (2026-12-06 (auto), Plan 4.8): `CiWorkflowTests` pilnuje zniknięcia komentarza tekstem `no Edge step` w regule `Edge` (z wierszem ujemnym macierzy), bo komentarz YAML nie jest w drzewie YAML. Ochrona „bez nowych parametrów bramki” już jest (`gate-extra-switch`, `GateCall`).
- Decision (2026-12-06 (auto), Plan 4.8): poprawiam jedną linię `tools/coverage-map.schema.md` (opis pliku `vitest-edge.jsonl`), bo opisuje krok tego ticketu; reszta tego pliku i `tools/test-coverage-map.ps1` są nadal prawdziwe.
- Szkic odczytu (szczegóły należą do dev):
  ```powershell
  if ($vitestRunner -ceq 'vitest-edge') {
      $versionMatches = @([regex]::Matches((Read-LogText -Path $logPath), '(?m)^EDGE version=(\S+)[ \t\r]*$'))
      if ($versionMatches.Count -gt 0) { $browserVersion = $versionMatches[$versionMatches.Count - 1].Groups[1].Value }
      else { $vitestProblems.Add('no line "EDGE version=<x>" in the log') }
  }
  ```
- Czas (AD-20, „Czas bramki”; krok zatwierdzony (auto) w Notes epiki 2026-12-03): bieg planu `npm run test:edge` z szablonem reportera: 12,2 s (w tym `build:page`). Szacunek: bramka ok. 1044 s (bieg B 4.7) + ok. 13 s = ok. 1057 s, czyli ok. +31 s wobec bazy 1026 s (`ef3c2d2`), poniżej progu 2 min. Self-test bramki: dwa przypadki i jeden krok zaślepki więcej w każdym przypadku. Dev zapisuje czas kroku i całej bramki; wzrost ponad 1146 s (1026 + 120) to `Status: blocked` z pytaniem do Epic Leada.

## Verification

**Commands:**
- `npm ci` i `npm run contracts` w `web/` (raz, przed biegami) -- expected: kod 0.
- `dotnet test --project tests/MediaStation.Core.Tests --filter "Category!=Desktop&(FullyQualifiedName~RunGatesScriptTests|FullyQualifiedName~CiWorkflowTests)"` -- expected: kod 0, 0 failed (szybka pętla dev; pełny bieg `dotnet test` jest w bramce).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` i `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` -- expected: `SELFTEST PASS (52 cases)` w obu; zapisać czas.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.8` -- expected: jak AC 1 i 2; jedyny pełny bieg testów (`dotnet-test` biegnie `dotnet test MediaStation.slnx --filter "Category!=Desktop"` raz, `npm-test` i `npm-test-edge` raz); zapisać czas kroku `npm-test-edge` i całej bramki, wartość `EDGE version=` z raportu i z `npm-test-edge.log`, linie `RUNNER vitest-edge`, `CHECKS`, `MAP`, `DOTNET`.
- Po bramce: `@(Get-CimInstance Win32_Process -Filter "Name='msedge.exe'" | Where-Object CommandLine -like '*ms-l3-edge-*').Count` -- expected: `0`.
- `git grep -n -i -e "msedge" -e "Invoke-EdgeStep" -- tools/run-gates.ps1`, `git grep -n "no Edge step" -- .github` -- expected: kod 1 (brak trafień).
- `git diff --stat 36c599927df9a881e5b7f43c895759da14d443b3` -- expected: tylko `tools/run-gates.ps1`, oba pliki testów bramki, `CiWorkflowTests.cs`, `ci.yml`, `tools/coverage-map.schema.md` i ten plan; `run-gates.ps1` ASCII, CRLF, bez BOM.
- Każdy pełny bieg testów: całe wyjście do `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.8-<etap>-test-<k>.log`; w planie ścieżka, kod wyjścia, commit i nazwa każdego czerwonego testu.

**Live (not-applicable: live checks off):**
- Bieg `ci.yml` na GitHubie: `not-applicable`, powód `live checks off` (odbiór U1 i U2 jest decyzją użytkownika w epic-bramka-i-ci). Edge z oknem, konto Netflix, `tools/check-*` i aplikacja: `not-applicable`, powód `live checks off`. Headless Edge w `npm-test-edge` to L3 na fixture'ach (AD-18, AD-19), nie żywy check.

**Record (plan, ALDER B760 Pro RS/D4, Windows 11 Home, 2026-12-06, commit `36c599927df9a881e5b7f43c895759da14d443b3`, stan bazowy bez zmian kodu; logi w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\`):**
- `npm ci` kod 0 (`4.8-plan-npmci.log`); `npm run contracts` kod 0 (`4.8-plan-contracts.log`).
- (1) `npm run test:edge -- --reporter=default --reporter=json "--outputFile.json=...\4.8-plan-edge.vitest.json"` w `web/`: kod 0, 12,2 s, 2 pliki, 22 testy `passed`, 0 `skipped`; 9 linii `EDGE version=158.0.4370.61`; raport JSON jest i ma przypadek tracera ticketu 4; po biegu 0 procesów `msedge.exe` z `ms-l3-edge-`; `4.8-plan-test-1.log`. Brak czerwonych testów.
- (2) `dotnet test --project tests/MediaStation.Core.Tests --filter "Category!=Desktop&(FullyQualifiedName~RunGatesScriptTests|FullyQualifiedName~CiWorkflowTests)"`: kod 0, 76 passed, 0 failed; `4.8-plan-test-2.log`. Brak czerwonych testów.

**Record dev (plan ALDER B760 Pro RS/D4, Windows 11 Home, 2026-12-06; logi w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\`):**
- Wszystkie biegi poniżej ruszyły na drzewie równym commitowi `d11bfa409f0ef5f9a881bfab5e65422d0b012da0` (kod commitowany przed bramką); `test-2` ma dodatkowo poprawkę jednej linii dokumentu po przeglądzie.
- `npm ci` kod 0 (`4.8-dev-npmci.log`); `npm run contracts` kod 0 (`4.8-dev-contracts.log`).
- `dotnet test --project tests/MediaStation.Core.Tests --filter "Category!=Desktop&(FullyQualifiedName~RunGatesScriptTests|FullyQualifiedName~CiWorkflowTests)"` kod 0, 80 passed, 0 failed (`4.8-dev-test-1.log`); po poprawce dokumentu znów kod 0, 80 passed (`4.8-dev-test-2.log`). Brak czerwonych testów.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` kod 0, 302 s, `SELFTEST PASS (52 cases)` (`4.8-dev-selftest-51.log`); `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` kod 0, 342 s, `SELFTEST PASS (52 cases)` (`4.8-dev-selftest-7.log`). W obu `PASS selftest all-pass`, `PASS selftest edge-no-version-line`, `PASS selftest edge-skipped`.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.8-dev` kod 0, `GATE PASS` (`4.8-dev-gate.log`; logi kroków w `4.8-dev-gate\`, w tym `dotnet-test.log`, `npm-test.log`, `npm-test-edge.log`). `PASS npm-test` 17,9 s, `PASS npm-test-edge` 12,7 s, potem `PASS selftests`; `PASS coverage-map` ostatni krok. Czas całej bramki 1093 s (suma kroków 1090,5 s); baza 1026 s, więc +67 s, poniżej progu +120 s (1146 s).
- Linie raportu: `DOTNET passed=6299 failed=0 skipped=0 desktopExcluded=110`; `RUNNER vitest passed=2476 failed=0 skipped=0`; `RUNNER vitest-edge passed=22 failed=0 skipped=0`; `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=0`; `EDGE version=158.0.4370.61` (równa ostatniej linii `EDGE version=` w `npm-test-edge.log`; po `CHECKS`, przed `MAP`); `MAP covered=2 live-only=252 gap=31`; `DOTNET-SDK version=10.0.402`. Brak czerwonych testów.
- `inventory\vitest-edge.jsonl`: 22 rekordy, wszystkie `"result":"PASS"`, w tym `page/edge/netflix.edge.test.ts#L3 tracer: the bundle and the Netflix driver on browse.html > reports the screen browse, answers the action and puts the ring on a visible card`.
- Po bramce: procesy `msedge.exe` z `ms-l3-edge-`: 0.
- `git grep -n -i -e "msedge" -e "Invoke-EdgeStep" -- tools/run-gates.ps1` kod 1; `git grep -n "no Edge step" -- .github` kod 1.
- `git diff --stat 36c599927df9a881e5b7f43c895759da14d443b3`: tylko `tools/run-gates.ps1`, `RunGatesScriptTests.cs`, `RunGatesSelfTestTests.cs`, `CiWorkflowTests.cs`, `ci.yml`, `tools/coverage-map.schema.md` i ten plan. `run-gates.ps1`: ASCII, CRLF, bez BOM.
- Macierz I/O: zielona bramka (`all-pass`, bieg bramki), brak linii `EDGE` (`edge-no-version-line`), pominięty test L3 (`edge-skipped`), brak raportu L3 (istniejąca gałąź, bez nowego przypadku, tak jak plan), workflow (`CiWorkflowTests`: `edge-stale-comment`, `gate-extra-switch`). Każdy przypadek biegł i przeszedł.
- Live (not-applicable: live checks off): bieg `ci.yml` na GitHubie; Edge z oknem, konto Netflix, `tools/check-*`, aplikacja: `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: ready-for-dev (etap plan, poniżej). Etap plan (bmad-build-auto, route `full`, `Halt after planning.`), ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `36c599927df9a881e5b7f43c895759da14d443b3`, 2026-12-06.

- Plan sprawdzony wobec standardu „Ready for Development”: zadania z plikiem i działaniem, kolejność według zależności (skrypt bramki, jego testy, workflow i jego test, dokument mapy, plan), AC w Given/When/Then na wyjściu bramki, self-testu bramki i `git grep`, bez TBD.
- Ticket sprawdzony wobec AD-19, AD-20 i AD-22 na tej bazie: zgodny (krok L3 jako wiersz tabeli z tym samym limitem, logiem, linią i zaślepką; `Invoke-EdgeStep` znika; linia `EDGE` przepisana z logu kroku; pominięcia L3 to FAIL; inwentarz `vitest-edge` w `<LogDir>\inventory`). Braki tekstu AD (do `Open`): (1) AD-20 „Kolejność linii po krokach” nie wymienia linii `EDGE` (lista linii raportu stawia ją między `CHECKS` a `MAP`; plan bierze to miejsce (auto)); (2) AD-20 nie mówi, co raport pisze bez linii `EDGE` w logu (plan: `EDGE version=n/a` i FAIL kroku (auto)); (3) AD-20 opisuje stan przed L3: „L3 to jedyne puste, nazwane miejsce w skrypcie (`Invoke-EdgeStep`)”, „9 wierszy `$stepTable`”, `deferred=14`, powód `deferred DW-409`; po scaleniu 4.8 to historia.
- W świeżym worktree brakowało ignorowanego `_bmad/custom/config.user.toml` (`tickets.py find 4.8`: „no active initiative”); `find` przeszedł z folderem epiki, a plik skopiowany z głównego checkoutu (poza gitem).
- Testy bazowe: `npm run test:edge` z szablonem reportera kroku kod 0 (22 passed, 12,2 s), testy `RunGatesScriptTests` i `CiWorkflowTests` kod 0 (76 passed); logi `4.8-plan-test-1.log`, `4.8-plan-test-2.log`. Kod produktu bez zmian.
- `followup_review_recommended: false` (ustawia go tylko Finalize kroku 4, nie `risk: medium` ticketu; reguła projektu z 2026-11-15 wygrywa z linią briefu). `warnings`: brak. `deferred`: brak; nowe wpisy DW: brak.

### Etap dev i przegląd (bmad-build-auto, route `full`, review `thorough`), ALDER, 2026-12-06

Status: built.

- Zmiana: krok `npm-test-edge` w bramce, linia `EDGE version=<x>` (FAIL kroku bez niej), inwentarz `vitest-edge`, usunięty `Invoke-EdgeStep` (DW-454 (b)), zaślepki i dwa nowe przypadki self-testu, komentarze `ci.yml`, strażnik `no Edge step` w `CiWorkflowTests`, linie 55 i 68 `coverage-map.schema.md`.
- Pliki: `tools/run-gates.ps1` (krok, odczyt `EDGE`, raport, zaślepki, przypadki, pomoc), `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs`, `RunGatesSelfTestTests.cs`, `CiWorkflowTests.cs`, `.github/workflows/ci.yml`, `tools/coverage-map.schema.md`, ten plan.
- Przegląd: cztery soczewki (Blind Hunter, Edge Case Hunter, Verification Gap, Intent Alignment), 17 uwag: patche 1 grupa (2 uwagi `low`, jedna linia dokumentu), odroczone 0, odrzucone 15 (6 `false`, 9 `low`, każda z powodem w Review Triage Log). Brak wpisów DW.
- Weryfikacja: komendy i wyniki w `## Verification` (record dev); `GATE PASS` 1093 s (+67 s), `SELFTEST PASS (52 cases)` w obu edycjach.
- `followup_review_recommended: false` (jeden patch `low`, żaden `high`, mniej niż dwa `medium`).
- Ryzyka: brak. Bieg `ci.yml` na GitHubie `not-applicable` (live checks off).
- Open dla Ticket Leada (bez działania dev): (1) tekst AD-20 do Winstona: linia `EDGE` w „Kolejność linii po krokach”, `EDGE version=n/a` bez linii, stan „przed L3” (`Invoke-EdgeStep`, 9 wierszy, `deferred=14`, `deferred DW-409`); (2) `process:` czas bramki w `_bmad/custom/fp-lead-core.toml` (`merge_checks` „about 16 min”) wynosi teraz ok. 18 min na ALDER (1093 s); (3) komentarz `web/vitest.edge.config.ts:15-16` mówi, że reporter `verbose` zachowuje linię `EDGE`, a bramka podaje `--reporter=default`; harness drukuje linię niezależnie od reportera (poza zakresem: `web/`); (4) `release.yml` i wersja Edge (z planu).