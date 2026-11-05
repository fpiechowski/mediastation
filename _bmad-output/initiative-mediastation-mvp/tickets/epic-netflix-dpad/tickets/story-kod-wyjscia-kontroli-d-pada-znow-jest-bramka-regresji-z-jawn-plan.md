---
title: 'Story 7.26: D-pad check exit code is a regression gate again, with an explicit exclusion list'
type: 'chore'
ticket: '26'
created: '2026-11-05'
status: done
baseline_revision: 'f1713d3934803ac892e43d9cdcd66e791c350f23'
route: 'full'
route_source: 'auto'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: [oversized]
deferred:
  - summary: >-
      In one of 66 live runs of tools/check-netflix-dpad.ps1, step 13a let one keydown reach the page (OK on a card, then the Back key of input.json 400 ms later), so the hook did not swallow that key.
    evidence: |-
      Ran on UM760 2026-11-05, evidence netflix-dpad-evidence-20261105-221850: `[13] before-back-title: the page saw keydown x1`, exit 1. The step logged `injected ok on the card` at 22:26:19.274, `injected back, back-modal` at 22:26:19.682, then the problem at 22:26:21.868. None of the 65 other evidence folders has a "saw keydown" problem. The next two runs on the same code (20261105-222838 with -BreakStep 8, 20261105-223857) had no step-13 problem. This change touches only tools/, so the stray key comes from the product or the environment. It is not reproduced; a repeat of the run would settle the frequency.
    location: >-
      tools/check-netflix-dpad.ps1, step 13a (Assert-PageSilent before-back-title); product key hook
    severity: medium (unverified)
  - summary: >-
      The AGENTS.md rule on known red steps still gives "step 5 of tools/check-netflix-dpad.ps1, DW-96" as its example of a step named in the plan. The exclusion now lives in the script's `$ExcludedSteps` (steps 5-7 under DW-94), and DW-96 is done.
    evidence: |-
      AGENTS.md:16, the "Acceptance and verification" bullet: "A live check (`tools/check-*`) with a known red step is excluded from its verdict explicitly: name the step and its DW entry in the plan (e.g. step 5 of `tools/check-netflix-dpad.ps1`, DW-96) ...". Since 7.26, tools/check-netflix-dpad.ps1 holds the one list `$ExcludedSteps` with steps 5, 6 and 7 under DW-94, and DW-96 has status done. An agent that follows the bullet cites a closed DW and step 5 only, and may name the exclusion only in its plan instead of in the list. No open DW entry covers this bullet; DW-122, DW-124 and DW-125 cover the foreground.lock bullet. Found by blind-hunter and intent-alignment in the follow-up review of 7.26 (2026-11-06). The fix edits an agent-context file, so it is deferred.
    location: >-
      AGENTS.md:16
    severity: low
---

<intent-contract>

## Intent

**Problem:** Since entry 14, `tools/check-netflix-dpad.ps1` ends with code 1 on the same problems of steps 5–7 (DW-94: `right-settled`, `left-1/4/7`, `held arrow`, 3× `modal-closed`), so its exit code cannot show a new regression and every entry compared problem lists by hand (DW-96, retro F1, A1, A7).

**Approach:** One exclusion list in the script names each known red step (id, name, DW); every problem is attributed to the step it was raised in; problems of an excluded step still go to the evidence and the verdict as `excluded <step> <name> (DW-n)` but not into the exit code, and an excluded step without problems is reported `excluded-passed`. The verdict becomes a pure function covered by a Netflix-free self-test.

## Boundaries & Constraints

**Always:**
- The list lives in one place in the script and today holds exactly steps 5 (carousel), 6 (held arrow), 7 (modal), each with `DW-94`; entry 27 empties it, so an empty list must work.
- Code 0 = every non-excluded step passed. Codes 1 and 2 keep today's meaning and priority: any counted problem → 1; else `notApplicable` → 2; else `noGate` or `promptGaps` → 2, with each reason on its own line; else 0.
- A `run aborted` problem always counts, even when thrown inside an excluded step (later steps did not run). Problems outside steps 1–17 (setup, screenshot, cleanup, the final `Assert-NoProfileId`) always count.
- An excluded step that never started (abort before it) is reported `excluded <step> (DW-n): did not run`, not `excluded-passed`.
- No verdict line claims an excluded step passed; the PASS line names the excluded steps.
- Windows PowerShell 5.1 compatible, like the rest of `tools/`.

**Never:** change any assertion of steps 1–17, `Get-RunEntries` (8 identical copies guarded by `tools/check-run-entries.ps1`), `web/`, `src/`, or any other `tools/check-*` script; do not fix DW-94 (entry 27); do not parse problem messages to find their step.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Excluded with problems | problems only in steps 5–7 | `excluded 5 carousel (DW-94): <problem>` per problem; code 0 (or 2 for gate/prompt gaps) | — |
| Excluded passed | step 6 entered, no problem | `excluded-passed 6 held arrow (DW-94)` line; code unchanged | — |
| Counted problem | problem in step 8 (or `-BreakStep 8`) | `VERDICT FAIL`, counted list, excluded lines too; code 1 | — |
| Abort in excluded step | `run aborted` while step 7 current | counted; code 1 | — |
| Excluded not run | abort in step 3 | steps 5–7 reported `did not run`; code 1 | — |
| Gate gap only | `noGate` set, only excluded problems | `VERDICT not applicable`, reason on its own line; code 2 | — |
| Not applicable | `notApplicable` set, no counted problems | code 2 with the reason | — |
| Empty list | list `@()`, no problems | `VERDICT PASS`, no excluded lines; code 0 | — |
| Sub-step id | exclusion `13`, problem in `13e`; exclusion `1`, problem in `13` | first covered, second not | — |

