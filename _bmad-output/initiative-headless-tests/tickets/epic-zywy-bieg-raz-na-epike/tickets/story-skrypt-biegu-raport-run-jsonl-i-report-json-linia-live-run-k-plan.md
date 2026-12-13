---
title: 'Skrypt biegu: raport run.jsonl i report.json, linia LIVE-RUN, kody wyjścia i retencja'
type: feature
ticket: 8
created: '2026-12-13'
status: built
baseline_revision: '44338724611bc8607586949a391821f02d6bd8b7'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: true
context: []
warnings: []
deferred:
  - summary: >-
      DW-NEW-6.8-1: Get-LiveRunSha czyta zmienne GIT_* procesu, więc sha w report.json może być SHA innego repozytorium (naprawa we wpisie 17).
    evidence: |-
      git -C nie wygrywa z GIT_DIR ani GIT_WORK_TREE z otoczenia procesu; self-test report-sha-from-git czyści te zmienne tylko na czas własnych wywołań git. Niezależny review, finding adv-8. Wpis w deferred-work.md.
    location: >-
      tools/live-run/report.ps1 (Get-LiveRunSha)
    severity: low
  - summary: >-
      DW-NEW-6.8-2: Retencja ufa zegarowi systemu: zegar przesunięty o ponad 90 dni do przodu usuwa wszystkie katalogi biegów.
    evidence: |-
      Wiek katalogu to Now minus data z nazwy runId (AD-22); brak przypadku zegara, który skoczył do przodu. Niezależny review, finding ech-7. Wpis w deferred-work.md.
    location: >-
      tools/live-run/report.ps1 (Get-LiveRunExpiredRuns, Invoke-LiveRunRetention)
    severity: low
---

<intent-contract>

## Intent

**Problem:** `tools/live-run.ps1` (6.6, 6.7) planuje wywołania i ocenia pozycje z linii `STEP`, ale nie zapisuje wyniku. Nie ma `run.jsonl`, `report.json`, linii `LIVE-RUN`, kodów wyjścia 0/1/2 ani retencji (AD-22, „Raport”). Lead nie ma więc czego czytać po biegu.

**Approach:** Nowy plik funkcji `tools/live-run/report.ps1` daje werdykt biegu, kod wyjścia, obiekt `report.json`, dziennik `run.jsonl`, `runId`, wybór katalogów do retencji i jedną funkcję potoku (start, retencja, plan, wywołania, wyniki pozycji, raport, linia `LIVE-RUN`). Prawdziwa ścieżka bez przełączników zostaje `exit 2` do wpisu 17. Potok testuje przełącznik tylko dla testu `-TestPipeline` na fałszywej mapie, fałszywych checkach i folderze tymczasowym.

## Boundaries & Constraints

**Always:**
- Pola `report.json` dokładnie z AD-22: `schemaVersion` (1), `runId`, `trigger` (`epic`, `backlog`, `probe`, `measure`), `scope` (`epic-<slug>`, `backlog` albo `null`), `machine` (`computerName`, `board`, `model`), `sha`, `startedAt`, `endedAt`, `verdict` (`green`, `red`, `could-not-run`), `items[]` (`id`, `mapStatus`, `result`, `reason`, `evidence`). `result` to jeden z `pass`, `fail`, `not-applicable`, `could-not-run`, `excluded` (ten z 6.7 też).
- Werdykt: jest `fail` → `red` (1); inaczej jest `could-not-run` → `could-not-run` (2); inaczej `green` (0). `not-applicable` i `excluded` nie blokują. Werdykt nie zależy od liczby pozycji.
- Ostatnia linia wyjścia potoku to `LIVE-RUN <verdict> <pełna ścieżka report.json>`. Żadna inna linia wyjścia nie zaczyna się od `LIVE-RUN `.
- Czasy w UTC, format `yyyy-MM-ddTHH:mm:ss.fffZ`. Pliki UTF-8 bez BOM; `run.jsonl` z `\n`.
- Retencja usuwa tylko katalogi bezpośrednio w folderze raportów, których nazwa ma wzór `runId`, i tylko starsze niż 90 dni. Katalog `tree` (worktree biegu, AD-21) i każda inna nazwa zostają.
- Wynik, powody i ranga pozycji pochodzą z `Get-LiveRunItemResults` (`tools/live-run/plan.ps1`) i modułu. Ten plik ich nie kopiuje.
- Folder raportów, zegar, maszyna, SHA i wywołanie checku to szwy (parametry). Testy podają folder tymczasowy i fałszywy zegar.
- Nowe pliki i edycje: CRLF, tylko ASCII, jak `tools/live-run.ps1` i `tools/live-run/plan.ps1`.

