---
title: 'Kroki i mapa: check-browserhost-restart, -errors, -action i -reload'
type: feature
ticket: 8
created: '2026-12-04'
status: built
baseline_revision: '2e89491cdaafbd433eb7cafb98bb011fe0154159'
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
deferred:
  - summary: >-
      Lint, który flaguje przypisanie `$steps` (wielkość liter bez znaczenia, także w `try`, `if` albo `foreach` najwyższego poziomu) w checku z deklaracją `$Steps`.
    evidence: |-
      Nazwy zmiennych PowerShell nie rozróżniają wielkości liter, więc zagnieżdżone `$steps = ...` w zakresie skryptu nadpisuje `$Steps` (tak robiło `$steps` w reload, dziś `$j4Changes`).
      Get-StepsDeclaration w tools/test-coverage-map.ps1 widzi tylko przypisania najwyższego poziomu; żaden fixture nie ma zagnieżdżonego. Nie jest to wina samego 3.8: ta sama luka jest w checkach z 3.3 i 3.7. Nowa reguła i fixture zmieniłyby też liczby, które ustalają AC 5 i AC 6 (86 przypadków, runner 120).
    location: >-
      tools/test-coverage-map.ps1 (Get-StepsDeclaration); właściciel: ticket 3.22 (strażnik AST bramki)
    severity: low
  - summary: >-
      Ścieżka could-not-run checków action i reload (linie STEP, potem VERDICT, exit 2) nie ma stałego testu.
    evidence: |-
      Oba skrypty nie mają -SelfTest (lista LiveOnly, AD-20), a ticket 8 nie dodaje testu xUnit. Ścieżka przeszła raz ręcznie (AC 3, polecenie z ## Verification). DW-431 (brak szwu -Io) obejmuje checki 3.8 do 3.19.
    location: >-
      tools/check-browserhost-action.ps1, tools/check-browserhost-reload.ps1
    severity: medium
  - summary: >-
      Żaden test nie uruchamia ścieżki wczesnego przerwania czterech checków (krok w toku FAIL, następne COULD-NOT-RUN, powód `lock`).
    evidence: |-
      Self-testy restart i errors uruchamiają tylko wyjścia na brak wymagań, przed czekaniem na lock. Ścieżka przerwania wymaga żywego biegu, a live checks są off. DW-431 obejmuje to dla 3.8 do 3.19.
    location: >-
      tools/check-browserhost-restart.ps1, -errors.ps1, -action.ps1, -reload.ps1 (Write-MissingSteps)
    severity: medium
---

<intent-contract>

## Intent

**Problem:** Cztery żywe checki browserhosta (`check-browserhost-restart`, `-errors`, `-action`, `-reload`) nie deklarują `$Steps` i nie drukują linii `STEP`. Self-testy `restart` i `errors` drukują stary format `PASS <przypadek>`, więc bramka nie ma ich przypadków w inwentarzu, a mapa nie ma pozycji kroków tych checków (AD-22, R1).

**Approach:** Każdy check dostaje literał `$Steps` z krokami, które dziś nazywa, i jedną linię `STEP` na krok przez `Write-StepResult` (także gdy bieg kończy się wcześniej), wzorem 3.7. Self-testy `restart` i `errors` przechodzą na `Write-CaseResult` z przypadkami `steps: ...`. `action` i `reload` zostają bez `-SelfTest` (lista `LiveOnly`, AD-20). `tools/coverage-map.json` dostaje 23 pozycje.

## Boundaries & Constraints

**Always:**
- Kod, komentarze i wyjście po angielsku, ASD-STE100, tylko ASCII w `.ps1` i w mapie, końce linii CRLF jak dziś. Każdy zmieniony skrypt działa w Windows PowerShell 5.1 i w pwsh 7.
- Kroki (decyzja w Design Notes), literał raz, na najwyższym poziomie, zaraz po `Import-Module`:
  - `check-browserhost-restart`: `$Steps = @('P1', 'P2', 'P3', 'P4', 'P5', 'P6', 'P7', 'log')`;
  - `check-browserhost-errors`: `$Steps = @('A', 'A2', 'B', 'C', 'D', 'E')`;
  - `check-browserhost-action`: `$Steps = @('1', '2', '3', '4', 'log')`;
  - `check-browserhost-reload`: `$Steps = @('1', '2', '3', 'log')`.
- Każdy krok ma w checku jawne wywołanie `Write-StepResult -Id '<krok>' ... -Ledger $stepLedger` ze stałym tekstem `-Id` (strażnik AST z 3.22 i polecenie AST z `## Verification`). Wynik kroku: `FAIL`, gdy w czasie kroku `$problems` urosło, inaczej `PASS`. Wyjątki: krok, który dziś daje werdykt `undecided` (action `3` bez trafienia w stanie zminimalizowanym; reload `2` bez trafienia, reload `3` bez trafienia albo po kroku `2` bez trafienia) dostaje `COULD-NOT-RUN` bez powodu, gdy nie ma nowego problemu.
- Każda linia `STEP` stoi przed linią `Write-Host ''`, więc przed `Evidence:` i przed linią werdyktu (`FAIL (<n> problems)`, `VERDICT ...`, `PASS: ...`). Bieg, który kończy się wcześniej, dopisuje brakujące linie: krok w toku `FAIL` (tylko po `run aborted`), każdy inny `COULD-NOT-RUN`. Bieg `could not run` daje każdemu krokowi `COULD-NOT-RUN`; przy zajętym `foreground.lock` z powodem `lock`.
- Każde dzisiejsze wyjście `could not run` idzie przez jedną funkcję `Stop-CouldNotRun` checku (`-Reason`, `-StepReason`), której blok końcowy ma własną instrukcję `exit 2` (reguły `stop-functions`, `lock-required`, `preconditions-could-not-run` w `check-checks-module.ps1`). W `restart` i `errors` ta funkcja jest nowa, w `action` i `reload` istniejąca dostaje `-StepReason` i `Write-MissingSteps`. Tekst każdej linii `VERDICT could not run: <powód>` zostaje bez zmian. Para `$lockReason = Wait-ForegroundLock` / `if ($lockReason) {...}` zostaje obok siebie.
- Nazwy przypadków dzisiejszych self-testów zostają; zmienia się tylko forma linii (`CASE PASS|FAIL <przypadek>`, szczegół porażki w `-Detail`).
- `reload`: zmienna `$steps` w kroku `3` (dziś linie 441–466, w `try` na poziomie skryptu) dostaje nazwę `$j4Changes`, bo nazwy zmiennych PowerShell nie rozróżniają wielkości liter i ta zmienna nadpisałaby `$Steps`. Klucz `steps` w `-Extra` dowodu zostaje.
- Nowy wpis w `deferred-work.md` (jeśli dev go potrzebuje) nie dostaje numeru: `DW-NEW-3.8-<k>` (k od 1).

**Never:**
- Bez zmiany tego, co krok robi i sprawdza: te same działania na aplikacji i Edge, te same problemy, te same kody wyjścia (0, 1, 2), te same linie `VERDICT ...`, `FAIL (<n> problems)` z liniami `  - <problem>`, `PASS: ...` i `Evidence:` (`check-browserhost-e2e.ps1` czyta wynik `restart` i `errors`).
- Bez `-SelfTest` w `action` i `reload` (zbiory `CheckInventoryTests` zostają), bez nowego kroku bramki, bez nowego testu xUnit, bez zmiany `tools/run-gates.ps1`, `tools/MediaStation.Checks.psm1`, `tools/coverage-map.schema.md`, `tools/check-checks-module.ps1`, innych checków, `AGENTS.md` i architektury. W `tools/test-coverage-map.ps1` tylko komentarz (Tasks).
- Bez strażnika AST „każdy krok ma `Write-StepResult`” w bramce: to ticket 3.22 (opis wpisu 8). Bez szwu `-Io` (DW-431). Bez zamykania DW-429, DW-430, DW-431.
- Bez pozycji `covered` (Design Notes).
- Bez żywego checku, aplikacji, Edge z oknem i niczego na Netflix: live checks off.

## I/O & Edge-Case Matrix

Self-testy `restart` i `errors` (`-SelfTest`, w 5.1 i w pwsh):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| restart: 3 przypadki braków (dziś) | dziecko z `-MediaStation` i `LOCALAPPDATA` w folderze tymczasowym: brak exe, brak `page\runtime.js`, brak manifestu drivera | `CASE PASS no MediaStation.exe`, `CASE PASS no page\runtime.js`, `CASE PASS no driver manifest` | Inny kod albo nie jedna linia `VERDICT could not run: <powód>` daje `CASE FAIL <przypadek>` z wyjściem dziecka w szczególe, exit 1 |
| restart: `steps: no MediaStation.exe`, `steps: no page\runtime.js`, `steps: no driver manifest` | wyjście tych samych trzech biegów dziecka (bez nowego biegu) | `CASE PASS steps: ...`: linie `STEP` dziecka to dokładnie `STEP P1 COULD-NOT-RUN` ... `STEP P7 COULD-NOT-RUN`, `STEP log COULD-NOT-RUN`, w tej kolejności, wszystkie przed linią `VERDICT` | Brakująca, podwójna, inna albo późniejsza linia daje `CASE FAIL steps: ...`, exit 1 |
| errors: 4 przypadki braków (dziś, z `no msedge.exe` na pustym `-EdgeRoots`) | jak restart | `CASE PASS no MediaStation.exe`, `no page\runtime.js`, `no driver manifest`, `no msedge.exe` | jak restart |
| errors: 4 przypadki `steps: ...` | wyjście tych samych czterech biegów | linie `STEP A`, `A2`, `B`, `C`, `D`, `E`, każda `COULD-NOT-RUN`, przed `VERDICT` | jak restart |

Bieg `action` i `reload` na braku (bez `-SelfTest`; dziecko z `-MediaStation <brak>` i `LOCALAPPDATA` w folderze tymczasowym, ten sam bieg co przypadek self-testu innych checków, kończy się przed czymkolwiek na maszynie): exit 2, jedna linia `VERDICT could not run: MediaStation.exe not found: ...`, przed nią dokładnie `STEP <id> COULD-NOT-RUN` dla każdego kroku w kolejności `$Steps`.

Żywy bieg (tylko kontrakt, `not-applicable`: live checks off): pełny bieg daje po jednej linii `STEP` na krok; `run aborted` w kroku k daje `STEP k FAIL` i `COULD-NOT-RUN` dla następnych; `action` bez trafienia w kroku `3` i `reload` bez trafienia w kroku `2` albo `3` dają `STEP <krok> COULD-NOT-RUN` i dalej `VERDICT undecided`, exit 2; po kroku `2` reload bez trafienia krok `3` ma `COULD-NOT-RUN`.

</intent-contract>

## Code Map

Numery linii na `2e89491`.

- `tools/check-browserhost-tracer.ps1` -- wzór z 3.7, bez zmian: `.DESCRIPTION` „Steps (AD-22)” (25–29), `.PARAMETER SelfTest` (46–51), `$Steps` (76), `$stepLedger`/`$currentStep` (137–138), `Write-MissingSteps` (140–149), `Stop-CouldNotRun` (151–157), `Invoke-SelfTest` z `$caseLedger` i `Invoke-Case`, który z jednego biegu dziecka daje dwa przypadki (159–214), wzór kroku `$currentStep = '<k>'`, `$problemsBefore = $problems.Count`, `Write-StepResult -Id '<k>' -Result $(if ($problems.Count -gt $problemsBefore) { 'FAIL' } else { 'PASS' }) -Ledger $stepLedger` (238–244), `Write-MissingSteps -InProgress $currentStep` po `finally` (419).
- `tools/MediaStation.Checks.psm1` -- tylko użycie: `Write-StepResult` (1599; rzuca przy złym polu i przy drugiej linii kroku w ledgerze), `Write-CaseResult` (`-Detail` tylko z FAIL), `Wait-ForegroundLock`.
- `tools/check-browserhost-restart.ps1` -- `.DESCRIPTION` (5–37: dopisać akapit „Steps (AD-22)”), `.PARAMETER SelfTest` (50–53). `$Steps` po `Import-Module` (69). `$stepLedger`, `$currentStep`, `Write-MissingSteps`, nowy `Stop-CouldNotRun` przed `Invoke-SelfTest` (339). Wyjścia `could not run`: 382, 384, 389 (`-StepReason 'lock'`), 390, 391. Granice kroków w `try` (404–568): `P1` 405–421 (od `Copy-Item` z łatą runtime i `Start-Run` do `$roots.R1`); `P2` 423–448; `P3` 450–464; `P4` 466–469; `P5` 471–506; `P6` 508–521; `P7` 523–558; `log` 560–567. `Write-MissingSteps -InProgress $currentStep` po `finally` (586), przed `Write-Host ''` (588). `Invoke-SelfTest` (339–377): `Invoke-Case` jak w tracer, 3 biegi dziecka, 6 przypadków.
- `tools/check-browserhost-errors.ps1` -- `.DESCRIPTION` (5–28), `.PARAMETER SelfTest` (45–48). `$Steps` po `Import-Module` (68), przed `Set-ChecksPSModulePath` (69, zostaje: reguła `psmodulepath-callers`). Nowe funkcje przed `Invoke-SelfTest` (341). Wyjścia: 387, 389, 392 (msedge), 396 (`lock`), 397, 398. Granice: `A` 416–423 (od `Copy-Item` do `Invoke-VersionScenario -Scenario 'A'`); `A2` 424–427 (problem „Edge did not write Last Version” należy do `A2`); `B` 428; `C` 430–434; `D` 436–451; `E` 453–500. `Write-MissingSteps` po `finally` (510), przed 512. `Invoke-SelfTest` (341–382): 4 biegi dziecka, 8 przypadków.
- `tools/check-browserhost-action.ps1` -- `.DESCRIPTION` (7–40). `$Steps` po `Import-Module` (55). `$stepLedger`, `$currentStep`, `Write-MissingSteps` przed `Stop-CouldNotRun` (111), który dostaje `-StepReason` (argument pozycyjny `-Reason` zostaje pierwszy). Wyjścia: 291, 293–296, 299 (`lock`), 300–302, 306 (`catch`), 312 (w `foreach`). Granice: `1` 331–364 (od `Note "install copy"` do sprawdzenia rejestratora); `2` 366–403; `3` 405–426 (z `Restore-Foreground` w 426; wynik: `FAIL` przy nowym problemie, inaczej `COULD-NOT-RUN` gdy `-not $minimizedHit`, inaczej `PASS`); `4` 428–487; `log` 489–495. `Write-MissingSteps` po `finally` (524), przed 526.
- `tools/check-browserhost-reload.ps1` -- `.DESCRIPTION` (8–37). `$Steps` po `Import-Module` (52). Funkcje przed `Stop-CouldNotRun` (109), który dostaje `-StepReason`. Wyjścia: 277, 279–281, 284 (`lock`), 285–287. Uwaga: `$before`/`$after` to tu tożsamość dokumentu, więc licznik problemów to `$problemsBefore`. Granice: `1` 305–360 (od `Note "install copy"` do dowodu `same-document`); `2` 362–394 (linia po pętli; wynik: `FAIL` przy nowym problemie, inaczej `PASS` gdy `$hit`, inaczej `COULD-NOT-RUN`); `3` 396–468 (linia po `if ($hit)`; `FAIL` przy nowym problemie, inaczej `PASS` gdy `$silentHit`, inaczej `COULD-NOT-RUN`); `log` 470–472. Zmiana nazwy `$steps` na `$j4Changes` w 441, 442, 443, 445, 466 (klucz `steps =` w `-Extra` zostaje). `Write-MissingSteps` po `finally` (492), przed 494.
- `tools/coverage-map.json` -- 23 nowe pozycje (Design Notes), ASCII, bez BOM, CRLF; dzisiejsze 24 pozycje bez zmian.
- `tools/test-coverage-map.ps1` -- tylko komentarz w 152–153: `check-browserhost-reload` nie ma już zmiennej `$steps`; komentarz nazywa tylko `check-browserhost-e2e`.
- `tools/check-checks-module.ps1` -- tylko odczyt: `$stopCommands` (260), `Get-LooseStopDefinitions` (322–331: `exit` w instrukcjach ciała funkcji, nie w `if`), `lock-required` (372–452; wszystkie cztery checki na liście), `psmodulepath-callers` (485; `errors`), `preconditions-could-not-run` (507–539; `errors` i `restart`: `if` najwyższego poziomu z `Test-Path` w warunku nie może rzucać, wychodzić innym kodem niż 2 ani mieć `return`).
- `tools/check-browserhost-e2e.ps1` -- tylko odczyt: uruchamia `restart` i `errors`; czyta kod wyjścia, `FAIL (` i `  - ` (575–581), bez nich 5 ostatnich linii (584).
- `tests/MediaStation.Core.Tests/CheckInventoryTests.cs` -- tylko odczyt: `LiveOnly` (17) z `action` i `reload`.

## Tasks & Acceptance

**Execution:**
- [x] `tools/check-browserhost-restart.ps1` -- `$Steps`, ledger, `Write-StepResult` na granicach kroków, `Write-MissingSteps`, nowy `Stop-CouldNotRun` dla 5 wyjść, self-test na `Write-CaseResult` z 3 przypadkami `steps:`, `.DESCRIPTION` i `.PARAMETER SelfTest` -- protokół kroków i `CASE` (AD-22).
- [x] `tools/check-browserhost-errors.ps1` -- to samo dla 6 kroków i 6 wyjść, 4 przypadki `steps:` -- jw.
- [x] `tools/check-browserhost-action.ps1` -- `$Steps`, ledger, linie kroków z regułą `COULD-NOT-RUN` dla kroku `3`, `Write-MissingSteps` w `Stop-CouldNotRun` i po `finally`, `.DESCRIPTION` -- protokół kroków checku `LiveOnly`.
- [x] `tools/check-browserhost-reload.ps1` -- to samo z regułą dla kroków `2` i `3`; `$steps` na `$j4Changes` -- jw. i bez nadpisania `$Steps`.
- [x] `tools/coverage-map.json` -- 23 pozycje z tabeli Design Notes -- bijekcja kroków w teście mapy (R1).
- [x] `tools/test-coverage-map.ps1` -- komentarz 152–153 -- komentarz zgodny z kodem po zmianie nazwy w `reload`.
- [x] Ten plan -- tabela liczb kroków i przypadków „po” z faktycznych biegów i zapis poleceń -- dowód.

**Acceptance Criteria:**
- Given gałąź z tą zmianą, when self-test `restart` i `errors` biegnie w 5.1 i w pwsh, then exit 0, a każda linia przypadku ma formę `CASE PASS <przypadek>` (żadnej linii `PASS <przypadek>`): `restart` 6, `errors` 8 linii `CASE`, każdy przypadek raz.
- Given ta sama gałąź, when biegnie polecenie AST z `## Verification` na czterech checkach, then każdy ma jedną deklarację `$Steps` z krokami jak w Boundaries, `missing=[]` i `ASTSTEPS PASS`, exit 0; when to samo polecenie biegnie na `action` z `-Replace "Write-StepResult -Id '3'" -With "Write-StepResult -Id 'x3'"`, then `missing=[3]`, `ASTSTEPS FAIL`, exit 1.
- Given ta sama gałąź, when `action` i `reload` biegną jako dziecko na braku exe w 5.1 i w pwsh (polecenie z `## Verification`), then exit 2, jedna linia `VERDICT could not run: MediaStation.exe not found:`, a przed nią dokładnie `STEP 1 COULD-NOT-RUN` ... `STEP log COULD-NOT-RUN` w kolejności `$Steps`.
- Given ta sama gałąź, when biegnie `pwsh tools/check-checks-module.ps1 -NoDesktop` i to samo w 5.1, then exit 0 i `All module cases passed.`; reguły `stop-functions`, `lock-required`, `psmodulepath-callers`, `preconditions-could-not-run` zielone.
- Given ta sama gałąź, when biegnie `tools/test-coverage-map.ps1 -SelfTest` w 5.1 i w pwsh, then `SELFTEST PASS: 86 cases`, exit 0.
- Given ta sama gałąź, when bramka biegnie raz w pwsh ze świeżym `-Ref`, then exit 0 i `GATE PASS`; `RUNNER selftest passed=120 failed=0 skipped=0`; `MAP covered=2 live-only=38 gap=7`; linie `DOTNET`, `RUNNER dotnet|vitest|node|check` i `CHECKS` jak w `3.7-dev-gate.log`; `inventory\cases.jsonl` ma 6 rekordów `PASS` checku `check-browserhost-restart` i 8 checku `check-browserhost-errors` w `5.1` i w `7`.
- Given inwentarz tego biegu i kopia mapy w folderze tymczasowym, when kopia nie ma pozycji `check-browserhost-errors#C` albo ma dodatkową pozycję `check-browserhost-action#5`, then test mapy daje exit 1 i odpowiednio `FAIL check-browserhost-errors#C: the step has no item in the map` albo `FAIL check-browserhost-action#5: the item has no step in a $Steps declaration`; kopia bez zmian daje exit 0.
- Given ten sam bieg bramki, when porównać czasy z `3.7-dev-gate.log` (suma kroków 1099,1 s, `selftests` 434,7 s), then suma rośnie najwyżej o ok. 30 s, a `selftests` najwyżej o ok. 15 s; więcej dev zapisuje w planie dla Epic Leada (nie porażka ticketu).
- Given ta sama gałąź, when `dotnet test MediaStation.slnx --filter "Category!=Desktop"` biegnie raz, then exit 0, 0 failed, 0 skipped.

## Implementation Notes

Dev, 2026-12-04, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), gałąź `ticket/3.8-kroki-i-mapa-check-browserhost-restart-errors`, baza `2e89491`. Implementacja w tej sesji (bez subagenta implementacji), zgodnie z planem i Design Notes.