</intent-contract>

## Code Map

- `tools/check-netflix-dpad.ps1:172-181` -- `param`: add test-only `-BreakStep` (`ValidatePattern '^(\d+[a-z]?\d*)?$'`): when `Enter-Step` enters that id, it raises `Problem "deliberately broken assertion (-BreakStep <id>)"`; a `-BreakStep` id never entered is a counted problem at the end.
- `:264` `$problems` (List[string]) -- becomes a list of records `{ step; message; abort }` (or a parallel step list); `:309` `Problem` attributes to `$script:currentStep` and prints `PROBLEM (excluded <id>, DW-n):` when the step is excluded; `:415` `Save-Evidence` and `:2884/:2895/:2902` direct `$problems.Add` go through the same record path (abort flagged at `:2884`; set the step to `cleanup` at the start of `finally`, `end` before `:2909`).
- `:1513,1528,1624,1651,1670,1699,1757,1895,1917,1935,1970,2238,2296,2483,2652,2810,2833` -- the `Note '=== N. title ==='` headers: replace each with `Enter-Step -Id 'N' -Title 'title'`, which prints the same line, sets the current step and records it as entered. A sub-step exclusion needs its own `Enter-Step` there and at the next sub-step; none today.
- Near `:264` -- the exclusion list, e.g. `$ExcludedSteps = @([ordered]@{ step = '5'; name = 'carousel'; dw = 'DW-94' }, ...)`, with a comment pointing at DW-94 and entry 27.
- `:2912-2942` -- verdict: replace with a call to a new pure function (e.g. `Get-DpadVerdict -Problems -Excluded -Entered -NotApplicable -NoGate -PromptGaps`) returning `code`, `status`, counted problems and excluded report lines; the script prints headline and lines, keeps the existing PASS sentence text, and exits with `code`. Step id matching (exclusion `e` covers id `i` when `i -eq e`, or `i` starts with `e` and `e` ends with a letter or the next char of `i` is a letter) lives in its own pure function. Neither function reads `$script:` state.
- `:2915` summary JSONL -- keep `problems` = counted; add `excluded` = `[{ step, name, dw, result: excluded|excluded-passed|not-run, problems[] }]`.
- `:1-170` help -- document the exclusion list, attribution, the exit codes and `-BreakStep`.
- `tools/check-run-entries.ps1` -- pattern for the self-test: AST extraction of functions by name, synthetic cases, `PASS/FAIL` per case, exit 0/1, no process started.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:853-858` -- DW-96.

## Tasks & Acceptance

**Execution:**
- [x] `tools/check-netflix-dpad.ps1` -- exclusion list, `Enter-Step`, step-attributed problems, `-BreakStep`, pure verdict functions, summary `excluded`, help text -- DW-96, A7.
- [x] `tools/check-dpad-verdict.ps1` (new) -- extracts the verdict and matching functions and the `$ExcludedSteps` assignment from the script's AST; runs every I/O matrix row as a case; also checks the script's list: each entry has `step` matching `^\d+[a-z]?\d*$`, a non-empty `name`, `dw` matching `^DW-\d+$` (empty list allowed); exit 0 only when all pass -- Netflix-free proof.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-96: `status: done 2026-11-05`, `resolution: ticket 7.26, exclusion list in tools/check-netflix-dpad.ps1`; DW-94 stays open.

**Acceptance Criteria:**
- Given the self-test, when `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-dpad-verdict.ps1` runs, then every case prints PASS and it exits 0, and it exits 1 when a case is made to fail.
- Given a full live run with steps 5–7 excluded, when it finishes, then it exits 0, or 2 with only `noGate`/`promptGaps` printed on their own lines, and the verdict lists steps 5–7 with DW-94 and each of their problems (or `excluded-passed`).
- Given a full live run with `-BreakStep 8`, when it finishes, then it exits 1 and the counted problems include the deliberate one of step 8.
- Given a live run cannot start (no Netflix session, `limit`, lock), when it is attempted, then the plan records not applicable with the reason and the self-test is the evidence.
- Given `tools/check-run-entries.ps1`, when it runs, then it still exits 0 (copies identical).

## Implementation Notes

Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), 2026-11-05.

- `tools/check-netflix-dpad.ps1`: `$ExcludedSteps` (steps 5 carousel, 6 held arrow, 7 modal, each `DW-94`) right before `$problems`, which now holds records `{ step, message, abort }`. `Add-ProblemRecord` is the one path: `Problem`, `Save-Evidence`, the abort of the catch (`-Abort`) and both `cleanup:` catches. The 17 `Note '=== N. title ==='` headers are `Enter-Step -Id 'N' -Title 'title'` (same printed line). The step is `setup` before step 1, `cleanup` from the start of `finally`, `end` after it (the `-BreakStep` leftover and the final `Assert-NoProfileId`). Pure `Test-StepCovered`, `Find-StepExclusion`, `Get-DpadVerdict` read no `$script:` state. Summary JSONL: `code`, `problems` = counted, `excluded` = `[{ step, name, dw, result, problems[] }]`.
- Decisions inside the boundaries:
  - The `did not run` line carries the name too (`excluded 5 carousel (DW-94): did not run`), like every other excluded line.
  - `Get-DpadVerdict -StoppedIn` (the step current in the catch): when the run stops inside an excluded step (abort or not applicable) that step is `excluded ...: the run stopped in this step` (or shows the abort message), never `excluded-passed`. The abort itself still counts.
  - Counted problems show their step: `[8] deliberately broken assertion (-BreakStep 8)`, also in `summary.problems`.
  - PASS line: with an empty list the sentence is byte-for-byte the old one. With exclusions it is one claim per step, a claim left out when its step is excluded or holds an excluded sub-step, followed by `Excluded, so not claimed here: 5 carousel (DW-94), ...`. The noGate/promptGaps headline says `the other steps that are not excluded passed` and gives each reason on its own `not applicable:` line. A FAIL lists noGate as well as the prompt gaps.
  - The self-test has `-BreakCase <name>` so the exit 1 on a failing case can be reproduced. A `script-call` case runs the script's own `$verdict = Get-DpadVerdict ...` statement with the List types the script fills.
- Windows PowerShell 5.1 pitfall found here: `@($list)` of a `List[object]` passed as an `[object[]]` argument, and `[pscustomobject]@{ x = @($list) }`, both throw "argument types do not match". The script uses `.ToArray()` and `New-Object PSObject -Property`, and `script-call` fails on the old form (checked on a copy).
- A fresh worktree needs `dotnet restore tests/MediaStation.Core.Tests` before `dotnet publish`, which otherwise fails with NETSDK1004 on that project's `project.assets.json`.
- DW-94 did not reproduce in either live run: steps 5-7 raised no problem (`excluded-passed` both times). That is input for entry 27, not a reason to change the list here.

## Verification evidence

Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`).

