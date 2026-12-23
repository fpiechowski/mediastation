---
title: 'Noc sondy kończy się podsumowaniem: summary po biegu -Trigger probe (DW-554)'
type: feature
ticket: '11'
created: '2026-12-23'
status: built
baseline_revision: '524723341d6881c5ca0b323ed30d43d8a12a8ee0'
route: full
route_source: pinned
risk: high
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context:
  - _bmad-output/initiative-headless-tests/tickets/epic-nocna-sonda-dryfu/epic-nocna-sonda-dryfu-retrospective.md
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
warnings: []
deferred:
  - summary: >-
      DW-NEW-7.11-1: alarm nocy z toastem, który się nie pokazał (`failed` albo `no-desktop`), nie jest ponawiany, bo `writeSummary` zapisuje `last-alert.txt` przed sinkiem.
    evidence: |-
      `tools/drift-probe-summary.mjs` `writeSummary` zapisuje tekst alarmu, potem woła sink; następne wywołanie widzi ten sam tekst (`alert: same`, `toast: none`). To decyzja planu 7.6 (test `R6-A4`), ale po 7.11 wywołanie biegnie po każdym biegu, więc skutek jest widoczny: ślad zostaje tylko w linii `SUMMARY ...` i w `summary.json`.
    location: >-
      tools/drift-probe-summary.mjs (writeSummary)
    severity: medium
---

<intent-contract>

## Intent

**Traces:** R6, R4

**Problem:** 7.6 zbudował polecenie `summary` (`tools/drift-probe-summary.mjs`: `summary.json`, noc `missed`, `last-alert.txt`, toast), ale żaden kod go nie woła (retro S1, D1; DW-554). Część „noc bez raportu to `missed`” z Done when 3 i powiadomienie z Done when 4 są dziś spełnione tylko w narzędziu.

**Approach:** Skrypt biegu woła `summary` raz po każdym biegu `-Trigger probe`, na końcu `Invoke-LiveRunPipeline` (`tools/live-run/report.ps1`): po `finally` z lockiem, po zapisie `report.json` i po zdarzeniu `end`. Wywołanie idzie przez nowy szew `-ProbeSummary` i nie zmienia kodu wyjścia ani werdyktu. CLI dostaje szew toastu przez zmienną środowiska `MS_DRIFT_PROBE_TOAST_FILE`.

## Boundaries & Constraints

**Always:**
- R4: wywołanie `summary` biegnie po zwolnieniu `foreground.lock` (zdarzenie `lock` z `action: release` w `run.jsonl` stoi przed zdarzeniem `summary`, gdy lock był wzięty). `summary` tylko czyta folder biegów i pisze w folderze `--out`; nie commituje, nie startuje Edge, nie robi wywołania sieci (C1).
- AD-22: ostatnia linia stdout biegu zostaje `LIVE-RUN <verdict> <pełna ścieżka report.json>`. Żadna linia `summary` nie zaczyna się od `LIVE-RUN `. Kod wyjścia i `verdict` w `report.json` liczy się bez `summary`.
- R6: wynik `summary` (`alert`, `toast`) albo jego błąd stoi w zdarzeniu `summary` w `run.jsonl` i w jednej linii `SUMMARY ...` na stdout.
- Blok `summary` nigdy nie rzuca wyjątku do `catch` potoku: wyjątek tam dałby `LIVE-RUN could-not-run none` i exit 2 po zapisanym raporcie, czyli zmianę werdyktu.
- Żaden test nie pisze do prawdziwego `%LOCALAPPDATA%\MediaStation` i nie pokazuje prawdziwego toastu. Każde wywołanie prawdziwego `drift-probe-summary.mjs` w self-teście biegnie z `MS_DRIFT_PROBE_TOAST_FILE` ustawioną na plik tymczasowy.
- Teksty w zdarzeniu `summary` przechodzą przez `Protect-LiveRunProbeText` albo `Format-LiveRunProbePath` (bez nazwy konta Windows, DW-547).

