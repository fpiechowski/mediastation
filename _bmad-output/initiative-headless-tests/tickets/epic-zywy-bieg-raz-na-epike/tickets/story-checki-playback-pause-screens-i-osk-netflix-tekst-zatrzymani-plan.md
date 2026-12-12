---
title: 'Checki playback, pause, screens i osk-netflix: tekst zatrzymania na powód przez Get-StopReason (DW-450, DW-452)'
type: refactor
ticket: 3
created: '2026-12-12'
status: ready-for-dev
baseline_revision: '31131898f3b3bcd3f22e728289bbdc08613240ec'
route: full
route_source: pinned
risk: medium
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** Cztery checki mają własne kopie reguły „tekst zatrzymania → powód” (`Get-NetflixStepReason` w playback, pause i screens; blok `$code` w `Get-OskStepResults` osk) i własny zapis kroków bez wyniku. Dlatego zatrzymanie po porażce produktu (np. `no cards within`, `no pageHello within`) daje linie `STEP <id> NOT-APPLICABLE` bez powodu, a nie `FAIL` (DW-450, DW-452, AD-22 „Powód obowiązkowy”). Żadna reguła bramki nie pilnuje, że kopia nie wróci.

**Approach:** Tak samo jak wpis 6.2 (`112b4b91`): każdy z czterech checków bierze wynik i powód tekstu z `Get-StopReason` modułu, a krok bez wyniku drukuje przez `Write-UnfinishedSteps` modułu. Zmieniają się tylko linie `STEP`; kod wyjścia, linia `VERDICT` i to, co check sprawdza, zostają. Nowa reguła AST w `check-checks-module.ps1` (`stop-reason-copies`) z przypadkiem ujemnym pilnuje braku kopii. DW-450 zamknięty, DW-452 dostaje Update.

## Boundaries & Constraints