- `tools/check-dpad-verdict.ps1`: exit 0 under Windows PowerShell 5.1 and pwsh 7 (script-list, 14 matching cases, 18 verdict cases, script-call, summary-json). With `-BreakCase counted-problem`: `FAIL case counted-problem: code 1, expected 99`, exit 1.
- `tools/check-run-entries.ps1`: exit 0, `PASS copies: the 8 Get-RunEntries are identical`.
- `npm ci` in `web/`: exit 0. `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`: exit 0, after the restore above.
- Netflix-free simulation of the script's real `Enter-Step`/`Problem`/verdict-printing code (scratch harness, not in the repo): a step-5 problem gives exit 0 with `PROBLEM (excluded 5, DW-94)` and `excluded 5 carousel (DW-94): ...`. `-BreakStep 8` gives exit 1. An abort in step 7 gives exit 1 with `[7] run aborted`. `-BreakStep 11g` gives exit 1 with `[end] -BreakStep 11g: the run never entered that step`. An empty list gives exit 0 and the old PASS sentence.
- Live `tools/check-netflix-dpad.ps1`: **exit 0**, wall time 9 min 53 s (21:50:09-22:00:02 UTC). Evidence `%LOCALAPPDATA%\MediaStation\logs\netflix-dpad-evidence-20261105-215009`. No PROBLEM line. Verdict `VERDICT PASS: on the steps that are not excluded, ...`, then `excluded-passed 5 carousel (DW-94)`, `excluded-passed 6 held arrow (DW-94)`, `excluded-passed 7 modal (DW-94)`. Summary `code 0`, `problems []`, three `excluded-passed` records. Gate ran (4 tiles), so no noGate. Without -EpisodePrompts, so no prompt gaps.
- Live `tools/check-netflix-dpad.ps1 -BreakStep 8`: **exit 1**, wall time 9 min 40 s (22:00:45-22:10:25 UTC). Evidence `%LOCALAPPDATA%\MediaStation\logs\netflix-dpad-evidence-20261105-220046`. `VERDICT FAIL (1 problems)`, `- [8] deliberately broken assertion (-BreakStep 8)`, steps 5-7 `excluded-passed`. Cleanup is complete: no MediaStation process, the `netflix-dpad-check` profile is gone, `apps.json` restored.
- After the review patches (final code), ran on UM760 by the orchestrating session:
  - `tools/check-dpad-verdict.ps1`: exit 0; `tools/check-run-entries.ps1`: exit 0.
  - Live run 1: **exit 1**, 9 min 46 s (22:18:51–22:28:37 UTC), evidence `netflix-dpad-evidence-20261105-221850`. One counted problem, `[13] before-back-title: the page saw keydown x1`; steps 5–7 `excluded-passed`. This is a step outside the list. It is not in any of the 65 earlier evidence folders and it did not come back in the next two runs. It is recorded as a deferred item. The gate turned a new problem into exit 1, which is the point of DW-96.
  - Live run with `-BreakStep 8`: **exit 1**, 9 min 57 s (22:28:39–22:38:36 UTC), evidence `netflix-dpad-evidence-20261105-222838`. The only counted problem is `[8] deliberately broken assertion (-BreakStep 8)`; steps 5–7 `excluded-passed`.
  - Live run 3: **exit 0**, 9 min 53 s (22:38:58–22:48:51 UTC), evidence `netflix-dpad-evidence-20261105-223857`. `VERDICT PASS: on the steps that are not excluded, ...`, then `excluded-passed` for 5 carousel, 6 held arrow and 7 modal (DW-94). The gate showed, so there was no noGate; there were no prompt gaps without -EpisodePrompts. Cleanup was complete: no MediaStation process was left and the profile copy was gone.
  - Full-run wall time is 9 min 40 s to 9 min 57 s over five runs, for entries 27 and 31.
