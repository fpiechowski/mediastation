---
title: 'Kroki i mapa: check-browserhost-tracer, -cdp-reset i -reconnect'
type: feature
ticket: 7
created: '2026-12-04'
status: built
baseline_revision: 'c8d68b2ccd7cb73403a6ed496677614ff53054c5'
route: full
route_source: pinned
risk: low
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: ['{project-root}/tools/coverage-map.schema.md']
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** Trzy żywe checki browserhosta (`check-browserhost-tracer`, `-cdp-reset`, `-reconnect`) nie deklarują `$Steps`, nie drukują linii `STEP`, a ich self-testy drukują stare formaty (`PASS <przypadek>`, `ok   <przypadek>`). Bramka nie ma więc ich przypadków w inwentarzu, a mapa nie ma pozycji ich kroków (AD-22, R1).

**Approach:** Każdy check dostaje literał `$Steps` z krokami z nagłówka, jedną linię `STEP` na krok przez `Write-StepResult` (także gdy bieg kończy się wcześniej) i self-test na `Write-CaseResult` z nowymi przypadkami `steps: ...`: bieg checku jako dziecka na fałszywych faktach daje dokładnie jedną linię `STEP` na każdy zadeklarowany krok. `tools/coverage-map.json` dostaje 18 pozycji tych kroków.

## Boundaries & Constraints

**Always:**
- Kod, komentarze i wyjście po angielsku, ASD-STE100, tylko ASCII w `.ps1` i w mapie. Każdy zmieniony skrypt działa w Windows PowerShell 5.1 i w pwsh 7.
- Kroki (decyzja w Design Notes): `check-browserhost-tracer` `$Steps = @('runtime', '1', '2', '3', '4', '5', 'log')`; `check-browserhost-cdp-reset` `$Steps = @('1', '2', '3', '4', '5', '6')`; `check-browserhost-reconnect` `$Steps = @('1', '2', '3', '4', 'log')`. Literał raz, na najwyższym poziomie, zaraz po `Import-Module`.
- Każdy krok ma w checku jawne wywołanie `Write-StepResult -Id '<krok>' ... -Ledger $stepLedger` (strażnik AST z 3.22). Wynik kroku: `FAIL`, gdy w czasie kroku `$problems` urosło, inaczej `PASS` (wzór `check-release-package`).
- Każda linia `STEP` stoi przed linią werdyktu (`VERDICT ...`, `FAIL (<n> problems)`, `PASS: ...`) i przed linią `Evidence:`. Bieg, który kończy się wcześniej, dopisuje linie brakujących kroków: krok w toku `FAIL` (tylko po `run aborted`), każdy inny `COULD-NOT-RUN`. Bieg `could not run` daje każdemu krokowi bez linii `COULD-NOT-RUN`; przy zajętym `foreground.lock` z powodem `lock`.
- Każde dzisiejsze wyjście `could not run` idzie przez jedną funkcję `Stop-CouldNotRun` checku (w tracer i reconnect nowa, w cdp-reset istniejąca), której blok końcowy ma własną instrukcję `exit 2` (reguły `lock-required`, `stop-functions`, `preconditions-could-not-run` w `check-checks-module.ps1`). Tekst linii `VERDICT could not run: <powód>` zostaje bez zmian.
- Nazwy przypadków dzisiejszych self-testów zostają bez zmian; zmienia się tylko forma linii (`CASE PASS|FAIL <przypadek>`, szczegół porażki w `-Detail`).
- Nowy wpis w `deferred-work.md` nie dostaje numeru: `DW-NEW-3.7-<k>` (k od 1).

**Never:**
- Bez zmiany tego, co krok robi i sprawdza: te same działania na aplikacji i Edge, te same problemy, te same kody wyjścia (0, 1, 2), te same linie `VERDICT ...`, `FAIL (<n> problems)` z liniami `  - <problem>`, `PASS: ...`, `FAIL: <problem>` i `Evidence:` (czyta je `check-browserhost-e2e.ps1`).
- Bez nowego kroku bramki, bez nowego testu xUnit, bez zmiany `tools/run-gates.ps1`, `tools/test-coverage-map.ps1`, `tools/MediaStation.Checks.psm1`, `tools/coverage-map.schema.md`, `tools/check-release-package.ps1`, innych checków, `AGENTS.md` i architektury.
- Bez pozycji `covered` w tym tickecie (żaden test nie sprawdza całej obserwacji kroku; Design Notes).
- Bez żywego checku, aplikacji, Edge z oknem i `-SelfTest -Elevate` (UAC): live checks off.

## I/O & Edge-Case Matrix

Self-testy (`-SelfTest`, w 5.1 i w pwsh, maszyna bez działającego MediaStation albo z nim):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| tracer: 3 przypadki braków (dziś) | dziecko z `-MediaStation` w folderze tymczasowym: brak exe, brak `page\runtime.js`, brak manifestu drivera | `CASE PASS no MediaStation.exe`, `CASE PASS no page\runtime.js`, `CASE PASS no driver manifest` | Przypadek z innym kodem albo bez jednej linii `VERDICT could not run: <powód>` daje `CASE FAIL <przypadek>` z wyjściem dziecka w szczególe, exit 1 |
| tracer: `steps: no MediaStation.exe`, `steps: no page\runtime.js`, `steps: no driver manifest` | wyjście tych samych trzech biegów dziecka (bez nowego biegu) | `CASE PASS steps: ...`: linie `STEP` dziecka to dokładnie `STEP runtime COULD-NOT-RUN`, `STEP 1 COULD-NOT-RUN` ... `STEP 5 COULD-NOT-RUN`, `STEP log COULD-NOT-RUN`, w tej kolejności, wszystkie przed linią `VERDICT` | Brakująca, podwójna, inna albo późniejsza linia daje `CASE FAIL steps: ...`, exit 1 |
| reconnect: te same 3 + 3 przypadki | jak tracer | jak tracer; linie `STEP 1` ... `STEP 4`, `STEP log`, każda `COULD-NOT-RUN` | jak tracer |
| cdp-reset: 6 przypadków (dziś, bez podniesienia) | `MIB_TCPROW`, porządek bajtów, para gniazd w tablicy TCP, `SetTcpEntry` bez uprawnień | `CASE PASS MIB_TCPROW is 20 bytes`, `CASE PASS port 9222 in network byte order`, `CASE PASS 127.0.0.1 as the row stores it`, `CASE PASS the socket pair is found in the TCP table`, `CASE PASS not elevated: SetTcpEntry refuses`, `CASE PASS not elevated: the socket survives`; linie `SetTcpEntry returned ...`, `socket after the call: ...` i `VERDICT PASS` zostają | jak dziś: exit 1 przy porażce; przypadek `CASE FAIL` |
| cdp-reset: `steps: a run that could not start` | dziecko tej edycji, tryb żywy, `-Port` = wolny port (`Get-FreePort`), `-LogsDir` w folderze tymczasowym | exit 2; jedna linia `VERDICT could not run: expected one ` (zero albo dwa MediaStation, albo zero połączeń na wolnym porcie); przed nią dokładnie `STEP 1 COULD-NOT-RUN` ... `STEP 6 COULD-NOT-RUN` | Inny kod, inna linia albo inne linie `STEP` dają `CASE FAIL`, exit 1 |
| cdp-reset `-SelfTest -Elevate` (tylko człowiek) | dziecko z podniesieniem pisze swoje linie do `-ResultFile` | rodzic drukuje te same linie `CASE ...` (przechwycone z `Write-CaseResult`, `6>&1`) | jak dziś |

