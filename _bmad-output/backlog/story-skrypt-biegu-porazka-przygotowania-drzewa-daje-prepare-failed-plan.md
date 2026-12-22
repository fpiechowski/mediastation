---
title: 'Skrypt biegu: porażka przygotowania drzewa daje `prepare-failed`, a dowód pozycji nazywa limit wywołania'
type: feature
ticket: '39'
created: '2026-12-22'
status: built
baseline_revision: '371cdfa3a143f5f3fd705ca58960481f7a914775'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Traces:** REQ-01, REQ-02, REQ-03, REQ-04, REQ-05, REQ-06, REQ-07 (ticket backlog-39, `covers: []`; źródło DW-521, AD-22 „Wyniki i powody skryptu biegu”, punkty „Porażka przygotowania drzewa biegu” i „Limit wywołania”)

**Problem:** Każda porażka kroku 4 AD-21 (worktree biegu, `git clean`, kroki budowy, publish bez `MediaStation.exe`, inny HEAD, obcy folder) daje każdej pozycji `could-not-run no-build`. Lead nie ponawia `no-build`, więc chwilowy stan maszyny daje ticket naprawczy na każdą pozycję. Check zatrzymany limitem wywołania daje `no-step-line`, a `evidence` pozycji nie nazywa limitu.

**Approach:** Pipeline (`report.ps1`) daje przy porażce `-Prepare` nowy powód skryptu `prepare-failed`; `no-build` zostaje tylko powodem linii `STEP`. Reguła kroku bez linii (`plan.ps1`) dopisuje do `evidence` limit wywołania, gdy linie wywołania mają notę limitu z `Invoke-LiveRunProcess`. Self-test dostaje przypadki obu reguł i dwie nowe mutacje `-BreakRule`.

## Boundaries & Constraints

**Always:**
- Ranga wyników (`fail` > `could-not-run` > `excluded` > `not-applicable` > `pass`), reguła `excluded` (DW-522) i kolejność kroków AD-21 zostają bez zmiany.
- Lista powodów kroku `$script:StepReasons` i `Get-StepLineProblems` w `tools/MediaStation.Checks.psm1` zostają bez zmiany; `prepare-failed` jest powodem skryptu, nie linii `STEP`.
- Limit wywołania (30 min) i limit kroku budowy (30 min) zostają.
- Wywołanie zatrzymane limitem dalej daje `could-not-run no-step-line` dla kroków bez linii; zmienia się tylko `evidence`.
- Tekst noty limitu ma jeden dom: funkcję w `plan.ps1`, którą woła `Invoke-LiveRunProcess` (`start.ps1`) i którą czyta reguła dowodu.
- Liczba przypadków `SELFTEST PASS: <n> cases` po zmianie nie jest mniejsza niż na bazie (`371cdfa3`).

**Never:**
- Żaden żywy bieg: `tools/live-run.ps1` tylko z `-SelfTest`; żaden `tools/check-*.ps1` bez `-SelfTest`; żaden test `Category=Desktop`.
- Żadnej zmiany w AD-21/AD-22 (architektura), `.agents/skills/fp-lead-core/**`, `AGENTS.md`, `_bmad/custom/*`, `tools/MediaStation.Checks.psm1`, `tools/coverage-map.*`, `tools/run-gates.ps1`. Te teksty idą pod `Open` (REQ-07).
- Żadnego ponowienia w skrypcie: ponowienie `prepare-failed` to decyzja Leada.
- Żadnej zmiany powodu L5 (`no-test`) przy limicie wywołania L5: REQ-03 dotyczy wywołania checku.
- Diff mały: ticket 7.7 też zmienia `tools/live-run*`. Żadnych zmian stylu ani porządków poza zakresem.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| REQ-01 | krok budowy z kodem ≠ 0 | fałszywy `npm-ci` z `exit 1` | każda pozycja (także `desktop:`) `could-not-run prepare-failed`; `stop` z `phase: build`, `reason: prepare-failed`; `build` z `ok: false` i błędem `npm-ci ... exit code 1`; `evidence` ma `not run, the tree of the run was not built (` | dalsze kroki nie biegną; lock wraca |
| REQ-01 | krok budowy po limicie kroku | fałszywy krok z `TimedOut = $true` | jak wyżej; błąd `build` nazywa krok i `passed its time limit` | jak wyżej |
| REQ-01 | publish bez `MediaStation.exe` | `dotnet-publish` z `exit 0` i bez `exe` | jak wyżej; błąd `build` ma `MediaStation.exe` | żaden check nie startuje |
| REQ-01 | folder drzewa nie jest worktree | folder `tree` z obcym plikiem | jak wyżej; folder bez zmiany; żaden krok budowy nie biegnie | folder nietknięty |
| REQ-02 | dobre przygotowanie, check drukuje `STEP 1 COULD-NOT-RUN no-build` | fixture z dodatkowym checkiem i pozycją w mapie (commit w repo testowym) | ta pozycja `could-not-run no-build`; `build` z `ok: true`; brak zdarzenia `stop` | — |
| REQ-03 | check zatrzymany limitem wywołania | prawdziwy proces `check-fake-slow` (drukuje `STEP 1 PASS`, śpi 20 s), limit 0.15 min | `#1` `pass`; `#2` `could-not-run no-step-line`, `evidence` nazywa limit wywołania i `0.15 min` | drzewo procesu zatrzymane |
| REQ-03 | wywołanie skończone przed limitem | check bez linii `STEP`, bez noty limitu (w pamięci i `check-fake-echo`) | `could-not-run no-step-line`, `evidence` bez tekstu limitu | — |
| REQ-04 | bieg z porażką przygotowania | jak pierwszy wiersz REQ-01 | `report.json` `verdict` `could-not-run`; ostatnia linia `LIVE-RUN could-not-run <pełna ścieżka>\report.json`; kod 2 | — |
| REQ-04 | linia `STEP 1 COULD-NOT-RUN prepare-failed` | linie w pamięci | moduł odrzuca linię (`Get-StepLineProblems` ma problem); pozycja `fail bad-step-line` | — |
| REQ-06 | `-BreakRule prepare-failed` | porażka przygotowania daje znów `no-build` | dziecko self-testu: exit 1, `CASE FAIL start-build-step-fails-stops` | — |
| REQ-06 | `-BreakRule call-limit-evidence` | dowód bez nazwy limitu | dziecko self-testu: exit 1, `CASE FAIL no-step-line-names-the-call-limit` | — |