**Never:**
- Żadnego zapisu do prawdziwego `%LOCALAPPDATA%\MediaStation` (ani `live-runs`, ani innego folderu): strażnik 5.10 porównuje prawdziwe korzenie.
- Ścieżka bez przełączników nie uruchamia checków (dalej `exit 2`, tekst `built by entry 17`). Odmowa przy `live_run = false`, worktree biegu, sprawdzenie bezczynności, lock, L5, mutex i limit czasu wywołania należą do wpisów 11-17.
- Test nigdy nie uruchamia potoku z `-Root` w prawdziwym repo (strażnik `-TestPipeline` testuje się tylko w pamięci).
- Bez nowego kroku bramki, bez zmiany `tools/run-gates.ps1`, `tools/run-all-check-selftests.ps1`, mapy, modułu, `AGENTS.md`, architektury. Bez decyzji o DW-503.
- Bez żywego checku, aplikacji, Edge i konta Netflix.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Zielony | wyniki pozycji: same `pass` | `verdict green`, kod 0 | brak |
| Jeden `fail` | `pass` i jeden `fail` | `red`, kod 1 | brak |
| Jeden `could-not-run` | `pass` i jeden `could-not-run busy` | `could-not-run`, kod 2 | brak |
| Same `not-applicable` i `excluded` | `not-applicable no-content`, `excluded DW-94` | `green`, kod 0 | brak |
| `fail` i `could-not-run` | po jednym | `red`, kod 1 | brak |
| Zero pozycji | lista pusta | `green`, kod 0, `items: []` | brak |
| `fail` z powodem skryptu | `fail no-reason`, `bad-step-line`, `bad-run`, `not-selected` | `red`, kod 1; `reason` w pozycji | brak |
| `report.json` | dowolny bieg | wszystkie pola AD-22; `reason: null` przy `pass` i `fail` bez powodu; `scope: null` przy `probe` i `measure`; `sha: null`, gdy nieznany; `items` to tablica także przy 1 pozycji; czyta go `ConvertFrom-Json` w 5.1 i 7 | brak |
| `trigger` i `scope` | `epic`+`epic-<slug>`, `backlog`+`backlog`, `probe`/`measure`+brak | przyjęte | inna para albo zły `trigger`: błąd przed startem, `LIVE-RUN could-not-run none`, kod 2 |
| `runId` | zegar `2026-12-13T10:15:00Z` | `20261213T101500Z-<6 hex>` | brak |
| Retencja | teraz `T`; katalogi: `T-91 d`, `T-89 d`, dokładnie `T-90 d`, `tree`, nazwa z błędną datą, plik o nazwie `runId` | znika tylko `T-91 d`; reszta zostaje; zdarzenie `retention` w `run.jsonl` z listą usuniętych | błąd usunięcia: wpis `errors` w zdarzeniu, werdykt bez zmiany |
| Potok end-to-end | `-TestPipeline`, fałszywa mapa, fałszywe checki, folder tymczasowy | `<ReportRoot>\<runId>\run.jsonl` i `report.json`; ostatnia linia `LIVE-RUN <verdict> <ścieżka>`; kod 0/1/2 jak wyżej | brak |
| Folder raportów to plik | `-ReportRoot` wskazuje plik | brak raportu, ostatnia linia `LIVE-RUN could-not-run none`, kod 2 | komunikat błędu na stderr |
| Strażnik `-TestPipeline` | `-Root` = repo skryptu (inna wielkość liter, końcowy `\`), pusty `-ReportRoot`, `-ReportRoot` pod `%LOCALAPPDATA%\MediaStation` | odmowa, kod 2, nic nie startuje | sprawdzane tylko w pamięci na fałszywym `LocalAppData` |
| Bez przełączników | jak dziś | kod 2, `built by entry 17`, nic nie startuje | brak |

</intent-contract>

## Code Map

- `tools/live-run.ps1` -- skrypt (CRLF, ASCII, 525 linii). Parametry `-SelfTest`, `-ShowPlan`, `-BreakRule`, `-MapPath`, `-ConfigPath`, `-Root`. Dot-source `tools/live-run/plan.ps1` i `tools/check-netflix-dpad/verdict.ps1`; importuje moduł. Reuse: `Read-LiveRunMap`, `Read-LiveRunConfig`, `Get-LiveRunDefaultInvoker`, `Invoke-LiveRunPlan` (kolejność, bez ponowień), `Add-LiveRunCase`, `New-FakeItem`, `Invoke-LiveRunChild`, `Invoke-ProcessCases` (fałszywe checki w folderze tymczasowym, licznik `LIVE_RUN_FAKE_COUNT`), `Invoke-BreakRuleCases` (słownik reguła → przypadek). `Invoke-RuleCases` biegnie też pod `-BreakRule`; przypadki procesów nie. Koniec pliku: `-SelfTest` → `exit`, `-ShowPlan` → `exit 0`, inaczej `built by entry 17` i `exit 2` (przypadek `no-switch-exit-2-and-nothing-starts` to przypina; nie zmieniaj).
- `tools/live-run/plan.ps1` -- czyste funkcje (strażnik dot-source w linii 1, wzór dla nowego pliku). `Get-LiveRunPlan` (`Invocations`, `Count`, `Run`, `Skip`, `Bad`), `Get-LiveRunItemResults` → obiekty `Id`, `MapStatus`, `Result`, `Reason`, `Evidence` w kolejności mapy; `$script:LiveRunRank`; `$script:LiveRunBrokenRule`. Nie zmieniaj reguł oceny.
- `tools/MediaStation.Checks.psm1` -- `Add-Jsonl -Record -Path` (UTF-8 bez BOM, `ConvertTo-Json -Compress -Depth 8`, `\n`): użyj go do `run.jsonl`. `Write-CaseResult` dla linii `CASE`. Moduł bez zmian.
- `tools/run-all-check-selftests.ps1` -- już uruchamia `tools/live-run.ps1 -SelfTest` w 5.1 i 7 (6.6, wiersz `live-run`). Bez zmian: nowe przypadki wchodzą do bramki same.
- `tools/live-run/report.ps1` -- NOWY plik funkcji tego ticketu (zob. Tasks).
- Stan `master` `44338724` z handoffów 6.7 i 6.23 (builder sprawdza i zapisuje w Implementation Notes przed zmianą): `MAP covered=33 live-only=252 gap=0`; `check-checks-module.ps1 -NoDesktop` 261 `CASE`; kroki bramki `dotnet-test`, `dotnet-list-desktop`, `npm-ci`, `npm-contracts`, `npm-build-shell`, `npm-typecheck`, `npm-test`, `npm-test-edge`, `selftests`, `coverage-map` (plus czyste checki); czas bramki ok. 1200 s na ALDER; `live-run.ps1 -SelfTest` 64 przypadki; `-ShowPlan` `PLAN invocations=32 run=31 skip=1 bad=0`.
- Pułapka pwsh 7: `ConvertFrom-Json` zamienia tekst w formacie daty ISO na `[DateTime]` (5.1 nie). Test `startedAt`/`endedAt` sprawdza surowy tekst pliku wyrażeniem regularnym i tylko obecność pola po parsowaniu. `runId` (`20261213T101500Z-...`) nie jest datą ISO i zostaje tekstem.
- Pułapka 5.1: `ConvertTo-Json` ma domyślną głębokość 2; zawsze podaj `-Depth 8`. Tablicę `items` przekaż jako wartość właściwości (nie przez potok), aby 1 pozycja była tablicą.

## Tasks & Acceptance

**Execution:**
- [x] `tools/live-run/report.ps1` -- nowy plik z tym samym strażnikiem dot-source co `plan.ps1`. Funkcje czyste: `Get-LiveRunVerdict -Results` (`green`/`red`/`could-not-run`); `Get-LiveRunExitCode -Verdict` (0/1/2); `New-LiveRunId -Now` (`yyyyMMddTHHmmssZ-` i 6 małych hex); `Test-LiveRunTriggerScope -Trigger -Scope` (pary z Boundaries; `epic-<slug>` to `^epic-[a-z0-9]+(-[a-z0-9]+)*$`); `New-LiveRunReport` (uporządkowany słownik pól AD-22; `reason` pusty → `$null`); `Get-LiveRunExpiredRuns -Names -Now -Days 90` (nazwy wzoru `^\d{8}T\d{6}Z-[0-9a-f]{6}$` z poprawną datą, `Now - t > 90 dni`); `Format-LiveRunLine -Verdict -Path`; `Get-LiveRunTestPipelineRefusal -Root -ReportRoot -RepoRoot -LocalAppData` (tekst powodu albo `''`; porównanie pełnych ścieżek bez wielkości liter i końcowego `\`). Funkcje I/O: `Get-LiveRunMachine` (`COMPUTERNAME`, `Win32_BaseBoard.Product`, `Win32_ComputerSystem.Model`; `$null` przy błędzie odczytu), `Get-LiveRunSha -Root` (`git -C <Root> rev-parse HEAD`, 40 hex albo `$null`), `Write-LiveRunEvent -Path -RunId -Event -Data` (przez `Add-Jsonl`; pola `ts`, `runId`, `event`), `Invoke-LiveRunRetention` (usuwa wybrane katalogi; zwraca `deleted` i `errors`), `Write-LiveRunReport` (zapis do `report.json.tmp`, potem zmiana nazwy na `report.json`, UTF-8 bez BOM, `-Depth 8`), `Invoke-LiveRunPipeline -Items -ExtraArguments -Root -ReportRoot -Trigger -Scope [-Invoker] [-Clock] [-Machine] [-Sha]`: sprawdza parę, tworzy `<ReportRoot>\<runId>`, zdarzenie `start`, retencja (zdarzenie `retention`), plan (zdarzenie `plan`), każde wywołanie przez `-Invoker` w kolejności planu (zdarzenie `invocation`: `key`, `script`, `arguments`, `lines`, `startedAt`, `endedAt`), wyniki pozycji (zdarzenie `item` na pozycję), `report.json`, zdarzenie `end` (`verdict`, `report`), linia `RESULT pass=<a> fail=<b> could-not-run=<c> not-applicable=<d> excluded=<e>`, na końcu linia `LIVE-RUN`; zwraca kod wyjścia. Wyjątek: komunikat na stderr, zdarzenie `error`, gdy `run.jsonl` istnieje, ostatnia linia `LIVE-RUN could-not-run none`, kod 2. `$script:LiveRunBrokenRule` (wspólny z `plan.ps1`) psuje: `verdict` (`could-not-run` daje `green`), `retention` (nic nie wygasa), `report` (brak pola `machine`). -- AD-22 „Raport”; jedno miejsce kodu raportu, które wołają wpis 17 (prawdziwa ścieżka) i wpis 11 (zdarzenia `idleVerdict` przez `Write-LiveRunEvent`).
- [x] `tools/live-run.ps1` -- dot-source `report.ps1`; nowe parametry `-ReportRoot`, `-Trigger` (`ValidateSet` z pustym), `-Scope`, przełącznik `-TestPipeline` (tylko test: potok na `-MapPath`, `-Root`, `-ReportRoot`; najpierw `Get-LiveRunTestPipelineRefusal` z `RepoRoot` = folder nad skryptem i `LocalAppData` = `$env:LOCALAPPDATA`; odmowa: linia `live-run: -TestPipeline refused: <powód>`, `exit 2`); `-BreakRule` przyjmuje też `verdict`, `retention`, `report`. Pomoc: synopsis i opis z ticketem 6.8, usuń 8 z listy „NOT in this ticket”, opisz nowe parametry i to, że domyślny folder raportów `%LOCALAPPDATA%\MediaStation\live-runs` ustawia prawdziwa ścieżka wpisu 17. Ścieżka bez przełączników bez zmian. -- szew testu bez możliwości żywego biegu.
- [x] `tools/live-run.ps1` (`-SelfTest`) -- przypadki z macierzy. W `Invoke-RuleCases` (w pamięci, także pod `-BreakRule`): `verdict-all-pass-is-green`, `verdict-one-fail-is-red`, `verdict-one-could-not-run`, `verdict-not-applicable-and-excluded-are-green`, `verdict-fail-beats-could-not-run`, `verdict-no-items-is-green`, `verdict-script-fail-reasons-are-red`, `exit-code-of-each-verdict`, `report-has-all-ad22-fields` (też pola pozycji i `reason: null`), `report-trigger-and-scope-pairs` (dobre i złe pary), `run-id-format`, `retention-selects-older-than-90-days` (wszystkie wiersze retencji z macierzy, fałszywy zegar), `test-pipeline-guard` (fałszywe `RepoRoot` i `LocalAppData`), `live-run-line-format`. W `Invoke-ProcessCases` (dziecko `-TestPipeline`, fałszywe checki i mapa w folderze tymczasowym, `-ReportRoot` w tym folderze): `pipeline-green`, `pipeline-fail`, `pipeline-could-not-run`, `pipeline-not-applicable-and-excluded` (pozycja `live-only` z `excluded: "DW-1"` i linią `STEP <n> FAIL`) -- każdy sprawdza kod wyjścia, ostatnią linię (wzór `^LIVE-RUN (green|red|could-not-run) (.+)$`, ścieżka istnieje i jest `<ReportRoot>\<runId>\report.json`), `report.json` przez `Get-Content -Raw -Encoding UTF8 | ConvertFrom-Json` z każdym polem AD-22 i wynikiem pozycji, surowy tekst czasów w formacie UTC, każdą linię `run.jsonl` jako JSON (pierwsza `start`, ostatnia `end`); `pipeline-retention` (przed biegiem w `-ReportRoot`: katalog `runId` sprzed 91 dni z plikiem w środku, katalog sprzed 1 dnia, katalog `tree`; po biegu znika tylko pierwszy, zdarzenie `retention` go wymienia); `pipeline-report-root-is-a-file` (kod 2, ostatnia linia `LIVE-RUN could-not-run none`). W `Invoke-BreakRuleCases` dodaj `verdict` → `verdict-one-could-not-run`, `retention` → `retention-selects-older-than-90-days`, `report` → `report-has-all-ad22-fields`. -- verify (1), (2), (3); każdy przypadek ma ujemny (zmienione wejście albo zepsuta reguła daje czerwień).
- [x] `_bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/tickets/story-skrypt-biegu-raport-run-jsonl-i-report-json-linia-live-run-k-plan.md` -- Implementation Notes (stan `master` przed zmianą), Verification z każdym poleceniem, kodem wyjścia i commitem. -- rekord dla Epic Leada (etap weryfikacji wyłączony).

**Acceptance Criteria:**
- Given fałszywe checki i mapa, when `tools/live-run.ps1 -TestPipeline` biegnie w 5.1 i w 7, then kod wyjścia to 0 dla samych `pass`, 1 dla jednego `fail`, 2 dla jednego `could-not-run`, 0 dla samych `not-applicable` i `excluded`, a ostatnia linia to `LIVE-RUN <verdict> <ścieżka>` z istniejącym `report.json`.
- Given `report.json` z biegu, when czyta go `ConvertFrom-Json` w 5.1 i w 7 (self-test w obu edycjach), then ma `schemaVersion`, `runId`, `trigger`, `scope`, `machine`, `sha`, `startedAt`, `endedAt`, `verdict` i `items[]` z `id`, `mapStatus`, `result`, `reason`, `evidence`.
- Given katalog biegu starszy niż 90 dni i młodszy w folderze raportów, when potok startuje, then starszy znika, a młodszy i `tree` zostają.
- Given `tools/live-run.ps1 -SelfTest -BreakRule verdict|retention|report`, when biegnie, then kod 1 i `CASE FAIL` nazwanego przypadku.
- Given self-test i `dotnet test` na tej gałęzi, when się kończą, then lista katalogów `%LOCALAPPDATA%\MediaStation\live-runs` (albo jego brak) jest taka sama jak przed nimi.
- Given gałąź, when biegnie `tools/run-gates.ps1 -Ref 6.8`, then `GATE PASS`, `MAP ... gap=0`, `covered` nie mniej niż 33, a `selftests` ma wiersz `live-run` w 5.1 i 7.

## Implementation Notes

Dev attempt 1, 2026-12-13, ALDER (płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`). Baza `44338724`, `git merge-base --is-ancestor` kod 0. Stan `master` przed zmianą, jak w Code Map: `live-run.ps1 -SelfTest` 64 przypadki, `-ShowPlan` `PLAN invocations=32 run=31 skip=1 bad=0`; bramka `MAP covered=33 live-only=252 gap=0`.