- Follow-up review pass, 2026-11-06, ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), on the patched code:
  - `tools/check-dpad-verdict.ps1`: exit 0 under Windows PowerShell 5.1 and under pwsh 7, with 46 PASS lines. The new cases are `record-excluded-passed`, `record-break-step-never-entered`, `record-break-step-never-entered-not-applicable` and `record-break-step-entered-adds-nothing-at-end`. `enter-step-ids (17: 1 2 ... 17)` now also checks the order.
  - Mutation checks on copies of the two scripts (scratch harness, not in the repo). Each copy exits 1 with the case it targets failing:
    - the not-applicable guard dropped: `record-break-step-never-entered-not-applicable` fails;
    - the end-of-run block disabled: the three end cases fail;
    - `$enteredSteps += $Id`: `record-excluded-passed` fails, with all three steps `did not run`;
    - `Enter-Step -Id '8'` deleted: `enter-step-ids` fails;
    - `Enter-Step '8' 'raw keys'` written positionally: `enter-step-ids` fails.
  - The script's own print block (the top-level statements after `$verdict =`, without the summary record and `exit`), run in a scratch harness on synthetic verdicts:
    - noGate only: `VERDICT not applicable: the other steps that are not excluded passed`, then one `not applicable: <reason>` line.
    - noGate and two prompt gaps: three `not applicable:` lines.
    - A step-5 problem: `VERDICT PASS: on the steps that are not excluded, ...` and `excluded 5 carousel (DW-94): ...`.
    - Empty list: the old PASS sentence.
  - `tools/check-run-entries.ps1`: exit 0 (`PASS copies: the 8 Get-RunEntries are identical`).
  - `npm ci` in `web/`: exit 0. `dotnet restore tests/MediaStation.Core.Tests` and `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`: exit 0.
  - Live `tools/check-netflix-dpad.ps1`: **exit 0**, 9 min 54 s (23:09:07–23:19:01 UTC), evidence `netflix-dpad-evidence-20261105-230907`.
    - No PROBLEM line. The verdict is `VERDICT PASS: on the steps that are not excluded, ...`, then `excluded-passed` for 5 carousel, 6 held arrow and 7 modal (DW-94).
    - Summary: `code 0`, `problems []`, three `excluded-passed` records. The gate showed, so there was no noGate. There was no `-EpisodePrompts`, so there were no prompt gaps.
  - Live `-BreakStep 8`: **exit 1**, 9 min 58 s (23:19:21–23:29:20 UTC), evidence `netflix-dpad-evidence-20261105-231921`. `VERDICT FAIL (1 problems)`, with `- [8] deliberately broken assertion (-BreakStep 8)` as its only counted problem; steps 5–7 `excluded-passed`.
  - Live `-BreakStep 5`: **exit 0**, 9 min 53 s (23:29:40–23:39:33 UTC), evidence `netflix-dpad-evidence-20261105-232940`. This is the first live run of an excluded step with a problem.
    - The run printed `PROBLEM (excluded 5, DW-94): deliberately broken assertion (-BreakStep 5)`.
    - The verdict is `VERDICT PASS: on the steps that are not excluded, ...`, then `excluded 5 carousel (DW-94): deliberately broken assertion (-BreakStep 5)` and `excluded-passed` for 6 and 7.
    - Summary: `code 0`, `problems []`, and step 5 `result: excluded` with that problem.
  - After the three runs: no MediaStation process, no `netflix-dpad-check` profile, no `apps.json.restore-bak`, no install copy in %TEMP%.
  - Full-run wall time over the eight live runs of 7.26: 9 min 40 s to 9 min 58 s.
- UM760 whole-epic acceptance: these live runs ran on UM760 itself. The user's epic acceptance runs the check again as part of the epic.

## Plan Change Log

## Review Triage Log

### 2026-11-05 — Review pass
- verdicts: 21 findings — high 0, medium 6, low 12, false 3, maybe-false 0
- findings:
  - `[low]` `[patch]` Blind: DW-94 still says the check ends with code 1 and names only step 5 — appended the 7.26 exclusion and the steps 6/7 problems to its reason, and rewrote the old sentence to "Do 7.26 kontrola kończyła się przez to kodem 1".
  - `[low]` `[patch]` Blind: nothing records that the excluded steps passed live on 2026-11-05 — DW-94 reason now records evidence 20261105-215009/-220046 with steps 5–7 `excluded-passed`.
  - `[medium]` `[reject]` Blind: whole-step exclusion also hides new failures inside steps 5–7 — real, but the intent itself chooses step and sub-step exclusion ("jego problemy ... nie zmieniają kodu wyjścia"), so out of scope by intent.
  - `[low]` `[reject]` Blind: the list check accepts ids never entered and overlapping entries — fails safe (problems still count, line says `did not run`), unlikely before entry 27 empties the list, and the fix adds guards; the help now states the `Enter-Step` requirement (see the edge-case row below).
  - `[low]` `[patch]` Blind: a header that goes back to `Note '=== N.'` would inherit the previous (excluded) step — self-test `no-note-headers` and `enter-step-ids` (unique) added; a mutation check on a copy failed them.
  - `[low]` `[reject]` Blind: `summary-json` does not test the script's real summary record — both live runs wrote it with `code`, `problems` and `excluded` arrays intact (read back from measurements.jsonl); the fix adds AST extraction for a path already shown working.
  - `[medium]` `[patch]` Blind: PASS-claim filter untested; claims for 1/3 missing; step 16 claim spans 5–7 — filter moved into pure `Get-PassClaims`, three self-test cases; the 1/3 and step-16 parts are false: the old sentence had no claim for 1 or 3, and the step-16 claim is step 16's own counted assertion.
  - `[low]` `[patch]` Blind: on FAIL the not-applicable stop reason is not printed — `Get-DpadVerdict` puts `$NotApplicable` first in `reasons` on FAIL; `counted-wins-over-not-applicable` asserts it.
  - `[low]` `[patch]` Blind: DW-96 resolution has no machine or evidence — added UM760, both evidence dirs with exit codes and the self-test result.
  - `[low]` `[reject]` Edge: list entry with a sub-step id no `Enter-Step` uses excludes nothing — same root cause and reason as the Blind list-check row.
  - `[low]` `[reject]` Edge: overlapping entries send every problem to the first — same as the Blind list-check row.
  - `[medium]` `[patch]` Edge: `-BreakStep` plus a not-applicable stop before that step exits 1 instead of 2 — the never-entered problem is raised only when `notApplicable` is empty, otherwise a note.
  - `[low]` `[patch]` Edge: `-BreakStep 13E` passes the case-insensitive pattern but never matches `-ceq` — pattern is now `(?-i)^(\d+[a-z]?\d*)?$`.
  - `[low]` `[patch]` Edge: sub-step attribution is only synthetic live — help text and the list comment now say a sub-step exclusion needs its own `Enter-Step` at that sub-step and the next one.
  - `[medium]` `[patch]` Verification gap: `Enter-Step`/`Problem`/`Add-ProblemRecord`/catch body never run offline — extracted from the AST; cases `record-abort-in-excluded-step` (code 1, `[6] run aborted`, `stoppedIn` 6) and `record-break-step`; removing `-Abort` on a copy failed the case.
  - `[medium]` `[patch]` Verification gap: PASS-line claim filter untested — same fix as the Blind PASS-claim row (`Get-PassClaims` with cases 5–7, `13e`, empty list).
  - `[low]` `[patch]` Intent: a sub-step exclusion cannot match live (reading D2) — same help-text fix as the edge-case sub-step row.
  - `[false]` `[reject]` Intent: the live run did not show DW-94 problems — the verdict prints them when present (self-test `excluded-with-problems`); the account state did not reproduce DW-94, which is not a code outcome.
  - `[medium]` `[patch]` Intent: the offline test does not exercise attribution and output — same fixes as the two verification-gap rows.
  - `[false]` `[reject]` Intent: the two kinds of code 2 are told apart only by text — the intent keeps codes 1 and 2 unchanged and asks only for the reason on its own line, which `reasons` gives.
  - `[false]` `[reject]` Intent: `excluded-passed` only reports, it does not enforce — the intent says "werdykt zgłasza jako `excluded-passed`", and entry 27 empties the list.

