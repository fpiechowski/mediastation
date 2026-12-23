---
title: 'Pomiar ekranów (R11): pozycja trigger measure, strona urządzeń tylko dla pomiaru, jeden bieg i test zablokowanej sesji'
type: feature
ticket: '9'
created: '2026-12-23'
status: built
baseline_revision: 'd7e7a1603edfdef07b858f25b88861a092d6446b'
route: full
route_source: pinned
risk: high
review: thorough
review_source: pinned
lenses_ran:
  - blind-hunter
  - edge-case-hunter
  - verification-gap
  - intent-alignment
review_loop_iteration: 0
followup_review_recommended: false
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
warnings: []
deferred:
  - summary: >-
      DW-NEW-7.9-1: the seed of the devices path and markers, and the occupiesScreen rule, are not checked on the real Netflix devices page (the tests use a fake page written with the same marker words).
    evidence: |-
      No live access in the build. A wrong seed gives error devices-page-unknown, left-allowed-paths or occupiesScreen unknown, and the run is spent (measure.done). What would settle it: the first measurement of the user, and unexpected-devices.html in the dump folder.
    location: >-
      tools/drift-probe.config.json, tools/drift-probe-capture.mjs (devicesFacts, occupiesScreen)
    severity: medium (unverified)
  - summary: >-
      The user steps of the measurement (the command -Trigger measure -AllowLocked, how to read the evidence, deleting measure.done for a repeat, which config keys to change after unexpected-devices.html) are in the .SYNOPSIS of tools/live-run.ps1 and in DW-NEW-7.9-1 only, not in AGENTS.md or in the live-run reference of fp-lead-core.
    evidence: |-
      The fix edits agent-context files (AGENTS.md, the fp-lead-core references), which this ticket must not change. The Process Lead owns them.
    location: >-
      AGENTS.md, .agents/skills/fp-lead-core/references/live-run.md
    severity: low
---

<intent-contract>

## Intent

**Traces:** R11, R4

**Problem:** `tools/live-run.ps1 -Trigger measure` jest dziś przyjmowany i biegnie jak bieg epiki (planuje całą mapę pokrycia, L5 i checki; `allowLocked` nie jest czytany). Jednorazowego pomiaru ekranów z AD-23 (przeglądanie jak sonda, odczyt strony urządzeń konta, jeden bieg, test zablokowanej sesji) nie ma, więc Done when 1 epiki nie ma kodu.

**Approach:** Przy `-Trigger measure` plan biegu to jedno wywołanie rodzaju `measure` (pozycja `measure`, `mapStatus: measure`), które idzie tą samą drogą co sonda 7.7 (bezczynność, lock, build drzewa, nasłuch wejścia) i woła jedno narzędzie: `drift-probe-capture.mjs --measure`. Przechwycenie w trybie pomiaru dodaje krok strony urządzeń (ścieżka i znaczniki z `tools/drift-probe.config.json`) tylko do planu pomiaru i zwraca same liczby; skrypt biegu pilnuje znacznika `measure.done` i przełącznika `-AllowLocked` (tylko człowiek).

## Boundaries & Constraints

**Always:**
- R4, AD-21: kolejność biegu 7.7 zostaje: odmowa `live-run-off`/`worktree` → (tylko `measure`: znacznik) → bezczynność → lock → build drzewa → pozycja → zwolnienie w `finally` → raport. Pozycja nie pisze i nie usuwa locka; dziecko dostaje `MS_FOREGROUND_LOCK_OWNER` z dziedziczenia i idzie przez `Invoke-LiveRunProcess` (katalog roboczy = drzewo biegu, limit wywołania, bez `GIT_*`).
- R11, AD-23 „Pomiar ekranów”: ścieżka strony urządzeń jest w `allowedPaths` klienta `account-read` tylko w planie pomiaru. Plan sondy (`loadProbePlan`, bieg bez `--measure`) jej nie ma. Strona urządzeń jest czytana tylko przez `DOM.getDocument` i `DOM.getOuterHTML` (lista `ACCOUNT_READ_COMMANDS`, wpis 2): bez `Runtime.*`, bez `Input.*`, bez nowej karty.
- R11: `evidence` pozycji i JSON narzędzia mają tylko liczby i słowa z zamkniętej listy (`yes`/`no`/`unknown`, `true`/`false`): bez nazw urządzeń, profili, konta i tytułów. Ścieżki jak w 7.7: względem `%LOCALAPPDATA%` (`Format-LiveRunProbePath`, `Protect-LiveRunProbeText`).
- R11: `occupiesScreen` daje `no` tylko z dowodem (reguła w Design Notes); brak dowodu daje `unknown`.
- R4, decyzja użytkownika z 2026-11-28: po biegu `measure` z wynikiem pozycji innym niż `could-not-run` skrypt zapisuje `<ReportRoot>\measure.done` (`%LOCALAPPDATA%\MediaStation\live-runs\measure.done`) z `runId` i datą. Żaden kod nie usuwa ani nie nadpisuje tego pliku. Bieg `measure` przy istniejącym znaczniku kończy się `could-not-run busy`, zanim zacznie się sprawdzenie bezczynności: bez locka, bez buildu, bez dziecka.
- AD-21 (`QUNS_NOT_PRESENT`): `allowLocked` dla pomiaru pochodzi tylko z przełącznika wywołania `-AllowLocked`, nigdy z configu. Działa tylko na sygnał `notification:locked` (reguła `Invoke-LiveRunIdleDecision -AllowLocked` z 7.7). `-AllowLocked` z innym wyzwalaczem niż `measure` jest błędem wywołania (kod 2, nic nie startuje).
- Zachowanie `-Trigger probe`, `epic` i `backlog` zostaje bez zmian (self-test 7.7 i `-ProbeAssessCases` zielone).
- Każdy nowy przypadek ma przypadek ujemny (wspólny `verify` epiki). Nowy kod PowerShell biegnie w Windows PowerShell 5.1 i w pwsh 7.

**Never:**
- Ustawienie `live_run`, rejestracja zadania, żywy check, Edge z oknem, konto Netflix, odczyt profilu Netflixa, prawdziwy bieg `tools/live-run.ps1` bez przełącznika testu, testy `Category=Desktop`, `tools/check-checks-module.ps1` bez `-NoDesktop`.
- Usunięcie znacznika `measure.done` przez agenta albo przez kod; ustawienie `allowLocked = true` w configu (krok użytkownika po pomiarze).
- Zmiana plików 7.8 (`tools/register-drift-probe-task.ps1`, `tools/check-checks-module.ps1`, `tools/run-all-check-selftests.ps1`); potrzeba zmiany w nich idzie pod Open i do wpisu DW.
- Zmiana `tools/cdp.mjs`, `tools/drift-probe-screens.mjs`, `tools/drift-probe-assess.mjs`, `tools/drift-probe-summary.mjs`, `tools/netflix-probe-common.mjs`, `tools/coverage-map.json`, `tools/MediaStation.Checks.psm1`, `_bmad/custom/fp-lead-core.toml`, architektury (AD-21, AD-22, AD-23: Winston przez Initiative Leada, Open w handoffie).
- Wynik pomiaru i okno godzin w Notes epiki albo w AD-23 (krok użytkownika i Winstona); zbieranie odroczeń epiki i stan wpisów DW (7.10); toast po biegu (DW-554).
- Nowy powód linii `STEP` w `$script:StepReasons`; nowy przełącznik testu poza listą w Tasks.

## I/O & Edge-Case Matrix