**Never:**
- Nie wołać `summary` jako drugiego kroku akcji zadania i nie zmieniać `tools/register-drift-probe-task.ps1` (plik wpisu 12, ticket 7.12 buduje się równolegle; decyzja Sofii 2026-12-23 (auto)).
- Nie zmieniać architektury: nowa kolejność w AD-21, nowe zdarzenie `summary` i zdanie AD-23 „żaden kod nie woła jeszcze polecenia `summary`” (ARCH ok. :1407) idą do Winstona przez Initiative Leada (retro W2).
- Nie wołać `summary` przy `-Trigger epic`, `backlog`, `measure`, przy odmowie startu (`live-run-off`, `worktree`, `-AllowLocked` przy innym triggerze niż `measure`) ani na ścieżce błędu skryptu (`catch` potoku, brak `report.json`).
- Nie przepuszczać `summary` przez istniejący szew `-ProbeRunner`: zmieniłby listę narzędzi w istniejących przypadkach (`Calls 'tonight,capture,assess'`) i dałby `summary` limit 30 min i stop przy wejściu osoby.
- Nie dodawać czytelnika agentowego raportu (retro X1) ani zmian w skillach `fp-*`.
- Nie uruchamiać żywego biegu, nie ustawiać `live_run`, nie rejestrować zadania.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| R4-S1 | Zdrowy bieg sondy | `-Trigger probe`, pozycja `pass` | Szew `-ProbeSummary` wołany 1 raz z `summary --config <Root>\tools\drift-probe.config.json --runs <ReportRoot> --out <SummaryOut>`; w chwili wywołania `report.json` istnieje, a plik locka nie; w `run.jsonl` `lock` (release) i `end` przed `summary`; linia `SUMMARY done ...` przed `RESULT` i `LIVE-RUN green <ścieżka>`; exit 0 | Brak błędu |
| R4-S2 | Pozycja `drift` albo `could-not-run` | Pozycja `fail drift`; pozycja `could-not-run limit` | Szew wołany 1 raz; werdykt i kod jak bez `summary` (red/1, could-not-run/2) | Brak błędu |
| R4-S3 | Stop biegu | Stop przed pierwszą pozycją (`busy`, `locked`; bez locka) i `user-returned` w trakcie | Szew wołany 1 raz; przy stopie przed lockiem brak zdarzeń `lock`, `summary` po `end` | Brak błędu |
| R4-S4 | Inny trigger albo odmowa | `epic`, `backlog`, `measure`; start `probe` przy `live_run` false; `probe` z `-AllowLocked` | Szew wołany 0 razy; brak zdarzenia i linii `SUMMARY` | Odmowa jak dziś (exit 2) |
| R6-S5 | Błąd `summary` | Szew: exit 1 z JSON `error`; linie bez JSON; `TimedOut`; wyjątek; exit 2 `refused no-window` | Kod wyjścia, `verdict` i ostatnia linia jak bez `summary`; zdarzenie `summary` z `result: error` i niepustym `error`; linia `SUMMARY error <tekst>` | Błąd tylko w zdarzeniu i w linii, nigdy zmiana werdyktu |
| R6-S6 | Prawdziwe narzędzie | Kopia `drift-probe-summary.mjs` w drzewie tymczasowym, config z oknem, folder biegów: ostatnia skończona noc z raportem `drift`, wcześniejsze noce bez raportu; `MS_DRIFT_PROBE_TOAST_FILE` = plik tymczasowy | `summary.json` z nocą `missed` i ostatnią nocą `drift` z `runId`; `last-alert.txt` z `drift` i `runId`; `toast: file`; plik szwu ma 1 linię JSON z `outcome: drift`; drugie wywołanie: `alert: same`, `toast: none` | Brak błędu |
| R6-S7 | Szew toastu w CLI | `main` z `env.MS_DRIFT_PROBE_TOAST_FILE` i bez `sink` | Alert idzie do pliku, wynik `toast: file`, `toastSink` (i `spawn`) nie biegnie; jawny `sink` wygrywa ze zmienną; pusta zmienna albo jej brak daje `toastSink` | Brak błędu |
| R4-S8 | Brak narzędzia w drzewie | Drzewo biegu bez `tools\drift-probe-summary.mjs` (np. pierwszy bieg zatrzymany przed budową drzewa) | Prawdziwy runner nie startuje `node`; wynik `ExitCode -1` i linia `live-run: the summary tool is not in the tree of the run: ...`; zdarzenie `summary` z błędem | Błąd tylko w zdarzeniu i w linii |

</intent-contract>

## Code Map

- `tools/live-run/report.ps1` -- `Invoke-LiveRunPipeline` (:237-638). Lock zwalnia `finally` (:573-583); potem wyniki, `Write-LiveRunReport` (:612), zdarzenie `end` (:613), znacznik pomiaru (:616-623), `RESULT` (:625), `Format-LiveRunLine` (:626), `return` kodu (:627). `catch` (:629-637) daje `LIVE-RUN could-not-run none` i 2. Walidacja szwów: :283-295 (wzór: `needs -ProbeRunner` :292). `$emit` (:310). Nagłówek pliku (:3-17) i komentarz funkcji (:238-274) opisują szwy i reguły `-BreakRule`.
- `tools/live-run/probe.ps1` -- `$script:LiveRunProbeTools` (:26), `ConvertFrom-LiveRunProbeOutput` (:60), `Format-LiveRunProbePath` (:80), `Protect-LiveRunProbeText` (:102), `Get-LiveRunProbeField` (:134), `Get-LiveRunProbeProcessText` (:143), `Invoke-LiveRunProbe` (:245; `tonight` dostaje `--config <Tree>\tools\drift-probe.config.json --runs <ReportRoot>`, :270), wzór runnera `Invoke-LiveRunProbeCall` / `New-LiveRunProbeRunner` (:315-335). Tu idą nowe funkcje `summary`.
- `tools/live-run/start.ps1` -- `Invoke-LiveRunStart` (:426-491): lista szwów przekazywanych z `-Seams` (:458), domyślny runner sondy (:476), wywołanie potoku (:481). `Invoke-LiveRunProcess` (:179-249; `-TimeoutMinutes` jest `[double]`, `-StopWhen` opcjonalny). `Get-LiveRunRealPaths` (:125-130: `ReportRoot = <L>\MediaStation\live-runs`, `Tree = <ReportRoot>\tree`). Drzewa biegu skrypt nie usuwa (zostaje w `live-runs\tree`), więc wywołanie w potoku zawsze biegnie przed ewentualnym zniknięciem drzewa.
- `tools/live-run.ps1` -- param `-BreakRule` z `ValidateSet` (:186) i pomoc (:79-150, `.PARAMETER BreakRule` :135, opis sondy :81-83). `Invoke-FakePipeline` (:1676-1746): parametr `-ProbeRunner`, fałszywy lock (`$lockPath`), zwraca `Code, Lines, Err, Events, Report, ById, Calls, LockLog, LockExists, RunDir`. `Get-FakeEvents` (:1748). `New-StartFixture` / `New-StartSeams` / `Invoke-StartRun` (:3347-3420). `New-LiveRunTestRepo` (:3269; fałszywe narzędzia sondy :3321-3327). Pomoce sondy (:4269-4352: `New-FakeProbeProcess`, `New-FakeProbeRunner`, `New-ProbeAnswers`, `New-ProbeCaptureAnswer`, `Invoke-ProbeRun`, `Get-ProbeItemProblems`). Wzory przypadków: prawdziwe `tonight` na folderze biegów (`probe-real-tonight-tool`, :4578-4619), podmiana `Invoke-LiveRunProcess` w zasięgu (`probe-real-runner-wires-the-input-stop`, :4713-4739), start z prawdziwym runnerem (`probe-start-builds-the-real-runner`, :4767-4777). `Invoke-BreakRuleCases` (:5348-5400: `$expected`, `$groupOf`; grupa jest wołana bez argumentów). `Invoke-LiveRunSelfTest` (:5402-5431; grupy przed `if ($BreakRule -eq '')` dostają regułę). `-ProbeAssessCases` (:5435), ścieżka prawdziwego biegu (:5516-5534).
- `tools/drift-probe-summary.mjs` -- `writeSummary` (:267-298; lista wyników sinka :293), `toastSink` (:323-333), `main` (:412-421; `sink = toastSink` domyślnie), `run` (:383-409). Wynik CLI `summary`: `{ result: 'done', nights, alert, toast, summaryPath, unreadable }`, exit 0; `refused no-window` exit 2; `error` exit 1. Dziś `tools/drift-probe.config.json` ma puste okno, więc prawdziwy bieg dostanie `refused no-window` aż do kroku użytkownika 5.
- `tools/drift-probe-summary.d.mts` -- typy `ToastResult` (:113), `Sink` (:114), `writeSummary` (:125-129), `main` (:148).
- `tools/drift-probe-summary.test.mjs` -- 26 testów `node:test`; wzór testów sinka `R6-A1`..`R6-A4` (:235-327) i testu CLI jako procesu (:427-447). Istniejących testów nie zmieniać.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-554 (:5919-5929): `status: open`, `owner: ticket 7.11`.
- Tylko do odczytu: `tools/register-drift-probe-task.ps1` (7.12), `tools/drift-probe.config.json`, architektura, `_bmad/custom/fp-lead-core.toml`.