- Nowy plik `tools/live-run/report.ps1` (CRLF, ASCII, strażnik dot-source jak `plan.ps1`): `Get-LiveRunVerdict`, `Get-LiveRunExitCode`, `New-LiveRunId`, `Test-LiveRunTriggerScope`, `New-LiveRunReport`, `Get-LiveRunExpiredRuns`, `Format-LiveRunLine`, `Get-LiveRunTestPipelineRefusal`, `Get-LiveRunMachine`, `Get-LiveRunSha`, `Write-LiveRunEvent`, `Invoke-LiveRunRetention`, `Write-LiveRunReport`, `Invoke-LiveRunPipeline`. `-BreakRule` `verdict`, `retention`, `report` psują reguły z tego pliku; `$script:LiveRunBrokenRule` zostaje w `plan.ps1`.
- `tools/live-run.ps1`: dot-source `report.ps1`; parametry `-ReportRoot`, `-Trigger`, `-Scope`, `-TestPipeline`; `-BreakRule` przyjmuje `verdict`, `retention`, `report`; pomoc zaktualizowana (8 usunięte z listy „NOT in this ticket”). Ścieżka bez przełączników bez zmian (`built by entry 17`, kod 2).
- Przypadki self-testu: 64 -> 94 (w tym 3 nowe `break-rule-*`).
- Decyzje (2026-12-13 (auto), Dev 6.8): (1) `Invoke-LiveRunPipeline` łapie wyjątek wywołania checku osobno: pozycje dostają `could-not-run no-step-line`, zdarzenie `invocation` ma pole `error`, bieg kończy się raportem; wyjątek skryptu poza wywołaniem daje `LIVE-RUN could-not-run none`. (2) Wiek retencji i `days` w zdarzeniu `retention` czytają jedną stałą `$script:LiveRunRetentionDays` (90). (3) Retencja nie usuwa katalogu, który jest linkiem (junction): wpis w `errors`. (4) Straż `-TestPipeline` odmawia też `-Root`, w którym leży `tools\live-run.ps1` (inny checkout repo). (5) `-ReportRoot` względny jest rozwiązywany względem lokalizacji PowerShell, aby linia `LIVE-RUN` miała pełną ścieżkę. (6) Wynik spoza pięciu wartości AD-22 daje werdykt `could-not-run`.
- Logi testów: `%TEMP%\mediastation-briefs\6.8-dev-test-1.log` (`dotnet test`, 0 czerwonych). Bramka: `6.8-dev-gate-1.out.log` (kod przed review) i `6.8-dev-gate-2.out.log` (kod po review).

