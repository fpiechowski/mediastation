---
title: 'Kroki i mapa: check-browserhost-e2e i -adopt'
type: feature
ticket: 9
created: '2026-12-04'
status: ready-for-dev
baseline_revision: '58fb15cd79cda66e505aca28135e86f87f4319d8'
route: full
route_source: pinned
risk: medium
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context: ['{project-root}/tools/coverage-map.schema.md']
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** Dwa żywe checki browserhosta (`check-browserhost-e2e`, `check-browserhost-adopt`) nie deklarują `$Steps` i nie drukują linii `STEP`. Ich self-testy drukują stare formaty (`PASS <przypadek>` w `adopt`, `ok  mutation ...` i wiersze bez prefiksu w `e2e`), więc bramka nie ma ich przypadków w inwentarzu, a mapa nie ma pozycji ich kroków (AD-22, R1).

**Approach:** Każdy check dostaje literał `$Steps` z krokami, które dziś nazywa, i jedną linię `STEP` na krok przez `Write-StepResult`, wzorem 3.7 i 3.8. Oba self-testy przechodzą na `Write-CaseResult` i dostają przypadki `steps: ...`. `e2e` nie pokazuje linii `STEP` swoich dzieci na początku linii. `tools/coverage-map.json` dostaje 17 pozycji.

## Boundaries & Constraints

**Always:**
- Kod, komentarze i wyjście po angielsku, ASD-STE100, tylko ASCII w `.ps1` i w mapie, końce linii CRLF jak dziś. Każdy zmieniony skrypt działa w Windows PowerShell 5.1 i w pwsh 7.
- Kroki (decyzja w Design Notes), literał raz, na najwyższym poziomie, zaraz po `Import-Module`:
  - `check-browserhost-adopt`: `$Steps = @('1', '2', '3', '4', '5', '6', '7', '8', '9', '10')`;
  - `check-browserhost-e2e`: `$Steps = @('tracer', 'reconnect', 'errors', 'adopt', 'restart', 'requirements', 'isolation')`.
- Każdy krok ma w checku jawne wywołanie `Write-StepResult -Id '<krok>' ...` ze stałym tekstem `-Id` (strażnik AST z 3.22 i polecenie AST z `## Verification`).
- `adopt`, wzorem 3.8: `$stepLedger`, `$currentStep`, `Write-MissingSteps` i jedna `Stop-CouldNotRun` (`-Reason`, `-StepReason`; blok funkcji ma własną instrukcję `exit 2`, reguła `stop-functions`). Każde z 7 wyjść `could not run` (linie 943, 945, 952, 955, 961, 962, 964) idzie przez nią; zajęty `foreground.lock` (955) z `-StepReason 'lock'`. Wynik kroków 1–9: `FAIL`, gdy w czasie kroku `$problems` urosło, inaczej `PASS`. Krok `10` to blok `finally` (sprzątanie, izolacja, zaufanie, `dw-204` w logu): jego wynik liczy `$problems` od pierwszej instrukcji `finally`. Po `finally`: najpierw `Write-MissingSteps -InProgress $currentStep -Except '10'` (krok w toku `FAIL`, reszta `COULD-NOT-RUN`), potem linia kroku `10`. Wywołanie kroku `9` stoi po rekordzie `summary` (ostatnia instrukcja `try`).
- `e2e`: jedna czysta funkcja `Write-SuiteSteps` (przed `if ($SelfTest)`) wypisuje wszystkie 7 linii z faktów biegu (preflight, wybrane fazy, rekordy faz, wiersze, izolacja, ledger z parametru). Reguła wyniku:
  - preflight nieudany: każdy krok `COULD-NOT-RUN`;
  - faza niewybrana (`-Phases`): `NOT-APPLICABLE` bez powodu; faza z rekordem: `PASS` przy `verdict = pass`, inaczej `FAIL`; pierwsza wybrana faza bez rekordu (bieg przerwany): `FAIL`; każda następna bez rekordu: `COULD-NOT-RUN`;
  - `requirements`: `COULD-NOT-RUN`, gdy wybrana faza nie ma rekordu; `FAIL`, gdy wiersz ma `fail`; inaczej `PASS`;
  - `isolation`: `PASS` przy `$isolationOk`, inaczej `FAIL`.
  Bieg woła ją raz, po `Write-Jsonl` raportu (731), przed `Write-Host ''` (733).
- `e2e`: `Write-NewOutput` przechodzi przed `if ($SelfTest)` i dostaje przełącznik `-Flush`. Bez niego pokazuje tylko pełne linie (do ostatniego bajtu LF) i zwraca pozycję za tym LF; z nim pokazuje resztę. Każda pokazana linia, która zaczyna się od `STEP `, dostaje dwie spacje z przodu. Wywołanie po końcu dziecka (556) ma `-Flush`. `output.txt` fazy i odczyt linii `FAIL (` zostają bez zmian (czytają plik, nie echo).
- Nazwy przypadków: `adopt` zostawia dzisiejsze 82 nazwy `Assert-Case`. `e2e` dostaje nazwy z I/O Matrix. Linia przypadku ma formę `CASE PASS|FAIL <przypadek>`, a szczegół porażki idzie do `-Detail`. Jeden ledger przypadków na bieg.
- Nowy wpis w `deferred-work.md` bez numeru: `DW-NEW-3.9-<k>` (k od 1), w nagłówku i w każdym cytowaniu.