## Tasks & Acceptance

**Execution:**
- [x] `tools/drift-probe-summary.mjs` -- Dodać `export const TOAST_FILE_ENV = 'MS_DRIFT_PROBE_TOAST_FILE'`, `export function fileSink(path)` (zwraca sink, który dopisuje `JSON.stringify(alert)` + `\n` do pliku przez `appendFileSync` i zwraca `'file'`) i `export function sinkFromEnv(env)` (niepusta po `trim()` wartość zmiennej → `fileSink(wartość)`, inaczej `toastSink`). `main`: `sink` bez wartości domyślnej, a `run` dostaje `sink ?? sinkFromEnv(env)`. `writeSummary`: lista uznanych wyników sinka dostaje `'file'`. Zaktualizować komentarz nagłówka (lista funkcji, zmienna). -- Szew toastu (d); bez zmiennej CLI działa jak dziś.
- [x] `tools/drift-probe-summary.d.mts` -- `ToastResult` dostaje `'file'`; deklaracje `TOAST_FILE_ENV`, `fileSink(path: string): Sink`, `sinkFromEnv(env?: Record<string, string | undefined>): Sink`. -- Typy zgodne z kodem.
- [x] `tools/drift-probe-summary.test.mjs` -- Nowe testy (nazwy w Verification): z szwem alert w pliku, `toast: file`, `toastSink` nie biegnie; CLI jako proces ze zmienną; jawny `sink` wygrywa; bez zmiennej i z pustą `sinkFromEnv` daje `toastSink`; `findNetworkCalls` na tekście pliku nadal pusty (istniejący test C1-N1). -- Verify (5).
- [x] `tools/live-run/probe.ps1` -- Dodać: `$script:LiveRunProbeSummaryTimeoutMinutes = 1`; `Get-LiveRunSummaryOut -ReportRoot` (czysta: `Join-Path (Split-Path -Parent <ReportRoot>) 'drift-probe'`); `Get-LiveRunProbeSummaryOutcome -Process` (czysta, reguły w Design Notes); `Invoke-LiveRunProbeSummary -Run -Tree -ReportRoot -OutDir` (składa argumenty, woła szew w `try`, nigdy nie rzuca, zwraca wynik z `Line`); `Invoke-LiveRunProbeSummaryCall -Id -Arguments` i `New-LiveRunProbeSummaryRunner -Tree [-TimeoutMinutes 1]` (prawdziwy szew: `node <Tree>\tools\drift-probe-summary.mjs <argumenty>` przez `Invoke-LiveRunProcess`, folder `-Tree`, limit 1 min, bez `-StopWhen`; brak `node` albo brak pliku narzędzia → wynik z `ExitCode -1` i jedną linią `live-run: ...`, bez startu procesu). Zaktualizować nagłówek pliku. -- Logika `summary` w jednym miejscu, obok runnera sondy.
- [x] `tools/live-run/report.ps1` -- `Invoke-LiveRunPipeline`: nowe parametry `[scriptblock]$ProbeSummary = $null` i `[string]$SummaryOut = ''`; przy `probe` bez `-ProbeSummary` wyjątek `live-run: the pipeline needs -ProbeSummary, the seam of the summary of the probe` (po sprawdzeniu `-ProbeRunner`, więc `-TestPipeline -Trigger probe` dalej mówi `needs -ProbeRunner`); pusty `-SummaryOut` → `Get-LiveRunSummaryOut -ReportRoot $ReportRoot` po rozwiązaniu `$ReportRoot`. Po `& $emit 'end'` i po bloku znacznika pomiaru, przed `RESULT`: przy `$Trigger -ceq 'probe'` i `$script:LiveRunBrokenRule -cne 'summary-call'` blok `summary` w `try { } catch { }` (Design Notes). Zaktualizować nagłówek (reguła `summary-call`) i komentarz funkcji. -- Miejsce wywołania (a), (b).
- [x] `tools/live-run/start.ps1` -- `Invoke-LiveRunStart`: `'ProbeSummary'` na liście szwów z `-Seams` (:458); przy `probe` bez tego szwu `$arguments['ProbeSummary'] = New-LiveRunProbeSummaryRunner -Tree $Tree`. `-SummaryOut` nie jest przekazywany (potok bierze folder obok `-ReportRoot`: w prawdziwym biegu `%LOCALAPPDATA%\MediaStation\drift-probe`, w teście folder tymczasowy). Zaktualizować komentarz funkcji. -- Prawdziwa ścieżka i domyślny `--out` (c).
- [x] `tools/live-run.ps1` -- (1) `ValidateSet` `-BreakRule` i pomoc dostają `summary-call`; pomoc `-Trigger probe` (:81-83) mówi o `summary` po biegu. (2) `Invoke-FakePipeline`: parametry `-ProbeSummary` i `-SummaryOut`; przy `probe` bez `-ProbeSummary` domyślny fałszywy szew `New-FakeProbeSummary` (zapisuje każde wywołanie: argumenty, czy `report.json` jest w jedynym folderze biegu, czy jest plik fałszywego locka; zwraca `done`, `nights 7`, `alert none`, `toast none`); wynik dostaje `SummaryCalls`. (3) Nowa grupa `Invoke-ProbeSummaryCases` (własny folder tymczasowy, sprzątany w `finally`), wołana w `Invoke-LiveRunSelfTest` po `Invoke-MeasureCases`, przed `if ($BreakRule -eq '')`; z regułą inną niż `summary-call` nie biegnie. Przypadki w Verification. (4) `Invoke-BreakRuleCases`: `'summary-call' = 'probe-summary-called-once-after-the-lock'`, grupa `Invoke-ProbeSummaryCases`. (5) `Invoke-LiveRunSelfTest` i ścieżka `-ProbeAssessCases`: gdy `MS_DRIFT_PROBE_TOAST_FILE` jest pusta, ustawić ją na plik w folderze tymczasowym na czas biegu i przywrócić w `finally`. (6) `New-LiveRunTestRepo`: fałszywe `drift-probe-summary.mjs` dopisuje do JSON `argv: process.argv.slice(2)`; przypadek `probe-start-builds-the-real-runner` sprawdza też zdarzenie `summary` (`result done`, w `argv` pierwsze `summary`, `--out` = `<fixture.Base>\drift-probe`). -- Verify (1), (2), (3), (4), (7).
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-554: `status: done` i linia `Update 2026-12-23 (auto), 7.11 ..., ran on ALDER`: miejsce wywołania (`Invoke-LiveRunPipeline` w `tools/live-run/report.ps1`, po `finally` z lockiem i po `end`), szew toastu `MS_DRIFT_PROBE_TOAST_FILE`, nazwy przypadków, przekazanie AD-21/AD-23 do Winstona. Nowe odroczenia: `DW-NEW-7.11-<k>`. -- Verify (6).

