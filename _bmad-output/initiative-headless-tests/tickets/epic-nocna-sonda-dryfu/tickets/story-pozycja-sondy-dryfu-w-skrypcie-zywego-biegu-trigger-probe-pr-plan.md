---
title: 'Pozycja sondy dryfu w skrypcie żywego biegu: trigger probe, przechwycenie, ocena, raport i kody wyjścia'
type: feature
ticket: '7'
created: '2026-12-22'
status: ready-for-dev
baseline_revision: '7f0d33c6c630e3d23047ae56b00d7e8410e866b9'
route: full
route_source: pinned
risk: high
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Traces:** R4, R6

**Problem:** Skrypt żywego biegu przyjmuje `-Trigger probe`, ale nic z nim nie robi: planuje całą mapę pokrycia, a sonda dryfu (przechwycenie 7.5, ocena offline 7.1, „jeden bieg na noc” 7.6) nie ma pozycji, wyniku w `report.json` ani kodu wyjścia. Klucza `allowLocked` (AD-21, `QUNS_NOT_PRESENT`) nie ma.

**Approach:** Przy `-Trigger probe` plan biegu to jedno wywołanie rodzaju `probe` (pozycja `drift-probe`, `mapStatus: probe`), bez mapy. Wywołanie przechodzi przez tę samą decyzję bezczynności, lock, build drzewa biegu i nasłuch wejścia co checki, a w środku woła trzy narzędzia Node: `tonight` (7.6), przechwycenie (7.5), ocenę (7.1), i mapuje ich JSON na wynik pozycji. `allowLocked` z `tools/drift-probe.config.json` (z SHA biegu) pozwala sondzie zignorować tylko sygnał blokady.

## Boundaries & Constraints

**Always:**
- R4, AD-21: kolejność biegu zostaje (odmowa `live-run-off`/`worktree` → bezczynność → lock → build drzewa → pozycja → zwolnienie w `finally` → raport). Pozycja nie pisze i nie usuwa locka; dzieci dostają `MS_FOREGROUND_LOCK_OWNER` z dziedziczenia (`Invoke-LiveRunLockAcquire`). Każde dziecko idzie przez `Invoke-LiveRunProcess` (katalog roboczy = drzewo biegu, limit 30 min, bez `GIT_*`).
- R6, AD-23 i decyzja epiki z 2026-12-12: mapowanie wyniku: `pass` → `pass`; `drift` → `fail` z powodem `drift`; `error` → `fail` z powodem `error`; `could-not-run` → `could-not-run` z powodem. `evidence` zaczyna się słowem AD-23 (`pass`, `drift`, `could-not-run`, `error`), potem `: ` i opis; przy zrzucie ma ścieżkę katalogu `raw` (nie treść).
- DW-547: mapowanie po polu `result` JSON dziecka, nie po kodzie wyjścia. Wyjście bez obiektu JSON albo z nieznanym `result` daje `fail error`, nigdy `pass`. `browseCaptured` przechwycenia to wartość `--browse-captured yes|no` oceny. Ścieżka w `evidence` jest względem `%LOCALAPPDATA%` (tekst `%LOCALAPPDATA%\MediaStation\drift-probe\<stamp>\raw`), bez nazwy konta Windows.
- Pozycja `drift-probe` ma wynik zawsze: także po stopie biegu (`busy`, `locked`, `prepare-failed`, `user-returned`) i po wyjątku seamu (`fail error`). Raport biegu `probe` ma dokładnie jedną pozycję.
- `allowLocked` działa tylko przy `-Trigger probe` i tylko na sygnał `notification:locked`: gdy to jedyny powód, decyzja to `idle`; gdy są inne powody, decyzja to `busy`. Brak klucza, brak pliku albo wartość inna niż JSON `true` daje `false`.
- Self-test w bramce nie uruchamia prawdziwej oceny (L3 z Edge): krok `selftests` bramki ma limit 25 min, a w bramce 7.5 zajął 1392,8 s. Prawdziwa ocena biegnie w osobnym przełączniku testu (Design Notes).
- Każdy nowy przypadek self-testu ma przypadek ujemny (wspólny `verify` epiki). Nowy kod biegnie w Windows PowerShell 5.1 i w pwsh 7.