**Never:**
- Bez zmiany tego, co krok robi i sprawdza: te same działania na aplikacji, Edge i interceptorze, te same problemy, te same kody wyjścia (`adopt` 0, 1, 2; `e2e` 0, 1), te same linie `VERDICT could not run: ...`, `FAIL (<n> problems)` z `  - <problem>`, `PASS: ...`, `Evidence:`, ten sam raport `report.jsonl` i to samo podsumowanie `e2e` (fazy, wiersze, izolacja, linia werdyktu).
- Bez zmiany nazw `$steps` w skrypcie wiersza `R-restart` w `e2e` (270–280: zakres bloku `&`, nie `$Steps`). Bez nowego kroku bramki, nowego testu xUnit, zmiany `tools/run-gates.ps1`, `tools/MediaStation.Checks.psm1`, `tools/coverage-map.schema.md`, `tools/check-checks-module.ps1`, `tools/test-coverage-map.ps1`, innych checków, `AGENTS.md` i architektury.
- Bez szwu `-Io` (DW-431), bez zamykania DW-429, DW-430, DW-431, bez lintu na zagnieżdżone `$steps` (3.22), bez stałego testu could-not-run dla `action`/`reload`.
- Bez pozycji `covered` (Design Notes).
- Bez pól `tracker_id`/`remote` i narzędzi trackera.
- Bez żywego checku, aplikacji, Edge z oknem i niczego na Netflix: live checks off.

## I/O & Edge-Case Matrix

Self-test `adopt` (`-SelfTest`, w 5.1 i w pwsh):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| 82 dzisiejsze przypadki | sztuczne wpisy logu, przytrzymania i ramki (jak dziś) | po jednej linii `CASE PASS <nazwa>`, nazwy jak dziś (`step 8: a clean run`, ..., `step 9: 9d a hold of the Renew is missing`) | przypadek czerwony: `CASE FAIL <nazwa>` ze szczegółem, `FAILED: <n> case(s)`, exit 1 |
| `no MediaStation.exe` | dziecko tej edycji: `-MediaStation <tmp>\missing.exe -EvidenceDir <tmp>\evidence`, `LOCALAPPDATA` = folder tymczasowy | `CASE PASS no MediaStation.exe`: exit 2 i dokładnie jedna linia `VERDICT could not run: MediaStation.exe not found` | inny kod albo inna liczba linii: `CASE FAIL` z wyjściem dziecka w szczególe |
| `steps: no MediaStation.exe` | wyjście tego samego biegu dziecka | `CASE PASS`: linie `STEP` to dokładnie `STEP 1 COULD-NOT-RUN` ... `STEP 10 COULD-NOT-RUN`, w kolejności `$Steps`, wszystkie przed linią `VERDICT` | brakująca, podwójna, inna albo późniejsza linia: `CASE FAIL` |

Self-test `e2e` (`-SelfTest`, w 5.1 i w pwsh; fixture jak dziś):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `full fixture: <wiersz>` (11) | pełny fixture | `CASE PASS full fixture: R-start` ... `R-no-sw-hide` | wiersz nie `pass`: `CASE FAIL` z `verdict` i `detail` |
| `every row has a removal mutation` | lista `$mutations` | `CASE PASS` | wiersz bez mutacji usunięcia: `CASE FAIL` z listą |
| `mutation <wiersz> (<kind>: <nazwa>)` (25) | każda mutacja jak dziś | `CASE PASS`, gdy pada dokładnie jej wiersz | mutacja nic nie zmienia albo pada inny zbiór: `CASE FAIL` ze zbiorem i `detail` |
| `subset tracer,errors` | wybór `tracer`, `errors` | `CASE PASS`: pominięte wiersze jak dziś, żaden `fail`, werdykt `partial` | `CASE FAIL` z różnicą |
| `verdict: <nazwa>` (5) | przypadki `Get-Verdict` jak dziś | `CASE PASS verdict: all pass` ... `verdict: skip and fail` | `CASE FAIL` z wynikiem i oczekiwanym |
| `log window cut` | jak dziś | `CASE PASS` (`b,c`) | `CASE FAIL` z wynikiem |
| `steps: every phase passes` | preflight dobry, 5 rekordów `pass`, wiersze pełnego fixture, izolacja dobra | dokładnie `STEP tracer PASS`, `reconnect PASS`, `errors PASS`, `adopt PASS`, `restart PASS`, `requirements PASS`, `isolation PASS`, w tej kolejności; `Get-StepLineProblems` bez problemów | każda inna lista linii: `CASE FAIL` z listą i oczekiwaną |
| `steps: preflight failed` | preflight nieudany, brak rekordów i wierszy | 7 × `STEP <id> COULD-NOT-RUN` | jw. |
| `steps: a phase fails` | rekord `errors` z `fail`, reszta `pass` | `STEP errors FAIL`, reszta `PASS` | jw. |
| `steps: phases not selected` | wybór `tracer`, `errors`, ich 2 rekordy `pass`, wiersze podzbioru | `tracer PASS`, `reconnect NOT-APPLICABLE`, `errors PASS`, `adopt NOT-APPLICABLE`, `restart NOT-APPLICABLE`, `requirements PASS`, `isolation PASS` | jw. |
| `steps: run aborted in errors` | wszystkie wybrane, rekordy tylko `tracer`, `reconnect` (`pass`) | `tracer PASS`, `reconnect PASS`, `errors FAIL`, `adopt COULD-NOT-RUN`, `restart COULD-NOT-RUN`, `requirements COULD-NOT-RUN`, `isolation PASS` | jw. |
| `steps: a row fails` | 5 rekordów `pass`, jeden wiersz `fail` | `requirements FAIL`, reszta `PASS` | jw. |
| `steps: isolation broken` | 5 rekordów `pass`, izolacja zła | `isolation FAIL`, reszta `PASS` | jw. |
| `echo: a STEP line of a child is indented` | plik tymczasowy: `x`, `STEP 1 PASS`, `ST` (pierwsze wywołanie), dopisane `EP 2 PASS`, `y` bez LF (drugie), potem `-Flush` | sklejone echo: `x`, `  STEP 1 PASS`, `  STEP 2 PASS`, `y`; żadna linia nie zaczyna się od `STEP ` | `CASE FAIL` z echem |