- **Pliki:** `tools/check-browserhost-restart.ps1`, `-errors.ps1`, `-action.ps1`, `-reload.ps1` (`$Steps` po `Import-Module`, `$stepLedger`/`$currentStep`/`Write-MissingSteps`, jedna `Stop-CouldNotRun` z `-Reason` i `-StepReason`, `Write-StepResult` na granicach kroków, `Write-MissingSteps -InProgress $currentStep` po `finally`, akapit „Steps (AD-22)” w `.DESCRIPTION`); `tools/coverage-map.json` (+23 pozycje); `tools/test-coverage-map.ps1` (tylko komentarz). Edycje zrobił skrypt Pythona `3.8-dev-edit.py` (CRLF i ASCII bez zmian, każdy znacznik unikalny); skrypt leży w `%TEMP%\mediastation-briefs\`, poza repo.
- **restart, errors:** `Stop-CouldNotRun` jest nowa (5 wyjść w `restart`, 6 w `errors`: te same teksty `VERDICT could not run: ...`). `Invoke-SelfTest` przeszedł na `Write-CaseResult` i `$caseLedger`, wzorem tracera z 3.7: jeden bieg dziecka daje przypadek `<nazwa>` i przypadek `steps: <nazwa>`. Granice kroków `restart`: P1 od `Copy-Item` apps.json do `$roots.R1`, P2–P7 jak w Code Map, `log` od `$entries` do rekordu `summary`. `errors`: A od `Copy-Item` do scenariusza A, A2 od `$written` (problem „Edge did not write Last Version” należy do A2), B, C, D, E (po wewnętrznym `finally { Stop-Run }`).
- **action, reload:** istniejąca `Stop-CouldNotRun` dostała `-StepReason` (argument pozycyjny `-Reason` zostaje pierwszy). `action` krok `3`: `FAIL` przy nowym problemie, inaczej `COULD-NOT-RUN` gdy `-not $minimizedHit`, inaczej `PASS`. `reload` krok `2`: `COULD-NOT-RUN` gdy `-not $hit`; krok `3`: `COULD-NOT-RUN` gdy `-not $silentHit` (także gdy `$hit` jest fałszem i blok kroku 3 się nie wykonał). `$steps` w J4 to teraz `$j4Changes` (5 miejsc); klucz `steps =` w `-Extra` dowodu został.
- **Niespodzianki:** brak. Pierwszy bieg skryptu edycji zatrzymał się na jednym niedopasowanym znaczniku (opis `-SelfTest` w `errors` zaczyna się od `no msedge.exe)`); poprawiłem znacznik, cofnąłem zapisany plik `restart` i uruchomiłem skrypt od nowa.
- **Decyzje (auto, 2026-12-04):** bieg `action`/`reload` na braku exe (AC 3) uznaję za nie-żywy check: kończy się na pierwszej linii warunku, przed `Wait-ForegroundLock`, bez aplikacji i Edge; dlatego AC 3 jest zielone, nie `not-applicable`. Commit kodu: `aecb2d7`.

## Plan Change Log

## Review Triage Log

### 2026-12-04 — Review pass
- verdicts: 21 findings — high 0, medium 2, low 18, false 1, maybe-false 0
- findings:
  - `[low]` `[reject]` Blind: pomocnicze funkcje (`Write-MissingSteps`, `Stop-CouldNotRun`, ledger) skopiowane do czterech skryptów, jak w tracerze, reconnect i cdp-reset — to wzorzec 3.3/3.7 („wzorem 3.7”), a plan zakazuje zmiany `MediaStation.Checks.psm1`; przeniesienie do modułu to refaktor wielu checków, nie poprawka.
  - `[low]` `[reject]` Blind: self-test sam liczy linie `STEP` zamiast `Get-StepLineProblems` — moduł nie sprawdza kolejności ani braku linii po `VERDICT`, a te dwa warunki są w AC; ta sama forma jest w tracerze.
  - `[medium]` `[defer]` Blind: ścieżka wczesnego przerwania (krok w toku `FAIL`, powód `lock`) bez testu — wymaga żywego biegu albo szwu `-Io`; DW-431 to obejmuje (3.8–3.19). Wpis w `deferred`.
  - `[low]` `[reject]` Blind: `action` i `reload` bez `-SelfTest` — intencja to wyklucza (opis ticketu: „Dwa ostatnie nie mają -SelfTest (lista LiveOnly, AD-20)”).
  - `[low]` `[reject]` Blind: tylko powód `lock` — lista powodów AD-22 nie ma pasujących dla pozostałych wyjść, a plan nazywa tylko `lock`; zmiana AD-22 jest zakazana.
  - `[low]` `[reject]` Blind: start aplikacji liczony w pierwszym kroku — decyzja planu (Design Notes: „Start aplikacji należy do pierwszego kroku (jak w 3.7)”).
  - `[low]` `[reject]` Blind: wyniki kroków nie trafiają do `measurements.jsonl` — AD-22 każe drukować linie `STEP`; rekord `summary` zostaje bez zmian (zakaz zmiany tego, co krok robi i zapisuje).
  - `[low]` `[reject]` Blind: pozycje `gap` bez źródła i z właścicielem — `epic-luki-mapy` jest w dzisiejszych pozycjach mapy (np. `check-browserhost-reconnect#4`), teksty `reason` to dokładnie tekst planu z przeglądu testów; kłopotliwe zdanie w P3 to styl, nie błąd.
  - `[low]` `[reject]` Blind: krok `3` `COULD-NOT-RUN` obok `PASS` kroków `4` i `log` — zgodne z planem i z `undecided` (exit 2); zmiana opisu AD-22 jest zakazana.
  - `[low]` `[defer]` Blind: nic nie chroni przed ponownym zderzeniem `$steps` i `$Steps` — to samo co wiersz luki weryfikacji; wpis w `deferred` (ticket 3.22).
  - `[low]` `[reject]` Blind: kruche dopasowanie `StartsWith('STEP ')` w self-teście — to samo co w tracerze; bieg dziecka drukuje tylko linie `STEP` i `VERDICT`, a pierwszy przypadek sprawdza dokładną linię `VERDICT could not run: <powód>`.
  - `[low]` `[reject]` Edge: problem z `finally` (`cleanup:`) po ostatnim kroku nie ma kroku — bieg kończy się `FAIL (<n> problems)` i exit 1 z nazwanym problemem; wynik kroku z planu to „problemy w czasie kroku”, a zmiana oznaczałaby nową semantykę.
  - `[low]` `[patch]` Edge: opis `.DESCRIPTION` w `action` i `reload` wiąże `COULD-NOT-RUN` kroku z werdyktem `undecided`, a przy wcześniejszym problemie werdykt to `FAIL` (exit 1) — poprawka: opis dopowiada „gdy w biegu nie ma innego problemu” (komentarz, bez zmiany działania).
  - `[false]` `[reject]` Edge: `$seenVerdict` jest prawdą dla każdej linii `VERDICT` — pierwszy przypadek tego samego biegu wymaga dokładnie jednej linii `VERDICT could not run: <powód>` i exit 2, więc inny werdykt daje `CASE FAIL`.
  - `[low]` `[defer]` Gap: brak reguły na zagnieżdżone `$steps` w teście mapy — wpis w `deferred` (3.22); nowa reguła i fixture zmieniłyby liczby AC 5 i AC 6.
  - `[medium]` `[defer]` Gap: ścieżka could-not-run `action` i `reload` bez stałego testu — `-SelfTest` wyklucza intencja, test xUnit wyklucza plan; AC 3 przeszło raz ręcznie; DW-431. Wpis w `deferred`.
  - `[low]` `[reject]` Gap: powód `lock` bez asercji w żadnym skrypcie — ta sama luka jest w tracerze z 3.7; poprawka to nowa reguła w `check-checks-module.ps1`, której plan zakazuje zmieniać.
  - `[low]` `[reject]` Intent: weryfikacja AST „zadeklarowana, nie wykonana” — polecenie AST z `## Verification` z przypadkiem ujemnym jest dowodem tego ticketu, stały strażnik to ticket 3.22 (Design Notes).
  - `[low]` `[reject]` Intent: brak testu protokołu w `action` i `reload` — powtórka wiersza o `-SelfTest`.
  - `[low]` `[reject]` Intent: wąski zakres `steps:` w self-testach `restart` i `errors` (tylko brak wymagań) — powtórka wiersza o wczesnym przerwaniu (DW-431).
  - `[low]` `[reject]` Intent: pozycje mapy opisują żywą powierzchnię, nie `covered` — decyzja planu (Design Notes: „Bez pozycji covered”); lens naliczył 26 pozycji, a jest 23.