Żywy bieg (tylko kontrakt, `not-applicable`: live checks off): pełny bieg daje po jednej linii `STEP` na krok, `PASS` albo `FAIL`; `run aborted` w kroku k daje `STEP k FAIL` i `COULD-NOT-RUN` dla następnych; w cdp-reset krok 4–6 pominięty po problemie kroku 3 albo 4 daje `COULD-NOT-RUN`; `trap` i `Stop-CouldNotRun` w trakcie biegu zostawiają wypisane linie i dają `COULD-NOT-RUN` reszcie.

</intent-contract>

## Code Map

- `tools/check-release-package.ps1` -- wzór, bez zmian: `$Steps` (68), `Invoke-ReleaseCheck` (167–312): `$ledger` (171), `Write-MissingSteps -InProgress` (181–188), `Write-CouldNotRun` (189–194), `$before = $failures.Count` i `Write-StepResult -Id '<n>' -Result $(if (...) { 'FAIL' } else { 'PASS' }) -Ledger $ledger` (np. 207, 228), `Write-MissingSteps -InProgress $current` po `finally` (307); self-test: ledger przypadków `HashSet[string]` z `Ordinal` (319), `Assert-Case` z `Write-CaseResult` (320–324), porównanie dokładnej listy linii `STEP` i położenia przed `VERDICT` (`Assert-Steps`, 394–404).
- `tools/MediaStation.Checks.psm1` -- tylko użycie: `Write-StepResult` (1599; rzuca przy złym polu i przy drugiej linii tego samego kroku w ledgerze), `Write-CaseResult` (1661; `-Detail` tylko z FAIL), `Get-FreePort` (1557), `Wait-ForegroundLock`.
- `tools/check-browserhost-tracer.ps1` -- `.DESCRIPTION` (6–23) i `.PARAMETER SelfTest` (40–43): `$Steps`, linie `STEP`, linie `CASE`, przypadki `steps:`. `$Steps` po `Set-ChecksPSModulePath` (66). Nowe: `$stepLedger`, `$currentStep`, `Write-MissingSteps` (`-InProgress`, `-Reason`), `Stop-CouldNotRun` (`-Reason`, `-StepReason`; `Write-MissingSteps`, `VERDICT could not run: <Reason>`, `exit 2`) przed pierwszym warunkiem (168). Wyjścia `could not run` (168, 170, 179 z `-StepReason 'lock'`, 180, 181, 182) przez `Stop-CouldNotRun`; para `$lockReason = Wait-ForegroundLock` / `if ($lockReason) {...}` zostaje obok siebie. Granice kroków: `runtime` 185–190 (ocena bannera); `1` 194–252 (od `Copy-Item` w `try` do foreground po starcie); `2` 254–266; `3` 268–286; `4` 288–297; `5` 299–324 (linia po pętli 3 cykli, nigdy w pętli); `log` 326–330. `Write-MissingSteps -InProgress $currentStep` po `finally` (342), przed `Write-Host ''` (344). `Invoke-SelfTest` (125–163): `Invoke-Case` zwraca wyjście i kod dziecka; z jednego biegu dwa przypadki (dzisiejszy i `steps: <ten sam opis>`) przez `Write-CaseResult` z ledgerem.
- `tools/check-browserhost-reconnect.ps1` -- to samo: `.DESCRIPTION` (6–25), `.PARAMETER SelfTest` (38–41), `$Steps` po 62, `Stop-CouldNotRun` przed 181; wyjścia 181, 183, 188 (`lock`), 189, 190, 191. Granice: `1` 198–227 (komentarz `# 1.` w 213); `2` 229–255; `3` 257–275; `4` 277–304; `log` 306–316. `Write-MissingSteps` po `finally` (328), przed 330. `Invoke-SelfTest` (138–176) jak w tracer.
- `tools/check-browserhost-cdp-reset.ps1` -- `.DESCRIPTION` (6–25) i `.PARAMETER SelfTest` (27–30). `$Steps` po `Import-Module` (57). Gałąź dziecka z podniesieniem (120–126) bez zmian. Self-test (129–190): `$assert` przez `Write-CaseResult` z ledgerem, wynik przechwycony `6>&1` i dodany do `$lines` przez `$say` (plik wyniku dziecka z `-Elevate`); nowy przypadek `steps: a run that could not start` przed `VERDICT` self-testu. Część żywa (192–340): `$stepLedger`, `Write-MissingSteps` i `Stop-CouldNotRun` (dziś 203) przenieść przed `trap` (194); `trap` woła `Stop-CouldNotRun $_.Exception.Message`. Granice: `1` 269–282 (tylko PASS albo could not run); `2` 284–286; `3` 288–302; `4` 304–311 (w `if`); `5` 314–319 i `6` 321–329 (jeden `if`, linia `5` przed instrukcjami kroku 6). `Write-MissingSteps -InProgress ''` przed 332 (krok pominięty dostaje `COULD-NOT-RUN`).
- `tools/coverage-map.json` -- 18 nowych pozycji (Design Notes), ASCII, bez BOM; pozycje `check-release-package#*` bez zmian.
- `tools/check-checks-module.ps1` -- tylko odczyt: reguły AST, które te checki muszą dalej spełnić (`$stopCommands` 260, `lock-required` 372–452, `psmodulepath-callers` 485, `preconditions-could-not-run` 507–539, `missing-module` 112, 1770).
- `tools/check-browserhost-e2e.ps1` -- tylko odczyt: czyta kod wyjścia, `FAIL (` i `  - ` (575–581), a przy porażce bez nich 5 ostatnich linii (584).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- nowy wpis `DW-NEW-3.7-1` (Design Notes).

