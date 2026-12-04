---
title: 'Kroki i mapa: check-smoke i check-supervise'
type: feature
ticket: 12
created: '2026-12-04'
status: built
baseline_revision: '3500ec7c62184896d29a5be4c08a80ad380846c2'
route: full
route_source: pinned
risk: medium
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

**Problem:** Dwa żywe checki (`check-smoke`, `check-supervise`) nie deklarują `$Steps` i nie drukują linii `STEP`. Ich self-testy drukują stary format `PASS <przypadek>`, więc bramka nie ma ich przypadków w inwentarzu, a mapa nie ma pozycji ich kroków (AD-22, R1).

**Approach:** Każdy check dostaje literał `$Steps` z krokami, które dziś numeruje albo opisuje w nagłówku. Linie `STEP` drukuje na końcu biegu jedna lokalna, czysta funkcja `Write-RunSteps` z faktów biegu (wzór 3.11), więc self-test sprawdza każdą regułę w procesie. Self-testy przechodzą na `Write-CaseResult` i dostają przypadki `steps:`, przypadki powodów i przypadek dziecka na zajętym `foreground.lock`. `tools/coverage-map.json` dostaje 23 pozycje.

## Boundaries & Constraints

**Always:**
- Kod, komentarze i wyjście po angielsku, ASD-STE100, tylko ASCII w `.ps1` i w mapie, CRLF i brak BOM jak dziś. Każdy zmieniony skrypt działa w Windows PowerShell 5.1 i w pwsh 7.
- Kroki (decyzje w Design Notes), literał raz, na najwyższym poziomie, zaraz po `Set-ChecksPSModulePath`:
  - `check-smoke`: `$Steps = @('1', '2', '3', '4', '5', 'user-data')`;
  - `check-supervise`: `$Steps = @('0', '1', '2', '3', '4', '5', '6', '7', '8', '9', '10', '11', '12', '13', '14', '15', '16')`.
- Obok `$Steps` (najwyższy poziom): `$stepLedger` (HashSet ordinal), `$stepResults` (`Dictionary[string,string]` ordinal: krok → `PASS`|`FAIL`|`NOT-APPLICABLE`|`COULD-NOT-RUN`), `$stepReasons` (`Dictionary[string,string]` ordinal: krok → kod powodu), `$stepsBegun` (HashSet ordinal); w `check-smoke` także `$stepsEnded` (HashSet ordinal); w `check-supervise` także `$stepsNotApplicable = if ($Netflix) { @() } else { @('12', '14') }`.
- **check-smoke, wyniki z rekordów:** czysta funkcja `Get-SmokeStepId -Name <nazwa rekordu>` mapuje nazwę rekordu `Complete-SmokeStep` na krok (tabela w Design Notes); nieznana nazwa rzuca. Czysta funkcja `Add-SmokeStepRecord -Results -Reasons -Name -Status -Reason` łączy rekordy kroku: `fail` → `FAIL`; `notApplicable` albo `skipped` → `NOT-APPLICABLE`; `pass` → `PASS`; `FAIL` wygrywa z `NOT-APPLICABLE`, a ten z `PASS`; kod powodu kroku to `Get-SmokeStepReason` tekstu pierwszego rekordu `NOT-APPLICABLE` tego kroku. `Complete-SmokeStep` woła `Add-SmokeStepRecord` z `$stepResults` i `$stepReasons` jako ostatnią instrukcję, po dzisiejszym kodzie (rekord, Note, `$failures`, `$notApplicable` bez zmian).
- **check-smoke, granice kroków:** `[void]$stepsBegun.Add('<krok>')` na początku sekcji kroku i `[void]$stepsEnded.Add('<krok>')` na jej końcu (miejsca w Code Map). Krok `user-data`: `Begun` jako pierwsza instrukcja `finally`; po trzech sprawdzeniach danych użytkownika (dziś 960–962) wynik `FAIL`, gdy dodały problem do `$failures` (licznik zapisany przed nimi), inaczej `PASS`, potem `Ended`.
- **check-smoke, `Write-RunSteps -Results -Reasons -Begun -Ended -Reason -Ledger`** drukuje po jednej linii na krok, w kolejności `$Steps`. Reguła, po kolei: krok w `-Begun` bez `-Ended` → `FAIL` (bieg przerwany w nim); krok w `-Results` → ten wynik, przy `NOT-APPLICABLE` z kodem z `-Reasons` (pusty = bez powodu); reszta → `COULD-NOT-RUN` z `-Reason`.
- **check-supervise, wyniki:** lokalna funkcja `Save-StepResult -Id <krok> -Found <lista> [-Result <wynik>] [-Reason <kod>]`: bez `-Result` `FAIL` przy co najmniej jednym problemie, inaczej `PASS`; z `-Result` ten wynik i kod w `$stepReasons`. Wywołania (miejsca w Code Map): zaraz po każdym `Complete-Step` kroków 1–16 (`-Found` tego kroku), przed każdym `throw` po nim; w gałęziach `notApplicable` kroków 10, 12 i 14 z `-Result 'NOT-APPLICABLE' -Reason (Get-SuperviseStepReason -Reasons <teksty>)`; w gałęzi `couldNotRun` kroku 11 z `-Result 'COULD-NOT-RUN'` bez powodu. Krok `0`: `$stepResults['0'] = 'PASS'` zaraz po rekordzie `Add-Jsonl` `step = '0 preflight'`. `[void]$stepsBegun.Add('<krok>')` na początku bloku kroków 1–15 (przed `$found = New-Found`), dla `16` jako pierwsza instrukcja `finally`.
- **check-supervise, `Write-RunSteps -Results -Reasons -Begun -NotApplicable -Reason -Ledger`**, reguła po kolei: krok w `-Results` → ten wynik z kodem z `-Reasons`; krok w `-Begun` bez wyniku → `FAIL`; krok w `-NotApplicable` → `NOT-APPLICABLE` bez powodu; reszta → `COULD-NOT-RUN` z `-Reason`.
- Obie funkcje `Write-RunSteps` stoją przed self-testem; ich jedyne wyjście to linie `STEP`; każdy krok ma w nich jawne `Write-StepResult -Id '<krok>' ...` ze stałym tekstem (wzór 3.10, 3.11). Bieg woła `Write-RunSteps` raz, po bloku `finally`, przed `Write-Host ''` (w `check-smoke` po bloku rekordu bramki profilu).
- **Kody powodów** (czyste funkcje, dopasowanie początku tekstu, ordinal; tabela w Design Notes): `Get-SmokeStepReason -Reason <tekst>` i `Get-SuperviseStepReason -Reasons <teksty>` (kod pierwszego tekstu, który go ma). Inny tekst daje pusty kod (bez powodu).
- `Stop-CouldNotRun`: `param([string]$Reason, [string]$StepReason = '')`, potem `Write-RunSteps` z pustymi faktami, `-Reason $StepReason` (w `check-supervise` także `-NotApplicable $stepsNotApplicable`), potem ta sama linia `VERDICT could not run: <Reason>` (żółta jak dziś), potem `exit 2` jako własna instrukcja bloku funkcji (reguła `stop-functions`). Para `$lockReason = Wait-ForegroundLock` / `if ($lockReason) { Stop-CouldNotRun ... }` zostaje obok siebie (`lock-callers`, `lock-required`). Powody: zajęty lock → `lock`; `check-smoke` „MediaStation is already running” → `busy`; `check-supervise` `Get-PreflightReason` → `busy`; każde inne wywołanie → bez powodu.
- Self-testy: `Assert-Case` drukuje przez `Write-CaseResult` (`PASS`, albo `FAIL` z `-Detail` tylko przy FAIL) z jednym ledgerem na bieg; nazwy przypadków zostają; liczniki, linie końcowe (`All self-test cases passed.`/`FAILED: ...` w `check-smoke`, `SELFTEST PASS|FAIL: ...` w `check-supervise`) i kody wyjścia zostają. W `check-smoke` pętla portów `config:` bierze `@(...) | Select-Object -Unique`, aby `-CdpPort` równy końcowi zakresu nie dał dwóch linii o jednej nazwie. Przypadki `steps:` łapią linie przez `& { ... } 6>&1` i sprawdzają je też przez `Get-StepLineProblems -Steps $Steps` (bez problemów). W `check-supervise` `Invoke-SelfTest` zwraca kod przez `exit (Invoke-SelfTest)`: nowy kod w nim nie wypuszcza nic do potoku (`[void]` przy `Add`).
- Przypadek dziecka (wzór 3.11, `Invoke-Case` z `check-browserhost-restart`): folder `<LocalApplicationData>\Temp\ms-<check>-selftest-lock-<guid>` usunięty w `finally`; plik `foreground.lock` z `{"pid": <PID self-testu>, "startedAt": <teraz, 'o'>}`; strażnik `Get-ForegroundLockState -Path <lock> -OwnerPid 0` = `held`, inaczej oba przypadki `FAIL` ze szczegółem `the lock file is not held; the child was not started`. Dziecko: ta edycja (`(Get-Process -Id $PID).Path`), `-File $PSCommandPath -LockPath <lock> -LockWaitMinutes 0 -LogsDir <tmp>\logs -EvidenceDir <tmp>\evidence`, `$ErrorActionPreference = 'Continue'` na czas wywołania. W `check-smoke` dodatkowo `-MediaStation <tmp>\app\MediaStation.exe` (pusty plik, obok pusty `page\runtime.js`) i `LOCALAPPDATA=<tmp>\localappdata` tylko na czas wywołania (przywrócone w `finally`), aby dziecko nie czytało `apps.json` użytkownika.
- `.DESCRIPTION` każdego checku dostaje akapit „Steps (AD-22)” (kroki, reguła wyniku, powody, miejsce linii) i zdanie o liniach `CASE` (w `check-supervise` w miejsce „Every case prints PASS or FAIL.”, w `check-smoke` w `.PARAMETER SelfTest`). Treść kroków nagłówka bez zmian.