**Never:**
- Ustawienie `live_run`, rejestracja zadania (7.8), żywy check, Edge z oknem, konto Netflix, testy `Category=Desktop`, prawdziwy bieg `tools/live-run.ps1` bez przełącznika testu.
- Pozycja `measure` i `allowLocked` dla pomiaru (7.9); wywołanie `drift-probe-summary.mjs summary` i toast po biegu (DW-NEW-7.7-2, właściciel 7.8 albo Epic Lead); zmiana AD-21, AD-22, AD-23 (Winston, Open w handoffie).
- Zmiana `tools/drift-probe-capture.mjs`, `tools/drift-probe-assess.mjs`, `tools/drift-probe-summary.mjs`, `tools/cdp.mjs`, `tools/netflix-probe-common.mjs`, `tools/coverage-map.json`, `tools/MediaStation.Checks.psm1` (`Get-IdleVerdict` zostaje bez zmiany), `_bmad/custom/fp-lead-core.toml`.
- Nowy powód linii `STEP` w `$script:StepReasons`.

## I/O & Edge-Case Matrix

Seam `ProbeRunner` (Design Notes) daje każdemu narzędziu wynik procesu `{ Lines; ExitCode; TimedOut; Stopped; Error }`. „Zrzut” = katalog tymczasowy z kopiami 5 fixture'ów `probe: true`.

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| R6-P1 | Zdrowy zrzut | `tonight` `ranTonight:false`; capture `captured`, `browseCaptured:true`; assess `pass` | kod 0, ostatnia linia `LIVE-RUN green <ścieżka>`; `items` = 1 pozycja `drift-probe`, `mapStatus` `probe`, `result` `pass`, `evidence` od `pass:` ze ścieżką `%LOCALAPPDATA%\...\raw` | ujemny: przy `-Items` z pozycjami mapy raport ma dalej 1 pozycję i żadne wywołanie checku |
| R6-P2 | Dryf | jak P1, assess `drift` z `findings` | kod 1, `LIVE-RUN red`; `fail`, powód `drift`, `evidence` od `drift:` z nazwami plików | ujemny: P1 |
| R6-P3 | Błąd oceny | assess `error` (`l3-timeout`), osobno assess bez JSON | kod 1; `fail`, powód `error`, `evidence` od `error:` | nigdy `pass` |
| R6-P4 | Limit | capture `could-not-run` `limit` | kod 2, `LIVE-RUN could-not-run`; `could-not-run`, powód `limit`; assess nie wywołane | — |
| R6-P5 | Strona po wylogowaniu | capture `error` `left-allowed-paths`, `detail` `...: /pl/` (też `/`, `/pl-en`) | `could-not-run`, powód `no-session`, kod 2 | ujemny: `detail` `...: /watch/<id>` daje `fail error` |
| R6-P6 | Kod a pole (DW-547) | capture JSON `error` z kodem 2; capture JSON `could-not-run` z kodem 1 | wynik z pola: `fail error`; `could-not-run` z powodem | powód capture spoza listy (`foo`) daje `fail error` |
| R4-P7 | Drugi bieg w nocy | `tonight` `ranTonight:true`, `runId` X | `could-not-run`, powód `busy`, `evidence` z `runId` X; capture i assess nie wywołane | ujemny: `ranTonight:false` wywołuje capture |
| R4-P8 | Brak okna | `tonight` kod 2 `{"result":"refused","reason":"no-window"}`; osobno `tonight` kod 1 | `fail`, powód `error`, `evidence` `error: ... no-window`; capture nie wywołane | — |
| R4-P9 | `tonight` naprawdę | prawdziwy `node tools/drift-probe-summary.mjs tonight` na config z oknem wokół `now` i katalogu biegów z raportem `probe` z tej nocy | `could-not-run busy` | ujemny: raport `epic` z tej nocy daje wywołanie capture |
| R4-P10 | `allowLocked` | decyzja `NotificationState 1`; `allowLocked` `false`, potem `true`, potem `true` z drugim sygnałem (`DisplayRequired`) | `false`: bieg stop, `could-not-run locked`, seam nie wywołany; `true`: pozycja biegnie, zdarzenie `idleVerdict` ma `allowLocked: true`; `true` + drugi sygnał: `could-not-run busy`, seam nie wywołany | trigger `epic` z `allowLocked` ignoruje go (`locked`) |
| R4-P11 | Powrót człowieka | realne wejście w trakcie wywołania `probe` | `could-not-run user-returned` (także przy assess `drift`) | — |
| R4-P12 | Lock i właściciel | prawdziwy `New-LiveRunProbeRunner` z fałszywymi narzędziami Node w drzewie tymczasowym, prawdziwy seam locka | dziecko widzi `MS_FOREGROUND_LOCK_OWNER` = `$PID` skryptu; po biegu plik locka nie istnieje | seam, który rzuca: `fail error`, kod 1, lock nie istnieje |
| R4-P13 | Odmowa startu | start z `live_run = false` i `-Trigger probe` | `REFUSED live-run-off`, `LIVE-RUN could-not-run none`, kod 2; seam `ProbeRunner` nie wywołany, brak katalogu biegu | — |
| R6-P14 | Prawdziwa ocena (poza bramką) | `-ProbeAssessCases`: fałszywe `tonight` i capture, prawdziwy `drift-probe-assess.mjs` w worktree; zrzut = fixture'y repo | `green`, kod 0, `LIVE-RUN green` | zrzut z `nav-home` → `nav-home-renamed` w `browse.html`: `red`, kod 1, `fail drift` |