**Always:**
- Maszyna planu: ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`). Baza `31131898` (`git merge-base --is-ancestor`: exit 0).
- Kod wyjścia i tekst `VERDICT` każdego checku bez zmian. Każdy zadeklarowany krok ma dalej jedną linię `STEP`, w kolejności `$Steps`, i stałe wywołanie `Write-StepResult -Id '<krok>'` w checku (strażnik L0, `tools/test-coverage-map.ps1:1148`).
- Wzór 6.2 dla kroku bez wyniku: brak klucza w słowniku wyników; w miejscu linii kroku `if ($r.ContainsKey('<id>')) { Write-StepResult ... } else { Write-UnfinishedSteps -Steps @('<id>') -Ledger $Ledger -Reason $unfinishedReason }`. Pusty `-Ledger` → lokalny `HashSet[string]` (ordinal).
- Kodowanie i końce linii plików bez zmian (CRLF, bez BOM); nie dodawaj znaków spoza ASCII. Edycja narzędziem PowerShell albo skryptem; po każdej edycji `git diff --stat` (AGENTS.md, „Known pitfalls”).
- Komentarze i nagłówki po angielsku, ASD-STE100, zgodne z nowym zachowaniem.
- Testy nie startują aplikacji, Edge z oknem ani niczego na koncie Netflix; nie piszą do prawdziwego `%LOCALAPPDATA%\MediaStation` (strażnik 5.10).

**Never:**
- Nie zmieniaj `tools/MediaStation.Checks.psm1` (lista powodów i tabela `Get-StopReason` należą do 6.22), `tools/run-gates.ps1`, `tools/coverage-map.json`, `tools/coverage-map.schema.md`, `tools/test-coverage-map.ps1`. Brak nowego kroku bramki.
- Nie dawaj powodu `not-selected` ani nowych powodów. Linie bez powodu, które należą do 6.22, zostają: kroki innych scenariuszy osk (`NOT-APPLICABLE` bez powodu), części, które nie biegły (`$stepResults[...] = 'NOT-APPLICABLE'` w pause, playback, screens; `PartNotApplicable` osk).
- Nie zmieniaj wywołań `Stop-CouldNotRun` ani ich `-StepReason` (pause `wiring: the step reasons of Stop-CouldNotRun` liczy 16; `check-run-entries` liczy 28 w osk), reguły `$own` scenariusza w `Get-OskStepResults` (6.5 kopiuje ją w teście mapy), faktów `Write-OskSteps` (przypadek `wiring: each scenario writes its steps once` przypina ich tekst), ani tekstów `Stop-NotApplicable`.
- Nie zmieniaj nazw istniejących przypadków; tylko oczekiwania i nowe przypadki.
- Bez żywego checku, aplikacji i konta (live checks off).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| ekran limitu w kroku | `-Open '<k>' -StopText 'the Netflix limit screen is showing: ...'` (osk: `StoppedIn`, `NotApplicable`) | `<k>` i kroki bez wyniku: `COULD-NOT-RUN limit` (było `NOT-APPLICABLE limit`) | exit i `VERDICT not applicable` bez zmian |
| brak sesji | tekst `no Netflix session ...` | `COULD-NOT-RUN no-session` | jw. |
| porażka produktu | `no cards within 60s ...`, `no pageHello within 45s ...` | krok zatrzymania i kroki bez wyniku: `FAIL` (było `NOT-APPLICABLE`) | jw. |
| tekst bez wiersza | `no title with 300 s left ...`, `no results of /search ...`, `F1: ... (foreground lock)` | `FAIL` (było `NOT-APPLICABLE`); tekst zostaje, nazwany w handoffie dla 6.22 | jw. |
| problem przed limitem w tym samym kroku | `-Failed @('2') -Open '2' -StopText <limit>` | 2 `FAIL`, kroki bez wyniku `COULD-NOT-RUN limit` | jw. |
| przerwany bieg | `-Open '<k>'` bez tekstu (osk: `StoppedIn`, problem `run aborted`) | `<k>` `FAIL`, kroki bez wyniku `FAIL` (było `COULD-NOT-RUN`) | jw. |
| przed biegiem, z powodem | `-Reason 'lock'/'busy'/'no-profile'` (osk `CouldNotRun`) | wszystkie kroki (osk: kroki scenariusza) `COULD-NOT-RUN <powód>` bez zmian | exit 2 bez zmian |
| przed biegiem, bez powodu | `Stop-CouldNotRun` bez `-StepReason` (brak exe, pliku) | kroki `FAIL` (było `COULD-NOT-RUN` bez powodu) | exit 2 bez zmian |
| część, która nie biegła | `-Results @{ '5b' = 'NOT-APPLICABLE' }` | `NOT-APPLICABLE` bez powodu (bez zmian, 6.22) | brak |
| kopia reguły w checku | funkcja `Get-NetflixStepReason` albo `.StartsWith('<prefiks tabeli>')` albo `Write-StepResult -Result 'NOT-APPLICABLE'` bez powodu | `stop-reason-copies` zgłasza plik i linię | `CASE FAIL` |

</intent-contract>

## Code Map

Stan bramki na `master` (z handoffu 6.2/6.5; ten etap jej nie uruchomił): `GATE PASS`, `DOTNET passed=6417 failed=0`, `MAP covered=33 live-only=252 gap=0`. Etap dev mierzy na swojej bazie.

- `tools/MediaStation.Checks.psm1:1670-1700` `Get-StopReason -Text` → `{ Result; Reason; Message }` (15 wierszy; tekst spoza tabeli i `''`: `FAIL`, `''`); `:1702-1725` `Write-UnfinishedSteps -Steps -Ledger [-InProgress] [-Reason]` (pusty `-Reason` → `FAIL`; `-Ledger` obowiązkowy). Tylko do odczytu. Wzór użycia: `tools/check-netflix-dpad.ps1` `Write-DpadSteps` i `tools/check-netflix-dpad/verdict.ps1` `Get-DpadStepResults` (6.2).
- `tools/check-netflix-pause.ps1:900-907` `Get-NetflixStepReason` -- usuń. `:909-959` `Write-RunSteps` -- zamień `[bool]$StoppedNotApplicable` na `[string]$StopText = ''` (`-Reason` zostaje: powód biegu, który nie wystartował). Reguły kroku, pierwsza pasująca: `-Failed` → `FAIL`; `-Results` → ten wynik; krok `-Open` przy `-StopText` → `Result`/`Reason` z `Get-StopReason -Text $StopText`; krok `-Open` bez tekstu → `FAIL`; `-Done` → `PASS`; inaczej brak wyniku. `$unfinishedReason` = `(Get-StopReason -Text $StopText).Reason` przy tekście, inaczej `$Reason`. 22 linie jak w Always. Komentarz `:910-914` i nagłówek `:99-102` zaktualizuj. `:3316` (wywołanie końcowe) → `-StopText $script:notApplicable` w miejsce `-StoppedNotApplicable ... -Reason (Get-NetflixStepReason ...)`.
- `tools/check-netflix-pause.ps1:1159-1191` self-test: `$runStepLines` -- `-Stopped [bool]` → `-StopText [string]`; `$reasonMismatch` -- woła `Get-StopReason` i porównuje `"<Result> <Reason>".TrimEnd()`. `:1592-1613` przypadki -- oczekiwania z Design Notes; nowe przypadki obok. `$getAst` (`:1194`) i `$inFunction`, `$namedValue` są do użycia w nowym przypadku `wiring:`.
- `tools/check-netflix-screens.ps1:474-481` `Get-NetflixStepReason` -- usuń. `:483-521` `Write-RunSteps` -- jak w pause, 10 linii. `:981` → `-StopText $script:notApplicable`. Nagłówek `:46-53` i opis `-SelfTest` `:55-60` (nazywa `Get-NetflixStepReason`) zaktualizuj. Self-test `:559-621` -- jak w pause; parsuj `$PSCommandPath` w nowym przypadku `wiring:`.
- `tools/check-netflix-playback.ps1:170-177` `Get-NetflixStepReason` -- usuń. `:179-214` `Write-RunSteps` -- jak w pause, 7 linii. `:891` → `-StopText $(if ($stoppedNotApplicable) { $script:notApplicable } else { '' })` (`$script:notApplicable` dostaje też tekst części, która nie biegła, `:801`, bez zatrzymania; flaga `$stoppedNotApplicable` z `:840` zostaje). Nagłówek `:37-45` zaktualizuj. Check nie ma `-SelfTest` (lista LiveOnly w `tests/MediaStation.Core.Tests/CheckInventoryTests.cs:17`): jego przypadki są w `check-checks-module.ps1`.
- `tools/check-osk-netflix.ps1:365-427` `Get-OskStepResults` -- usuń blok `$code` (`:401-403`); `$stop = Get-StopReason -Text $NotApplicable` przy niepustym tekście. Reguły kroku własnego scenariusza: `-CouldNotRun` → brak wyniku; problem kroku albo bez kroku → `FAIL`; `StoppedIn` z tekstem → `Result`/`Reason` z `$stop`; krok `Enter-Step` niewejściowy → brak wyniku; `PartNotApplicable` → `NOT-APPLICABLE` bez powodu; inaczej `PASS`. Kroki innych scenariuszy bez zmian. Komentarz `:366-379` i nagłówek `:184-190` zaktualizuj. `:429-472` `Write-OskSteps` -- `$unfinishedReason` = `[string]$Facts['Reason']` przy `CouldNotRun`, inaczej `(Get-StopReason -Text ([string]$Facts['NotApplicable'])).Reason`; 38 linii jak w Always. `Stop-CouldNotRun` `:474-480` bez zmian. Tekst `no pageHello within` (`:1498`) pada w kroku `setup`. Web dot-source'uje `check-netflix-dpad/helpers.ps1` (teksty limitu, sesji, kart).
- `tools/check-run-entries.ps1:747-852` przypadki `osk-steps/` (wynik czystej funkcji osk) -- oczekiwania z Design Notes, nowy przypadek; pętla `:824-827` daje `FAIL` dla `no reason`. `:999-1007` `Get-EntrySteps` (bieg `entry/` z brakującym exe): kroki scenariusza `FAIL`. Opis `:45-50` i komentarze `:961-963`, `:1000` zaktualizuj.
- `tools/check-checks-module.ps1` -- nowe przypadki obok `audio-tiles-wiring-rule` (`:2811`), przed blokiem `NODESKTOP` (`:2813`). Do użycia: `Get-CommandArgText` (`:2576`), `Get-WiringRuleProblems` (`:2763`, tekst prawdziwy czysty + mutacje), `Report`, `$modulePath` (`:183`), moduł zaimportowany (`:1208`). Wzór reguły na plikach: `Get-ModuleCopies` (`:708`), `Get-ToolScripts` (`:719`, bez `check-osk-netflix/`).

## Tasks & Acceptance

**Execution:**
- [ ] `tools/check-netflix-pause.ps1` -- usuń `Get-NetflixStepReason`; `Write-RunSteps` z `-StopText` i `Write-UnfinishedSteps`; wywołanie końcowe; nagłówek -- kopia reguły znika (DW-452), porażka produktu daje `FAIL` (DW-450).
- [ ] `tools/check-netflix-pause.ps1` (self-test) -- oczekiwania i nowe przypadki z Design Notes -- verify (1).
- [ ] `tools/check-netflix-screens.ps1` -- to samo i self-test -- verify (1).
- [ ] `tools/check-netflix-playback.ps1` -- to samo bez self-testu (przypadki w `check-checks-module.ps1`).
- [ ] `tools/check-osk-netflix.ps1` -- `Get-OskStepResults` z `Get-StopReason`, `Write-OskSteps` z `Write-UnfinishedSteps`, komentarze i nagłówek.
- [ ] `tools/check-run-entries.ps1` -- oczekiwania `osk-steps/` i `entry/`, nowy przypadek, opisy -- verify (1) dla osk.
- [ ] `tools/check-checks-module.ps1` -- `Get-StopRuleCopies`, przypadki `stop-reason-copies`, `stop-reason-copies-rule`, `playback-steps: ...` (Design Notes) -- verify (1) dla playback i verify (2).
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-450 `status: done 2026-12-12` z linią Update; DW-452 linia Update (Design Notes) -- verify (3).
- [ ] Mutacje z Manual checks przed commitem; cofnięte -- nowe przypadki są czerwone na starej logice.
- [ ] Plan -- `## Implementation Notes`: każda komenda z `## Verification` z kodem wyjścia, commitem i ścieżką logu; nazwa każdego czerwonego testu; wynik `git grep` -- dowód builda.