## Tasks & Acceptance

**Execution:**
- [x] `tools/check-browserhost-tracer.ps1` -- `$Steps`, ledger, `Write-StepResult` na granicach kroków, `Write-MissingSteps`, `Stop-CouldNotRun` dla 6 wyjść, self-test na `Write-CaseResult` z 3 przypadkami `steps:`, `.DESCRIPTION` -- protokół kroków i `CASE` (AD-22).
- [x] `tools/check-browserhost-reconnect.ps1` -- to samo dla 5 kroków -- jw.
- [x] `tools/check-browserhost-cdp-reset.ps1` -- `$Steps`, ledger, linie kroków 1–6, `Write-MissingSteps` w `Stop-CouldNotRun` i przed werdyktem, `trap` przez `Stop-CouldNotRun`, self-test na `Write-CaseResult` (także plik wyniku `-Elevate`), przypadek `steps: a run that could not start`, `.DESCRIPTION` -- jw.
- [x] `tools/coverage-map.json` -- 18 pozycji z tabeli Design Notes -- bijekcja kroków w teście mapy (R1).
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- wpis `DW-NEW-3.7-1` -- ślad decyzji o biegu na fałszywych faktach dla 3.8–3.19.
- [x] Ten plan -- tabela liczb kroków i przypadków „po” z faktycznych biegów -- dowód z `verify` wpisu.

**Acceptance Criteria:**
- Given gałąź z tą zmianą, when self-test każdego z trzech checków biegnie w 5.1 i w pwsh, then exit 0, a każda linia przypadku ma formę `CASE PASS <przypadek>` (żadnej linii `PASS <przypadek>` ani `ok   <przypadek>`; inne linie, np. `VERDICT PASS` cdp-reset, zostają): tracer 6, reconnect 6, cdp-reset 7 linii `CASE`, każdy przypadek raz.
- Given ta sama gałąź, when biegnie `tools/test-coverage-map.ps1 -SelfTest` w 5.1 i w pwsh, then `SELFTEST PASS: 86 cases`, exit 0.
- Given ta sama gałąź, when bramka biegnie raz w pwsh ze świeżym `-Ref`, then exit 0 i `GATE PASS`; `PASS check-checks-module [5.1]` i `[7]`; `RUNNER selftest passed=92 failed=0 skipped=0`; `MAP covered=2 live-only=20 gap=2`; linie `DOTNET`, `RUNNER dotnet|vitest|node|check` i `CHECKS` jak w `3.6-dev-gate-2.log`; `inventory\cases.jsonl` ma rekordy `PASS` przypadku `steps: no MediaStation.exe` checku `check-browserhost-tracer` w `5.1` i w `7`.
- Given inwentarz tego biegu i kopia mapy w folderze tymczasowym, when kopia nie ma pozycji `check-browserhost-tracer#3` albo ma dodatkową pozycję `check-browserhost-reconnect#5`, then test mapy daje exit 1 i odpowiednio `FAIL check-browserhost-tracer#3: the step has no item in the map` albo `FAIL check-browserhost-reconnect#5: the item has no step in a $Steps declaration`; kopia bez zmian daje exit 0.
- Given ten sam bieg bramki, when porównać czasy z `3.6-dev-gate-2.log` (suma kroków 1110,0 s, `selftests` 437,2 s), then suma rośnie najwyżej o ok. 30 s, a `selftests` najwyżej o ok. 15 s; więcej dev zapisuje w planie dla Epic Leada (nie porażka ticketu).
- Given ta sama gałąź, when `dotnet test MediaStation.slnx --filter "Category!=Desktop"` biegnie raz, then exit 0, 0 failed, 0 skipped.

## Implementation Notes

2026-12-04, Dev 3.7, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `c8d68b2`, commit kodu `5eb6b0a`.