## Design Notes

**Decyzje (2026-12-04 (auto), Plan 3.8, ran on ALDER):**
- Kroki to fazy, które check dziś nazywa w nagłówku: `restart` P1–P7, `errors` A, A2, B, C, D, E, `action` i `reload` numerowane kroki. Sprawdzenie logu całego biegu, które check robi w osobnym bloku po ostatniej fazie, jest krokiem `log` (jak w 3.7: `restart`, `action`, `reload`). `errors` sprawdza log w każdym scenariuszu osobno, więc nie ma kroku `log`. Start aplikacji należy do pierwszego kroku (jak w 3.7).
- Werdykt `undecided` (exit 2) w `action` i `reload` zostaje bez zmian. Krok, który przez niego nie dał rozstrzygnięcia, ma `COULD-NOT-RUN` bez powodu, bo lista powodów AD-22 nie ma pasującego. To nazywa wynik, nie zmienia go.
- Pilnowanie kroków `action` i `reload` (bez `-SelfTest`): stały strażnik AST w bramce to ticket 3.22 (opis wpisu 8: „ich kroki pilnuje strażnik AST z ticketu 22”). W tym tickecie dowodem `verify` („test AST ... widzi wywołanie `Write-StepResult` dla każdego kroku z `$Steps`”) jest polecenie AST z `## Verification` z przypadkiem ujemnym. Szew `-Io` odrzucony z powodów `DW-431`, który obejmuje 3.8–3.19; w `action` i `reload` także ścieżka `could not run` nie ma testu, dlatego dev raz uruchamia je na braku exe (AC 3).
- `reload`: `$steps` w `try` na poziomie skryptu to ta sama zmienna co `$Steps`; po kroku `3` `Write-MissingSteps` czytałby listę przejść stanu i `Write-StepResult` rzuciłby na `failed>stopping`. Zmiana nazwy nie zmienia działania kroku.
- Status pozycji (przegląd testów przez subagenta Explore, tylko odczyt): `covered` tylko wtedy, gdy test bez pulpitu sprawdza całą obserwację kroku; tu żaden (najbliżej `errors#B`, ale krok sprawdza też żywy proces Edge, `pageHello` i log). `gap` (owner `epic-luki-mapy`), gdy brakuje testu bez pulpitu dla części, którą taki test może sprawdzić; `live-only`, gdy reszta potrzebuje pulpitu, prawdziwego Edge albo publikacji. Brak `needsPerson` (żaden krok nie czeka na człowieka).
- Czas bramki: przypadki `steps:` używają tych samych biegów dziecka, więc `selftests` nie dostaje nowych biegów.