</intent-contract>

## Code Map

Funkcje epiki 6, których pozycja używa (nazwy z kodu na `7f0d33c6`; opis epiki 6 mówi to samo innymi słowami, więc wpis się nie zmienia):
- 6.6 (`tools/live-run/plan.ps1`): `Get-LiveRunPlan` (`:75`; wywołania `check` `:94`, L5 `Kind = "l5-<kind>"` `:130`), `Get-LiveRunWorst` (`:205`), ranga `:24`. Pozycja sondy nie jest w planie mapy.
- 6.8 (`tools/live-run/report.ps1`): `Invoke-LiveRunPipeline` (`:237-563`), `Get-LiveRunVerdict` (`:36`), `Get-LiveRunExitCode` (`:57`), `Test-LiveRunTriggerScope` (`:76-87`, przyjmuje już `probe`), `New-LiveRunReport` (`:89-120`; pola pozycji `Id, MapStatus, Result, Reason, Evidence`), `Write-LiveRunReport` (`:228`), `Format-LiveRunLine` (`:140`), `Write-LiveRunEvent` (`:196`).
- 6.10 (`tools/MediaStation.Checks.psm1`): `Get-IdleVerdict` (`:564-690`; `notification:locked` `:608`, `locked` `:677`), `Read-IdleMachineConfig` (`:429`). Bez zmian.
- 6.11 (`tools/live-run/idle.ps1`): `Invoke-LiveRunIdleDecision` (`:123-164`), `Get-LiveRunInputVerdict` (`:59`), `New-LiveRunDuringItemData`.
- 6.12 (`tools/live-run/lock.ps1`): `Invoke-LiveRunLockAcquire` (`:33`, ustawia `MS_FOREGROUND_LOCK_OWNER` = `$PID` `:65`), `Invoke-LiveRunLockRelease` (`:72`), `New-LiveRunLockSeam` (`:94`).
- 6.13 (moduł): `Get-RunnerRefusal`, `Test-UnderRunner`; w Node `runnerRefusal` (`tools/netflix-probe-common.mjs:237-240`): przechwycenie odmawia bez `MS_FOREGROUND_LOCK_OWNER`.
- 6.17 (`tools/live-run/start.ps1`): `Invoke-LiveRunStart` (`:426-475`; nazwy seamów `:451`, wywołanie potoku `:465`), `Get-LiveRunStartRefusal` (`:406-416`), `Get-LiveRunShownText` (`:418`, `git show` z SHA), `Invoke-LiveRunProcess` (`:179-249`), `New-LiveRunCheckInvoker` (`:278`; wzór dla seamu sondy), `New-LiveRunPeekStop` (`:260`), `New-LiveRunRealSeams` (`:477-490`), `Get-LiveRunRealPaths` (`:125`).