**Never:**
- Bez zmiany tego, co krok robi i sprawdza: te same działania, te same problemy i ich teksty, te same nazwy i rekordy w `steps.jsonl`, te same kody wyjścia (0, 1, 2), te same linie `VERDICT ...`, `  - <problem>`, `Evidence:`, `REMARK:` i pliki dowodów. Teksty powodów `notApplicable` bez zmian (kody czytają je).
- Bez przenoszenia instrukcji spoza `try` do `try` i bez nowych `try` w `finally`. Bez zmiany nazwy parametru `$Steps` funkcji `Find-Sequence` w `check-smoke` (przesłania `$Steps` skryptu tylko w niej; nic z niej nie woła `Write-RunSteps`).
- Bez nowego kroku bramki, nowego testu xUnit, zmiany `tools/run-gates.ps1`, `tools/MediaStation.Checks.psm1`, `tools/coverage-map.schema.md`, `tools/check-checks-module.ps1`, `tools/test-coverage-map.ps1`, fikstury `tools/fixtures/check-supervise.fixture.jsonl`, innych checków, `AGENTS.md`, architektury i `deferred-work.md`.
- Bez szwu `-Io` (DW-431), bez zamykania DW-429, DW-430, DW-431, DW-432, DW-433, bez lintu na zagnieżdżone `$steps` (3.22).
- Bez pozycji `covered` i bez `needsPerson` (Design Notes).
- Bez pól `tracker_id`/`remote` i narzędzi trackera.
- Bez żywego checku (bieg bez `-SelfTest`), aplikacji, Edge i niczego na Netflix: live checks off. Dziecko self-testu kończy się na locku, przed czymkolwiek innym. Bez pełnej bramki w etapie dev (Verification).

## I/O & Edge-Case Matrix

Wspólne dla obu self-testów (`-SelfTest`, w 5.1 i w pwsh):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| dzisiejsze przypadki | jak dziś (syntetyczne wpisy, fikstura, sztuczne listy) | po jednej linii `CASE PASS <nazwa>`, nazwy jak dziś: `check-smoke` 37, `check-supervise` 306 | `CASE FAIL <nazwa>` ze szczegółem, linia końcowa porażki, exit 1 |
| `held foreground.lock` | dziecko z zajętym lockiem (Boundaries) | exit 2, dokładnie jedna linia `VERDICT could not run: foreground.lock still held after 0 minutes`, brak `<tmp>\evidence` i `<tmp>\logs` po biegu | inny kod, inna liczba linii albo folder: `CASE FAIL` z wyjściem dziecka |
| `steps: held foreground.lock` | wyjście tego samego dziecka | linie `STEP` dokładnie jak w wierszach „dziecko” niżej, w kolejności `$Steps`, każda przed `VERDICT` | brakująca, podwójna, inna albo późniejsza linia: `CASE FAIL` |

`check-smoke` (6 kroków; fakty jako rekordy `nazwa:status[:tekst]` przez `Add-SmokeStepRecord`; `B` = rozpoczęte, `E` = zakończone; `U` = wynik `user-data`; „pełny” = rekordy `bad arguments`, `unknown app`, `not web`, `error code 13 (portInUse)`, `error code 14 (profileInUse)`, `error code 12 (cdpUnavailable)`, `live instance`, `live run 1`, `live run 2`, wszystkie `pass`, `B` = `E` = 6 kroków, `U` = PASS):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `steps: a full run` | pełny | 6 × `PASS` | inna lista: `CASE FAIL` z listą i oczekiwaną |
| `steps: a problem in one app of step 2` | pełny, `not web:fail` | `2 FAIL`, reszta `PASS` | jw. |
| `steps: one error code not applicable` | pełny, `error code 14 (profileInUse):notApplicable:msedge.exe not found, so there is no browser to hold the profile` | `3 NOT-APPLICABLE` bez powodu, reszta `PASS` | jw. |
| `steps: the error codes blocked by a busy port` | pełny bez trzech `error code ...`, `error codes:notApplicable:port 9233 is already listening` | `3 NOT-APPLICABLE busy`, reszta `PASS` | jw. |
| `steps: the live steps blocked (no Netflix profile)` | pełny bez `live ...`, `live instance` i `live run` `notApplicable:there is no Netflix profile to copy at C:\x` | `4` i `5 NOT-APPLICABLE no-profile`, reszta `PASS` | jw. |
| `steps: the limit screen in the second live run` | pełny, `live run 2:notApplicable:the Netflix limit screen is showing: code 9` | `5 NOT-APPLICABLE limit`, reszta `PASS` | jw. |
| `steps: a failed live run before a not applicable one` | pełny, `live run 1:fail`, `live run 2:notApplicable:<limit>` | `5 FAIL`, reszta `PASS` | jw. |
| `steps: run aborted in step 4` | rekordy kroków 1–3 `pass`; `B` 1–4 i `user-data`; `E` 1–3 i `user-data`; `U` PASS | `1`–`3 PASS`, `4 FAIL`, `5 COULD-NOT-RUN`, `user-data PASS` | jw. |
| `steps: a problem with the user data` | pełny, `U` = FAIL | `user-data FAIL`, reszta `PASS` | jw. |
| `steps: lock` / `steps: busy` | brak faktów, `Reason` `lock` / `busy` | 6 × `COULD-NOT-RUN lock` / `busy` | jw. |
| `step of a record: every record name of the check has its step` | 11 nazw z tabeli Design Notes (w tym `live run`, `live run 1`, `live run 10`) | każda daje swój krok | `CASE FAIL` z nazwą i krokiem |
| `step of a record: an unknown name throws` | `Get-SmokeStepId -Name 'no such record'` | wyjątek | brak wyjątku: `CASE FAIL` |
| `step reason: <...>` (7 przypadków) | teksty z tabeli powodów | kod z tabeli; `msedge.exe not found, ...` → pusty | inny kod: `CASE FAIL` |
| dziecko | zajęty lock | 6 × `STEP <id> COULD-NOT-RUN lock` | jw. |

`check-supervise` (17 kroków; `R` = `$stepResults`, `RR` = `$stepReasons`, `B` = rozpoczęte, `NA` = `-NotApplicable`):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `steps: a full run with -Netflix` | `R` 0–16 PASS, `NA` puste | 17 × `PASS` | `CASE FAIL` z listą |
| `steps: a full run without -Netflix` | `R` 0–11, 13, 15, 16 PASS, 12 i 14 `NOT-APPLICABLE`; `NA` 12, 14 | `12`, `14 NOT-APPLICABLE` bez powodu, reszta `PASS` | jw. |
| `steps: run F not applicable (port busy)` | jw., `R` 10 `NOT-APPLICABLE`, `RR` 10 `busy` | `10 NOT-APPLICABLE busy`, `12`, `14 NOT-APPLICABLE`, reszta `PASS` | jw. |
| `steps: no run scored in step 11` | jw. jak bez `-Netflix`, `R` 11 `COULD-NOT-RUN` | `11 COULD-NOT-RUN` bez powodu, `12`, `14 NOT-APPLICABLE`, reszta `PASS` | jw. |
| `steps: a limit screen in step 12` | `R` 0–11, 13, 15, 16 PASS, 12 i 14 `NOT-APPLICABLE`, `RR` 12 `limit`; `NA` puste | `12 NOT-APPLICABLE limit`, `14 NOT-APPLICABLE`, reszta `PASS` | jw. |
| `steps: a problem in step 7` | jak bez `-Netflix`, `R` 7 FAIL | `7 FAIL`, `12`, `14 NOT-APPLICABLE`, reszta `PASS` | jw. |
| `steps: no package` | `R` 0 PASS, 1 FAIL, 16 PASS; `B` 1, 16; `NA` 12, 14 | `0 PASS`, `1 FAIL`, `2`–`11`, `13`, `15 COULD-NOT-RUN`, `12`, `14 NOT-APPLICABLE`, `16 PASS` | jw. |
| `steps: run aborted in step 5` | `R` 0–4, 16 PASS; `B` 1–5, 16; `NA` 12, 14 | `5 FAIL`, `6`–`11`, `13`, `15 COULD-NOT-RUN`, `12`, `14 NOT-APPLICABLE`, reszta `PASS` | jw. |
| `steps: a cleanup problem` | jak bez `-Netflix`, `R` 16 FAIL | `16 FAIL`, `12`, `14 NOT-APPLICABLE`, reszta `PASS` | jw. |
| `steps: lock` / `steps: busy` | brak wyników, `NA` 12, 14 | 15 × `COULD-NOT-RUN lock` / `busy`, `12`, `14 NOT-APPLICABLE` | jw. |
| `step reason: <...>` (6 przypadków) | teksty i listy z tabeli powodów | kod z tabeli | inny kod: `CASE FAIL` |
| dziecko | zajęty lock, bez `-Netflix` | 15 × `STEP <id> COULD-NOT-RUN lock`, `STEP 12 NOT-APPLICABLE`, `STEP 14 NOT-APPLICABLE` | jw. |

Razem linii `CASE` na edycję: `check-smoke` 59 (37 + 11 + 2 + 7 + 2), `check-supervise` 325 (306 + 11 + 6 + 2).

Żywy bieg (tylko kontrakt, `not-applicable`: live checks off): po jednej linii `STEP` na krok przed pustą linią, `Evidence:` i werdyktem; `run aborted` daje `FAIL` kroku, w którym bieg stanął, i `COULD-NOT-RUN` dalszym krokom przed krokiem sprzątania; problem sprzątania daje `FAIL` kroku `user-data` albo `16`.