**Pozycje mapy** (`run`: `tools/check-browserhost-<check>.ps1` bez parametrów; `reason` dokładnie ten tekst, ASCII):

| id | status | `reason` |
|---|---|---|
| `check-browserhost-restart#P1` | live-only | the published app with a really patched page\runtime.js (ENVELOPE_VERSION = 2), a real Edge root, the shell foreground within 5 s and a real IsIconic; BrowserHostTests and OrchestratorLoopTests check the version rejection and the failed state on a fake transport |
| `check-browserhost-restart#P2` | live-only | the restart from Failed through the real AppMenu keys: a real new Edge root, the old root gone and the shell foreground; BrowserHostTests, OrchestratorLoopTests and web/shell focus.test.ts check the logic on fakes |
| `check-browserhost-restart#P3` | gap, owner `epic-luki-mapy` | no test closes a tile from Failed after a version rejection (CloseApp with a dropped prepareClose, reason version); the J4 close test on a fake transport can take this case; no profile process left needs a real Edge |
| `check-browserhost-restart#P4` | live-only | a second launch of the real published app from NotRunning that fails on the patched page; the host logic is the one of P1, checked on a fake transport |
| `check-browserhost-restart#P5` | live-only | the restart after the real runtime.js is restored: a new real root whose window is in the foreground and not iconic, and a real pageHello with webdriver false; BrowserHostTests checks the J4 restart and the hello on a fake transport |
| `check-browserhost-restart#P6` | live-only | injected Home and the real IsIconic and IsWindowVisible of the Edge window; OrchestratorHomeTests and WindowCommandExecutorTests check the commands on a fake window API |
| `check-browserhost-restart#P7` | gap, owner `epic-luki-mapy` | no test kills a real child process and sees its exit reported by the host process watcher (ProcessExited); BrowserHostTests uses a fake process exit and checks the restart with reason noSession on a fake transport |
| `check-browserhost-restart#log` | live-only | the warn and error entries of a whole run of the published app with a real Edge |
| `check-browserhost-errors#A` | gap, owner `epic-luki-mapy` | no test starts a child process with __COMPAT_LAYER set and checks that the browser launcher removes it; BrowserHostTests checks the version entries on a fake file and a fake product version; a real Edge alive under DetectorsAppHealth needs the live run |
| `check-browserhost-errors#A2` | live-only | a real Edge writes Last Version in run A and the rerun reads it; BrowserHostTests checks the same-version entries on a fake file |
| `check-browserhost-errors#B` | live-only | the real read of Last Version in the published app and a real Edge start; BrowserHostTests checks the unknown version on a fake file |
| `check-browserhost-errors#C` | live-only | the published composition with a really held port; BrowserHostTests checks PortInUse on a fake port test and BrowserPreflightTests the real loopback listener |
| `check-browserhost-errors#D` | live-only | a real Edge that holds the profile lockfile and the unchanged real profile processes; BrowserHostTests and BrowserPreflightTests check ProfileInUse and the lockfile rule |
| `check-browserhost-errors#E` | live-only | a real Edge that obeys remote_debugging.allowed=false, its real window state, the shell foreground and real audio sessions; BrowserHostTests checks the CdpUnavailable deadline on a fake clock |
| `check-browserhost-action#1` | live-only | the real navigator.webdriver of Edge with the AD-1 arguments in the published app; runtime.test.ts, bundle.test.ts and BrowserHostTests check hello and the bundle on fakes |
| `check-browserhost-action#2` | gap, owner `epic-luki-mapy` | no test sends an action evaluate over the real WebSocket transport to a loopback server; BrowserHostTests checks the evaluate on a fake transport and InputPolicyTests the repeat; keys through the real hook need the live run |
| `check-browserhost-action#3` | live-only | a minimized real Edge window with visibilityState hidden that still runs the evaluate; OrchestratorActionTests checks that the action is sent |
| `check-browserhost-action#4` | live-only | the shell on top after Back, a real Alt+Tab, and the Keyboard and Home keys through the real hook; bundle.dom.test.ts, BrowserHostTests and the Orchestrator tests check the logic on fakes |
| `check-browserhost-action#log` | live-only | the warn and error entries of a whole run of the published app with a real Edge |
| `check-browserhost-reload#1` | live-only | the real timeOrigin and path of an Edge document after pushState and a synthetic wake; BrowserHostTests checks the same-document rule on a fake loaderId |
| `check-browserhost-reload#2` | live-only | a real document commit inside the outage window, the navigation type reload and the foreground; BrowserHostTests checks cdpDocumentReplaced and the one reload on a fake transport |
| `check-browserhost-reload#3` | gap, owner `epic-luki-mapy` | no test runs the J4 restart after a helloTimeout cdpLost with the real prepareClose path (closeResolved and pagePrepareCloseDropped with reason noChannel); BrowserHostTests checks the timeout on a fake clock and noChannel only on the adoption path |
| `check-browserhost-reload#log` | live-only | the warn and error entries of a whole run of the published app with a real Edge |