## Plan Change Log

## Review Triage Log

### 2026-12-13 — Review pass
- verdicts: 30 findings — high 0, medium 7, low 22, false 1, maybe-false 0
- lenses: blind-hunter 10, edge-case-hunter 14, verification-gap 6, intent-alignment 0 (raport opisowy, bez wad: czyta zamiar jako „działający potok za przełącznikiem testowym”, prawdziwa ścieżka zostaje `exit 2` do wpisu 17, domyślny folder `%LOCALAPPDATA%\MediaStation\live-runs` nie jest ćwiczony z założenia)
- findings:
  - `[medium]` `[patch]` blind: testy nie używają szwów (zegar, invoker, maszyna, SHA); brak testu `sha` niepustego, wyjątku invokera, błędów retencji — pokryte przez nowe przypadki `report-sha-from-git`, `pipeline-seams-and-an-invoker-that-throws`, `pipeline-late-failure-writes-an-error-event`, `pipeline-retention` z junction
  - `[low]` `[patch]` blind: werdykt zielony dla nieznanego `Result` — `Get-LiveRunVerdict` traktuje wynik spoza `pass`, `not-applicable`, `excluded` jak `could-not-run`; przypadek `verdict-unknown-result-is-could-not-run`
  - `[medium]` `[patch]` blind: straż `-TestPipeline` zbyt wąska (inny checkout, np. główny z worktree) — odmowa, gdy `-Root` ma `tools\live-run.ps1`; przypadek `test-pipeline-guard-refuses-another-checkout`
  - `[low]` `[reject]` blind: późny błąd po zapisie `report.json` daje `LIVE-RUN could-not-run none` — kierunek bezpieczny (2, nie zielony), wymaga awarii dysku; zachowanie przypięte przypadkiem `pipeline-late-failure-writes-an-error-event`
  - `[low]` `[reject]` blind: błąd przed folderem biegu bez śladu na dysku, stderr niewidoczny w procesie, kod 2 także dla złego argumentu — to wymaga spec (komunikat na stderr, kod 2, `none`); poprawka dodałaby kanał błędu
  - `[low]` `[patch]` blind: retencja — 90 w dwóch miejscach, `-Days` bez walidacji, katalog z przyszłą datą — stała `$script:LiveRunRetentionDays` zastępuje dwa `90`; reszta odrzucona (wewnętrzny parametr, przyszła data nieszkodliwa, błąd retencji nie zmienia werdyktu wg spec)
  - `[low]` `[reject]` blind: surowe linie checków w `run.jsonl` bez limitu rozmiaru i redakcji — folder lokalny, retencja 90 dni; limit lub redakcja to nowa funkcja poza zamiarem
  - `[low]` `[reject]` blind: `runId` 24 bity i sekunda — kolizja 1 na 16,7 mln w tej samej sekundzie, błąd głośny (`could-not-run`), nie cichy
  - `[low]` `[reject]` blind: `sha` bez stanu brudnego drzewa — wpis 17 podaje SHA czystego worktree biegu (Design Notes); ta funkcja zapisuje `HEAD`
  - `[false]` `[reject]` blind: regex `epic-<slug>` zbyt wąski — slug epiki to małe ASCII w kebab-case (AGENTS.md), regex pochodzi z Tasks planu i przyjmuje wszystkie istniejące epiki
  - `[low]` `[patch]` edge: względny `-ReportRoot` daje względną ścieżkę w linii `LIVE-RUN` — `GetUnresolvedProviderPathFromPSPath` przed `Join-Path`
  - `[low]` `[reject]` edge: błąd zapisu zdarzenia `end` po `report.json` zamienia werdykt na `could-not-run` — kierunek bezpieczny, wymaga awarii dysku
  - `[low]` `[reject]` edge: `GetFullPath` rzuca przy niedozwolonym znaku w `-Root` i skrypt kończy się kodem 1 bez linii odmowy — przełącznik testowy, wymaga błędnego argumentu; poprawka to dodatkowy try/catch
  - `[low]` `[patch]` edge: `[int]$null` daje 0, gdyby potok nic nie zwrócił — `if ($null -eq $pipelineCode) { exit 2 }` (nieosiągalne dziś, fail-closed)
  - `[low]` `[reject]` edge: błąd `Get-ChildItem` na folderze raportów w retencji kończy bieg — folder jest właśnie utworzony; spec dotyczy błędu usuwania, nie listowania
  - `[medium]` `[patch]` edge: straż nie widzi innego checkoutu, junction ani krótkiej nazwy `-Root` — odmowa przy `tools\live-run.ps1` w `-Root` (ta sama poprawka co wyżej)
  - `[low]` `[reject]` edge: `-ReportRoot` przez junction lub nazwę 8.3 do `%LOCALAPPDATA%\MediaStation` — ścieżki porównywane jako tekst wg spec; test używa folderu tymczasowego, rozwiązywanie linków to nowa funkcja
  - `[low]` `[reject]` edge: tworzenie folderu biegu nie jest atomowe — kolizja nazwy 1 na 16,7 mln w sekundzie; kontrola istnienia rzuca głośny błąd
  - `[low]` `[reject]` edge: `git -C` w katalogu tymczasowym wewnątrz innego repo daje `sha` rodzica — `%TEMP%` nie leży w repo; spec mówi `git -C <Root> rev-parse HEAD`
  - `[low]` `[patch]` edge: nieznany wynik daje zielony — ten sam wiersz co drugi wiersz blind
  - `[low]` `[patch]` edge (claim): linia `LIVE-RUN` z względną ścieżką — ten sam wiersz co względny `-ReportRoot`
  - `[low]` `[reject]` edge (claim): błąd listowania w retencji — ten sam wiersz co wyżej
  - `[medium]` `[patch]` edge (claim): straż porównuje tylko tekst `-Root` z repo skryptu — ten sam wiersz co wyżej
  - `[low]` `[reject]` edge (claim): ostatnia linia `none` przy istniejącym `report.json` — ten sam wiersz co późny błąd
  - `[low]` `[reject]` verification-gap: wejście `-TestPipeline` nie jest testowane procesem — zamiar wyklucza to wprost („test nigdy nie uruchamia potoku z `-Root` w prawdziwym repo”, strażnik tylko w pamięci); odmowy sprawdzone ręcznie, zob. Verification
  - `[medium]` `[patch]` verification-gap: `sha` testowany tylko jako `null` — przypadek `report-sha-from-git` (repo tymczasowe, 40 hex, `null` poza repo, wartość w raporcie)
  - `[medium]` `[patch]` verification-gap: brak testu zdarzenia `error` i wyjątku invokera — przypadki `pipeline-seams-and-an-invoker-that-throws` i `pipeline-late-failure-writes-an-error-event`
  - `[medium]` `[patch]` verification-gap: brak testu linku i błędu usuwania w retencji — `pipeline-retention` tworzy junction, sprawdza plik w celu, wpis `errors`
  - `[low]` `[patch]` verification-gap (inne): linia `RESULT` bez asercji — `Get-PipelineProblems` sprawdza całą linię z liczbami
  - `[low]` `[patch]` verification-gap (inne): `board` i `model` bez asercji — sprawdzone nazwy pól `machine`; wartości zależą od maszyny, więc nie są porównywane