**Acceptance Criteria:**
- R6: WHEN bieg `-Trigger probe` kończy się z zapisanym `report.json`, the skrypt biegu shall zapisać w `run.jsonl` dokładnie jedno zdarzenie `summary` po zdarzeniach `lock` (release) i `end`.
- R6: WHEN `summary` daje błąd, the skrypt biegu shall zostawić kod wyjścia i `verdict` w `report.json` bez zmiany.
- R4: The skrypt biegu shall wydrukować `LIVE-RUN <verdict> <ścieżka>` jako ostatnią linię stdout także po linii `SUMMARY ...`.
- R6: WHEN `MS_DRIFT_PROBE_TOAST_FILE` nie jest ustawiona, the CLI `summary` shall pokazać alert przez `toastSink`, jak dziś.
- R4: WHEN `-SelfTest` biegnie, the self-test shall nie pisać do `%LOCALAPPDATA%\MediaStation\drift-probe` i nie startować `powershell.exe` z toastem.
- R6: The wpis DW-554 shall mieć `status: done` i linię wyniku z miejscem wywołania i nazwami przypadków.

## Implementation Notes

Stage dev (`bmad-build-auto 7.11 full`), 2026-12-23, ran on ALDER (`B760 Pro RS/D4`). Baza `524723341d6881c5ca0b323ed30d43d8a12a8ee0`; commit kodu `a28f469f`, poprawki z przeglądu `4193884e`.

- Zmiana trzyma się planu. Odchylenia: (1) `New-LiveRunProbeSummaryRunner` szuka narzędzia pod stałą `$script:LiveRunProbeSummaryTool`, nie pod kluczem `tonight` (poprawka z przeglądu). (2) Domyślny `--out` liczy się dopiero w chronionym bloku `summary` (tylko `probe`), a `Get-LiveRunSummaryOut` nie rzuca dla katalogu głównego dysku. (3) Pola `alert` i `toast` w linii `SUMMARY` mają tylko litery, cyfry, `_` i `-` (inne znaki to `?`, do 20 znaków). (4) `Invoke-WithToastFileGuard` oddaje kod 1, gdy ciało nie zwróci liczby.
- Pułapki PowerShell 5.1, które kosztowały dwa biegi self-testu: `@($pustaListaGeneryczna)` rzuca `Argument types do not match` (użyto `ArrayList`); `ConvertFrom-Json` oddaje tablicę jako jeden obiekt (użyto `foreach` po `-InputObject`).
- Pierwszy czerwony przypadek `l5-dotnet-real-command-runs-under-mtp` miał przyczynę poza kodem: w worktree nie było zbudowanych projektów testowych. `dotnet build MediaStation.slnx` (exit 0), potem zielony. Wpis DW nie był potrzebny (stan worktree, nie błąd narzędzia).
- Znane ograniczenie: dwa przypadki z prawdziwym narzędziem liczą okno nocy z zegara (`teraz-2h .. teraz-1h`); zmiana czasu w tych dwóch godzinach (dwa razy w roku) może dać inny wynik.
- Nowe odroczenie: `DW-NEW-7.11-1` (medium): alarm z toastem `failed` albo `no-desktop` nie jest ponawiany, bo `writeSummary` zapisuje `last-alert.txt` przed sinkiem.

## Plan Change Log

## Review Triage Log