Razem: `adopt` 84, `e2e` 52 linie `CASE` na edycję.

Żywy bieg (tylko kontrakt, `not-applicable`: live checks off): `adopt` daje po jednej linii `STEP` na krok przed `Evidence:` i werdyktem; `run aborted` w kroku k daje `STEP k FAIL`, `COULD-NOT-RUN` dla dalszych do `9` i wynik kroku `10` ze sprzątania; zajęty lock daje 10 × `COULD-NOT-RUN lock`. `e2e` daje 7 linii przed pustą linią podsumowania, a linie `STEP` dzieci są w konsoli z dwiema spacjami z przodu.

</intent-contract>

## Code Map

Numery linii na `58fb15c`.

- `tools/check-browserhost-restart.ps1` -- wzór z 3.8, bez zmian: akapit `.DESCRIPTION` „Steps (AD-22)” (39), `$Steps` po `Import-Module` (80), `$stepLedger`/`$currentStep` (350–351), `Write-MissingSteps` (353–362), `Stop-CouldNotRun` (364–370), `Invoke-SelfTest` z `$caseLedger` i `Invoke-Case`, który z jednego biegu dziecka daje dwa przypadki (372–427), wzór kroku `$currentStep = '<k>'`, `$problemsBefore = $problems.Count`, `Write-StepResult -Id '<k>' -Result $(if ($problems.Count -gt $problemsBefore) { 'FAIL' } else { 'PASS' }) -Ledger $stepLedger` (455–474), `Write-MissingSteps -InProgress $currentStep` po `finally` (663).
- `tools/MediaStation.Checks.psm1` -- tylko użycie: `Write-StepResult` (1599; rzuca przy złym polu i przy drugiej linii kroku w ledgerze; `NOT-APPLICABLE` bez powodu jest dozwolone), `Get-StepLineProblems` (1614), `Write-CaseResult` (1661; `-Detail` tylko z FAIL).
- `tools/check-browserhost-adopt.ps1` -- `.DESCRIPTION` (10–115: dopisać akapit „Steps (AD-22)” po kodach wyjścia, 114–115), `.PARAMETER SelfTest` (127–129: linie `CASE`, przypadki `steps:`). `$Steps` po `Import-Module` (144). `$stepLedger`, `$currentStep`, `Write-MissingSteps` (z `-InProgress`, `-Reason`, `-Except`) przed `Stop-CouldNotRun` (208, dziś jedna linia; dostaje `-StepReason` i wywołanie `Write-MissingSteps`, argument pozycyjny `-Reason` zostaje pierwszy). Wyjścia: 943, 945 (w `foreach`), 952, 955 (`lock`), 961, 962, 964. Para `$lockReason = Wait-ForegroundLock` / `if ($lockReason) {...}` (954–955) zostaje obok siebie (reguły `lock-callers`, `lock-required`). Granice kroków w `try` (987–1457): `1` 988–1011 (od kopii aplikacji i `Remove-TestProfile` do Home); `2` 1013–1023; `3` 1025–1061; `4` 1063–1084; `5` 1086–1118 (z `Assert-Levels` przebiegu adoptującego); `6` 1120–1204; `7` 1206–1322; `8` 1323–1384; `9` 1386–1456 (z rekordem `summary`; linia kroku po 1456). `catch` 1458–1460. `10` = `finally` 1461–1497 (licznik problemów jako pierwsza instrukcja). Po `finally` (przed 1499): `Write-MissingSteps -InProgress $currentStep -Except '10'`, potem linia kroku `10`. `Invoke-SelfTest` (722–938): `Assert-Case` (725–728) na `Write-CaseResult`; przypadek dziecka (wzór `Invoke-Case` z `restart`, `LOCALAPPDATA` przywrócone w `finally`) przed końcem (935). Brak zmiennej `$steps`.
- `tools/check-browserhost-e2e.ps1` -- `.DESCRIPTION` (6–59: akapit „Steps (AD-22)” po 54; akapit `-SelfTest` 56–59 o liniach `CASE` i przypadkach `steps:`/`echo:`). `$Steps` po `Import-Module` (96), przed `$AllPhases` (98). `Write-SuiteSteps` po `Get-Verdict` (326–334). `Invoke-SelfTest` (352–450): przypadki z I/O Matrix w miejsce linii `Write-Host` przypadków (360–361, 396, 401, 406–408, 416–419, 432–433, 439–440); linia nagłówka (356) i linie końcowe `SELF-TEST PASS|FAIL` (442–449) zostają. `Write-NewOutput` (505–517) idzie przed `if ($SelfTest)` (452); wywołania 547 (bez zmian) i 556 (`-Flush`). Bieg: wiersze 717, werdykt 719–722, `Write-Jsonl` 731, wywołanie `Write-SuiteSteps` z nowym ledgerem przed `Write-Host ''` (733). Lokalna `$steps` w `R-restart` (270–280) zostaje.
- `tools/coverage-map.json` -- 17 nowych pozycji na końcu `items` (Design Notes), ASCII, bez BOM, CRLF; dzisiejsze 47 pozycji bez zmian.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- wpis `DW-NEW-3.9-1` po DW-431 (forma wpisu jak DW-431: `origin`, `location`, `source_spec`, `severity`, `reason`, `owner`, `status`; tekst po polsku).
- `tools/test-coverage-map.ps1` -- tylko odczyt: `Get-StepsDeclaration` (141–204; tylko przypisania najwyższego poziomu; komentarz 152–153 już nazywa lokalną `$steps` w `e2e`).
- `tools/check-checks-module.ps1` -- tylko odczyt: `$stopCommands` (260), `Get-LooseLockCalls` (285–308), `Get-LooseStopDefinitions` (322–331: `exit` w instrukcjach ciała funkcji), `$foregroundChecks` (372–378; `adopt` na liście, `e2e` nie). `adopt` i `e2e` nie są w `preconditionScripts` (507) ani `psModulePathScripts` (485).
- `tools/run-gates.ps1` -- tylko odczyt: linie `CASE` (167–168, 314–340) idą do `cases.jsonl`; inna linia nie jest przypadkiem.
- `tests/MediaStation.Core.Tests/CheckInventoryTests.cs` -- tylko odczyt: oba checki mają `-SelfTest`, nie są `LiveOnly` (17).