</intent-contract>

## Code Map

Numery linii na `3500ec7`.

- `tools/check-install.ps1` (84–135), `tools/check-update.ps1` -- wzór 3.11, bez zmian: zmienne kroków, `Save-StepResult`, `Write-RunSteps` z jawnymi `Write-StepResult`, `Stop-CouldNotRun -StepReason`, przypadki `steps:` (`Get-RunStepLines`, `Assert-StepLines`) i przypadek dziecka w `Invoke-SelfTest`. `check-update` ma `-NotApplicable` (krok `G`), wzór dla kroków 12 i 14 `check-supervise`.
- `tools/MediaStation.Checks.psm1` -- tylko użycie: `Complete-Step` (1565), `Write-StepResult` (1599; rzuca przy złym polu, przy złym kodzie powodu i przy drugiej linii w ledgerze; lista kodów 1581), `Get-StepLineProblems` (1614), `Write-CaseResult` (1661; `-Detail` tylko z FAIL; rzuca przy nazwie z białym znakiem na brzegu i przy drugiej nazwie w ledgerze), `Get-ForegroundLockState`, `Wait-ForegroundLock` (tekst `foreground.lock still held after <n> minutes`, 354), `Get-PreflightReason`, `New-Found` (1540).
- `tools/check-smoke.ps1` (989 linii) -- `.DESCRIPTION` (5–71: kroki 1–5 w 12–45; sprawdzenia końca w 66–67; akapit „Steps (AD-22)” po kodach wyjścia, 71); `.PARAMETER SelfTest` (105–108: zdanie o liniach `CASE`). `$Steps` i zmienne po `Set-ChecksPSModulePath` (131). `Stop-CouldNotRun` (170, dziś jedna linia). `Complete-SmokeStep` (172–182: wywołanie `Add-SmokeStepRecord` na końcu). `Find-Sequence` (386–396, parametr `$Steps`: nie ruszać). Teksty powodów: `Get-CheckBlocker` (350–358), `Get-LiveBlocker` (360–368), `Test-ErrorCode` (522–523, 877–879), `Test-LiveRun` (579–587). Nowe funkcje (`Get-SmokeStepId`, `Get-SmokeStepReason`, `Add-SmokeStepRecord`, `Write-RunSteps`) przed `Invoke-SelfTest` (701). `Invoke-SelfTest` (701–795): `Assert-Case` (704–707), pętla portów (778–781), nowe przypadki przed 792. Preflight: `Stop-CouldNotRun` 804, 807, 808, 815, 818 (bez powodu), 823 (`lock`), 824 (`busy`), 842 (bez powodu). `try` (846): krok `1` 855–859 (`Begun` przed 856, `Ended` po 859); `2` 861–863 (`Begun` przed 862, `Ended` po 863); `3` 865–893 (`Begun` przed 866, `Ended` po 893); `4` i `5` 895–943 (`Begun` `4` przed 896; gałąź blokady 897–899: po dwóch rekordach `Ended` `4`, `Begun` i `Ended` `5`; gałąź żywa: `Ended` `4` po 927, `Begun` `5` przed 931, `Ended` `5` po pętli 942). `catch` 945–947; `finally` 948–957 (`Begun` `user-data` jako pierwsza instrukcja); sprawdzenia danych użytkownika 959–962 (licznik przed nimi, wynik i `Ended` po nich); rekord bramki profilu 964–972; wywołanie `Write-RunSteps` przed 974.
- `tools/check-supervise.ps1` (2871 linii) -- `.DESCRIPTION` (5–139: kroki 0–16 w 10–118; „Every case prints PASS or FAIL.” w 137; akapit „Steps (AD-22)” po kodach wyjścia, 139). `$Steps` i zmienne po `Set-ChecksPSModulePath` (171). `Stop-CouldNotRun` (198). Teksty powodów: `Get-SlowRunNotApplicableReasons` (510–516), `Get-NotApplicableReasons` (1848–1860), krok 12 (2436, 2448, 2451), krok 14 (2602, 2623, 2626). Nowe funkcje (`Save-StepResult`, `Get-SuperviseStepReason`, `Write-RunSteps`) przed `Invoke-SelfTest` (1191). `Invoke-SelfTest` (1191–1700): `Assert-Case` (1194–1198), nowe przypadki przed 1696; `exit (Invoke-SelfTest)` (1702). Preflight 1864–1872 (1865 `lock`, 1872 `busy`); rekord kroku 0 (1890). Kroki w `try` (1912–2797), `Complete-Step` każdego kroku: `1` 1942 (`throw` 1943 po nim), `2` 1962 (`throw` 1963), `3` 2023, `4` 2073, `5` 2097, `6` 2115, `7` 2186, `8` 2250, `9` 2302 (`throw` 2260 przed nim), `10` 2380 (gałąź `notApplicable` 2307–2312), `11` 2412 (`couldNotRun`) i 2414, `12` 2485 (gałęzie `notApplicable` 2418–2422, 2423–2429, 2479–2483), `13` 2596, `14` 2671 (gałęzie `notApplicable` 2601–2606 i 2666–2670), `15` 2793; `catch` 2798–2800; `finally` = krok `16` (2801–2855, `Complete-Step` 2854). Wywołanie `Write-RunSteps` przed 2857.
- `tools/coverage-map.json` -- 23 nowe pozycje na końcu `items` (Design Notes); dzisiejsze 104 bez zmian; ASCII, bez BOM, CRLF.
- `tools/test-coverage-map.ps1` -- tylko odczyt: parametry `-MapPath`, `-InventoryDir`, `-SelfTest` (86 przypadków); linie `FAIL <id>: ...`, `MAP ...`, `MAPTEST PASS|FAIL`; bijekcja z literałów `$Steps` (AST, najwyższy poziom).
- `tools/check-checks-module.ps1` -- tylko odczyt: `$stopCommands` (260), `Get-LooseLockCalls` (285–308), `Get-LooseStopDefinitions` (322–331), `$foregroundChecks` (372–378, w tym `check-smoke.ps1`), `Get-LockGaps` (379–410: pierwsze wywołanie locku na najwyższym poziomie przed pierwszym `Get-Process -Name 'MediaStation'`, stop z `exit 2`).
- `tests/MediaStation.Core.Tests/ConfigValidationTests.cs` (1757–1773: czyta `-CdpPort` z `check-smoke.ps1`), `CoverageMapTestScriptTests.cs` (test mapy na mapie repo w obu edycjach), `CheckInventoryTests.cs`, `RunGatesScriptTests.cs` -- tylko odczyt: testy .NET, które czytają zmieniane pliki.

## Tasks & Acceptance

**Execution:**
- [ ] `tools/check-smoke.ps1` -- `$Steps` i zmienne kroków, `Get-SmokeStepId`, `Get-SmokeStepReason`, `Add-SmokeStepRecord` (wołane z `Complete-SmokeStep`), `Write-RunSteps`, granice kroków (`Begun`/`Ended`), wynik `user-data`, wywołanie po `finally`, `Stop-CouldNotRun -StepReason`, `Assert-Case` na `Write-CaseResult`, `Select-Object -Unique` w pętli portów, 22 nowe przypadki, `.DESCRIPTION` i `.PARAMETER SelfTest` -- protokół kroków i `CASE` (AD-22).
- [ ] `tools/check-supervise.ps1` -- `$Steps` i zmienne kroków, `Save-StepResult`, `Get-SuperviseStepReason`, `Write-RunSteps`, wpisy do `$stepsBegun` i wywołania `Save-StepResult` na granicach 17 kroków, wywołanie po `finally`, `Stop-CouldNotRun -StepReason` (`lock`, `busy`), `Assert-Case` na `Write-CaseResult`, 19 nowych przypadków, `.DESCRIPTION` -- jw.
- [ ] `tools/coverage-map.json` -- 23 pozycje z tabeli Design Notes -- bijekcja kroków w teście mapy (R1).
- [ ] Ten plan -- liczby „po” z faktycznych biegów i zapis poleceń -- dowód.

**Acceptance Criteria:**
- Given gałąź z tą zmianą, when self-test każdego z dwóch checków biegnie w 5.1 i w pwsh, then exit 0, liczba linii `CASE PASS` 59 i 325, każda nazwa raz, 0 `CASE FAIL`, żadnej linii, która zaczyna się od `PASS ` albo `FAIL `, a przypadki `steps:`, `step of a record:`, `step reason:` i przypadki dzieci są `PASS`.
- Given ta sama gałąź, when biegnie polecenie AST z `## Verification` na dwóch checkach, then każdy ma `declarations=1`, kroki jak w Boundaries, `missing=[]` i `ASTSTEPS PASS`, exit 0; when to samo biegnie na `check-smoke` z `-Replace "Write-StepResult -Id 'user-data'" -With "Write-StepResult -Id 'x'"`, then `missing=[user-data]`, `ASTSTEPS FAIL`, exit 1.
- Given ta sama gałąź, when biegnie `tools/check-checks-module.ps1 -NoDesktop` w pwsh i w 5.1, then exit 0 i `All module cases passed.`; reguły `stop-functions`, `lock-callers` i `lock-required` zielone.
- Given ta sama gałąź i inwentarz `3.11-merge-gate\inventory`, when biegnie `tools/test-coverage-map.ps1` na mapie repo w 5.1 i w pwsh, then exit 0, `MAP covered=2 live-only=110 gap=15`, `MAPTEST PASS`; `tools/test-coverage-map.ps1 -SelfTest` w obu edycjach daje `SELFTEST PASS: 86 cases`, exit 0.
- Given ten sam inwentarz i kopie mapy w folderze tymczasowym, when kopia nie ma pozycji `check-supervise#9`, ma dodatkową pozycję `check-smoke#6` albo ma pozycję `check-supervise#6` bez `owner`, then test mapy daje exit 1 i jedną linię `FAIL` z tym id (`the step has no item in the map`, `the item has no step in a $Steps declaration`, `a gap item needs an owner`); kopia bez zmian daje exit 0.
- Given ta sama gałąź, when biegnie raz polecenie `dotnet test` z `## Verification` (filtr `Category!=Desktop` i cztery klasy, które czytają zmieniane pliki), then exit 0, 0 testów czerwonych, 0 pominiętych; pełne wyjście w `3.12-dev-test-1.log`.
- Given biegi self-testów z AC 1, when porównać czas z biegami planu (`check-smoke` 0,8 s i 1,0 s; `check-supervise` 14,1 s i 12,9 s), then każdy rośnie najwyżej o ok. 5 s; więcej dev zapisuje w planie dla Epic Leada (nie porażka ticketu).