Seam `ProbeRunner` 7.7 (`param([string]$Tool, [string[]]$Arguments)` → `{ Lines; ExitCode; TimedOut; Stopped; Error }`) służy też pomiarowi. „Blok pomiaru” = pole `measure` JSON przechwycenia (Design Notes). „Fałszywa strona urządzeń” = HTML na fałszywym serwerze CDP testu Node z dwoma wierszami urządzeń i nazwami urządzeń w tekście.

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| R11-M1 | Zdrowy pomiar | brak znacznika; capture `captured`, blok: `devicesKnown:true`, `devices:2`, `activeDevices:1`, `currentRows:1`, `occupiesScreen:'yes'`, `billboardVideo:true`, `domOk:true` | kod 0, `LIVE-RUN green`; `report.json`: `trigger: measure`, `scope: null`, jedna pozycja `measure`, `mapStatus` `measure`, `pass`, `evidence` od `pass:` z `devices 2`, `activeDevices 1`, `occupiesScreen yes`, `billboardVideo yes`, `capturedWhileLocked false`, `screenshotOrDomOk true`, `allowLockedAdvice not-measured`, ścieżka `%LOCALAPPDATA%\...\raw`; jedno wywołanie seamu: `capture --measure` (bez `tonight`, bez `assess`); `measure.done` istnieje z `runId` biegu | ujemny: blok z polem tekstowym (`"name":"Jan TV"`) i `devices:"2"` (tekst) daje `fail error` i `report.json` bez `Jan TV` |
| R11-M2 | Strona urządzeń nieznana | capture `error`, `reason` `devices-page-unknown`, blok `devicesKnown:false`, `occupiesScreen:'unknown'` | kod 1; `fail`, powód `error`, `evidence` od `error: devices page unknown (strona urządzeń nieznana)` z `occupiesScreen unknown`; znacznik zapisany | — |
| R11-M3 | Limit konta | capture `could-not-run` `limit` | kod 2; `could-not-run limit`; brak `measure.done` | ujemny: M1 zapisuje znacznik |
| R11-M4 | Błąd narzędzia | capture `error` `left-allowed-paths` z `detail` `...: /watch/<id>`; osobno wyjście bez JSON | kod 1; `fail error`; znacznik zapisany (wynik inny niż `could-not-run`) | strona po wylogowaniu (`detail` `...: /login`) daje `could-not-run no-session` jak w 7.7, bez znacznika |
| R4-M5 | Drugi bieg | `measure.done` z `runId` X i datą D | kod 2, `LIVE-RUN could-not-run`; pozycja `could-not-run busy`, `evidence` z X, D i tekstem, że powtórzenie to decyzja użytkownika (usunięcie znacznika); linia stdout `MEASURE done-already ...` przed `LIVE-RUN`; seam nie wywołany, brak decyzji bezczynności, brak locka; plik znacznika bajt w bajt ten sam | `-BreakRule measure-done` (kod usuwa znacznik na starcie biegu `measure`) czerwieni ten przypadek |
| R4-M6 | Znacznik nieczytelny | `measure.done` z tekstem, który nie jest JSON | jak M5: `could-not-run busy`, `evidence` mówi `unreadable`; plik bez zmiany | — |
| R4-M7 | Zablokowana sesja | decyzje z `NotificationState 1`; bez `-AllowLocked`, potem z `-AllowLocked`, potem z `-AllowLocked` i drugim sygnałem (`DisplayRequired`) | bez: `could-not-run locked`, seam nie wywołany, brak znacznika; z: pozycja biegnie, `evidence` `capturedWhileLocked true` i `allowLockedAdvice set-true` (blok `domOk:true`) albo `keep-false` (`domOk:false`); z drugim sygnałem: `could-not-run busy`, seam nie wywołany | z `-AllowLocked` przy `NotificationState 5`: `capturedWhileLocked false`, `allowLockedAdvice not-measured` |
| R4-M8 | Config nie daje `allowLocked` pomiarowi | start z commitem, w którym config ma `"allowLocked": true`; `-Trigger measure` bez przełącznika; decyzja zablokowana | `could-not-run locked`, seam nie wywołany | ujemny: ten sam start z przełącznikiem biegnie |
| R4-M9 | Przełącznik przy innym wyzwalaczu | start z `-AllowLocked` i `-Trigger probe`; osobno `-Trigger epic` | komunikat `live-run: -AllowLocked is only for -Trigger measure` na stderr, ostatnia linia `LIVE-RUN could-not-run none`, kod 2; brak katalogu biegu, brak buildu, brak locka | — |
| R4-M10 | Powrót człowieka | realne wejście w trakcie wywołania `measure` | `could-not-run user-returned`; brak znacznika | — |
| R4-M11 | Odmowa startu | `live_run = false`, `-Trigger measure` | `REFUSED live-run-off`, `LIVE-RUN could-not-run none`, kod 2; brak dziecka, brak znacznika | — |
| R4-M12 | Prawdziwy runner | start bez seamu `ProbeRunner`; fałszywe `tools/drift-probe-capture.mjs` w commicie testowym wypisuje swoje argumenty i `MS_FOREGROUND_LOCK_OWNER` | narzędzie dostaje dokładnie `--measure`, widzi właściciela locka = PID skryptu; pozycja `pass`; lock usunięty po biegu | — |
| R11-N1 | Plan pomiaru a plan sondy | `buildMeasurePlan(loadProbePlan(), config)` i `loadProbePlan()` | plan pomiaru: krok `devices` (ścieżka z configu, plik `devices.html`) zaraz po kroku `browse`, ścieżka w `allowedPaths`; plan sondy: brak kroku i brak ścieżki | bieg `main([])` na fałszywym serwerze nie nawiguje na ścieżkę urządzeń |
| R11-N2 | Odczyt strony urządzeń | `main(['--measure'])` na fałszywym serwerze CDP, fałszywa strona urządzeń | `captured`; każda metoda CDP z `ACCOUNT_READ_COMMANDS`, żadna `Runtime.*`; jedna nawigacja na ścieżkę urządzeń; blok z liczbami; wyjście JSON bez nazw urządzeń z fałszywej strony | strona urządzeń z `limit` daje `could-not-run limit` (`stop-devices.html`) |
| R11-N3 | `occupiesScreen` | wiersze urządzeń z/bez znacznika `current` i `active` | `yes`: wiersz `current` z `active`; `no`: jeden wiersz `current` bez `active`, a inny wiersz ma `active`; `unknown`: brak wiersza `current`, dwa wiersze `current`, strona nieznana | ujemny: wiersz `current` bez `active` i żaden wiersz z `active` daje `unknown`, nie `no` |
| R11-N4 | Nieznana strona urządzeń | strona bez znacznika wiersza (np. strona konta bez listy) | `error devices-page-unknown`, `unexpected-devices.html` zapisany, pozostałe ekrany przechwycone (`domOk:true`) | — |
| R11-N5 | Zwiastun billboardu | `browse` z `<video` w treści; bez; `<video` tylko w komentarzu albo `script` | `billboardVideo` `true`; `false`; `false` | — |
| R11-N6 | Zły config pomiaru | brak `devicesPath`; ścieżka z `*`; `/watch`; bez `/`; znacznik pusty albo z cudzysłowem | `error bad-config`, Edge nie otwarty | config z repo przechodzi walidację |
| R11-N7 | CLI | `--measure` poza skryptem biegu (`spawnSync`); `--measure --foo` | kod 2 `not-under-runner` (argument przyjęty); kod 1 `bad-arguments` | — |

</intent-contract>

## Code Map

Funkcje epik 6 i 7.7, których pozycja `measure` używa (nazwy i linie z bazy `d7e7a160`):
- 6.8 `tools/live-run/report.ps1`: `Invoke-LiveRunPipeline` (`:237-592`; seam `-ProbeRunner` wymagany przy `probe` `:287`; katalog biegu `:298-304`; zdarzenie `start` `:306`, retencja `:308`; plan `:311`; `$allowLockedHere` `:328`; pętla `:343`, `$isL5` po przedrostku `l5-` `:347`; cztery decyzje bezczynności `:356`, `:398`, `:411`, `:439`; gałąź `probe` `:474-481`; zdarzenie wywołania `:505-507`; ocena `probe` `:558-561`; werdykt, raport, linia `LIVE-RUN` `:572-580`; wyjątek → `LIVE-RUN could-not-run none` `:583-591`), `Test-LiveRunTriggerScope` (`:76-87`, przyjmuje już `measure` bez zakresu), `New-LiveRunReport` (`:89-120`), `Get-LiveRunExitCode` (`:57`), `Write-LiveRunReport` (`:228`).
- 6.11 `tools/live-run/idle.ps1`: `Invoke-LiveRunIdleDecision -AllowLocked` (`:124-181`, reguła `:164-174`, `Data.allowLocked` `:176`); `New-LiveRunIdleEventData` (`:102-122`, `notificationState` surowy, 1 = blokada). Bez zmian.
- 6.12 `tools/live-run/lock.ps1`: `Invoke-LiveRunLockAcquire`, `Invoke-LiveRunLockRelease`. Bez zmian.
- 6.17 `tools/live-run/start.ps1`: `Invoke-LiveRunStart` (`:426-484`; sprawdzenie pary `:437`; odmowa `:438-442`; seamy `:453`; gałąź `probe` `:465-469` czyta `allowLocked` z configu SHA i daje domyślny `New-LiveRunProbeRunner`; wywołanie potoku `:474`), `Get-LiveRunRealPaths` (`:125-130`, `ReportRoot = <LOCALAPPDATA>\MediaStation\live-runs`), `Invoke-LiveRunProcess`, `New-LiveRunPeekStop`.
- 7.7 `tools/live-run/probe.ps1`: `New-LiveRunProbePlan` (`:47-56`), `ConvertFrom-LiveRunProbeOutput` (`:58-76`), `Format-LiveRunProbePath` (`:78-98`), `Protect-LiveRunProbeText` (`:100-114`), `New-LiveRunProbeOutcome` (`:116-130`), `Get-LiveRunProbeField` (`:132`), `Get-LiveRunProbeProcessText` (`:141`), `Get-LiveRunProbeCaptureOutcome` (`:173-209`; powody `could-not-run` `$script:LiveRunProbeCaptureReasons` `:23`; strona po wylogowaniu `:198-203`), `Get-LiveRunProbeItemResult` (`:286-311`, stała `drift-probe`/`probe`), `Invoke-LiveRunProbeCall` (`:313-323`), `New-LiveRunProbeRunner` (`:325-333`), `$script:LiveRunProbeTools` (`:26`).