</intent-contract>

## Code Map

- `tools/live-run/report.ps1` -- `Invoke-LiveRunPipeline`: blok `-Prepare` (ok. :364-384). `:380` `$stopReason = 'no-build'` → `prepare-failed` (z mutacją `prepare-failed`: znów `no-build`). `$stopGate` (`:381`) zostaje: daje `evidence` `<key>: not run, the tree of the run was not built (<błąd>) (<powód>)` przez `New-LiveRunStoppedVerdict`. Komentarze `:263` i `:365` → `prepare-failed`. Zdarzenie `stop` bierze `$stopReason` (`:514`) bez zmiany kodu.
- `tools/live-run/plan.ps1` -- `Get-LiveRunStepVerdict` (`:148-181`, gałąź `absent` `:159`) i `Get-LiveRunItemResults` (gałąź pozycji bez `run`, `:266-275`): tu reguła dowodu limitu. `New-LiveRunStoppedVerdict` (`:204-217`) bez zmiany. Nagłówek `:22` (lista mutacji pliku) dostaje `call-limit-evidence`.
- `tools/live-run/start.ps1` -- `Invoke-LiveRunProcess` (`:219-222`) buduje notę limitu: ma wołać funkcję z `plan.ps1`. Komentarz nagłówka `:20-21` → `prepare-failed`. `Invoke-LiveRunPrepare` (`:345-398`) bez zmiany kodu: tekst błędu zostaje.
- `tools/live-run/l5.ps1` -- desktop: pozycje zatrzymane przez `New-LiveRunStoppedVerdict` (`:391-392`); bez zmiany. `:166` (`--no-build`) zostaje.
- `tools/live-run.ps1` -- pomoc: `:75` (część „The real run”) → `prepare-failed`; `:83`, `:110-116` lista mutacji i ich opis → dodać `prepare-failed` i `call-limit-evidence`; `ValidateSet` `-BreakRule` `:158`. Self-test: `Invoke-RuleCases` (`:533`, biegnie przy każdej mutacji; tu przypadki w pamięci); `New-LiveRunFakeStepRunner` (`:443-471`, dodać klucz `timedOut` spec); `Test-StartCaseWanted` (`:3018-3030`) i lista `:3252` → `prepare-failed`; przypadki startu `:3444-3500` (`start-foreign-tree-folder-is-no-build`, `start-build-step-fails-stops`, `start-publish-without-exe-is-no-build`); wzór przypadku na prawdziwym procesie i pipeline `process-runner-input-stop` (`:3640-3690`) i `Write-StartScript` (`:3207`, rodzaje `slow` i `echo`); `Invoke-BreakRuleCases` (`:3917-3931`). Trafienia `no-build`, które zostają: `:611`, `:613` (linia `STEP` checku), `:2910`, `:2938`, `:2960`, `:2991` (`dotnet test --no-build`).
- `tools/MediaStation.Checks.psm1` -- tylko do odczytu: `$script:StepReasons` `:2016`, `Get-StepLineProblems`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- wpis DW-521 (`:5549-5558`): `status: done 2026-12-22` i linia `Update`.

## Tasks & Acceptance