## Tasks & Acceptance

**Execution:**
- [ ] `tools/check-browserhost-adopt.ps1` -- `$Steps`, ledger, `Write-StepResult` na granicach kroków 1–9 i po `finally` dla `10`, `Write-MissingSteps` z `-Except`, `Stop-CouldNotRun` z `-StepReason` dla 7 wyjść, self-test na `Write-CaseResult` z przypadkiem dziecka `no MediaStation.exe` i `steps: no MediaStation.exe`, `.DESCRIPTION` i `.PARAMETER SelfTest` -- protokół kroków i `CASE` (AD-22).
- [ ] `tools/check-browserhost-e2e.ps1` -- `$Steps`, `Write-SuiteSteps` i jej wywołanie w biegu, `Write-NewOutput` przed self-testem z `-Flush` i wcięciem linii `STEP `, self-test na `Write-CaseResult` z 52 przypadkami z I/O Matrix, `.DESCRIPTION` -- protokół kroków, `CASE` i brak obcych linii `STEP` w wyjściu.
- [ ] `tools/coverage-map.json` -- 17 pozycji z tabeli Design Notes -- bijekcja kroków w teście mapy (R1).
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- wpis `DW-NEW-3.9-1` (Design Notes) -- dwa biegi tych samych checków w żywym biegu idą do właściciela.
- [ ] Ten plan -- liczby „po” z faktycznych biegów i zapis poleceń -- dowód.