Pozostałe miejsca:
- `tools/live-run.ps1` -- parametry `:168-186` (brak `-AllowLocked`; `-BreakRule` ValidateSet `:174`); ładowanie części `:189-199`; nagłówek `:79-136` (`:92-93` lista reguł `-BreakRule`, `:118` „prawdziwy bieg: epic, backlog, probe”, `.PARAMETER Trigger`); ścieżka prawdziwa `:5032-5047` (sprawdzenie wyzwalacza `:5035`, `Invoke-LiveRunStart` `:5040`); przełączniki testu `:4943-4999`; `Invoke-LiveRunSelfTest` `:4919-4941`; `Invoke-BreakRuleCases` `:4867-4917` (mapy `$expected` i `$groupOf`); `Add-IdleCase` `:1650`; `Invoke-FakePipeline` `:1659-1729` (ma `-Trigger`, `-Scope`, `-ProbeRunner`, `-AllowLocked`); `New-LiveRunFakeSeams` `:289-453` (`decisions=@(@{NotificationState=1})`, `afterBuild`, `Contexts`); pomocnicy sondy `New-FakeProbeProcess` `:4246`, `New-FakeProbeRunner` `:4255` (`$script:FakeProbeCalls`), `Invoke-ProbeRun` `:4293`, `Get-ProbeItemProblems` `:4301` (sprawdza `trigger -ceq 'probe'`); start: `New-LiveRunTestRepo` `:3252` (`-ProbeConfigJson`, fałszywe narzędzia `.mjs`), `New-StartFixture` `:3324`, `New-StartSeams` `:3334`, `Invoke-StartRun` `:3342`, `Get-StartNothingProblems` `:3399`, `Get-RefusalProblems` `:3411`; przypadek `probe-config-allow-locked-needs-json-true` `:4403-4414` (sprawdza `"allowLocked"\s*:\s*false` w configu repo); retencja `pipeline-retention` `:1237-1292` (lista `$stays` `:1271`).
- `tools/live-run.ps1:1448-1477` -- `pipeline-late-failure-writes-an-error-event` biegnie z `-Trigger 'measure'` (`:1462`) i opiera się na tym, że `measure` planuje mapę: przenieść na `-Trigger 'epic' -Scope 'epic-fake'` bez zmiany asercji.
- `tools/drift-probe-capture.mjs` -- CLI tylko `--manual` (`main` `:358-384`, `:362`); `capture` (`:255-326`, `finish` `:258-267`, `open` z `allowedPaths: plan.allowedPaths` `:298`); `runSteps` (`:199-249`; `readHtml` `:184-192`; `stepVerdict` `:122-130` dałby stronie konta `unexpected-page`, więc krok `devices` ma własną ocenę; zapis pliku `:242-243`; `browseHtml` `:246`); `checkPlan` (`:90-107`, przepuszcza `/accountaccess`); `captureOrder` (`:110-112`); `blank` (`:350-352`); importy `:23-29` (lista z `netflix-probe-common.mjs` zamrożona testem).
- `tools/drift-probe-capture.d.mts` -- typy modułu (`CaptureResult`, `CaptureOptions`, `MainDeps`); zmienia się razem z modułem.
- `tools/drift-probe-capture.test.mjs` -- `node:test`; fałszywy serwer CDP `startServer` `:89-159` (`state.htmlFor(url, readIndex)`, `methods()`, `navigations()`), `fakeLauncher` `:162-180`, `withRun`/`go` `:183-203`; sprawdzenie metod `:230-236`; strażnik źródła `:712-748` (`FORBIDDEN` z `Runtime.`, `spawn(`, `fetch(`; lista importów z `netflix-probe-common.mjs`).
- `tools/drift-probe-screens.mjs` -- `loadProbePlan` (`:106`), `buildProbePlan` (`:75-103`, `allowedPaths` sondy `['/browse','/ProfilesGate','/search','/title/*']`, test `screens.test.mjs:34-41`), `classifyPage` (`:205-227`), `INERT` (`:62`, nieeksportowany). Tylko czytać.
- `tools/cdp.mjs` -- `ACCOUNT_READ_COMMANDS` (`:55`), `accountReadAllows` (`:77-87`: ścieżka dokładna albo przedrostek `/*`; `/pl/accountaccess` to naruszenie). Tylko czytać.
- `tools/drift-probe.config.json` -- dziś `{ "windowStart": "", "windowEnd": "", "nights": 7, "allowLocked": false }`; czytają go `drift-probe-summary.mjs` (`loadConfig` `:353-362`, nieznany klucz ignorowany, test `:410-414`) i `Read-LiveRunProbeConfig` (`probe.ps1:28-45`, tylko `allowLocked`). Nowe klucze nie łamią żadnego czytelnika.

## Tasks & Acceptance