Pozostałe miejsca:
- `tools/live-run/report.ps1:303-304` -- plan i zdarzenie `plan`: tu gałąź `probe`.
- `tools/live-run/report.ps1:335` -- `$isL5 = ($invocation.Kind -cne 'check')`: wywołanie `probe` zostałoby L5 (mutex bramki, `$L5Invoker`). Zmienić na test przedrostka `l5-`.
- `tools/live-run/report.ps1:344`, `:386`, `:399`, `:427` -- cztery wywołania `Invoke-LiveRunIdleDecision`: każde dostaje `-AllowLocked:$allowLockedHere`.
- `tools/live-run/report.ps1:458-474` -- gałęzie wywołania `check` i L5: trzecia gałąź `probe`. `:482-491` zdarzenie `invocation`.
- `tools/live-run/report.ps1:532-542` -- ocena pozycji: przy `probe` jedna pozycja z `Get-LiveRunProbeItemResult` zamiast `Join-LiveRunResults`.
- `tools/live-run.ps1:154-171` -- parametry (nowy przełącznik testu `-ProbeAssessCases`); `:174-183` ładowanie części (dodać `live-run\probe.ps1`); `:4086-4165` przełączniki testu; `:4170-4171` strażnik ścieżki prawdziwej; `:4060-4084` `Invoke-LiveRunSelfTest`; nagłówek `:104`, `:107` (opis `probe`).
- `tools/live-run.ps1` self-test: `New-LiveRunFakeSeams` (`:271-435`, klucze spec `:274-289`; `decisions=@(@{NotificationState=1})` daje `locked`), `Invoke-FakePipeline` (`:1592-1656`, `-Trigger 'epic' -Scope 'epic-fake'` na sztywno w `:1636`), `Add-IdleCase` (`:1583`), wzory `idle-run-locked-before-first-item` (`:1789`) i `idle-run-locked-between-items` (`:1835`), `Get-FakeEvents` (`:1658`), start: `New-LiveRunTestRepo` (`:3075`), `New-StartFixture` (`:3139`), `New-StartSeams` (`:3149`), `Invoke-StartRun` (`:3157`, ma `-Trigger`), `Get-RefusalProblems` (`:3226`), przypadek `start-child-bad-caller` (`:4019`).
- `tools/drift-probe-summary.mjs` -- CLI `tonight [--config f] [--runs d]` → `{result:'done',ranTonight,runId}` kod 0; `{result:'refused',reason:'no-window'}` kod 2; `{result:'error',reason,detail}` kod 1. Bieżący katalog biegu bez `report.json` nie liczy się. `probeOutcome` (`:161-178`) czyta pozycję `drift-probe` tak, jak ją pisze ten wpis.
- `tools/drift-probe-capture.mjs` -- CLI bez argumentów; JSON `{result:'captured'|'could-not-run'|'error', reason, detail, browseCaptured, dumpDir, ...}`; `violationVerdict` (`:155-166`): `detail` `the page left its allowed paths: <ścieżka>` (bez originu, bez zapytania).
- `tools/drift-probe-assess.mjs` -- `--dump <d> --work <d> --repo <d> --browse-captured yes|no`; `--work` puste i poza `--repo`; JSON `{result:'pass'|'drift'|'error', reason, detail, findings[{kind,file,screen,uia?,cases?}], executed}`; kody 0/1/2. Potrzebuje `web/node_modules` i `host-literals.json` w `--repo` (drzewo biegu je ma po buildzie).
- `tools/drift-probe.config.json` -- `{ "windowStart": "", "windowEnd": "", "nights": 7 }`; `tools/drift-probe-summary.test.mjs:131-132` sprawdza tylko typy trzech kluczy, więc nowy klucz go nie łamie.
- `tools/run-all-check-selftests.ps1:3`, `:10-12`, `:84-85` -- uruchamia `live-run.ps1 -SelfTest` w 5.1 i 7 (ok. 280 s na edycję).