- patched entries (at entry verdict): medium 4 (sha, błąd invokera i zdarzenie `error`, link w retencji, straż), low 5 (nieznany wynik, względna ścieżka, `exit 2` przy `$null`, stała 90, linia `RESULT` i pola `machine`).

## Design Notes

Decyzje (2026-12-13 (auto), Plan 6.8; AD-22 ich nie ustala):
- Prawdziwa ścieżka zostaje `exit 2`: bez odmowy przy `live_run = false` (wpis 17) potok uruchomiłby żywe checki. Dlatego potok ma jedną funkcję, którą test woła przez `-TestPipeline` ze strażnikiem, a wpis 17 woła ją po swoich krokach 1-4.
- Werdykt: `fail` przed `could-not-run` (bieg z regresją jest czerwony, nawet gdy coś nie biegło). Zero pozycji to `green` (dosłownie AD-22; wpis 17 zawsze dodaje pozycje L5).
- `runId` = czas startu UTC i 6 hex. Wiek do retencji pochodzi z nazwy, nie z dat plików: zapis do starego katalogu nie odmładza go, a test używa fałszywego zegara. Nazwa spoza wzoru (np. `tree`) nigdy nie znika. Granica: dokładnie 90 dni zostaje.
- Retencja biegnie po utworzeniu katalogu tego biegu, aby jej wynik był w `run.jsonl`.
- Para `trigger`/`scope` sprawdzana przed startem; zła para to błąd, nie bieg.
- Pola `machine`: `computerName`, `board`, `model`. `sha` jest `null`, gdy `-Root` nie jest repo (tak w `-TestPipeline`); wpis 17 podaje SHA worktree biegu.
- Błąd skryptu po starcie: `LIVE-RUN could-not-run none`, kod 2, aby Lead zawsze miał ostatnią linię do odczytu.

Przykład `report.json`:

```json
{ "schemaVersion": 1, "runId": "20261213T101500Z-3fa9c1", "trigger": "epic", "scope": "epic-zywy-bieg-raz-na-epike",
  "machine": { "computerName": "ALDER", "board": "B760 Pro RS/D4", "model": "B760 Pro RS/D4" }, "sha": null,
  "startedAt": "2026-12-13T10:15:00.000Z", "endedAt": "2026-12-13T10:15:04.120Z", "verdict": "green",
  "items": [ { "id": "check-fake-a#5", "mapStatus": "live-only", "result": "excluded", "reason": "DW-1", "evidence": "tools/check-fake-a.ps1: STEP 5 FAIL (excluded DW-1)" } ] }
```

## Verification

Etap weryfikacji wyłączony i żywe checki wyłączone: dev zapisuje tu każde polecenie (polecenie, kod wyjścia, commit), na maszynie zidentyfikowanej jak w AGENTS.md. Pełne biegi testów: log `%TEMP%\mediastation-briefs\6.8-dev-test-<k>.log` i nazwa każdego czerwonego testu.

**Commands:**
- `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/live-run.ps1 -SelfTest` -- expected: kod 0, `SELFTEST PASS: <n> cases` w obu (n > 64), każdy nowy przypadek `CASE PASS`.
- `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest -BreakRule verdict`, to samo z `retention` i `report` -- expected: kod 1 i `CASE FAIL verdict-one-could-not-run`, `CASE FAIL retention-selects-older-than-90-days`, `CASE FAIL report-has-all-ad22-fields`.
- `pwsh -NoProfile -File tools/live-run.ps1 -ShowPlan` -- expected: kod 0, linia `PLAN invocations=...` jak na `master`.
- `pwsh -NoProfile -File tools/live-run.ps1` -- expected: kod 2, `built by entry 17`.
- `Get-ChildItem "$env:LOCALAPPDATA\MediaStation\live-runs" -Force -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Name` przed self-testami i `dotnet test` oraz po nich -- expected: ta sama lista (albo brak folderu w obu).
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- expected: kod 0, `failed 0`; log `6.8-dev-test-<k>.log`.
- `tools/run-gates.ps1 -Ref 6.8` w tle, limit 45 min lub więcej, czekanie na koniec w tej samej turze -- expected: `GATE PASS`, `DOTNET ... failed=0`, `RUNNER selftest ... failed=0`, `MAP covered=<a> live-only=<b> gap=0` z `a` >= 33.
- Kontrola CRLF i ASCII nowych i zmienionych `tools/live-run*` oraz `git diff --stat` -- expected: bez gołego LF, bez bajtów > 127, tylko własne linie.