### 2026-11-06 — Review pass
Follow-up pass. Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`). The lenses read the diff from `f1713d3` to the working tree without this plan file.
- verdicts: 36 findings — high 0, medium 3, low 26, false 7, maybe-false 0
- findings:
  - `[low]` `[reject]` Blind: a screenshot failure inside excluded step 7 (`ring-modal`, `ring-modal-content`, `ring-season-item`) counts toward that step and stays out of the exit code, against the "screenshot" in the plan's Always list; its catch also prints no PROBLEM line.
    - Real: the catch of `Save-Evidence` calls `Add-ProblemRecord` with the current step (check-netflix-dpad.ps1:587).
    - Rejected as an unlikely low whose fix adds a parameter or bypasses the one recording path. CopyFromScreen fails on a locked or secure desktop, and that would also fail the counted screenshots of steps 1–4 and 8–17.
    - The ticket intent holds: code 0 still means every step that is not excluded passed, and the failure is printed as `excluded 7 modal (DW-94): ...`.
    - The missing PROBLEM line predates this change: the baseline catch only did `$problems.Add`.
  - `[low]` `[reject]` Blind: the DW-96 resolution cites only 20261105-215009 and -220046, which ran before the first pass's review patches. Real (deferred-work.md:860). Out of scope by the invocation, which forbids rewriting existing ledger entries; the orchestrator owns DW-96's status and resolution. The final-code runs are in Verification evidence, and the Auto Run Result hands this back.
  - `[false]` `[reject]` Blind: no record says the path "excluded step with problems → exit 0" was never seen live. Refuted: DW-94's reason (deferred-work.md:842) records steps 5–7 `excluded-passed` and that DW-94 did not reproduce. This plan records it for every run, and the self-test case `excluded-with-problems` covers the path. This pass also ran the path live with `-BreakStep 5`.
  - `[low]` `[reject]` Blind: entry 27 in `tickets.toml` (l.323) still ends "zamyka DW-94 i DW-96", though this change set DW-96 to done. Real: entry 27 will find DW-96 already closed. Out of scope: a build never writes a ticket file, and the invocation forbids re-opening ledger entries. Handed back to the orchestrator in the Auto Run Result.
  - `[low]` `[defer]` Blind: AGENTS.md:16 still gives "step 5 of `tools/check-netflix-dpad.ps1`, DW-96" as its example and says the step is named in the plan. Real, and agents read it every session. The fix edits an agent-context file, so this is the second `deferred` item.
  - `[low]` `[reject]` Blind: DW-126 has no `severity:` line, though the plan item says `medium (unverified)`. Real (deferred-work.md:1088) and cosmetic; the orchestrator's ledger migration wrote it. Out of scope by the invocation: the orchestrator owns ledger entries.
  - `[low]` `[reject]` Blind: DW-126 names OK and Back, but `before-back-title` reads the recorder of the `back-modal-browse` document, and that window also holds the `down` of `Press-Arrow` (check-netflix-dpad.ps1:2471-2500). Real: the wording is imprecise. It is ledger text, out of scope by the invocation, and review cannot edit the plan's own item.
  - `[low]` `[reject]` Blind: DW-126 rules out the harness without evidence ("this change touches only tools/"), and its count includes runs that never reached step 13a. Real: the wording is weak. The diff has no hunk in `Send-Key`, `Press-Arrow`, `Press-Back` or `Assert-PageSilent`, so this change is not the cause, but older harness code is not ruled out. Ledger text, out of scope by the invocation.
  - `[low]` `[patch]` Blind: the self-test does not catch a deleted `Enter-Step` header, because `enter-step-ids` checked only count and uniqueness; step 8's problems would then fall to excluded step 7. Real. `enter-step-ids` now also requires the whole-step ids, in source order, to be exactly 1..N. A copy without `Enter-Step -Id '8'` fails it (`whole-step ids 1..16 in order: False`).
  - `[medium]` `[patch]` Blind: the self-test does not run the end-of-run `-BreakStep` block or its not-applicable guard. Same root cause as the first verification-gap row, fixed there.
  - `[low]` `[reject]` Blind: the script's own PASS claims are not checked against the `Enter-Step` ids, so a typo such as `'7 '` would keep a claim of an excluded step; the empty-list sentence and the per-step claims also carry the same text twice. Real but unlikely: the 15 literals are correct today (2, 4–17), and the double text is the plan's choice to keep the empty-list sentence byte for byte. The fix needs an AST check of the claims array, more than a direct correction.
  - `[low]` `[patch]` Blind: the `-BreakStep` help leaves out that a never-entered id is only a note when the run stopped as not applicable. `.PARAMETER BreakStep` now says "unless the run stopped as not applicable: then it is only a note and the run keeps its code 2".
  - `[low]` `[patch]` Blind: the help describes code 0 too narrowly, since setup, cleanup and end problems also give 1. Code 0 now reads "every step that is not excluded passed, and nothing outside the steps (setup, cleanup, end) failed".
  - `[low]` `[patch]` Blind: one help line runs to 204 characters. Rewrapped to the block's ~125 columns.
  - `[low]` `[patch]` Blind: the list comment says steps 5–7 "fail ... since entry 14", and the help says DW-94 is "fixed by entry 27", though the 7.26 runs had those steps `excluded-passed`. The comment now reads "From entry 14 on, steps 5-7 failed ... DW-94 is still open, though it did not reproduce in the 7.26 runs of 2026-11-05. Entry 27 is to fix it ...". The help reads "DW-94, still open; entry 27 is to fix it and empty the list".
  - `[low]` `[reject]` Blind (same bullet as the row above): DW-94's title and `location` still describe only the step-5 carousel. Real, but it is a ledger entry, out of scope by the invocation, and its reason already says it covers steps 6 and 7.
  - `[low]` `[reject]` Blind: the summary record has no `breakStep`, `stoppedIn` or list of entered steps. This is a feature request, not a defect. A `-BreakStep` run shows its counted `deliberately broken assertion (-BreakStep <id>)`, and a stop shows its `[<step>] run aborted` line or the `notApplicable` field. New fields change the record's schema, more than a direct correction.
  - `[low]` `[reject]` Blind: the step-id regex is written three times (`Test-StepCovered`, the `ValidatePattern`, the self-test's list check). Real, but `ValidatePattern` takes a constant, so one shared definition needs more plumbing than the duplication costs.
  - `[low]` `[patch]` Blind: the self-test looks up the `$verdict =` assignment twice. `script-call` now uses `$verdictCalls`.
  - `[false]` `[reject]` Blind: the catch body is rebuilt with `Trim().TrimStart('{').TrimEnd('}')`, which works only while the braces stay on their own lines. Refuted as a silent risk: a layout that breaks it gives a parse error in the rebuilt block, and `record-abort-in-excluded-step` then fails loudly (THROW).
  - `[false]` `[reject]` Edge: a keydown or a warn/error log during excluded steps 5–7, found later by the whole-run checks of step 11 (`before-search`) and step 16 (final keydown, `Assert-Levels`), counts toward those steps. Refuted for this list: the four DW-94 runs (012913, 013950, 015323, 022411; DW-96 reason) had "the same 5 problems", all step 5–7 messages, with no step 11 or 16 problem. An extra count can only raise the code, never hide a regression. Attribution by current step is the plan's choice (Design Notes).
  - `[low]` `[reject]` Edge: overlapping list entries, or ids no `Enter-Step` uses, get past the shape check — carried: same claim as the 2026-11-05 rows "the list check accepts ids never entered and overlapping entries" and "overlapping entries send every problem to the first". The shape check still reads that way, and the case fails safe.
  - `[low]` `[reject]` Edge: `enter-step-ids` misses an `Enter-Step` written with a positional id, `-Id:'x'` or a variable. Real, but all 17 calls use `-Id 'N'`. Since this pass's order check, a missed call leaves a gap and fails loudly: a copy with `Enter-Step '8' 'raw keys'` fails `enter-step-ids`. `StaticParameterBinder` would be more than a direct correction.
  - `[medium]` `[patch]` Verification gap: the self-test never runs the end-of-run `-BreakStep` block (check-netflix-dpad.ps1:3088-3093) or its not-applicable guard. Added three cases. Each runs the script's own `$script:currentStep = 'end'` and `if (... breakStepEntered)` statements, taken from the AST, then the `$verdict =` call.
    - Never entered: code 1, with `[end] -BreakStep 8: the run never entered that step`.
    - Never entered after a not-applicable stop: code 2, no problem.
    - Entered: nothing more is added at the end.
    - A copy without the guard fails the not-applicable case, and a copy without the block fails all three.
  - `[low]` `[patch]` Verification gap: no test checks that `Enter-Step` records an excluded step as entered, which alone separates `excluded-passed` from `did not run`. Added `record-excluded-passed`: the real `Enter-Step` enters 5 and 6 with no problem, giving two `excluded-passed` lines, `excluded 7 modal (DW-94): did not run` and code 0. A copy with `$enteredSteps += $Id` fails it.
  - `[low]` `[reject]` Verification gap (other): a screenshot failure inside excluded step 7 is excluded, against the plan's Always list. Same root cause and reason as the first Blind row.
  - `[low]` `[reject]` Intent: a screenshot failure in `Save-Evidence` takes the current step, so inside steps 5–7 it is excluded, unlike the plan's Always list. Same root cause and reason as the first Blind row; the intent itself says nothing about screenshots.
  - `[false]` `[reject]` Intent: "excluded with problems → code 0" is proven only offline, because DW-94 did not reproduce live — carried: same claim as the 2026-11-05 row "the live run did not show DW-94 problems". The verdict code still reads as described, and this pass also showed the path live with `-BreakStep 5`.
  - `[low]` `[reject]` Intent: the print-and-exit block is not run offline, and code 2 from `noGate`/`promptGaps` was never hit live. Real. The code-2 headline and `reasons` come from `Get-DpadVerdict`, covered by `gate-gap-only` and `prompt-gaps-each-on-its-own-line`, and the print block is one `Write-Host` per reason. This pass ran the script's own print statements in a scratch harness: one `not applicable:` line per reason (see Verification evidence). A permanent case would need output capture, more than a direct correction.
  - `[medium]` `[patch]` Intent: no test executes the end-of-run `-BreakStep` guard. Same root cause as the first verification-gap row, fixed there.
  - `[low]` `[patch]` Intent: the pure functions support a sub-step exclusion, but it cannot match live — carried: same claim as the 2026-11-05 rows "a sub-step exclusion cannot match live (reading D2)" and "sub-step attribution is only synthetic live". The help and the list comment still say so. Not patched again.
  - `[false]` `[reject]` Intent: `excluded-passed` only reports, and nothing acts on it — carried: same claim as the 2026-11-05 row. `Get-DpadVerdict` still only reports it.
  - `[false]` `[reject]` Intent: the wall time and the switch description live in the plan, outside the diff, and the uncommitted plan edit removed the Auto Run Result. Refuted: the plan keeps both (Verification evidence has 9 min 40 s to 9 min 57 s per full run, and the Code Map and Implementation Notes describe `-BreakStep`). This pass writes the Auto Run Result again, with the new wall times.
  - `[low]` `[reject]` Intent: the DW-96 resolution cites runs of the code before the patches. Same root cause and reason as the second Blind row.
  - `[false]` `[reject]` Intent: the intent says the change touches only `tools/`, yet the diff edits `deferred-work.md`. Refuted: the intent contrasts `tools/` with the product ("Zmienia tylko `tools/`, nie produkt"), and `web/` and `src/` are untouched. The ledger edits are the plan's DW-96 task, and the orchestrator wrote DW-126.
  - `[low]` `[defer]` Intent: AGENTS.md still says a known red step is named "in the plan", with DW-96 as the example. Same root cause as the fifth Blind row, deferred there.

## Design Notes

Attribution by current step, not by message text: helper assertions (`Press-Arrow`, `Assert-Ring`) are shared by many steps and their messages carry stage names (`right-settled`), not step ids. A live run takes ~9–10 min (evidence 20261101-*), so the two live runs plus publish fit one session; record each run's wall time, because entries 27 and 31 run several.

## Verification

**Commands:**
- `powershell -NoProfile -Command "$env:COMPUTERNAME; (Get-CimInstance Win32_BaseBoard).Product; (Get-CimInstance Win32_ComputerSystem).Model"` -- record the machine (planning ran on UM760: MEDIASTATION, F7BSI, EliteMini Series).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-dpad-verdict.ps1` -- expected: exit 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-run-entries.ps1` -- expected: exit 0.
- `npm ci` in `web/`, then `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` -- expected: exit 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` -- expected: exit 0, or 2 for `noGate`/`promptGaps` only; record wall time, evidence dir, excluded lines.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1 -BreakStep 8` -- expected: exit 1, the deliberate step-8 problem among the counted ones; record wall time and evidence dir.

## Auto Run Result

Status: built. Follow-up review pass (thorough), 2026-11-06. Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`).