**Acceptance Criteria:**
- Given gałąź z tą zmianą, when self-test `adopt` biegnie w 5.1 i w pwsh, then exit 0, 84 linie `CASE PASS`, każda nazwa raz, żadnej linii, która zaczyna się od `PASS ` albo `FAIL `, a wśród nich `CASE PASS no MediaStation.exe` i `CASE PASS steps: no MediaStation.exe`.
- Given ta sama gałąź, when self-test `e2e` biegnie w 5.1 i w pwsh, then exit 0, 52 linie `CASE PASS`, każda nazwa raz, żadnej linii z `ok ` albo `FAIL mutation`, a 7 przypadków `steps:` i przypadek `echo:` są `PASS`.
- Given ta sama gałąź, when biegnie polecenie AST z `## Verification` na obu checkach, then każdy ma `declarations=1`, kroki jak w Boundaries, `missing=[]` i `ASTSTEPS PASS`, exit 0; when to samo biegnie na `adopt` z `-Replace "Write-StepResult -Id '10'" -With "Write-StepResult -Id 'x10'"`, then `missing=[10]`, `ASTSTEPS FAIL`, exit 1.
- Given ta sama gałąź, when biegnie `pwsh tools/check-checks-module.ps1 -NoDesktop` i to samo w 5.1, then exit 0 i `All module cases passed.`; reguły `stop-functions`, `lock-callers` i `lock-required` zielone.
- Given ta sama gałąź, when biegnie `tools/test-coverage-map.ps1 -SelfTest` w 5.1 i w pwsh, then `SELFTEST PASS: 86 cases`, exit 0.
- Given ta sama gałąź, when bramka biegnie raz w pwsh ze świeżym `-Ref`, then exit 0 i `GATE PASS`; `RUNNER selftest passed=392 failed=0 skipped=0` (120 + 2 × (84 + 52)); `MAP covered=2 live-only=55 gap=7`; linie `DOTNET`, `RUNNER dotnet|vitest|node|check` i `CHECKS` jak w `3.8-dev-gate.log` (inna liczba: dev zapisuje ją z powodem); `inventory\cases.jsonl` ma 84 rekordy `PASS` checku `check-browserhost-adopt` i 52 checku `check-browserhost-e2e`, w `5.1` i w `7`, 0 innych.
- Given inwentarz tego biegu i kopia mapy w folderze tymczasowym, when kopia nie ma pozycji `check-browserhost-adopt#10` albo ma dodatkową pozycję `check-browserhost-e2e#preflight`, then test mapy daje exit 1 i odpowiednio `FAIL check-browserhost-adopt#10: the step has no item in the map` albo `FAIL check-browserhost-e2e#preflight: the item has no step in a $Steps declaration`; kopia bez zmian daje exit 0.
- Given ten sam bieg bramki, when porównać czasy z `3.8-dev-gate.log` (suma kroków ok. 1112 s, `selftests` 435,8 s), then suma rośnie najwyżej o ok. 30 s, a `selftests` najwyżej o ok. 15 s; więcej dev zapisuje w planie dla Epic Leada (nie porażka ticketu).
- Given ta sama gałąź, when `dotnet test MediaStation.slnx --filter "Category!=Desktop"` biegnie raz, then exit 0, 0 failed, 0 skipped.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

**Decyzje (2026-12-04 (auto), Plan 3.9, ran on ALDER):**
- `adopt`: kroki to numerowane kroki nagłówka, 1–10. Podkroki `9a`–`9e` należą do kroku `9` (AD-22: „Podkrok należy do kroku z deklaracji”). Krok `10` (sprzątanie, porównanie magazynów certyfikatów i kluczy polityki, izolacja danych użytkownika, `dw-204` w logu) biegnie w `finally`, także po `run aborted`, więc ma własny wynik ze swojego bloku. Kopia aplikacji i `Remove-TestProfile` przed `1.` należą do kroku `1` (jak w 3.7 i 3.8). Preflight przed `try` nie jest krokiem: kończy się `could not run`.
- `adopt`: linia kroku `10` stoi po liniach kroków 1–9 (`-Except '10'`), więc kolejność linii to zawsze kolejność `$Steps`.
- `e2e`: kroki to pięć faz nagłówka, macierz wymagań (`requirements`) i sprawdzenia izolacji (`isolation`). Preflight nie jest krokiem. Kod wyjścia `e2e` przy nieudanym preflighcie zostaje 1 (`fail`): linie `STEP` nazywają to `COULD-NOT-RUN`, nie zmieniają werdyktu. Faza niewybrana (`-Phases`) to `NOT-APPLICABLE` bez powodu: lista powodów AD-22 nie ma pasującego, a żywy bieg nie używa `-Phases`.
- `e2e`: bieg na fałszywych faktach (AD-22) to tu `Write-SuiteSteps` w procesie self-testu, a nie bieg dziecka. Bieg dziecka na braku exe nie kończy się przed pracą na maszynie: preflight dalej pyta przez https publiczny adres strony startowej (do 20 s), czyta porty i procesy. Funkcja jest czysta, więc self-test sprawdza każdą gałąź reguły wyniku (7 przypadków) bez sieci i bez maszyny. Przechwycenie `Write-Host` z `Write-StepResult` przez `6>&1` działa w 5.1 i w pwsh (próba planu, `3.9-capture-probe.ps1`). Wartość zwrotna `Write-NewOutput` (pozycja) idzie do strumienia wyjścia, więc przypadek `echo:` przypisuje ją wewnątrz przechwytywanego bloku.
- `e2e` pokazuje w konsoli wyjście dziecka (`Write-NewOutput`), a dziecko od 3.7/3.8 drukuje własne linie `STEP`. Bez zmiany czytelnik L7 widziałby w wyjściu `e2e` linie kroków, których `e2e` nie deklaruje, a AD-22 wymaga „dokładnie jednej linii na krok i żadnej innej”. Echo pokazuje więc tylko pełne linie i wcina linie `STEP `. To zmienia tylko pokazanie: `output.txt`, odczyt `FAIL (` i werdykt fazy czytają plik.
- Status pozycji (przegląd testów przez subagenta Explore, tylko odczyt; reguła z 3.8): `covered` tylko wtedy, gdy test bez pulpitu sprawdza całą obserwację kroku: tu żaden. `gap` (owner `epic-luki-mapy`), gdy brakuje testu bez pulpitu dla części zachowania produktu, którą taki test może sprawdzić: tu żaden, bo zachowanie produktu za każdym krokiem `adopt` ma testy na fałszywym transporcie, zegarze albo oknie (nazwane w `reason`). Logika oceny samego checku (np. `Get-UserLogStartProblems`, werdykt fazy w `Invoke-Phase`, reguła izolacji `e2e`) nie jest częścią zachowania produktu, więc jej brak testu nie daje `gap` (subagent proponował `gap` dla `adopt#10`, faz `e2e` i `e2e#isolation`; odrzucone z tego powodu). Brak `needsPerson`.
- `DW-NEW-3.9-1`: AD-22 każe uruchomić w żywym biegu każdy check z pozycją `live-only` albo `gap` i każdy najwyżej raz. Pozycje `e2e` są `live-only`, a `e2e` uruchamia `tracer`, `reconnect`, `errors`, `adopt` i `restart` jako fazy, więc te checki pobiegną dwa razy (faza do 15 min). Decyzja (pominąć `e2e`, pominąć pięć checków albo inna) należy do skryptu żywego biegu, nie do tej epiki.
- Czas bramki: `adopt` dostaje jeden bieg dziecka na edycję (ok. 1,5–3 s, w tym `Add-Type`); przypadki `e2e` biegną w procesie (milisekundy).

