---
title: 'Skrypt rejestrujący zadanie MediaStation-DriftProbe (bez rejestracji na ALDER)'
type: feature
ticket: '8'
created: '2026-12-23'
status: built
baseline_revision: 'd7e7a1603edfdef07b858f25b88861a092d6446b'
route: full
route_source: pinned
risk: medium
review: independent
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment, adversarial]
review_loop_iteration: 0
followup_review_recommended: true
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
warnings: []
deferred: [DW-NEW-7.8-1, DW-NEW-7.8-2, DW-NEW-7.8-3]
---

<intent-contract>

## Intent

**Traces:** R4

**Problem:** Sonda dryfu (7.7: `tools/live-run.ps1 -Trigger probe`) nie ma wyzwalacza. AD-23 („Wyzwalacz”) wymaga zadania Task Scheduler `MediaStation-DriftProbe`, które rejestruje skrypt narzędzi, a nie `tools/install.ps1`. Tego skryptu nie ma.

**Approach:** Nowy skrypt `tools/register-drift-probe-task.ps1` buduje definicję zadania w pamięci (`New-ScheduledTask*`), sprawdza każde ustawienie i drukuje definicję. Rejestruje ją tylko z `-Register` (krok człowieka), a `-Unregister` usuwa tylko to zadanie. `-SelfTest` sprawdza definicję i przypadki ujemne przez fałszywy seam planisty. Runner self-testów bramki uruchamia skrypt po nazwie, jak `live-run.ps1`.

## Boundaries & Constraints

**Always:**
- R4, AD-23: zadanie `MediaStation-DriftProbe`: `LogonType Interactive` („tylko gdy użytkownik jest zalogowany”), jeden wyzwalacz dzienny o godzinie `windowStart` z `tools/drift-probe.config.json`, `WakeToRun` false, `StartWhenAvailable` false, `ExecutionTimeLimit` niezerowy (domyślnie `PT2H`), `RestartCount` 0, `MultipleInstances IgnoreNew`. Jedna akcja: `powershell.exe` z `-File "<główny checkout>\tools\live-run.ps1" -Trigger probe`, katalog roboczy = główny checkout. Nic więcej (Design Notes, D3).
- Brak okna (`windowStart` albo `windowEnd` puste, brak, `null`) daje `REFUSED no-window: <opis>` i kod 2 w każdym trybie, który buduje definicję (druk i `-Register`). Zły format daje `REFUSED bad-window` i kod 2. Format i reguły okna jak `parseWindow` w `tools/drift-probe-summary.mjs:75-103` (`HH:mm`, start ≠ koniec).
- Skrypt nie rejestruje definicji, która nie przechodzi własnych sprawdzeń (`Get-DriftProbeTaskProblems`). Druk i `-Register` używają tej samej funkcji budowy i tej samej funkcji sprawdzeń co `-SelfTest`.
- Każdy przypadek self-testu ma przypadek ujemny (wspólny `verify` epiki). Skrypt biegnie w Windows PowerShell 5.1 i w pwsh 7.
- Opis zadania to stały tekst bez danych konta, bez nazwy profilu, bez `@` i bez `$env:USERNAME`.
- Plan zapisuje komendę, która pokazuje, że `MediaStation-DriftProbe` nie jest zarejestrowane na ALDER, i jej wynik (Implementation Notes).

**Never:**
- `-Register` na tej maszynie i rejestracja jakiegokolwiek zadania, także testowego. Testy używają fałszywego seamu planisty; `Get-ScheduledTask` (tylko odczyt) jest dozwolony.
- Tekst `install.ps1` i `PauseMeasure` w skrypcie (verify 3: `Select-String` nic nie znajduje, także w kodzie self-testu: wzorce składać z części, Design Notes D9).
- Zmiana `tools/drift-probe.config.json` (okno to krok użytkownika po pomiarze, 7.9; `allowLocked` zostaje `false`), `tools/live-run.ps1` i `tools/live-run/*.ps1`, `tools/drift-probe-*.mjs`, `tools/run-gates.ps1`, `_bmad/custom/fp-lead-core.toml`, ustawienie `live_run`.
- Wywołanie `drift-probe-summary.mjs summary` i toast po biegu (DW-554, DW-NEW-7.7-2 z handoffu 7.7): akcja zadania ma jedną pozycję (opis wpisu: „nic więcej”). Zostaje w Open handoffu dla Epic Leada.
- Pomiar ekranów i okno z pomiaru (7.9); zamknięcie epiki i numeracja DW (7.10, Epic Lead).
- Żywy check, aplikacja, Edge z oknem, konto Netflix, testy `Category=Desktop`.

## I/O & Edge-Case Matrix

„Okno” = plik config w katalogu tymczasowym z `windowStart: "01:00"`, `windowEnd: "04:00"`. „Fałszywy planista” = seam `{ Get; Register; Unregister }`, który zapisuje wywołania i nic nie rejestruje.

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| R4-T1 | Druk definicji | okno; bez przełączników; fałszywy planista | linie `TASK`, `TRIGGER daily at=01:00`, `ACTION`, `PRINCIPAL`, `SETTINGS`, ostatnia `NOT-REGISTERED (use -Register)`; kod 0; zero wywołań `Register` | ujemny: R4-T2 |
| R4-T2 | Brak okna | config jak w repo (`""`), także `null`, brak klucza, tylko `windowEnd` pusty | `REFUSED no-window: ...`, kod 2, brak linii `TASK`; z `-Register` też zero wywołań `Register` | — |
| R4-T3 | Złe okno | `1:00`, `25:00`, `01:60`, liczba `100`, start = koniec | `REFUSED bad-window: ...`, kod 2 | ujemny: `23:00`-`02:00` (przez północ) daje kod 0 |
| R4-T4 | Limit czasu | brak klucza `taskTimeLimitMinutes`; `90`; `0`, `-5`, `1441`, `"2h"`, `1.5` | brak klucza: `PT2H`; `90`: `PT1H30M`; reszta: `REFUSED bad-config`, kod 2 | — |
| R4-T5 | Sprawdzenia definicji | poprawna definicja z okna; potem po jednej zmianie: `WakeToRun` true; `StartWhenAvailable` true; `LogonType` `Password`, `S4U`; `ExecutionTimeLimit` `PT0S` i pusty; dwa wyzwalacze; wyzwalacz tygodniowy albo `DaysInterval` 2; godzina ≠ `windowStart`; `StartBoundary` z `Z` albo z przesunięciem; dwie akcje; argumenty z `-Scope`, z `-Manual` albo inny skrypt; `RestartCount` 1; `MultipleInstances Parallel`; opis z `@` | poprawna: zero problemów; każda zmiana: co najmniej jeden problem, który nazywa to ustawienie | — |
| R4-T6 | `-Register` | okno; fałszywy planista | jedno wywołanie `Register` z nazwą `MediaStation-DriftProbe`, sprawdzoną definicją i `-Force`; linia `REGISTERED MediaStation-DriftProbe`; kod 0 | ujemny: definicja z problemem (wstrzyknięta do funkcji wewnętrznej) daje `REFUSED bad-definition`, kod 2, zero wywołań; `Register`, który rzuca: `ERROR register: ...`, kod 1 |
| R4-T7 | `-Unregister` | fałszywy planista z zadaniem i bez zadania; config bez okna | z zadaniem: jedno wywołanie `Unregister` z dokładną nazwą `MediaStation-DriftProbe` (bez `*`), `UNREGISTERED`, kod 0; bez zadania: `NOT-REGISTERED`, kod 0, zero wywołań; brak okna nie blokuje | ujemny: `Unregister` nie dostaje innej nazwy |
| R4-T8 | Prawdziwy proces bez `-Register` | skrypt jako proces potomny w tej samej edycji: (a) config repo, (b) `-ConfigPath` z oknem | (a) `REFUSED no-window`, kod 2; (b) druk definicji, kod 0; stan `MediaStation-DriftProbe` w `Get-ScheduledTask` po biegu = stan przed (brak → brak; jest → ten sam XML z `Export-ScheduledTask`) | — |
| R4-T9 | Złe przełączniki | `-Register -Unregister`; `-Register -ConfigPath x`; `-SelfTest` z innym trybem | `REFUSED bad-switches: ...`, kod 2, zero wywołań planisty | — |
| R4-T10 | Główny checkout | `--git-common-dir` `C:/r/.git` (też z worktree); brak git albo zła odpowiedź | akcja `-File "C:\r\tools\live-run.ps1"`, katalog roboczy `C:\r`; brak git: `REFUSED no-repo`, kod 2 | ujemny: katalog worktree nie trafia do akcji |
| R4-T11 | Wykrycie przez bramkę | `tools/run-all-check-selftests.ps1 -List` na prawdziwym `tools/`; folder z plikiem `register-drift-probe-task.ps1` bez `[switch]$SelfTest` | lista ma `register-drift-probe-task` (po `live-run`), kod 0; plik bez przełącznika: `FAIL register-drift-probe-task: tools/register-drift-probe-task.ps1 has no [switch]$SelfTest parameter`, kod 1 | linia `FAIL live-run: ...` bez zmiany tekstu |