**Summary.** Story 7.26 makes the exit code of `tools/check-netflix-dpad.ps1` a regression gate again.
- The script has one exclusion list, `$ExcludedSteps`. Today it holds steps 5 carousel, 6 held arrow and 7 modal, each with DW-94; entry 27 empties it.
- `Enter-Step` records every problem with its current step. A problem of an excluded step goes to the evidence and the verdict as `excluded <step> <name> (DW-n): <problem>`, but not into the exit code.
- An excluded step with no problem is reported as `excluded-passed`, and one that never ran as `did not run`. A `run aborted` and every problem outside the steps always count.
- Exit 0 means every step that is not excluded passed. Codes 1 and 2 keep their meaning, and each reason for a 2 is printed on its own line.
- The test-only `-BreakStep <id>` plants a problem in a step. The Netflix-free `tools/check-dpad-verdict.ps1` covers the verdict.

This pass:
- Added offline coverage for the two paths the first pass left unverified: the end-of-run `-BreakStep` check with its not-applicable guard, and `Enter-Step` recording an excluded step as entered.
- Made the step-header check catch a deleted or unreadable header.
- Corrected help and comment text.
- Ran an excluded step with a problem live for the first time (`-BreakStep 5`, exit 0).

**Files changed (whole story).**
- `tools/check-netflix-dpad.ps1`: the exclusion list, step attribution through `Enter-Step`, `-BreakStep`, the pure `Get-DpadVerdict` and `Get-PassClaims`, the `excluded` field of the summary, and the help. This pass changed only help and comment text: the `-BreakStep` not-applicable note, code 0 covering setup/cleanup/end, a rewrapped line, and the DW-94 state.
- `tools/check-dpad-verdict.ps1` (new): the offline self-test. This pass added `record-excluded-passed`, three end-of-run `-BreakStep` cases and the header-order check, and dropped a duplicate AST lookup.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: DW-96 done and the DW-94 note, both from the first pass. The orchestrator wrote DW-126 into the working tree before this pass, and this pass commits it unchanged.