**Wyniki (Dev 6.8, ALDER: `COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`; 2026-12-13):**

Kod po review: commit `535bfbe213e55716863965592fb3b8b08712756a`; kod przed review: `874edddc`.

- `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` -- kod 0, `SELFTEST PASS: 94 cases` (commit `535bfbe2`; przed review 89 przypadków na `874edddc`).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/live-run.ps1 -SelfTest` -- kod 0, `SELFTEST PASS: 94 cases` (commit `535bfbe2`). Każdy nowy przypadek `CASE PASS`.
- `... -SelfTest -BreakRule verdict` -- kod 1, `CASE FAIL verdict-one-could-not-run` (i `verdict-unknown-result-is-could-not-run`); `-BreakRule retention` -- kod 1, `CASE FAIL retention-selects-older-than-90-days`; `-BreakRule report` -- kod 1, `CASE FAIL report-has-all-ad22-fields` (commit `535bfbe2`, pwsh 7).
- `pwsh -NoProfile -File tools/live-run.ps1 -ShowPlan` -- kod 0, `PLAN invocations=32 run=31 skip=1 bad=0` (commit `535bfbe2`).
- `pwsh -NoProfile -File tools/live-run.ps1` -- kod 2, `live-run: the live run is built by entry 17; use -SelfTest or -ShowPlan` (commit `535bfbe2`).
- Straż `-TestPipeline` na prawdziwym skrypcie, bez startu czegokolwiek: bez `-ReportRoot` -- kod 2 `refused: no -ReportRoot`; `-ReportRoot` w `%LOCALAPPDATA%\MediaStation\live-runs` -- kod 2 `refused: -ReportRoot is in ...`; `-Root` innego checkoutu (`C:\Users\fpiec\mediastation`) -- kod 2 `refused: -Root holds tools\live-run.ps1` (commit `535bfbe2`).
- `Get-ChildItem "$env:LOCALAPPDATA\MediaStation\live-runs"`: folder nie istnieje przed self-testami, po self-testach i `dotnet test`, po obu bramkach (lista taka sama).
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- kod 0, `failed: 0`, `total: 6439`; log `%TEMP%\mediastation-briefs\6.8-dev-test-1.log`; commit `874edddc`; czerwonych testów brak.
- `tools/run-gates.ps1 -Ref 6.8` na `874edddc` -- kod 0, `GATE PASS`, `DOTNET passed=6439 failed=0 skipped=0`, `RUNNER selftest passed=5334 failed=0`, `MAP covered=33 live-only=252 gap=0`; log `%TEMP%\mediastation-briefs\6.8-dev-gate-1.out.log`; wiersz `live-run` w 5.1 i 7: 89 przypadków.
- `tools/run-gates.ps1 -Ref 6.8-2` na `535bfbe2` (kod po review) -- kod 0, `GATE PASS`, `DOTNET passed=6439 failed=0 skipped=0 desktopExcluded=110`, `RUNNER dotnet passed=3812 failed=0`, `RUNNER vitest passed=2476 failed=0`, `RUNNER vitest-edge passed=112 failed=0`, `RUNNER node passed=131 failed=0`, `RUNNER selftest passed=5334 failed=0 skipped=0`, `RUNNER check passed=1574 failed=0 skipped=16`, `CHECKS runs=14 failed=0`, `MAP covered=33 live-only=252 gap=0`; log `%TEMP%\mediastation-briefs\6.8-dev-gate-2.out.log`; wiersz `live-run` w 5.1 i 7: 94 przypadki (`...\6.8-2-gate\selftests\live-run-5.1.out.txt`, `live-run-7.out.txt`).
- CRLF i ASCII `tools/live-run.ps1`, `tools/live-run/report.ps1`: 0 bajtów > 127, 0 gołych LF. `git diff --stat 44338724..HEAD`: 3 pliki (plan, `tools/live-run.ps1`, `tools/live-run/report.ps1`), tylko własne linie.
**Live (not-applicable: live checks off):**
- Prawdziwy bieg `tools/live-run.ps1` na prawdziwej mapie z raportem w `%LOCALAPPDATA%\MediaStation\live-runs` -- not-applicable, reason `live checks off` (także `verification stage off`; ścieżka bez przełączników i tak kończy się kodem 2 do wpisu 17).
- Odczyt `report.json` przez Epic Leada po żywym biegu epiki -- not-applicable, reason `live checks off`.

## Auto Run Result

Dev 6.8 (bmad-build-auto, trasa `full`, attempt 1), 2026-12-13, ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`), baza `44338724611bc8607586949a391821f02d6bd8b7`. Live checks off, verification stage off. Status: `built`.

**Zmiana.** Potok raportu biegu: werdykt i kod wyjścia (0/1/2), `run.jsonl` i `report.json` z polami AD-22, linia `LIVE-RUN <verdict> <ścieżka>`, `runId`, retencja katalogów starszych niż 90 dni (wiek z nazwy, `tree` zostaje) i jedna funkcja potoku `Invoke-LiveRunPipeline`. Prawdziwa ścieżka bez przełączników zostaje `exit 2` do wpisu 17; potok woła tylko test przez `-TestPipeline` (ze strażą) na fałszywej mapie i fałszywych checkach w folderze tymczasowym.

**Pliki.**
- `tools/live-run/report.ps1` (nowy) -- funkcje czyste i I/O potoku raportu.
- `tools/live-run.ps1` -- dot-source, parametry `-ReportRoot`, `-Trigger`, `-Scope`, `-TestPipeline`, `-BreakRule` `verdict|retention|report`, pomoc; 30 nowych przypadków self-testu (64 -> 94).
- Ten plan -- Implementation Notes, Review Triage Log, Verification.

**Review (4 soczewki, thorough).** 30 findings: high 0, medium 7, low 22, false 1. Patche: 9 wpisów (medium 4: test `sha`, test błędu invokera i zdarzenia `error`, test linku w retencji, straż odmawia innego checkoutu; low 5: nieznany wynik daje `could-not-run`, względny `-ReportRoot` -> pełna ścieżka, `exit 2` przy braku kodu potoku, stała 90, asercje linii `RESULT` i pól `machine`). Odroczone: 0. Odrzucone (z powodem w Review Triage Log): 15 wierszy, m.in. późny błąd zapisu po `report.json` (kierunek bezpieczny), brak limitu rozmiaru linii checków, kolizja `runId` 1 na 16,7 mln, `sha` bez stanu brudnego drzewa (wpis 17 podaje SHA czystego worktree), proces-testowa straż `-TestPipeline` (zamiar wyklucza), regex `epic-<slug>` (false).