**Pozycje mapy** (`run`: `tools/check-browserhost-<check>.ps1` bez parametrów; `reason` dokładnie ten tekst, ASCII; wszystkie `live-only`):

| id | `reason` |
|---|---|
| `check-browserhost-adopt#1` | the published app in its own data root with a real Edge: OK on the tile, a real pageHello and Home that minimizes the real window; BrowserHostTests check the start and the hello on a fake CDP transport |
| `check-browserhost-adopt#2` | a real kill of MediaStation while the real Edge root lives on (no job object) and the real root PIDs of the profile; BrowserHostTests and BrowserProfileMatchTests check the launch arguments only |
| `check-browserhost-adopt#3` | the adoption of the real live root with the same PID, a real IsIconic and IsWindowVisible and the shell foreground within 5 s; BrowserHostTests check probeExisting, appAdopted, cdpConnected, the mute, the minimize and adoptionProbed ready on a fake transport, AudioRouterEngineTests the audio rule on a fake backend |
| `check-browserhost-adopt#4` | a real WM_POWERBROADCAST to the published window, the same real root and the shell foreground; PowerSignalRouterTests, OrchestratorStartupTests and BrowserHostTests check systemResumed and the renew of the adopted session on fakes |
| `check-browserhost-adopt#5` | the real Edge window in the foreground after OK and a real F5 or Ctrl+R that gives a new pageHello; OrchestratorAdoptionWindowTests and WindowCommandExecutorTests check the commands on fakes |
| `check-browserhost-adopt#6` | a real document without PageRuntime from the tool's own CDP reload, the real null envelope, the foreground and a Right arrow through the real hook; BrowserHostTests check the one reload, the hello, the pause and the deadline on a fake transport |
| `check-browserhost-adopt#7` | VK_BROWSER_HOME in a real Edge, the real origins of the new tab page and the foreground; BrowserHostTests check the one navigation to startUrl, the pause after hello and the deadline on a fake transport |
| `check-browserhost-adopt#8` | a real Fetch interceptor that holds a real document for 8 s and keys that land in the real wait for hello; the -SelfTest scores the run on artificial entries and holds, and OrchestratorAdoptionWindowTests, OrchestratorLoopAdoptionWindowTests and BrowserHostTests check the adoption window on fakes |
| `check-browserhost-adopt#9` | real Edge error pages, the new tab page, a Renew after hello and a held navigation with real holds; the -SelfTest scores 9a to 9e on artificial entries and frames, and BrowserHostTests check each case on a fake transport |
| `check-browserhost-adopt#10` | the cleanup of real processes, the real user config folder and log, and the real certificate stores and Edge policy keys; check-checks-module checks Get-TrustProblems on fake snapshots |
| `check-browserhost-e2e#tracer` | the whole live run of tools/check-browserhost-tracer.ps1 on an install copy with the test-only sample driver; the steps of that check have their own items |
| `check-browserhost-e2e#reconnect` | the whole live run of tools/check-browserhost-reconnect.ps1 on an install copy with the test-only sample driver; the steps of that check have their own items |
| `check-browserhost-e2e#errors` | the whole live run of tools/check-browserhost-errors.ps1 on an install copy with the test-only sample driver; the steps of that check have their own items |
| `check-browserhost-e2e#adopt` | the whole live run of tools/check-browserhost-adopt.ps1 on an install copy with the test-only sample driver; the steps of that check have their own items |
| `check-browserhost-e2e#restart` | the whole live run of tools/check-browserhost-restart.ps1 on an install copy with the test-only sample driver; the steps of that check have their own items |
| `check-browserhost-e2e#requirements` | the markers in the log slices and measurements of the real phase runs; the -SelfTest scores every row and each mutation on the recorded fixture |
| `check-browserhost-e2e#isolation` | the real apps.json, test profile and install copy after a real run; the -SelfTest checks only that a broken isolation fails the verdict |

Razem 17 `live-only`. Mapa po zmianie: 64 pozycje, `MAP covered=2 live-only=55 gap=7`.