**Review (thorough: blind-hunter, edge-case-hunter, verification-gap, intent-alignment).** 36 findings: 0 high, 3 medium, 26 low, 7 false. Four rows were carried from the 2026-11-05 pass.
- **Patched**, 8 entries: 1 medium (3 rows) and 7 low.
  - Medium: the end-of-run `-BreakStep` block and its not-applicable guard are now run offline, in three cases.
  - Low:
    - `record-excluded-passed`;
    - the `enter-step-ids` order check (whole-step ids 1..N);
    - the `-BreakStep` help note;
    - the code-0 wording;
    - a 204-character help line;
    - the DW-94 state in the list comment and the help;
    - one `$verdict` AST lookup instead of two.
  - Mutation copies show that each new case fails on the regression it targets.
- **Deferred**, 1 item: the AGENTS.md:16 example still names "step 5 ..., DW-96", while the list is in the script under DW-94. This is an agent-context file; see `deferred`.
- **Rejected:**
  - Screenshot failures inside steps 5–7 count toward the excluded step (3 rows, low). This is unlikely, since a capture fails only on a locked or secure desktop, which also fails the counted screenshots. The fix adds a parameter or bypasses the one recording path. The ticket intent still holds, and the failure is printed as an excluded line.
  - Ledger and ticket text, which this run may not edit (the invocation gives the orchestrator the ledger, and a build never writes a ticket file):
    - the DW-96 resolution cites pre-patch runs (2 rows);
    - entry 27 says it closes DW-96, which is already done;
    - DW-126 has no `severity:` line;
    - DW-126's wording names OK and Back only and rules out the harness too quickly;
    - DW-94's title and location name only step 5.
  - The script's PASS-claim literals are not checked against the `Enter-Step` ids, and the claims text exists twice. This is unlikely, the literals are correct, and the fix is an AST check.
  - The summary has no `breakStep` or `stoppedIn` field. This is a feature request, and it would change the schema.
  - The step-id regex appears three times. `ValidatePattern` needs a constant.
  - The edge-case finding that `enter-step-ids` misses positional, `-Id:` or variable ids. Since the new order check, such a call fails loudly.
  - The print block is not tested offline (low). It was checked in a scratch harness, and a permanent case would need output capture.
  - Carried from the 2026-11-05 pass: overlapping or never-entered list ids fail safe.
  - False (7):
    - "no record that the path was not seen live": DW-94 and this plan record it;
    - the catch-body rebuild is fragile: it fails loudly;
    - whole-run checks of steps 11 and 16 count DW-94 side effects: the four DW-94 runs had none, and an extra count only raises the code;
    - carried: DW-94 problems were not shown live;
    - carried: `excluded-passed` only reports;
    - the wall time is missing: it is in the plan;
    - "only `tools/`" versus the ledger edits: the ledger is not the product.
  - Sub-step attribution is carried as already patched, and was not patched again.