**Execution:**
- [x] `tools/live-run.ps1` -- najpierw testy (przed zmianą reguł): przypadki z macierzy, nazwy niżej; uruchomić `-SelfTest` na starej logice i zapisać czerwone `CASE FAIL` nowych i zmienionych przypadków -- dowód, że przypadki łapią starą regułę.
  - Każdy nowy przypadek używa `Add-IdleCase` (wyjątek ciała to problem przypadku, `:1548-1555`): na starej logice daje `CASE FAIL <nazwa>`, a nie wyjątek, który zatrzyma self-test.
  - `Invoke-RuleCases` (w pamięci): `no-step-line-names-the-call-limit` (linie z notą limitu jako tekst literalny, ten sam co `start.ps1:221`, np. `@('STEP 1 PASS', 'live-run: the call passed its time limit of 30 min; its process tree was stopped')`; osobna asercja, że `Format-LiveRunCallLimitNote -Minutes 30` daje ten sam tekst, w `try` przypadku: krok 2 `could-not-run no-step-line`, `evidence` ma `time limit of 30 min`; linie bez noty: `evidence` bez `time limit`; pozycja `covered` bez `run` z tymi liniami: to samo) i `prepare-failed-is-not-a-step-line-reason` (`Get-StepLineProblems -Lines @('STEP 1 COULD-NOT-RUN prepare-failed') -Steps @('1')` niepuste; pozycja z tą linią `fail bad-step-line`).
  - Start: zmienić `start-build-step-fails-stops` na `prepare-failed` (stop, pozycje) i dodać asercje REQ-04 (`report.verdict` `could-not-run`, ostatnia linia `^LIVE-RUN could-not-run .+report\.json$`, kod 2) i `evidence` pozycji `*not run, the tree of the run was not built (*npm-ci*`; przemianować `start-foreign-tree-folder-is-no-build` → `start-foreign-tree-folder-is-prepare-failed` i `start-publish-without-exe-is-no-build` → `start-publish-without-exe-is-prepare-failed` z oczekiwaniem `could-not-run prepare-failed` i `stop.reason` `prepare-failed`; dodać `start-build-step-time-limit-is-prepare-failed` (spec `npm-contracts` z `timedOut = $true`: kroki `npm-ci,npm-contracts`, błąd `*npm-contracts passed its time limit*`, pozycje `prepare-failed`) i `start-good-build-step-line-no-build-stays` (REQ-02, wzór commitu z `start-existing-tree-is-put-on-the-new-sha`).
  - Pipeline na prawdziwym procesie (tylko bez `-BreakRule`): `start-call-limit-names-the-limit-in-evidence` (wzór `process-runner-input-stop`: pozycje `check-fake-slow#1`, `check-fake-slow#2`, `check-fake-echo#1`; `New-LiveRunCheckInvoker -TimeoutMinutes 0.15`; fałszywe szwy bez `Peek`; `LIVE_RUN_FAKE_PIDFILE` ustawione i oddane; wnuk zatrzymany).
- [x] `tools/live-run.ps1` -- `New-LiveRunFakeStepRunner`: klucz `timedOut` spec daje `TimedOut = $true` -- przypadek limitu kroku bez prawdziwego czekania.
- [x] `tools/live-run/plan.ps1` -- dodać `Format-LiveRunCallLimitNote -Minutes` (dzisiejszy tekst noty z `start.ps1:221`, kultura niezmienna, format `0.####`) i `Get-LiveRunCallLimitText -Lines` (minuty z ostatniej noty, która pasuje do wzorca, albo `''`; przy `$script:LiveRunBrokenRule -ceq 'call-limit-evidence'` zawsze `''`); dopisać ` (the call passed its time limit of <m> min)` do `evidence` gałęzi `absent` w `Get-LiveRunStepVerdict` i do `evidence` `:275` (linie wywołań checku, które pozycja widziała) -- REQ-03 w jednym miejscu reguły.
- [x] `tools/live-run/start.ps1` -- nota limitu przez `Format-LiveRunCallLimitNote`; komentarz `:20-21` mówi `prepare-failed` -- jeden dom tekstu noty; REQ-05.
- [x] `tools/live-run/report.ps1` -- `:380` `prepare-failed` (mutacja `prepare-failed`: `no-build`); komentarze `:263`, `:365` -- REQ-01, REQ-05.
- [x] `tools/live-run.ps1` -- `ValidateSet` i pomoc (`:75`, `:83`, `:110-116`): nowe mutacje i `prepare-failed`; `Test-StartCaseWanted`: `'prepare-failed' → start-build-step-fails-stops`; lista `:3252` z `prepare-failed`; `Invoke-BreakRuleCases`: `'prepare-failed' = 'start-build-step-fails-stops'`, `'call-limit-evidence' = 'no-step-line-names-the-call-limit'` -- REQ-05, REQ-06.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-521: `status: done 2026-12-22`, linia `Update 2026-12-22 (auto), Dev (ticket backlog-39), ran on <maszyna>: zamknięty; <commit>; plan <ścieżka planu>` -- REQ-07.
- [x] plan -- lista trafień grep `no-build` (REQ-05) z decyzją każdego, liczba przypadków przed i po, dowody komend; zdania poza ticketem pod `Open` handoffu (lista w Design Notes 5).

**Acceptance Criteria:**
- REQ-01: WHEN przygotowanie drzewa biegu pada z kodem kroku ≠ 0, po limicie kroku, przez publish bez `MediaStation.exe` albo przez obcy folder drzewa, the live-run script shall dać każdej pozycji `could-not-run prepare-failed`, zdarzenie `stop` z `phase: build` i `reason: prepare-failed`, zdarzenie `build` z `ok: false` i błędem kroku, i `evidence` z tekstem `not run, the tree of the run was not built (`.
- REQ-02: WHEN przygotowanie się udaje i check drukuje `STEP <n> COULD-NOT-RUN no-build`, the live-run script shall dać tej pozycji `could-not-run no-build`.
- REQ-02: WHILE jakiekolwiek przygotowanie pada, the live-run script shall nie dawać żadnej pozycji powodu `no-build`.
- REQ-03: WHEN wywołanie checku zatrzymuje limit wywołania, the live-run script shall dać każdemu krokowi bez linii `STEP` `could-not-run no-step-line` z `evidence`, które nazywa limit wywołania i jego wartość w minutach.
- REQ-03: WHEN wywołanie checku kończy się przed limitem, the live-run script shall dać krokowi bez linii `evidence` bez tekstu limitu.
- REQ-04: WHEN bieg kończy się porażką przygotowania, the live-run script shall zapisać `report.json` z `verdict` `could-not-run`, wydrukować jako ostatnią linię `LIVE-RUN could-not-run <ścieżka report.json>` i wyjść z kodem 2.
- REQ-04: WHEN check drukuje `STEP <n> COULD-NOT-RUN prepare-failed`, the checks module shall odrzucić linię, a `git diff 371cdfa3 -- tools/MediaStation.Checks.psm1` shall być pusty.
- REQ-05: WHEN plan przechodzi grep `no-build` w `tools/live-run.ps1` i `tools/live-run/`, the plan shall pokazać każde trafienie z decyzją, a każde trafienie o porażce przygotowania shall mówić `prepare-failed`.
- REQ-06: WHEN self-test biegnie z `-BreakRule prepare-failed` albo `-BreakRule call-limit-evidence`, the self-test shall dać exit 1 i `CASE FAIL` przypadku tej reguły, a pełny `-SelfTest` shall mieć `CASE PASS break-rule-prepare-failed-is-red` i `CASE PASS break-rule-call-limit-evidence-is-red` i co najmniej tyle przypadków, ile na bazie.
- REQ-07: WHEN ticket się kończy, `deferred-work.md` shall mieć dla DW-521 `status: done 2026-12-22` i odnośnik do ticketu backlog-39, a handoff shall wymienić pod `Open` zdania poza ticketem z Design Notes 5.