**Acceptance Criteria:**
- Given gałąź, when biegną `tools/check-netflix-pause.ps1 -SelfTest`, `tools/check-netflix-screens.ps1 -SelfTest`, `tools/check-run-entries.ps1` i `tools/check-checks-module.ps1 -NoDesktop` w PowerShell 5.1 i 7, then każdy kończy się kodem 0, każdy przypadek z Design Notes ma `CASE PASS` (w `check-run-entries`: brak linii `FAIL` przypadku), a lista nazw przypadków bazy (`31131898`) jest podzbiorem listy gałęzi.
- Given gałąź, when `git grep -nE "Get-(Netflix|Audio|Smoke)StepReason|StartsWith\('(the Netflix limit screen is showing|limit was seen|no Netflix session)" -- tools/check-*.ps1 tools/check-netflix-dpad tools/check-osk-netflix`, then wynik jest pusty (verify (2); plan wymienia usunięte miejsca).
- Given kopia tekstu `check-netflix-screens.ps1` w pamięci z dawną funkcją `Get-NetflixStepReason`, z wbudowanym `.StartsWith('no Netflix session', ...)` albo z `Write-StepResult -Id '1' -Result 'NOT-APPLICABLE'`, when biegnie reguła `stop-reason-copies`, then każda kopia ma co najmniej jeden problem, a prawdziwe pliki zero (przypadek `stop-reason-copies-rule` `CASE PASS`; verify (2)).
- Given `deferred-work.md` gałęzi, then DW-450 ma `status: done 2026-12-12` i linię Update z wynikiem, a DW-452 ma linię Update z tym, co zostaje (verify (3)).
- Given gałąź, when biegnie `tools/run-gates.ps1`, then ostatnia linia to `GATE PASS`, `DOTNET` ma 0 czerwonych, `MAP` ma `gap=0` i `covered` ≥ 33.
- Given `git diff --stat 31131898 -- tools`, then zmienione są tylko `check-netflix-pause.ps1`, `check-netflix-screens.ps1`, `check-netflix-playback.ps1`, `check-osk-netflix.ps1`, `check-run-entries.ps1`, `check-checks-module.ps1`.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

