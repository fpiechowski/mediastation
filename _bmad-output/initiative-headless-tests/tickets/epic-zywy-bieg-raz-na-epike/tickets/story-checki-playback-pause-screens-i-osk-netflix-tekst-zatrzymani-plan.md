---
title: 'Checki playback, pause, screens i osk-netflix: tekst zatrzymania na powód przez Get-StopReason (DW-450, DW-452)'
type: refactor
ticket: 3
created: '2026-12-12'
status: built
baseline_revision: '31131898f3b3bcd3f22e728289bbdc08613240ec'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran:
  - blind-hunter
  - edge-case-hunter
  - verification-gap
  - intent-alignment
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
- [x] `tools/check-netflix-pause.ps1` -- usuń `Get-NetflixStepReason`; `Write-RunSteps` z `-StopText` i `Write-UnfinishedSteps`; wywołanie końcowe; nagłówek -- kopia reguły znika (DW-452), porażka produktu daje `FAIL` (DW-450).
- [x] `tools/check-netflix-pause.ps1` (self-test) -- oczekiwania i nowe przypadki z Design Notes -- verify (1).
- [x] `tools/check-netflix-screens.ps1` -- to samo i self-test -- verify (1).
- [x] `tools/check-netflix-playback.ps1` -- to samo bez self-testu (przypadki w `check-checks-module.ps1`).
- [x] `tools/check-osk-netflix.ps1` -- `Get-OskStepResults` z `Get-StopReason`, `Write-OskSteps` z `Write-UnfinishedSteps`, komentarze i nagłówek.
- [x] `tools/check-run-entries.ps1` -- oczekiwania `osk-steps/` i `entry/`, nowy przypadek, opisy -- verify (1) dla osk.
- [x] `tools/check-checks-module.ps1` -- `Get-StopRuleCopies`, przypadki `stop-reason-copies`, `stop-reason-copies-rule`, `playback-steps: ...` (Design Notes) -- verify (1) dla playback i verify (2).
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-450 `status: done 2026-12-12` z linią Update; DW-452 linia Update (Design Notes) -- verify (3).
- [x] Mutacje z Manual checks przed commitem; cofnięte -- nowe przypadki są czerwone na starej logice.
- [x] Plan -- `## Implementation Notes`: każda komenda z `## Verification` z kodem wyjścia, commitem i ścieżką logu; nazwa każdego czerwonego testu; wynik `git grep` -- dowód builda.

**Acceptance Criteria:**
- Given gałąź, when biegną `tools/check-netflix-pause.ps1 -SelfTest`, `tools/check-netflix-screens.ps1 -SelfTest`, `tools/check-run-entries.ps1` i `tools/check-checks-module.ps1 -NoDesktop` w PowerShell 5.1 i 7, then każdy kończy się kodem 0, każdy przypadek z Design Notes ma `CASE PASS` (w `check-run-entries`: brak linii `FAIL` przypadku), a lista nazw przypadków bazy (`31131898`) jest podzbiorem listy gałęzi.
- Given gałąź, when `git grep -nE "Get-(Netflix|Audio|Smoke)StepReason|StartsWith\('(the Netflix limit screen is showing|limit was seen|no Netflix session)" -- tools/check-*.ps1 tools/check-netflix-dpad tools/check-osk-netflix`, then wynik jest pusty (verify (2); plan wymienia usunięte miejsca).
- Given kopia tekstu `check-netflix-screens.ps1` w pamięci z dawną funkcją `Get-NetflixStepReason`, z wbudowanym `.StartsWith('no Netflix session', ...)` albo z `Write-StepResult -Id '1' -Result 'NOT-APPLICABLE'`, when biegnie reguła `stop-reason-copies`, then każda kopia ma co najmniej jeden problem, a prawdziwe pliki zero (przypadek `stop-reason-copies-rule` `CASE PASS`; verify (2)).
- Given `deferred-work.md` gałęzi, then DW-450 ma `status: done 2026-12-12` i linię Update z wynikiem, a DW-452 ma linię Update z tym, co zostaje (verify (3)).
- Given gałąź, when biegnie `tools/run-gates.ps1`, then ostatnia linia to `GATE PASS`, `DOTNET` ma 0 czerwonych, `MAP` ma `gap=0` i `covered` ≥ 33.
- Given `git diff --stat 31131898 -- tools`, then zmienione są tylko `check-netflix-pause.ps1`, `check-netflix-screens.ps1`, `check-netflix-playback.ps1`, `check-osk-netflix.ps1`, `check-run-entries.ps1`, `check-checks-module.ps1`.