## Implementation Notes

Dev, ran on ALDER (B760 Pro RS/D4, model B760 Pro RS/D4, Windows 11 Home), 2026-12-22, base `371cdfa3`. Code commit `b5ffa617e8752d024755f5a01d852fef0be2bc2c`.

- Order: first the cases (red on the old logic, log `backlog-39-dev-test-3.log`), then the rules (green, `backlog-39-dev-test-4.log`).
- Files touched: `tools/live-run.ps1` (help, `ValidateSet`, fake step runner key `timedOut`, 2 rule cases, 3 changed and 2 new start cases, 1 new process case, `Test-StartCaseWanted`, `Invoke-StartCases`, `Invoke-BreakRuleCases`), `tools/live-run/plan.ps1` (`Format-LiveRunCallLimitNote`, `Get-LiveRunCallLimitText`, evidence of the `absent` branch and of the item with no `run`), `tools/live-run/start.ps1` (the note comes from `Format-LiveRunCallLimitNote`; header comment), `tools/live-run/report.ps1` (`prepare-failed`, mutation, 2 comments), the DW file (DW-521 `status: done 2026-12-22`, one `Update` line), this plan.
- Decision (auto, 2026-12-22): the case `prepare-failed-is-not-a-step-line-reason` and the case `start-good-build-step-line-no-build-stays` are green on the old logic too. They guard rules that must not change (REQ-02, REQ-04), so they are not in the red list.
- Decision (auto, 2026-12-22): the case `no-step-line-names-the-call-limit` is red on the old logic by an exception inside `Add-IdleCase` (the function `Format-LiveRunCallLimitNote` does not exist there), reported as `CASE FAIL <name>`. The case `start-call-limit-names-the-limit-in-evidence` is red by an assertion on the evidence text.
- Decision (auto, 2026-12-22): `Get-LiveRunCallLimitText` reads the last note of the lines (a call has one note). The text added to the evidence is ` (the call passed its time limit of <m> min)`.
- Decision (auto, 2026-12-22): the L5 reason `no-test` for a limited L5 call is unchanged (Boundaries).
- Case count: base 232 (log `backlog-39-dev-test-1.log`: 231 PASS and 1 FAIL, `l5-dotnet-real-command-runs-under-mtp`, because the test projects were not built yet); after the change 239 (`SELFTEST PASS: 239 cases`, pwsh 7 and Windows PowerShell 5.1). The 7 new cases: `no-step-line-names-the-call-limit`, `prepare-failed-is-not-a-step-line-reason`, `start-build-step-time-limit-is-prepare-failed`, `start-good-build-step-line-no-build-stays`, `start-call-limit-names-the-limit-in-evidence`, `break-rule-prepare-failed-is-red`, `break-rule-call-limit-evidence-is-red`. Three cases changed their names or their expectation: `start-build-step-fails-stops`, `start-foreign-tree-folder-is-prepare-failed` (was `-is-no-build`), `start-publish-without-exe-is-prepare-failed` (was `-is-no-build`).
- REQ-05, grep `no-build` in `tools/live-run.ps1` and `tools/live-run/` after the change, with the decision of each hit:
  - `tools/live-run.ps1:75` (help, "The real run"): changed to `prepare-failed`; the text says that `no-build` stays the reason of a STEP line.
  - `tools/live-run.ps1:116` (help, `-BreakRule` list): `prepare-failed (... gives `no-build` again)`; this describes the mutation, stays.
  - `tools/live-run.ps1:614`, `:616` (cases `line-pass-and-fail-have-no-reason`, `line-reasons-of-the-module`): the STEP line `no-build` of a check; stays.
  - `tools/live-run.ps1:2945`, `:2973`, `:2995`, `:3026` (L5 `dotnet test --no-build`): the option of `dotnet`; stays.
  - `tools/live-run.ps1:3501` (comment of `start-build-step-fails-stops`): describes the mutation `prepare-failed`; stays.
  - `tools/live-run.ps1:3563`-`:3578` (case `start-good-build-step-line-no-build-stays`): REQ-02, the STEP line of a check; stays.
  - (Line numbers of this list are those of commit `5ae0c5db`, after the review patches.)
  - `tools/live-run/l5.ps1:166` (`--no-build` of `dotnet test`): stays.
  - `tools/live-run/report.ps1:380`, `:381`: the mutation `prepare-failed` gives `no-build` again; stays. The comments at old `:263` and `:365` now say `prepare-failed`.
  - `tools/live-run/start.ps1:21`: now says `prepare-failed`, and that `no-build` stays the reason of a STEP line.
  - The old hits `tools/live-run.ps1:3444`-`:3497` (cases of the start) and `tools/live-run/start.ps1:20` are changed to `prepare-failed`.