Razem 23: 18 `live-only`, 5 `gap`. Mapa po zmianie: 47 pozycji, `MAP covered=2 live-only=38 gap=7`.

**Liczby kroków i przypadków** (przed: biegi planu na `2e89491`, logi `3.8-plan-test-1..4.log`; „po” wypełnia dev z faktycznych biegów):

| Check | Kroki przed | Kroki po (plan) | Przypadki przed (5.1 i 7) | Przypadki po (plan) |
|---|---|---|---|---|
| `check-browserhost-restart` | 0 (bez `$Steps`; nagłówek nazywa P1–P7) | 8 | 3 (`PASS <przypadek>`) | 6 (`CASE PASS`) |
| `check-browserhost-errors` | 0 (bez `$Steps`; nagłówek nazywa A–E) | 6 | 4 (`PASS <przypadek>`) | 8 (`CASE PASS`) |
| `check-browserhost-action` | 0 (bez `$Steps`; nagłówek numeruje 4) | 5 | brak `-SelfTest` | brak `-SelfTest` |
| `check-browserhost-reload` | 0 (bez `$Steps`; nagłówek numeruje 3) | 4 | brak `-SelfTest` | brak `-SelfTest` |

**Po (dev, 2026-12-04, z faktycznych biegów na ALDER):** kroki z polecenia AST (5.1 i pwsh): `restart` 8 (`P1`–`P7`, `log`), `errors` 6 (`A`, `A2`, `B`, `C`, `D`, `E`), `action` 5 (`1`–`4`, `log`), `reload` 4 (`1`–`3`, `log`), każdy `declarations=1`, `missing=[]`. Przypadki z self-testów (`3.8-dev-test-1..4.log`) i z `cases.jsonl` bramki: `restart` 6 `CASE PASS`, `errors` 8 `CASE PASS`, w obu edycjach, 0 innych. `action` i `reload`: bieg na braku exe daje 5 i 4 linie `STEP ... COULD-NOT-RUN`. Wartości zgadzają się z kolumnami „po (plan)”.