### 2026-12-23 — Review pass
- verdicts: 29 findings — high 0, medium 1, low 19, false 9, maybe-false 0
- findings:
  - `[low]` `[patch]` BH: kod wyjścia `Invoke-WithToastFileGuard` może być po cichu 0, gdy ciało nic nie zwróci — prawdziwe (`exit $null`); poprawka: guard zwraca 1, gdy wynik nie jest liczbą całkowitą.
  - `[low]` `[reject]` BH: zmienna `MS_DRIFT_PROBE_TOAST_FILE` nie jest kontrolowana (własny plik osoby; prawdziwy bieg dziedziczy zmienną) — to szew testu, a osoba, która go ustawia, robi to świadomie; linia `SUMMARY ... toast=file` pokazuje skutek, a czyszczenie zmiennej w prawdziwym runnerze zepsułoby przypadek `probe-summary-real-tool-writes-missed-and-alert`; poprawka dodałaby gałąź bez realnego użytkownika.
  - `[low]` `[patch]` BH: `Get-LiveRunSummaryOut` rzuca dla `-ReportRoot` bez katalogu nadrzędnego (dysk) i biegnie przy każdym triggerze — prawdziwe (`Join-Path` z pustym `Path`); poprawka: domyślny `--out` liczy się tylko przy `probe`, w chronionym bloku, a dla dysku daje katalog w nim (CLI go odrzuci, błąd stoi w linii `SUMMARY`).
  - `[low]` `[patch]` BH: awaryjna linia `SUMMARY error` w `catch` bloku nie przechodzi przez `Protect-LiveRunProbeText` (DW-547) — prawdziwe; poprawka: linia z `New-LiveRunProbeSummaryError`.
  - `[medium]` `[defer]` BH: toast `failed` albo `no-desktop` nie jest ponawiany, bo `last-alert.txt` jest zapisany przed sinkiem — prawdziwe, ale to decyzja planu 7.6 (test `R6-A4`), nie ta zmiana; wpis DW-NEW-7.11-1.
  - `[low]` `[reject]` BH: lista `unreadable` z `summary` nie trafia do linii `SUMMARY` — lista stoi w `summary.json`, a linia jest śladem w logu; poprawka dodałaby pole do zdarzenia i linii bez użytkownika, który by to zauważył.
  - `[low]` `[patch]` BH: asercja `findNetworkCalls` w pierwszym teście `R6-A5` sprawdza plik wyniku, nie kod sinka — prawdziwe (nie może zawieść); poprawka: sprawdza tekst funkcji `fileSink` i `sinkFromEnv`.
  - `[low]` `[reject]` BH: dwa przypadki zależą od zegara (okno `teraz-2h .. teraz-1h`) — znane ograniczenie, opisane w komentarzu przypadku i w planie; zawodzi tylko przy zmianie czasu w ostatnich dwóch godzinach (dwa razy w roku), a wstrzyknięty zegar wymagałby parametru `now` w CLI.
  - `[low]` `[reject]` BH: podmiana `Invoke-LiveRunProcess` w bloku przypadku jest ryzykowna — to wzór istniejącego przypadku `probe-real-runner-wires-the-input-stop`; podmiana żyje w zasięgu bloku i znika z nim.
  - `[low]` `[reject]` BH: gałęzie bez testu (brak `node`, `done` z kodem różnym od 0, `nights` nie liczba, `Stopped`) — czyste reguły z `Get-LiveRunProbeSummaryOutcome` mają przypadki dla limitu, braku JSON, odmowy i wyjątku; reszta to wąskie gałęzie, a dopisanie przypadków byłoby większe niż poprawka.
  - `[low]` `[patch]` BH: skrypt `summary` jest szukany pod kluczem `tonight` — prawdziwe (dziś ten sam plik); poprawka: stała `$script:LiveRunProbeSummaryTool`.
  - `[low]` `[reject]` BH: drobne niespójności sinka pliku (przycięcie ścieżki, ścieżka względna, brak tworzenia katalogu, format linii nieopisany) — to szew testu; brak katalogu daje `toast: failed` i ma test.
  - `[false]` `[reject]` BH: brak schematu i opisu nowego zdarzenia `summary`, `-ProbeSummary` i `-SummaryOut` w pomocy — zmiana architektury jest poza zakresem wpisu (idzie do Winstona przez Initiative Leada), a oba parametry należą do funkcji `Invoke-LiveRunPipeline`, nie do skryptu; opis stoi w nagłówku i komentarzu funkcji.
  - `[low]` `[patch]` EH: `Get-LiveRunSummaryOut` dla dysku (`C:\`) rzuca i przerywa też bieg `epic` — ta sama przyczyna co wyżej (BH, `Get-LiveRunSummaryOut`); naprawione razem.
  - `[low]` `[reject]` EH: zmienna `MS_DRIFT_PROBE_TOAST_FILE` ustawiona w środowisku prawdziwego biegu zamienia toast na zapis do pliku — to samo co wyżej (BH, zmienna nie jest kontrolowana).
  - `[low]` `[reject]` EH: `-TestStart -Trigger probe` nie jest chroniony guardem toastu — repozytorium specyfikacji to tymczasowe repozytorium testowe z fałszywymi narzędziami, a guard `-TestStart` odrzuca repozytorium skryptu, które ma prawdziwe narzędzie.
  - `[low]` `[reject]` EH: niepusta lista `unreadable` ukryta w `SUMMARY done` — to samo co wyżej (BH, `unreadable`).
  - `[low]` `[patch]` EH: awaryjna linia `SUMMARY error` bez ochrony tekstu — ta sama przyczyna co wyżej (BH, linia w `catch`); naprawione razem.
  - `[low]` `[patch]` EH: pola `alert` i `toast` z JSON mogą mieć białe znaki, łamanie linii albo ścieżkę — prawdziwe tylko przy błędnym narzędziu, ale linia mogłaby wtedy zawierać drugą linię zaczynającą się od `LIVE-RUN `; poprawka: słowo ma tylko litery, cyfry, `_` i `-` (inne znaki to `?`), do 20 znaków.
  - `[false]` `[reject]` EH: zawieszony proces `summary` albo jego dziecko z toastem przeżyje bieg — `Invoke-LiveRunProcess` po limicie (1 min) zatrzymuje całe drzewo procesów (`taskkill /T /F`), a toast ma własny limit 30 s.
  - `[false]` `[reject]` EH (claim): po `prepare-failed` `summary` zrobi toast o biegu, który niczego nie sprawdził — bieg zatrzymany daje pozycję `could-not-run`, a `summary` alarmuje tylko noc `drift` albo `error`; ticket każe wołać `summary` także przy zatrzymaniu biegu.
  - `[low]` `[reject]` IA: żaden przypadek nie łączy prawdziwego potoku, prawdziwego runnera i prawdziwego `.mjs` — każde ogniwo ma przypadek (potok z fałszywym szwem; start z prawdziwym runnerem i fałszywym narzędziem `probe-start-builds-the-real-runner`; prawdziwe narzędzie przez prawdziwy runner), a prawdziwy bieg jest poza buildem (`live checks off`).
  - `[false]` `[reject]` IA: „`spawn` nie jest wołany” dowodzone pośrednio — wynik `toast: file` zwraca tylko `fileSink`, więc `toastSink` (jedyny, który startuje proces) nie biegł; prawdziwe `powershell.exe` nie startuje też w teście procesu CLI.
  - `[false]` `[reject]` IA: szew `--out` i toastu tylko na poziomie funkcji — Done when (c) i (d) ticketu żądają parametru ze szwem (`-SummaryOut`) i zmiennej środowiska; oba są.
  - `[false]` `[reject]` IA: skrypt zawsze podaje `--out` zamiast domyślnej wartości CLI — `Get-LiveRunSummaryOut` daje ten sam folder (`%LOCALAPPDATA%\MediaStation\drift-probe`), przypadek `probe-summary-out-defaults-next-to-the-runs` to sprawdza.
  - `[false]` `[reject]` IA: zdarzenie `summary` po `end` to dodatek — wpis każe wołać po zapisie `report.json` i po zwolnieniu locka; w `tools/` `run.jsonl` czyta tylko potok i jego testy, nikt nie traktuje `end` jako ostatniego zdarzenia.
  - `[false]` `[reject]` IA: noc `missed` w przypadku z prawdziwym narzędziem to noce przed nocą z raportem — to „noc w oknie bez raportu” z Verify (3).
  - `[false]` `[reject]` IA: pozycje (6) i (7) nie są w diffie — diff pominął `_bmad-output`; DW-554 jest `done` z linią wyniku, a `-SelfTest` zapisany w `## Verification`.
  - `[low]` `[reject]` IA: ścieżka `live-run.ps1 -Trigger probe` z linii poleceń nie jest ćwiczona — przy `live_run` false bieg jest odrzucany, a start jest ćwiczony przez `Invoke-StartRun` i `-TestStart`.

Poprawki tego przejścia (wszystkie `low`, po jednej na przyczynę): guard zwraca 1 przy braku liczby; domyślny `--out` liczony tylko przy `probe`, w chronionym bloku, z poprawką dla dysku; awaryjna linia `SUMMARY error` przez `New-LiveRunProbeSummaryError`; asercja sieci w teście Node patrzy na kod sinka; stała `$script:LiveRunProbeSummaryTool`; słowa `alert` i `toast` w linii bez znaków specjalnych.

## Design Notes

**Miejsce wywołania (decyzja planu, 2026-12-23 (auto)).** Funkcja: `Invoke-LiveRunPipeline` (`tools/live-run/report.ps1`), nie `Invoke-LiveRunStart`. Powody: (1) potok zna `$eventsPath`, `$runId`, `$Root` (drzewo biegu), `$ReportRoot` i `$Clock`, więc zdarzenie idzie przez `$emit`; (2) linia `SUMMARY` naturalnie stoi przed `RESULT` i `LIVE-RUN`; (3) self-test przez `Invoke-FakePipeline` dowodzi kolejności zdarzeń i mutacji bez startu procesu. Wywołanie stoi po `finally` z lockiem, po `Write-LiveRunReport` i po `& $emit 'end'`, więc biegnie też przy pozycji `could-not-run` i przy każdym stopie. Ścieżka `catch` potoku (błąd skryptu, brak raportu) nie woła `summary`. Drzewo biegu (`live-runs\tree`) zostaje po biegu; skrypt go nie usuwa, więc przypadek „drzewo znika przed końcem skryptu” nie zachodzi.

**Blok w potoku (szkic):**
```powershell
if ($Trigger -ceq 'probe' -and $script:LiveRunBrokenRule -cne 'summary-call') {
    try {
        $summaryStarted = & $Clock
        $summary = Invoke-LiveRunProbeSummary -Run $ProbeSummary -Tree $Root -ReportRoot $ReportRoot -OutDir $SummaryOut
        try { & $emit 'summary' ([ordered]@{ result = $summary.Result; alert = $summary.Alert; toast = $summary.Toast; nights = $summary.Nights
            summaryPath = $summary.SummaryPath; exitCode = $summary.ExitCode; error = $summary.Error
            startedAt = (Format-LiveRunTime -Time $summaryStarted); endedAt = (Format-LiveRunTime -Time (& $Clock)) }) } catch { }
        Write-Host $summary.Line
    }
    catch { Write-Host "SUMMARY error $($_.Exception.Message)" }
}
```

**stdout czy stderr.** Jedna linia na stdout przez `Write-Host`, jak `RESULT` i `MEASURE`, przed `RESULT`: `SUMMARY done alert=<new|same|none> toast=<shown|no-desktop|failed|file|none> nights=<n>` albo `SUMMARY error <tekst>` (tekst po `Protect-LiveRunProbeText`, białe znaki jako jedna spacja, maks. 300 znaków). Nic na stderr. Powód: jedno miejsce dla osoby i dla logu zadania; ostatnia linia zostaje `LIVE-RUN`.

**`Get-LiveRunProbeSummaryOutcome -Process` (czysta).** Zwraca `{ Result; Alert; Toast; Nights; SummaryPath; ExitCode; Error; Line }`. Kolejność reguł: `TimedOut` → `error`, tekst `the summary call passed its time limit of 1 min`; JSON (`ConvertFrom-LiveRunProbeOutput`) brak → `error`, `summary gave no JSON result (<Get-LiveRunProbeProcessText>)`; `result` = `done` i `ExitCode` = 0 → `done` z `alert`, `toast`, `nights`, `summaryPath` (po `Format-LiveRunProbePath`); `result` = `refused` → `error`, `summary refused (<reason>)`; inny przypadek → `error`, `summary said '<result>' <reason> <detail> (exit code <n>)`. Pola nieznane w wyniku `done` mają `$null`. Wyjątek szwu łapie `Invoke-LiveRunProbeSummary` → `error`, `the summary seam threw: <message>`. Kod ≠ 0 zawsze daje `error` (także `refused no-window`, który prawdziwy bieg dostanie przy pustym oknie w configu).

**Limit czasu: 1 min** (`$script:LiveRunProbeSummaryTimeoutMinutes`). `summary` czyta najwyżej 90 dni folderów biegów, a `toastSink` ma własny limit 30 s (`TOAST_TIMEOUT_MS`). Brak `-StopWhen`: bieg już się skończył, wejście osoby nie ma znaczenia, a `summary` nie bierze pierwszego planu.

**Szew toastu: zmienna środowiska `MS_DRIFT_PROBE_TOAST_FILE`, nie flaga CLI.** Powody: (1) skrypt biegu nie dostaje parametru testowego w prawdziwej ścieżce; (2) zmienna przechodzi do dziecka przez `Invoke-LiveRunProcess` bez zmian w runnerze; (3) to wzór projektu (`MS_DRIFT_ALERT`, `MS_FOREGROUND_LOCK_OWNER`). Prawdziwy bieg (zadanie albo osoba) jej nie ustawia, a runner jej nie dodaje. Sink pliku zwraca `'file'`, więc wynik `toast: file` dowodzi, że `toastSink` nie biegł.

**Domyślny `--out`.** `Get-LiveRunSummaryOut` daje folder `drift-probe` obok folderu biegów: w prawdziwym biegu `%LOCALAPPDATA%\MediaStation\drift-probe` (ten sam co domyślny w CLI), w testach folder tymczasowy (`-TestStart` już wymaga `reportRoot` w temp i poza `%LOCALAPPDATA%\MediaStation`). Folder nie leży w folderze biegów, więc CLI nie odmawia (`--out must not lie in the folder of the runs`).

**Szew `-ProbeSummary` osobno od `-ProbeRunner`.** Sygnatura `param([string[]]$Arguments)` → `{ Lines; ExitCode; TimedOut; Stopped; Error }`. Brak wartości domyślnej w potoku (jak `-ProbeRunner`): nic nie startuje prawdziwego `node` przez milczenie. Domyślny prawdziwy szew daje `Invoke-LiveRunStart`.

**Okno w przypadku z prawdziwym narzędziem (R6-S6).** Config w drzewie tymczasowym: `windowStart` = lokalne `now - 2 h`, `windowEnd` = `now - 1 h` (format `HH:mm`, `InvariantCulture`), `nights: 3`. Raport sondy: `startedAt` = `now - 90 min` (UTC ISO), `runId` i nazwa folderu `yyyyMMddTHHmmssZ-<6 hex>`, `trigger: probe`, `items: [{ id: 'drift-probe', result: 'fail', reason: 'drift' }]`. Wtedy ostatnia skończona noc ma `drift`, a dwie wcześniejsze są `missed`, także gdy okno przechodzi przez północ. Zmiana czasu letniego w tej godzinie może dać wynik inny; przypadek to zapisuje w komentarzu.

**Powtórzenia w self-teście.** Nowe przypadki używają istniejących pomocy (`Invoke-FakePipeline`, `New-FakeProbeProcess`, `New-ProbeAnswers`, `Get-FakeEvents`, `New-StartFixture`); nie kopiować ich logiki.

## Verification

Maszyna planu: ALDER (`$env:COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`), baza `524723341d6881c5ca0b323ed30d43d8a12a8ee0`. Stage planu nie uruchomił testów. Stage dev (2026-12-23, ALDER) uruchomił je po commicie `4193884e`; wszystkie biegły po `WaitOne(0)` na `Local\MediaStation.Gate` (wolny).

**Wyniki stage dev** (logi w `%TEMP%\mediastation-briefs\`):
- `node --test tools/drift-probe-summary.test.mjs` -- exit 0, 29 testów (26 starych + 3 nowe `R6-A5`), 0 red. Log `7.11-dev-test-4.log`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/live-run.ps1 -SelfTest` (PowerShell 5.1) -- exit 0, `SELFTEST PASS: 290 cases`, w tym 6 nowych przypadków `probe-summary-*` i `break-rule-summary-call-is-red`. Log `7.11-dev-test-5.log`.
- `pwsh -NoProfile -ExecutionPolicy Bypass -File tools/live-run.ps1 -SelfTest` (PowerShell 7) -- exit 0, `SELFTEST PASS: 290 cases`. Log `7.11-dev-test-6.log`.
- `powershell ... tools/live-run.ps1 -SelfTest -BreakRule summary-call` -- exit 1 (oczekiwane), `CASE FAIL probe-summary-called-once-after-the-lock` (razem 4 czerwone przypadki grupy, `SELFTEST FAIL: 4 of 155 cases`). Log `7.11-dev-test-7.log`.
- `dotnet build MediaStation.slnx` -- exit 0, 0 błędów (log `7.11-dev-build-1.log`). Wcześniejsze biegi (przed poprawkami z przeglądu): `7.11-dev-test-1.log` (Node, 29 zielonych), `-test-2.log` (70 czerwonych z błędów PS 5.1, naprawione), `-test-3.log` (1 czerwony: `l5-dotnet-real-command-runs-under-mtp`, brak zbudowanych projektów testowych).
- `git diff --name-only 524723341d6881c5ca0b323ed30d43d8a12a8ee0 HEAD -- tools/register-drift-probe-task.ps1 _bmad-output/initiative-mediastation-mvp/architecture-mediastation` -- pusto.
- Pełna bramka `tools/run-gates.ps1` nie biegła w tym stage (zgodnie z briefem); biegnie przy scalaniu. `dotnet test --filter "Category!=Desktop"` nie biegł osobno: zmiana nie dotyka C#.
- Pozycje Live: `not-applicable (live checks off)`.

Nowe przypadki self-testu (`Invoke-ProbeSummaryCases`, każdy z przypadkiem negatywnym):
- `probe-summary-called-once-after-the-lock` -- R4-S1, R4-S2, R4-S3. Biegi przez `Invoke-ProbeRun`/`Invoke-FakePipeline` z `-Spec @{ lock = @{ real = $true } }` tam, gdzie lock jest wzięty: `pass`, `drift`, `could-not-run limit`, stop `busy` przed pierwszą pozycją, stop `locked`, `user-returned`. Dla każdego: `SummaryCalls.Count -eq 1`; w chwili wywołania `report.json` był, a plik locka nie; argumenty `summary --config <Root>\tools\drift-probe.config.json --runs <ReportRoot> --out <SummaryOut>`; w `run.jsonl` indeks `lock` (release) < indeks `summary` (gdy są zdarzenia `lock`) i indeks `end` < indeks `summary`; linia `SUMMARY done ` przed `RESULT `; ostatnia linia `LIVE-RUN <verdict> <RunDir>\report.json`. Komunikat asercji przy mutacji: `<nazwa biegu>: the summary seam was called 0 times, expected 1`.
- `probe-summary-not-called-for-other-triggers` -- R4-S4: `epic`, `backlog`, `measure` z podanym fałszywym szwem: 0 wywołań, brak zdarzenia `summary` i linii `SUMMARY`; start `probe` przy `live_run` false (`Invoke-StartRun`, szew w `-Seams`): `REFUSED live-run-off`, 0 wywołań, brak folderu raportów; start `probe` z `-AllowLocked`: exit 2, 0 wywołań.
- `probe-summary-error-keeps-verdict-and-last-line` -- R6-S5: szew z exit 1 i JSON `error`, linie `crash` bez JSON, `TimedOut`, wyjątek, exit 2 `refused no-window`; pozycja `pass`: exit 0, `verdict` green, ostatnia linia `LIVE-RUN green ...`, zdarzenie `summary` z `result: error` i niepustym `error`, linia `SUMMARY error `; pozycja `drift` z błędem `summary`: exit 1, red. Negatyw: zdrowy szew daje `result: done`.
- `probe-summary-real-tool-writes-missed-and-alert` -- R6-S6 (verify 3): prawdziwy `node`, kopia `tools/drift-probe-summary.mjs` w drzewie tymczasowym, `New-LiveRunProbeSummaryRunner` i `Invoke-LiveRunProbeSummary` z `-OutDir` tymczasowym, `MS_DRIFT_PROBE_TOAST_FILE` tymczasowa (przywrócona w `finally`). Negatyw: drugie wywołanie daje `alert same`, `toast none` i plik szwu ma dalej 1 linię. Bez `node` przypadek jest FAIL z tekstem `node is not installed`.
- `probe-summary-real-runner-wiring` -- R4-S8: `Invoke-LiveRunProcess` podmieniony w zasięgu przypadku: ścieżka `node`, pierwszy argument `<tree>\tools\drift-probe-summary.mjs`, folder = drzewo, `TimeoutMinutes` = 1, `StopWhen` = `$null`. Negatyw: drzewo bez pliku narzędzia → brak wywołania `Invoke-LiveRunProcess`, `ExitCode -1`, linia `live-run: the summary tool is not in the tree of the run`.
- `probe-summary-out-defaults-next-to-the-runs` -- `Get-LiveRunSummaryOut` na `ReportRoot` z `Get-LiveRunRealPaths -LocalAppData 'C:\L'` daje `C:\L\MediaStation\drift-probe`; start `probe` (`Invoke-StartRun`, fałszywy szew w `-Seams`) daje `--out <fixture.Base>\drift-probe` i `--config <fixture.Tree>\tools\drift-probe.config.json`. Negatyw: `-SummaryOut` podany w `Invoke-FakePipeline` wygrywa.
- `break-rule-summary-call-is-red` -- verify (4): `-BreakRule summary-call` usuwa wywołanie; `probe-summary-called-once-after-the-lock` daje FAIL z komunikatem wyżej.

Nowe testy Node (`tools/drift-probe-summary.test.mjs`):
- `R6-A5: with MS_DRIFT_PROBE_TOAST_FILE the alert goes to the file, toast is file and the toast sink does not run`
- `R6-A5: the CLI as a process with MS_DRIFT_PROBE_TOAST_FILE writes the alert to the file and prints toast file`
- `R6-A5: an explicit sink wins over MS_DRIFT_PROBE_TOAST_FILE; no variable or an empty one gives toastSink (negative)`

**Commands:**
- `node --test tools/drift-probe-summary.test.mjs` -- expected: exit 0, 26 istniejących + nowe testy zielone.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/live-run.ps1 -SelfTest` -- expected: exit 0, `SELFTEST PASS: <n> cases`, w tym 6 nowych przypadków i `break-rule-summary-call-is-red`.
- `pwsh -NoProfile -ExecutionPolicy Bypass -File tools/live-run.ps1 -SelfTest` -- expected: exit 0, `SELFTEST PASS` (verify 7).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/live-run.ps1 -SelfTest -BreakRule summary-call` -- expected: exit 1, linia `CASE FAIL probe-summary-called-once-after-the-lock`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1` (w tle, limit 60 min, po `WaitOne(0)` na `Local\MediaStation.Gate`) -- expected: `GATE PASS`, `MAP ... gap=0` (verify 8; zawiera `dotnet test --filter "Category!=Desktop"` i `tools/check-checks-module.ps1 -NoDesktop`).
- `git diff --name-only 524723341d6881c5ca0b323ed30d43d8a12a8ee0 -- tools/register-drift-probe-task.ps1 _bmad-output/initiative-mediastation-mvp/architecture-mediastation` -- expected: pusto.

**Live (not-applicable: live checks off):**
- Prawdziwy bieg `powershell -NoProfile -File tools/live-run.ps1 -Trigger probe` w głównym checkoucie na ALDER po krokach użytkownika 1-5: linia `SUMMARY ...` przed `LIVE-RUN`, zdarzenie `summary` w `run.jsonl`, `%LOCALAPPDATA%\MediaStation\drift-probe\summary.json`. not-applicable: live checks off.
- Prawdziwy toast Windows po nocy `drift` (Done when 4) i noc `missed` w `summary.json` po nocy bez biegu (Done when 3). not-applicable: live checks off.

## Auto Run Result

Status: built