## Implementation Notes

Dev #1 (stopped when the machine slept, no handoff) wrote the code in `624233bb` and `7e0d2697`. Dev #2 (2026-12-12, ALDER, board `B760 Pro RS/D4`) reviewed the diff against `31131898`, ran the baseline and the mutations, and wrote this record. No code changed in dev #2.

- **Files touched (code):** `tools/check-netflix-pause.ps1`, `tools/check-netflix-screens.ps1`, `tools/check-netflix-playback.ps1`, `tools/check-osk-netflix.ps1`, `tools/check-run-entries.ps1`, `tools/check-checks-module.ps1`; `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (DW-450 `done`, Update lines on DW-450 and DW-452). `git diff --stat 31131898f3b3bcd3f22e728289bbdc08613240ec HEAD -- tools` lists only these six files.
- **Design as planned:** `Get-NetflixStepReason` is removed from pause, screens and playback; their `Write-RunSteps` take `-StopText` and print a step with no result through `Write-UnfinishedSteps`. `Get-OskStepResults` takes the result and reason from `Get-StopReason`; `Write-OskSteps` prints steps with no result through `Write-UnfinishedSteps`. `Get-StopRuleCopies` and the cases `stop-reason-copies`, `stop-reason-copies-rule` and `playback-steps: ...` are new in `check-checks-module.ps1`. Exit codes, `VERDICT` lines and `Stop-CouldNotRun` calls did not change. `tools/MediaStation.Checks.psm1` and the other files of "Never" are untouched.
- **Texts with no row in `Get-StopReason` (kept as they are, now `FAIL`; for 6.22):** pause: `the gate has N tiles ...`, `the profile gate is still showing ...`, `a skip or next-episode button ...`, `no progress-card on /browse ...`, `no title with N s left ...`; screens: `the profile gate is still showing ...`, `no card with a jbv on /browse`; playback: `the gate has N tiles ...`, `the profile gate ...`, `no progress-card on /browse ...`; osk: `no results of /search within 20 s ...`, `F1/F4/F5/M1: ... (foreground lock)`, `M2: Ctrl+N opened no empty field ...`. Also for 6.22: `Stop-CouldNotRun` with no `-StepReason` is now `FAIL` (pause 10, screens 9, playback 7, osk 17 calls; they need a resource reason such as `no-hardware:moonlight-client`, `no-hardware:edge` or `no-profile`, as 6.2 proposed); the parts that did not run stay `NOT-APPLICABLE` with no reason; `Get-SuperviseStepReason` (`tools/check-supervise.ps1`) has its own texts outside the table and is not in the rule `stop-reason-copies`.
- **Case names:** base `31131898` vs branch (PowerShell 7): pause 304 -> 306, screens 34 -> 36, run-entries 269 -> 270, checks-module 227 -> 238; no base case is missing in the branch; no `CASE FAIL` line on either side. New cases are only those of Design Notes (pause and screens `steps: no cards within the wait` and `wiring: the run passes its stop text to Write-RunSteps`; `osk-steps/web: no pageHello in setup`; 9 `playback-steps:` cases, `stop-reason-copies`, `stop-reason-copies-rule`).
- **Mutations (all done on the working tree, then `git checkout --` of the file; `git status --short -- tools` empty after each):**
  1. screens `Write-RunSteps`, the `-Open` step after a stop text `NOT-APPLICABLE` with no reason -> `CASE FAIL steps: no cards within the wait` (and `the limit screen in step 5`, `no session at the start`), exit 1, `SELFTEST FAIL: 3 of 36`. Log `6.3-dev-2-mut-m1.log`.
  2. osk `Get-OskStepResults`, the `StoppedIn` step `NOT-APPLICABLE` with no reason -> `CASE FAIL osk-steps/web: no pageHello in setup` (and the limit, session and `another not applicable stop` cases), exit 1. Log `6.3-dev-2-mut-m2.log`.
  3. `Get-StopRuleCopies`, the check of function names off (`if ($false)`) -> `CASE FAIL stop-reason-copies-rule`. Run together with 4, exit 1, `FAILED: 2 problem(s)`. Log `6.3-dev-2-mut-m3m4.log`.
  4. playback final call without `-StopText` -> `CASE FAIL playback-steps: wiring: the run passes its stop text to Write-RunSteps` (same run as 3).
  5. pause `$unfinishedReason` of a run with no stop text made `'lock'` (the module does not give a `COULD-NOT-RUN` with no reason, so a fixed reason stands for the old behaviour) -> `CASE FAIL steps: run aborted in step 6` and `steps: run aborted in setup` (and the others with no stop text), exit 1. Log `6.3-dev-2-mut-m5.log`.
- **Gate:** the gate run of dev #1 (`6.3-dev-test-9.log`, 2026-12-12 20:03) ran on `7e0d2697`. No code changed after it (the working tree differs only in this plan), so the gate was not run again.
- **Deferred:** none. No finding of medium or high severity; the plan's `deferred` list is `[]` and dev #2 added no entry to `deferred-work.md`. The follow-ups for 6.22 are under `Open` of the handoff and in the Update lines of DW-450 and DW-452.

## Plan Change Log

## Review Triage Log

### 2026-12-12 — Review pass
- verdicts: 28 findings — high 0, medium 0, low 17, false 11, maybe-false 0
- findings (blind-hunter 1-13, edge-case-hunter 14-20, verification-gap 21-24, intent-alignment 25-28):
  - `[false]` `[reject]` 1. `Write-OskSteps` calls `Get-StopReason` on empty text — `Get-StopReason` has `-Text` default `''` and returns `FAIL` with reason `''` for it (module line 1699); no throw, and `Get-OskStepResults` guards the same call.
  - `[false]` `[reject]` 2. A `NOT-APPLICABLE` row would give the open step `NOT-APPLICABLE` and the later steps `COULD-NOT-RUN` — the only such row (`the stream host does not answer on port`) is produced by `check-audio-tiles.ps1` only (git grep); none of the four checks can print it.
  - `[false]` `[reject]` 3. Real not-applicable stops (foreground lock, `no title with N s left`) now print `FAIL` while `VERDICT` says not applicable — this is Design Notes decision 5 and the intent's I/O matrix (rows "tekst bez wiersza"); the texts are named for 6.22 in DW-450/DW-452 Update and in the handoff.
  - `[false]` `[reject]` 4. Aborted and no-reason runs now print `FAIL` where they printed `COULD-NOT-RUN` — the intent's matrix rows "przerwany bieg" and "przed biegiem, bez powodu" ask for exactly this; the gate (`GATE PASS`, `MAP gap=0`) read the STEP lines of all checks.
  - `[low]` `[reject]` 5. DW-450 is `done` while the Update lists work for 6.22 — Design Notes set `status: done 2026-12-12` for the text part and name the rest in the Update; a fix would change the plan's decision.
  - `[low]` `[reject]` 6. The comment of `stop-reason-copies` says "no check keeps a copy" while `Get-SuperviseStepReason` is outside the rule — the gap is named in the DW-452 Update and in the handoff; wording only.
  - `[low]` `[reject]` 7. The copy detector sees only `.StartsWith('<const>')`, not `-like`, `-match`, `.Contains` — all seven removed copies used `StartsWith`; the three shapes are the ones the intent names (R1-R3); adding branches is more than a direct correction.
  - `[low]` `[reject]` 8. Prefix extraction takes `[0]` of the string constants and the floors 10/20 are fixed numbers — a non-constant prefix would make the rule fail, not pass, and the floors are there to fail loudly when the scope shrinks.
  - `[low]` `[reject]` 9. The playback wiring case compares the source text of `-StopText` — Design Notes ask for exactly that text; a change of the call must change the case.
  - `[false]` `[reject]` 10. `Write-RunSteps` and `Write-OskSteps` make a local ledger when `-Ledger` is empty — the plan's "Always" asks for it (pattern of 6.2); the self-tests call `Write-RunSteps` with a ledger, and the module's guard of one line per step still runs in `check-checks-module`.
  - `[low]` `[reject]` 11. `-Reason` of `Get-OskStepResults` is not read any more — "Never" forbids changing the facts of `Write-OskSteps` and the parameter list; harmless.
  - `[low]` `[reject]` 12. Test gaps (empty `-Open` with a stop text, `no cdpConnected within`, repeated limit literal) — `no cdpConnected within` has the same table row type as the tested `no pageHello within`; not a defect of the change.
  - `[false]` `[reject]` 13. Per-step `if ContainsKey ... else Write-UnfinishedSteps` is repeated — the L0 guard (`tools/test-coverage-map.ps1`) needs one constant `Write-StepResult -Id '<step>'` per step and the plan's "Always" gives the pattern.
  - `[low]` `[reject]` 14. Same root as 7 (other operators and `StartsWith($variable)` escape the rule) — see 7.
  - `[low]` `[reject]` 15. `Write-StepResult -Result:'NOT-APPLICABLE'` (colon form) or positional arguments escape the rule — no check writes them so; the style of the repo is the named form.
  - `[low]` `[reject]` 16. A check with no top-level `$Steps` is not scanned — the L0 guard reads the same top-level `$Steps`; a check without it prints no STEP lines.
  - `[false]` `[reject]` 17. Same root as 2 (NOT-APPLICABLE row, later steps COULD-NOT-RUN) — see 2.
  - `[low]` `[reject]` 18. The `Message` of `Get-StopReason` for an unknown text is dropped — the text of the stop is printed in `VERDICT` and `Evidence`; a new note line adds output for no reader.
  - `[false]` `[reject]` 19. Same root as 3 (STEP `FAIL` while the exit code is 2) — see 3.
  - `[low]` `[reject]` 20. Claim of the rule is wider than its scope — same root as 6.
  - `[low]` `[reject]` 21. The rule misses `-like`, `-match`, `.Contains` and the `Pattern` row — same root as 7.
  - `[false]` `[reject]` 22. Early stops with no text now print `FAIL` and not `COULD-NOT-RUN` — the intended change (matrix); see 4.
  - `[low]` `[reject]` 23. A `-Reason` passed with a stop text that has no row is ignored — the four real calls never pass both; no reader of the output sees it.
  - `[low]` `[reject]` 24. `Get-SuperviseStepReason` is outside the rule — Design Notes decision 4; named in the DW-452 Update and in the handoff for 6.22.
  - `[low]` `[reject]` 25. The wiring cases check the text of the call, not that `$script:notApplicable` holds the stop text — verified: pause sets `''` at start and `$Reason` in `Stop-NotApplicable` (`check-netflix-pause.ps1:1758`, `:1787`); osk call sites are unchanged.
  - `[false]` `[reject]` 26. The tests run the step-writing functions on fake facts, not a live run — live checks are off; the plan's evidence is the self-tests, the AST wiring cases and the `entry/` runs of `check-run-entries.ps1`.
  - `[false]` `[reject]` 27. STEP and `VERDICT` can disagree — same root as 3.
  - `[low]` `[reject]` 28. Some case names carry old wording (`another not applicable stop`) — "Never" forbids renaming existing cases.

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

**Record of commands (dev #2, ALDER; logs in `%TEMP%\mediastation-briefs\`; all on commit `7e0d2697edf6d4d5dcefc8cc2f431702c3f2145b`, the code of the branch; the index of dev #1 is `6.3-dev-test-index.txt`):**

| # | Command | Exit | Log |
|---|---------|------|-----|
| 1 | `pwsh ... -File tools/check-netflix-pause.ps1 -SelfTest` | 0 | `6.3-dev-test-1.log` |
| 2 | `powershell.exe ... -File tools/check-netflix-pause.ps1 -SelfTest` (5.1) | 0 | `6.3-dev-test-2.log` |
| 3 | `pwsh ... -File tools/check-netflix-screens.ps1 -SelfTest` | 0 | `6.3-dev-test-3.log` |
| 4 | `powershell.exe ... -File tools/check-netflix-screens.ps1 -SelfTest` (5.1) | 0 | `6.3-dev-test-4.log` |
| 5 | `pwsh ... -File tools/check-run-entries.ps1` | 0 | `6.3-dev-test-5.log` |
| 6 | `powershell.exe ... -File tools/check-run-entries.ps1` (5.1) | 0 | `6.3-dev-test-6.log` |
| 7 | `pwsh ... -File tools/check-checks-module.ps1 -NoDesktop` | 0 | `6.3-dev-test-7.log` |
| 8 | `powershell.exe ... -File tools/check-checks-module.ps1 -NoDesktop` (5.1) | 0 | `6.3-dev-test-8.log` |
| 9 | the same four checks (PowerShell 7) on `31131898` in a `git worktree add` in `%TEMP%` (removed after) | 0, 0, 0, 0 | `6.3-dev-2-base-1.log`, `-base-3.log`, `-base-5.log`, `-base-7.log` (index `6.3-dev-2-base-index.txt`) |
| 10 | `git grep -nE "Get-(Netflix\|Audio\|Smoke)StepReason\|StartsWith\('(the Netflix limit screen is showing\|limit was seen\|no Netflix session)" -- 'tools/check-*.ps1' tools/check-netflix-dpad tools/check-osk-netflix` | 1 (empty output) | none |
| 11 | `tools/run-gates.ps1` (background, 45 min or more; run by dev #1, 2026-12-12 20:03) | `GATE PASS` | `6.3-dev-test-9.log` |
| 12 | `git diff --stat 31131898f3b3bcd3f22e728289bbdc08613240ec HEAD -- tools` | 0 | six files: the checks of pause, playback, screens, osk-netflix, run-entries and checks-module |
| 13 | Mutations 1-5 (see Implementation Notes) | 1 each (red as expected) | `6.3-dev-2-mut-m1.log`, `-m2.log`, `-m5.log`, `-m3m4.log` |

- Gate: `DOTNET passed=6417 failed=0 skipped=0 desktopExcluded=110` (the `dotnet test --filter "Category!=Desktop"` of the gate, so it was not run alone), `MAP covered=33 live-only=252 gap=0`, `CHECKS runs=14 failed=0`. No red test in any run. The case-name check (9) found no case of the base missing in the branch.
- Live (not-applicable: live checks off): the live runs of `tools/check-netflix-playback.ps1`, `tools/check-netflix-pause.ps1`, `tools/check-netflix-screens.ps1` and `tools/check-osk-netflix.ps1` (three `-Target` scenarios) with the `STEP` lines of the table: `not-applicable`, reason `live checks off`.

## Auto Run Result

Etap dev #2 `bmad-build-auto` (`epic-zywy-bieg-raz-na-epike/6.3 full`), maszyna ALDER, 2026-12-12. Status: `built`. Kod z dev #1 (`624233bb`, `7e0d2697`); dev #2 nie zmienił kodu. Ten blok zastępuje blok etapu planu (`ready-for-dev`).

- **Zmiana:** pause, screens, playback i osk-netflix biorą wynik i powód tekstu zatrzymania z `Get-StopReason`; krok bez wyniku drukuje `Write-UnfinishedSteps`. Porażka produktu (`no cards within`, `no pageHello within`) daje `FAIL`, limit i brak sesji dają `COULD-NOT-RUN limit` / `no-session`. Kopie reguły (`Get-NetflixStepReason`, blok `$code` osk) usunięte; reguła AST `stop-reason-copies` z przypadkiem ujemnym `stop-reason-copies-rule` pilnuje. DW-450 `done`, DW-452 z linią Update.
- **Pliki:** `tools/check-netflix-pause.ps1`, `check-netflix-screens.ps1`, `check-netflix-playback.ps1`, `check-osk-netflix.ps1` (kod, nagłówki, self-testy), `check-run-entries.ps1` (oczekiwania `osk-steps/`, `entry/`), `check-checks-module.ps1` (`playback-steps:`, `stop-reason-copies`, `stop-reason-copies-rule`), `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (DW-450, DW-452).
- **Przegląd (thorough, 4 soczewki, 28 ustaleń):** high 0, medium 0, low 17, false 11. Poprawek: 0. Odroczone: 0. Odrzucone: wszystkie 28, każde z powodem w `## Review Triage Log` (najczęstsze: wąski detektor reguły to sprawa poza trzema kształtami z intencji, FAIL przy VERDICT not applicable to decyzja 5, kopia w `Get-SuperviseStepReason` opisana w DW-452).
- **Zalecenie przeglądu niezależnego:** `followup_review_recommended: false` (zero poprawek).
- **Weryfikacja:** wszystkie komendy z `## Verification` z kodem 0 (`check-*` w PowerShell 7 i 5.1), `git grep` pusty, nazwy przypadków bazy `31131898` ⊂ nazwy gałęzi, pięć mutacji czerwonych i cofniętych, `GATE PASS` (`DOTNET passed=6417 failed=0`, `MAP covered=33 live-only=252 gap=0`) na kodzie `7e0d2697`. Pozycje żywe: `not-applicable`, powód `live checks off`. Rekord w `## Verification` i `## Implementation Notes`.
- **Ryzyka resztkowe:** teksty bez wiersza w `Get-StopReason` dają `FAIL` przy `VERDICT not applicable` do czasu 6.22 (lista w Implementation Notes); detektor `stop-reason-copies` zna trzy kształty kopii (`StartsWith` ze stałą, nazwa funkcji, `NOT-APPLICABLE` bez powodu) i nie obejmuje `check-supervise.ps1`.