## Tasks & Acceptance

**Execution:**
- [ ] `tools/live-run/probe.ps1` -- nowy plik części (nagłówek jak inne części): `Read-LiveRunProbeConfig -Text` → `@{ AllowLocked }`; `New-LiveRunProbePlan` (jedno wywołanie `Key/Slot 'drift-probe'`, `Kind 'probe'`, `Runs $true`, w kształcie wywołań z `Get-LiveRunPlan`); `ConvertFrom-LiveRunProbeOutput` (ostatnia linia wyjścia, która jest obiektem JSON); `Format-LiveRunProbePath`; `Get-LiveRunProbeCaptureOutcome`; `Get-LiveRunProbeAssessOutcome`; `Invoke-LiveRunProbe -Run -Tree -ReportRoot -RunDir` (kroki a–c, wyjątek → `fail error`); `Get-LiveRunProbeItemResult -Outcome -Stopped`; `New-LiveRunProbeRunner -Tree -TimeoutMinutes -InputWatch` (prawdziwy seam: `node <Tree>\tools\<narzędzie>` przez `Invoke-LiveRunProcess` z `New-LiveRunPeekStop`, jak `New-LiveRunCheckInvoker`) -- reguły w Design Notes.
- [ ] `tools/live-run/idle.ps1` -- `Invoke-LiveRunIdleDecision -AllowLocked` (reguła w Design Notes; `Verdict` bez zmiany, `Data` dostaje `allowLocked = $true` tylko przy użyciu reguły).
- [ ] `tools/live-run/report.ps1` -- `Invoke-LiveRunPipeline`: parametry `[scriptblock]$ProbeRunner`, `[switch]$AllowLocked`; przy `probe` brak seamu = wyjątek jak przy `-L5Invoker`; plan `New-LiveRunProbePlan` (mapa nie planowana); `$isL5` po przedrostku `l5-`; `-AllowLocked` w czterech decyzjach tylko przy `probe`; gałąź wywołania `probe` i zdarzenie `invocation` (`key`, `kind`, `lines`, `calls`, czasy); ocena jednej pozycji; komentarz nagłówka funkcji.
- [ ] `tools/live-run/start.ps1` -- `Invoke-LiveRunStart`: `ProbeRunner` na liście seamów (`:451`); przy `probe` `Get-LiveRunShownText ... 'tools/drift-probe.config.json'` → `Read-LiveRunProbeConfig` → `-AllowLocked`; seam bez `ProbeRunner` przy `probe` → `New-LiveRunProbeRunner -Tree $Tree -TimeoutMinutes $CallTimeoutMinutes -InputWatch $Seams['InputWatch']`. `New-LiveRunRealSeams` bez zmiany zachowania dla `epic` i `backlog`.
- [ ] `tools/live-run.ps1` -- ładowanie `live-run\probe.ps1`; przełącznik `-ProbeAssessCases` (tylko przypadki R6-P14; w strażniku ścieżki prawdziwej jako przełącznik testu); `Invoke-FakePipeline` z parametrami `-Trigger`, `-Scope`, `-ProbeRunner`, `-AllowLocked`; nowa grupa `Invoke-ProbeCases` w `Invoke-LiveRunSelfTest` (wiersze R6-P1…R4-P13, w procesie, każdy z przypadkiem ujemnym; R4-P12 i R4-P9 jedyne z dziećmi `node`); nagłówek pliku (`probe`, `-ProbeAssessCases`).
- [ ] `tools/drift-probe.config.json` -- klucz `"allowLocked": false` (UTF-8 bez BOM, `\n`, kolejność: okno, `nights`, `allowLocked`) -- AD-21; ustawia go człowiek po pomiarze (7.9), nigdy agent.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-547 `status: done 2026-12-22` z wynikiem (mapowanie po polu, `browseCaptured` → `--browse-captured`, ścieżka względem `%LOCALAPPDATA%`; przypadki R6-P1, R6-P6). DW-545 i DW-546: linia `Update 2026-12-22 (auto), 7.7` (DW-545: limit wywołania 30 min > ok. 6 min biegu przechwycenia; stop przy realnym wejściu zabija drzewo i też zostawia kopię; właściciel `backlog` dla `tools/cdp.mjs`; DW-546: 7.7 nie zmienia retencji, właściciel Epic Lead, decyzja AD-23). Nowe wpisy: DW-NEW-7.7-1, DW-NEW-7.7-2, DW-NEW-7.7-3 (Design Notes).
- [ ] ten plan -- `## Implementation Notes`: przykład `report.json` z R6-P2, czasy self-testu `live-run` w obu edycjach przed i po zmianie, lista decyzji (auto) dev.