- Pliki: `tools/check-browserhost-tracer.ps1`, `tools/check-browserhost-reconnect.ps1`, `tools/check-browserhost-cdp-reset.ps1`, `tools/coverage-map.json` (18 pozycji: 16 `live-only`, 2 `gap`, `needsPerson` przy `check-browserhost-cdp-reset#3`), `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (`DW-NEW-3.7-1`).
- Tracer i reconnect: `$Steps` zaraz po `Import-Module`; `$stepLedger`, `$currentStep`, `Write-MissingSteps` (`-InProgress`, `-Reason`) i `Stop-CouldNotRun` (`-Reason`, `-StepReason`) przed `Invoke-SelfTest`; 6 wyjść `could not run` przez `Stop-CouldNotRun` (blok końcowy z własnym `exit 2`); zajęty `foreground.lock` daje `-StepReason 'lock'`; `Write-StepResult` na końcu każdego kroku, `$currentStep` i `$problemsBefore` na początku; `Write-MissingSteps -InProgress $currentStep` po `finally`, przed `Write-Host ''`. Zmienna `$problemsBefore` (nie `$before`), bo reconnect ma już `$before` (wynik `Save-Evidence`).
- Self-test tracer i reconnect: `Invoke-Case` drukuje przez `Write-CaseResult` (ledger `Ordinal`) dzisiejszy przypadek i `steps: <ten sam opis>` z tego samego biegu dziecka (linie `STEP` dokładnie `STEP <id> COULD-NOT-RUN` w kolejności `$Steps`, wszystkie przed linią `VERDICT`).
- cdp-reset: `$Steps` 1-6; `$assert` przez `Write-CaseResult` z ledgerem i przechwyceniem `6>&1` (linie trafiają też do `$lines`, więc plik wyniku dziecka z `-Elevate` je zawiera); przypadek `steps: a run that could not start` (dziecko w trybie żywym na `Get-FreePort`); `$stepLedger`, `Write-MissingSteps` i `Stop-CouldNotRun` przed `trap`, `trap` woła `Stop-CouldNotRun`; kroki 4-6 pominięte po problemie dostają `COULD-NOT-RUN` z `Write-MissingSteps` przed werdyktem. Bez `$ExcludedSteps` w żadnym z trzech checków.
- Decyzja wykonawcza: bez zmian zachowania kroków (te same działania, problemy, kody wyjścia i linie `VERDICT`, `FAIL (<n> problems)`, `PASS:`, `FAIL: <problem>`, `Evidence:`). Pliki skryptów mają CRLF i ASCII, mapa CRLF bez BOM.
- Odchylenie od planu: brak.

## Plan Change Log

## Review Triage Log

### 2026-12-04 — Review pass
- verdicts: 21 findings — high 0, medium 0, low 8, false 13, maybe-false 0
- findings:
  - `[false]` `[reject]` Blind: różny krok w toku po nieoczekiwanym błędzie (cdp-reset `trap` daje `COULD-NOT-RUN`, tracer i reconnect `FAIL`) — plan i kontrakt każą tak: `trap` i `Stop-CouldNotRun` w trakcie biegu dają `COULD-NOT-RUN` reszcie, `run aborted` daje `FAIL`; kod wyjścia 2 jak przed zmianą.
  - `[low]` `[patch]` Blind: ścieżka `lock` (`-StepReason 'lock'`) bez przypadku self-testu — poprawka: wpis `DW-NEW-3.7-1` nazywa ją czwartą nietestowaną ścieżką z kosztem (60-75 s na check i edycję); przypadek przekroczyłby limit AC 5 (`selftests` +15 s). Ten sam korzeń co wiersz `[low]` `[patch]` soczewki Verification Gap.
  - `[false]` `[reject]` Blind: `DW-NEW-3.7-1` to znacznik zastępczy, a twierdzenie o 3.8-3.19 bez źródła — znacznik narzuca brief; zakres 3.8-3.19 jest w Design Notes planu (decyzja 2026-12-04 (auto)).
  - `[false]` `[reject]` Blind: brak testu wiążącego `$Steps` z mapą — `tools/test-coverage-map.ps1` (krok `coverage-map` bramki) sprawdza bijekcję; dowód: `FAIL check-browserhost-tracer#3: the step has no item in the map` i `FAIL check-browserhost-reconnect#5: the item has no step in a $Steps declaration` w poleceniu AC 4.
  - `[low]` `[reject]` Blind: krok `runtime` poza `try` i bez `trap` — błąd w `Get-FileHash` lub `New-Item` kończy skrypt kodem 1 bez linii `STEP`; tak samo było przed zmianą (nieobsłużony wyjątek), plik istnieje (sprawdzony przed krokiem), poprawka zmieniłaby strukturę kroków (przeniesienie do `try`); mało prawdopodobne.
  - `[false]` `[reject]` Blind: `finally` może dodać problemy po samych `PASS` — `finally` tylko zamyka aplikację i przywraca `apps.json`; werdykt i `$problems` bez zmian względem stanu sprzed zmiany; linia kroku opisuje jego własny zakres.
  - `[false]` `[reject]` Blind: abort między krokami zostawia krok bez `FAIL` — między `Write-StepResult` kroku k a `$currentStep = 'k+1'` stoi tylko komentarz; dla `runtime` do `try` stoi tylko przypisanie `$tile`.
  - `[low]` `[reject]` Blind: zdublowane `Write-MissingSteps`, `Stop-CouldNotRun` i blok sprawdzania kroków dziecka w trzech checkach — przeniesienie do `MediaStation.Checks.psm1` łamie `Never` kontraktu (bez zmiany modułu); duplikat jest wzorem `check-release-package`.
  - `[false]` `[reject]` Blind: folder tymczasowy self-testu cdp-reset zostaje — `$childLogs` to tylko ścieżka `-LogsDir`; dziecko kończy się przed `New-Item`, więc folder nie powstaje (`ls $env:TEMP\check-browserhost-*-selftest-*`: brak).
  - `[false]` `[reject]` Blind: self-test cdp-reset zależy od działającego MediaStation — z jednym procesem dziecko kończy z `expected one connection from MediaStation to 127.0.0.1:<port>, found 0.`, z zerem lub dwoma z `expected one MediaStation process`; oba zaczynają się od `expected one `, które asercja przyjmuje.
  - `[false]` `[reject]` Blind: luki w powodach pozycji mapy (`cdp-reset#4` tylko transport, `needsPerson`, brak testu w `reconnect#2` i `tracer#log`) — `needsPerson` jest w schemacie (`tools/coverage-map.schema.md`); powody i statusy to decyzja planu po przeglądzie testów (Design Notes); schemat nie wymaga nazwy testu dla `live-only`.
  - `[low]` `[reject]` Edge: błąd przed `try` (kroki `runtime`, `New-Item $evidenceDir`) bez linii `STEP` — ten sam korzeń co wiersz o kroku `runtime` soczewki Blind; reject z tym samym uzasadnieniem.
  - `[low]` `[reject]` Edge: `New-Item $evidenceDir` poza `try` w tracer i reconnect — jak wyżej (zachowanie sprzed zmiany, mało prawdopodobne, poprawka zmienia strukturę).
  - `[low]` `[reject]` Edge: cdp-reset, krok 6 biegnie po problemie kroku 5 i wyjątek w nim zmienia `FAIL` w exit 2 — to zachowanie sprzed zmiany (jeden `if` obu kroków); kontrakt zabrania zmiany tego, co krok robi.
  - `[false]` `[reject]` Edge: wyjątek w `trap` przy `Write-MissingSteps` pomija `VERDICT` — `Write-MissingSteps` pomija kroki z linią (`Contains`), a pola `Write-StepResult` są stałe i poprawne; nic tu nie rzuca.
  - `[low]` `[reject]` Edge: dziecko self-testu cdp-reset bez limitu czasu — dziecko kończy się na pierwszych poleceniach (`Get-Process`, `Get-NetTCPConnection`); self-testy tracer i reconnect mają ten sam wzór bez limitu (sprzed zmiany); limit to nowa złożoność.
  - `[low]` `[patch]` Verification Gap: zajęty `foreground.lock` (`STEP <id> COULD-NOT-RUN lock`) bez przypadku — poprawka jak w wierszu Blind: `DW-NEW-3.7-1` rozszerzony o `lock` (kod 5eb6b0a + edycja wpisu); przypadek kosztowałby 60-75 s na check i edycję, więcej niż limit AC 5.
  - `[false]` `[reject]` Verification Gap (inne): reguła `preconditions-could-not-run` nie widzi już `exit 2` w ciele `if` — reguła `stop-functions` i `lock-required` sprawdzają, że każda definicja `Stop-CouldNotRun` ma własne `exit 2` w bloku końcowym; `PASS check-checks-module [5.1]` i `[7]` w bramce.
  - `[false]` `[reject]` Verification Gap (inne): ścieżki `PASS`, `FAIL` i `run aborted` bez testu — znana decyzja planu, zapisana jako `DW-NEW-3.7-1`; nowy fakt nie wnosi.
  - `[false]` `[reject]` Intent Alignment: self-testy sprawdzają tylko bieg `could not run` — decyzja planu (AD-22, bieg na fałszywych faktach) i `DW-NEW-3.7-1`; opis, nie wada.
  - `[false]` `[reject]` Intent Alignment: diff nie ma testu wiążącego mapę z `$Steps` — test jest w `tools/test-coverage-map.ps1` (bramka `coverage-map`, poza diffem; bijekcja sprawdzona poleceniem AC 4: exit 1, 1, 0 przy wyniku oczekiwanym). Liczby kroków i przypadków przed i po są w tabeli w Design Notes.