**Decyzje (2026-12-12 (auto), etap planu, ALDER):**
1. Wzór 6.2 bez zmian: krok zatrzymania ma `Result`/`Reason` z `Get-StopReason` (zasób to `COULD-NOT-RUN <powód>`, nie porażka); kroki bez wyniku dostają powód tego tekstu przez `Write-UnfinishedSteps` (pusty → `FAIL`); bieg przed startem bez `-StepReason` daje `FAIL`.
2. `Write-RunSteps` pause, playback i screens dostaje tekst zatrzymania (`-StopText`), nie kod: mapowanie robi tylko moduł, a self-test sprawdza prawdziwe teksty. `-StoppedNotApplicable` znika (jedyni wywołujący: wywołanie końcowe i `$runStepLines`).
3. Playback nie dostaje `-SelfTest` (zmiana listy LiveOnly to decyzja z nazwą checku, `CheckInventoryTests`): jego `Write-RunSteps` i `$Steps` biegną z AST w `check-checks-module.ps1`. Osk: dowodem jest `check-run-entries.ps1` (`osk-steps/`, `entry/`), jak od 3.18. To odstępstwo od listy plików ticketu (dodany `check-run-entries.ps1`).
4. Reguła AST nie obejmuje `Get-SuperviseStepReason` (`tools/check-supervise.ps1:1223`): ma własne teksty spoza tabeli `Get-StopReason` i nie było jej na liście DW-452. Zostaje nazwana w Update DW-452 i w handoffie dla 6.22.
5. Kod wyjścia i `VERDICT` bez zmian: linia `STEP` może mówić `FAIL` przy `VERDICT not applicable` (AD-22: kod wyjścia jest dla człowieka).