**Wpis `DW-NEW-3.9-1`** (dev dopisuje po DW-431; tekst po polsku):
- nagłówek: `### DW-NEW-3.9-1: Żywy bieg uruchomi pięć checków browserhosta dwa razy: osobno i jako fazy check-browserhost-e2e.`;
- `origin`: 3.9 (kroki i mapa: check-browserhost-e2e i -adopt), 2026-12-04 (auto), Plan 3.9; ran on ALDER (B760 Pro RS/D4, Windows 11 Home);
- `location`: `tools/check-browserhost-e2e.ps1` (`Invoke-Phase`), `tools/coverage-map.json` (pozycje `check-browserhost-e2e#...`);
- `source_spec`: ten plan (`## Design Notes`); `severity`: low;
- `reason`: punkt `DW-NEW-3.9-1` z decyzji wyżej;
- `owner`: epic-zywy-bieg-raz-na-epike (skrypt żywego biegu); `status`: open.

**Liczby kroków i przypadków** (przed: biegi planu na `58fb15c`, logi `3.9-plan-test-1..4.log`; „po” wypełnia dev z faktycznych biegów):

| Check | Kroki przed | Kroki po (plan) | Przypadki przed (5.1 i 7) | Przypadki po (plan) |
|---|---|---|---|---|
| `check-browserhost-adopt` | 0 (bez `$Steps`; nagłówek numeruje 1–10) | 10 | 82 (`PASS <przypadek>`) | 84 (`CASE PASS`) |
| `check-browserhost-e2e` | 0 (bez `$Steps`; nagłówek nazywa 5 faz, macierz i izolację) | 7 | 0 linii przypadku w formie `PASS`/`CASE`: 11 wierszy (`  <id> pass`), 25 mutacji (`  ok   mutation ...`), podzbiór, 5 werdyktów, okno logu | 52 (`CASE PASS`) |

## Verification