## Design Notes

**Wzór kroku** (w tracer i reconnect `$problems`, w cdp-reset `$problems`; ten sam kształt co `check-release-package`):

```powershell
$currentStep = '2'
$before = $problems.Count
# ... the statements of step 2, unchanged ...
Write-StepResult -Id '2' -Result $(if ($problems.Count -gt $before) { 'FAIL' } else { 'PASS' }) -Ledger $stepLedger
```

`Write-MissingSteps` (lokalna funkcja każdego checku, jak w `check-release-package`): dla każdego kroku z `$Steps` bez linii w ledgerze `Write-StepResult` z `FAIL`, gdy krok to `-InProgress`, inaczej `COULD-NOT-RUN` z `-Reason` (pusty albo `lock`). Po `catch` z `run aborted` krok w toku dostaje `FAIL`; po pełnym biegu funkcja nic nie pisze.

**Decyzje (2026-12-04 (auto), Plan 3.7, ran on ALDER):**
- Kroki to numerowana lista nagłówka. Dwa sprawdzenia, które nagłówek opisuje poza listą, a check robi w osobnym bloku, są krokami nazwanymi: `runtime` (banner opublikowanego `page\runtime.js`, przed startem) i `log` (brak `warn`/`error` poza dozwolonymi i brak `processExited` w całym biegu). Przypisanie ich do kroku 1 albo 5 dałoby mapie fałszywą porażkę kroku: `warn` z kroku 1 czerwieniłby krok 5. cdp-reset nie ma takiego bloku.
- Bieg na fałszywych faktach (AD-22) to bieg checku jako dziecka na brakach w folderze tymczasowym (tracer, reconnect: trzy biegi, które self-test robi już dziś) albo na wolnym porcie (cdp-reset). Ten bieg kończy się przed jakimkolwiek działaniem na maszynie, więc self-test nie uruchamia aplikacji ani Edge (AD-20) i daje ten sam wynik z działającym MediaStation i bez niego. Szew `-Io` jak w `check-release-package` odrzucony: przebudowa żywej ścieżki z Win32, oknem i CDP przy wyłączonych żywych checkach to zmiana tego, co kroki robią, bez możliwości sprawdzenia. Ścieżki `PASS`, `FAIL` i `run aborted` pilnują: ledger (druga linia kroku rzuca), `Write-MissingSteps` po `finally`, strażnik AST z 3.22 i przegląd. Ślad dla 3.8–3.19: `DW-NEW-3.7-1`.
- Przypadki `steps: <opis>` są osobnymi nazwami obok dzisiejszych (ten sam bieg dziecka, bez nowego biegu w tracer i reconnect): dzisiejsze nazwy sprawdzają kod i `VERDICT`, nowe linie `STEP`. Każde z trzech wyjść `could not run` to inna instrukcja checku, więc każde ma swój przypadek. cdp-reset dostaje jeden nowy bieg dziecka (ok. 1–2 s na edycję).
- Status pozycji: `covered` tylko wtedy, gdy test bez pulpitu sprawdza całą obserwację kroku; tu żaden (przegląd testów: `BrowserHostTests`, `OrchestratorHomeTests`, `WindowCommandExecutorTests`, `web/page/runtime/bundle.test.ts` sprawdzają logikę hosta na fałszywym transporcie albo świeży build bundla). `gap` (owner `epic-luki-mapy`), gdy brakuje testu bez pulpitu dla części, którą taki test może sprawdzić; `live-only`, gdy reszta potrzebuje pulpitu, prawdziwego Edge, publikacji Release albo podniesienia. `needsPerson` tylko przy kroku z UAC.
- Powód `lock` w liniach `COULD-NOT-RUN` po zajętym `foreground.lock` (lista AD-22); inne wyjścia `could not run` bez powodu, bo lista nie ma pasującego.

**Pozycje mapy** (`run`: tracer `tools/check-browserhost-tracer.ps1`, reconnect `tools/check-browserhost-reconnect.ps1`, cdp-reset `tools/check-browserhost-cdp-reset.ps1 -AppId netflix -Port 9224`; `reason` po angielsku, ASCII, jedno zdanie z tą treścią):