**Tabela „tekst → wynik i powód” (stare → nowe):**

| Check | Tekst | Stare | Nowe |
|---|---|---|---|
| pause, screens, playback, osk web | `the Netflix limit screen is showing`, `limit was seen ...` | `NOT-APPLICABLE limit` | `COULD-NOT-RUN limit` |
| jw. | `no Netflix session ...` | `NOT-APPLICABLE no-session` | `COULD-NOT-RUN no-session` |
| pause, screens, playback, osk web | `no cards within ...`, `no pageHello within ...`, `no cdpConnected within ...` | `NOT-APPLICABLE` | `FAIL` |
| pause | `the gate has N tiles ...`, `the profile gate is still showing ...`, `a skip or next-episode button ...`, `no progress-card on /browse ...`, `no title with N s left ...` | `NOT-APPLICABLE` | `FAIL` (bez wiersza; 6.22) |
| screens | `the profile gate is still showing ...`, `no card with a jbv on /browse` | `NOT-APPLICABLE` | `FAIL` (6.22) |
| playback | `the gate has N tiles ...`, `the profile gate ...`, `no progress-card on /browse ...` | `NOT-APPLICABLE` | `FAIL` (6.22) |
| osk | `no results of /search within 20 s ...`, `F1/F4/F5/M1: ... (foreground lock)`, `M2: Ctrl+N opened no empty field ...` | `NOT-APPLICABLE` | `FAIL` (6.22) |
| wszystkie | przerwany bieg: kroki bez wejścia | `COULD-NOT-RUN` | `FAIL` |
| wszystkie | `Stop-CouldNotRun` bez `-StepReason` (pause 10, screens 9, playback 7, osk 17) | `COULD-NOT-RUN` | `FAIL` (6.22: powód zasobu) |