## Verification

**Commands:** (każde z kodem wyjścia i commitem w planie; logi w `%TEMP%\mediastation-briefs\`, pełne wyjście każdego biegu testów do `3.8-dev-test-<k>.log`, każdy czerwony test w planie)
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-restart.ps1 -SelfTest` i `pwsh -NoProfile -File tools/check-browserhost-restart.ps1 -SelfTest`, to samo dla `check-browserhost-errors.ps1` -- expected: AC 1.
- Polecenie AST (skrypt poniżej, zapisany przez etap planu w `%TEMP%\mediastation-briefs\3.8-ast-steps.ps1`; gdy go brak, dev zapisuje go z bloku): `pwsh -NoProfile -File $env:TEMP\mediastation-briefs\3.8-ast-steps.ps1 -Files tools/check-browserhost-restart.ps1,tools/check-browserhost-errors.ps1,tools/check-browserhost-action.ps1,tools/check-browserhost-reload.ps1`, to samo w `powershell`, i przypadek ujemny `... -Files tools/check-browserhost-action.ps1 -Replace "Write-StepResult -Id '3'" -With "Write-StepResult -Id 'x3'"` -- expected: AC 2.
- `Select-String -Path tools/check-browserhost-restart.ps1,tools/check-browserhost-errors.ps1,tools/check-browserhost-action.ps1,tools/check-browserhost-reload.ps1 -Pattern '\$steps\s*='` -- expected: tylko 4 linie deklaracji `$Steps = @(` (bez `$steps` w `reload`).
- Bieg na braku, w pwsh: `$t = Join-Path $env:TEMP ('3.8-cnr-' + [guid]::NewGuid().ToString('N')); New-Item -ItemType Directory $t | Out-Null; $saved = $env:LOCALAPPDATA; $env:LOCALAPPDATA = $t; foreach ($c in 'action','reload') { foreach ($e in 'powershell','pwsh') { $out = & $e -NoProfile -ExecutionPolicy Bypass -File "tools/check-browserhost-$c.ps1" -MediaStation (Join-Path $t 'missing.exe') -LogsDir (Join-Path $t 'logs') 2>&1; "== $c $e exit=$LASTEXITCODE"; $out } }; $env:LOCALAPPDATA = $saved; Remove-Item $t -Recurse -Force` -- expected: AC 3 (bieg kończy się na pierwszej linii warunku, przed `Wait-ForegroundLock`, bez aplikacji i Edge).
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` -- expected: AC 4.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/test-coverage-map.ps1 -SelfTest` i to samo w `pwsh` -- expected: AC 5.
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- raz na stan kodu -- expected: AC 9.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.8-dev *> $env:TEMP\mediastation-briefs\3.8-dev-gate.log` -- raz, po ostatnim commicie kodu; świeży `-Ref` (folder `<ref>-gate` nie istnieje przed biegiem, DW-421); `FAIL gate-mutex` to could-not-run: powtórzyć raz z nowym `-Ref` -- expected: AC 6 i AC 8.
- Po bramce, w pwsh: `$inv = "$env:TEMP\mediastation-briefs\3.8-dev-gate\inventory"; $t = Join-Path $env:TEMP ('3.8-map-' + [guid]::NewGuid().ToString('N')); New-Item -ItemType Directory $t | Out-Null; $a = Get-Content tools/coverage-map.json -Raw | ConvertFrom-Json; $a.items = @($a.items | Where-Object { $_.id -cne 'check-browserhost-errors#C' }); [IO.File]::WriteAllText("$t\a.json", ($a | ConvertTo-Json -Depth 10)); $b = Get-Content tools/coverage-map.json -Raw | ConvertFrom-Json; $b.items = @($b.items) + @([pscustomobject]@{ id = 'check-browserhost-action#5'; status = 'live-only'; reason = 'x'; run = 'tools/check-browserhost-action.ps1' }); [IO.File]::WriteAllText("$t\b.json", ($b | ConvertTo-Json -Depth 10)); Copy-Item tools/coverage-map.json "$t\c.json"; foreach ($f in 'a','b','c') { pwsh -NoProfile -File tools/test-coverage-map.ps1 -MapPath "$t\$f.json" -InventoryDir $inv; "exit $f=$LASTEXITCODE" }; Remove-Item $t -Recurse -Force` -- expected: AC 7 (`a` i `b` exit 1 z jedną linią `FAIL` o tym id i `MAPTEST FAIL: 1 problems`, `c` exit 0 i `MAPTEST PASS`).
- `Get-Content "$env:TEMP\mediastation-briefs\3.8-dev-gate\inventory\cases.jsonl" | ConvertFrom-Json | Where-Object { $_.check -in 'check-browserhost-restart','check-browserhost-errors' } | Group-Object check, edition, result | Select-Object Name, Count` -- expected: restart 6, errors 8 rekordów `PASS` w każdej edycji, 0 innych.

Skrypt AST (`3.8-ast-steps.ps1`):

```powershell
param([string[]]$Files, [string]$Replace = '', [string]$With = '')
# Ticket 3.8 evidence: each step of the top-level $Steps literal has a Write-StepResult call with that -Id as a constant string.
# -Replace/-With change the source text in memory first (a negative case); the file on disk is never changed.
$ErrorActionPreference = 'Stop'
$Files = @($Files | ForEach-Object { $_ -split ',' } | Where-Object { $_ })
$bad = 0
foreach ($path in $Files) {
    $text = [System.IO.File]::ReadAllText((Resolve-Path -LiteralPath $path).Path)
    if ($Replace.Length -gt 0) { $text = $text.Replace($Replace, $With) }
    $ast = [System.Management.Automation.Language.Parser]::ParseInput($text, [ref]$null, [ref]$null)
    $decl = @($ast.EndBlock.Statements | Where-Object { $_ -is [System.Management.Automation.Language.AssignmentStatementAst] -and $_.Left -is [System.Management.Automation.Language.VariableExpressionAst] -and $_.Left.VariablePath.UserPath -eq 'Steps' })
    $steps = @(foreach ($d in $decl) { $d.Right.FindAll({ param($n) $n -is [System.Management.Automation.Language.StringConstantExpressionAst] }, $true) | ForEach-Object { [string]$_.Value } })
    $ids = @($ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -eq 'Write-StepResult' }, $true) | ForEach-Object {
            $elements = @($_.CommandElements)
            for ($i = 1; $i -lt $elements.Count - 1; $i++) {
                if ($elements[$i] -is [System.Management.Automation.Language.CommandParameterAst] -and $elements[$i].ParameterName -eq 'Id' -and $elements[$i + 1] -is [System.Management.Automation.Language.StringConstantExpressionAst]) { [string]$elements[$i + 1].Value }
            }
        })
    $missing = @($steps | Where-Object { $ids -cnotcontains $_ })
    if ($decl.Count -ne 1 -or $steps.Count -eq 0 -or $missing.Count -gt 0) { $bad++ }
    'ASTSTEPS {0}: declarations={1} steps=[{2}] missing=[{3}]' -f (Split-Path -Leaf $path), $decl.Count, ($steps -join ','), ($missing -join ',')
}
if ($bad -gt 0) { "ASTSTEPS FAIL: $bad file(s)"; exit 1 }
'ASTSTEPS PASS'
exit 0
```

**Live (not-applicable: live checks off):**
- Pełny żywy bieg każdego z czterech checków (jedna linia `STEP` na krok przed `Evidence:` i werdyktem; `FAIL` i `COULD-NOT-RUN` po `run aborted`; `COULD-NOT-RUN` kroku przy `VERDICT undecided` w `action` i `reload`; `check-browserhost-e2e.ps1` czyta wynik `restart` i `errors` jak dziś): `not-applicable`, powód `live checks off`.

**Record of the runs (plan stage, ran on ALDER, B760 Pro RS/D4, Windows 11 Home, na `2e89491cdaafbd433eb7cafb98bb011fe0154159`):**

| Polecenie (jak uruchomione) | Exit | Wynik |
|---|---|---|
| `git merge-base --is-ancestor 2e89491cdaafbd433eb7cafb98bb011fe0154159 HEAD` | 0 | worktree na bazie |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-restart.ps1 -SelfTest` (`3.8-plan-test-1.log`) | 0 | 3 × `PASS <przypadek>`, 2,0 s; czerwonych brak |
| `pwsh -NoProfile -File tools/check-browserhost-restart.ps1 -SelfTest` (`3.8-plan-test-2.log`) | 0 | jw., 2,5 s |
| `powershell ... tools/check-browserhost-errors.ps1 -SelfTest` (`3.8-plan-test-3.log`) | 0 | 4 × `PASS <przypadek>` (z `no msedge.exe`), 2,4 s; czerwonych brak |
| `pwsh ... tools/check-browserhost-errors.ps1 -SelfTest` (`3.8-plan-test-4.log`) | 0 | jw., 2,6 s |
| skrypt AST na `tracer`, `reconnect`, `cdp-reset`, `check-release-package` (pwsh) | 0 | `missing=[]` w każdym, `ASTSTEPS PASS` (sprawdzenie skryptu na checkach z 3.3 i 3.7) |
| skrypt AST, przypadek ujemny na `cdp-reset` (`-Id '4'` na `-Id 'x4'`, pwsh) | 1 | `missing=[4]`, `ASTSTEPS FAIL: 1 file(s)` |
| skrypt AST na `action` i `reload` (5.1) | 1 | `declarations=0` w obu (stan przed zmianą), `ASTSTEPS FAIL: 2 file(s)` |