- `git diff 371cdfa3 -- tools/MediaStation.Checks.psm1 tools/coverage-map.json tools/coverage-map.schema.md tools/run-gates.ps1 .agents AGENTS.md _bmad/custom` is empty (checked at the end of the run, see Verification).

## Plan Change Log

## Review Triage Log

### 2026-12-22 — Review pass
- verdicts: 21 findings — high 0, medium 0, low 15, false 6, maybe-false 0
- lenses: Blind Hunter (9), Edge Case Hunter (6), Verification Gap (0 gaps, 2 other), Intent Alignment (4 divergences). Diff reviewed: `git diff 371cdfa3 -- tools _bmad-output/initiative-mediastation-mvp/deferred-work.md` at `74ee818f`. Patches in `b5293f23`.
- findings:
  - `[false]` `[reject]` BH1 AD-22, AD-21 and `references/live-run.md:29` stay stale, nothing tracks it — the Boundaries of the ticket put these texts outside it; REQ-07 makes the plan hand them to the Lead under `Open` (Design Notes 5), and that list is in the handoff.
  - `[false]` `[reject]` BH2 Lead handling of `prepare-failed` is undefined — `fp-lead-core` `references/live-run.md` already knows `prepare-failed` (ticket References); the Lead text is outside the ticket.
  - `[false]` `[reject]` BH3 other consumers of the reason are not checked — `git grep prepare-failed` and `'no-build'` in `tools/` outside the live-run files: the only hits are the checks module list and the STEP lines of the checks; no code reads the stop reason of the script. `start-good-build-step-line-no-build-stays` and `line-reasons-of-the-module` pin that `no-build` stays a STEP reason.
  - `[low]` `[reject]` BH4 the limit text is not attributed to one invocation of a check with many invocations (root cause A, with ECH1 and VG2) — real only for a `covered` item whose check has two invocations of which one hit the limit (rare: the limit is 30 min); the result and the reason stay right. Not worth the extra per-invocation bookkeeping.
  - `[low]` `[patch]` BH5 the text of the note has a formatter and a regex, with no round-trip case — patched: the case `no-step-line-names-the-call-limit` now reads the output of `Format-LiveRunCallLimitNote` with `Get-LiveRunCallLimitText` and compares the text (`b5293f23`).
  - `[low]` `[reject]` BH6 `call-limit-evidence` is proven by the in-memory case only, the real-process case has no mutation — REQ-06 asks for one red case per mutation, as `build-stop` and `call-limit` have; the real-process case was red on the old logic (log `backlog-39-dev-test-3.log`).
  - `[low]` `[patch]` BH7 the real-process case is timing-sensitive (limit 9 s, `STEP 1 PASS` must come first) (root cause B, with ECH4) — patched: the limit is 0.25 min (15 s); the check sleeps 20 s, so the stop still comes before its end (`b5293f23`).
  - `[low]` `[reject]` BH8 "another HEAD" and the other preparation failures have no case of their own, the mutation is shown by one case — all failures go through the one assignment of the stop reason in `report.ps1`; REQ-01 lists four causes and each has a case.
  - `[low]` `[reject]` BH9 small points: order of the names in `ValidateSet` and help (cosmetic), no other reference to the renamed cases (checked: none outside `_bmad-output`, which keeps history), story status not changed (the Leads own it) — nothing to fix.
  - `[low]` `[reject]` ECH1 evidence merges the lines of all invocations of a `covered` item's check (root cause A) — see BH4.
  - `[low]` `[reject]` ECH2 on a tie `Get-LiveRunWorst` takes the first verdict, so the limit text of a later invocation is lost — the tie rule is old (AD-22: the first one wins); the item still has `could-not-run no-step-line`, and its evidence names the first invocation.
  - `[low]` `[reject]` ECH3 a check can print the note text itself and forge the limit text — only the evidence of a step that has no STEP line changes; no result or reason depends on it.
  - `[low]` `[patch]` ECH4 the real-process case is timing-sensitive (root cause B) — see BH7.
  - `[false]` `[reject]` ECH5 `needsPerson` items do not get `prepare-failed` — the `needsPerson` rule (`not-applicable needs-person`) is old and AD-22's; this change does not touch it.
  - `[low]` `[reject]` ECH6 the header of `start.ps1` does not list `prepare-failed` — the header lists the rules whose code is in `start.ps1`; the rule `prepare-failed` is in `report.ps1`, and `call-limit-evidence` is in `plan.ps1` (its header lists it now).
  - `[low]` `[reject]` VG1 the same as ECH6 (stale rule list in `start.ps1:7`).
  - `[low]` `[reject]` VG2 the same as BH4 (limit text of a `covered` item with many invocations).
  - `[low]` `[reject]` IA1 "another HEAD" is covered by construction, with no case — see BH8.
  - `[false]` `[reject]` IA2 the step time limit case uses a fake `timedOut`, not the real runner — the real runner limit is pinned by `process-runner-call-limit`; the ticket keeps the 30 min limit and a case with a real 30 min wait is not possible.
  - `[low]` `[reject]` IA3 `call-limit-evidence` is caught by the in-memory case only — see BH6.
  - `[false]` `[reject]` IA4 the plan facts (grep list, machine, `Open` list, gate and self-test results) are not in the diff — the plan is the claims file and was left out of the diff on purpose; the facts are in `## Implementation Notes` and `## Verification`.