**Oczekiwania self-testów** (nazwy istniejące zostają; `<limit>` = `the Netflix limit screen is showing: too many screens in use`, `<session>` = `no Netflix session in profiles\netflix: the copy shows the login page`):
- pause -- `reason:` przez `Get-StopReason`: limit, `limit seen in a wait` → `COULD-NOT-RUN limit`; `no Netflix session` → `COULD-NOT-RUN no-session`; `no title with room has no code`, `a skip button has no code` → `FAIL`. `steps: run aborted in step 6`: 6-9d `FAIL`; `run aborted in setup`: 1-10 `FAIL`; `the limit screen in step 3` (`-StopText <limit>`): 3-10 `COULD-NOT-RUN limit`; `no session in step 1` (`<session>`): 1-10 `COULD-NOT-RUN no-session`; `another not applicable stop` (`-StopText 'no title with 300 s left and a known position among 6 progress cards'`): 2-10 `FAIL`; `a way back in finally that missed` (`-StopText 'a skip or next-episode button is showing, so OK would click it instead of resuming'`): 5-10 `FAIL`; `a missing file`: wszystkie `FAIL`; `lock`, `busy`, `no profile` bez zmian. Nowe: `steps: no cards within the wait` (`-Done @('setup','end') -Open '1' -StopText 'no cards within 60s (last screen: other)' -Results @{ cleanup = 'PASS' }`): 1-10 `FAIL`, reszta `PASS`; `wiring: the run passes its stop text to Write-RunSteps` (AST: jedyne `Write-RunSteps` poza funkcjami ma `-StopText` o tekście `$script:notApplicable` i nie ma `-StoppedNotApplicable`).
- screens -- `reason:` limit, `limit seen in a wait` → `COULD-NOT-RUN limit`; session → `COULD-NOT-RUN no-session`; `the profile gate has no code`, `no cards has no code` → `FAIL`. `run aborted in step 4`: 4-9 `FAIL`; `the limit screen in step 5`: 5-9 `COULD-NOT-RUN limit`; `no session at the start`: 1-9 `COULD-NOT-RUN no-session`; `a problem before a limit in the same step`: 2 `FAIL`, 3-9 `COULD-NOT-RUN limit`; `a missing file`: wszystkie `FAIL`; `lock`, `busy` bez zmian. Nowe: `steps: no cards within the wait` (`-Done @('1') -Open '2' -StopText 'no cards within 60s (last screen: other)'`): 2-9 `FAIL`; `wiring: the run passes its stop text to Write-RunSteps` (jak w pause).
- `check-run-entries` `osk-steps/` -- `web: run aborted in step 3`: 4-7 `FAIL`; `web: run aborted in setup`: kroki wejścia `FAIL`; `web: the limit screen in step 1`: kroki wejścia `COULD-NOT-RUN limit`; `web: no session in step 1`: `COULD-NOT-RUN no-session`; `web: another not applicable stop`: 6b-7 `FAIL`; `web: no reason`: kroki web `FAIL`; `foreground: run aborted in F3`: F3v-F-end `FAIL`; `foreground: no foreground in F1`: F1-F-end `FAIL`; `foreground: run aborted in setup`: `FAIL`; `moonlight: no field in M2`: M2-M-end `FAIL`; reszta bez zmian. Nowy: `web: no pageHello in setup` (`@{ Scenario = 'web'; Entered = @(); StoppedIn = 'setup'; NotApplicable = 'no pageHello within 45s: the page state is unreadable' }`): `setup` i kroki wejścia `FAIL`, `cleanup`, `end` `PASS`. `entry/osk-entry-*` (web, foreground, foreground-moonlight): kroki scenariusza `FAIL`, inne `NOT-APPLICABLE`.
- `check-checks-module` `playback-steps:` (funkcja i `$Steps` z AST playback, wywołane we własnym zakresie, `6>&1`, porównanie linii i `Get-StepLineProblems`): `a full run` (wszystko `PASS`); `no episode and no film` (`-Results` 2, 3, 4, 5 `NOT-APPLICABLE`): te `NOT-APPLICABLE` bez powodu; `run aborted in step 3`: 3-6 `FAIL`; `the limit screen in step 1`: 1-6 `COULD-NOT-RUN limit`, `cleanup` `PASS`; `no session in step 1`: 1-6 `COULD-NOT-RUN no-session`; `no cards within the wait` (`-Open '1' -StopText 'no cards within 60s (last screen: other)'`): 1-6 `FAIL`; `lock`: 7 linii `COULD-NOT-RUN lock`; `a missing file`: 7 linii `FAIL`; `wiring: the run passes its stop text to Write-RunSteps` (tekst `-StopText` to `$(if ($stoppedNotApplicable) { $script:notApplicable } else { '' })`).
- `check-checks-module` `stop-reason-copies` -- `Get-StopRuleCopies -Ast -Label -Prefixes`: zakres to `tools/check-*.ps1` z przypisaniem `$Steps` na najwyższym poziomie (dziś 28) i `*.ps1` z `tools/check-netflix-dpad/` i `tools/check-osk-netflix/`. Prefiksy z AST modułu: wartości kluczy `Prefix` w `Get-StopReason` (dziś 14; mniej niż 10 to problem przypadku). Problemy: funkcja o nazwie `Get-NetflixStepReason`, `Get-AudioStepReason`, `Get-SmokeStepReason`; `.StartsWith(<stała>)`, której wartość jest prefiksem tabeli albo zaczyna się od niego; `Write-StepResult` ze stałym `-Result 'NOT-APPLICABLE'` bez `-Reason` albo ze stałym `''`. Każdy problem: `<plik>:<linia> <co>`. `stop-reason-copies-rule`: `Get-WiringRuleProblems -Script 'check-netflix-screens.ps1'` z trzema mutacjami przed `function Write-RunSteps {` (Count 1): R1 dawna funkcja `Get-NetflixStepReason`; R2 funkcja z `$T.StartsWith('no Netflix session', [StringComparison]::Ordinal)`; R3 funkcja z `Write-StepResult -Id '1' -Result 'NOT-APPLICABLE'`.