**Commands:** (każde z kodem wyjścia i commitem w planie; logi w `%TEMP%\mediastation-briefs\`, pełne wyjście każdego biegu testów do `3.9-dev-test-<k>.log`, każdy czerwony test w planie)
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-adopt.ps1 -SelfTest` i `pwsh -NoProfile -File tools/check-browserhost-adopt.ps1 -SelfTest`, to samo dla `check-browserhost-e2e.ps1` -- expected: AC 1 i AC 2 (liczyć linie `CASE PASS`, `CASE FAIL`, `PASS `, `FAIL `, ` ok `).
- Polecenie AST (`%TEMP%\mediastation-briefs\3.9-ast-steps.ps1`, zapisane przez etap planu; treść jak skrypt w planie 3.8, `## Verification`, z „Ticket 3.9” w komentarzu): `pwsh -NoProfile -File $env:TEMP\mediastation-briefs\3.9-ast-steps.ps1 -Files tools/check-browserhost-e2e.ps1,tools/check-browserhost-adopt.ps1`, to samo w `powershell`, i przypadek ujemny `... -Files tools/check-browserhost-adopt.ps1 -Replace "Write-StepResult -Id '10'" -With "Write-StepResult -Id 'x10'"` -- expected: AC 3.
- `Select-String -Path tools/check-browserhost-adopt.ps1,tools/check-browserhost-e2e.ps1 -Pattern '\$steps\s*='` -- expected: dwie linie `$Steps = @(` i jedna lokalna `$steps = @($changes ...` w `R-restart` `e2e`.
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` -- expected: AC 4.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/test-coverage-map.ps1 -SelfTest` i to samo w `pwsh` -- expected: AC 5.
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- raz na stan kodu -- expected: AC 9.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.9-dev *> $env:TEMP\mediastation-briefs\3.9-dev-gate.log` -- raz, po ostatnim commicie kodu; świeży `-Ref` (folder `<ref>-gate` nie istnieje przed biegiem, DW-421); `FAIL gate-mutex` to could-not-run: powtórzyć raz z nowym `-Ref` -- expected: AC 6 i AC 8.
- Po bramce, w pwsh: `$inv = "$env:TEMP\mediastation-briefs\3.9-dev-gate\inventory"; $t = Join-Path $env:TEMP ('3.9-map-' + [guid]::NewGuid().ToString('N')); New-Item -ItemType Directory $t | Out-Null; $a = Get-Content tools/coverage-map.json -Raw | ConvertFrom-Json; $a.items = @($a.items | Where-Object { $_.id -cne 'check-browserhost-adopt#10' }); [IO.File]::WriteAllText("$t\a.json", ($a | ConvertTo-Json -Depth 10)); $b = Get-Content tools/coverage-map.json -Raw | ConvertFrom-Json; $b.items = @($b.items) + @([pscustomobject]@{ id = 'check-browserhost-e2e#preflight'; status = 'live-only'; reason = 'x'; run = 'tools/check-browserhost-e2e.ps1' }); [IO.File]::WriteAllText("$t\b.json", ($b | ConvertTo-Json -Depth 10)); Copy-Item tools/coverage-map.json "$t\c.json"; foreach ($f in 'a','b','c') { pwsh -NoProfile -File tools/test-coverage-map.ps1 -MapPath "$t\$f.json" -InventoryDir $inv; "exit $f=$LASTEXITCODE" }; Remove-Item $t -Recurse -Force` -- expected: AC 7 (`a` i `b` exit 1 z jedną linią `FAIL` o tym id i `MAPTEST FAIL: 1 problems`, `c` exit 0 i `MAPTEST PASS`).
- `Get-Content "$env:TEMP\mediastation-briefs\3.9-dev-gate\inventory\cases.jsonl" | ConvertFrom-Json | Where-Object { $_.check -in 'check-browserhost-adopt','check-browserhost-e2e' } | Group-Object check, edition, result | Select-Object Name, Count` -- expected: `adopt` 84, `e2e` 52 rekordów `PASS` w każdej edycji, 0 innych.

**Live (not-applicable: live checks off):**
- Pełny żywy bieg `check-browserhost-adopt` (10 linii `STEP` przed `Evidence:` i werdyktem; `FAIL` i `COULD-NOT-RUN` po `run aborted`, wynik kroku `10` ze sprzątania; `COULD-NOT-RUN lock` przy zajętym locku): `not-applicable`, powód `live checks off`.
- Pełny żywy bieg `check-browserhost-e2e` (7 linii `STEP` przed podsumowaniem; linie `STEP` dzieci wcięte w konsoli; `output.txt` faz bez zmian): `not-applicable`, powód `live checks off`.

**Record of the runs (plan stage, ran on ALDER, B760 Pro RS/D4, Windows 11 Home, na `58fb15cd79cda66e505aca28135e86f87f4319d8`):**

| Polecenie (jak uruchomione) | Exit | Wynik |
|---|---|---|
| `git merge-base --is-ancestor 58fb15cd79cda66e505aca28135e86f87f4319d8 HEAD` | 0 | worktree na bazie |
| `powershell -NoProfile -Command "$env:COMPUTERNAME; ..."` | 0 | `ALDER`, `B760 Pro RS/D4` |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-adopt.ps1 -SelfTest` (`3.9-plan-test-1.log`) | 0 | 82 × `PASS <przypadek>`, 0 `FAIL`, 0 `CASE`, 1,3 s; czerwonych brak |
| `pwsh -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-adopt.ps1 -SelfTest` (`3.9-plan-test-2.log`) | 0 | jw., 1,2 s |
| `powershell ... tools/check-browserhost-e2e.ps1 -SelfTest` (`3.9-plan-test-3.log`) | 0 | 46 linii: 25 × `  ok   mutation`, 11 wierszy `pass`, podzbiór, 5 werdyktów, okno logu, `SELF-TEST PASS`; 0 `CASE`, 1,0 s; czerwonych brak |
| `pwsh ... tools/check-browserhost-e2e.ps1 -SelfTest` (`3.9-plan-test-4.log`) | 0 | jw., 0,8 s |
| skrypt AST `3.9-ast-steps.ps1` na `e2e` i `adopt` (pwsh) | 1 | `declarations=0` w obu (stan przed zmianą), `ASTSTEPS FAIL: 2 file(s)` |
| skrypt AST na `check-browserhost-restart` (pwsh) | 0 | `missing=[]`, `ASTSTEPS PASS` (sprawdzenie skryptu na checku z 3.8) |
| `3.9-capture-probe.ps1` (`Write-StepResult` w funkcji, `& { ... } 6>&1`) w `powershell` i `pwsh` | 0, 0 | `captured=2 [STEP a PASS \| STEP b COULD-NOT-RUN]` w obu edycjach |

Etap planu nie uruchomił `dotnet test`, bramki ani żadnego checku poza `-SelfTest`. Liczby bazowe bramki pochodzą z `3.8-dev-gate.log` (`RUNNER selftest passed=120`, `MAP covered=2 live-only=38 gap=7`, `selftests` 435,8 s, `GATE PASS`). Przegląd testów pokrywających kroki zrobił subagent Explore (tylko odczyt); wynik jest w Design Notes (statusy i powody pozycji).

## Auto Run Result

Status: ready-for-dev. Etap planu (bmad-build-auto, `3.9 full. Halt after planning.`), 2026-12-04, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `58fb15cd79cda66e505aca28135e86f87f4319d8`. Plan przeszedł bramkę READY FOR DEVELOPMENT za pierwszym razem; route `full` (pinned), risk `medium` (z wpisu, przegląd nie pokazał więcej). Warnings: brak.

Decyzje (auto), szczegóły w Design Notes: kroki `adopt` 1–10 (podkroki 9a–9e w `9`, krok `10` = `finally`, jego linia po liniach 1–9); kroki `e2e` to 5 faz, `requirements` i `isolation`, z jednej czystej funkcji `Write-SuiteSteps`, którą self-test sprawdza w procesie na fałszywych faktach (bez sieci); echo wyjścia dzieci w `e2e` pokazuje tylko pełne linie i wcina linie `STEP `, bo inaczej wyjście `e2e` miałoby linie kroków, których `e2e` nie deklaruje; 17 pozycji mapy, wszystkie `live-only` (logika oceny samego checku nie daje `gap`; propozycje `gap` subagenta odrzucone z powodem); nowy wpis `DW-NEW-3.9-1` (podwójny bieg pięciu checków w żywym biegu; owner epic-zywy-bieg-raz-na-epike). Etap nie uruchomił `dotnet test`, bramki ani żywego checku.