**Acceptance Criteria:**
- R6: WHEN `tools/live-run.ps1 -ProbeAssessCases` runs on the repo fixtures as the dump, the script shall print `LIVE-RUN green <ścieżka>` as the last line of the run and give code 0; WHEN `browse.html` of the dump has `nav-home` renamed, it shall give `LIVE-RUN red`, code 1, and the item `drift-probe` with `result: fail`, `reason: drift` and `evidence` that starts with `drift`.
- R4: WHEN a run with `-Trigger probe` holds the lock, every child of the probe shall see `MS_FOREGROUND_LOCK_OWNER` equal to the PID of the script, and WHEN the run ends (normally or after an exception of the seam), the lock file shall not exist.
- R4: IF `live_run` is not `true`, THEN a start with `-Trigger probe` shall print `REFUSED live-run-off` and `LIVE-RUN could-not-run none`, give code 2 and start no child.
- R4: WHILE `allowLocked` is `true`, a decision whose only busy signal is `notification:locked` shall let the probe run, and a decision with any other busy signal shall stop the run with `could-not-run busy`.
- R6: The `report.json` of a run with `-Trigger probe` shall have `trigger: probe`, `scope: null` and exactly one item, `drift-probe` with `mapStatus: probe`.
- `tools/live-run.ps1 -SelfTest` shall end with `SELFTEST PASS` in Windows PowerShell 5.1 and in pwsh 7.
- Wspólny `verify` epiki: WHEN the gate runs on the branch, it shall end with `GATE PASS` and `MAP ... gap=<n>` with no higher `gap` (today `gap=0`), and the step `selftests` shall stay under its limit of 25 min; `git status` after the tests shall show only the files of this ticket.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

**Kroki pozycji** (`Invoke-LiveRunProbe`; `Run` = seam `param([string]$Tool, [string[]]$Arguments)` → wynik procesu; narzędzia: `tonight` = `tools\drift-probe-summary.mjs`, `capture` = `tools\drift-probe-capture.mjs`, `assess` = `tools\drift-probe-assess.mjs`; zwraca `{ Result; Reason; Evidence; Lines; Calls }`):
1. (a) `tonight --config <Tree>\tools\drift-probe.config.json --runs <ReportRoot>`. `done` + `ranTonight:true` → `could-not-run busy`, `could-not-run: a probe report of this night exists already (run <runId>)`, koniec. `done` + `false` → dalej. `refused` → `fail error`, `error: the night check refused (<reason>)`. Inne → `fail error`.
2. (b) `capture` (bez argumentów). `captured` → dalej. `could-not-run` z powodem z listy `limit`, `no-session`, `no-profile`, `busy`, `lock`, `locked`, `user-returned`, `not-under-runner` → ten wynik. `error` z `left-allowed-paths` i ścieżką z `detail` (tekst po ostatnim `: `) zgodną z `^/([a-z]{2}(-[a-z]{2})?/?)?$` (wielkość liter bez znaczenia) → `could-not-run no-session`. Inne → `fail error`, `error: capture <reason>: <detail>`.
3. (c) `assess --dump <dumpDir> --work <RunDir>\probe-work --repo <Tree> --browse-captured yes|no`. `pass` → `pass`; `drift` → `fail drift`; `error` → `fail error`; brak JSON albo inny `result` → `fail error`.
4. `evidence`: `<słowo AD-23>: <opis>; dump <ścieżka>` (część `dump` tylko z `dumpDir` różnym od `null`), najwyżej 500 znaków. Opis `drift`: do 5 elementów `findings` jako `<kind> <file>`. Przykład: `drift: kept-uia-missing browse.html; l3-red browse.html; dump %LOCALAPPDATA%\MediaStation\drift-probe\20261222T020000Z\raw`.