**Rekomendacja review następczego: `true`.** Patche medium to 4 wpisy (próg: dwa lub więcej). Niezweryfikowane niezależnie ryzyko: nowe przypadki self-testu zależą od zachowania hosta (junction, `[Console]::SetError`, `6>&1` na `Write-Host`, `git commit` w repo tymczasowym) i od nowej odmowy straży (`tools\live-run.ps1` w `-Root`); przeszły w 5.1 i 7 oraz w bramce, ale nikt ich po patchu nie przejrzał.

**Weryfikacja.** Zob. `## Verification`, "Wyniki": self-test 94 przypadki w 5.1 i 7, break-rule `verdict|retention|report` kod 1 z `CASE FAIL` nazwanego przypadku, `-ShowPlan` bez zmian, ścieżka bez przełączników kod 2, `dotnet test` 0 czerwonych (6439), `tools/run-gates.ps1` `GATE PASS` na `874edddc` i na `535bfbe2` (`MAP covered=33 gap=0`), katalog `%LOCALAPPDATA%\MediaStation\live-runs` nie istnieje przed ani po. Pozycje żywe: `not-applicable`, powód `live checks off` i `verification stage off`.

**Ryzyka resztkowe (stan przed niezależnym review).** Prawdziwa ścieżka i domyślny folder raportów nie są ćwiczone (wpis 17). Straż `-TestPipeline` porównuje ścieżki jako tekst i odmawia po `tools\live-run.ps1` w `-Root`; link do `%LOCALAPPDATA%\MediaStation` w `-ReportRoot` nie jest rozwiązywany. `run.jsonl` zapisuje pełne linie wyjścia checków bez limitu rozmiaru (retencja 90 dni).

## Independent review

Review 6.8 (`bmad-review`, pełny review bez wskazanych soczewek), 2026-12-13, ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`). Diff `44338724..83e9b6bc` gałęzi `worktree/crystal-comet` (`git merge-base --is-ancestor 44338724 HEAD`: kod 0). Soczewki: `adversarial` (18 findings), `edge-case-hunter` (12, w tym 2 `claim`), `verification-gap` (4); soczewki redakcyjne nie dotyczą diffu kodu. Ten review nie ufał `## Review Triage Log` ani `## Auto Run Result`; ryzyko z `also_consider` (zachowanie hosta w nowych przypadkach, odmowa straży `-TestPipeline`) sprawdził sam. Przed patchami self-test: 94 przypadki, kod 0 w 5.1 i 7 (`%TEMP%\mediastation-briefs\6.8-review-test-1.log`, `-2.log`).

Identyfikatory: `adv-<n>`, `ech-<n>`, `vg-<n>` to numer findingu w raporcie soczewki. Nakładanie się soczewek to sygnał: zgrupowane niżej.

**Triage.**

Patch (wszystkie (auto)):
- P1 `adv-1`, `ech-1`, `ech-12` (claim): straż i potok czytały `-ReportRoot` na dwa sposoby (`GetFullPath` i dostawca PowerShell). Sprawdzone: `~\x` daje dla straży `<cwd>\~\x`, dla potoku `C:\Users\fpiec\x`. Patch: blok `-TestPipeline` rozwiązuje `-Root` i `-ReportRoot` raz (`GetUnresolvedProviderPathFromPSPath`) i daje te same ścieżki straży i potokowi.
- P2 `adv-2`: straż ufała tylko `%LOCALAPPDATA%`. Patch: straż pyta o trzy foldery: zmienną, folder znany (`GetFolderPath('LocalApplicationData')`) i `AppData\Local` prawdziwego profilu (`GetFolderPath('UserProfile')`). Trzeci jest potrzebny: w PowerShell 7 folder znany idzie za zmienioną `USERPROFILE`, a `~` za prawdziwym profilem (zob. "Zdarzenie").
- P3 `adv-3`, `ech-5`: kopia bez `tools\live-run.ps1` przechodziła straż. Patch: odmowa także, gdy `-Root` ma `tools\coverage-map.json` albo `.git`.
- P4 `ech-2`, `ech-11` (claim), `adv-17`: `-Trigger bogus` dawał błąd wiązania, kod 1 i brak linii `LIVE-RUN` (sprawdzone: kod 1). Patch: `-Trigger` bez `ValidateSet`; zły trigger zatrzymuje `Test-LiveRunTriggerScope` (kod 2, `LIVE-RUN could-not-run none`). Przypadek par dostał `bogus` i `EPIC`.
- P5 `adv-5`: odmowa szła na stdout i bez linii `LIVE-RUN`. Patch: komunikat na strumień błędów, ostatnia linia `LIVE-RUN could-not-run none`, kod 2; pomoc `-TestPipeline` opisuje wszystkie odmowy.
- P6 `adv-4`, `ech-8`: `-TestPipeline -BreakRule verdict` dawał fałszywy zielony. Patch: `-TestPipeline` odmawia z `-BreakRule`.
- P7 `adv-6`: wyjątek poza potokiem dawał kod 1 (czerwony). Patch: cały blok `-TestPipeline` w `try/catch`: kod 2 i `LIVE-RUN could-not-run none`; kod potoku spoza 0, 1, 2 to kod 2.
- P8 `vg-1`, `adv-7`: nikt nie widział odmowy w skrypcie. Patch: nowy przypadek `test-pipeline-refusals-in-the-script` (dziecko z `-TestPipeline`): brak `-ReportRoot`, inny checkout, `-ReportRoot` w fałszywym `%LOCALAPPDATA%`, `-BreakRule`, `~` (tylko 5.1, zob. "Zdarzenie") i brak mapy; każdy: kod 2, komunikat odmowy, ostatnia linia stdout `LIVE-RUN could-not-run none`, zero wywołań checków, brak folderu raportów.
- P9 `vg-2`, `adv-11`, `ech-10`: `mapStatus`, `evidence` i `reason` pozycji nie były sprawdzane. Patch: `Get-PipelineProblems` sprawdza `reason` (`DW-1` dla `excluded`, `no-content`, `busy`), `mapStatus` `live-only` i linię `STEP` w `evidence`; `report-has-all-ad22-fields` sprawdza wartości `mapStatus` i `evidence`.
- P10 `vg-4`: zdarzenia `invocation` i `end.report` nie były sprawdzane. Patch: każde `invocation` ma `key`, `script` i linie `STEP`; `end.report` to ścieżka z linii `LIVE-RUN`.
- P11 `vg-3`: gałąź nieudanego usunięcia w retencji nie miała testu. Patch: `pipeline-retention` trzyma otwarty plik w katalogu sprzed 120 dni: katalog zostaje, `errors` ma jego wpis, werdykt zielony.
- P12 `adv-9`, `ech-9`: rzut kroku hosta (junction) kończył self-test bez linii `CASE`. Patch: `pipeline-retention` w `try/catch/finally` (`CASE FAIL` z powodem), sprzątanie linku tylko gdy istnieje.
- P13 `adv-8`, `ech-3`, `ech-4`: commit w repo tymczasowym dziedziczył `GIT_*`, podpis i hooki. Patch: zmienne `GIT_*` usunięte na czas wywołań (przez `Remove-Item Env:`; `SetEnvironmentVariable($n, $null)` w PowerShell 7 ustawia `''` i psuje git, sprawdzone), `-c commit.gpgsign=false -c core.hooksPath=NUL`, czytelny powód, gdy git nie jest w PATH.
- P14 `adv-12`: wiersz `$null` w wynikach był pomijany. Patch: `$null` to `could-not-run`; przypadek `verdict-unknown-result-is-could-not-run` ma ten wiersz.
- P15 `adv-13`: `Write-LiveRunEvent` z pustą `-Path` pisałby do pliku dowodów kontekstu checku. Patch: rzut.
- P16 `adv-16`: `report.json` miał CRLF z `ConvertTo-Json` i końcowe LF. Patch: same `\n`; `Get-PipelineProblems` sprawdza brak CR.
- P17 `adv-14`: kolejność połączonych strumieni dziecka nie jest pewna. Patch dokumentacji: kontrakt to ostatnia linia stdout (komentarz `report.ps1`, pomoc).
- P18 `adv-18`: brak mutacji dla reguły "same `not-applicable` i `excluded` dają zielony". Patch: `-BreakRule verdict-excluded` (`excluded` blokuje), przypadek `break-rule-verdict-excluded-is-red` wymaga `CASE FAIL verdict-not-applicable-and-excluded-are-green`.