Etap planu nie uruchomił `dotnet test`, bramki ani żadnego checku poza `-SelfTest`. Liczby bazowe bramki pochodzą z `3.7-dev-gate.log` (`RUNNER selftest passed=92`, `MAP covered=2 live-only=20 gap=2`, `selftests` 434,7 s, `GATE PASS`). Przegląd testów pokrywających kroki zrobił subagent Explore (tylko odczyt); wynik jest w Design Notes (statusy pozycji).

**Record of the runs (dev stage, 2026-12-04, ran on ALDER, B760 Pro RS/D4, Windows 11 Home; baza `2e89491cdaafbd433eb7cafb98bb011fe0154159`):**

Commity: kod `aecb2d7c3d4c53e8d258783c991a037cacdd24c5`, poprawka z przeglądu (komentarz w `.DESCRIPTION` `action` i `reload`) `577a939cdb3b0cc0b1e23f56890da1b03b02200c`. Biegi 1–8 poniżej poszły na drzewie roboczym o treści `aecb2d7` (przed commitem), `dotnet test` (9) na `aecb2d7`; bramka i biegi po niej na `577a939`. Poprawka `577a939` zmienia tylko komentarz pomocy w dwóch skryptach; po niej biegły ponownie polecenie AST (4 pliki, obie edycje, exit 0) i bieg na braku exe (4 biegi, exit 2), a bramka (z `dotnet test` w środku, 6084 zielone) biegła już na `577a939`. Logi pełnych biegów: `%TEMP%\mediastation-briefs\3.8-dev-test-<k>.log`; bramka: `3.8-dev-gate.log`, folder `3.8-dev-gate`. Żaden test nie był czerwony.