## Design Notes

Maszyna planu: ALDER (`B760 Pro RS/D4`, model `B760 Pro RS/D4`, Windows 11 Home), 2026-12-22.

1. **Powód i dowód (2026-12-22 (auto)).** `prepare-failed` zastępuje `no-build` tylko w `report.ps1:380`. `$stopGate` zostaje, więc `evidence` pozycji to dalej `<key>: not run, the tree of the run was not built (<błąd>) (prepare-failed)`. „`evidence` zaczyna się od `the tree of the run was not built`” (REQ-01) czytamy jako: część po `<key>: not run, ` zaczyna się od tego tekstu, jak dziś. Kod `Invoke-LiveRunPrepare` się nie zmienia: wszystkie porażki kroku 4 (także `git cannot list`, `checkout`, `clean`, `worktree add`, inny HEAD, wyjątek `-Prepare`) idą przez tę jedną gałąź.
2. **Nota limitu ma jeden dom (2026-12-22 (auto)).** `plan.ps1` jest dot-source'owany przed `start.ps1`, więc funkcja noty jest w `plan.ps1`. Wzór czytania: `^live-run: the call passed its time limit of ([0-9]+(?:\.[0-9]+)?) min; its process tree was stopped$` (ordinal, `-cmatch`). Przykład `evidence`: `tools/check-fake-slow.ps1: no STEP 2 line (the call passed its time limit of 0.15 min)`. Linia `live-run:` nigdy nie zaczyna się od `STEP`, więc nie zmienia oceny kroków.
3. **Mutacje (2026-12-22 (auto)).** Nazwy: `prepare-failed` (reguła powodu) i `call-limit-evidence` (reguła dowodu), wzór `build-stop`, `call-limit`. `prepare-failed` czerwieni `start-build-step-fails-stops` (przypadek reguły kroku 4; `build-stop` czerwieni go innym tropem, dwa klucze na jeden przypadek są dozwolone). `call-limit-evidence` czerwieni przypadek w pamięci w `Invoke-RuleCases`, który biegnie przy każdej mutacji, więc dziecko jest szybkie.
4. **Przypadek REQ-02 na dobrym przygotowaniu.** Przypadek dopisuje w repo testowym fixture'u `tools/check-fake-nobuild.ps1` (`'STEP 1 COULD-NOT-RUN no-build'`) i pozycję `check-fake-nobuild#1` do `tools/coverage-map.json`, potem commit (wzór `start-existing-tree-is-put-on-the-new-sha`). `New-LiveRunTestRepo` się nie zmienia, więc sekwencja zdarzeń `start-full-run-on-fakes` zostaje.
5. **Teksty poza ticketem (REQ-07, do `Open`).** Zdania, które po tym tickecie są nieaktualne albo mówią „do zmiany DW-521”: architektura `architecture-mediastation.md` `:1226` („dziś powód `no-build`; decyzja DW-521…”), `:1269` („Porażkę kroku 4 … Lead ponawia jak `busy` (decyzja DW-521)” — dopisać nazwę `prepare-failed` do listy powodów ponowienia), `:1340` („Dziś ten powód daje też każdej pozycji porażka kroku 4 … To zmienia DW-521”), `:1344` (zdania „Zmianę kodu … robi DW-521 przed pierwszym biegiem …” i „Do tej zmiany Lead czyta `could-not-run no-build` …”), `:1345` („a DW-521 dopisuje go do `evidence` pozycji”), `:1594` („przed `live_run = true` zostaje zmiana kodu DW-521”); `.agents/skills/fp-lead-core/references/live-run.md:29` („until DW-521 is built the script still shows this failure as `no-build`”). Właściciele: Winston (architektura), Process Lead (`references/live-run.md`). Ticket ich nie zmienia.
6. **REQ-05, trafienia grep `no-build` na bazie (do potwierdzenia po zmianie).** `tools/live-run.ps1:75` zmiana; `:611`, `:613` zostają (linia `STEP`); `:2910`, `:2938`, `:2960`, `:2991` zostają (`dotnet test --no-build`); `:3444-3497` zmiana (przypadki); `tools/live-run/start.ps1:20`, `:21` zmiana; `tools/live-run/report.ps1:263`, `:365`, `:380` zmiana; `tools/live-run/l5.ps1:166` zostaje (`--no-build`). Po zmianie dev wpisuje wynik nowego grepa i decyzję każdego trafienia do Implementation Notes.

## Verification

Bieżąca maszyna: zapisać wynik `powershell -NoProfile -Command "$env:COMPUTERNAME; (Get-CimInstance Win32_BaseBoard).Product; (Get-CimInstance Win32_ComputerSystem).Model"` (plan: ALDER). Pełne wyjście każdej komendy do `%TEMP%\mediastation-briefs\backlog-39-<etap>-test-<k>.log`; w planie: komenda, kod wyjścia, commit, ścieżka logu, nazwy czerwonych przypadków.