**Execution:**
- [x] `tools/drift-probe-capture.mjs` -- tryb pomiaru: `--measure` w `main` (obok `--manual`; inny argument dalej `bad-arguments`); `readMeasureConfig` (seam `config` w `deps`, domyślnie `drift-probe.config.json` obok modułu, czyli z drzewa biegu) i `checkMeasureConfig` → `error bad-config` przed otwarciem Edge; `buildMeasurePlan(plan, config)`; w `runSteps` krok `devices` z oceną `devicesVerdict` i `devicesFacts`; `occupiesScreen(facts)`; `billboardVideo` z HTML kroku `browse`; blok `measure` w wyniku tylko przy `--measure`; nagłówek pliku (tryb, blok, powód `devices-page-unknown`, `bad-config`) -- reguły w Design Notes.
- [x] `tools/drift-probe-capture.d.mts` -- typy: `MeasureConfig`, `DevicesFacts`, `MeasureBlock`, `CaptureResult.measure?`, `MainDeps.config?`, eksporty nowych funkcji.
- [x] `tools/drift-probe-capture.test.mjs` -- przypadki R11-N1…R11-N7 na fałszywym serwerze CDP (fałszywa strona urządzeń z nazwami urządzeń w tekście); strażnik źródła bez zmian list.
- [x] `tools/drift-probe.config.json` -- klucze `devicesPath` (`"/accountaccess"`) i `devicesMarkers` (`{ "item": "device-item", "current": "current-device", "active": "device-streaming" }`) po `allowLocked`; jedna linia, UTF-8 bez BOM, `\n`. Wartości to seed do potwierdzenia przy pierwszym pomiarze użytkownika (DW-NEW-7.9-1).
- [x] `tools/live-run/measure.ps1` -- nowa część (nagłówek jak inne części): `Get-LiveRunMeasureMarker -ReportRoot`, `Write-LiveRunMeasureMarker -ReportRoot -RunId -Date -Result` (tylko `CreateNew`), `Get-LiveRunMeasureOutcome -Process -CapturedWhileLocked`, `Invoke-LiveRunMeasure -Run -CapturedWhileLocked`, `Get-LiveRunMeasureDoneOutcome -Marker -ReportRoot`; reguła `-BreakRule measure-done` (Design Notes).
- [x] `tools/live-run/probe.ps1` -- `New-LiveRunProbePlan` i `Get-LiveRunProbeItemResult` z parametrami `-Id`/`-Kind`/`-MapStatus` (domyślnie `drift-probe`/`probe`), bez zmiany wyniku dla sondy.
- [x] `tools/live-run/report.ps1` -- `Invoke-LiveRunPipeline`: `ProbeRunner` wymagany też przy `measure`; plan `measure` (jedno wywołanie, mapa nie planowana); znacznik przed pierwszą decyzją bezczynności (gałąź „done”: pozycja `could-not-run busy`, linia `MEASURE done-already`, raport, bez pętli); `$allowLockedHere` dla `probe` i `measure`; `capturedWhileLocked` z ostatniej decyzji przed wywołaniem; gałąź wywołania `measure`; ocena jednej pozycji `measure`; zapis znacznika po zapisie raportu, gdy wynik pozycji nie jest `could-not-run` (linia `MEASURE marker ...`); komentarz nagłówka funkcji.
- [x] `tools/live-run/start.ps1` -- `Invoke-LiveRunStart -AllowLocked`: przy innym wyzwalaczu niż `measure` błąd wywołania (`live-run: -AllowLocked is only for -Trigger measure`, kod 2, nic nie startuje, sprawdzenie obok `:437`); przy `measure` `allowLocked` = przełącznik (config nie czytany dla `allowLocked`) i domyślny `New-LiveRunProbeRunner` jak przy `probe`; komentarz nagłówka.
- [x] `tools/live-run.ps1` -- parametr `[switch]$AllowLocked` (ścieżka prawdziwa → `Invoke-LiveRunStart -AllowLocked`); ładowanie `live-run\measure.ps1`; `measure-done` w ValidateSet `-BreakRule`, w nagłówku `:92-93` i w mapach `Invoke-BreakRuleCases` (`measure-done` → `measure-second-run-is-busy-and-keeps-the-marker`, grupa `Invoke-MeasureCases`); `-TestPipeline -Trigger measure` bez `-ProbeRunner` → komunikat jak przy `probe`; przypadek `:1462` na `epic`; `pipeline-retention`: `measure.done` w katalogu raportów zostaje; nowe grupy `Invoke-MeasureCases` (bez parametrów, własny katalog tymczasowy w `try/finally`; R11-M1…M7, M10, w procesie) i `Invoke-MeasureStartCases -Temp` (R4-M8, M9, M11, M12; start z repo testowym) wołane w `Invoke-LiveRunSelfTest` po `Invoke-ProbeCases`; przypadek seedu configu (`devicesPath` `/accountaccess`, trzy znaczniki niepuste, `allowLocked` `false`); nagłówek (`.PARAMETER Trigger`: `measure` w prawdziwym biegu, `.PARAMETER AllowLocked`, `-TestPipeline -Trigger measure`).
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- nowy wpis `### DW-NEW-7.9-1: seed ścieżki i znaczników strony urządzeń oraz reguła occupiesScreen niesprawdzone na żywym Netflixie` (medium (unverified); location `tools/drift-probe.config.json`, `tools/drift-probe-capture.mjs` (`devicesFacts`, `occupiesScreen`); evidence: seed bez żywego dostępu, `/pl/accountaccess` daje `left-allowed-paths`, strona urządzeń czytana po wyjściu z `/browse`, więc zwiastun już nie gra; reason: zły seed daje `error devices-page-unknown` albo `unknown` i zużywa jedyny bieg; owner: krok użytkownika po pierwszym pomiarze, potem ticket naprawczy albo 7.10; status open). Ten sam placeholder w `deferred` planu.
- [x] ten plan -- `## Implementation Notes`: przykład `report.json` z R11-M1 i z R4-M5, czasy self-testu `live-run` w obu edycjach przed i po zmianie, lista decyzji (auto) dev.

**Acceptance Criteria:**
- R11: WHEN `tools/live-run.ps1` runs `-Trigger measure` on fake children and a fake devices page, the `report.json` shall have `trigger: measure`, `scope: null` and exactly one item, `measure` with `mapStatus: measure`, whose `evidence` holds the device count, `occupiesScreen` and `capturedWhileLocked` and no device, profile, account or title name.
- R11: The measure plan shall contain the devices path in its steps and in `allowedPaths`, and the probe plan shall contain it in neither.
- R11: WHILE the capture runs with `--measure`, every CDP method it sends shall be in `ACCOUNT_READ_COMMANDS`, and the devices page shall be read only through `DOM.getDocument` and `DOM.getOuterHTML`.
- R11: IF the devices page has no device row, THEN the capture shall give `error` with the reason `devices-page-unknown`, and the item shall be `fail` with the reason `error` and `evidence` that starts with `error: devices page unknown`.
- R11: `occupiesScreen` shall be `yes`, `no` or `unknown` by the rule in Design Notes, and a page with no proof that the session does not hold a screen shall give `unknown`, never `no`.
- R4: WHEN a `measure` run ends with an item result other than `could-not-run`, the script shall write `measure.done` in the report folder with the `runId` and the date; WHEN it ends `could-not-run`, it shall write no marker.
- R4: WHILE `measure.done` exists, a `-Trigger measure` run shall end with the item `could-not-run busy`, exit code 2 and a line that says a repeat is the user's decision, with no idle decision, no lock, no build and no child, and the marker file shall stay unchanged.
- R4: IF the idle decision has `notification` = 1 and the run has no `-AllowLocked`, THEN the `measure` run shall end `could-not-run locked`; WHEN the run has `-AllowLocked`, it shall go on and the `evidence` shall have `capturedWhileLocked true`.
- R4: IF `-AllowLocked` is given with a trigger other than `measure`, THEN the script shall give exit code 2 and start nothing; the `allowLocked` key of the config shall have no effect on a `measure` run.
- R4: IF `live_run` is not `true`, THEN a start with `-Trigger measure` shall print `REFUSED live-run-off` and `LIVE-RUN could-not-run none`, give code 2, start no child and write no marker.
- `tools/live-run.ps1 -SelfTest` shall end with `SELFTEST PASS` in Windows PowerShell 5.1 and in pwsh 7, with the case `break-rule-measure-done-is-red` among them; `node --test tools/drift-probe-capture.test.mjs` shall pass.
- Wspólny `verify` epiki: WHEN the gate runs on the branch, it shall end with `GATE PASS` and `MAP ... gap=<n>` with no higher `gap`; the new Node tests shall run in the `selftests` step; `git status` after the tests shall show only the files of this ticket; no file from the account or a user path shall be in the repo.

## Implementation Notes

Dev stage ran on ALDER (`COMPUTERNAME` ALDER, board `B760 Pro RS/D4`), base `d7e7a1603edfdef07b858f25b88861a092d6446b`. Commits: `0cd1f797` (Node part), `222bb860` (PowerShell part, DW entry), `4a63f377` (review patches, triage log), and the commit of the finalization.

**report.json, R11-M1 (healthy measurement; the shape of the fields of AD-22, one item):**
```json
{ "schemaVersion": 1, "runId": "20261223T020000Z-a1b2c3", "trigger": "measure", "scope": null,
  "machine": { "computerName": "ALDER", "board": "B760 Pro RS/D4", "model": "..." }, "sha": "<40 hex>",
  "startedAt": "2026-12-23T02:00:00.000Z", "endedAt": "2026-12-23T02:03:10.000Z", "verdict": "green",
  "items": [ { "id": "measure", "mapStatus": "measure", "result": "pass", "reason": null,
    "evidence": "pass: devices 2; activeDevices 1; occupiesScreen yes; billboardVideo yes; capturedWhileLocked false; screenshotOrDomOk true; allowLockedAdvice not-measured; dump %LOCALAPPDATA%\\MediaStation\\drift-probe\\20261223T020000Z\\raw" } ] }
```
**report.json, R4-M5 (second run, `measure.done` of run `20261201T020000Z-abc123`; exit 2, the stdout line `MEASURE done-already run 20261201T020000Z-abc123 2026-12-01T02:00:00.000Z: a repeat is the user's decision (delete the marker)` comes before `LIVE-RUN could-not-run <path>`):**
```json
{ "trigger": "measure", "scope": null, "verdict": "could-not-run",
  "items": [ { "id": "measure", "mapStatus": "measure", "result": "could-not-run", "reason": "busy",
    "evidence": "could-not-run: the measurement ran already (run 20261201T020000Z-abc123, 2026-12-01T02:00:00.000Z); a repeat is the user's decision: delete %LOCALAPPDATA%\\MediaStation\\live-runs\\measure.done" } ] }
```
(The cases check these fields and the evidence prefixes; the two blocks are written from the cases `measure-healthy-run-is-pass-and-writes-the-marker` and `measure-second-run-is-busy-and-keeps-the-marker`, with the stable fields only.)