| k | Polecenie (jak uruchomione) | Exit | Wynik |
|---|---|---|---|
| – | `git merge-base --is-ancestor 2e89491cdaafbd433eb7cafb98bb011fe0154159 HEAD` | 0 | worktree na bazie |
| 1 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-restart.ps1 -SelfTest` | 0 | 6 × `CASE PASS` (3 przypadki + 3 `steps:`), 2 s |
| 2 | `pwsh -NoProfile -File tools/check-browserhost-restart.ps1 -SelfTest` | 0 | jw., 2 s |
| 3 | `powershell ... tools/check-browserhost-errors.ps1 -SelfTest` | 0 | 8 × `CASE PASS` (4 + 4 `steps:`), 2 s |
| 4 | `pwsh ... tools/check-browserhost-errors.ps1 -SelfTest` | 0 | jw., 3 s |
| – | `pwsh -NoProfile -File %TEMP%\mediastation-briefs\3.8-ast-steps.ps1 -Files <4 checki>` i to samo w `powershell` | 0, 0 | `declarations=1`, `missing=[]` w każdym, `ASTSTEPS PASS` (AC 2) |
| – | to samo, `-Files tools/check-browserhost-action.ps1 -Replace "Write-StepResult -Id '3'" -With "Write-StepResult -Id 'x3'"` (pwsh) | 1 | `missing=[3]`, `ASTSTEPS FAIL: 1 file(s)` (AC 2) |
| – | `Select-String ... -Pattern '\$steps\s*='` na 4 checkach | 0 | tylko 4 linie `$Steps = @(` (restart 80, errors 79, action 65, reload 63); brak `$steps` w `reload` |
| – | bieg na braku exe, `action` i `reload` × `powershell` i `pwsh` (polecenie z `## Verification`) | 2 × 4 | `action` 5 linii `STEP 1`..`STEP log COULD-NOT-RUN`, `reload` 4 linie, potem jedna linia `VERDICT could not run: MediaStation.exe not found: ...` (AC 3); kończy się przed `Wait-ForegroundLock`, bez aplikacji i Edge |
| 5 | `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` | 0 | `All module cases passed.`, `NODESKTOP excluded=15`, 36 s; `stop-functions`, `lock-required`, `psmodulepath-callers`, `preconditions-could-not-run` `CASE PASS` (AC 4) |
| 6 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` | 0 | jw., 40 s |
| 7 | `powershell ... tools/test-coverage-map.ps1 -SelfTest` | 0 | `SELFTEST PASS: 86 cases`, 20 s (AC 5) |
| 8 | `pwsh -NoProfile -File tools/test-coverage-map.ps1 -SelfTest` | 0 | jw., 19 s |
| 9 | `dotnet test MediaStation.slnx --filter "Category!=Desktop"` (na `aecb2d7`) | 0 | total 6084, failed 0, succeeded 6084, skipped 0, 4 min 24 s (AC 9) |
| – | `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.8-dev *> 3.8-dev-gate.log` (na `577a939`) | 0 | `GATE PASS`; `DOTNET passed=6084 failed=0 skipped=0 desktopExcluded=110`; `RUNNER dotnet 3661`, `vitest 2452`, `node 44`, `selftest passed=120 failed=0 skipped=0`, `check passed=1212 failed=0 skipped=30`; `CHECKS runs=14 failed=0 desktopExcluded=30`; `MAP covered=2 live-only=38 gap=7` (AC 6); jeden bieg, bez `gate-mutex` |
| – | czasy bramki wobec `3.7-dev-gate.log` | – | suma 1112 s wobec 1099,1 s (+13 s, limit ok. 30 s); `selftests` 435,8 s wobec 434,7 s (+1,1 s, limit ok. 15 s); `dotnet-test` 269,7 s wobec 260,6 s; AC 8 spełnione |
| – | `cases.jsonl` po bramce: `Group-Object check, edition, result` | 0 | `check-browserhost-restart` 6 `PASS` w `5.1` i 6 w `7`; `check-browserhost-errors` 8 `PASS` w `5.1` i 8 w `7`; 0 innych (AC 6) |
| – | test mapy na kopiach w folderze tymczasowym (polecenie z `## Verification`) | a=1, b=1, c=0 | a: `FAIL check-browserhost-errors#C: the step has no item in the map`, `MAPTEST FAIL: 1 problems`; b: `FAIL check-browserhost-action#5: the item has no step in a $Steps declaration`, `MAPTEST FAIL: 1 problems`; c: `MAPTEST PASS` (AC 7) |

**Live (not-applicable: live checks off):** pełny żywy bieg `restart`, `errors`, `action` i `reload` (po jednej linii `STEP` na krok, `FAIL` i `COULD-NOT-RUN` po `run aborted`, `COULD-NOT-RUN` kroku przy `VERDICT undecided`, wynik `restart` i `errors` czytany przez `check-browserhost-e2e.ps1`): `not-applicable`, powód `live checks off`. Brak `-SelfTest`, brak `Category=Desktop`, żadnej aplikacji, Edge ani Netflix.

## Auto Run Result

Status: built. Dev (bmad-build-auto, `3.8 full`), 2026-12-04, ran on ALDER. Wynik etapu planu (poniżej) zostaje jako historia.

**Co zrobiono.** `check-browserhost-restart`, `-errors`, `-action` i `-reload` deklarują `$Steps` i drukują po jednej linii `STEP` na krok przez `Write-StepResult` (także przy wcześniejszym końcu biegu i przy `could not run`); każde wyjście `could not run` idzie przez `Stop-CouldNotRun` z `-Reason` i `-StepReason`. Self-testy `restart` i `errors` drukują linie `CASE` i mają przypadki `steps: ...` (6 i 8 na edycję). `tools/coverage-map.json` ma 23 nowe pozycje (18 `live-only`, 5 `gap`, owner `epic-luki-mapy`). W `reload` zmienna `$steps` (J4) to `$j4Changes`.

**Pliki.** `tools/check-browserhost-restart.ps1`, `-errors.ps1`, `-action.ps1`, `-reload.ps1` (protokół kroków, `.DESCRIPTION`); `tools/coverage-map.json` (+23 pozycje); `tools/test-coverage-map.ps1` (komentarz). Commity `aecb2d7` i `577a939`. Plan: ten plik (zapis, tabele, przegląd).

**Przegląd (thorough, 4 soczewki).** 21 ustaleń: high 0, medium 2, low 18, false 1. Patche: 1 (low: komentarz `.DESCRIPTION` `action` i `reload` o werdykcie `undecided`). Odroczone (3 wpisy w `deferred`): lint na zagnieżdżone `$steps` (ticket 3.22), brak stałego testu ścieżki could-not-run `action` i `reload` (DW-431), brak testu wczesnego przerwania czterech checków (DW-431). Odrzucone: 16 (każde z powodem w `## Review Triage Log`: wzorzec 3.3/3.7, decyzje planu, zakazy planu, intencja wyklucza `-SelfTest`, jedno `false`).

**Weryfikacja.** Wszystkie polecenia z `## Verification` przeszły (tabela wyżej): AC 1–9 spełnione, żaden test czerwony, bramka jeden bieg, `GATE PASS`. `followup_review_recommended: false` (0 patchy `high`, 0 patchy `medium`).

**Ryzyka resztkowe.** Ścieżka wczesnego przerwania (krok w toku `FAIL`, powód `lock`) i `could not run` w `action` i `reload` nie mają stałego testu (DW-431); żywy bieg nie był uruchamiany (live checks off), więc wynik kroku z `$problems` w żywym biegu jest sprawdzony tylko czytaniem diffu i przeglądem. Żaden nowy wpis w `deferred-work.md` (brak `DW-NEW-3.8-<k>`).

**Decyzje (auto, 2026-12-04):** bieg `action`/`reload` na braku exe uznany za nie-żywy check (AC 3 zielone); poprawka komentarza z przeglądu bez zmiany działania; trzy ustalenia odroczone zamiast naprawy, bo plan i intencja wykluczają ich zakres.

---

Poprzedni wpis, etap planu — Status: ready-for-dev. Etap planu (bmad-build-auto, `3.8 full. Halt after planning.`), 2026-12-04, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `2e89491cdaafbd433eb7cafb98bb011fe0154159`. Plan przeszedł bramkę READY FOR DEVELOPMENT za pierwszym razem; route `full` (pinned), risk `low` (z wpisu, przegląd nie pokazał więcej). Warnings: brak.

Decyzje (auto), szczegóły w Design Notes: kroki `restart` P1–P7 i `log`, `errors` A, A2, B, C, D, E (bez `log`), `action` 1–4 i `log`, `reload` 1–3 i `log`; krok z dzisiejszym werdyktem `undecided` ma `COULD-NOT-RUN` bez powodu; strażnik AST w bramce zostaje ticketowi 3.22, a `verify` tego ticketu dla `action` i `reload` spełnia polecenie AST z przypadkiem ujemnym; `$steps` w `reload` dostaje nazwę `$j4Changes` (kolizja z `$Steps`); 23 pozycje mapy: 18 `live-only`, 5 `gap` (owner `epic-luki-mapy`), 0 `covered`, bez `needsPerson`.