**Commands:**
- `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` na bazie `371cdfa3` (przed zmianą) -- expected: `SELFTEST PASS: <n> cases`; `<n>` to liczba bazowa.
- `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` z nowymi przypadkami na starej logice -- expected: exit 1; `CASE FAIL` dla `no-step-line-names-the-call-limit`, `start-build-step-fails-stops`, `start-foreign-tree-folder-is-prepare-failed`, `start-publish-without-exe-is-prepare-failed`, `start-build-step-time-limit-is-prepare-failed`, `start-call-limit-names-the-limit-in-evidence`; asercje z nazwą przypadku, nie błąd składni.
- `dotnet build MediaStation.slnx` -- expected: exit 0.
- `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` -- expected: `SELFTEST PASS: <m> cases`, `<m>` ≥ `<n>`; są `CASE PASS break-rule-prepare-failed-is-red` i `CASE PASS break-rule-call-limit-evidence-is-red`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/live-run.ps1 -SelfTest` (Windows PowerShell 5.1) -- expected: `SELFTEST PASS: <m> cases`.
- `git diff 371cdfa3 -- tools/MediaStation.Checks.psm1 tools/coverage-map.json tools/coverage-map.schema.md tools/run-gates.ps1 .agents AGENTS.md _bmad/custom` -- expected: pusty.
- `git grep -n "no-build" -- tools/live-run.ps1 tools/live-run/` -- expected: tylko trafienia linii `STEP` checku i `dotnet test --no-build` (lista w Implementation Notes).
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref backlog-39` raz, w tle, limit ≥ 45 min, czekać na koniec w tej samej turze -- expected: ostatnia linia `GATE PASS`.

**Live (not-applicable: live checks off):**
- Pierwszy żywy bieg `tools/live-run.ps1 -Trigger backlog -Scope backlog` z `live_run = true` na drzewie, którego przygotowanie pada (np. plik w `%LOCALAPPDATA%\MediaStation\live-runs\tree` trzymany przez proces): pozycje `could-not-run prepare-failed`, zdarzenie `stop` `reason: prepare-failed` -- `not-applicable`, powód `live checks off`.

### Dev record (commands run by the dev stage)

Machine: `powershell -NoProfile -Command "$env:COMPUTERNAME; (Get-CimInstance Win32_BaseBoard).Product; (Get-CimInstance Win32_ComputerSystem).Model"` gave `ALDER`, `B760 Pro RS/D4`, `B760 Pro RS/D4` (the development PC, Windows 11 Home). Logs are in `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\`.

| # | Command | Commit | Exit | Result | Log |
|---|---------|--------|------|--------|-----|
| 1 | `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` on the base | `82989712` (no code change; base `371cdfa3`) | 1 | 232 cases, 231 PASS, 1 FAIL: `l5-dotnet-real-command-runs-under-mtp` (the test projects were not built yet; not caused by this ticket) | `backlog-39-dev-test-1.log` |
| 2 | `dotnet build MediaStation.slnx` | `82989712` | 0 | 0 errors, 16 warnings (none in files of this ticket) | `backlog-39-dev-test-2.log` |
| 3 | `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest`, the new cases on the old logic | `82989712` + uncommitted cases | 1 | `SELFTEST FAIL: 6 of 239 cases`; red: `no-step-line-names-the-call-limit` (exception of the missing `Format-LiveRunCallLimitNote`, reported as CASE FAIL), `start-foreign-tree-folder-is-prepare-failed`, `start-build-step-fails-stops`, `start-publish-without-exe-is-prepare-failed`, `start-build-step-time-limit-is-prepare-failed`, `start-call-limit-names-the-limit-in-evidence` (assertions with the case name, no syntax error) | `backlog-39-dev-test-3.log` |
| 4 | `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` | `82989712` + uncommitted code (committed as `b5ffa617`) | 0 | `SELFTEST PASS: 239 cases`; `CASE PASS break-rule-prepare-failed-is-red`, `CASE PASS break-rule-call-limit-evidence-is-red` | `backlog-39-dev-test-4.log` |
| 5 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/live-run.ps1 -SelfTest` (Windows PowerShell 5.1) | `82989712` + uncommitted code (committed as `b5ffa617`) | 0 | `SELFTEST PASS: 239 cases` | `backlog-39-dev-test-5.log` |
| 6 | `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest`, after the review patches | `b5293f23` | 0 | `SELFTEST PASS: 239 cases` | `backlog-39-dev-test-6.log` |
| 7 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/live-run.ps1 -SelfTest`, after the review patches | `b5293f23` | 0 | `SELFTEST PASS: 239 cases` | `backlog-39-dev-test-7.log` |
| 8 | `pwsh -NoProfile -File tools/run-gates.ps1 -Ref backlog-39` (background, it waited for the gate mutex about 78 min, held by the gates of other tickets) | `5ae0c5db` | 0 | last line `GATE PASS`; 6878 s in all, the run itself about 1840 s; `DOTNET passed=6441 failed=0 skipped=0 desktopExcluded=110`; no red step | `backlog-39-dev-test-8.log` |
| 9 | `git diff 371cdfa3 -- tools/MediaStation.Checks.psm1 tools/coverage-map.json tools/coverage-map.schema.md tools/run-gates.ps1 .agents AGENTS.md _bmad/custom` | `5ae0c5db` | 0 | empty | — |
| 10 | `git grep -n "no-build" -- tools/live-run.ps1 tools/live-run/` | `5ae0c5db` | 0 | only the hits listed in `## Implementation Notes` | — |