Defer:
- `adv-8` (część o `Get-LiveRunSha` w potoku) -- `DW-NEW-6.8-1`: `sha` może pochodzić z repo wskazanego przez `GIT_DIR` procesu; należy do wpisu 17 (worktree biegu).
- `ech-7` -- `DW-NEW-6.8-2`: zegar przesunięty o ponad 90 dni do przodu usuwa wszystkie katalogi biegów; reguła jest zgodna z AD-22.

Reject:
- `adv-10`, `ech-6` (link zagnieżdżony w starym katalogu biegu, `Remove-Item -Recurse` w 5.1): nie odtworzone na ALDER. Próba: katalog z junction w podkatalogu; `Remove-Item -Recurse -Force` w Windows PowerShell 5.1 usunął katalog i link, plik celu został. Katalogi biegów robi tylko ten skrypt i nie robi w nich linków.
- `adv-15` (dynamiczny zasięg `$lateRoot` w invokerze testu, jedna linia na strumieniu błędów): przypadek działa w 5.1 i 7; to styl testu, nie błąd.
- `adv-2` (część o nazwach 8.3 i prefiksie `\\?\`): straż jest tylko testowa; ścieżki dostaje od wywołującego testu, który ich tak nie podaje.

**Zdarzenie (prawdziwy folder raportów).** Pierwszy bieg self-testu po patchach w PowerShell 7 (`6.8-review-test-4.log`) zapisał jeden katalog biegu w prawdziwym `%LOCALAPPDATA%\MediaStation\live-runs` (`20261213T102808Z-175367`, `run.jsonl` i `report.json` z fałszywego checku `check-fake-b`). Przyczyna: wiersz `~` przypadku `test-pipeline-refusals-in-the-script` podmienia `USERPROFILE`, `HOMEDRIVE` i `HOMEPATH` dziecka; w PowerShell 7 `~` idzie za prawdziwym profilem, a folder znany `LocalApplicationData` za zmienioną `USERPROFILE`, więc straż (wtedy z dwoma folderami) porównała z folderem fałszywym. Folder `live-runs` powstał w tym biegu (czas utworzenia 11:28:08, ta sama sekunda) i nie miał innej zawartości; review usunął katalog biegu i pusty `live-runs`, `MediaStation` (starszy) został. Naprawa: trzeci folder w straży (P2) i wiersz `~` tylko w Windows PowerShell 5.1, gdzie `~` dziecka idzie za `HOMEDRIVE` i `HOMEPATH` do fałszywego domu. Po naprawie: folder `%LOCALAPPDATA%\MediaStation\live-runs` nie istnieje po self-testach w 5.1 i 7.

**Weryfikacja (ALDER, kod po patchach review).**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/live-run.ps1 -SelfTest` -- kod 0, `SELFTEST PASS: 96 cases`; log `%TEMP%\mediastation-briefs\6.8-review-test-5.log`.
- `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` -- kod 0, `SELFTEST PASS: 96 cases`; log `%TEMP%\mediastation-briefs\6.8-review-test-6.log`. Nowe przypadki: `test-pipeline-refusals-in-the-script`, `break-rule-verdict-excluded-is-red`; zmienione przypadki `CASE PASS` w obu.
- Wcześniejsze biegi po patchach: `6.8-review-test-3.log` (5.1, kod 0, 96), `6.8-review-test-4.log` (7, kod 1: `CASE FAIL test-pipeline-refusals-in-the-script` (wiersz `~`, zob. "Zdarzenie") i wyjątek w `report-sha-from-git` (`GIT_DIR=''`, P13)). Oba naprawione przed biegami 5 i 6.
- Verify ticketu: (1) przypadki `verdict-*` i `pipeline-green|fail|could-not-run|not-applicable-and-excluded`: 0, 1, 2, 0 -- pass; (2) `report-has-all-ad22-fields` i `Get-PipelineProblems` (pola AD-22, `ConvertFrom-Json` w obu edycjach, ostatnia linia `LIVE-RUN <verdict> <ścieżka>`) -- pass; (3) `retention-selects-older-than-90-days` i `pipeline-retention` -- pass; (4) wspólny verify epiki: bramka niżej.
- CRLF i ASCII `tools/live-run.ps1`, `tools/live-run/report.ps1`: 0 bajtów > 127, 0 gołych LF.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 6.8-review` (raz, w tle, po czekaniu na mutex bramki) -- kod 0, ostatnia linia `GATE PASS`; `DOTNET passed=6439 failed=0 skipped=0 desktopExcluded=110`, `RUNNER dotnet passed=3812 failed=0 skipped=0`, `RUNNER vitest passed=2476 failed=0 skipped=0`, `RUNNER vitest-edge passed=112 failed=0 skipped=0`, `RUNNER node passed=131 failed=0 skipped=0`, `RUNNER selftest passed=5334 failed=0 skipped=0`, `RUNNER check passed=1574 failed=0 skipped=16`, `CHECKS runs=14 failed=0`, `MAP covered=33 live-only=252 gap=0`; log `%TEMP%\mediastation-briefs\6.8-review-merge-gate.log`, logi kroków `%TEMP%\mediastation-briefs\6.8-review-gate\`; wiersz `live-run` w 5.1 i 7: `SELFTEST PASS: 96 cases`. Czerwonych testów brak.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` -- kod 0, `SELFTEST PASS (55 cases)`; `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` -- kod 0, `SELFTEST PASS (55 cases)` (logi `6.8-review-gate-selftest-5.1.log`, `-7.log`).
- Testów Desktop nie uruchomiono (`dotnet test` tylko w bramce, z filtrem `Category!=Desktop`).
- `%LOCALAPPDATA%\MediaStation\live-runs` po bramce: nie istnieje (zob. "Zdarzenie").
- Żywe pozycje verify: `not-applicable`, powód `live checks off`.

Status planu: `built` (bez zmian). Rekomendacja kolejnego review: brak; patche review mają testy i przeszły bramkę.