## Implementation Notes

Etap dev (bmad-build-auto, `3.12 full`), 2026-12-04, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `3500ec7c62184896d29a5be4c08a80ad380846c2`. Commity: `363ba33d2929ea4ceaedc21eee4df360d7e2dada` (kod i mapa), `5d7c54a539a074dd56c2354fd1223de32bd9f39b` (dwie poprawki z przeglądu, tylko komentarze).

Pliki:
- `tools/check-smoke.ps1`: `$Steps` (6 kroków), zmienne kroków, `Get-SmokeStepId`, `Get-SmokeStepReason`, `Add-SmokeStepRecord` (wołane z `Complete-SmokeStep` jako ostatnia instrukcja), `Write-RunSteps` z sześcioma jawnymi `Write-StepResult`, `Begun`/`Ended` na granicach kroków `1`–`5` i `user-data`, wynik `user-data` z licznika `$failures`, `Stop-CouldNotRun -StepReason` (`lock`, `busy`), `Assert-Case` na `Write-CaseResult`, `Select-Object -Unique` w pętli portów, 22 nowe przypadki (11 `steps:`, 2 `step of a record:`, 7 `step reason:`, 2 dziecka), `.DESCRIPTION` i `.PARAMETER SelfTest`.
- `tools/check-supervise.ps1`: `$Steps` (17 kroków), zmienne kroków i `$stepsNotApplicable`, `Save-StepResult`, `Get-SuperviseStepReason`, `Write-RunSteps` z 17 jawnymi `Write-StepResult`, `Begun` kroków 1–16, 17 wywołań `Save-StepResult` po `Complete-Step` (w tym 6 gałęzi `NOT-APPLICABLE` kroków 10, 12, 14 i gałąź `COULD-NOT-RUN` kroku 11), krok `0` PASS po rekordzie preflightu, `Stop-CouldNotRun -StepReason`, `Assert-Case` na `Write-CaseResult`, 19 nowych przypadków (11 `steps:`, 6 `step reason:`, 2 dziecka), `.DESCRIPTION`.
- `tools/coverage-map.json`: 23 pozycje z tabeli Design Notes (21 `live-only`, 2 `gap`), tekst `reason` i `owner` wzięte z tabeli programowo, bez ręcznego przepisywania.

Decyzje dev (auto):
- Krok 11 w `check-supervise`: gałąź `else { Complete-Step ... }` stała się blokiem z dwiema instrukcjami (`Complete-Step`, `Save-StepResult`); gałąź `couldNotRun` dostała `Save-StepResult -Result 'COULD-NOT-RUN'` po `Complete-Step`. To samo dla kroku 14 (`else { ... }` jako blok). Zachowanie kroków bez zmian.
- Wywołania `Save-StepResult` w gałęziach `NOT-APPLICABLE` kroków 10, 12 i 14 stoją po linii `$remarks.Add(...)` albo `Note ...` gałęzi, przed `Complete-Step` kolejnych kroków. Krok 12 w gałęzi `-not $Netflix` używa tekstu `not requested (-Netflix)` (kod pusty), w gałęzi `$netflixReasons` listy tekstów, w gałęzi `$naReason` jednego tekstu.
- Okablowanie żywego biegu (`Begun`, `Ended`, `Save-StepResult`, powody przy `Stop-CouldNotRun`, nazwy rekordów) sprawdza jednorazowy skrypt AST `%TEMP%\mediastation-briefs\3.12-wiring.ps1` (log `3.12-dev-wiring.log`, `WIRING PASS`). To nie jest test w repo (DW-431, 3.22). Bez nowego wpisu DW.
- Bieg `dotnet test` z planu dał exit 8 przy 349 zielonych testach (zob. Verification): `MediaStation.App.Tests` nie ma testu pasującego do filtra, więc jego asembler zgłasza `Zero tests ran`. Powtórny bieg z `--project tests/MediaStation.Core.Tests` użytkownik odrzucił, więc go nie wykonałem. Decyzja jest w `Open` handoffu.

## Plan Change Log

## Review Triage Log

### 2026-12-04 — Review pass
- verdicts: 24 findings — high 0, medium 0, low 17, false 7, maybe-false 0
- findings:
  - `[low]` `[reject]` (blind) Lista kroków powtórzona jako jawne wywołania `Write-StepResult` obok `$Steps` — jawne wywołania wymaga Boundaries (wzór 3.10, 3.11), a strażnik AST (`ASTSTEPS`) i przypadki `steps:` łapią brak albo nadmiar linii; zmiana na pętlę łamie regułę strażnika.
  - `[low]` `[reject]` (blind) Rusztowanie self-testów (`Get-RunStepLines`, `Assert-StepLines`, przypadek dziecka) skopiowane między checkami — wspólne helpery należą do modułu, a Never zabrania zmiany `MediaStation.Checks.psm1`; kopie różnią się celowo (smoke ma własny `LOCALAPPDATA` i pusty exe).
  - `[low]` `[reject]` (blind) Kody powodów zależą od początków tekstów, które testy biorą z kopii — decyzja planu (Design Notes): zmiana tekstu w kodzie daje kod pusty, nie inny; teksty producentów zostają bez zmiany (Never), a wspólne stałe zmieniłyby kod kroków.
  - `[low]` `[reject]` (blind) Nazwy rekordów `Complete-SmokeStep` nie są sprawdzane względem skryptu w teście repo — sprawdza je jednorazowy skrypt AST z Verification (`WIRING PASS`); test w repo to 3.22 (DW-431).
  - `[low]` `[reject]` (blind) Reguła „pierwszy powód” różni się w obu checkach — jest zapisana w Boundaries dokładnie tak (smoke: kod pierwszego rekordu `NOT-APPLICABLE`; supervise: pierwszy tekst z kodem); w `check-smoke` dwa rekordy `NOT-APPLICABLE` jednego kroku o różnych powodach nie zdarzają się (blokada 3 i 4 to jeden rekord, a pętla 5 kończy się na pierwszym).
  - `[low]` `[reject]` (blind) Krok 14 gubi przyczynę kroku 12 — Design Notes mówią wprost: tekst `step 12 did not run ...` daje kod pusty.
  - `[low]` `[reject]` (blind) Instrukcje przed `try` i bez ochrony w `finally` mogą rzucić bez linii `STEP` — opisane w Design Notes (ten sam kształt co 3.8–3.11); Never zabrania przenoszenia instrukcji do `try`.
  - `[low]` `[reject]` (blind) Ścieżka `busy` w `Stop-CouldNotRun` nie ma przypadku dziecka — plan wybiera tylko ścieżkę `lock` (pozostałe: szew `-Io`, DW-431 zostaje otwarty); dziecko z procesem `MediaStation` na tej maszynie byłoby ryzykowne.
  - `[low]` `[patch]` (blind) `Select-Object -Unique` w pętli portów bez komentarza — dodany komentarz nad pętlą w `check-smoke.ps1` (commit `5d7c54a`).
  - `[low]` `[patch]` (blind) Nagłówki nie mówią, że mapa ma pozycję dla każdego kroku — dodane zdanie w akapitach „Steps (AD-22)” obu checków (commit `5d7c54a`).
  - `[low]` `[reject]` (blind) Dwie luki mapy (`check-supervise#2`, `#6`) powtarzają prozę, a `#0` jest `live-only` mimo opisu self-testu — pozycje są z tabeli Design Notes (przegląd testów przez Explore); właściciel luk to `epic-luki-mapy`, status `live-only` znaczy, że żaden test bez pulpitu nie sprawdza obserwacji kroku.
  - `[low]` `[reject]` (edge) Wyjątek przed `Begun('1')` (na przykład `Copy-Item`) daje wszystkie kroki `COULD-NOT-RUN` przy werdykcie `FAIL` — miejsce `Begun` jest w Boundaries i Code Map; krok niezaczęty to `COULD-NOT-RUN` wg reguły `Write-RunSteps`, a werdykt niesie `run aborted`.
  - `[low]` `[reject]` (edge) Wyjątek w `Stop-AllOfCheck` po `Save-StepResult` zostawia krok `PASS` — Boundaries każe wołać `Save-StepResult` zaraz po `Complete-Step`; wyjątek kończy bieg w `catch` z `run aborted`, więc werdykt jest `FAIL`, a krok już ocenił swoje sprawdzenia.
  - `[low]` `[reject]` (edge) Pierwszy rekord `NOT-APPLICABLE` bez kodu blokuje kod następnego — to samo co wiersz 5, reguła z Boundaries.
  - `[low]` `[reject]` (verification-gap) `Stop-CouldNotRun` `busy` bez testu — to samo co wiersz 8.
  - `[low]` `[reject]` (verification-gap) `Save-StepResult` nigdy nie biegnie w teście — dodanie przypadków zmieniłoby liczbę `CASE` (325) z AC 1 i macierzy, czyli plan; funkcja ma dwie linie, a jej wywołania sprawdza skrypt AST (`WIRING PASS`).
  - `[low]` `[reject]` (verification-gap) Dopasowanie powodów sprawdzane na kopiach tekstów — to samo co wiersz 3.
  - `[false]` `[reject]` (verification-gap, other) `Write-CaseResult` rzuca przy duplikacie nazwy, a self-test mógł mieć duplikaty — oba self-testy biegną w obu edycjach z 59 i 325 wierszami `CASE PASS` i 0 powtórzonych nazw (komenda `sort | uniq -d`).
  - `[false]` `[reject]` (verification-gap, other) Okablowanie żywych ścieżek nie ma strażnika w bramce — fakt znany (nagłówek testu mapy, 3.22); to nie błąd tej zmiany, a okablowanie sprawdza jednorazowy skrypt AST.
  - `[false]` `[reject]` (intent) „Komentarz nad tabelą wpisów 7–19” nie jest w diffie — to zakres z opisu ticketu (`tickets.toml`), nie plik kodu; ticket nie każe go zmieniać.
  - `[false]` `[reject]` (intent) Nic w diffie nie sprawdza zgodności ID mapy z `$Steps` — robi to test mapy (`tools/test-coverage-map.ps1`, bijekcja): `MAP covered=2 live-only=110 gap=15`, `MAPTEST PASS` i trzy kopie z jednym błędem dają exit 1.
  - `[false]` `[reject]` (intent) Wszystkie pozycje `check-smoke` są `live-only` — decyzja planu: żaden test bez pulpitu nie sprawdza całej obserwacji kroku (przegląd testów przez Explore).
  - `[false]` `[reject]` (intent) Krok `user-data` jest dodatkiem diffu — nagłówek `check-smoke` opisuje te sprawdzenia („At the end the check proves...”); to nazwanie istniejącego sprawdzenia (Design Notes).
  - `[false]` `[reject]` (intent) Protokół jest zebrany w jednym `Write-RunSteps` na końcu, nie rozproszony po krokach — to wzór 3.10 i 3.11 i opis w Boundaries (jedna lokalna, czysta funkcja z faktów biegu).