**Time of `tools/live-run.ps1 -SelfTest` (ALDER, seconds):**

| Edition | Before (base `d7e7a160`, copy of `tools/`) | After (`4a63f377`) | Growth |
|---|---|---|---|
| pwsh 7 | 167 (263 cases) | 193 (283 cases; 174 s in an earlier clean run of 282 cases) | +26 (+7) |
| Windows PowerShell 5.1 | 181 | 187 (180 s in the earlier clean run) | +6 (-1) |

The `before` runs used `git archive d7e7a160 tools` in a temp folder outside the repo, so 3 cases that need files outside `tools/` were red there (`start-build-steps-and-real-paths`, `l5-dotnet-real-command-runs-under-mtp`, `probe-assess-arguments-reach-the-real-tool`); the time is still comparable. The last `after` run overlapped with the end of a gate of another worktree. The growth is under 60 s in both editions, so there is no DW entry for the time of the `selftests` step (limit 1500 s).

**Decisions (2026-12-23 (auto), dev, ticket 7.9):**
- The date of `measure.done` is read from the raw text of the file: `ConvertFrom-Json` of PowerShell 7 turns an ISO date string into a `DateTime`, and Windows PowerShell 5.1 keeps the string. The same rule is in the test helper.
- In `Invoke-LiveRunStart` the local variable that carries the value for the pipeline is `$probeAllowLocked`: PowerShell names ignore case, so `$allowLocked` was the parameter `-AllowLocked` and a first assignment of `$false` wiped the switch (found by the case `measure-start-config-does-not-give-allow-locked`).
- `tools/live-run/measure.ps1` is ASCII only: the Polish words of the evidence are built with `[char]0x0105` and `[char]0x0144`, so the file has no encoding trap in Windows PowerShell 5.1.
- `Invoke-MeasureCases` runs outside the block of `$BreakRule -eq ''` of `Invoke-LiveRunSelfTest` (review): then `-SelfTest -BreakRule measure-done` on the command line ends red (exit 1, 3 `CASE FAIL` lines).
- The fixture `New-LiveRunTestRepo -MeasureCapture` puts a fake `tools/drift-probe-capture.mjs` in the test commit; it prints its arguments and `MS_FOREGROUND_LOCK_OWNER` (R4-M12) and a healthy measure answer.
- The device row window of `devicesFacts` has no length limit and the three markers of the config must differ (review patches; Design Notes updated).
- The seed in `tools/drift-probe.config.json` stays as the plan gave it; the window hours stay empty and `allowLocked` stays false (user step).
- The full gate `tools/run-gates.ps1` was not run in this stage (the brief leaves it to the Epic Lead at the merge); the targeted commands of `## Verification` ran instead.

## Plan Change Log

## Review Triage Log