**Update w `deferred-work.md`** (po polsku, `(auto)`, „ran on ALDER”): DW-450 -- `status: done 2026-12-12`; wynik: 6.2 (dpad, audio-tiles, smoke) i 6.3 (playback, pause, screens, osk-netflix) biorą wynik i powód z `Get-StopReason`; porażka produktu daje `FAIL`; zostaje dla 6.22: teksty bez wiersza (`FAIL`), linie bez powodu i tryb ścisły. DW-452 -- status `open`; usunięte siedem kopii reguły (6.2, 6.3), reguła `stop-reason-copies` pilnuje; zostaje: szew wyniku kroku (6 wzorów), porządek po biegu (3 wzory), kopie `Write-MissingSteps` w checkach browserhost i `check-release-package` (6.22), `Get-SuperviseStepReason` w `check-supervise.ps1`.

## Verification

**Commands:** (pełne wyjście każdego biegu testów do logu w `%TEMP%\mediastation-briefs\`, nazwa z briefu etapu dev; w planie ścieżka, kod wyjścia, commit, nazwa każdego czerwonego testu)
- `pwsh -NoProfile -NonInteractive -ExecutionPolicy Bypass -File tools/check-netflix-pause.ps1 -SelfTest` i to samo przez `& "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe"` -- expected: exit 0, `SELFTEST PASS`.
- `pwsh ... -File tools/check-netflix-screens.ps1 -SelfTest` i 5.1 -- expected: exit 0, `SELFTEST PASS` (bez node: linia `info`).
- `pwsh ... -File tools/check-run-entries.ps1` i 5.1 -- expected: exit 0, `All Get-RunEntries cases passed.` (przypadki `entry/` startują dziecko checku z brakującym exe; to self-test, nie żywy check).
- `pwsh ... -File tools/check-checks-module.ps1 -NoDesktop` i 5.1 -- expected: exit 0, `All module cases passed.`, nowe przypadki `CASE PASS`.
- Te same cztery biegi (PowerShell 7) na `31131898` w `git worktree add` w `%TEMP%` (usunięty po biegu) -- expected: nazwy przypadków bazy ⊂ nazwy gałęzi; nowe tylko z Design Notes.
- `git grep` z kryterium 2 -- expected: pusty wynik (exit 1).
- `dotnet test --filter "Category!=Desktop"` -- expected: 0 czerwonych (może biec w bramce).
- `tools/run-gates.ps1` w tle, limit ≥ 45 min, czekanie na koniec w tej samej turze -- expected: `GATE PASS`, `DOTNET` 0 czerwonych, `MAP covered=33 live-only=252 gap=0` (albo `covered` ≥ 33, `gap=0`).
- `git diff --stat 31131898f3b3bcd3f22e728289bbdc08613240ec -- tools` -- expected: tylko sześć plików z kryterium 6.

**Manual checks (if no CLI):**
- Mutacja 1: w `Write-RunSteps` screens krok `-Open` po tekście znów `NOT-APPLICABLE` bez powodu → `CASE FAIL steps: no cards within the wait`; cofnij.
- Mutacja 2: w `Get-OskStepResults` krok `StoppedIn` znów `NOT-APPLICABLE` → linia `FAIL` przypadku `web: no pageHello in setup`; cofnij.
- Mutacja 3: w `Get-StopRuleCopies` usunięte sprawdzenie nazw funkcji → `CASE FAIL stop-reason-copies-rule` (R1); cofnij.
- Mutacja 4: w playback wywołanie końcowe bez `-StopText` → `CASE FAIL playback-steps: wiring: the run passes its stop text to Write-RunSteps`; cofnij.
- Mutacja 5: w `Write-RunSteps` pause krok bez wyniku znów `COULD-NOT-RUN` z `-Reason` → `CASE FAIL steps: a missing file`; cofnij.
- Zapisz w Implementation Notes każdą mutację z wynikiem i potwierdzeniem cofnięcia (`git status --short -- tools` czysty).

**Live (not-applicable: live checks off):**
- Żywy bieg `tools/check-netflix-playback.ps1`, `tools/check-netflix-pause.ps1`, `tools/check-netflix-screens.ps1` i `tools/check-osk-netflix.ps1` (trzy scenariusze `-Target`) z liniami `STEP` z tabeli: `not-applicable`, powód `live checks off` (także `verification stage off`).

## Auto Run Result

Etap planu `bmad-build-auto` (`epic-zywy-bieg-raz-na-epike/6.3 full`, „Halt after planning”), maszyna ALDER, 2026-12-12. Baza `31131898f3b3bcd3f22e728289bbdc08613240ec` (`git merge-base --is-ancestor` exit 0), drzewo czyste. Plan spełnia standard „Ready for Development”; etap zatrzymany po planie. Bez kodu i bez biegu testów w tym etapie. Decyzje (auto) w `## Design Notes` (1-5).