| id | status | treść `reason` |
|---|---|---|
| `check-browserhost-tracer#runtime` | live-only | czyta `page\runtime.js` publikacji Release; `bundle.test.ts` sprawdza banner świeżego buildu `build-page.mjs`, nie kopii w publikacji; bramka nie publikuje Release |
| `check-browserhost-tracer#1` | live-only | start opublikowanej aplikacji i prawdziwego Edge, wstrzyknięte OK, foreground i pokrycie monitora; argumenty i wpisy logu sprawdza `BrowserHostTests` na fałszywym CDP |
| `check-browserhost-tracer#2` | live-only | adres nasłuchu i linia poleceń prawdziwego procesu Edge; testy sprawdzają tylko argumenty, które MediaStation podaje |
| `check-browserhost-tracer#3` | live-only | wstrzyknięte F5 w Edge na wierzchu; stronę hosta (binding, drugie hello) sprawdza `BrowserHostTests` |
| `check-browserhost-tracer#4` | live-only | wstrzyknięte Home, `IsIconic` i `IsWindowVisible` prawdziwego okna; komendy sprawdzają `OrchestratorHomeTests` i `WindowCommandExecutorTests` na fałszywym API okna |
| `check-browserhost-tracer#5` | live-only | trzy powroty przez kafel na prawdziwym oknie: foreground, geometria, monitor; komendy sprawdza `WindowCommandExecutorTests` |
| `check-browserhost-tracer#log` | live-only | `warn`/`error` i `processExited` całego biegu opublikowanej aplikacji z prawdziwym Edge |
| `check-browserhost-cdp-reset#1` | live-only | tablica TCP działającego MediaStation i `/json/list` prawdziwego Edge |
| `check-browserhost-cdp-reset#2` | live-only | `timeOrigin` i `href` prawdziwego dokumentu przez drugie połączenie CDP |
| `check-browserhost-cdp-reset#3` | live-only, `needsPerson: true` | `SetTcpEntry` z podniesieniem po monicie UAC; self-test sprawdza wiersz i odmowę bez podniesienia |
| `check-browserhost-cdp-reset#4` | gap, owner `epic-luki-mapy` | żaden test nie pokazuje, że prawdziwy transport WebSocket CDP zgłasza reset TCP jako zamknięcie (`BrowserHostTests` zamyka fałszywy transport); test na gnieździe loopback bez podniesienia to sprawdzi |
| `check-browserhost-cdp-reset#5` | live-only | tożsamość prawdziwego dokumentu po resecie; decyzję „bez przeładowania” sprawdza `BrowserHostTests` |
| `check-browserhost-cdp-reset#6` | live-only | czy Edge dostarcza `bindingCalled` z wczytanego dokumentu do nowej sesji; `BrowserHostTests` tylko na fałszywym transporcie |
| `check-browserhost-reconnect#1` | live-only | wstrzyknięte OK, opublikowana aplikacja i prawdziwy Edge; wpisy logu sprawdza `BrowserHostTests` na fałszywym CDP |
| `check-browserhost-reconnect#2` | live-only | otwiera i zamyka cele prawdziwego Edge przez `/json` |
| `check-browserhost-reconnect#3` | live-only | shell na wierzchu w 2 s po wstrzykniętym Home; wpis `cdpClosed` sprawdza `BrowserHostTests` |
| `check-browserhost-reconnect#4` | gap, owner `epic-luki-mapy` | żaden test nie łączy się ponownie z portem, który nasłuchuje, ale nie ma celu (`cdpLost`, bez `cdpReconnected`); czas `cdpLost` i stan `failed` sprawdzają `BrowserHostTests` i `OrchestratorLoopTests`, foreground zostaje żywy |
| `check-browserhost-reconnect#log` | live-only | lista dozwolonych wpisów i liczby `pagePauseDropped`, `pauseResolved`, `processExited` całego biegu |

**`DW-NEW-3.7-1`** (`status: open`, ran on ALDER): żywa ścieżka checków bez szwu `-Io` (od 3.7: trzy checki browserhosta) nie ma biegu na fałszywych faktach dla linii `STEP` w ścieżkach `PASS`, `FAIL` i `run aborted`; self-test sprawdza tylko bieg `could not run`. Pilnują: ledger `Write-StepResult`, `Write-MissingSteps`, strażnik AST (3.22). Zamknięcie: szew w checku, gdy żywe checki wrócą, albo decyzja epiki, że to wystarcza.

**Liczby kroków i przypadków** (przed: biegi planu na `c8d68b2`, logi `3.7-plan-test-1..6.log`; po: faktyczne biegi dev na `5eb6b0a`: kroki z `$Steps` i z linii `STEP` biegu dziecka, przypadki z `inventory\cases.jsonl` bramki `3.7-dev-gate` i z self-testów w 5.1 i w pwsh, wszystkie `PASS`; stan na 2026-12-04, ran on ALDER):

| Check | Kroki przed | Kroki po | Przypadki przed (5.1 i 7) | Przypadki po (5.1 i 7) |
|---|---|---|---|---|
| `check-browserhost-tracer` | 0 (bez `$Steps`; nagłówek numeruje 5) | 7 | 3 (`PASS <przypadek>`) | 6 (`CASE PASS`) |
| `check-browserhost-reconnect` | 0 (bez `$Steps`; nagłówek numeruje 4) | 5 | 3 (`PASS <przypadek>`) | 6 (`CASE PASS`) |
| `check-browserhost-cdp-reset` | 0 (bez `$Steps`; nagłówek numeruje 6) | 6 | 6 (`ok   <przypadek>`, bez podniesienia) | 7 (`CASE PASS`) |

## Verification