### 2026-12-23 — Review pass
- verdicts: 28 findings — high 0, medium 2, low 22, false 3, maybe-false 1
- lenses: blind-hunter (15), edge-case-hunter (9), verification-gap (1), intent-alignment (3 rows: its report is descriptive; each divergence it names is one row)
- findings:
  - `[low]` `[reject]` blind: an error result (bad-config, tool crash, no JSON) writes measure.done and spends the one run — the acceptance criterion and the user's decision of 2026-11-28 say "a result other than could-not-run"; R4-M4 pins "no JSON, marker written"; the user deletes the marker (the evidence says how). Named under Open for Sofia/Winston.
  - `[false]` `[reject]` blind: a pass with occupiesScreen unknown writes the marker — unknown is a measured outcome (R11-N3), not a failure; the criterion is on the result, not on the value.
  - `[low]` `[reject]` blind: tests pin devicesPath and allowLocked of the repo config — the plan's Tasks demand the seed case, and the 7.7 case probe-config-allow-locked-needs-json-true already pins allowLocked false; the user step that sets true changes that case in the same commit.
  - `[false]` `[reject]` blind: checkMeasureConfig accepts /pl/accountaccess against the DW text — the DW says the default path leaves the allowed paths when Netflix redirects to /pl/accountaccess; a config that names /pl/accountaccess puts that exact path in allowedPaths, so there is no contradiction.
  - `[low]` `[reject]` blind: no denylist of sign-out or account paths for devicesPath — the value is committed text of the user's repo, the check rejects /watch and wildcards, and a denylist adds a list that Netflix can outdate.
  - `[low]` `[reject]` blind: the last row window runs to the end of the page — a marker word must be a data-uia word of a tag; it needs the current and the active word in the footer. The cut part of the claim is the finding of the edge lens (patched).
  - `[low]` `[reject]` blind: the devices-page-unknown branch takes dumpDir with no check — the value reaches the evidence only through Format-LiveRunProbePath, and the tool is this repo's own.
  - `[low]` `[reject]` blind: Test-LiveRunMeasureBlock checks types, not consistency — the tool is this repo's own; an incoherent block needs a bug of the tool that its tests (R11-N2) cover.
  - `[low]` `[reject]` blind: counts.planned includes the devices step, captured never does — no reader of counts exists in tools/ (grep of live-run/*.ps1 and the assess and summary tools), and the plan names the devices step as separate from screens.
  - `[low]` `[reject]` blind: the built measure plan is not checked again in main — buildMeasurePlan only appends a path that checkMeasureConfig validated; R11-N1 runs checkPlan on the result.
  - `[low]` `[reject]` blind: devices.html keeps names unredacted in the dump — by design (Design Notes): the dump is outside the repo, has the retention of 7 folders like every 7.7 dump, and the user needs the page to confirm the seed.
  - `[low]` `[reject]` blind: domOk and screenshotOrDomOk overstate the measure — the names are those of the entry (AD-22 fields); Design Notes step 4 says that the DOM is the signal.
  - `[low]` `[reject]` blind: billboardVideo counts a hidden video — the rule is "a video element on /browse" (R11-N5); the page is read as text, so visibility is not known.
  - `[low]` `[reject]` blind: INERT, TAG and withoutInert are a copy of drift-probe-screens.mjs — that file is out of this ticket's list and INERT is not exported; the plan names the copy.
  - `[low]` `[defer]` blind: the user steps are not in AGENTS.md or the live-run reference — the fix edits agent-context files; deferred (low). The test file with no final newline is a patch (the newline is back).
  - `[medium]` `[patch]` edge: devicesFacts cuts a row at 20000 characters — a current row whose active marker lies after the cut gave a false `no`; fixed: the cut is gone (ROW_TEXT_MAX), the test R11-N3 has a 30000-character row that gives `yes`. The part about the end of the page is rejected as the blind row above.
  - `[low]` `[patch]` edge: item, current and active may be the same word — an item that equals active makes every row active; fixed: checkMeasureConfig needs three different words, R11-N6 has two negative configs.
  - `[low]` `[reject]` blind-same: marker written for errors before the devices page was read — `carried` from the first blind row (same claim, same location).
  - `[low]` `[reject]` edge: a kill between the capture and the marker write lets a second run start — the marker comes after the report by the Tasks and by the rule "result other than could-not-run" (the result is not known before); the CreateNew write keeps the file if two runs race. Named under Open.
  - `[low]` `[reject]` edge: an empty marker stays after a failed write — an unreadable marker is `busy` by R4-M6 (conservative), the failure goes to stderr and the event `error`.
  - `[low]` `[reject]` edge: captured with devicesKnown false is a pass — the tool answers `error devices-page-unknown` in that case; the same block-consistency claim as the blind row.
  - `[low]` `[patch]` edge: -SelfTest -BreakRule measure-done ended PASS — Invoke-MeasureCases sat inside the `BreakRule -eq ''` block; fixed: the call is outside it (the group needs no temp folder), and the command now ends exit 1 with 3 CASE FAIL lines of the group (run on ALDER).
  - `[low]` `[reject]` edge: free text of the tool can reach report.json — the evidence takes the text through Get-LiveRunProbeCaptureOutcome and Protect-LiveRunProbeText as in 7.7, and the Node detail strings are fixed texts (R11-N2 checks the output for the names of the fake page).
  - `[low]` `[reject]` edge: capturedWhileLocked is fixed before the call — AD-21 and the plan say it is the last idle decision before the call; the value is named so.
  - `[medium]` `[patch]` verification-gap: the command-line switch -AllowLocked reaches Invoke-LiveRunStart with no test — fixed: the case measure-start-child-passes-the-switch runs the script as a child (-TestStart): the switch gives `LIVE-RUN green` and a marker on a locked screen, no switch gives `could-not-run`, `-Trigger probe -AllowLocked` gives exit 2 and the message.
  - `[maybe-false]` `[defer]` intent-alignment: the fake devices page is written with the marker words that the code searches, so no test shows the real Netflix page — what would settle it is the first measurement of the user; already in the deferred list as DW-NEW-7.9-1 (medium, unverified).
  - `[false]` `[reject]` intent-alignment: the marker check comes after the SHA, the run folder and the retention — the plan's order is "start event and retention, then the marker, then the first idle decision"; no idle decision, lock, build or child happens (R4-M5).
  - `[low]` `[reject]` intent-alignment: "only a person gives -AllowLocked" is a convention, not code — the plan makes the config unable to give it and the switch the only source; no code can tell a person from an agent.

## Design Notes

**Ponowne użycie (wymóg briefu).** Pozycja `measure` to drugi rodzaj wywołania w tym samym potoku co `probe`: `Invoke-LiveRunPipeline` (pętla, cztery decyzje bezczynności, lock, `-Prepare`, nasłuch wejścia, raport), `Invoke-LiveRunIdleDecision -AllowLocked` (reguła 7.7 bez zmian), seam `ProbeRunner` i `New-LiveRunProbeRunner`/`Invoke-LiveRunProbeCall` (prawdziwy `node <Tree>\tools\drift-probe-capture.mjs --measure` przez `Invoke-LiveRunProcess` z `New-LiveRunPeekStop`), `ConvertFrom-LiveRunProbeOutput`, `Get-LiveRunProbeCaptureOutcome` (wynik `could-not-run`, strona po wylogowaniu, `fail error`), `New-LiveRunProbeOutcome`, `Format-LiveRunProbePath`, `Protect-LiveRunProbeText`, `New-LiveRunStoppedVerdict` przez `Get-LiveRunProbeItemResult`. Kod się nie powtarza: dwie funkcje 7.7 dostają parametry `-Id`/`-Kind`/`-MapStatus`, a nowa część `measure.ps1` ma tylko to, czego sonda nie ma (znacznik, blok pomiaru, dowód). Po stronie Node: `capture`, `runSteps`, `readHtml`, `checkPlan`, `loadProbePlan`, `classifyPage` bez zmiany zachowania dla sondy.

**Kroki pozycji** (`Invoke-LiveRunMeasure`; zwraca `{ Result; Reason; Evidence; DumpDir; Lines; Calls }` jak `Invoke-LiveRunProbe`):
1. Jedno wywołanie: `capture --measure`. Bez `tonight` (okno jest puste do pierwszego pomiaru, więc `tonight` dałoby `refused no-window`; jedna noc to nie reguła pomiaru) i bez `assess` (ocena L3 nie jest częścią R11). Stop wywołania → `could-not-run user-returned`, limit czasu → `fail error` (jak `$cut` w 7.7).
2. `Get-LiveRunMeasureOutcome`: `captured` z poprawnym blokiem → `pass`; `error` z `devices-page-unknown` i poprawnym blokiem → `fail error`, słowo `error`, tekst `devices page unknown (strona urządzeń nieznana)`; każdy inny wynik → `Get-LiveRunProbeCaptureOutcome` (te same powody `could-not-run`, ta sama strona po wylogowaniu, reszta `fail error`). Blok jest poprawny, gdy `devicesKnown` i `domOk` i `billboardVideo` są JSON bool, `devices`, `activeDevices`, `currentRows` są liczbami całkowitymi ≥ 0, a `occupiesScreen` ∈ {`yes`,`no`,`unknown`}; inny blok → `fail error` `the measure block is not valid`. Do dowodu idą tylko te pola, nigdy tekst z JSON.
3. `evidence`: `<słowo>: [<tekst>; ]devices <n>; activeDevices <k>; occupiesScreen <v>; billboardVideo yes|no; capturedWhileLocked true|false; screenshotOrDomOk true|false; allowLockedAdvice <a>; dump <ścieżka>`, najwyżej 500 znaków (`New-LiveRunProbeOutcome`). Przy `could-not-run` i błędach bez bloku: tekst 7.7 i `capturedWhileLocked`. Przykład: `pass: devices 2; activeDevices 1; occupiesScreen yes; billboardVideo yes; capturedWhileLocked false; screenshotOrDomOk true; allowLockedAdvice not-measured; dump %LOCALAPPDATA%\MediaStation\drift-probe\20261223T020000Z\raw`.
4. `screenshotOrDomOk` = `domOk` bloku (każdy krok przeglądania planu dał `ok` przez `DOM.getOuterHTML`; zrzutu ekranu narzędzie nie robi, więc DOM jest tym sygnałem; nazwa pola z wpisu). Bez bloku: `false`.
5. `allowLockedAdvice`: `capturedWhileLocked` i `screenshotOrDomOk` → `set-true` (użytkownik może ustawić `allowLocked = true` dla sondy); `capturedWhileLocked` bez `screenshotOrDomOk` → `keep-false`; bez blokady → `not-measured`.

**`capturedWhileLocked`**: `$true`, gdy ostatnia decyzja bezczynności przed wywołaniem `measure` (po buildzie, `report.ps1:398`) ma w `Data` `notificationState` = 1. Bez `-AllowLocked` taki bieg kończy się wcześniej (`could-not-run locked`), więc `true` jest możliwe tylko z przełącznikiem.

**Znacznik `measure.done`** (`<ReportRoot>\measure.done`, UTF-8 bez BOM, jedna linia): `{"runId":"<runId>","date":"<UTC ISO 8601, np. 2026-12-23T02:00:00Z>","result":"<pass|fail>"}`.
- Sprawdzenie w potoku przy `measure`, po zdarzeniu `start` i retencji (`report.ps1:306-308`), przed pierwszą decyzją bezczynności (`:356`). Istniejący plik (czytelny albo nie) → pozycja `could-not-run busy`, `evidence` `could-not-run: the measurement ran already (run <runId>, <date>); a repeat is the user's decision: delete %LOCALAPPDATA%\MediaStation\live-runs\measure.done` (nieczytelny: `run unreadable`); stdout `MEASURE done-already run <runId> <date>: a repeat is the user's decision (delete the marker)`; zdarzenie `measureDone` w `run.jsonl`; raport, `LIVE-RUN could-not-run`, kod 2. Bez decyzji bezczynności, locka, buildu i seamu.
- Zapis po `Write-LiveRunReport`, gdy wynik pozycji nie jest `could-not-run`, przez `[IO.File]::Open(..., CreateNew)`; plik, który już jest, zostaje (bez nadpisania). Błąd zapisu znacznika: komunikat `live-run: measure.done not written: <błąd>` na stderr i zdarzenie `error`; wynik raportu bez zmiany (raport już jest), linia `LIVE-RUN` ostatnia. Stdout po zapisie: `MEASURE marker <ścieżka zamaskowana> run <runId>`.
- Retencja (`report.ps1`, foldery `runId` starsze niż 90 dni) nie dotyka plików, więc znacznik zostaje (sprawdzone w `pipeline-retention`).
- `-BreakRule measure-done`: w `measure.ps1` przy sprawdzeniu znacznika kod usuwa plik i mówi „brak znacznika”. Przypadek `measure-second-run-is-busy-and-keeps-the-marker` musi wtedy być czerwony (`Invoke-BreakRuleCases`). To jest przypadek ujemny verify (2): „skrypt, który go usuwa, czerwieni test”.

**Tryb pomiaru przechwycenia** (`drift-probe-capture.mjs --measure`):
- Config: `devicesPath` (zaczyna się od `/`, pasuje do `^/[A-Za-z0-9/_-]+$`, bez `*`, nie jest ścieżką `/watch`) i `devicesMarkers` `{ item, current, active }` (każdy niepusty, `^[A-Za-z0-9_-]+$`, wszystkie trzy różne: ten sam znacznik dla `item` i `active` robiłby każdy wiersz aktywnym). Inny config → `error bad-config` z tekstem problemu, bez Edge i bez katalogu zrzutu.
- `buildMeasurePlan(plan, config)`: nowy plan (bez zmiany wejścia) z krokiem `{ screen: 'devices', path: devicesPath, file: 'devices.html' }` zaraz po kroku `browse` i z `devicesPath` dopisaną do `allowedPaths`. `checkPlan` sprawdza wynik jak dziś.
- Krok `devices` w `runSteps`: nawigacja i odczyt jak każdy krok (`Page.navigate`, czekanie na `loadEventFired`, `readHtml` do `settled`). Ocena `devicesVerdict`: `classifyPage` `limit`/`account-in-use` → `could-not-run limit`, `no-session` → `could-not-run no-session` (zapis `stop-devices.html`, koniec biegu); inaczej `devicesFacts`: `known` → zapis `devices.html`; nie `known` → zapis `unexpected-devices.html`, bieg idzie dalej, a wynik końcowy `captured` zamienia się na `error devices-page-unknown` (`detail` `the devices page is unknown (no device row); the page is saved as unexpected-devices.html`). Krok, który kończy bieg wcześniej, ma pierwszeństwo. Krok `devices` nie trafia do `screens` (ocena 7.1 czyta tylko nazwy `screens.json`) ani do `browseCaptured`.
- `devicesFacts(html, markers)`: HTML bez treści obojętnej (komentarze, `script`, `style`, `noscript`, `template`; mała kopia reguły `INERT` z `drift-probe-screens.mjs:62`, bo tamten plik jest poza listą tego ticketu). Wiersz = znacznik otwierający z atrybutem `data-uia`, którego wartość (lista słów rozdzielonych spacją) zawiera `markers.item`; treść wiersza to tekst od jego znacznika do następnego wiersza albo do końca strony (bez limitu długości: cięcie po 20 000 znakach dawało fałszywe `no`, review 7.9). Wiersz jest `current`/`active`, gdy w jego treści jest atrybut `data-uia` ze słowem `markers.current`/`markers.active`. Wynik: `{ known: devices >= 1, devices, activeDevices, currentRows, currentActive }`.
- `occupiesScreen(facts)`: `!known` → `unknown`; `currentRows !== 1` → `unknown` (sesja niewidoczna albo niejednoznaczna); wiersz `current` z `active` → `yes` (sesja pomiaru widoczna jako aktywna podczas przeglądania); wiersz `current` bez `active`, a co najmniej jeden inny wiersz z `active` → `no` (znacznik aktywności działa na tej stronie, a sesja go nie ma); inaczej → `unknown`.
- `billboardVideo`: HTML kroku `browse` (zapisany jako `browseHtml`) bez treści obojętnej zawiera `<video` (bez względu na wielkość liter) → `true`; brak → `false`; krok `browse` nieodczytany → `false` i `domOk:false`.
- Blok w wyniku (tylko z `--measure`): `measure: { devicesPath, devicesKnown, devices, activeDevices, currentRows, occupiesScreen, billboardVideo, domOk }`; `domOk` = każdy krok planu poza `devices` dał `ok`. Bieg zakończony przed krokiem `devices`: `devicesKnown:false`, liczby 0, `occupiesScreen:'unknown'`. Blok nie ma tekstu ze strony.
- Strona urządzeń zostaje w `raw\` (poza repo, AD-13, ta sama retencja 7 folderów co zrzuty sondy): jest dowodem dla potwierdzenia seedu (DW-NEW-7.9-1).

**Decyzje (2026-12-23 (auto), plan 7.9):**
- Wpis mówi „drugi tryb tej samej pozycji”, a verify mówi „pozycja `measure`”: raport ma pozycję o `id` `measure` i `mapStatus` `measure`, a kod to te same funkcje 7.7 z parametrami. Opis 6.x i 7.7 zgadza się z kodem; różnic poza tą nie ma.
- Drugi bieg: `could-not-run busy` (wybór wpisu, jak drugi bieg nocy w 7.7). Sprawdzenie stoi przed bezczynnością, więc „bez startu dziecka” obejmuje też build i lock. Raport z jedną pozycją jest pisany (jak `busy` sondy), więc człowiek widzi powód w `report.json`. Nowy powód `busy` dla pomiaru to Open do AD-22 (Winston).
- Pomiar nie woła `tonight` i `assess` (krok 1 wyżej).
- `-AllowLocked` tylko przy `measure`; przy innym wyzwalaczu błąd wywołania, a nie cicha zmiana, bo człowiek mógłby sądzić, że przełącznik działa dla sondy. `allowLocked` z configu dalej działa tylko dla `probe` (7.7).
- Seed ścieżki `/accountaccess` i znaczników `device-item`, `current-device`, `device-streaming` nie jest sprawdzony na koncie (brak żywego dostępu); reguła `occupiesScreen` daje `no` tylko z dowodem, więc zły seed daje `unknown` albo `error devices-page-unknown`, a nie fałszywe `no`. DW-NEW-7.9-1.
- `tools/drift-probe-capture.d.mts` zmienia się razem z modułem (deklaracje tego samego pliku; lista plików wpisu mówi `drift-probe-capture.mjs`).
- Wynik `error` z błędu narzędzia (np. `open-failed`) też zapisuje znacznik: reguła wpisu („wynik inny niż `could-not-run`”); powtórzenie to decyzja użytkownika.
- Przypadek `pipeline-late-failure-writes-an-error-event` przechodzi na `-Trigger epic -Scope epic-fake`: sprawdza błąd zapisu raportu, a nie wyzwalacz.

**Koszt self-testu.** Nowe przypadki `Invoke-MeasureCases` biegną w procesie z fałszywym runnerem (bez `node`); `Invoke-BreakRuleCases` uruchamia tę grupę drugi raz. Przypadki startu (`Invoke-MeasureStartCases`) budują repo testowe; R4-M12 jest jedynym z dzieckiem `node`. Dev mierzy czas `live-run.ps1 -SelfTest` w obu edycjach przed i po zmianie i zapisuje różnicę (krok `selftests` bramki ma limit 1500 s).

## Verification

**Dev record (ALDER, 2026-12-23; the code of every row below is the tree of `4a63f377`, unless the row says otherwise):**

| Command | Exit | Result | Commit |
|---|---|---|---|
| `node --test tools/drift-probe-capture.test.mjs` | 0 | 45 tests, 45 pass (R11-N1…N7 and the source guard R4-K15; also 45/45 at `0cd1f797` before the review patches) | `4a63f377` |
| `node --test tools/drift-probe-screens.test.mjs tools/drift-probe-summary.test.mjs` | 0 | 55 pass, 0 fail | `4a63f377` |
| `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` | 0 | `SELFTEST PASS: 283 cases`, with `break-rule-measure-done-is-red`, `measure-start-child-passes-the-switch`; 193 s | `4a63f377` |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/live-run.ps1 -SelfTest` | 0 | `SELFTEST PASS: 283 cases`; 187 s | `4a63f377` |
| `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest -BreakRule measure-done` | 1 | 3 `CASE FAIL` of the group of the rule (expected red) | `4a63f377` |
| `pwsh -NoProfile -File tools/live-run.ps1 -ProbeAssessCases` | 0 | `SELFTEST PASS: 2 cases`; 145 s | `4a63f377` |
| `npm run contracts` in `web/` | 0 | generated | `222bb860` |
| `npm run typecheck` in `web/` | 0 | `tsc` for both configs | `222bb860` |
| `dotnet build MediaStation.slnx` | 0 | 0 errors (this ticket changes no .NET file; `dotnet test` was not run) | `222bb860` |
| `git status --short` after the tests | 0 | clean; no `measure.done`, no `live-runs` folder from the tests | `4a63f377` |

The red cases of the first PowerShell runs were mine and were fixed in the same stage (date coercion of PowerShell 7, the variable `$allowLocked`, the test helper); no red came from outside the code, so no DW entry for an outside red. No `run-gates` process ran at the start of each series; at the last two self-test runs a gate of another worktree (`hazy-condor`, `backlog-47`) was running or ended just before, which only moves the times. The test logs of the full runs of `dotnet test` and `npm test` are not made: neither ran. The full gate `tools/run-gates.ps1` was not run (the Epic Lead runs it at the merge).

**After the merge of master (Ticket Lead rule of 2026-12-23; merge commit `f74dfa2d`, master at 91a03d9e or later; the only conflict was `deferred-work.md`, both blocks kept; no `src/` change, so no `dotnet build` again).** Gate mutex free and no `run-gates` process before the series. `node --test` capture 45/45 and screens+summary 55/55 (exit 0); `live-run.ps1 -SelfTest` pwsh `SELFTEST PASS: 283 cases` (175 s), Windows PowerShell 5.1 `SELFTEST PASS: 283 cases` (184 s); `-ProbeAssessCases` exit 0 (`SELFTEST PASS: 2 cases`, 146 s); `npm run contracts` and `npm run typecheck` exit 0. The times above are the clean ones (no gate beside them).

The older text of this section (commands of the plan stage):

**Commands** (dev, ALDER, jedna seria bez innego testu obok; przed serią sprawdzić, że nie biegnie proces `run-gates`; pełne biegi testów do `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\7.9-dev-test-<k>.log`; w planie: komenda, kod wyjścia, commit, nazwy czerwonych testów):
- `node --test tools/drift-probe-capture.test.mjs` -- expected: wszystkie testy `pass`, w tym R11-N1…N7 i strażnik źródła R4-K15.
- `node --test tools/drift-probe-screens.test.mjs tools/drift-probe-summary.test.mjs` -- expected: `pass` (config z nowymi kluczami nie łamie podsumowania; plan sondy bez ścieżki urządzeń, `R4-P1`).
- `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` -- expected: `SELFTEST PASS`, przypadki `measure-*` i `break-rule-measure-done-is-red` `CASE PASS`; czas zapisany.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/live-run.ps1 -SelfTest` -- expected: `SELFTEST PASS` w Windows PowerShell 5.1; czas zapisany.
- `pwsh -NoProfile -File tools/live-run.ps1 -ProbeAssessCases` -- expected: `SELFTEST PASS: 2 cases` (sonda 7.7 bez zmian po zmianie `Get-LiveRunProbeItemResult`).
- `npm run contracts` i `npm run typecheck` w `web/` -- expected: kod 0 (typy `.d.mts`).
- `dotnet test --filter "Category!=Desktop"` -- expected: 0 czerwonych (bilet nie zmienia .NET; wymóg wspólnego `verify` przez bramkę).
- `tools/run-gates.ps1` w tle, limit 60 min albo więcej, pod mutexem `Local\MediaStation.Gate` -- expected: `GATE PASS`, `MAP ... gap=0` (bez wzrostu), krok `selftests` poniżej 1500 s. Gdy brief Ticket Leada mówi, że bramkę biegnie Epic Lead przy scaleniu, zapisać to w planie zamiast biegu.
- `git status --short` po testach -- expected: tylko pliki tego ticketu; brak `measure.done` i katalogu `%LOCALAPPDATA%\MediaStation\live-runs` od testów (testy używają katalogu tymczasowego).

**Live (not-applicable: live checks off):** każda pozycja to `not-applicable`, powód `live checks off`.
- `tools/live-run.ps1 -Trigger measure` przy `live_run = true` na ALDER z zalogowanym profilem: bezczynność, lock, build, pozycja `measure` z liczbą urządzeń i `occupiesScreen`, `measure.done` zapisany, `foreground.lock` usunięty. — not-applicable, live checks off
- Drugi `-Trigger measure` bez usunięcia znacznika: `could-not-run busy`, Edge nie startuje. — not-applicable, live checks off
- `-Trigger measure -AllowLocked` przy zablokowanej sesji i wyłączonym monitorze: `capturedWhileLocked true`, `screenshotOrDomOk` i `allowLockedAdvice`. — not-applicable, live checks off
- Potwierdzenie seedu `/accountaccess` i znaczników na prawdziwej stronie urządzeń (DW-NEW-7.9-1). — not-applicable, live checks off

## Auto Run Result

Status: built

Dev stage of ticket 7.9 (`bmad-build-auto`, route `full`, review `thorough`), ran on ALDER (`COMPUTERNAME` ALDER, board `B760 Pro RS/D4`), base `d7e7a1603edfdef07b858f25b88861a092d6446b`.

**Summary.** `tools/live-run.ps1 -Trigger measure` is now a run of one item, `measure` (`mapStatus: measure`), through the same pipeline as the probe of 7.7 (idle decision, lock, build of the tree, input watch, `ProbeRunner` seam). It calls one tool, `drift-probe-capture.mjs --measure`, which adds a `devices` step after `browse` (read only with `DOM.getDocument` and `DOM.getOuterHTML`) and returns a `measure` block of numbers and words of closed lists. `measure.done` in the report folder (`CreateNew`, never removed by code) makes a second run `could-not-run busy` before the idle check. `-AllowLocked` is a switch of the call for `measure` only; with any other trigger it is an error of the call (exit 2). The seed of the devices path and markers is in `tools/drift-probe.config.json`.

**Files changed.**
- `tools/drift-probe-capture.mjs`, `.d.mts`, `.test.mjs` -- measure mode (`--measure`, `readMeasureConfig`, `checkMeasureConfig`, `buildMeasurePlan`, `devicesFacts`, `occupiesScreen`, `billboardVideo`, the `devices` step, the `measure` block); tests R11-N1…N7.
- `tools/drift-probe.config.json` -- keys `devicesPath` and `devicesMarkers` (seed).
- `tools/live-run/measure.ps1` (new) -- marker, block check, evidence, `Invoke-LiveRunMeasure`.
- `tools/live-run/probe.ps1` -- `-Id`/`-Kind`/`-MapStatus` parameters with the 7.7 defaults.
- `tools/live-run/report.ps1` -- the pipeline: plan and branch of `measure`, marker check and write, `capturedWhileLocked`.
- `tools/live-run/start.ps1` -- `-AllowLocked` (measure only), the default real runner for `measure`.
- `tools/live-run.ps1` -- the parameter `-AllowLocked`, the rule `-BreakRule measure-done`, the groups `Invoke-MeasureCases` and `Invoke-MeasureStartCases` (20 new cases with the break-rule case), the late-failure case moved to `-Trigger epic`, the retention case with `measure.done`, header text.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- `DW-NEW-7.9-1`.
- this plan.

**Review (thorough; blind-hunter, edge-case-hunter, verification-gap, intent-alignment; one pass).** 28 findings: high 0, medium 2, low 22, false 3, maybe-false 1. Patches applied: 4 (medium: the cut of a device row at 20000 characters gave a false `no`; medium: no test of the command-line switch -AllowLocked; low: three markers must differ; low: `-SelfTest -BreakRule measure-done` ended PASS). Deferred: 2 (`DW-NEW-7.9-1`, medium unverified, in `deferred-work.md`; the user steps in AGENTS.md and the live-run reference, low). Rejected: 22, each with its reason in `## Review Triage Log` (the main one: an error result also writes `measure.done`, by the acceptance criterion and the user's decision of 2026-11-28).
- Follow-up review recommendation: `false` (no high patched, 2 medium patched, each with a test that fails without the fix).

**Verification.** See `## Verification`: both Node suites green (45 and 55), `live-run.ps1 -SelfTest` `SELFTEST PASS: 283 cases` in pwsh 7 (193 s) and Windows PowerShell 5.1 (187 s), `-ProbeAssessCases` `SELFTEST PASS: 2 cases`, `npm run typecheck` exit 0. The full gate was not run (Epic Lead). Live items: `not-applicable`, live checks off.

**Residual risks.**
- The seed of the devices path and markers and the `occupiesScreen` rule are not checked on the real page (`DW-NEW-7.9-1`); a wrong seed spends the one run.
- An error result (bad config, tool crash) also writes `measure.done`, so the user deletes the marker by hand to repeat; a kill between the capture and the marker write leaves no marker.
- Open for Winston (AD-22/AD-23): the reason `busy` of a second `measure` run, `mapStatus: measure`, the fields of the evidence (`devices`, `activeDevices`, `occupiesScreen`, `billboardVideo`, `capturedWhileLocked`, `screenshotOrDomOk`, `allowLockedAdvice`), the switch `-AllowLocked` and the rule of `occupiesScreen`.