**For the orchestrator (ledger and tickets, not changed here).**
- The DW-96 resolution cites 20261105-215009 and -220046, which ran before the first pass's patches. The final-code runs are 20261105-223857 (exit 0) and 20261105-222838 (`-BreakStep 8`, exit 1), and this pass adds 230907 (exit 0), 231921 (`-BreakStep 8`, exit 1) and 232940 (`-BreakStep 5`, exit 0).
- Entry 27 in `tickets.toml` ends "zamyka DW-94 i DW-96", but DW-96 is already done. Either entry 27 drops DW-96, or DW-96 waits for the empty list.
- DW-126 has no `severity:` line; the plan item says `medium (unverified)`. Its recorder window also holds the `down` arrow before OK.

**Follow-up review recommended: false.** This is a follow-up pass and it patched no high. Patched this pass: 1 medium entry and 7 low.

**Verification** (UM760, patched code; details under Verification evidence):
- `tools/check-dpad-verdict.ps1`: exit 0 under Windows PowerShell 5.1 and pwsh 7.
- Five mutation copies each exit 1 on their target case.
- The print-block scratch harness shows code 2 with one `not applicable:` line per reason.
- `tools/check-run-entries.ps1`: exit 0.
- `npm ci`, `dotnet restore` and `dotnet publish`: exit 0.
- Live runs:
  - full run: exit 0, 9 min 54 s, `20261105-230907`;
  - `-BreakStep 8`: exit 1, 9 min 58 s, `20261105-231921`, with only the deliberate problem;
  - `-BreakStep 5`: exit 0, 9 min 53 s, `20261105-232940`, showing `excluded 5 carousel (DW-94): deliberately broken assertion (-BreakStep 5)`.
- In all three live runs, steps 6–7 were `excluded-passed`, and so was step 5 outside the `-BreakStep 5` run. Cleanup was complete.
- Over eight live runs, a full run takes 9 min 40 s to 9 min 58 s.

**Residual risks.**
- DW-94 has not reproduced in any 7.26 run. The list excludes steps that are green today, so entry 27 has to confirm its premise first.
- The stray keydown of step 13a (DW-126: only `20261105-221850` of the 69 evidence folders on UM760) is outside the list, so it would fail a later entry's `verify` with exit 1.
- Code 2 from `noGate` or `promptGaps` has still not been seen live, because the gate showed in every run. Its verdict is covered offline and its printing by the scratch harness.
- A screenshot failure inside steps 5–7 stays out of the exit code (rejected above). This differs from the "screenshot" in the plan's Always list.
- Deleting the last step header (17) is not caught by the order check. Its problems would go to step 16, which is not excluded today.

**UM760 acceptance for the user (whole epic).** Run `tools/check-netflix-dpad.ps1` once. Expect exit 0, or exit 2 with only `noGate` or prompt-gap lines. Steps 5–7 should show as `excluded` with DW-94, or as `excluded-passed`.