`Format-LiveRunProbePath`: przedrostek równy `$env:LOCALAPPDATA` (bez wielkości liter) → `%LOCALAPPDATA%`; inna ścieżka → `<path>\` i dwa ostatnie człony.

`Get-LiveRunProbeItemResult`: pozycja zatrzymana (`$judged['drift-probe']`, z `Ran` albo bez) → `could-not-run` z powodem stopu (`busy`, `locked`, `prepare-failed`, `user-returned`), `evidence` `could-not-run: ...` z tekstem stopu; inaczej wynik `Invoke-LiveRunProbe`; brak wyniku → `fail error`. Zawsze `Id 'drift-probe'`, `MapStatus 'probe'`.

**`allowLocked`** w `Invoke-LiveRunIdleDecision`: po werdykcie, gdy `-AllowLocked` i `reasons` zawiera `notification:locked`: reszta powodów pusta → `Idle $true`, `Result 'idle'`, `Reason ''`; reszta niepusta → `Idle $false`, `Result 'busy'`, `Reason 'busy'`. `Data` dostaje `allowLocked = $true`; `reasons` w zdarzeniu zostają pełne (dowód R4).

**Przełącznik `-ProbeAssessCases`** (R6-P14): potok w procesie (`Invoke-FakePipeline`), fałszywe `tonight` i `capture` (capture wskazuje katalog tymczasowy z kopiami 5 fixture'ów `probe: true` z `web/page/drivers/netflix/fixtures/`), prawdziwy `assess` przez `node` z `Root` = worktree (wymaga `npm ci` i `npm run contracts` w `web/`). Dwa przypadki (zielony, czerwony), linie `CASE`, `SELFTEST PASS|FAIL`. Bramka go nie uruchamia (ok. 150 s na edycję; `selftests` 1392,8 s z 1500 s w bramce 7.5).

**Decyzje (2026-12-22 (auto), plan 7.7):**
- Drugi bieg w nocy: `could-not-run busy` (decyzja Sofii w opisie wpisu; nowy powód to zmiana AD-22, Open dla Winstona).
- Strona startowa po wylogowaniu (otwarta decyzja briefu): AD-23 („Zakres”: brak sesji daje `could-not-run` z powodem) ją rozstrzyga, więc `could-not-run no-session`. Pozycja rozpoznaje ją po ścieżce z `detail`, bo przechwycenie (7.5, poza zakresem) nie podaje originu: DW-NEW-7.7-1 (medium, unverified; prawdziwy adres strony po wylogowaniu zna dopiero żywy bieg; właściwe miejsce to `violationVerdict` przechwycenia; właściciel 7.10 albo ticket z pierwszego żywego biegu).
- Brak okna (`no-window`): `fail error`, przechwycenie nie startuje. To błąd konfiguracji, a nie stan maszyny; kierunek jest bezpieczny (fałszywy `fail` daje ticket, AD-22), a nowy powód nie jest potrzebny.
- Bieg poza oknem (`ranTonight:false`): sonda biegnie (7.6 zostawił to 7.7). Wyzwalacz planisty i tak startuje w oknie; ręczny bieg poza oknem nie należy do żadnej nocy podsumowania.
- `tonight` biegnie wewnątrz pozycji, po locku i buildzie drzewa: narzędzie i config pochodzą z SHA biegu. Drugi bieg w nocy buduje więc drzewo na próżno; planista startuje raz na noc.
- Build drzewa biegu bez zmian (także `dotnet publish`), bo `Invoke-LiveRunPrepare` jest wspólny; ocena potrzebuje `npm ci`, `contracts` i `build:page`.
- Nikt nie woła `drift-probe-summary.mjs summary` (toast) po biegu: 7.7 tego nie dodaje; DW-NEW-7.7-2 (medium; właściciel 7.8 albo Epic Lead).
- Prawdziwa ocena poza bramką: DW-NEW-7.7-3 (low; regresja styku pozycji z oceną w bramce trzyma tylko fałszywy JSON oceny i testy 7.1; powiązane z DW-535, limit kroku `selftests`).
- `allowLocked` dla `measure`: 7.9.

## Verification

**Commands:**
- `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` (wyjście do `%TEMP%\mediastation-briefs\7.7-dev-test-<k>.log`) -- expected: exit 0, `SELFTEST PASS`, każdy wiersz R6-P1…R4-P13 ma `CASE PASS`; czas zapisany.
- `powershell -NoProfile -File tools/live-run.ps1 -SelfTest` (Windows PowerShell 5.1, osobny log) -- expected: jak wyżej.
- `pwsh -NoProfile -File tools/live-run.ps1 -ProbeAssessCases` i to samo w `powershell` (po `npm ci` i `npm run contracts` w `web/`, gdy brak) -- expected: exit 0, dwa `CASE PASS` (zielony: kod 0 i `LIVE-RUN green`; czerwony: kod 1, `LIVE-RUN red`, `fail drift`).
- `node --test tools/drift-probe-summary.test.mjs` -- expected: exit 0 (config z `allowLocked`).
- `tools/run-all-check-selftests.ps1` nie osobno: biegnie w bramce.
- `git status --short` po testach -- expected: tylko pliki tego ticketu; nic w `web/page/drivers/netflix/fixtures/`, brak katalogów w `%LOCALAPPDATA%\MediaStation\live-runs` z tego builda.
- `tools/run-gates.ps1` w tle, limit ≥ 45 min, gdy mutex `Local\MediaStation.Gate` wolny albo wolny w ok. 1 h; obok bramki żaden test -- expected: `GATE PASS`, `MAP ... gap=0`, krok `selftests` poniżej 1500 s (czas zapisany), wiersze `live-run [5.1]` i `[7]` PASS. Bramka biegnie `dotnet test --filter "Category!=Desktop"` i `check-checks-module.ps1 -NoDesktop`.

**Live (not-applicable: live checks off):** każda pozycja to `not-applicable`, powód `live checks off`.
- `tools/live-run.ps1 -Trigger probe` przy `live_run = true` na ALDER z zalogowanym profilem: bieg po bezczynności, lock, build, pozycja `drift-probe` `pass`, `LIVE-RUN green`, kod 0, `foreground.lock` usunięty po biegu. — not-applicable, live checks off
- Drugi `-Trigger probe` tej samej nocy (okno ustawione po 7.9): `could-not-run busy`, Edge nie startuje. — not-applicable, live checks off
- Ekran po wylogowaniu na prawdziwym Netflixie daje `could-not-run no-session` (ścieżka strony zgodna z regułą DW-NEW-7.7-1). — not-applicable, live checks off
- Zablokowana sesja przy `allowLocked = true`: sonda biegnie i daje zrzut. — not-applicable, live checks off

## Auto Run Result

Status: ready-for-dev

Etap plan (`bmad-build-auto`, route `full`, `Halt after planning.`), ran on ALDER (board `B760 Pro RS/D4`), baza `7f0d33c6c630e3d23047ae56b00d7e8410e866b9`. Plan spełnia standard READY FOR DEVELOPMENT; kod nie jest zmieniony. Decyzje (auto) planu są w `## Design Notes`.