**Commands:** (każde z kodem wyjścia i commitem w planie; logi w `%TEMP%\mediastation-briefs\`, pełne wyjście każdego biegu testów do `3.7-dev-test-<k>.log`, każdy czerwony test w planie)
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-tracer.ps1 -SelfTest` i `pwsh -NoProfile -File tools/check-browserhost-tracer.ps1 -SelfTest`, to samo dla `check-browserhost-reconnect.ps1` i `check-browserhost-cdp-reset.ps1` (bez `-Elevate`) -- expected: AC 1.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/test-coverage-map.ps1 -SelfTest` i to samo w `pwsh` -- expected: AC 2.
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- raz na stan kodu -- expected: AC 6.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.7-dev *> $env:TEMP\mediastation-briefs\3.7-dev-gate.log` -- raz, po ostatnim commicie kodu; świeży `-Ref` (folder `<ref>-gate` nie istnieje przed biegiem, DW-421); `FAIL gate-mutex` to could-not-run: powtórzyć raz z nowym `-Ref` -- expected: AC 3 i AC 5.
- Po bramce, w pwsh: `$inv = "$env:TEMP\mediastation-briefs\3.7-dev-gate\inventory"; $t = Join-Path $env:TEMP ('3.7-map-' + [guid]::NewGuid().ToString('N')); New-Item -ItemType Directory $t | Out-Null; $a = Get-Content tools/coverage-map.json -Raw | ConvertFrom-Json; $a.items = @($a.items | Where-Object { $_.id -cne 'check-browserhost-tracer#3' }); [IO.File]::WriteAllText("$t\a.json", ($a | ConvertTo-Json -Depth 10)); $b = Get-Content tools/coverage-map.json -Raw | ConvertFrom-Json; $b.items = @($b.items) + @([pscustomobject]@{ id = 'check-browserhost-reconnect#5'; status = 'live-only'; reason = 'x'; run = 'tools/check-browserhost-reconnect.ps1' }); [IO.File]::WriteAllText("$t\b.json", ($b | ConvertTo-Json -Depth 10)); Copy-Item tools/coverage-map.json "$t\c.json"; foreach ($f in 'a','b','c') { pwsh -NoProfile -File tools/test-coverage-map.ps1 -MapPath "$t\$f.json" -InventoryDir $inv; "exit $f=$LASTEXITCODE" }; Remove-Item $t -Recurse -Force` -- expected: AC 4 (`a` i `b` exit 1 z jedną linią `FAIL` o tym id i `MAPTEST FAIL: 1 problems`, `c` exit 0 i `MAPTEST PASS`).
- `Get-Content "$env:TEMP\mediastation-briefs\3.7-dev-gate\inventory\cases.jsonl" | ConvertFrom-Json | Where-Object { $_.check -like 'check-browserhost-*' } | Group-Object check, edition | Select-Object Name, Count` -- expected: tracer 6, reconnect 6, cdp-reset 7 rekordów w każdej edycji, wszystkie `PASS`.

**Live (not-applicable: live checks off):**
- Pełny żywy bieg każdego z trzech checków (jedna linia `STEP` na krok przed werdyktem, `FAIL` i `COULD-NOT-RUN` po `run aborted`, `check-browserhost-e2e.ps1` czyta wynik jak dziś): `not-applicable`, powód `live checks off`.
- `check-browserhost-cdp-reset.ps1 -SelfTest -Elevate` (monit UAC): `not-applicable`, powód `live checks off` (potrzebuje człowieka).

**Record of the runs (plan stage, ran on ALDER, B760 Pro RS/D4, Windows 11 Home, na `c8d68b2ccd7cb73403a6ed496677614ff53054c5`):**

| Polecenie (jak uruchomione) | Exit | Wynik |
|---|---|---|
| `git merge-base --is-ancestor c8d68b2ccd7cb73403a6ed496677614ff53054c5 HEAD` | 0 | worktree na bazie |
| `powershell ... tools/check-browserhost-tracer.ps1 -SelfTest` (`3.7-plan-test-1.log`) | 0 | 3 × `PASS <przypadek>`, 1,9 s; czerwonych brak |
| `pwsh ... tools/check-browserhost-tracer.ps1 -SelfTest` (`3.7-plan-test-2.log`) | 0 | jw., 2,5 s |
| `powershell ... tools/check-browserhost-reconnect.ps1 -SelfTest` (`3.7-plan-test-3.log`) | 0 | 3 × `PASS <przypadek>`, 1,9 s; czerwonych brak |
| `pwsh ... tools/check-browserhost-reconnect.ps1 -SelfTest` (`3.7-plan-test-4.log`) | 0 | jw., 2,0 s |
| `powershell ... tools/check-browserhost-cdp-reset.ps1 -SelfTest` (`3.7-plan-test-5.log`) | 0 | 6 × `ok   <przypadek>`, `SetTcpEntry returned 317, elevated=False`, `VERDICT PASS`, 4,3 s; czerwonych brak |
| `pwsh ... tools/check-browserhost-cdp-reset.ps1 -SelfTest` (`3.7-plan-test-6.log`) | 0 | jw., 4,4 s |
| próba polecenia AC 4 na `check-release-package#3` i `#7`, inwentarz `3.6-dev-2-gate\inventory`, `pwsh tools/test-coverage-map.ps1 -MapPath <kopia> -InventoryDir <inv>` | 1, 1, 0 | `FAIL check-release-package#3: the step has no item in the map`; `FAIL check-release-package#7: the item has no step in a $Steps declaration`; kopia bez zmian `MAPTEST PASS` |

**Record of the runs (dev stage, ran on ALDER, B760 Pro RS/D4, Windows 11 Home; kod na `5eb6b0a`, potem tylko zmiany `deferred-work.md` i planu):**

| Polecenie (jak uruchomione) | Exit | Wynik |
|---|---|---|
| `git merge-base --is-ancestor c8d68b2ccd7cb73403a6ed496677614ff53054c5 HEAD` | 0 | worktree na bazie |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-tracer.ps1 -SelfTest` i `pwsh -NoProfile -File ...` | 0, 0 | 6 × `CASE PASS` (3 przypadki i 3 `steps: ...`), `All self-test cases passed.`; czerwonych brak |
| to samo dla `tools/check-browserhost-reconnect.ps1` | 0, 0 | 6 × `CASE PASS`; czerwonych brak |
| to samo dla `tools/check-browserhost-cdp-reset.ps1` (bez `-Elevate`) | 0, 0 | 7 × `CASE PASS` (w tym `steps: a run that could not start`), `SetTcpEntry returned 317, elevated=False`, `socket after the call: alive`, `VERDICT PASS`; czerwonych brak |
| `powershell ... tools/test-coverage-map.ps1 -SelfTest` i `pwsh ...` | 0, 0 | `SELFTEST PASS: 86 cases` (AC 2) |
| `pwsh ... tools/check-checks-module.ps1 -NoDesktop` (`3.7-dev-checks-module-7.log`) i `powershell ...` (`3.7-dev-checks-module-51.log`) | 0, 0 | `All module cases passed.`, `NODESKTOP excluded=15`; reguły `stop-functions`, `lock-required`, `preconditions-could-not-run`, `missing-module` zielone |
| `dotnet test MediaStation.slnx --filter "Category!=Desktop"` (`%TEMP%\mediastation-briefs\3.7-dev-test-1.log`) | 0 | total 6084, succeeded 6084, failed 0, skipped 0, 4 min 25 s (AC 6); czerwonych testów brak |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.7-dev` (`3.7-dev-gate.log`, `3.7-dev-gate\`) | 0 | `GATE PASS`; `PASS check-checks-module [5.1]` i `[7]`; `RUNNER selftest passed=92 failed=0 skipped=0`; `MAP covered=2 live-only=20 gap=2`; `DOTNET`, `RUNNER dotnet\|vitest\|node\|check` i `CHECKS` jak w `3.6-dev-gate-2.log` (różni się tylko `RUNNER selftest` 54 na 92 i `MAP`); bez `FAIL gate-mutex` (AC 3) |
| czasy bramki: suma kroków `3.7-dev-gate.log` 1099,1 s wobec 1110,0 s w `3.6-dev-gate-2.log`; `selftests` 434,7 s wobec 437,2 s | - | w limicie AC 5 (suma najwyżej +30 s, `selftests` najwyżej +15 s); wzrost 0, więc dla Epic Leada nic do dopisania |
| `Get-Content ...\3.7-dev-gate\inventory\cases.jsonl \| ConvertFrom-Json \| Where-Object { $_.check -like 'check-browserhost-*' } \| Group-Object check, edition` | - | tracer 6 i 6, reconnect 6 i 6, cdp-reset 7 i 7 rekordów (5.1 i 7), 0 wyników innych niż `PASS`; rekordy `PASS` przypadku `steps: no MediaStation.exe` checków tracer i reconnect w `5.1` i w `7` (AC 3) |
| polecenie AC 4 (kopia mapy bez `check-browserhost-tracer#3`, z dodatkowym `check-browserhost-reconnect#5`, kopia bez zmian; `-InventoryDir 3.7-dev-gate\inventory`) | 1, 1, 0 | `FAIL check-browserhost-tracer#3: the step has no item in the map`; `FAIL check-browserhost-reconnect#5: the item has no step in a $Steps declaration`; kopia bez zmian `MAPTEST PASS` (każda z dwóch pierwszych: `MAPTEST FAIL: 1 problems`) |
| ręczny bieg dziecka: `pwsh ... check-browserhost-cdp-reset.ps1 -Port 9231 -LogsDir <tmp>` i `powershell ... check-browserhost-tracer.ps1 -MediaStation <brak exe>` | 2, 2 | `STEP 1..6 COULD-NOT-RUN` i `VERDICT could not run: expected one MediaStation process, found 0.`; `STEP runtime, 1..5, log COULD-NOT-RUN` i `VERDICT could not run: MediaStation.exe not found: ...` (wynik oglądany ręcznie) |

Live (not-applicable: live checks off): pełny żywy bieg każdego z trzech checków i `check-browserhost-cdp-reset.ps1 -SelfTest -Elevate`: `not-applicable`, powód `live checks off`. Nie uruchomiono żadnego checku `tools/check-*` w trybie żywym, aplikacji ani Edge.

Etap planu nie uruchomił `dotnet test` ani bramki; liczby bazowe bramki pochodzą z `3.6-dev-gate-2.log` (`RUNNER selftest passed=54`, `MAP covered=2 live-only=4 gap=0`, `selftests` 437,2 s, `GATE PASS`). Przegląd testów pokrywających kroki zrobił subagent Explore (tylko odczyt); jego wynik jest w Design Notes (statusy pozycji).

## Auto Run Result

Status: built. Etap dev (bmad-build-auto, `3.7 full`), 2026-12-04, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `c8d68b2ccd7cb73403a6ed496677614ff53054c5`, commit kodu `5eb6b0a`.

**Zmiana:** trzy checki browserhosta mają `$Steps` (tracer `runtime`, `1`-`5`, `log`; cdp-reset `1`-`6`; reconnect `1`-`4`, `log`), po jednej linii `STEP` na krok przed werdyktem i przed `Evidence:` (także gdy bieg kończy się wcześniej: `Write-MissingSteps`), jedno wyjście `could not run` przez `Stop-CouldNotRun`, self-testy na `Write-CaseResult` z przypadkami `steps: ...` i 18 pozycji w `tools/coverage-map.json`. Liczby przed i po: tracer 0 kroków i 3 przypadki na 7 kroków i 6 przypadków; reconnect 0 i 3 na 5 i 6; cdp-reset 0 i 6 na 6 i 7 (tabela w Design Notes).

**Pliki:** `tools/check-browserhost-tracer.ps1`, `tools/check-browserhost-reconnect.ps1`, `tools/check-browserhost-cdp-reset.ps1` (protokół kroków i `CASE`), `tools/coverage-map.json` (18 pozycji: 16 `live-only`, 2 `gap` z ownerem `epic-luki-mapy`, 0 `covered`), `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (wpis `DW-NEW-3.7-1`), ten plan.

**Przegląd (thorough, 4 soczewki, 21 znalezisk):** high 0, medium 0, low 8, false 13. Poprawki: 1 (`patch`, low; ścieżka `lock` dopisana do `DW-NEW-3.7-1`, bez zmiany kodu). Odroczone: 0. Odrzucone: 20 z powodami w `## Review Triage Log` (m.in. błąd przed `try` bez linii `STEP`, zachowanie sprzed zmiany; duplikat funkcji w trzech checkach, bo moduł jest poza zakresem). `followup_review_recommended: false` (żadna poprawka `high`, mniej niż dwie `medium`).

**Weryfikacja:** self-testy trzech checków i `test-coverage-map.ps1 -SelfTest` w 5.1 i w pwsh (exit 0; 6, 6, 7 linii `CASE PASS`; `SELFTEST PASS: 86 cases`); `check-checks-module -NoDesktop` w obu edycjach (exit 0); `dotnet test ... --filter "Category!=Desktop"` raz (6084 testów, 0 failed, 0 skipped); bramka raz ze świeżym `-Ref 3.7-dev` (`GATE PASS`, `RUNNER selftest passed=92`, `MAP covered=2 live-only=20 gap=2`; suma kroków 1099,1 s wobec 1110,0 s, `selftests` 434,7 s wobec 437,2 s); polecenie przypadku ujemnego mapy (exit 1, 1, 0). Polecenia, exit i wyniki w `## Verification`, "Record of the runs (dev stage)". Pełne wyjście testów: `%TEMP%\mediastation-briefs\3.7-dev-test-1.log`; czerwonych testów brak. Pozycje żywe: `not-applicable`, powód `live checks off`.

**Ryzyka resztkowe:** ścieżki `PASS`, `FAIL`, `run aborted` i `lock` linii `STEP` nie biegną w żadnym teście (`DW-NEW-3.7-1`, `open`, owner `epic-mapa-pokrycia`): pilnują ich ledger `Write-StepResult`, `Write-MissingSteps` po `finally`, strażnik AST z 3.22 i przegląd. `DW-429` i `DW-430` (3.6) nietknięte. Decyzje (auto): kroki `runtime` i `log`; bieg na fałszywych faktach = bieg dziecka `could not run` bez szwu `-Io`; 0 pozycji `covered`; `needsPerson` przy `check-browserhost-cdp-reset#3`.