</intent-contract>

## Code Map

- `tools/drift-probe.config.json` -- `{ "windowStart": "", "windowEnd": "", "nights": 7, "allowLocked": false }`. Tylko odczyt. Nieznany klucz ignorują `drift-probe-summary.mjs` (`parseWindow`) i `Read-LiveRunProbeConfig` (`tools/live-run/probe.ps1`), więc opcjonalny `taskTimeLimitMinutes` nic tam nie łamie.
- `tools/drift-probe-summary.mjs:35` (`HHMM = /^([01]\d|2[0-3]):([0-5]\d)$/`), `:73-103` (`isEmpty`, `parseTime`, `parseWindow`: `no-window`, `bad-window`) -- reguły okna do powtórzenia w PowerShell (te same powody).
- `tools/live-run.ps1:81-87`, `:117-118`, `:183-184` -- `-Trigger probe` bez `-Scope`; skrypt biegu odmawia startu z linked worktree (`tools/live-run/start.ps1:18`, `:105-121`: `--git-dir` ≠ `--git-common-dir`), więc akcja musi wskazać główny checkout. Wzór odczytu git: `start.ps1:105-110` (`rev-parse --path-format=absolute --git-dir --git-common-dir`), bez zmiennych `GIT_*` (`start.ps1:19`, DW-506).
- `tools/bug23-monitor.ps1:1814-1823` -- wzór `New-ScheduledTaskSettingsSet`/`Trigger`/`Action`/`Principal` i `Register-ScheduledTask -Force` (tam `StartWhenAvailable` i limit 0: tu odwrotnie).
- `tools/MediaStation.Checks.psm1:2229` -- `Write-CaseResult -Name -Result -Reason -Detail -Ledger` (format `CASE PASS|FAIL <case>`). Importować moduł, nie kopiować funkcji: `check-checks-module.ps1:1311-1340` zgłasza kopię funkcji modułu w `tools/*.ps1` i parsuje każdy `tools/*.ps1` w obu edycjach.
- `tools/run-all-check-selftests.ps1:3`, `:10-12` (nagłówek), `:76-95` (`Get-SelfTestChecks`, `Get-SelfTestProblems`: jeden plik po nazwie, `live-run.ps1`) -- nowy skrypt NIE jest wykryty (reguła `check-*.ps1` plus `live-run.ps1`); dodać drugi plik po nazwie.
- `tools/check-checks-module.ps1:37-45` (opis), `:1733-1750` (przypadki `selftest-runner-named-live-run*` na fixture'ach), `:1799-1804` (`selftest-runner-real-tools`, `$mustList`) -- testy runnera.
- `tests/MediaStation.Core.Tests/CheckInventoryTests.cs:86-130` -- czyta `-List`; nazwa spoza `check-*` na liście nie daje problemu (sprawdzone: pętla idzie po plikach `check-*.ps1`). Bez zmian.
- `tools/run-gates.ps1:200` (krok `selftests`, limit 25 min), `:954-955` (linie `CASE` czyta tylko z plików `check-*-<edycja>.out.txt`) -- bez zmian. Krok `selftests` w bramce 7.7-merge: 1063,9 s z 1500 s (DW-535); nowy self-test ma biec kilka sekund na edycję.
- Pomiar obiektów na ALDER (2026-12-23, obie edycje, bez rejestracji): `New-ScheduledTaskTrigger -Daily -At <dziś 01:00>` daje `StartBoundary` `2026-12-23T00:00:00Z` (UTC), `MSFT_TaskDailyTrigger`, `DaysInterval 1`; `Principal.LogonType` `Interactive` (`LogonTypeEnum`); `Settings`: `WakeToRun False`, `StartWhenAvailable False`, `ExecutionTimeLimit PT2H`, `RestartCount 0`, `MultipleInstances IgnoreNew`; właściwości `Settings` da się zmienić w pamięci (`$k.Settings.WakeToRun = $true`). Budowa ok. 0,3 s.

## Tasks & Acceptance

**Execution:**
- [x] `tools/register-drift-probe-task.ps1` -- nowy skrypt: nagłówek z opisem trybów, kodów wyjścia i reguły „agent nie rejestruje”; `param([switch]$Register, [switch]$Unregister, [switch]$SelfTest, [string]$ConfigPath = '')`; funkcje: `Read-DriftProbeTaskConfig` (okno i limit, powody `no-window`, `bad-window`, `bad-config`), `Get-DriftProbeRepoRoot` (rodzic `--git-common-dir`; `no-repo`), `New-DriftProbeTaskDefinition`, `Get-DriftProbeTaskProblems`, `Format-DriftProbeTaskDefinition`, `Invoke-DriftProbeTaskCommand -Mode -ConfigPath -Scheduler` (zwraca linie i kod), prawdziwy seam planisty (`Get-ScheduledTask`, `Register-ScheduledTask -Force`, `Unregister-ScheduledTask -Confirm:$false`, tylko dokładna nazwa), `Invoke-DriftProbeTaskSelfTest` (wiersze R4-T1…R4-T10, każdy z przypadkiem ujemnym; R4-T8 jedyny z procesem potomnym), linia końcowa `SELFTEST PASS|FAIL (<n> cases)` -- AD-23, R4.
- [x] `tools/run-all-check-selftests.ps1` -- pliki po nazwie jako lista (`live-run.ps1`, potem `register-drift-probe-task.ps1`): `Get-SelfTestChecks` i `Get-SelfTestProblems` po tej liście, linia `FAIL <nazwa>: tools/<plik> has no [switch]$SelfTest parameter` (tekst dla `live-run` bez zmiany); nagłówek (`.SYNOPSIS`, `.DESCRIPTION`) -- wspólny zakres epiki: nowy `tools/*.ps1` z `-SelfTest` musi trafić do runnera.
- [x] `tools/check-checks-module.ps1` -- `$mustList` w `selftest-runner-real-tools` dostaje `register-drift-probe-task`; nowy przypadek `selftest-runner-named-register` na fixture'ach (plik z przełącznikiem: `-List` = `check-a,live-run,register-drift-probe-task` przy obu plikach; plik bez przełącznika: linia FAIL i kod 1); opis przypadków w nagłówku (`:37-45`) -- przypadek ujemny runnera.
- [x] ten plan -- `## Implementation Notes`: komenda „nie zarejestrowano na ALDER” i wynik (przed i po testach), czasy `-SelfTest` w obu edycjach, przykład wydruku definicji (R4-T1), decyzje (auto) dev.

**Acceptance Criteria:**
- R4: WHEN `tools/register-drift-probe-task.ps1 -SelfTest` runs in Windows PowerShell 5.1 and in pwsh 7, it shall end with `SELFTEST PASS` and exit code 0 in each edition.
- R4: WHEN the script runs without `-Register`, the presence and the definition of the task `MediaStation-DriftProbe` in Task Scheduler shall be the same after the run as before it.
- R4: IF `windowStart` or `windowEnd` in the config is empty, THEN the script shall print `REFUSED no-window` and exit with code 2.
- R4: WHEN the script prints the definition, it shall show `LogonType Interactive`, one daily trigger at the `windowStart` hour in local time, `WakeToRun` false, `StartWhenAvailable` false, a non-zero `ExecutionTimeLimit` and one action with `-Trigger probe`.
- R4: WHEN `Select-String -Pattern 'install\.ps1|PauseMeasure'` runs on `tools/register-drift-probe-task.ps1`, it shall find no line.
- R4: WHEN `tools/run-all-check-selftests.ps1 -List` runs on the real `tools/` folder, its output shall contain `register-drift-probe-task`.
- R4: The plan shall record the command that shows that `MediaStation-DriftProbe` is not registered on ALDER, and its result.
- Wspólny `verify` epiki: WHEN the merge gate runs on the branch, it shall end with `GATE PASS` and `MAP ... gap=<n>` with no higher `gap`, and the step `selftests` shall stay under its limit of 25 min; `git status` after the tests shall show only the files of this ticket.

## Implementation Notes

Dev, attempt 1, 2026-12-23, ran on ALDER (płyta `B760 Pro RS/D4`; `COMPUTERNAME` ALDER), baza `d7e7a1603edfdef07b858f25b88861a092d6446b`; commity kodu `a4c4ba83` (skrypt, runner, `check-checks-module`) i `a0ad82df` (poprawki po przeglądzie).

**Pliki:** `tools/register-drift-probe-task.ps1` (nowy, 705 linii, ASCII, CRLF), `tools/run-all-check-selftests.ps1` (lista `$script:NamedSelfTestFiles` = `live-run`, `register-drift-probe-task`; tekst `FAIL live-run: ...` bez zmiany), `tools/check-checks-module.ps1` (`$mustList`, nagłówek, przypadki `selftest-runner-named-register` i `selftest-runner-named-register-no-switch`). Bez zmian: `tools/drift-probe.config.json` (okno puste), `live-run.ps1`, `run-gates.ps1`, `fp-lead-core.toml`.

**Zadanie `MediaStation-DriftProbe` nie jest zarejestrowane na ALDER** (komenda z `## Verification`, ten sam wynik przed testami [HEAD `d7e7a160`, etap planu i początek dev] i po testach [HEAD `4681d323`]): `found=False`, `ERROR: The system cannot find the file specified.`, `schtasks` kod 1; zadań `MediaStation-*` było 0. Żaden bieg tego ticketu nie użył `-Register` ani `-Unregister`; `Register-ScheduledTask` i `Unregister-ScheduledTask` stoją tylko w `New-DriftProbeRealScheduler`, a self-test (reguła AST) to pilnuje.

**Czasy `-SelfTest` skryptu:** 88 przypadków; Windows PowerShell 5.1 4,8 s, pwsh 7 5,1 s (w runnerze: 5,0 s i 5,1 s). Krok `selftests` bramki: runner razem 1071,0 s sumy (`SELFTESTS PASS: 27 checks x 2 editions + node --test (9 files)`; bieg 1072,0 s), z czego nowy skrypt ok. 10 s; limit kroku 1500 s (DW-535).

**Przykład druku (R4-T1)**, `-ConfigPath` z oknem `01:00`-`04:00`, główny checkout z worktree (ALDER):
```
TASK MediaStation-DriftProbe: MediaStation drift probe (AD-23): one live run with -Trigger probe per night.
TRIGGER daily at=01:00 daysInterval=1 startBoundary=2026-12-23T01:00:00
ACTION powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "C:\Users\fpiec\mediastation\tools\live-run.ps1" -Trigger probe (working folder C:\Users\fpiec\mediastation)
PRINCIPAL ALDER\fpiec logon=Interactive runLevel=Limited
SETTINGS wakeToRun=False startWhenAvailable=False executionTimeLimit=PT2H restartCount=0 multipleInstances=IgnoreNew
NOT-REGISTERED (use -Register)
```
Z configiem repo (okno puste): `REFUSED no-window: windowStart or windowEnd is not set (the window comes from the measurement)`, kod 2, w obu edycjach.

**Decyzje dev (2026-12-23, (auto)):**
- Ostatnia linia self-testu to `SELFTEST PASS (<n> cases)` (format planu), nie `SELFTEST PASS: <n> cases` jak w `live-run.ps1`; runner czyta tylko kod wyjścia.
- `-ConfigPath` jest odrzucane z każdym innym przełącznikiem (`REFUSED bad-switches`), nie tylko z `-Register`: rejestracja zawsze bierze config repo.
- Tryb druku nie woła planisty wcale (nawet `Get`); `NOT-REGISTERED (use -Register)` znaczy „ten bieg nic nie zarejestrował".
- `-Register` drukuje definicję przed `REGISTERED`; odmowa `bad-definition` nie drukuje linii `TASK`.
- Sprawdzenia definicji ponad macierz: `RunLevel Limited`, `UserId` niepuste; opis sprawdza dokładne porównanie z stałym tekstem (osobne sprawdzenia `@` i nazwy użytkownika usunięte po przeglądzie).
- Mutacje w R4-T5 zmieniają obiekty w pamięci (`$t.Settings.WakeToRun = $true`, `$t.Triggers = @(...)`): działa w 5.1 i 7, każda mutacja ma przypadek `r4-t5-<nazwa>-is-a-problem`.
- R4-T10 ma przypadek z prawdziwym `git` na tymczasowym repo i linked worktree w folderach z literami spoza ASCII (`ą`, `ż`, `ę` podane jako kody znaków, plik zostaje ASCII).
- `Select-String` verify 3 działa także na samym self-teście: wzorce `install` + `.ps1` i `Pause` + `Measure` składane z części (D9), przypadek ujemny na próbce.
- Komenda `dotnet test` z `## Verification` użyta z `--project tests/MediaStation.Core.Tests`: bieg całego rozwiązania kończy się kodem 8 (`Zero tests ran` w `MediaStation.App.Tests` przy filtrze `FullyQualifiedName~CheckInventoryTests`), Core.Tests przechodzi.

**Czerwień spoza kodu (pierwszy bieg runnera, `7.8-dev-selftest-runner.log`, 899,0 s, kod 1, commit `a0ad82df`):** `FAIL live-run [5.1]` i `[7]` z `SELFTEST FAIL: 1 of 263 cases` i `FAIL node --test`. Przyczyna: świeży worktree. Katalog `tests\MediaStation.App.Tests\bin` powstał dopiero o 03:40:23 (krok `dotnet test` po runnerze), więc przypadek `l5-dotnet-real-command-runs-under-mtp` nie miał zbudowanych projektów: to DW-550. `node --test` padł na `web/contracts/host/host-literals.json not found; run npm run contracts` (plik generowany, `.gitignore`; `AGENTS.md` "Web tests" każe uruchomić `npm run contracts` przed tym krokiem): ta sama klasa co DW-551. Nie napisano nowego wpisu DW (cytowane DW-550 i DW-551). Po `dotnet test` i `npm run contracts` ten sam kod (`4681d323`): `live-run` w obu edycjach osobno 5.1 i 7 `SELFTEST PASS: 263 cases` (175,5 s i 169,8 s), potem pełny bieg runnera zielony (zob. `## Verification`).

**Otwarte, do Epic Leada (nie rozwiązywane tutaj):** `DW-NEW-7.7-2` / DW-554 (brak wywołania `drift-probe-summary.mjs summary`, więc brak toastu) leży poza 7.8: akcja zadania ma jedną pozycję. `E7` (luka zmiany czasu przy `windowStart` np. 02:30; `StartWhenAvailable` false może gubić jedną noc) nie ma pomiaru: `maybe-false`, `low`, zob. triage. Zadanie biegnie z `live_run = false` i odmówi (`REFUSED live-run-off`) do decyzji użytkownika (AD-21).
## Plan Change Log

## Review Triage Log

### 2026-12-23 — Review pass
- verdicts: 33 findings — high 0, medium 3, low 22, false 7, maybe-false 1
- findings (kolejność: Blind Hunter, Edge Case Hunter, Verification Gap, Intent Alignment):
  - `[low]` `[reject]` BH1 brak straży `-Register` (sesja nieinteraktywna) — „agent nie rejestruje" to reguła procesu (AGENTS.md, brief), nie wymaganie kodu; straż psułaby test z fałszywym planistą; fix to nowa gałąź
  - `[low]` `[reject]` BH2 druk zawsze kończy `NOT-REGISTERED (use -Register)`, także gdy zadanie istnieje — tekst ostatniej linii jest w macierzy R4-T1; znaczy „ten bieg nic nie zarejestrował"; czytanie planisty w druku to nowa funkcja
  - `[low]` `[reject]` BH3 brak odczytu zadania po rejestracji — odczyt wymaga prawdziwej rejestracji, której ticket zabrania; nie do pokazania w teście
  - `[low]` `[reject]` BH4 `-Unregister` pokazuje `NOT-REGISTERED` także przy błędzie `Get-ScheduledTask` (odmowa dostępu) — rzadkie; poprawka to nowa gałąź w seamie (to samo co E4)
  - `[low]` `[reject]` BH5 limit czasu nie porównany z długością okna — intencja tego nie wymaga; okno pilnuje skrypt biegu (`Get-IdleVerdict`), nie zadanie
  - `[low]` `[reject]` BH6 parytet z `parseWindow`: klucz bez rozróżnienia wielkości liter, brak dokumentacji `taskTimeLimitMinutes` — spacje `trim` robi też `parseWindow` (false); wielkość liter dotyczy ręcznie psutego configu; nieznany klucz ignoruje strona Node (Code Map)
  - `[false]` `[reject]` BH7 config niebędący obiektem daje `no-window` zamiast `bad-config` — `parseWindow` robi to samo (`isEmpty(window) || typeof window !== 'object'` → `no-window`)
  - `[low]` `[patch]` BH8 self-test zależny od maszyny: przypadek `description-user` i sprawdzenie nazwy użytkownika (krótka nazwa, nazwa będąca częścią opisu, np. „run" daje stałe `bad-definition`); 8.3 i `git` w PATH — reszta odrzucona jako nieprawdopodobna — usunięto zbędne sprawdzenia opisu (`@`, nazwa użytkownika): dokładne porównanie z stałym tekstem je zawiera (wspólna przyczyna z E3, V3, V4)
  - `[low]` `[reject]` BH9 sprawdzenie AST „tylko seam rejestruje" omijalne (`Enable-ScheduledTask`, `& $zmienna`) — reguła pilnuje komend tego pliku; plik ich nie ma
  - `[low]` `[patch]` BH10 nagłówek mówi „jeden proces potomny", są dwa — poprawiono tekst nagłówka
  - `[false]` `[reject]` BH11 brak czasu self-testu i brak innych miejsc z listą nazw — czasy trafiają do Implementation Notes; `grep` po `tools/` pokazuje jedyne miejsce listy (runner)
  - `[low]` `[reject]` BH12 braki w testach runnera (kolejność biegu, brak `live-run`, dwa błędy naraz) — kolejność biegu i listy to ta sama lista `$script:NamedSelfTestFiles`; przypadki ujemne wymagane przez macierz są
  - `[low]` `[reject]` BH13 zadanie z `live_run=false` odmówi co noc — to zamierzone (`live_run` ustawia użytkownik, AD-21; brief)
  - `[low]` `[patch]` BH14 nazwa pliku `repo.json` myląca; komentarze z `R4-Tn` — zmieniono nazwę na `empty-window.json`; komentarze zostają (nagłówek podaje R4 i AD-23)
  - `[low]` `[reject]` E1 jednoelementowa tablica JSON w `windowStart` przechodzi jak tekst — config pisany ręcznie, nikt nie da tablicy; fix to dodatkowe gałęzie
  - `[low]` `[reject]` E2 klucz o innej wielkości liter (`WindowStart`) — to samo co BH6
  - `[low]` `[patch]` E3 nazwa użytkownika będąca częścią opisu blokuje każde `-Register` — usunięte (patrz BH8)
  - `[low]` `[reject]` E4 `Get-ScheduledTask -ErrorAction SilentlyContinue` ukrywa błąd inny niż „brak zadania" — to samo co BH4
  - `[low]` `[patch]` E5 względny `-ConfigPath` czytany z innego katalogu niż lokalizacja PowerShella (`Test-Path` kontra .NET) — `Resolve-Path` przed odczytem
  - `[medium]` `[patch]` E6 ścieżka głównego checkoutu ze znakami spoza ASCII jest źle czytana z `git` w Windows PowerShell 5.1 (kodowanie konsoli) — zadanie dostałoby nieistniejącą ścieżkę i sonda nigdy by nie ruszyła; ustawiono UTF-8 na czas wywołania `git` jak w `tools/live-run/start.ps1`; przypadek `r4-t10-root-from-a-linked-worktree...` biegnie teraz na folderach z literami `ą`, `ż`, `ę` w obu edycjach
  - `[maybe-false]` `[reject]` E7 `windowStart` w luce zmiany czasu (np. 02:30) gubi jedną noc — gdyby prawdziwe: `low` (jedna noc z siedmiu), więc odrzucone; rozstrzygnąłby pomiar zachowania Task Schedulera w dniu zmiany czasu
  - `[low]` `[reject]` E8 repozytorium w korzeniu dysku (`C:/.git`) daje katalog roboczy `C:` — nieprawdopodobne
  - `[medium]` `[patch]` V1 wybór trybu z przełączników (`-Register` → Register) bez testu; odwrócony wybór drukowałby zamiast rejestrować albo usuwałby zadanie — funkcja `Resolve-DriftProbeMode` używana w głównym bloku, przypadek `r4-t6-mode-follows-the-switch` (trzy wyniki, brak przełącznika = Print)
  - `[medium]` `[patch]` V2 reguła AST seamu sprawdza obecność `-TaskName`, nie jego wartość; `-TaskName ($Name + '*')` przeszłoby — reguła wymaga teraz zmiennej `$Name`; przypadek `r4-t6-seam-rule-judges-short-sources` ocenia 8 krótkich źródeł (także z gwiazdką)
  - `[low]` `[patch]` V3 przypadki `description-at-sign` i `description-user` nie dowodzą osobnych sprawdzeń (dokładne porównanie łapie je pierwsze) — osobne sprawdzenia usunięte (patrz BH8)
  - `[low]` `[patch]` V4 `description-user` zależy od `$env:USERNAME` — po usunięciu sprawdzenia przypadek łapie dokładne porównanie, bez zależności od długości nazwy
  - `[false]` `[reject]` IA1 self-test nie czyta prawdziwego `tools/drift-probe.config.json` — plan to rozstrzyga (macierz: „config jak w repo (`""`)" jako treść; po 7.9 prawdziwy config ma okno i self-test ma zostać zielony); prawdziwy plik czyta komenda z `## Verification`
  - `[low]` `[reject]` IA2 główny blok (`REFUSED bad-switches` i `exit 2`, gałęzie `-Register`/`-Unregister` jako proces) nie biegnie w teście — proces z `-Register`/`-Unregister` zmieniłby prawdziwy planista, gdyby reguła się zepsuła; wybór trybu pokrywa V1, resztę dwie linie kodu
  - `[false]` `[reject]` IA3 zarejestrowane zadanie kontra obiekt w pamięci — ticket zabrania rejestracji; obiekty w pamięci są uzgodnionym wzorem
  - `[false]` `[reject]` IA4 porównanie stanu przed/po to `null` kontra `null` na ALDER — decyzja D6 (siła przypadku w `r4-t8-state-compare-sees-a-change` i po rejestracji przez użytkownika)
  - `[low]` `[reject]` IA5 `$mustList` nie pilnuje kolejności na prawdziwym `-List` — kolejność pilnuje przypadek na fixture'ach
  - `[false]` `[reject]` IA6 dodatki poza tekstem ticketu (`-ConfigPath`, `RunLevel Limited`, argumenty) — są w macierzy i Design Notes (D3, D5), nie ma rozbieżności
  - `[false]` `[reject]` IA7 zapis w planie (komenda „nie zarejestrowano" i wynik) nie w diffie — plan nie jest w diffie `tools/`; wpis jest zadaniem 4 i robi go dev w Implementation Notes
## Design Notes

Decyzje planu (2026-12-23, (auto), ran on ALDER):

- **D1 Limit czasu w config:** opcjonalny klucz `taskTimeLimitMinutes` (liczba całkowita 1-1440) w `tools/drift-probe.config.json`; bez klucza 120 min (seed wpisu: 2 h). Ten ticket nie zmienia pliku config (brief: okno i plik to kroki użytkownika). 2 h to więcej niż typowy bieg (build drzewa plus ok. 6 min przechwycenia), ale mniej niż najgorszy przypadek limitów wywołań (4 × 30 min buildu + 3 × 30 min narzędzi). Gdy Task Scheduler zatrzyma `powershell.exe`, `foreground.lock` ma martwy `pid`, więc lock jest wolny (`Get-ForegroundLockState`).
- **D2 Godzina lokalna:** `New-ScheduledTaskTrigger -At` zapisuje `StartBoundary` w UTC z `Z` (pomiar w Code Map). Zadanie z `Z` biegnie o stałej godzinie UTC, więc po zmianie czasu (DST) przesuwa się o godzinę poza okno. Skrypt ustawia `StartBoundary` na lokalny tekst bez strefy: `'yyyy-MM-ddTHH:mm:ss'` (dzisiejsza data, `windowStart`, sekundy `00`). Sprawdzenie: `^\d{4}-\d{2}-\d{2}T<HH>:<mm>:00$`.
- **D3 Akcja:** `Execute` = `powershell.exe` (jak w wpisie i w `bug23-monitor.ps1`); `Arguments` dokładnie `-NoProfile -NonInteractive -ExecutionPolicy Bypass -File "<root>\tools\live-run.ps1" -Trigger probe`; `WorkingDirectory` = `<root>`. `-ExecutionPolicy Bypass` jak w każdym wywołaniu skryptów w repo (żeby polityka maszyny nie zatrzymała biegu). Sprawdzenie porównuje cały tekst argumentów z oczekiwanym, więc `-Scope`, `-Manual` i każdy dodatek dają problem.
- **D4 Główny checkout:** `<root>` = rodzic `git -C $PSScriptRoot rev-parse --path-format=absolute --git-common-dir` (bez `GIT_*` w środowisku tego wywołania). Z worktree to też główny checkout, bo `live-run.ps1` odmawia startu z worktree. Funkcja z wejściem tekstowym (odpowiedź git), żeby self-test sprawdził ją bez git.
- **D5 Reszta ustawień:** `New-ScheduledTaskPrincipal -UserId "$env:USERDOMAIN\$env:USERNAME" -LogonType Interactive -RunLevel Limited`; `New-ScheduledTaskSettingsSet -ExecutionTimeLimit <D1> -MultipleInstances IgnoreNew` (AD-23: bez drugiego biegu w nocy); reszta domyślna (`WakeToRun`, `StartWhenAvailable`, `RunOnlyIfIdle` false, `RestartCount` 0). Bezczynność sprawdza skrypt biegu (`Get-IdleVerdict`), nie planista. Opis: dokładnie `MediaStation drift probe (AD-23): one live run with -Trigger probe per night.`
- **D6 Asercja „nic nie zarejestrowano” (R4-T8):** stan przed = stan po (brak albo ten sam XML), a nie „zadania nie ma”. Powód: po rejestracji przez użytkownika self-test w bramce zostaje zielony i nadal łapie skrypt, który rejestruje albo zmienia zadanie bez `-Register`.
- **D7 Seam planisty:** hashtable trzech scriptblocków przekazany do `Invoke-DriftProbeTaskCommand`; prawdziwy seam tylko na ścieżce bez `-SelfTest`. Self-test nie wywołuje `Register-ScheduledTask` ani `Unregister-ScheduledTask` (sprawdzenie AST w self-teście: te komendy są tylko w funkcji prawdziwego seamu).
- **D8 Kody wyjścia:** 0 = druk, rejestracja, usunięcie, brak zadania przy `-Unregister`, `SELFTEST PASS`; 1 = błąd planisty, `SELFTEST FAIL`; 2 = odmowa (`no-window`, `bad-window`, `bad-config`, `no-repo`, `bad-switches`, `bad-definition`). Linie odmowy: `REFUSED <powód>: <opis>`.
- **D9 Grep (verify 3):** self-test, który sprawdza brak tekstów w pliku, buduje wzorce z części (np. `'install' + '.ps1'`, `'Pause' + 'Measure'`), żeby plik sam ich nie zawierał.
- **D10 Runner po nazwie:** lista plików po nazwie zamiast drugiej kopii kodu `live-run.ps1`; kolejność `live-run`, `register-drift-probe-task` (po checkach). Plik CASE tego skryptu w bramce nie jest czytany (reguła `check-*` w `run-gates.ps1:955`); bramka czyta tylko kod wyjścia.

## Verification

**Commands:**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/register-drift-probe-task.ps1 -SelfTest` -- expected: ostatnia linia `SELFTEST PASS (<n> cases)`, kod 0, czas zapisany.
- `pwsh -NoProfile -File tools/register-drift-probe-task.ps1 -SelfTest` -- expected: jak wyżej.
- `pwsh -NoProfile -File tools/register-drift-probe-task.ps1` -- expected: `REFUSED no-window: ...`, kod 2 (config repo bez okna).
- `Select-String -LiteralPath tools/register-drift-probe-task.ps1 -Pattern 'install\.ps1|PauseMeasure'` -- expected: brak wyniku.
- `pwsh -NoProfile -File tools/run-all-check-selftests.ps1 -List` -- expected: kod 0, wynik zawiera `live-run` i `register-drift-probe-task`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` i `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` -- expected: kod 0, przypadki `selftest-runner-*` (także nowy `selftest-runner-named-register`) PASS.
- `dotnet test --filter "Category!=Desktop&FullyQualifiedName~CheckInventoryTests"` -- expected: zielone (lista `-List` z nową nazwą nie daje problemu).
- `$t = Get-ScheduledTask -TaskName 'MediaStation-DriftProbe' -ErrorAction SilentlyContinue; "found=" + [bool]$t; schtasks.exe /Query /TN MediaStation-DriftProbe; $LASTEXITCODE` -- expected: `found=False`, `ERROR: The system cannot find the file specified.`, `1`. Na etapie planu (ALDER, 2026-12-23, HEAD `d7e7a1603edfdef07b858f25b88861a092d6446b`): `found=False`, ten komunikat, kod 1; zadań `MediaStation-*` brak. Dev powtórzył po testach (wiersz 13 poniżej): ten sam wynik.
- Pełna bramka `tools/run-gates.ps1` -- reguła bramki (2026-12-23): bramkę scalenia uruchamia Epic Lead; dev uruchamia ją tylko wtedy, gdy mówi to jego brief.

**Run record (dev, ALDER, 2026-12-23).** Wszystkie biegi na drzewie kodu równym commitowi `a0ad82df` (kod po przeglądzie; commit `4681d323` zmienia tylko plan). Bez bramki `tools/run-gates.ps1` (brief: bramkę scalenia uruchamia Epic Lead); przed każdym biegiem sprawdzono brak procesu `run-gates`; biegi obciążające trzymały mutex `Local\MediaStation.Gate`. Logi w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\`.

| # | Komenda | Kod | Czas | Wynik |
|---|---------|-----|------|-------|
| 1 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/register-drift-probe-task.ps1 -SelfTest` | 0 | 4,8 s | `SELFTEST PASS (88 cases)` |
| 2 | `pwsh -NoProfile -File tools/register-drift-probe-task.ps1 -SelfTest` | 0 | 5,1 s | `SELFTEST PASS (88 cases)` |
| 3 | `pwsh -NoProfile -File tools/register-drift-probe-task.ps1` (i to samo w 5.1) | 2 | <1 s | `REFUSED no-window: windowStart or windowEnd is not set (the window comes from the measurement)` |
| 4 | `Select-String -LiteralPath tools/register-drift-probe-task.ps1 -Pattern 'install\.ps1\|PauseMeasure'` | 0 | <1 s | brak wyniku (0 trafień) |
| 5 | `pwsh -NoProfile -File tools/run-all-check-selftests.ps1 -List` (też 5.1) | 0 | <1 s | lista kończy się `live-run`, `register-drift-probe-task` |
| 6 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` | 0 | 119,0 s | `All module cases passed.`; `selftest-runner-named-register` i `-no-switch`, `selftest-runner-real-tools` PASS (`7.8-dev-selftest-ccm-51.log`) |
| 7 | `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` | 0 | 99,5 s | jak wyżej (`7.8-dev-selftest-ccm-7.log`) |
| 8 | `pwsh -NoProfile -File tools/run-all-check-selftests.ps1` (pierwszy bieg) | 1 | 899,0 s | czerwień spoza kodu: `live-run [5.1]` i `[7]` (DW-550) i `node --test` (DW-551); `register-drift-probe-task` PASS 4,6 s i 5,2 s; log `7.8-dev-selftest-runner.log` |
| 9 | `powershell ... tools/live-run.ps1 -SelfTest` i `pwsh ... tools/live-run.ps1 -SelfTest` (po zbudowaniu projektów testowych) | 0, 0 | 175,5 s; 169,8 s | `SELFTEST PASS: 263 cases` w obu (`7.8-dev-selftest-liverun-51.out.log`, `-7.out.log`) |
| 10 | `pwsh -NoProfile -File tools/run-all-check-selftests.ps1 -OutputDir ...` (po `npm run contracts` w `web/`, drugi bieg, commit `4681d323`) | 0 | 1072,0 s | `SELFTESTS PASS: 27 checks x 2 editions + node --test (9 files), 1071.0 s (0 failed runs)`; `PASS register-drift-probe-task [5.1] 5.0 s`, `[7] 5.1 s`; `live-run` 174,3 s i 170,4 s; log `7.8-dev-selftest-runner-2.log` |
| 11 | `dotnet test --filter "Category!=Desktop&FullyQualifiedName~CheckInventoryTests"` (całe rozwiązanie) | 8 | 15,3 s | `MediaStation.App.Tests` `Zero tests ran` (filtr nie trafia w ten projekt), Core.Tests 6 z 6 zielone; log `7.8-dev-test-1.log` (bez czerwonego testu) |
| 12 | `dotnet test --project tests/MediaStation.Core.Tests --filter "Category!=Desktop&FullyQualifiedName~CheckInventoryTests"` | 0 | 3,1 s | `Test run summary: Passed!` total 6, failed 0; log `7.8-dev-test-2.log` |
| 13 | `$t = Get-ScheduledTask -TaskName 'MediaStation-DriftProbe' ...; schtasks.exe /Query /TN MediaStation-DriftProbe` (na końcu, `4681d323`) | schtasks 1 | <1 s | `found=False`, `ERROR: The system cannot find the file specified.`, zadań `MediaStation-*`: 0 |

Czerwone testy: brak (jedyne czerwone kroki to wiersz 8, spoza kodu: DW-550, DW-551, i wiersz 11 z kodem 8 bez czerwonego testu). `git status` po testach: czysto (plik `web/contracts/generated` jest w `.gitignore`); w diffie od bazy tylko pliki ticketu: trzy pliki `tools/` i ten plan.
**Live (not-applicable: live checks off):**
- Rejestracja zadania na ALDER (`tools/register-drift-probe-task.ps1 -Register`, polecenie dla człowieka) i odczyt zadania w Task Scheduler -- not-applicable: live checks off; krok użytkownika po oknie z pomiaru (7.9) i decyzji o nocy (Open epiki).
- Bieg zadania w nocy (`live-run.ps1 -Trigger probe` przez Task Scheduler, raport `probe`) -- not-applicable: live checks off; `live_run = false`.

## Auto Run Result

Status: built

Dev 7.8, `bmad-build-auto` route `full` (pinned), przegląd `thorough`; ran on ALDER (płyta `B760 Pro RS/D4`), baza `d7e7a1603edfdef07b858f25b88861a092d6446b`; commity kodu `a4c4ba83` i `a0ad82df`.

**Zmiana:** nowy `tools/register-drift-probe-task.ps1` buduje w pamięci zadanie `MediaStation-DriftProbe` (AD-23: `LogonType Interactive`, jeden wyzwalacz dzienny o lokalnej godzinie `windowStart`, akcja `powershell.exe ... live-run.ps1 -Trigger probe` z głównego checkoutu, `WakeToRun` i `StartWhenAvailable` false, limit czasu z `taskTimeLimitMinutes` (domyślnie 2 h), bez ponowień, `IgnoreNew`), sprawdza każde ustawienie i drukuje definicję; rejestruje tylko z `-Register` (krok człowieka), `-Unregister` usuwa tylko to zadanie; bez okna `REFUSED no-window` i kod 2. `-SelfTest` ma 88 przypadków z fałszywym seamem planisty (każdy z przypadkiem ujemnym). Runner self-testów bierze skrypt po nazwie po `live-run`; `check-checks-module.ps1` testuje ten wpis.

**Pliki:** `tools/register-drift-probe-task.ps1` (nowy), `tools/run-all-check-selftests.ps1` (lista nazw plików), `tools/check-checks-module.ps1` (`$mustList`, dwa przypadki runnera, nagłówek), ten plan.

**Przegląd:** 33 ustalenia (high 0, medium 3, low 22, false 7, maybe-false 1). Poprawki (patch): 3 medium i 4 low w 7 wpisach: kodowanie UTF-8 wyjścia `git` (E6), funkcja `Resolve-DriftProbeMode` z przypadkiem (V1), reguła AST seamu czyta wartość `-TaskName` (V2), usunięcie zbędnych sprawdzeń opisu (BH8, E3, V3, V4), `Resolve-Path` dla `-ConfigPath` (E5), tekst nagłówka (BH10), nazwa pliku w teście (BH14). Odroczone: nic (`deferred: []`, bez wpisu DW). Odrzucone z uzasadnieniem w `## Review Triage Log`: 23 wiersze (m.in. BH1-BH7, BH9, BH11-BH13, E1, E2, E4, E7, E8, IA1-IA7).

**Zalecenie przeglądu uzupełniającego:** `followup_review_recommended: true`. Powód: 3 wpisy `medium` zostały naprawione w tym przebiegu (próg 2). Niezweryfikowane ryzyko: prawdziwy seam `Register-ScheduledTask` / `Unregister-ScheduledTask` (`New-DriftProbeRealScheduler`) nie biegnie w żadnym teście (ticket zabrania rejestracji), więc jego nazwę i flagi pilnuje tylko reguła AST (V2), a nie przebieg na prawdziwym Task Schedulerze; tę część sprawdzi dopiero krok użytkownika `-Register` (7.9). Liczba poprawionych wpisów: medium 3, low 4.

**Weryfikacja:** zob. `## Verification`, `Run record`: oba `-SelfTest` zielone (5.1: 4,8 s, 7: 5,1 s), `check-checks-module -NoDesktop` zielony w obu edycjach, pełny bieg `run-all-check-selftests.ps1` zielony za drugim razem (1072,0 s; pierwszy czerwony przez DW-550 i DW-551), `dotnet test` dla `CheckInventoryTests` zielony z `--project`. Zadanie `MediaStation-DriftProbe` nie jest zarejestrowane na ALDER (wiersz 13).

**Ryzyka resztkowe:** brak pomiaru zachowania Task Schedulera przy `windowStart` w luce zmiany czasu (E7); zadanie ruszy dopiero po `-Register` użytkownika i po ustawieniu `live_run` (inaczej `REFUSED live-run-off`); brak wywołania `drift-probe-summary.mjs summary` i toastu (`DW-NEW-7.7-2` / DW-554, Epic Lead).

## Independent review

Przegląd niezależny 7.8, próba 1, `bmad-review` (sesja „Review 7.8”), ran on ALDER (`B760 Pro RS/D4`), 2026-12-23. Diff `d7e7a160..3b5fe45e` bez `_bmad-output` (nowy `tools/register-drift-probe-task.ps1`, zmiany w `tools/run-all-check-selftests.ps1` i `tools/check-checks-module.ps1`). Soczewki: adversarial (18 ustaleń), edge-case-hunter (16, z tego 4 `claim`), verification-gap (3); każda w osobnym subagencie. Tej sekcji nie wpływały `## Review Triage Log` ani `## Auto Run Result`. Nakładanie się soczewek jest zapisane w wierszach (np. A1 = E1).

**Triage (37 ustaleń: patch 24, w tym A10 i A12 częściowo odrzucone; defer 6 w 3 wpisach DW; reject 7).** Kod poprawek: commit `de230728`.

| ID | Ustalenie | Decyzja | Co zrobiono / powód |
|----|-----------|---------|---------------------|
| A1, E1, E15 | `Get`/`Unregister-ScheduledTask` bez `-TaskPath` widzą zadanie o tej nazwie w każdym folderze; „usuwa tylko to zadanie” nieprawdziwe | patch | stała `$script:DriftProbeTaskPath = '\'`; `-TaskPath` w Get, Register, Unregister i `Export-ScheduledTask`; reguła AST wymaga `-TaskPath $Path`; fałszywy planista zapisuje folder, `r4-t6`/`r4-t7` sprawdzają `\` |
| A2, E7 | `Get-ScheduledTask -ErrorAction SilentlyContinue`: każdy błąd zapytania to „brak zadania” (`-Unregister` exit 0, R4-T8 ślepe) | patch | `Get-DriftProbeRootTask`: `$null` tylko dla `ObjectNotFound` / `CmdletizationQuery_NotFound*` (sprawdzone na ALDER w 5.1 i 7, tylko odczyt), inny błąd rzuca; `-Unregister` daje `ERROR unregister` i exit 1; `Get-DriftProbeTaskState` tak samo; przypadki `r4-t6-real-seam-runs-on-shims-not-found` i `-query-error` |
| A5, E2, E14 | `-Register` z worktree bierze okno z configu worktree, a akcja wskazuje główny checkout | patch | bez `-ConfigPath` config to `<główny checkout>\tools\drift-probe.config.json`; główny checkout ustalany przed configiem; przypadki `r4-t4-default-config-*` |
| A6, E3 | brak sprawdzenia, że `<główny checkout>\tools\live-run.ps1` istnieje | patch | `-Register` odmawia `REFUSED no-live-run` (kod 2, zero wywołań planisty); druk dalej drukuje; przypadki `r4-t6-register-without-live-run-is-refused`, `r4-t6-print-without-live-run-still-prints` |
| A10 (część) | sprawdzenie definicji nie widzi wyłączonego wyzwalacza, opóźnienia, powtarzania, końca, wyłączonego zadania, `RunOnlyIfIdle` | patch | nowe problemy `Trigger.Enabled`, `Trigger.RandomDelay`, `Trigger.EndBoundary`, `Trigger.Repetition`, `Settings.Enabled`, `Settings.RunOnlyIfIdle`, każdy z mutacją ujemną w R4-T5 |
| A10 (część) | domyślne ustawienia baterii | reject | cel to mini PC na zasilaczu (UM760), ALDER to desktop; ticket nie wymaga tych ustawień |
| A11, V1, E4, E6 | reguła AST sprawdza tylko obecność `-Force`/`-Confirm` (nie wartość), `-TaskName` po `-ceq` (inna wielkość liter daje fałszywy problem), nie zabrania `-Xml`/`-User`/`-Password` | patch | reguła przepisana: `-TaskName $Name`, `-TaskPath $Path`, `-InputObject $Definition`, `-Force` bez wartości albo `:$true`, `-Confirm:$false`, zakaz `-Xml`, `-User`, `-Password`, `-Principal`, `-Trigger`, `-Action`, `-Settings`, nazwy parametrów bez wielkości liter, nazwa cmdletu bez modułu; tabela krótkich źródeł: 18 wpisów (w tym `-Confirm`, `-Confirm:$true`, `-Force:$false`, `ScheduledTasks\Register-ScheduledTask`) |
| A12 (część), E5 | reguła rejestracji nie widzi `ScheduledTasks\...`, pełnej ścieżki `schtasks.exe` ani `Stop/Enable/Disable-ScheduledTask`, CIM | patch | `Get-DriftProbeBareCommandName` (bez modułu i folderu), lista rozszerzona o `Stop-`, `Enable-`, `Disable-ScheduledTask`, `Invoke-CimMethod`, `New-`, `Set-`, `Remove-CimInstance`; przypadek `r4-t7-registration-rule-finds-a-call-outside-the-seam` ma 5 wywołań |
| A12 (część) | wywołania dynamiczne (`& $cmd`) i COM `Schedule.Service` | reject | `& $get` / `& $add` to sam seam; reguła na każde dynamiczne wywołanie czerwieniłaby poprawny kod; COM nie ma w pliku, a ticket nie wymaga takiej reguły |
| V2 | żaden test nie uruchamia bloków prawdziwego planisty (kolejność parametrów, przekazana definicja) | patch | `Invoke-DriftProbeShimSeamCases`: bloki `New-DriftProbeRealScheduler` biegną na funkcjach o nazwach `Get-`, `Register-`, `Unregister-ScheduledTask` z tego pliku (funkcja ma pierwszeństwo przed cmdletem); przed wywołaniem każda nazwa musi wskazywać funkcję tego pliku, inaczej przypadek pada i nic nie woła; biegnie tylko, gdy reguła AST seamu jest czysta (nazwy bez modułu). Cztery przypadki `r4-t6-real-seam-runs-on-shims-*`. Zadanie po obu biegach: `found=False` |
| V3 | połączenie przełączników z trybem w ciele skryptu bez testu | patch | `Invoke-DriftProbeMain` z `-SchedulerFactory`; ciało skryptu to jedno wywołanie; przypadek `r4-t6-main-wires-the-switches` (`-Unregister` → Get, Unregister; `-Register` → jeden Register; druk nie tworzy planisty) |
| A17 | tymczasowe repo self-testu uruchamia hooki i szablony z globalnej konfiguracji git | patch | `-c init.templateDir=<pusty folder>` przy `init`, `-c core.hooksPath=<pusty folder>` przy `commit` i `worktree add` |
| A18 | klucz configu bez wielkości liter (`WindowStart`), a `parseWindow` czyta dokładny klucz | patch | `Get-DriftProbeConfigValue` porównuje `-ceq`; przypadek `r4-t2-no-window-key-case` |
| E10 | pusty plik configu: 5.1 `bad-config`, 7 `no-window` | patch | pusty plik to `bad-config: the config file is empty` w obu edycjach; przypadki `r4-t4-config-empty-file`, `-blank-file` |
| E11 | wyjątek z `Write-CaseResult` w `catch` self-testu kończy proces bez linii `SELFTEST` | patch | drugi `try` w `catch`, wtedy `CASE FAIL selftest-did-not-crash` przez `Write-Host` |
| E13 (claim) | nagłówek nie wymienia `ERROR build` | patch | nagłówek: `ERROR build`, `no-live-run`, folder `\`, źródło configu, kod 1 także dla nieudanego odczytu listy zadań |
| A3, A14, E8 | `-Force` nadpisuje bez śladu, brak odczytu po rejestracji, `-Unregister` nie widzi biegnącej instancji | defer | DW-NEW-7.8-1: zapis planisty widać dopiero po prawdziwym `-Register` (krok użytkownika 7.9) |
| A8 | konsola `powershell.exe` przy `LogonType Interactive` na pulpicie (TV) | defer | DW-NEW-7.8-2: akcję ustala treść ticketu („nic więcej”); zmiana to decyzja Epic Leada albo wynik pierwszego żywego biegu |
| A15, E9 | `ExecutionTimeLimit` kończy tylko `powershell.exe` | defer | DW-NEW-7.8-3: wymaga pomiaru z zadaniem testowym (krok człowieka) albo limitu w `live-run.ps1` |
| A4 | brak `SupportsShouldProcess` / potwierdzenia przed `-Register` | reject | ticket: `-Register` to wyraźne polecenie człowieka, tryb bez przełącznika to próba na sucho; zakaz dla agentów jest w AGENTS.md i briefach; potwierdzenie interaktywne nic nie daje przy `-NonInteractive` |
| A7 | limit czasu nie jest porównany z długością okna | reject | ticket: limit z configu (seed 2 h), okno wyznacza start (AD-23); koniec okna sprawdza narzędzie `tonight` żywego biegu |
| A9 | `powershell.exe` bez pełnej ścieżki | reject | treść ticketu; `System32` jest pierwszy w systemowym PATH, przed PATH użytkownika |
| A13 | `-Register` nie czyta `live_run` | reject | AD-21: `live_run` czyta tylko `tools/live-run.ps1`; nocna odmowa `REFUSED live-run-off` przy wyłączonym przełączniku jest zamierzona |
| A16, E12 | przypadek `selftest-runner-named-register-no-switch` sprawdza brak `FAIL live-run` tylko dla `-List` | reject | `-List` i bieg biorą problemy z tej samej funkcji `Get-SelfTestProblems`, więc sprawdzenie `-List` pokrywa bieg |
| E16 (claim) | D5 mówi `$env:USERDOMAIN\$env:USERNAME`, kod `WindowsIdentity.GetCurrent().Name` | reject | w zwykłym biegu to ta sama nazwa, a tożsamość procesu jest pewniejsza niż zmienne środowiska; zachowanie kodu jest właściwe |

**Weryfikacja (ALDER, 2026-12-23, drzewo kodu = `de230728`).** Przed każdym biegiem: brak procesu bramki `run-gates.ps1` (był tylko `run-gates.ps1 -SelfTest` z innego worktree, z własnym mutexem); biegi self-testu trzymały mutex `Local\MediaStation.Gate`. Bramki nie uruchamiano (brief). `tools/run-all-check-selftests.ps1` i `tools/check-checks-module.ps1` nie zmieniły się w tym przeglądzie, więc ich biegów nie powtarzano (wiersze 6, 7 i 10 `Run record` dev dalej obowiązują). C# bez zmian, więc bez `dotnet test`.

| # | Komenda | Kod | Czas | Wynik |
|---|---------|-----|------|-------|
| R1 | `powershell -NoProfile -NonInteractive -ExecutionPolicy Bypass -File tools/register-drift-probe-task.ps1 -SelfTest` | 0 | 6,5 s | `SELFTEST PASS (106 cases)`; log `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\7.8-review-test-1-5.1.log` |
| R2 | `pwsh -NoProfile -NonInteractive -ExecutionPolicy Bypass -File tools/register-drift-probe-task.ps1 -SelfTest` | 0 | 8,3 s | `SELFTEST PASS (106 cases)`; log `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\7.8-review-test-1-7.log` |
| R3 | `pwsh -NoProfile -File tools/register-drift-probe-task.ps1` i to samo w 5.1 (config głównego checkoutu) | 2, 2 | <1 s | `REFUSED no-window: windowStart or windowEnd is not set (the window comes from the measurement)` |
| R4 | `Select-String -LiteralPath tools/register-drift-probe-task.ps1 -Pattern 'install\.ps1\|PauseMeasure'` | 0 | <1 s | brak trafień (verify 3) |
| R5 | `$t = Get-ScheduledTask -TaskName 'MediaStation-DriftProbe' -ErrorAction SilentlyContinue; "found=" + [bool]$t` (przed R1 i po R2) oraz `@(Get-ScheduledTask \| ? TaskName -like 'MediaStation-*').Count` | 0 | <1 s | `found=False` przed i po; zadań `MediaStation-*`: 0 (verify 2 i 4: zadanie nie jest zarejestrowane na ALDER) |

Czerwone testy: brak. Plik skryptu: CRLF, ASCII, 0 błędów parsera. Verify 1-4: R1-R5. Verify 5 (wspólny `verify` epiki): każdy nowy przypadek ma przypadek ujemny (tabela powyżej).

**Live (not-applicable: live checks off):** prawdziwe `-Register` i `-Unregister` na ALDER, odczyt zadania w Task Schedulerze i nocny bieg zadania -- not-applicable: live checks off; `live_run = false`; krok użytkownika po oknie z pomiaru (7.9).

**Przegląd uzupełniający:** `followup_review_recommended: true` zostaje (tekst planu: 3 wpisy `medium` naprawione w przebiegu dev). Ten przegląd zmienił seam i reguły AST; niezweryfikowane ryzyko: zachowanie prawdziwego Task Schedulera przy `-Register` (DW-NEW-7.8-1).