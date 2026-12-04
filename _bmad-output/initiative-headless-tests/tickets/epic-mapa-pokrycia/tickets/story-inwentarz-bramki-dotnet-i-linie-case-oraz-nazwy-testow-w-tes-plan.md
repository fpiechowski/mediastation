---
title: 'Inwentarz bramki: dotnet i linie CASE oraz nazwy testów w teście mapy'
type: feature
ticket: 5
created: '2026-12-04'
status: built
baseline_revision: 'b2c3ecf8b5c2114d7c3d16a109db43c9679c245b'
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

**Problem:** Test mapy (3.3) sprawdza tylko schemat i bijekcję kroków. Nie wie, czy nazwy z `tests` pozycji `covered` naprawdę biegły i przeszły, bo bramka nie zapisuje inwentarza wykonanych testów (AD-22, „Inwentarz bramki”). Mapa przechodzi także z BOM albo ze znakiem spoza ASCII (DW-425).

**Approach:** Kroki bramki, które mają pliki wyników, zapisują inwentarz w `<LogDir>\inventory\`: `dotnet-test` pisze `dotnet.jsonl` z TRX, a `selftests` i każdy krok czystego checku dopisują `cases.jsonl` z linii `CASE`. Test mapy dostaje `-InventoryDir` i regułę: każda nazwa z `tests` jest w inwentarzu jako wykonana i zaliczona. Self-test `check-release-package` przechodzi na `Write-CaseResult`, bo jego 16 nazw stoi w mapie, a inwentarz czyta tylko linie `CASE`.

## Boundaries & Constraints

**Always:**
- Kod, komentarze i wyjście po angielsku, ASD-STE100, tylko ASCII w `.ps1`. Każdy zmieniony skrypt działa w Windows PowerShell 5.1 i w pwsh 7.
- Inwentarz pochodzi tylko z plików tego biegu (folder `-LogDir` z 3.1). Pliki inwentarza: UTF-8 bez BOM, jeden obiekt JSON w linii (`ConvertTo-Json -Compress` z `[ordered]@{...}`), klucze w kolejności z Design Notes.
- `dotnet.jsonl`: jeden rekord na nazwę `className` + `.` + `name` z elementu `TestMethod` (przez `testId` wyniku i `id` elementu `UnitTest`), a nie z `testName`. Wiersze teorii (kilka wyników z tą samą nazwą) dają jeden rekord: `PASS`, gdy każdy wiersz ma `Passed`; `FAIL`, gdy którykolwiek wiersz ma wynik spoza `Passed`, `NotExecuted`, `NotRunnable`; w innym razie `SKIP`.
- `cases.jsonl`: jeden rekord na linię `CASE` z pól `runner`, `check`, `edition`, `case`, `result` (plus `reason` tylko przy `SKIP`). Kształt linii jak w 3.4: `^CASE (PASS|FAIL) (\S(?:.*\S)?)\z` albo `^CASE SKIP (\S(?:.*\S)?): ([^:\s](?:[^:\r\n]*[^:\s])?)\z`.
- Porażka inwentarza to `FAIL` kroku, którego pliki czyta (powód w raporcie kroku), a nie cichy brak rekordu. Krok biegnie dalej, a bramka idzie do następnych kroków.
- Wszystkie porównania nazw w teście mapy są porządkowe (wielkość liter ma znaczenie).
- Nowy wpis w `deferred-work.md` nie dostaje numeru: `DW-NEW-3.5-<k>` (k od 1).

**Never:**
- Bez nowego kroku bramki, bez zmiany kolejności tabeli kroków i bez nowej linii raportu bramki: linie `DOTNET ...` (z `skipped=<n>`), `CHECKS ...`, `MAP ...` i `GATE ...` zostają. Liczenie pominięć i linie `passed/failed/skipped` na runner to 3.6.
- Bez reporterów Vitest i `node --test` (3.6) i bez pliku inwentarza dla `vitest`, `vitest-edge`, `node`.
- Bez zmiany self-testów innych żywych checków (3.7–3.19), bez zmiany 7 czystych checków i `MediaStation.Checks.psm1`, bez podziału list `-NoDesktop` (3.21), bez DW-428 (3.6).
- Bez zmiany `tools/coverage-map.json`, `.github/workflows/*.yml`, `_bmad/custom/*`, `AGENTS.md` i architektury.
- Bez `check-checks-module` bez `-NoDesktop`, bez żywego checku, aplikacji i Edge z oknem: live checks off.

## I/O & Edge-Case Matrix

Inwentarz w bramce (przypadki `tools/run-gates.ps1 -SelfTest` na krokach zastępczych; „rekord” = linia pliku w `<LogDir>\inventory\`):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `all-pass` (rozszerzony) | TRX zastępczy z `TestDefinitions`; `CASE PASS stub-selftest-case` w obu plikach `.out.txt` self-testu; każdy czysty check drukuje `CASE PASS stub-case` | `GATE PASS`; `dotnet.jsonl` ma `"test":"Probe.Class.Test1","result":"PASS"`; `cases.jsonl` ma rekord `"runner":"selftest","check":"check-netflix-pause","edition":"5.1"` i `"runner":"check","check":"check-dpad-verdict","edition":"7","case":"stub-case","result":"PASS"` | Brak |
| `failed-test` (rozszerzony, verify 2) | teoria `Probe.Class.Breaks`: jeden wiersz `Passed`, jeden `Failed` | jak dziś (`failed: Probe.Breaks`, `passed=2 failed=1`); `dotnet.jsonl` ma rekord `"test":"Probe.Class.Breaks","result":"FAIL","rows":2` | Brak |
| `trx-no-testmethod` (nowy) | wynik z `testId`, którego nie ma w `TestDefinitions` | `FAIL dotnet-test`, powód z `has no TestMethod`; brak `inventory\dotnet.jsonl`; `GATE FAIL` | Krok `FAIL`, inne kroki biegną |
| `bad-case-line` (nowy) | `check-dpad-verdict [7]` drukuje `CASE OK stub-case`; `check-dpad-login-step [5.1]` drukuje `CASE PASS stub-case` dwa razy | `FAIL check-dpad-verdict [7]` (powód z `not a CASE line of the form`), `FAIL check-dpad-login-step [5.1]` (powód z `printed twice`), `CHECKS runs=14 failed=2`, `GATE FAIL` | jw. |
| `logdir-stale` (rozszerzony, verify 4) | stary folder z `inventory\dotnet.jsonl` z rekordem `Old.Stale` | nowy `inventory\dotnet.jsonl` istnieje i nie ma `Old.Stale` | Brak |

Test mapy z inwentarzem (przypadki `tools/test-coverage-map.ps1 -SelfTest`; „kopia” = mapa repozytorium i inwentarz wygenerowany z niezmienionej mapy, każda nazwa `PASS`, dla `selftest`/`check` w 5.1 i w 7):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `repo-copy` (dziś) | kopia, pełny inwentarz | `MAPTEST PASS` | Brak |
| `inventory-missing-test` | kopia; do `#2` dochodzi `selftest:check-release-package#no such case` | `FAIL check-release-package#2: ... is not in the inventory` | exit 1 |
| `inventory-skipped-case` | kopia; `sha256: CRLF` w edycji 7 ma `SKIP` | `FAIL check-release-package#2: ... did not pass` | exit 1 |
| `inventory-one-edition` | kopia; brak rekordu 7 dla `entries: no page/runtime.js` | `FAIL check-release-package#3: ... did not pass` | exit 1 |
| `inventory-failed-edition` | kopia; `entries: a backslash in a name` w 5.1 ma `FAIL` | `FAIL check-release-package#3: ... did not pass` | exit 1 |
| `inventory-runner-mismatch` | kopia; rekordy `sha256: two lines` mają `runner` = `check` | `FAIL check-release-package#2: ... is not in the inventory` | exit 1 |
| `no-inventory-vitest`, `no-inventory-vitest-edge`, `no-inventory-node` | kopia; do `#2` dochodzi `vitest:src/a.test.ts#a > b`, `vitest-edge:src/a.test.ts#a > b` albo `node:tools/a.test.mjs#a` | `FAIL check-release-package#2: no inventory for runner <runner> ...` | exit 1 |
| `inventory-bad-case-name` | kopia; do `#2` dochodzi `selftest:check-release-package` (bez `#`) | `FAIL check-release-package#2: ... is not <check>#<case>` | exit 1 |
| `inventory-dotnet-pass` | atrapa `check-fake` (6 kroków); `dotnet.jsonl` z `A.B.C` `PASS` | `MAPTEST PASS` | Brak |
| `inventory-dotnet-skipped` | jw.; `A.B.C` ma `SKIP` | `FAIL check-fake#1: ... did not pass` | exit 1 |
| `inventory-no-dotnet-file` | jw.; tylko `cases.jsonl` | `FAIL check-fake#1: no inventory for runner dotnet ...` | exit 1 |
| `inventory-name-case` | jw.; `dotnet.jsonl` ma `A.B.c` | `FAIL check-fake#1: ... is not in the inventory` | exit 1 |
| `inventory-bad-dotnet-name` | mapa z `dotnet:A.B.C(x: 1)` | `FAIL check-fake#1: ... is not dotnet:Namespace.Class.Method` | exit 1 |
| `inventory-check-runner` | mapa z `check:check-dpad-verdict#case-a`; rekordy `check` `PASS` w 5.1 i w 7 | `MAPTEST PASS` | Brak |
| `inventory-bad-line` | `cases.jsonl` z linią `not json` | `FAIL inventory: cases.jsonl line 1 ...` | exit 1 |
| `map-bom` (DW-425) | tekst mapy repozytorium zapisany z BOM UTF-8 | `FAIL map: the file has a BOM` | exit 1 |
| `map-non-ascii` (DW-425) | tekst mapy repozytorium, w którym `reason` pozycji `#4` ma znak `[char]0x00E9`, zapisany w UTF-8 bez BOM | `FAIL map: the file is not ASCII ...` | exit 1 |

Każdy przypadek bez własnego inwentarza dostaje inwentarz wygenerowany z mapy przed zmianą (`Change`): oba pliki zawsze, także puste; rekord `PASS` dla każdej nazwy pozycji `covered`, a dla `selftest`/`check` w `5.1` i w `7`. Dzisiejsze przypadki (np. `item-without-step`, `duplicate-id` z `dotnet:A.B.C`) mogą wtedy dostać dodatkową linię FAIL inwentarza, ale tylko w tym samym miejscu (`id`), którego oczekują.

</intent-contract>

## Code Map

- `tools/run-gates.ps1` -- `$stepTable` (122–131): wiersz `coverage-map` dostaje `-InventoryDir "{inventory}"`; `Get-GateSteps` (385–411) zamienia `{inventory}` na `<LogDir>\inventory` przy `Tool = 'shell'` (dziś `{tools}`, `{selftests}`, linia 400; funkcja dostaje folder jak `-SelfTestsDir`). `Get-TrxCounts` (214–238) czyta już każdy plik TRX: tu zbierać rekordy `dotnet` (mapa `UnitTest.id` → `TestMethod.className` + `.` + `name`, potem wyniki po `testId`); liczby `passed/failed/skipped` i `FailedNames` (z `testName`) bez zmian. `Invoke-GateStep` (443–510): po gałęzi `dotnet-test` zapis `dotnet.jsonl`; po gałęzi `selftests` rekordy z `<LogDir>\selftests\check-*-(5.1|7).out.txt` (pliki `node-test.*` pominąć; nazwy plików: `run-all-check-selftests.ps1:175`); dla każdego `$Step.Pure` (także `check-checks-module`, więc osobny `if`, nie `elseif`) rekordy z logu kroku. Krok czystego checku potrzebuje edycji: pole `Edition` w obiekcie z `Get-PureCheckSteps` (379). Powrót z `HostError` (449–453) nie pisze rekordów. Zaślepki: `Get-StubScript` (274–347): TRX (279–306) dostaje `testId` i `<TestDefinitions><UnitTest id=".."><TestMethod className="Probe.Class" name=".." /></UnitTest></TestDefinitions>` w każdym przypadku; `selftests` (316–325) i czyste checki (341–345) drukują linie `CASE`. Przypadki (672–719), sprawdzenia plików po biegu (787–794): dodać `FileHas` / `FileNot` (ścieżka i tekst). `New-LogDirSeed` stale (658–664). Nagłówek `.DESCRIPTION` (6–66). Test tekstu zabrania w skrypcie tekstu `check-<nazwa>.ps1` poza `run-all-check-selftests.ps1` (`RunGatesScriptTests`, 108–109): w komentarzach nie pisać nazw checków z `.ps1`.
- `tools/test-coverage-map.ps1` -- `param` (44–48): `-InventoryDir`. `Get-CoverageMapReport` (181–272): odczyt bajtów mapy przed `ReadAllText` (187) dla DW-425; reguła inwentarza po pętli pozycji. `$testNamePattern` (56) zostaje. `Invoke-SelfTest` (289–428): przypadki (307–367) i pętla (368–424); generator inwentarza z mapy przed `Change`; rodzaje `copy`, `text`, `fixture`. Nagłówek (2–42), zwłaszcza „Not checked yet” (19–20).
- `tools/check-release-package.ps1` -- `Assert-Case` w `Invoke-SelfTest` (314–318): ciało przez `Write-CaseResult` z jednym `-Ledger` (`HashSet[string]` z `StringComparer::Ordinal`), szczegół przy `FAIL` w `-Detail`; licznik `$script:caseNo`, `$failed` i linie `SELFTEST ...` (424–425) zostają. Moduł jest już importowany (62). `.DESCRIPTION` (30–34): zdanie o linii `CASE`. 27 nazw jest ASCII i unikalnych (bieg bazowy niżej); nazwy zostają.
- `tools/coverage-map.schema.md` -- zdanie o kodowaniu (5) bez „not checked yet”; sekcja „Tests” (35–45): forma `<id>` sprawdzana dla `dotnet`, `selftest`, `check`; wiersz `selftest` (42): nazwa tylko z linii `CASE`; nowa sekcja „Inventory” (pliki, pola, reguła zaliczenia, „no inventory for runner”).
- `tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs` -- `MinimumCases` (18) = 76; test mapy repozytorium (36–48) z inwentarzem w folderze tymczasowym, wygenerowanym w C# z `tools/coverage-map.json` (`System.Text.Json`); nowy test: mapa repozytorium bez `-InventoryDir` daje exit 1 i linie `no inventory for runner selftest`. Pomocnik `Run` (87–) przyjmuje argumenty.
- `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` -- test kroku `coverage-map` (56–72): wiersz ma `-InventoryDir "{inventory}"`; skrypt ma `Join-Path $LogDir 'inventory'` albo równoważne miejsce folderu.
- `tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs` -- `MinimumCases` (15) = 34 i komentarz (14).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-425: `status: done` i linia `Update ... Dev 3.5 ..., ran on ALDER` z commitem.
- Nie zmieniać: `tools/run-all-check-selftests.ps1` (pisze pliki `.out.txt`, czyta kody wyjścia), `tools/run-check-selftests.ps1`, `tools/MediaStation.Checks.psm1`, 7 czystych checków.

## Tasks & Acceptance

**Execution:**
- [x] `tools/check-release-package.ps1` -- `Assert-Case` przez `Write-CaseResult` z `-Ledger`; zdanie w `.DESCRIPTION` -- 16 nazw mapy pochodzi z linii `CASE` (Design Notes).
- [x] `tools/run-gates.ps1` -- rekordy `dotnet` w `Get-TrxCounts`; zapis `dotnet.jsonl` i `cases.jsonl` w `Invoke-GateStep`; walidacja linii `CASE` i powtórzeń; `{inventory}` i `-InventoryDir` w wierszu `coverage-map`; zaślepki i przypadki macierzy (`all-pass`, `failed-test`, `logdir-stale` rozszerzone; `trx-no-testmethod`, `bad-case-line` nowe); `.DESCRIPTION` -- AD-22, verify (1), (2), (4).
- [x] `tools/test-coverage-map.ps1` -- `-InventoryDir`; reguła inwentarza i formy nazw; DW-425; 18 nowych przypadków macierzy i generator inwentarza w self-teście; nagłówek -- verify (3), DW-425.
- [x] `tools/coverage-map.schema.md` -- kodowanie, „Tests”, „Inventory” -- spójność schematu z testem.
- [x] `tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs`, `RunGatesScriptTests.cs`, `RunGatesSelfTestTests.cs` -- jak w Code Map -- testy tekstu bramki dopasowane (opis ticketu).
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-425 zamknięty.

**Acceptance Criteria:**
- Given gałąź z tą zmianą, when bramka biegnie raz w pwsh ze świeżym `-Ref`, then exit 0, ostatnia linia `GATE PASS`, `DOTNET ... failed=0 skipped=0 desktopExcluded=110`, `CHECKS runs=14 failed=0 desktopExcluded=30`, `MAP covered=2 live-only=4 gap=0`; `<LogDir>\inventory\` ma tylko `dotnet.jsonl` i `cases.jsonl`; `dotnet.jsonl` ma tyle linii, ile jest różnych nazw `TestMethod` w TRX tego biegu, w tym linię z `"test":"MediaStation.Core.Tests.DesktopTraitGuardTests.` i `"result":"PASS"`; `cases.jsonl` ma 1296 linii (1242 `check` + 54 `selftest`), w tym rekord `selftest` / `check-release-package` / `sha256: a good file has no problems` z `PASS` w 5.1 i w 7.
- Given ten sam bieg, when porównać czasy z biegiem bazowym `3.4-dev-gate-2.log` (suma kroków 1023,7 s, `coverage-map` 0,7 s, `RunGatesSelfTestTests` 185,8 s w TRX), then krok `coverage-map` trwa najwyżej 10 s, a suma kroków rośnie najwyżej o ok. 60 s; wynik ponad to dev zapisuje w planie dla Epic Leada (nie jest to porażka ticketu).
- Given gałąź z tą zmianą, when `tools/test-coverage-map.ps1` biegnie na mapie repozytorium bez `-InventoryDir` (5.1 i pwsh), then exit 1, 16 linii `FAIL check-release-package#<2|3>: no inventory for runner selftest ...` i ostatnia linia `MAPTEST FAIL: 16 problems`.
- Given gałąź z tą zmianą, when `tools/check-release-package.ps1 -SelfTest` biegnie w 5.1 i w pwsh, then exit 0, 27 linii `CASE PASS`, żadnej linii zaczynającej się od `PASS ` ani `FAIL `, ostatnia linia `SELFTEST PASS: 27 cases`.
- Given gałąź z tą zmianą, when `run-gates.ps1 -SelfTest` i `test-coverage-map.ps1 -SelfTest` biegną w 5.1 i w pwsh, then odpowiednio `SELFTEST PASS (34 cases)` i `SELFTEST PASS: 76 cases`, każdy exit 0.
- Given gałąź z tą zmianą, when `dotnet test MediaStation.slnx --filter "Category!=Desktop"` biegnie, then exit 0, 0 failed, 0 skipped.

## Implementation Notes

Dev 3.5, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `b2c3ecf8b5c2114d7c3d16a109db43c9679c245b` (przodek HEAD, sprawdzone). Commity kodu: `ac412ca37627a5454fc31e676f58eaf0640e1a0a` (zmiana) i `2fa88a003286f3e15305d17761219afefb01eacf` (poprawki z przeglądu).

- `tools/check-release-package.ps1`: `Assert-Case` przechodzi na `Write-CaseResult` z jednym `-Ledger` (`HashSet[string]`, porządkowy); `.DESCRIPTION` ma zdanie o liniach `CASE`. Wynik: 27 linii `CASE PASS`, 0 linii `PASS ` i `FAIL `, `SELFTEST PASS: 27 cases` w 5.1 i w pwsh.
- `tools/run-gates.ps1`: `Get-TrxCounts` zbiera rekordy `dotnet` (mapa `UnitTest.id` na `className` + `.` + `name`, potem wyniki po `testId`; teoria to jeden rekord, `rows` = liczba wierszy) i problemy `has no TestMethod`. Nowe funkcje: `Get-CaseRecords` (linie `CASE`, kształt jak w `Write-CaseResult`, powtórzenie to problem), `Write-InventoryFile` (UTF-8 bez BOM, LF), `Join-Problems`. `Invoke-GateStep` zapisuje `dotnet.jsonl` w kroku `dotnet-test`, `cases.jsonl` w kroku `selftests` (także pusty) i dopisuje do niego z logu każdego czystego checku (osobny `if`, także `check-checks-module`). `Get-PureCheckSteps` ma pole `Edition`. Wiersz `coverage-map` ma `-InventoryDir "{inventory}"`; `Get-GateSteps` zamienia `{inventory}`. Zaślepki mają `testId`, `TestDefinitions` i linie `CASE`. Nowe przypadki: `trx-no-testmethod`, `bad-case-line`; rozszerzone: `all-pass`, `failed-test`, `skipped`, `not-runnable`, `pure-fail`, `logdir-stale`, `logdir-mutex`; nowe sprawdzenia plików `FileHas` i `FileNot`.
- `tools/test-coverage-map.ps1`: `-InventoryDir`; `Read-InventoryFile` (jeden odczyt, tablica JSON, numer złej linii), `Get-Inventory`, `Get-InventoryNameProblem` (reguła z Design Notes, porównania porządkowe), sprawdzenie bajtów mapy (DW-425), 18 nowych przypadków i generator `New-InventoryFromMap`. Ostrożność: `@($lista)` na `List[object]` z uporządkowanymi słownikami rzuca w PowerShell 7 „Argument types do not match”, więc pętla czyta listę bez `@()`.
- `tools/coverage-map.schema.md`: kodowanie, „Tests”, nowa sekcja „Inventory”.
- Testy xUnit: `CoverageMapTestScriptTests` (`MinimumCases` 76, test mapy z inwentarzem wygenerowanym w C#, nowy test bez `-InventoryDir`), `RunGatesScriptTests` (wiersz `coverage-map`), `RunGatesSelfTestTests` (`MinimumCases` 34).
- Liczba nazw w TRX: bieg bazowy `3.4-dev-2-gate` odczytany nową funkcją daje 3656 rekordów z 6077 wyników, 0 problemów, w 0,86 s; logi czystych checków dają 1242 rekordy, 0 problemów, 30 `SKIP` (zgodne z planem).
- Odchylenie od planu: brak. Verify (4) dowodzi przypadek `logdir-stale`, jak w decyzji (auto) planu.

## Plan Change Log

Brak zmian planu (bez pętli ad_plan).

## Review Triage Log

### 2026-12-04 — Review pass
- verdicts: 21 findings — high 0, medium 1, low 13, false 6, maybe-false 1
- findings:
  - `[false]` `[reject]` Blind Hunter: żaden test nie używa prawdziwego pliku TRX (kształt `TestMethod`) — bieg bazowy `3.4-dev-2-gate` odczytany nową funkcją daje 3656 nazw z 6077 wyników i 0 problemów; prawdziwy bieg `3.5-dev-2-gate` ma 3657 linii `dotnet.jsonl` i tyle samo różnych nazw `TestMethod` w TRX.
  - `[false]` `[reject]` Blind Hunter: `MapTestNames()` w C# nie filtruje po `status` — pole `tests` jest dozwolone tylko przy `covered`, więc dla poprawnej mapy zbiory są równe; zła mapa ma własną linię FAIL schematu.
  - `[low]` `[reject]` Blind Hunter: test mapy z inwentarzem zależy od zawartości mapy (nazwy `vitest`, `vitest-edge`, `node` z biletu 3.6) — bramka też byłaby wtedy czerwona z „no inventory for runner”; 3.6 rozszerza `WriteInventoryOfTheMap` razem z plikami runnerów (w `Open` raportu).
  - `[low]` `[patch]` Blind Hunter, Edge Case Hunter, Verification Gap, Intent Alignment: wzór `$dotnetIdPattern` wyklucza tylko nawiasy okrągłe, a dokumentacja mówi „no bracket” — wzór wyklucza teraz też `[` i `]`; przypadek `inventory-bad-dotnet-name` ma drugą nazwę `dotnet:A.B.C[0]` i sprawdza obie linie (commit `2fa88a0`).
  - `[low]` `[patch]` Blind Hunter: nowe ścieżki bramki bez self-testu — gałąź `CASE SKIP` (pole `reason`), gałąź `CASE FAIL`, zła linia w pliku `.out.txt` kroku `selftests` i werdykt `SKIP` rekordu `dotnet`: zaślepki drukują teraz `CASE SKIP ...: -NoDesktop` (check-checks-module), `CASE FAIL` (pure-fail) i złą linię w edycji 7 pliku self-testu (bad-case-line); przypadki `skipped` i `not-runnable` czytają `dotnet.jsonl`. Błąd zapisu pliku i częściowy zestaw TRX zostają bez przypadku (niski koszt, mało prawdopodobne; poprawka dodałaby przełącznik do zaślepek).
  - `[false]` `[reject]` Blind Hunter: powód `SKIP` z dwukropkiem psuje krok — `Write-CaseResult` też odrzuca dwukropek w powodzie (moduł, `Get-CaseFieldProblems`), więc wzory są zgodne.
  - `[low]` `[reject]` Blind Hunter: przypadki `inventory-*` są związane z nazwami prawdziwej mapy — po zmianie nazwy `InvChange` nic nie robi i przypadek pada głośno (exit 0 zamiast 1), więc zmiana jest widoczna.
  - `[false]` `[reject]` Blind Hunter: `-Append` może utworzyć `cases.jsonl`, gdy krok `selftests` nie biegł — krok `selftests` biegnie zawsze przed czystymi checkami (tabela kroków) i zawsze tworzy plik w swojej gałęzi.
  - `[low]` `[reject]` Blind Hunter: zły `-InventoryDir` daje ten sam komunikat co brak flagi — komunikat nazywa flagę i mówi, co zrobić; osobna linia dodałaby gałąź bez realnej szkody.
  - `[low]` `[reject]` Blind Hunter: komunikat „is not in the inventory” bez wskazówki (test Desktop, `Write-CaseResult`) — schemat (sekcja „Inventory”) opisuje te przypadki; dłuższy komunikat nic nie naprawia.
  - `[low]` `[reject]` Blind Hunter: `Test-InventoryRecord` nie sprawdza `rows` i `reason` — czytnik jest zamierzenie tolerancyjny na dodatkowe pola (komentarz w kodzie); piszący jest bramka, nie osoba.
  - `[false]` `[reject]` Blind Hunter: brak DW-425, testu `check-release-package` i sprawdzenia innych odbiorców starych linii `PASS` — DW-425 zamyka ten bilet (wpis w `deferred-work.md`); inni odbiorcy (`run-all-check-selftests.ps1`) czytają tylko kody wyjścia i pliki `check-netflix-pause`; self-test `check-release-package` ma polecenie w `## Verification`.
  - `[low]` `[patch]` Blind Hunter: drobne — podwójna spacja w komentarzu „starts with CASE  but” poprawiona; zdanie o plikach `node --test` w schemacie i nazwa testu xUnit zostają (opisy, bez szkody).
  - `[low]` `[patch]` Edge Case Hunter: wzór `$dotnetIdPattern` bez nawiasów kwadratowych — ten sam korzeń co wiersz o wzorze wyżej, poprawione razem.
  - `[low]` `[reject]` Edge Case Hunter: plik inwentarza z BOM jest czytany po cichu — pisze go tylko bramka, bez BOM; nie ma ścieżki, którą BOM mógłby tam trafić.
  - `[low]` `[reject]` Edge Case Hunter: wynik bez `testId` i `UnitTest` bez `id` czytają się jako `''` i pasują do siebie — prawdziwe TRX zawsze mają oba atrybuty (0 problemów w 6077 wynikach); guard dodałby gałąź.
  - `[medium]` `[patch]` Verification Gap: werdykt `SKIP` rekordu `dotnet` nie jest sprawdzony — mutacja „NotExecuted liczy się jako Passed” przechodziła; przypadki `skipped` i `not-runnable` mają `FileHas` na `"test":"Probe.Class.Test3","result":"SKIP","rows":1` (commit `2fa88a0`).
  - `[low]` `[patch]` Verification Gap: gałąź `CASE SKIP <case>: <reason>` bez testu po stronie bramki — przypadek `all-pass` ma `FileHas` na rekord `SKIP` z `"reason":"-NoDesktop"` (zaślepka `check-checks-module`).
  - `[low]` `[patch]` Verification Gap, inne: wzór `dotnet` a „no bracket” — ten sam korzeń co wiersz o wzorze wyżej.
  - `[maybe-false]` `[reject]` Intent Alignment: powierzchnia prawdziwego biegu bramki nie jest sprawdzana przez testy w diffie — rozstrzyga ją prawdziwy bieg `3.5-dev-2` (AC 1: `GATE PASS`, 3657 i 1296 linii) i odczyt prawdziwego TRX; jeśli nie, byłoby `medium`, ale dowód istnieje (`## Verification`).
  - `[false]` `[reject]` Intent Alignment: inwentarz self-testu mapy pochodzi z mapy, więc nie spotyka prawdziwego inwentarza bramki — tak każe intencja („inwentarz wygenerowany z niezmienionej mapy”); spotkanie dzieje się w prawdziwym biegu bramki, gdzie krok `coverage-map` czyta prawdziwe pliki.

## Design Notes

**Rekordy** (klucze w tej kolejności, `ConvertTo-Json -Compress`):

```json
{"runner":"dotnet","test":"MediaStation.Core.Tests.DesktopTraitGuardTests.X","result":"PASS","rows":1}
{"runner":"selftest","check":"check-release-package","edition":"5.1","case":"sha256: CRLF","result":"PASS"}
{"runner":"check","check":"check-checks-module","edition":"7","case":"save-evidence-window","result":"SKIP","reason":"-NoDesktop"}
```

Test mapy sprawdza w inwentarzu tylko nazwy z `tests` pozycji `covered`, które przeszły dzisiejszy wzór `<runner>:<id>` (zła nazwa ma już swoją linię FAIL); jedna linia FAIL na nazwę. `dotnet:<id>` zaliczony, gdy każdy rekord `dotnet` z `test` = `<id>` ma `PASS` i jest co najmniej jeden; `selftest:` i `check:` `<check>#<przypadek>` (podział na pierwszym `#`) zaliczony, gdy rekordy z tym `runner`, `check`, `case` mają `PASS` w `5.1` i w `7` i żaden nie ma innego wyniku. Plik runnera: `dotnet` → `dotnet.jsonl`; `selftest`, `check` → `cases.jsonl`; `vitest`, `vitest-edge`, `node` → brak (3.6). Brak pliku (także bez `-InventoryDir`) daje `no inventory for runner <runner>` dla każdej nazwy tego runnera. Forma: `dotnet:` bez białego znaku i nawiasu, co najmniej dwie kropki; `selftest:`/`check:` to `check-[a-z0-9-]+#<niepusty przypadek>`. Plik czytać raz (np. linie złączone w tablicę JSON); przy błędzie wskazać numer złej linii (`FAIL inventory: <plik> line <n> ...`).

**Decyzje (2026-12-04 (auto), Plan 3.5, ran on ALDER):**
- Inwentarz piszą kroki, które mają pliki (`dotnet-test`, `selftests`, czyste checki), a nie nowy krok. Powód: AD-20 każe dodawać kroki jako wiersze tabeli, a nowy krok to decyzja Epic Leada; parsowanie idzie przy plikach, a 3.6 liczy pominięcia z tych samych rekordów.
- `cases.jsonl` powstaje w kroku `selftests` także pusty; czyste checki dopisują. Brak pliku znaczy: krok nie biegł.
- Pole `reason` przy `SKIP` ponad listę pól AD-22: 3.6 dopuszcza tylko powody `-NoDesktop` i `deferred DW-409`, więc potrzebuje powodu w rekordzie.
- Zła albo powtórzona linia `CASE` i wynik TRX bez `TestMethod` to `FAIL` kroku: strażnik, który nic nie znajduje, pada (jak `NODESKTOP`, `MAP`). Bez `dotnet.jsonl` przy złym TRX test mapy daje „no inventory for runner dotnet”.
- Test mapy bez `-InventoryDir` nie pomija reguły: każda nazwa daje FAIL. Osoba uruchamia go z `-InventoryDir <LogDir>\inventory` biegu bramki.
- Self-test `check-release-package` przechodzi na `Write-CaseResult` tutaj, choć AD-22 i Notes kładą migrację żywych checków w 3.7–3.19: żaden z tych ticketów nie ma `check-release-package` (tracer 3.2), a bez tego 16 nazw mapy nie ma rekordów i bramka jest czerwona.
- DW-425 (kodowanie mapy) wchodzi tu, jak chce brief: BOM i bajt powyżej 0x7F to `FAIL map`; reszta mapy jest sprawdzana dalej.
- Verify (4) („dwa biegi z rzędu”) dowodzi przypadek `logdir-stale` (bieg prawdziwego skryptu na krokach zastępczych ze starym `dotnet.jsonl`), a nie dwa pełne biegi bramki (ok. 17 min każdy; brief ogranicza biegi bramki). Scalenie Epic Leada to drugi pełny bieg.

**Liczby bazowe** (ran on ALDER, `b2c3ecf`): `check-release-package -SelfTest` 5.1 i pwsh: exit 0, 27 linii `PASS`, 27 unikalnych, 0 `FAIL`; 16 z 16 nazw mapy jest w wyjściu (`%TEMP%\mediastation-briefs\3.5-plan-before-check-release-package-<51|7>.log`). Logi czystych checków z `3.4-dev-2-gate`: 621 linii `CASE` na edycję, wszystkie w kształcie i ASCII; pliki `.out.txt` self-testów: 0 linii `CASE`. TRX tego biegu: 6077 wyników, 6077 `UnitTest`, 3656 nazw `TestMethod`, 0 klas zagnieżdżonych, odczyt ok. 1 s w pwsh.

## Verification

**Commands:** (każde z kodem wyjścia i commitem w planie; logi w `%TEMP%\mediastation-briefs\`)
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-release-package.ps1 -SelfTest` i to samo w `pwsh` -- expected: AC 4.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/test-coverage-map.ps1 -SelfTest` i to samo w `pwsh` -- expected: `SELFTEST PASS: 76 cases`.
- `pwsh -NoProfile -File tools/test-coverage-map.ps1` (bez `-InventoryDir`) i to samo w 5.1 -- expected: AC 3.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` i `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` -- expected: `SELFTEST PASS (34 cases)`.
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- expected: exit 0, 0 failed, 0 skipped; całe wyjście do `%TEMP%\mediastation-briefs\3.5-dev-test-<k>.log`; ścieżkę i każdy czerwony test zapisać w planie. Jeden bieg na stan kodu.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.5-dev *> $env:TEMP\mediastation-briefs\3.5-dev-gate.log` -- raz, po ostatnim commicie kodu; świeży `-Ref` (folder `<ref>-gate` nie istnieje przed biegiem, DW-421) -- expected: AC 1. `FAIL gate-mutex` to could-not-run: powtórzyć raz z nowym `-Ref`.
- Po biegu bramki, w pwsh: `$i = "$env:TEMP\mediastation-briefs\3.5-dev-gate\inventory"; Get-ChildItem $i -Name; (Get-Content "$i\dotnet.jsonl").Count; Select-String "$i\dotnet.jsonl" -SimpleMatch '"test":"MediaStation.Core.Tests.DesktopTraitGuardTests.' | Select-Object -First 1; (Get-Content "$i\cases.jsonl").Count; Select-String "$i\cases.jsonl" -SimpleMatch '"case":"sha256: a good file has no problems"'` -- expected: dwa pliki; liczba linii `dotnet.jsonl` = liczba różnych nazw `TestMethod` w `trx\` tego biegu; linia `DesktopTraitGuardTests` z `"result":"PASS"`; 1296; dwie linie (`"edition":"5.1"` i `"edition":"7"`, obie `"result":"PASS"`). Czasy kroków z logu porównać z AC 2.

**Live (not-applicable: live checks off):**
- Żaden punkt ticketu nie wymaga aplikacji, okna ani żywego checku: `not-applicable`, powód `live checks off`. Etap weryfikacji też wyłączony.

**Record of the runs (plan stage, ran on ALDER, B760 Pro RS/D4, na `b2c3ecf8b5c2114d7c3d16a109db43c9679c245b`):** tylko `tools/check-release-package.ps1 -SelfTest` w 5.1 i w pwsh (`<host> -NoProfile -NonInteractive -ExecutionPolicy Bypass -File tools/check-release-package.ps1 -SelfTest`), oba exit 0, `SELFTEST PASS: 27 cases`. Etap planu nie uruchomił `dotnet test`, `npm test` ani bramki, więc brak plików `3.5-plan-test-<k>.log`; czasy bazowe bramki pochodzą z `3.4-dev-gate-2.log` (commit `2f6a16f`, ten sam kod narzędzi co baza).

**Record of the runs (dev stage, ran on ALDER, B760 Pro RS/D4, Windows 11 Home; baza `b2c3ecf8b5c2114d7c3d16a109db43c9679c245b`; commity kodu `ac412ca37627a5454fc31e676f58eaf0640e1a0a` i `2fa88a003286f3e15305d17761219afefb01eacf`):** logi w `%TEMP%\mediastation-briefs\`.

| Polecenie (jak uruchomione) | Commit | Exit | Wynik |
|---|---|---|---|
| `powershell -NoProfile -NonInteractive -ExecutionPolicy Bypass -File tools/check-release-package.ps1 -SelfTest` i to samo w `pwsh` (`3.5-dev-final-crp-51.log`, `-crp-7.log`) | `2fa88a0` | 0, 0 | `SELFTEST PASS: 27 cases`, 27 linii `CASE PASS`, 0 linii `PASS ` i `FAIL ` (AC 4) |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/test-coverage-map.ps1 -SelfTest` i `pwsh -NoProfile -File ...` (`3.5-dev-final-tcm-st-51.log`, `-tcm-st-7.log`) | `2fa88a0` | 0, 0 | `SELFTEST PASS: 76 cases` (AC 5) |
| `tools/test-coverage-map.ps1` bez `-InventoryDir` w 5.1 i w pwsh (`3.5-dev-final-tcm-noinv-51.log`, `-noinv-7.log`) | `2fa88a0` | 1, 1 | 16 linii `FAIL check-release-package#<2\|3>: no inventory for runner selftest ...`, `MAP covered=2 live-only=4 gap=0`, `MAPTEST FAIL: 16 problems` (AC 3) |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` i `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` (`3.5-dev-rg-selftest-51-b.log`, `-7-b.log`; wcześniejsze bieg `-a` na `ac412ca`, też 0) | `2fa88a0` | 0, 0 | `SELFTEST PASS (34 cases)` (AC 5) |
| `dotnet test MediaStation.slnx --filter "Category!=Desktop"` (`3.5-dev-test-1.log`) | `ac412ca` | 0 | total 6079, failed 0, skipped 0; czerwonych testów brak |
| `dotnet test MediaStation.slnx --filter "Category!=Desktop"` (`3.5-dev-test-2.log`, po poprawkach z przeglądu) | `2fa88a0` | 0 | total 6079, failed 0, skipped 0; czerwonych testów brak (AC 6) |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.5-dev-2` (`3.5-dev-2-gate.log`; folder `3.5-dev-gate` istniał po biegu, który zatrzymałem w kroku `selftests` po poprawkach z przeglądu, więc nowy `-Ref`, DW-421) | `2fa88a0` | 0 | `GATE PASS`; `DOTNET passed=6079 failed=0 skipped=0 desktopExcluded=110`; `CHECKS runs=14 failed=0 desktopExcluded=30`; `MAP covered=2 live-only=4 gap=0` (AC 1) |

Inwentarz biegu `3.5-dev-2-gate\inventory`: tylko `cases.jsonl` i `dotnet.jsonl`; `dotnet.jsonl` ma 3657 linii (3657 różnych nazw `TestMethod` w TRX), wszystkie `PASS`, a linia `MediaStation.Core.Tests.DesktopTraitGuardTests.Every_app_test_class_whose_file_uses_a_desktop_api_has_the_Desktop_trait` ma `"result":"PASS"`; `cases.jsonl` ma 1296 linii (1242 `check`, 54 `selftest`; 30 `SKIP` z powodem `-NoDesktop`, 0 `FAIL`), bez BOM, a przypadek `sha256: a good file has no problems` ma `PASS` w `"edition":"5.1"` i w `"edition":"7"`. Polecenie sprawdzające z `## Verification` ma błąd: `Select-String "<plik>" -SimpleMatch '<tekst>'` bierze plik za wzorzec, więc użyłem `-Path` i `-Pattern`.

Czasy (AC 2, bieg bazowy `3.4-dev-gate-2.log`: suma 1023,7 s, `coverage-map` 0,7 s, `RunGatesSelfTestTests` 185,8 s): suma kroków 1040,9 s (+17,2 s), `coverage-map` 2,1 s, `RunGatesSelfTestTests` 198,8 s w TRX (+13,0 s). Granice (suma +60 s, `coverage-map` do 10 s) dotrzymane; nic dla Epic Leada.

Matrix Test Audit: każdy wiersz macierzy bramki (`all-pass`, `failed-test`, `trx-no-testmethod`, `bad-case-line`, `logdir-stale`) i każdy wiersz macierzy testu mapy (`repo-copy` i 18 nowych) ma przypadek w `-SelfTest`, który biegł i przeszedł w obu edycjach (tabela wyżej); `RunGatesSelfTestTests` i `CoverageMapTestScriptTests` biegły w `dotnet test` i w kroku `dotnet-test` bramki.

Pierwszy bieg bramki na `ac412ca` (`3.5-dev-gate.log`) zatrzymałem w kroku `selftests`, bo przegląd zmienił kod (`2fa88a0`); plan mówi o jednym biegu po ostatnim commicie kodu. Jego inwentarz miał już 3657 rekordów `dotnet`.

**Live (not-applicable: live checks off):** bez zmian (żaden punkt ticketu nie wymaga aplikacji, okna ani żywego checku).

## Auto Run Result

Status: ready-for-dev. Etap planu (bmad-build-auto, `3.5 full`, `Halt after planning.`), ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `b2c3ecf8b5c2114d7c3d16a109db43c9679c245b` (przodek HEAD). Plan przeszedł bramkę READY FOR DEVELOPMENT za pierwszym razem (przed nią: poprawka liczby przypadków self-testu mapy z 75 na 76 i jawna reguła generatora inwentarza w self-teście). Bez zmian kodu, bez `dotnet test`, bez bramki; tylko 2 biegi bazowe `check-release-package -SelfTest` (oba exit 0, 27 przypadków).

**Decyzje (auto):** inwentarz piszą kroki z plikami (`dotnet-test`, `selftests`, czyste checki), bez nowego kroku i bez nowej linii raportu; rekord `SKIP` ma pole `reason` (dla 3.6); zła albo powtórzona linia `CASE` i wynik TRX bez `TestMethod` to `FAIL` kroku; test mapy bez `-InventoryDir` daje FAIL dla każdej nazwy; self-test `check-release-package` przechodzi na `Write-CaseResult` w tym tickecie (żaden z 3.7–3.19 go nie ma, a bez tego bramka jest czerwona); DW-425 zamyka ten ticket; verify (4) dowodzi przypadek `logdir-stale`, nie dwa pełne biegi bramki. Szczegóły: `## Design Notes`.

### Etap dev

Status: built. Etap dev (bmad-build-auto, `3.5 full`), ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `b2c3ecf8b5c2114d7c3d16a109db43c9679c245b`. Commity kodu: `ac412ca37627a5454fc31e676f58eaf0640e1a0a` (zmiana), `2fa88a003286f3e15305d17761219afefb01eacf` (poprawki z przeglądu).

**Zmiana:** bramka zapisuje inwentarz w `<LogDir>\inventory\` (`dotnet.jsonl` z TRX w kroku `dotnet-test`, `cases.jsonl` z linii `CASE` w kroku `selftests` i w krokach czystych checków), a test mapy z `-InventoryDir` sprawdza, że każda nazwa z `tests` pozycji `covered` jest w inwentarzu jako wykonana i zaliczona; DW-425 (BOM i znak spoza ASCII w mapie) zamknięty; self-test `check-release-package` używa `Write-CaseResult`.

**Pliki:**
- `tools/run-gates.ps1` — rekordy `dotnet` i `cases`, zapis plików inwentarza, `{inventory}` w wierszu `coverage-map`, zaślepki i przypadki (34).
- `tools/test-coverage-map.ps1` — `-InventoryDir`, reguła inwentarza, kodowanie mapy, 18 nowych przypadków (76).
- `tools/check-release-package.ps1` — `Assert-Case` przez `Write-CaseResult` z `-Ledger`.
- `tools/coverage-map.schema.md` — kodowanie, „Tests”, sekcja „Inventory”.
- `tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs`, `RunGatesScriptTests.cs`, `RunGatesSelfTestTests.cs` — liczby przypadków (76 i 34), test mapy z inwentarzem, test bez `-InventoryDir`, wiersz `coverage-map`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` — DW-425 `status: done`.

**Przegląd (thorough, 4 soczewki, `## Review Triage Log`):** 21 wyników — high 0, medium 1, low 13, false 6, maybe-false 1. Poprawki (patch): wzór nazwy `dotnet` bez nawiasów kwadratowych (3 soczewki), werdykt `SKIP` rekordu `dotnet` w self-teście (medium), gałąź `CASE SKIP` z `reason`, gałąź `CASE FAIL`, zła linia w pliku self-testu, podwójna spacja w komentarzu. Odroczone (defer): brak. Odrzucone: 14 wyników (6 `false`, 1 `maybe-false` rozstrzygnięty prawdziwym biegiem bramki, 7 `low` z powodem w wierszu logu). Nowe wpisy `DW-NEW-3.5-<k>`: brak.

**Zalecenie przeglądu uzupełniającego:** `followup_review_recommended: false` (jeden patch `medium`, bez `high`).

**Weryfikacja:** tabela „Record of the runs (dev stage)” w `## Verification`: self-testy w 5.1 i pwsh, `dotnet test` (6079, 0 failed, 0 skipped), bramka `GATE PASS`, inwentarz 3657 i 1296 linii, czasy w granicach.

**Ryzyka resztkowe:** (1) bilet 3.6 dodaje nazwy `vitest`, `vitest-edge`, `node` do mapy tylko razem z ich plikami inwentarza i z rozszerzeniem `WriteInventoryOfTheMap` w `CoverageMapTestScriptTests` (test mapy z inwentarzem) — inaczej test i bramka będą czerwone; (2) polecenie sprawdzające inwentarz w `## Verification` ma błąd składni `Select-String` (poprawka w rekordzie biegów); (3) nazwa przypadku z `: ` w linii `CASE SKIP` dzieli się na ostatnim `: `, więc powód nie może mieć dwukropka (tak samo w `Write-CaseResult`).