## Design Notes

**Decyzje (2026-12-04 (auto), Plan 3.12, ran on ALDER):**
- `check-smoke`: kroki to numery 1–5 nagłówka i krok `user-data` (akapit nagłówka „At the end the check proves...”: hash `config\` użytkownika, brak wpisu `start` procesu checku w logu użytkownika, brak `<tmp>`). Nagłówek je opisuje, więc to nazwanie istniejącego sprawdzenia, nie nowy krok (wzór kroku `log` w checkach browserhosta i kroku sprzątania w 3.9 i 3.11). Bez kroku `0`: nagłówek go nie ma, a preflight kończy się `could not run` przed każdym krokiem.
- `check-supervise`: kroki to numery `0`–`16` nagłówka; `0` to preflight z rekordem `0 preflight`, `16` to `finally` (wzór 3.11). Opis ticketu mówi o „sześciu miejscach z numerami kroków”; nagłówek ma listę 17 kroków `0`–`16`, a kod ma dla każdego z nich jeden rekord (`0 preflight` i 16 nazw `Complete-Step` albo rekordów `notApplicable` z numerem na początku), więc kroki to ta lista.
- `check-smoke` łączy kilka rekordów w jeden krok (krok 2: dwa, krok 3: trzy albo jeden, krok 5: jeden na bieg). Wynik kroku z rekordów w `Complete-SmokeStep` przez mapę nazwa → krok, bo ta funkcja jest lokalna: jedno miejsce zamiast wywołania po każdym rekordzie; self-test sprawdza mapę dla każdej nazwy. `FAIL` wygrywa z `NOT-APPLICABLE`, a ten z `PASS` (ta sama kolejność co werdykt: problem → exit 1, inaczej „not applicable” → exit 2). Krok rozpoczęty i niezakończony to `FAIL` także przy części rekordów `PASS` (bieg przerwany w kroku).
- Kody powodów z zamkniętej listy modułu tylko tam, gdzie tekst jednoznacznie należy do kodu; inny tekst daje `NOT-APPLICABLE` bez powodu (AD-22 dopuszcza brak powodu; wzór 3.11). Kody czytają dzisiejsze teksty po ich początku, więc zmiana tekstu w kodzie zmienia kod na pusty, nie na inny. Teksty i kody:

| Check | Początek tekstu (dziś w kodzie) | Kod |
|---|---|---|
| `check-smoke` | `foreground.lock still held` (`Get-CheckBlocker` przez `Wait-ForegroundLock`) | `lock` |
| `check-smoke` | `port <n> is already listening` | `busy` |
| `check-smoke` | `a browser already holds ` | `busy` |
| `check-smoke` | `there is no Netflix profile to copy` | `no-profile` |
| `check-smoke` | `the Netflix limit screen is showing` | `limit` |
| `check-smoke` | `no Netflix session` | `no-session` |
| `check-smoke` | inne (`msedge.exe not found, ...`, `the browser of the check did not start: ...`, `the setup of the case failed: ...`) | pusty |
| `check-supervise` | `port <n> is busy` (kroki 10 i 12) | `busy` |
| `check-supervise` | `no profiles\netflix in the data of the user` | `no-profile` |
| `check-supervise` | `Netflix shows its screen limit` (kroki 12 i 14) | `limit` |
| `check-supervise` | inne (`Edge is not installed`, `the profile could not be copied: ...`, `no pageHello within 60 s ...` (logowanie, limit albo strona; niejednoznaczne), `not requested (-Netflix)`, `step 12 did not run ...`) | pusty |

  Przypadki `step reason:` w `check-supervise`: `port 9233 is busy` → `busy`; `no profiles\netflix in the data of the user (nothing to copy)` → `no-profile`; `Netflix shows its screen limit; the check did not touch the page` → `limit`; `Edge is not installed` → pusty; `no pageHello within 60 s of OK (login, a limit screen or the page did not load); nothing was done on the page` → pusty; lista `Edge is not installed`, `port 9239 is busy` → `busy` (pierwszy tekst z kodem).
- Bez `-Netflix` kroki 12 i 14 to `NOT-APPLICABLE` bez powodu, także na wyjściu `could not run` (wzór kroku `G` w 3.11). `could not run` kroku 11 (żaden bieg nie oceniony) to `COULD-NOT-RUN` bez powodu.
- Przypadek dziecka jest tani i deterministyczny. W `check-supervise` lock to pierwszy krok preflightu, a przed nim bieg nic nie tworzy. W `check-smoke` przed lockiem stoją: sprawdzenie exe i `page\runtime.js` (dziecko dostaje puste pliki), odczyt `apps.json` użytkownika (dziecko ma `LOCALAPPDATA` w folderze tymczasowym, więc pliku nie ma) i porty z niego; nic nie powstaje przed lockiem (`$tmp` i folder dowodów powstają po nim). Lock z żywym obcym PID-em i `-LockWaitMinutes 0` daje od razu `foreground.lock still held after 0 minutes` (sprawdzone w 3.11: ok. 35 ms). To pokrywa ścieżkę `lock` z DW-431 dla tych dwóch checków; DW-431 zostaje otwarty (inne ścieżki, szew `-Io`).
- Instrukcje przed `try` i niechronione instrukcje w `finally` mogą rzucić i zakończyć bieg bez linii `STEP` (ten sam kształt co 3.8–3.11; Never zabrania przenoszenia). Okablowanie żywego biegu (miejsca `Begun`, `Ended`, `Save-StepResult`, kody przy `Stop-CouldNotRun`) nie ma testu w repo poza przypadkiem dziecka (ten sam powód co `deferred` 1 w 3.11: DW-431, 3.22). Dev sprawdza je raz poleceniem AST (Verification). Bez nowego wpisu DW.
- Status pozycji (przegląd testów przez subagenta Explore, tylko odczyt; reguła z 3.8–3.11): `covered` tylko wtedy, gdy test bez pulpitu sprawdza całą obserwację kroku: tu żaden (prawdziwe procesy `--smoke`, Edge, WebView2, Harmonogram zadań, konto Netflix, foldery użytkownika). Najbliżej są `check-smoke#1` i `#2` (StartDecisionTests, CliArgsTests, SmokeModeTests na fałszywej konfiguracji), ale nie sprawdzają kodu wyjścia procesu ani pliku logu. `gap`: `check-supervise#2` (ten sam przypadek co `check-install#2`) i `check-supervise#6` (naprawa złego `install.json` przez drugie `install.ps1`, przypadek bliski `check-install#3`). Brak `needsPerson`: żaden krok nie czeka na człowieka. Właściciel luk: `epic-luki-mapy`. Klasy z powodów istnieją i nie mają cechy `Desktop` (sprawdził subagent).
- `run` pozycji: `tools/check-smoke.ps1 -Publish` (check czyta publikację Release; `-Publish` daje publikację z tego SHA) i `tools/check-supervise.ps1 -Netflix` (jeden bieg z wszystkimi krokami, AD-22: „każdy check biegnie najwyżej raz na bieg”).
- Czas bramki: po jednym dziecku na check i edycję (każde ok. 1–3 s) i przypadki w procesie (milisekundy): krok `selftests` ok. +10 s. Etap dev nie uruchamia bramki (brief); Epic Lead mierzy czas w bramce scalającej. Oczekiwane linie tej bramki: `RUNNER selftest passed=1722` (954 + 2 × (59 + 325)), `MAP covered=2 live-only=110 gap=15`, reszta jak w `3.11-merge-gate.log`.

**Mapa nazw rekordów `check-smoke` → krok** (`Get-SmokeStepId`; nazwy z `Complete-SmokeStep -Name`):

| Nazwa rekordu | Krok |
|---|---|
| `bad arguments` | `1` |
| `unknown app`, `not web` | `2` |
| `error code 13 (portInUse)`, `error code 14 (profileInUse)`, `error code 12 (cdpUnavailable)`, `error codes` | `3` |
| `live instance` | `4` |
| `live run`, `live run <n>` (n = 1..10) | `5` |
| (sprawdzenia danych użytkownika po `finally`, bez rekordu) | `user-data` |

**Pozycje mapy** (`reason` dokładnie ten tekst, ASCII; `owner` tylko przy `gap`; `run` jak wyżej):

| id | status | `reason` |
|---|---|---|
| `check-smoke#1` | live-only | two real --smoke processes with a blank app id and an app id with a space, their exit code 2 and the one invalidArguments entry in the log of the data root of the check; StartDecisionTests and CliArgsTests check the kebab-case reason and that the mutex is not asked on fakes |
| `check-smoke#2` | live-only | two real --smoke processes on the apps.json of the check, their exit code 8, the one smokeReport in the log and no new browser on a profile of the check; SmokeModeTests check the report, the code 8 and that no host is made for unknownApp and notWebApp, SmokeFlowTests the rejected report on fakes |
| `check-smoke#3` | live-only | a real listener on the CDP port, a real Edge that holds the profile and a real Edge started with remote debugging off, the exit codes 13, 14 and 12 and the browsers left after each run; SmokeModeTests, SmokeFlowTests and BrowserHostTests check the error code, the report, the stop and cdpUnavailable with browserVersion on fakes, BrowserPreflightTests the lockfile and listener checks, and the self-test checks Get-ErrorCodeRunProblems on synthetic entries |
| `check-smoke#4` | live-only | the real instance mutex held by a running main instance, the real --smoke process that exits 3 with no browser and the main instance alive with no appLaunch; StartDecisionTests and SingleInstanceTests check the rejection with mode smoke and the bad arguments before the mutex on fakes |
| `check-smoke#5` | live-only | the real Netflix account on a copy of the user's profile, DRM, playback at 1080p or more, the pause, the back and the profile gate in a real Edge; SmokeFlowTests, SmokeModeTests and BrowserHostTests check the flow, the report, the quality gate and the browser versions on fakes, the tests in web/page/drivers/netflix and web/page/runtime the page side on fixtures |
| `check-smoke#user-data` | live-only | the user's real config folder and log and the temp folder of the check after the run; no test reads them, and the self-tests of check-install and check-supervise check Get-UserLogStartProblems only on artificial data |
| `check-supervise#0` | live-only | the real state of the machine before the run (foreground.lock, the instance mutex, a running MediaStation.exe, and with -Netflix the Netflix profile, Edge and port 9239); the self-test checks Get-PreflightReason on artificial process lists |
| `check-supervise#1` | live-only | builds two packages with tools/package.ps1 (dotnet publish, minutes) and the stand-in app with dotnet build; no test runs package.ps1, ReleaseWorkflowTests reads only its text |
| `check-supervise#2` | gap (`epic-luki-mapy`) | the same tools/install.ps1 run with -DataRoot as check-install#2: no test runs a good install (the version folder, install.json, the data folders), and the supervisor needs the install.json and the task that it writes; the shape of the task needs the real Task Scheduler |
| `check-supervise#3` | live-only | the real task, supervisor and children killed three times, the backoff on the clock and the restarted child that adopts the real stand-in window; SupervisorRunTests, SupervisorBackoffTests, ReadinessSignalTests, ShellBridgeTests, NativeAppHostTests, NativeAppLoopTests and SuperviseStartInfoTests check the restart, the backoff reset by readiness, the adoption, one child at a time and the exit code on fakes |
| `check-supervise#4` | live-only | a real WebView2 that cannot start on a data folder that is a file, no real dialog window and the real restarts with a rising backoff; ShellStartFailureTests check the exit 5 without a dialog under a supervisor, SupervisorRunTests and SupervisorBackoffTests the rising backoff on fakes |
| `check-supervise#5` | live-only | a real named event that holds the name of the instance mutex, the real child that exits 3 and the task result 3; SingleInstanceTests check mutexUnavailable on a real event, StartDecisionTests the rejection and SupervisorRunTests that code 3 is passed on with no restart on fakes |
| `check-supervise#6` | gap (`epic-luki-mapy`) | no test runs tools/install.ps1 again over an installed version to repair an invalid install.json (the case of check-install#3); DataRootResolutionTests, InstallFileReaderTests and CompositionRootStartupOrderTests check the exit 10 before the log on fakes and in the source, the task result 10 needs the real Task Scheduler; a test with a small zip and a stand-in for the task registration can check the repair |
| `check-supervise#7` | live-only | real WebView2 renderer and browser processes killed by parentage, the reload, the exit 11 and the restart by the real supervisor; ShellRecoveryTests check the reload or exit decision and its reasons, SupervisorRunTests and SupervisorBackoffTests the restart and its attempt on fakes |
| `check-supervise#8` | live-only | the real stand-in killed in Foreground and after an adoption in Background, the warn appStateChanged to failed and no restart of the real child; OrchestratorLoopTests, OrchestratorFailureTests and NativeAppHostTests check the one warning entering Failed with cause ProcessExited and the exit fact on fakes |
| `check-supervise#9` | live-only | a real WebView2 without the shell document, navigationFailed and webView2StartFailed of real children with no dialog and the restarts until the file is back; ShellRecoveryTests, ShellNavigationPolicyTests, ShellStartFailureTests, ShellBridgeTests and SupervisorRunTests check the start failure, the logged failure, the exit 5, no snapshot before ready and the restart on fakes |
| `check-supervise#10` | live-only | a real Edge of the check adopted by two real children while a CDP Fetch interceptor holds the start page, then OK and Back in the adoption window; BrowserHostTests, OrchestratorAdoptionWindowTests, OrchestratorAdoptionPendingTests and OrchestratorLoopAdoptionWindowTests check the navigation of the foreign document, the adoption window and the info levels on a fake transport |
| `check-supervise#11` | live-only | the warn and error entries of the real runs K, W, U, R, A, L and F; OrchestratorLoopTests, SupervisorRunTests, ShellStartFailureTests and UpdaterTests check the level of each entry on fakes, and the self-test checks Get-LevelProblems and the 403 and 429 exception on fixture logs |
| `check-supervise#12` | live-only | the real Netflix page on a copy of the user's profile, adopted by a restarted child in a real Edge; BrowserHostTests check appAdopted, probeExisting adopted, adoptionProbed and the ready session on a fake transport |
| `check-supervise#13` | live-only | the real handoff from N to N+1 (the apply-version processes, the task repointed in the real Task Scheduler, the new supervisor outside the job of the task and the stand-in adopted); SupervisorRunTests, SupervisorRunHandoffTests, SupervisorHandoffTests, SupervisorHandoffPlatformTests, ApplyVersionModeTests, ApplyVersionRequestWatcherTests, ApplyVersionTargetTests, ApplyUpdateExecutorTests and OrchestratorApplyUpdateTests check each part on fakes |
| `check-supervise#14` | live-only | a real handoff from N+1 back to N while the real Netflix page of a copy of the user's profile runs, and its adoption by the new child; SupervisorRunTests, SupervisorHandoffTests and BrowserHostTests check the handoff with rollback-to and the adoption on fakes |
| `check-supervise#15` | live-only | three real crashes of N+2 before readiness, the rollback by the real supervisor, the task repointed in the real Task Scheduler and the version folders deleted on disk; SupervisorRunProbationTests, RollbackPolicyTests, RejectedVersionsTests, VersionCleanupTests, VersionFolderStoreTests and DebugCrashTests check the probation, the rejected list, the cleanup and the crash switch on fakes and a temporary folder |
| `check-supervise#16` | live-only | the real task, processes and folders of this run, the certificate stores, the Edge policies and the user's config, profiles and log after it; the self-test checks Get-UserLogStartProblems on artificial data |

Razem 21 `live-only` i 2 `gap`. Mapa po zmianie: 127 pozycji, `MAP covered=2 live-only=110 gap=15`.

**Liczby kroków i przypadków** (przed: biegi planu na `3500ec7`, logi `3.12-plan-test-1..4.log`; „po” wypełnia dev z faktycznych biegów):

| Check | Kroki przed | Kroki po (plan) | Przypadki przed (5.1 i 7) | Przypadki po (plan) |
|---|---|---|---|---|
| `check-smoke` | 0 (bez `$Steps`; nagłówek 1–5 i sprawdzenia końca) | 6 (dev: AST `steps=[1,2,3,4,5,user-data]`) | 37 (`PASS <przypadek>`), 0 `CASE` | 59 (`CASE PASS`; dev: 59 w 5.1 i 59 w pwsh, 0 `CASE FAIL`) |
| `check-supervise` | 0 (bez `$Steps`; nagłówek 0–16) | 17 (dev: AST `steps=[0..16]`) | 306, 0 `CASE` | 325 (dev: 325 w 5.1 i 325 w pwsh, 0 `CASE FAIL`) |

## Verification

**Commands:** (każde z kodem wyjścia i commitem w planie; logi w `%TEMP%\mediastation-briefs\`; pełne wyjście każdego biegu testów do `3.12-dev-test-<k>.log`, każdy czerwony test w planie)
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/<check>.ps1 -SelfTest` i `pwsh -NoProfile -ExecutionPolicy Bypass -File tools/<check>.ps1 -SelfTest` dla `check-smoke` i `check-supervise`, każde wyjście do `3.12-dev-test-<k>.log` -- expected: AC 1 i AC 7 (liczyć linie `CASE PASS`, `CASE FAIL`, `PASS `, `FAIL `, `STEP `, powtórzone nazwy; czas biegu).
- Polecenie AST (`%TEMP%\mediastation-briefs\3.11-ast-steps.ps1`, zapisane przez etap planu 3.11): `pwsh -NoProfile -File $env:TEMP\mediastation-briefs\3.11-ast-steps.ps1 -Files tools/check-smoke.ps1,tools/check-supervise.ps1`, to samo w `powershell -NoProfile -ExecutionPolicy Bypass`, i przypadek ujemny `... -Files tools/check-smoke.ps1 -Replace "Write-StepResult -Id 'user-data'" -With "Write-StepResult -Id 'x'"` -- expected: AC 2.
- Jednorazowe sprawdzenie okablowania (AST, skrypt dev w `%TEMP%\mediastation-briefs\3.12-wiring.ps1`, log `3.12-dev-wiring.log`): w `check-supervise` po każdym `Complete-Step` kroków 1–16 stoi `Save-StepResult` z tym samym krokiem, a każde `Begun` pasuje do `$Steps`; w `check-smoke` każda nazwa `Complete-SmokeStep -Name` (stała albo szablon `live run $n`/`live run $Index`, `error code $Code ...`) ma krok w `Get-SmokeStepId`, a każdy krok 1–5 ma jedno `Begun` i co najmniej jedno `Ended`; każde `Stop-CouldNotRun` ma powód z Boundaries -- expected: brak odstępstw (zapis w planie, nie test w repo).
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` -- expected: AC 3.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/test-coverage-map.ps1 -InventoryDir $env:TEMP\mediastation-briefs\3.11-merge-gate\inventory`, to samo w `pwsh`, oraz `tools/test-coverage-map.ps1 -SelfTest` w obu edycjach -- expected: AC 4.
- W pwsh: `$inv = "$env:TEMP\mediastation-briefs\3.11-merge-gate\inventory"; $t = Join-Path $env:TEMP ('3.12-map-' + [guid]::NewGuid().ToString('N')); New-Item -ItemType Directory $t | Out-Null; $src = Get-Content tools/coverage-map.json -Raw; $a = $src | ConvertFrom-Json; $a.items = @($a.items | Where-Object { $_.id -cne 'check-supervise#9' }); [IO.File]::WriteAllText("$t\a.json", ($a | ConvertTo-Json -Depth 10)); $b = $src | ConvertFrom-Json; $b.items = @($b.items) + @([pscustomobject]@{ id = 'check-smoke#6'; status = 'live-only'; reason = 'x'; run = 'tools/check-smoke.ps1' }); [IO.File]::WriteAllText("$t\b.json", ($b | ConvertTo-Json -Depth 10)); $d = $src | ConvertFrom-Json; ($d.items | Where-Object { $_.id -ceq 'check-supervise#6' }).PSObject.Properties.Remove('owner'); [IO.File]::WriteAllText("$t\d.json", ($d | ConvertTo-Json -Depth 10)); Copy-Item tools/coverage-map.json "$t\c.json"; foreach ($f in 'a','b','d','c') { pwsh -NoProfile -File tools/test-coverage-map.ps1 -MapPath "$t\$f.json" -InventoryDir $inv; "exit $f=$LASTEXITCODE" }; Remove-Item $t -Recurse -Force` -- expected: AC 5 (`a`, `b`, `d` exit 1 z jedną linią `FAIL` o tym id i `MAPTEST FAIL: 1 problems`; `c` exit 0 i `MAPTEST PASS`).
- `dotnet test MediaStation.slnx --filter "Category!=Desktop&(FullyQualifiedName~CoverageMapTestScriptTests|FullyQualifiedName~ConfigValidationTests|FullyQualifiedName~CheckInventoryTests|FullyQualifiedName~RunGatesScriptTests)" *> $env:TEMP\mediastation-briefs\3.12-dev-test-1.log` -- raz, po ostatnim commicie kodu; jedyny bieg `dotnet test` tego stanu w etapie dev -- expected: AC 6. Pełnej bramki dev nie uruchamia (brief: bramka ok. 20 min); uruchamia ją Epic Lead przy scaleniu (oczekiwane linie w Design Notes, „Czas bramki”). Gdy dev zmieni coś poza `tools/check-smoke.ps1`, `tools/check-supervise.ps1` i `tools/coverage-map.json`, uruchamia bramkę raz ze świeżym `-Ref` (folder `<ref>-gate` nie istnieje przed biegiem, DW-421).

**Live (not-applicable: live checks off):**
- Pełny żywy bieg `check-smoke` (6 linii `STEP` przed `Evidence:`; `NOT-APPLICABLE limit`/`no-session`/`no-profile`/`busy` przy blokadach i ekranach Netflixa; `FAIL user-data` przy problemie danych użytkownika; `COULD-NOT-RUN busy` przy działającym MediaStation): `not-applicable`, powód `live checks off`.
- Pełny żywy bieg `check-supervise` z `-Netflix` i bez niego (17 linii `STEP`; `12` i `14 NOT-APPLICABLE` bez `-Netflix`; `10 NOT-APPLICABLE busy` przy zajętym porcie 9233; `COULD-NOT-RUN busy` przy trzymanym mutexie): `not-applicable`, powód `live checks off`.

**Record of the runs (plan stage, ran on ALDER, B760 Pro RS/D4, Windows 11 Home, na `3500ec7c62184896d29a5be4c08a80ad380846c2`):**

| Polecenie (jak uruchomione) | Exit | Wynik |
|---|---|---|
| `git merge-base --is-ancestor 3500ec7c62184896d29a5be4c08a80ad380846c2 HEAD` | 0 | worktree na bazie |
| `powershell -NoProfile -Command "$env:COMPUTERNAME; ..."` | 0 | `ALDER`, `B760 Pro RS/D4`, `B760 Pro RS/D4` |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-smoke.ps1 -SelfTest` (`3.12-plan-test-1.log`) | 0 | 37 × `PASS <przypadek>`, 0 `FAIL`, 0 `CASE`, 0 `STEP`, 0 powtórzonych nazw, `All self-test cases passed.`, 0,8 s; czerwonych brak |
| `pwsh ... tools/check-smoke.ps1 -SelfTest` (`3.12-plan-test-2.log`) | 0 | jw., 1,0 s |
| `powershell ... tools/check-supervise.ps1 -SelfTest` (`3.12-plan-test-3.log`) | 0 | 306 × `PASS`, 0 `FAIL`, 0 `CASE`, 0 powtórzonych nazw, `SELFTEST PASS: 306 cases`, 14,1 s; czerwonych brak |
| `pwsh ... tools/check-supervise.ps1 -SelfTest` (`3.12-plan-test-4.log`) | 0 | jw., 12,9 s |
| `pwsh -NoProfile -File %TEMP%\mediastation-briefs\3.11-ast-steps.ps1 -Files tools/check-smoke.ps1,tools/check-supervise.ps1` | 1 | `declarations=0` w każdym (stan przed zmianą), `ASTSTEPS FAIL: 2 file(s)` |
| `pwsh -NoProfile -File tools/test-coverage-map.ps1 -InventoryDir %TEMP%\mediastation-briefs\3.11-merge-gate\inventory` | 0 | `MAP covered=2 live-only=89 gap=13`, `MAPTEST PASS`: inwentarz `3.11-merge-gate` wystarcza testowi mapy bez bramki (nowe pozycje nie mają `tests`) |

Etap planu nie uruchomił `dotnet test`, bramki ani żadnego checku poza `-SelfTest`. Liczby bazowe bramki pochodzą z `3.11-merge-gate.log` (`RUNNER selftest passed=954`, `MAP covered=2 live-only=89 gap=13`, `selftests` 493,6 s, `GATE PASS`). Przegląd testów pokrywających kroki zrobił subagent Explore (tylko odczyt); wynik jest w Design Notes (statusy i powody pozycji).

**Record of the runs (dev stage, ran on ALDER, B760 Pro RS/D4, Windows 11 Home):**

Kod i mapa: commit `363ba33d2929ea4ceaedc21eee4df360d7e2dada`; dwie poprawki z przeglądu (komentarze): commit `5d7c54a539a074dd56c2354fd1223de32bd9f39b`. Katalog logów: `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\`.

| Polecenie (jak uruchomione) | Commit | Exit | Wynik |
|---|---|---|---|
| `git merge-base --is-ancestor 3500ec7c62184896d29a5be4c08a80ad380846c2 HEAD` | `d5ddfd9` | 0 | worktree na bazie |
| `dotnet test MediaStation.slnx --filter "Category!=Desktop&(FullyQualifiedName~CoverageMapTestScriptTests\|...ConfigValidationTests\|...CheckInventoryTests\|...RunGatesScriptTests)"` (`3.12-dev-test-1.log`) | `363ba33` | **8** | `total: 349`, `failed: 0`, `succeeded: 349`, `skipped: 0`, 1 min 8 s; exit 8 bierze się z `MediaStation.App.Tests.dll ... Zero tests ran` (żaden test tego asemblera nie pasuje do filtra, MTP daje wtedy 8); czerwonych testów brak. AC 6 chce exit 0: powtórny bieg z `--project tests/MediaStation.Core.Tests` użytkownik odrzucił, więc go nie wykonałem. Ten bieg stoi na `363ba33`; `5d7c54a` zmienia w `check-smoke.ps1` tylko komentarze |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-smoke.ps1 -SelfTest` (`3.12-dev-test-2.log`, po poprawkach `-6.log`) | `363ba33`, `5d7c54a` | 0 | 59 × `CASE PASS`, 0 `CASE FAIL`, 0 linii `PASS `/`FAIL `, 0 `STEP`, 0 powtórzonych nazw, `All self-test cases passed.`, 1,9 s i 1,7 s (plan: 0,8 s; wzrost ok. 1 s) |
| `pwsh ... tools/check-smoke.ps1 -SelfTest` (`-3.log`, `-7.log`) | `363ba33`, `5d7c54a` | 0 | jw., 1,9 s i 1,7 s (plan: 1,0 s) |
| `powershell ... tools/check-supervise.ps1 -SelfTest` (`-4.log`, `-8.log`) | `363ba33`, `5d7c54a` | 0 | 325 × `CASE PASS`, 0 `CASE FAIL`, 0 `PASS `/`FAIL `, 0 powtórzonych nazw, `SELFTEST PASS: 325 cases`, 14,0 s i 13,1 s (plan: 14,1 s) |
| `pwsh ... tools/check-supervise.ps1 -SelfTest` (`-5.log`, `-9.log`) | `363ba33`, `5d7c54a` | 0 | jw., 12,8 s i 12,5 s (plan: 12,9 s) |
| `pwsh -NoProfile -File %TEMP%\mediastation-briefs\3.11-ast-steps.ps1 -Files tools/check-smoke.ps1,tools/check-supervise.ps1` | `363ba33`, `5d7c54a` | 0 | `declarations=1`, `steps=[1,2,3,4,5,user-data]` i `[0..16]`, `missing=[]`, `ASTSTEPS PASS` |
| to samo w `powershell -NoProfile -ExecutionPolicy Bypass` | `363ba33`, `5d7c54a` | 0 | jw. |
| `pwsh ... 3.11-ast-steps.ps1 -Files tools/check-smoke.ps1 -Replace "Write-StepResult -Id 'user-data'" -With "Write-StepResult -Id 'x'"` | `363ba33`, `5d7c54a` | 1 | `missing=[user-data]`, `ASTSTEPS FAIL: 1 file(s)` |
| `pwsh -NoProfile -File %TEMP%\mediastation-briefs\3.12-wiring.ps1` (`3.12-dev-wiring.log`) | `363ba33`, `5d7c54a` | 0 | `WIRING PASS`: 17 z 17 `Complete-Step` kroków 1–16 ma `Save-StepResult` z tym samym krokiem; kroki 10, 12, 14 mają 1, 3 i 2 gałęzie `NOT-APPLICABLE` z `-Reason`, krok 11 jedną `COULD-NOT-RUN`; `Begun` raz dla każdego kroku 1–16; w `check-smoke` 16 nazw rekordów ma krok, kroki 1–5 i `user-data` mają `Begun` i `Ended`, a `Stop-CouldNotRun` ma jedno `lock` i jedno `busy` |
| `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` | `363ba33`, `5d7c54a` | 0 | `All module cases passed.`; `lock-callers`, `stop-functions`, `lock-required` i ich przypadki reguł `CASE PASS` |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` | `363ba33`, `5d7c54a` | 0 | jw. |
| `powershell ... tools/test-coverage-map.ps1 -InventoryDir %TEMP%\mediastation-briefs\3.11-merge-gate\inventory` | `363ba33`, `5d7c54a` | 0 | `MAP covered=2 live-only=110 gap=15`, `MAPTEST PASS` |
| `pwsh ... tools/test-coverage-map.ps1 -InventoryDir ...` | `363ba33`, `5d7c54a` | 0 | jw. |
| `powershell ... tools/test-coverage-map.ps1 -SelfTest` | `363ba33` | 0 | `SELFTEST PASS: 86 cases` |
| `pwsh ... tools/test-coverage-map.ps1 -SelfTest` | `363ba33` | 0 | `SELFTEST PASS: 86 cases` |
| polecenie z kopiami mapy (`a`, `b`, `d`, `c`; skrypt `dev312\mapneg.ps1`) | `363ba33` | `a`=1, `b`=1, `d`=1, `c`=0 | `FAIL check-supervise#9: the step has no item in the map`; `FAIL check-smoke#6: the item has no step in a $Steps declaration`; `FAIL check-supervise#6: a gap item needs an owner`; każda z trzech z `MAPTEST FAIL: 1 problems`; kopia bez zmian `MAPTEST PASS` |

Czerwonych testów brak (`dotnet test` 0 z 349; self-testy 0 `CASE FAIL`). Wzrost czasu self-testów: `check-smoke` ok. +1 s, `check-supervise` bez wzrostu, więc poniżej progu 5 s z AC 7. Etap dev nie uruchomił pełnej bramki, żywego checku (bieg bez `-SelfTest`), aplikacji, Edge ani niczego na Netflix. Zmiany poza `tools/check-smoke.ps1`, `tools/check-supervise.ps1` i `tools/coverage-map.json` brak (poza tym planem), więc bramka nie jest wymagana w dev. Oczekiwane linie bramki scalającej (Design Notes): `RUNNER selftest passed=1722`, `MAP covered=2 live-only=110 gap=15`.

**Live (not-applicable: live checks off):** oba pełne żywe biegi z listy wyżej: `not-applicable`, powód `live checks off`.

## Auto Run Result
Status: built. Etap dev (bmad-build-auto, `3.12 full`), 2026-12-04, ran on ALDER, baza `3500ec7c62184896d29a5be4c08a80ad380846c2`, commity `363ba33d2929ea4ceaedc21eee4df360d7e2dada` i `5d7c54a539a074dd56c2354fd1223de32bd9f39b`.

Zmiana: `check-smoke` ma `$Steps` (1–5, `user-data`), a `check-supervise` `$Steps` (0–16); każdy drukuje linie `STEP` jedną funkcją `Write-RunSteps` po bloku `finally`; self-testy przeszły na `CASE` (59 i 325 linii, w 5.1 i w pwsh); `tools/coverage-map.json` ma 127 pozycji (23 nowe: 21 `live-only`, 2 `gap`). Pliki: `tools/check-smoke.ps1`, `tools/check-supervise.ps1`, `tools/coverage-map.json`, ten plan.

Przegląd (4 lensy): 24 uwagi, high 0, medium 0, low 17, false 7; 2 poprawki `patch` (komentarz i zdanie w nagłówkach, `5d7c54a`), 0 `defer`, 22 odrzucone z powodami w Review Triage Log. `followup_review_recommended: false` (0 poprawek `high`, 0 `medium`).

Weryfikacja: zob. „Record of the runs (dev stage)”. Wszystkie polecenia zielone poza jednym: `dotnet test` z filtrem dał exit 8 (349 testów zielonych, 0 czerwonych, 0 pominiętych; asembler `MediaStation.App.Tests` nie ma testu pasującego do filtra). AC 6 (exit 0) nie jest więc spełnione dosłownie; powtórny bieg z `--project` użytkownik odrzucił.

Ryzyka resztkowe: okablowanie żywego biegu sprawdza tylko jednorazowy skrypt AST (nie ma testu w repo, DW-431, 3.22); ścieżka `busy` w `Stop-CouldNotRun` nie ma przypadku dziecka; `dotnet test` biegł na `363ba33`, a `5d7c54a` zmienia tylko komentarze w `check-smoke.ps1`.

Poprzedni wpis (etap planu): Status: ready-for-dev. Etap planu (bmad-build-auto, `3.12 full. Halt after planning.`), 2026-12-04, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `3500ec7c62184896d29a5be4c08a80ad380846c2`. Plan przeszedł bramkę READY FOR DEVELOPMENT po jednej poprawce (puste pola „dev:” w tabeli liczb zastąpione tekstem); route `full` (pinned), risk `medium` (z wpisu; przegląd nie pokazał więcej). Warnings: brak.

Decyzje (auto), szczegóły w Design Notes: `check-smoke` ma kroki `1`–`5` i `user-data` (sprawdzenia danych użytkownika z nagłówka); wynik kroku z rekordów `Complete-SmokeStep` przez mapę nazwa → krok (FAIL > NOT-APPLICABLE > PASS) i granice `Begun`/`Ended`; `check-supervise` ma kroki `0`–`16` (wzór 3.11), `12` i `14` bez `-Netflix` to `NOT-APPLICABLE`, `11` bez ocenionego biegu to `COULD-NOT-RUN`; kody powodów (`lock`, `busy`, `no-profile`, `limit`, `no-session`) z początku dzisiejszych tekstów, inny tekst bez powodu; przypadek dziecka na zajętym `foreground.lock` w obu checkach (w `check-smoke` z pustym exe i `LOCALAPPDATA` w folderze tymczasowym); 23 pozycje mapy: 21 `live-only`, 2 `gap` (`check-supervise#2`, `#6`; owner `epic-luki-mapy`); `run`: `check-smoke.ps1 -Publish`, `check-supervise.ps1 -Netflix`. Bez nowego wpisu DW. Dev nie uruchamia pełnej bramki: self-testy, polecenie AST, `check-checks-module -NoDesktop`, test mapy na inwentarzu `3.11-merge-gate` i jeden zawężony `dotnet test --filter "Category!=Desktop&(...)"`. Etap planu nie uruchomił `dotnet test`, bramki ani żywego checku; pełne wyjście biegów planu: `%TEMP%\mediastation-briefs\3.12-plan-test-1..4.log` (czerwonych testów brak).