- Case count: base 232, now 239 (not lower). No red test at the end.
- Matrix Test Audit: every row of the I/O matrix has a case that ran and passed in the runs 4 to 7: REQ-01 (`start-build-step-fails-stops`, `start-build-step-time-limit-is-prepare-failed`, `start-publish-without-exe-is-prepare-failed`, `start-foreign-tree-folder-is-prepare-failed`), REQ-02 (`start-good-build-step-line-no-build-stays`), REQ-03 (`start-call-limit-names-the-limit-in-evidence`, `no-step-line-names-the-call-limit`), REQ-04 (`start-build-step-fails-stops`, `prepare-failed-is-not-a-step-line-reason`), REQ-06 (`break-rule-prepare-failed-is-red`, `break-rule-call-limit-evidence-is-red`).

**Live (not-applicable: live checks off):**
- The first live run `tools/live-run.ps1 -Trigger backlog -Scope backlog` with `live_run = true` on a tree whose preparation fails: `not-applicable`, reason `live checks off`.

## Auto Run Result

Status: built

Dev stage (bmad-build-auto, route `full`, review `thorough`), ran on ALDER (B760 Pro RS/D4, Windows 11 Home), 2026-12-22, base `371cdfa3a143f5f3fd705ca58960481f7a914775`. Last commit at the gate: `5ae0c5db4f8f67cfeaba6263022c2150cabf46ed`.

**Summary.** A failed preparation of the run tree (a build step with exit code not 0 or past its time limit, a publish with no `MediaStation.exe`, a folder that is not a worktree, another HEAD, a throw of `-Prepare`) gives every item `could-not-run prepare-failed`; the `stop` event has `phase: build` and `reason: prepare-failed`; the report is `could-not-run`, the last line `LIVE-RUN could-not-run <report.json>`, exit 2. `no-build` stays the reason of a STEP line of a check. The evidence of a step with no STEP line names the call limit and its value (` (the call passed its time limit of <m> min)`) when the lines hold the note of the runner; the text of the note has one home, `Format-LiveRunCallLimitNote`. Two new mutations: `-BreakRule prepare-failed` and `-BreakRule call-limit-evidence`. DW-521 is `done 2026-12-22`.

**Files changed.**
- `tools/live-run/report.ps1`: the stop reason `prepare-failed`, the mutation, two comments.
- `tools/live-run/plan.ps1`: `Format-LiveRunCallLimitNote`, `Get-LiveRunCallLimitText`, the evidence of the two `no-step-line` branches, the header.
- `tools/live-run/start.ps1`: the runner takes the note from `Format-LiveRunCallLimitNote`; the header says `prepare-failed`.
- `tools/live-run.ps1`: help, `ValidateSet`, `timedOut` of the fake step runner, 7 new cases, 3 changed cases, the tables of the mutations.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: DW-521 `status: done 2026-12-22` and one `Update` line.
- this plan.

**Review (4 lenses, 21 findings).** Patches applied: 2 entries (3 findings: the round-trip case of the note, and the margin of the real-process case, `b5293f23`). Deferred: 0. Rejected: 18, with the reasons in `## Review Triage Log` (6 `false`, 12 `low`).

**Follow-up review recommendation:** `false` (no `high` patched, fewer than two `medium` patched; patched: 2 entries, both `low`).

**Verification performed.** See `### Dev record` under `## Verification`: self-tests green in pwsh 7 and Windows PowerShell 5.1 (239 cases, base 232), the new cases red on the old logic, both mutations red, `GATE PASS` on `5ae0c5db`. Every live item `not-applicable`, reason `live checks off`.

**Residual risks.**
- The evidence of a `covered` item whose check has several invocations joins their lines, so one stopped call can name the limit for the others (rejected as low, BH4).
- The real-process case waits 15 s for the limit; a very slow start of the check (over 15 s to print `STEP 1`) would make it red with no code fault.
- No live run was done (`live checks off`); the first live run with `live_run = true` shows the behaviour on a real machine.

**Open (for the Ticket Lead to pass up; REQ-07).** Texts outside the ticket that are now stale or say "do zmiany DW-521":
- Winston, `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` `:1226` ("dziś powód `no-build`; decyzja DW-521…"), `:1269` ("Porażkę kroku 4 … Lead ponawia jak `busy` (decyzja DW-521)": name `prepare-failed` in the list of reasons that the Lead retries), `:1340` ("Dziś ten powód daje też każdej pozycji porażka kroku 4 … To zmienia DW-521"), `:1344` ("Zmianę kodu … robi DW-521 przed pierwszym biegiem …" and "Do tej zmiany Lead czyta `could-not-run no-build` …"), `:1345` ("a DW-521 dopisuje go do `evidence` pozycji"), `:1594` ("przed `live_run = true` zostaje zmiana kodu DW-521").
- Process Lead, `.agents/skills/fp-lead-core/references/live-run.md:29` ("until DW-521 is built the script still shows this failure as `no-build`"); the same file can drop the reading of `no-build` with the evidence `the tree of the run was not built` as `prepare-failed`.
- `AGENTS.md`, `_bmad/custom/*`, the other files of `.agents/skills` and `tools/` do not name DW-521 (grep, 2026-12-22): they need no change for this ticket.
