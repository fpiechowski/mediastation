---
title: 'Story 7.31: check-netflix-dpad.ps1 is split into step files without changing what it checks'
type: 'refactor'
ticket: '31'
created: '2026-11-06'
status: done
baseline_revision: 'f2e8176afe2217817e55b13c0d48866a83fcbc24'
route: 'full'
route_source: 'auto'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: ['{project-root}/AGENTS.md']
warnings: ['oversized']
deferred: []
---

<intent-contract>

## Intent

**Problem:** `tools/check-netflix-dpad.ps1` is 3038 lines: a help with the descriptions of 17 steps, about 1200 lines of helpers and JS expressions, and all 17 steps in one `try` (retro F8, A6). It is hard to read and review, and every entry of this epic edits it.

**Approach:** The main script stays the only entry point. It keeps the help without the step descriptions, the parameters, the setup, `$ExcludedSteps`, the problem and verdict functions, the preflight, the `try`/`catch`/`finally` and the verdict. Everything else moves, byte for byte, into files in a new folder `tools/check-netflix-dpad/`, which the main script dot-sources in the same scope. Helpers and expressions go into helper files, at the point where they stand today. The steps go into step files, in step order, each with its own description from the help and the helpers that only its steps call. The shared helpers still come from `tools/MediaStation.Checks.psm1` (entry 30).

## Boundaries & Constraints

**Always:**
- Machine: planned on UM760 (`MEDIASTATION`, board `F7BSI`, `EliteMini Series`). Re-identify before verification and record it.
- Same parameters, step order, `Enter-Step` ids and titles, `Problem` texts, evidence stages and file names, PASS/FAIL lines, summary record and exit codes. The one behaviour change allowed: when a listed file is missing, the run stops before anything starts (see the matrix).
- Moved code is byte-identical: each function definition, with the comment lines right above it, and each top-level statement. Only indentation may change: the step code loses the 4 spaces of the `try` block. Statements keep their original relative order. Only a function definition may change position. A function called only from the code of one step file moves into that file, above its step code. Every other function and every top-level assignment (all JS templates and expressions) stays in a helper file.
- The main script dot-sources each file with one explicit line, `. (Join-Path $dpadDir '<name>.ps1')`, where `$dpadDir = Join-Path $PSScriptRoot 'check-netflix-dpad'`. The helper files are dot-sourced at the top level, where their code stood (after the constants, before the setup that reads `focus.ts` and builds `$StateExpression`). The step files are dot-sourced inside the `try`, in step order. No loop over files, no `Get-ChildItem`.
- Each step file starts with a comment block that holds, verbatim, the numbered description(s) of its step(s) from the old `.DESCRIPTION`. After it comes a guard: run directly and not dot-sourced, the file throws `<name> is dot-sourced by tools/check-netflix-dpad.ps1; run that script.` before it does anything else. Helper files carry a one-line purpose comment and the same guard.
- The main `.DESCRIPTION` keeps every paragraph that is not a step description (lines 11-27 and 163-185 today). In place of the steps it gets a list: step numbers, step file, and one line per step with its title as in `Enter-Step`.
- `$ExcludedSteps` stays a single top-level assignment in the main script, with its comment. No file in the folder assigns it.
- Every file in `tools/check-netflix-dpad/` has at most 600 lines. The files are ASCII, without a BOM, and keep the line endings of the original. They parse in Windows PowerShell 5.1 and in pwsh 7.

**Never:**
- No change to any assertion, wait, threshold, expression or constant. No change under `src/`, `web/` or `tests/`, or to `tools/MediaStation.Checks.psm1`. No step or helper is merged, renamed or rewritten. `$ExcludedSteps` stays `@()`.
- Do not turn helpers into a module or into script blocks. Do not use `$PSScriptRoot` in the moved files, because it would point at the folder.
- The implementer runs no live check (`tools/check-netflix-*`, `tools/check-browserhost-*` without `-SelfTest`, `check-smoke`). The orchestrating session runs them.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Full live run | baseline and split tree, the same account | code 0 (code 2 from `noGate`/`promptGaps` alone counts too, entry 26). The same `=== N. title ===` lines in the same order. The same `stage` sequence in `measurements.jsonl`. | A differing stage is either explained by account data (tile, action or card counts) or it is a defect |
| Deliberately broken assertion | `-BreakStep 8` | code 1, `VERDICT FAIL`, the only counted problem `[8] deliberately broken assertion (-BreakStep 8)` | — |
| Step file run directly | `powershell -File tools/check-netflix-dpad/<step file>.ps1` | the guard message, non-zero exit; no process started, no file written | — |
| Listed file missing | a step file renamed away | exit 1 with `missing <path>` before the lock wait, the profile copy or `apps.json` are touched | the main script checks every listed file with `Test-Path` right after the helper files are dot-sourced |
| Exclusion list | the tree | exactly one assignment of `$ExcludedSteps`, at the top level of the main script; none in the folder | self-test FAIL otherwise |
| Step ids across files | the tree | `Enter-Step` ids 1..17 unique and in order, read from the step files in the main script's dot-source order; none in the main script or in a helper file | self-test FAIL otherwise |
| No live run possible | no session, `limit`, a held lock | the plan records not applicable with its reason. The evidence is the parser, the self-tests and the offline equivalence check. | — |

</intent-contract>

## Code Map

- `tools/check-netflix-dpad.ps1` (baseline `f2e8176`) -- the regions are:
  - `:1-202` help. The step descriptions are `:29-161`; the rest stays.
  - `:203-342` param and constants; `$ExcludedSteps` is at `:305`. Stays.
  - `:343-476` `Stop-CouldNotRun`, `Stop-NotApplicable`, `Test-StepCovered`, `Find-StepExclusion`, `Get-DpadVerdict`, `Get-PassClaims`, `Add-ProblemRecord`, `Problem`, `Enter-Step`. They stay in the main script, because `tools/check-dpad-verdict.ps1` extracts them from its AST.
  - `:477-1535` helpers and JS templates/expressions (`$ScreenFactsExpression :655`, `$StateTemplate :759` ... `$OpenedJbvExpression :1088`). They move.
  - `:1521-1567` setup (publish dir, `focus.ts`/`text-focus.ts` tokens, `.Replace('__RING__')`, lock, preflight, `input.json` keys, machine record, `$tile`). Stays.
  - `:1568-1581` start of `try` (install copy, profile copy, `apps.json`). Stays.
  - `:1582-2952` steps 1-17 (`Enter-Step` at 1583, 1598, 1694, 1721, 1740, 1769, 1827, 1965, 1987, 2005, 2040, 2308, 2366, 2553, 2722, 2880, 2903). They move.
  - `:2953-3038` catch, finally, end, verdict and print. Stays.
- Proposed files, one row per step file with its steps-only helpers (from an AST call map at baseline), about 600 lines in total for the helper files:
  - `steps-01-02-start-gate.ps1`: `Invoke-GateOk`.
  - `steps-03-07-browse.ps1`: `Test-SameRects`, `Get-RowRects`, `Step-Row`, `Get-Percentile`.
  - `steps-08-10-keys-cursor-mouse.ps1`: `Get-CursorHandle`.
  - `steps-11-search.ps1`: `Send-PageOsk`, `Assert-TextFocusEntries`, `Assert-Focusin`.
  - `steps-12-13-errors-back.ps1`: `Get-StateChanges`, `Press-Back`, `Assert-BackStayed`, `Assert-BackHome`, `Resume-FromShell`.
  - `steps-14-watch-keys.ps1`: `Get-DispatchedOf`.
  - `steps-15-episode-prompts.ps1`: `Get-PromptState`, `Install-PromptWatch`, `Invoke-PlayerSeek`, `Get-EpisodeNumber`, `Clear-PageKeydown`, `Open-PromptEpisode`, `Test-SeriesControls`, `Wait-PromptSeen`, `Restore-EpisodePosition`, `Assert-PromptBox`, `Assert-PromptEnd`.
  - `steps-16-17-home-restart.ps1`.
  - Helpers: `helpers.ps1` (the remaining functions) and `page-expressions.ps1` (the top-level template and expression assignments, in their original order). Recompute the call map; it decides. Each file must stay at 600 lines or fewer.
- `:1603 :1665` etc. -- step code sets `$script:noGate`, `$script:app`, and reads `$app`, `$window`, `$vks` and `$summary`. Dot-sourcing keeps the script scope, so these work unchanged. Steps use no `$PSScriptRoot`. `$injectPower` is built in the setup at `:335`.
- `tools/check-dpad-verdict.ps1:37-90` -- parses only the main script. `no-note-headers` and `enter-step-ids` must cover the main script plus the dot-sourced files in their order. The `$ExcludedSteps` check must count assignments in every file. The verdict functions, `script-call` and the print-block extraction stay on the main script.
- `tools/check-checks-module.ps1:66,142` -- `Get-ChildItem $PSScriptRoot -Filter *.ps1` (not recursive). The parse check, the definition check of the 11 moved names and `lock-callers` must also cover `tools/check-netflix-dpad/*.ps1`; label those files `check-netflix-dpad/<name>`.
- `tools/check-run-entries.ps1:34` -- `-Baseline` reads old revisions of the script. Unaffected; leave it.

## Tasks & Acceptance

**Execution:**
- [x] `tools/check-netflix-dpad/*.ps1` (new) -- the helper and step files per Code Map and Boundaries: moved code, header descriptions, guard.
- [x] `tools/check-netflix-dpad.ps1` -- remove the moved code. Add `$dpadDir` and the explicit dot-source lines, the missing-file check and the step-file list in the help. Keep everything else byte-identical.
- [x] `tools/check-dpad-verdict.ps1` -- read the main script's dot-source lines in order (AST: a `.` command whose argument is `Join-Path $dpadDir '<literal>'`). Parse each file. New case `split-files`: every listed file exists, parses and has at most 600 lines; every `*.ps1` in the folder is listed exactly once; the main script and the helper files have no `Enter-Step`; each folder file has the guard. `enter-step-ids` and `no-note-headers` run over the files in order. The `$ExcludedSteps` count covers all files. Help text updated. A `-BreakCase` for `split-files` shows exit 1.
- [x] `tools/check-checks-module.ps1` -- include `tools/check-netflix-dpad/*.ps1` in the parse, definition and `lock-callers` loops; help text.

**Acceptance Criteria:**
- Given the split tree, when `tools/check-dpad-verdict.ps1` and `tools/check-checks-module.ps1` run under Windows PowerShell 5.1 and pwsh 7, then both exit 0, and `check-dpad-verdict -BreakCase split-files` exits 1.
- Given the baseline script (`git show <baseline_revision>:tools/check-netflix-dpad.ps1`) and the split tree, when the offline equivalence harness compares them, then it reports 0 differences. The harness lives in the scratchpad, not in the repo. It parses both, inlines each dot-sourced file at its line and drops the guard and the header comments. It then checks two things. Every function definition of one side has a byte-identical `Extent.Text` on the other side, and no extra function exists. The top-level statements outside function definitions, including those inside the `try` block, form the same sequence of `Extent.Text`, after indentation is normalized. Only the dot-source lines, `$dpadDir`, the missing-file check and the help may differ.
- Given a Release publish, when the orchestrating session runs `tools/check-netflix-dpad.ps1` at baseline and after the split on the current machine, then both exit 0 (or 2 from `noGate`/`promptGaps` alone). Both give the same list of `=== N. title ===` lines. Both give the same ordered `stage` values in `measurements.jsonl`, and the plan records the comparison.
- Given the split tree, when the orchestrating session runs `tools/check-netflix-dpad.ps1 -BreakStep 8`, then it exits 1 with the only counted problem `[8] deliberately broken assertion (-BreakStep 8)`.

## Implementation Notes

- Machine: ran on UM760 (`MEDIASTATION`, board `F7BSI`, `EliteMini Series`), identified with the command of AGENTS.md on 2026-11-06.
- The split was generated from the baseline by a script (scratchpad `build.ps1`), not by hand: each top-level statement of `:477-1517` is taken as whole lines together with the comment lines right above it. Functions go to their file by the call map. Assignments go to `page-expressions.ps1` in their original order, with their original adjacency. Step code is `:1582-2951` cut at the `# N.` comment above the first `Enter-Step` of each file, and each line loses the 4 spaces of the `try`. Before cutting, the script checked that the moved step code has no multi-line string or comment token, so no string content was de-indented. It also checked that no `return`, `exit`, `break` or `continue` stands at step level, where a dot-sourced file would change what it does.
- Call map recomputed from the baseline AST (calls from step code, and from functions in the same file, transitively). It matches the Code Map, plus `Assert-Levels`, which only step 17 calls, so it moved to `steps-16-17-home-restart.ps1`. `helpers.ps1` keeps the other 45 functions in their original order. 27 moved to step files, and 10 stay in the main script: the 9 verdict functions and `ConvertTo-Rgb` of the setup.
- Line counts: `helpers.ps1` 427, `page-expressions.ps1` 325, steps 01-02 157, 03-07 335, 08-10 93, 11 333, 12-13 330, 14 202, 15 303, 16-17 93. The main script went from 3038 to 541 lines. All files are ASCII, no BOM, CRLF in the work tree like the original (git stores LF, `core.autocrlf=true`).
- Guard: `if ($MyInvocation.InvocationName -ne '.') { throw '<name> is dot-sourced by tools/check-netflix-dpad.ps1; run that script.' }`, the first statement of each file. Verified in 5.1 and 7: a file dot-sourced inside a `try` passes, `-File` and `& file` throw with exit 1.
- The missing-file check is `$dpadFiles` (the 10 names in dot-source order) with a `Test-Path` per name: `missing <path>` and `exit 1`. `split-files` checks that `$dpadFiles` equals the dot-source lines in order, so the list cannot drift. See the change log for where it stands.
- `check-dpad-verdict.ps1`: `split-files` also fails on a dot-source that is not `. (Join-Path $dpadDir '<literal>')`, or that stands neither at the top level nor in the run's try body. It also checks ASCII and no BOM. `-BreakCase split-files` lowers the line limit to 0, so the real check fails, not a flipped flag.
- Review fixes (2026-11-06, ran on UM760):
  - Main script: the missing-file loop now also parses each listed file with `Parser]::ParseFile`. On an error it prints `parse errors in <path>: <first message> (line N)` and exits 1, so a step file with a syntax error stops the run before the lock wait, the profile copy and `apps.json`. Before the split, the whole script was parsed before anything ran. The exit-code paragraph of the help now has one sentence on this exit (1, `missing <path>` / `parse errors in <path>`, no VERDICT line and no summary).
    - Evidence on a scratch copy, both editions: a broken `steps-15` gave `parse errors in ...steps-15-episode-prompts.ps1: Missing closing ')' in subexpression. (line 305)` and exit 1. A deleted `helpers.ps1` gave `missing ...helpers.ps1` and exit 1. `apps.json` had the same hash, and no profile copy, `restore-bak` or evidence folder appeared.
  - `check-dpad-verdict.ps1`: the split checks are now functions.
    - `Get-SplitFiles` takes the main path and the folder.
    - `Get-SplitProblems` takes the main path, the folder and the line limit, and returns the problem list. `Get-ShapeProblems` does the ASCII, no-BOM and line-limit check, which now also covers the main script (545 lines).
    - `split-files` calls it on the real tree as before, with the same `-BreakCase split-files` behaviour; the main script is now reported over the limit too.
    - New cases run it on a copy of the main script and the folder under `%TEMP%`, deleted in `finally`, with nothing started. `split-files-copy-unchanged` must report nothing. `split-files-unlisted-file`, `split-files-no-guard`, `split-files-list-order` and `split-files-listed-file-missing` must each report their own problem text. All PASS in 5.1 and 7; `-BreakCase split-files` gives exit 1, and no temp folder is left.
  - `check-checks-module.ps1`: `dpad-files-found` always reports, `PASS dpad-files-found (10 check-netflix-dpad/*.ps1)`. Its help sentence on the folder files is aligned with the paragraph text. Exit 0 in both editions.
  - The header comments of `steps-11-search.ps1`, `steps-14-watch-keys.ps1` and `steps-15-episode-prompts.ps1` now say "only this step calls" and "The description of the step". Only the header changed.
  - Equivalence harness re-run against `f2e8176`: 0 differences in both editions. The changed loop is still one of the 3 allowed added statements.
- Follow-up review fixes (2026-11-06, ran on UM760). The review session applied them itself, because the first pass's step-03 subagent belongs to an earlier session.
  - `check-dpad-verdict.ps1` `Get-SplitProblems`: a top-level `return` or `exit` in a folder file is a problem: `<file> line N: return|exit at the top level ends only this file, and the run goes on`. Top level means its nearest script block is the file itself, not a function or a script block.
    - Measured in 5.1 and 7 on a scratch pair of scripts: dot-sourced inside a `try`, both `return` and `exit` end only that file, and the caller goes on to its end with exit 0. `break` still ends the whole run, as at baseline.
    - New copy case `split-files-top-level-return` (`if ($null -eq $app) { return }` appended to `steps-12-13-errors-back.ps1`).
  - `enter-step-ids`: the whole-step ids must be exactly `1..$stepCount`, with `$stepCount = 17` (the matrix row), not `1..N`. A ticket that adds a step raises `$stepCount` together with the help's step list.
  - Line 3 of the 8 step-file headers now says "moved here from the script's help" instead of "from the help of the script", so it no longer reads as a pointer to the help. Only the header comment changed.
  - The help of `check-checks-module.ps1` names `dpad-files-found`, and says the scan covers every `*.ps1` of the folder.

## Verification Evidence (orchestrating session, ran on UM760, 2026-11-06)

Machine identified before verification: `MEDIASTATION`, board `F7BSI`, `EliteMini Series` (UM760). Before the live runs, `foreground.lock` was absent, `MediaStation-PauseMeasure` was not registered, no MediaStation process was running, and the console session was active. Only `tools/` changed (no `src/`, `web/`), so one Release publish at baseline serves every run: `npm ci` in `web/`, `dotnet restore tests/MediaStation.Core.Tests` and `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`, each exit 0.

- Offline, re-run by this session:
  - `tools/check-dpad-verdict.ps1`, `tools/check-checks-module.ps1` and `tools/check-run-entries.ps1`: exit 0 in Windows PowerShell 5.1 and pwsh 7, with no FAIL line. They print `PASS split-files (10 files ...)` and `PASS enter-step-ids (17: 1 2 ... 17)`.
  - `check-dpad-verdict -BreakCase split-files`: exit 1 in both editions (every file is more than 0 lines).
  - The equivalence harness (`equivalence.ps1` in the scratchpad), run on `git show f2e8176:tools/check-netflix-dpad.ps1` (same hash as the harness's baseline copy): `0 differences` in both editions. The only allowed lines are the dot-sources, `$dpadDir`, `$dpadFiles` with its loop, and the new comment.
  - An independent count of the trimmed code lines (help and header blocks removed), baseline against main plus folder: no line of the baseline is missing. The extra lines are only the dot-source lines, `$dpadDir`, `$dpadFiles` with the check, the guards and the one-line purpose comments.
  - Each of the 10 folder files run directly with `-File`: exit 1 with the guard message, in 5.1 and 7.
- Live `tools/check-netflix-dpad.ps1` **at baseline** `f2e8176`: **exit 0**, 05:45:58–05:50:51 UTC, `VERDICT PASS`, evidence `netflix-dpad-evidence-20261106-054558`. The gate ran (no noGate), and without `-EpisodePrompts` there were no prompt gaps.
- Live `tools/check-netflix-dpad.ps1` **after the split**: **exit 0**, 06:05:39–06:10:35 UTC, `VERDICT PASS` with the same sentence, evidence `netflix-dpad-evidence-20261106-060540`. Summary `code 0`, `problems []`, `noGate ''`, `notApplicable ''`; 17 PNGs, like the baseline.
- Live `tools/check-netflix-dpad.ps1 -BreakStep 8` **after the split**: **exit 1**, 06:10:50–06:15:42 UTC, `VERDICT FAIL (1 problems)`, `- [8] deliberately broken assertion (-BreakStep 8)` as the only counted problem, evidence `netflix-dpad-evidence-20261106-061050`.
- Comparison (step list and measurement names):
  - The `=== N. title ===` lines of all three runs are identical: `1. start`, `2. gate`, `3. browse and recorder`, `4. rows`, `5. carousel`, `6. held right`, `7. modal`, `8. raw keys`, `9. cursor`, `10. mouse`, `11. header and search`, `12. error screens`, `13. back`, `14. watch keys`, `15. episode prompts`, `16. Home`, `17. restart`.
  - The ordered `stage` values of `measurements.jsonl` are identical in all three runs: 183 records each, 175 distinct names, and `difflib` reports 0 diff lines between baseline and split and between baseline and `-BreakStep 8`.
  - stderr was empty in all three runs.
- Cleanup after the runs: no MediaStation process, no `profiles\netflix-dpad-check`, no `apps.json.restore-bak`, no `mediastation-netflix-dpad-*` install copy in %TEMP%. `apps.json` is unchanged (last written 2026-10-28).

- After the review patches, re-run by this session (UM760, 2026-11-06):
  - `tools/check-dpad-verdict.ps1`: exit 0 in 5.1 and 7, 52 PASS, 0 FAIL, including `split-files` and the copy cases `split-files-copy-unchanged`, `-unlisted-file`, `-no-guard`, `-list-order`, `-listed-file-missing`. `-BreakCase split-files`: exit 1 in both editions.
  - `tools/check-checks-module.ps1`: exit 0 in both editions, 39 PASS, with `PASS dpad-files-found (10 check-netflix-dpad/*.ps1)`.
  - `tools/check-run-entries.ps1`: exit 0 in both editions.
  - Equivalence harness against `f2e8176`: `0 differences` in 5.1 and 7.
  - All 10 folder files run directly: exit 1 with the guard message.
  - Live `tools/check-netflix-dpad.ps1` on the patched tree: **exit 0**, 06:29:33–06:34:32 UTC, `VERDICT PASS`, evidence `netflix-dpad-evidence-20261106-062934`. Its `=== N. title ===` lines are identical to the baseline's, and its 183 `stage` values equal the baseline's in order. Cleanup was complete afterwards: no MediaStation process, no profile copy, no `apps.json.restore-bak`.

## Plan Change Log

- 2026-11-06, implementation: the missing-file check stands right before the two helper dot-sources, not right after them. The reason: after them, a missing helper file would fail the dot-source with "term not recognized" (also exit 1, but without `missing <path>`). The matrix row still holds: the check runs before the lock wait, the profile copy and `apps.json`.

## Review Triage Log

### 2026-11-06 — Review pass
- verdicts: 23 findings — high 0, medium 4, low 13, false 6, maybe-false 0
- findings:
  - `[medium]` `[patch]` Blind: a syntax error in a step file now surfaces only when that file is dot-sourced inside the `try`, after the install copy, the profile copy, the `apps.json` swap and the earlier steps. Before the split, the whole script was parsed first. — Fixed: the missing-file loop parses each listed file and exits 1 with `parse errors in <path>: ... (line N)` before the lock wait. Checked on a scratch copy in 5.1 and 7, where `apps.json` kept its hash and nothing was created.
  - `[low]` `[patch]` Blind: the help's exit-code paragraph does not mention the new exit 1 for a missing split file. — Fixed: one sentence covers `missing <path>` and `parse errors in <path>`, with no VERDICT line and no summary.
  - `[false]` `[reject]` Blind: the single-source check in `check-run-entries.ps1` does not scan the folder, so a `Get-RunEntries` copy there could drift. — `check-checks-module.ps1` now scans `check-netflix-dpad/*.ps1` for all 11 moved names, `Get-RunEntries` among them, and fails on a definition there. The PASS line of check-run-entries still says `tools/*.ps1`, and that is literally what it scans.
  - `[low]` `[reject]` Blind: `check-checks-module.ps1` hard-codes the one extra folder, so a future split folder would be missed. — No current defect. Recursing over `tools/` would also pull in `fixtures/`, `samples/`, `hook-probe/` and `MediaStation.LogAppendCheck/`, so the fix is more than a direct correction.
  - `[low]` `[patch]` Blind: `dpad-files-found` reports only on failure, so the output never shows the folder was scanned. — Fixed: always reported, `PASS dpad-files-found (10 check-netflix-dpad/*.ps1)`.
  - `[low]` `[reject]` Blind: `split-files` does not compare the help's step list with the `Enter-Step` ids and titles, or file names with the ids they hold. — Documentation drift only; the ids themselves are pinned by `enter-step-ids`. Unlikely in everyday use, and the fix adds new checks.
  - `[low]` `[reject]` Blind: placement goes unchecked: a step file without `Enter-Step`, `steps-*` outside the `try`, a helper dot-sourced after its first use. — Every misplacement but one fails loudly at load or setup (null template, missing `$app`). The exception, a step file without `Enter-Step`, only misattributes problems, and no such file exists. Unlikely, and the fix adds checks.
  - `[low]` `[reject]` Blind: `split-files` does not enforce the ban on `$PSScriptRoot`, the verbatim descriptions, or the line endings. — `$PSScriptRoot` in a folder file breaks a path, so it fails loudly. The descriptions and line endings were checked once by the harness and the line count. Unlikely, and the fix adds checks.
  - `[low]` `[reject]` Blind: `$runTry` picks "the top-level try with one catch" and would point the wrong way if a second such `try` were added. — No second one exists. The failure would still be loud (a FAIL saying the dot-source is elsewhere). Hypothetical future edit.
  - `[medium]` `[patch]` Blind: only the line-limit branch of `split-files` is exercised. If the listing check went vacuous, an unlisted step file would ship with `VERDICT PASS`. — Fixed: the checks became `Get-SplitFiles`/`Get-SplitProblems`/`Get-ShapeProblems`. New cases on a temp copy: `split-files-copy-unchanged`, `-unlisted-file`, `-no-guard`, `-list-order`, `-listed-file-missing`. Each asserts its expected problem text, PASS in 5.1 and 7, and no temp folder is left.
  - `[low]` `[reject]` Blind: `Get-Help` of the main script no longer explains sub-steps (11g2, 13d, 14g) that its kept paragraphs mention. — The new step list in the help says each step file holds its description at the top, and the ticket asks for exactly this split ("Opis kroków w nagłówku dzieli się razem z kodem").
  - `[low]` `[patch]` Blind (also noted by Intent): the main script has no size or encoding check, so code could grow back into it (F8). — Fixed: `Get-ShapeProblems` applies the 600-line limit and the ASCII/no-BOM check to the main script too. It is 545 lines.
  - `[low]` `[patch]` Blind: the header boilerplate is plural in one-step files, and a help sentence in `check-checks-module.ps1` is indented like a bullet. — Fixed: singular wording in the headers of steps-11, -14 and -15 (header comment only), and the sentence is aligned.
  - `[medium]` → grouped with the first row, `[patch]` Edge: a listed step file with a syntax error fails only at its dot-source, after the profile copy and the account steps. — Same root cause and fix as the first row.
  - `[low]` `[patch]` Edge: a dot-source that throws between `Enter-Step` calls files the abort under the previous step's id. — Grouped with the first row. Pre-parsing removes the parse-error case. A missing file and the guard cannot throw there, and function definitions do not throw. The step code of each file starts with its `Enter-Step`.
  - `[low]` `[reject]` Edge: a helper file dot-sourced inside the `try`, or a step file at the top level, passes `split-files` while the run crashes. — The crash is loud: the setup reads a null `$StateTemplate`, or a step runs before `$app` exists. Code that fails loudly in a state never shown to be reachable is correct behaviour.
  - `[false]` `[reject]` Edge: the `Get-RunEntries` single-source check skips the folder (deletion kind). — Same refutation as the third row: `check-checks-module.ps1` covers the folder for every moved name.
  - `[medium]` `[patch]` Verification-gap (gap 1): the listing branch of `split-files` is untested, so a never-dot-sourced step file could ship with `VERDICT PASS`. — Same entry as the medium `split-files` row. The gap row is pre-verified, so it shares that route and fix.
  - `[low]` `[reject]` Verification-gap (gap 2): the position and shape of the missing-file loop are not pinned. If it were removed, a missing file would fail inside the `try` after setup. — The failure is still loud (exit 1, `run aborted`, `finally` cleans up), and removing the loop is unlikely. A static AST pin adds a check. The behaviour is covered by the scratch runs and by `split-files-listed-file-missing`.
  - `[false]` `[reject]` Intent: step 15 ran only its not-applicable branch live (no `-EpisodePrompts`). — Not a defect. Its code is byte-identical to the baseline (harness), and the dot-source semantics are proven by the 16 other steps live. `-EpisodePrompts` seeks on the real account and needs a run budget; the whole-epic acceptance covers it.
  - `[false]` `[reject]` Intent: the code-2 path (`noGate`/`promptGaps`) was not exercised live. — Not a defect. That path is the verdict code, which stayed in the main script unchanged. `check-dpad-verdict.ps1` covers it, and every run had a gate.
  - `[false]` `[reject]` Intent: reading R2 (put the shared functions into the module) was not adopted. — Not a defect. "Wspólne funkcje" are the nine helpers of entry 30, which still come from the module. 7.30 kept script-specific helpers in the scripts, and `check-checks-module` forbids redefining module names.
  - `[false]` `[reject]` Intent: the ticket says 2942 lines and the baseline has 3038. — Not a defect. Entries 26–30 grew the script after the retro counted it, and the plan works from the actual baseline.

### 2026-11-06 — Review pass
- Follow-up pass on the `built` plan, ran on UM760. The lenses read the diff since `f2e8176` without the plan.
- verdicts: 30 findings — high 0, medium 1, low 21, false 8, maybe-false 0
- findings:
  - `[low]` `[reject]` Blind: the step files depend on each other through script variables (`$window`, `$startScreen`, `$watchKeysRan`, `$summary` ...), and no header lists them. — The same variables were shared at baseline. Reordering files fails `enter-step-ids`, and dropping the last one now does too. Listing every variable in 8 headers is more than a direct correction, for a trap unlikely in everyday use.
  - `[low]` `[reject]` Blind: a step file is read from disk when it is dot-sourced, so an edit or checkout during a live run could mix versions, and the evidence records no file hashes. — Live checks run on a quiet tree, and the baseline did not record a commit either. Loading the files at the start would need script blocks, which the intent forbids. Hashes would be a new feature.
  - `[low]` `[reject]` Blind: `Test-ExtendedKey` in `helpers.ps1` copies the module's `Test-DefaultExtendedKey`. — Pre-existing: baseline line 477, and the same copy is in 4 other check scripts. 7.30's review rejected these copies. The intent forbids merging or renaming a helper here. The extended-key list is fixed by Windows, so no copy drifts in everyday use.
  - `[low]` `[reject]` Blind: `-BreakCase` cannot name a copy case; it gets "no case of that name" (exit 1 for the wrong reason). — The help offers only `split-files`. The copy cases fail through the same `Report` that `-BreakCase split-files` proves. Inverting each copy case adds a branch, and nobody would ask for it in everyday use.
  - `[low]` `[reject]` Blind: only 4 problem branches of `split-files` have permanent negative cases. The others are BOM, non-ASCII, parse, dot-source form and place, `Enter-Step` in the main or a helper, and `$ExcludedSteps` in a file. — The first pass checked each once on scratch copies (Verification evidence). A regression in a branch of the self-test itself is unlikely, and more cases add complexity.
  - `[low]` `[reject]` Blind: the copy cases do not assert that their edit changed the copy. — If an edit stops applying, the case fails loudly with "expected a problem matching ...". There is no false PASS, only a less direct message.
  - `[low]` `[reject]` Blind: `Get-SplitFiles` parses the tree 3 times, plus once per copy case. — Negligible: the self-test still finishes in seconds. Sharing one parse is a refactor with no named harm.
  - `[low]` `[reject]` Blind: the file list is kept by hand in the help, `$dpadFiles`, the dot-sources, the header ranges and the file names, and only `$dpadFiles` is pinned. — carried: same claim as the first pass's row on the help's step list and the file names (documentation drift); the code still reads as described.
  - `[low]` `[patch]` Blind: the step headers say "The description of the step(s), from the help of the script:", but the help no longer has them. — Fixed: line 3 of the 8 headers now says "moved here from the script's help". Header comment only; CRLF kept, 1 line per file in `git diff`.
  - `[low]` `[reject]` Blind: moved comments still say "this script" (`helpers.ps1:318`, `page-expressions.ps1:4`, `:179`, `:221`). — The intent requires the moved comment lines to stay byte-identical. Read as the check as a whole, "this script" is still true.
  - `[low]` `[patch]` Blind: the `check-checks-module.ps1` help leaves out `dpad-files-found` and says "the files that ... dot-sources" where the code scans every `*.ps1` of the folder. — Fixed: the help names the case and says "every *.ps1 in tools/check-netflix-dpad/", and that check-dpad-verdict checks that each one is dot-sourced. The code comment above `$dpadDir` is aligned.
  - `[low]` `[reject]` Blind: the equivalence harness and the generator are in a scratchpad, so the proof cannot be re-run from the repo. — The proof is one-time: after the merge, every later edit changes the code on purpose. This pass re-ran its own independent check (0 differences, and its sanity mutations reported). Committing a harness adds a tool.
  - `[low]` `[reject]` Edge: a listed step file that is empty or truncated but parses skips its steps silently, and the run still prints `VERDICT PASS`. — An empty file fails the guard check. With the `enter-step-ids` fix, a file that lost its `Enter-Step` calls fails too. A file cut after its `Enter-Step` is like deleting code at baseline. The suggested runtime "never entered" problem would add a `Problem` text, which the intent forbids.
  - `[low]` `[patch]` Edge: `enter-step-ids` checks 1..N, so removing the last steps' `Enter-Step` calls (ids 1..15) passes. — Fixed: exactly `1..$stepCount` with `$stepCount = 17`, the matrix row. On a scratch copy with the `Enter-Step` lines of 16 and 17 removed: the `HEAD` self-test gave `PASS enter-step-ids (15: ...)` and exit 0, the patched one `FAIL ... 1..17 in order: False` and exit 1, in 5.1 and 7. Grouped with the Intent row (e).
  - `[low]` `[reject]` Edge: dot-sourcing a step file from a console passes the guard, so step code runs without setup. — The intent defines the guard for a direct run ("run directly and not dot-sourced"). Dot-sourcing a step file by hand is a deliberate developer act. Requiring `$dpadDir` adds a condition and changes the guard pattern, for a case unlikely in everyday use.
  - `[low]` `[reject]` Verification-gap: the missing-file and parse check of the main script never runs in a test, and nothing pins its place or its exits. — carried: same claim as the first pass's gap 2 row (place and shape of the missing-file loop not pinned). The code still reads as described. That row's evidence over-credited `split-files-listed-file-missing`, which checks the self-test's own listing, not the loop. This pass re-ran the loop's behaviour on scratch copies in both editions: `missing`, `parse errors in`, exit 1, nothing touched.
  - `[low]` `[reject]` Verification-gap: nothing checks that a function defined in a step file is called only from that file and only below its definition; a call from an earlier step file would fail at run time. — Pre-verified gap; there are no such calls today. Only calls into a later file or above the definition fail, and they fail loudly (`run aborted: ... not recognized`, exit 1) the first time that path runs. Two new static checks are more than a direct correction.
  - `[medium]` `[patch]` Verification-gap: a top-level `return` in a step file now ends only that file. The run goes on, so later steps of a multi-step file never run, with no problem and `VERDICT PASS`, and nothing forbids it. — Pre-verified. Measured: dot-sourced, `exit` behaves the same in 5.1 and 7. Fixed: `Get-SplitProblems` reports a `return` or `exit` whose nearest script block is the file's own, and the new copy case `split-files-top-level-return` must report it.
    - On a scratch copy with `return` before step 13 and `exit 3` at the end of steps 14, the `HEAD` self-test gave exit 0. The patched one gave `FAIL split-files` with both lines named and exit 1, in 5.1 and 7.
    - The unchanged tree reports nothing: the `return`s inside functions and script blocks are not flagged.
  - `[false]` `[reject]` Intent (a): the missing-file check stands before the helper dot-sources, not after them. — The Plan Change Log gives the reason. The matrix's expected behaviour, exit 1 with `missing <path>` before the lock wait, the profile copy and `apps.json`, holds, and now also for a missing helper file.
  - `[false]` `[reject]` Intent (b): the parse-error stop is a second new exit path. — Not a change from the baseline: a syntax error in the single script stopped it before anything ran. The stop keeps that property for the split files.
  - `[false]` `[reject]` Intent (c): a loop and a second list (`$dpadFiles`) in the main script. — The matrix asks the main script to check every listed file. "No loop" is about the dot-sources, which stay one line each. `split-files` pins `$dpadFiles` to them, and `split-files-list-order` shows it.
  - `[false]` `[reject]` Intent (d): the help gains an intro paragraph, and the exit-code paragraph gains a sentence. — Every kept paragraph is still there. The intro introduces the step list the intent asks for, and the sentence documents the one allowed behaviour change.
  - `[low]` `[patch]` Intent (e): ids are checked as 1..N, not 1..17. — Same defect as the Edge row on `enter-step-ids`; fixed there.
  - `[false]` `[reject]` Intent (f): the 600-line limit also applies to the main script. — Stricter than the intent and broken by nothing: the main script has 545 lines. It is the first pass's patch against F8 growing back.
  - `[false]` `[reject]` Intent: the "step file run directly" row is tested only statically (the guard pattern), never with `-File`. — The first statement is pinned byte-for-byte to the guard whose runtime effect was measured. This pass ran all 10 files with `-File` in both editions: guard message, exit 1, no new process, `apps.json` unchanged.
  - `[low]` `[reject]` Intent: the "listed file missing" row is never run in a test; the copy case tests the self-test, not the main script's loop. — carried: same claim as the first pass's gap 2 row, see the Verification-gap row above.
  - `[low]` `[reject]` Intent: byte identity, the central rule, is covered by no test in the diff, because the harness is in the scratchpad. — Same root cause as the Blind row on the harness, and the same reason.
  - `[false]` `[reject]` Intent: the live run and `-BreakStep 8` rows are covered in the diff only by synthetic verdict cases. — ACs 3 and 4 give those runs to the orchestrating session, which recorded them: baseline and split exit 0 with the same 17 step lines and 183 stages, and `-BreakStep 8` exit 1.
  - `[false]` `[reject]` Intent: the `$ExcludedSteps` count covers only the main script and the listed files that parse. — The self-test still fails on any other file. An unlisted file fails `split-files` ("dot-sourced 0 times"), and a listed file that does not parse fails it too ("parse errors").
  - `[low]` `[reject]` Intent: nothing checks the ban on `$PSScriptRoot`, the place of the helper dot-sources, verbatim headers, line endings, the purpose comment or the help's step list. — carried: same claims as the first pass's rows on placement and on `$PSScriptRoot`, the descriptions and the line endings. The help's step list is the drift row. The code still reads as described.

## Design Notes

Dot-sourcing (`. <file>`) runs the file in the caller's scope. Inside the `try`, an exception in a step file therefore reaches the same `catch`. `$script:` variables, `$ErrorActionPreference` and the functions are the ones the main script has, so the moved code needs no change. The guard can be `if ($MyInvocation.InvocationName -ne '.') { throw '...' }`. Verify in both editions that it lets a dot-sourced file through and stops `-File`; otherwise pick another test that does both.

Main script after the split (shape):

```powershell
$dpadDir = Join-Path $PSScriptRoot 'check-netflix-dpad'
. (Join-Path $dpadDir 'helpers.ps1')
. (Join-Path $dpadDir 'page-expressions.ps1')
# ... setup as today ...
try {
    # ... install copy, profile, apps.json as today ...
    . (Join-Path $dpadDir 'steps-01-02-start-gate.ps1')
    # ... one line per step file ...
}
```

## Verification

**Commands:**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-dpad-verdict.ps1` and `pwsh -NoProfile -File tools/check-dpad-verdict.ps1` -- expected: exit 0; with `-BreakCase split-files` exit 1.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1` and the same under `pwsh -NoProfile -File` -- expected: exit 0.
- `tools/check-run-entries.ps1` in both editions -- expected: exit 0.
- Offline equivalence harness (scratchpad) against `baseline_revision` -- expected: 0 differences.
- Run each folder file directly in both editions (`powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad/<name>.ps1`, then the same under `pwsh -NoProfile -File`) -- expected: the guard message, a non-zero exit, and no MediaStation or Edge process started.
- On a scratch copy of `tools/`, rename one step file away and run the copied main script -- expected: exit 1 with `missing ...`. The real `apps.json` and `profiles\netflix-dpad-check` must be untouched; check that first.
- `wc -l tools/check-netflix-dpad/*.ps1` -- expected: each 600 or fewer.
- Orchestrating session only, with no other live check running: `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`, then `tools/check-netflix-dpad.ps1` and `tools/check-netflix-dpad.ps1 -BreakStep 8`, each with its output captured -- expected: per the ACs. Compare the step lines and the stage sequence with the baseline run.

**Evidence (implementation, ran on UM760, 2026-11-06; Windows PowerShell 5.1.26100.9711 and pwsh 7.6.9):**
- `check-dpad-verdict.ps1`: exit 0 in both editions (`PASS split-files (10 files ...)`, `PASS enter-step-ids (17: 1 2 ... 17)`, `PASS no-note-headers`, `PASS script-list (0 entries)`, all record cases). `-BreakCase split-files`: exit 1 in both, every file reported over the limit of 0.
- `split-files` negative cases on scratch copies of `tools/`, both editions, each exit 1: a missing step file, an extra `*.ps1` in the folder, `Enter-Step` in `helpers.ps1`, a guard removed, two step dot-sources swapped, `$dpadFiles` out of order, a file of 613 lines, a parse error, a non-ASCII byte. `$script:ExcludedSteps` added to a step file gave `FAIL list: 2 assignments`. The unchanged copy gave exit 0.
- `check-checks-module.ps1`: exit 0 in both (`parse`, `single-source`, `lock-callers` cover `check-netflix-dpad/*`). Negative on a scratch copy: a `function Note` in `helpers.ps1`, a bare `Wait-ForegroundLock` in steps 14 and a parse error in `page-expressions.ps1` each FAIL, labelled `check-netflix-dpad/<name>:<line>`.
- `check-run-entries.ps1`: exit 0 in both.
- Offline equivalence harness (scratchpad `equivalence.ps1`, baseline `f2e8176` in its CRLF form): **0 differences** in both editions. 82 functions on each side, with byte-identical `Extent.Text` and the same comment lines above each. 819 statements in the same sequence, top level and `try` body, with the `try` indentation removed. The same comments (218), plus the 2 comment lines above the new block. The same param block. Allowed and listed: the 10 dot-sources, `$dpadDir`, `$dpadFiles`, the missing-file `foreach`, the help. Sanity: a changed wait (`-Seconds 3` to 4 in steps 14), a changed constant in `Test-ExtendedKey` and two swapped step dot-sources were each reported.
- Each folder file run directly with `-File`, 10 files x 2 editions: the guard message, exit 1. No new MediaStation or msedge process, and `apps.json` had the same hash afterwards.
- Missing file: on a scratch copy of `tools/` with `steps-11-search.ps1` renamed away, the copied main script gave `missing <...>\check-netflix-dpad\steps-11-search.ps1` and exit 1 in both editions. Before and after: the same `apps.json` hash, no `apps.json.restore-bak`, no `profiles\netflix-dpad-check`, no evidence folder.
- The main script with `-MediaStation C:\nonexistent\MediaStation.exe`: the helper files load and the preflight stops with `VERDICT not applicable: MediaStation.exe not found` and exit 2 in both editions.
- Line counts: each folder file 93-427 lines, at most 600.
- Not run by the implementer (Never rule): the live baseline/split comparison and `-BreakStep 8` live; they are for the orchestrating session (ACs 3 and 4).

## Auto Run Result

Status: built. Follow-up review pass on the `built` plan. Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), identified with the AGENTS.md command, 2026-11-06.

**Summary.**
- `tools/check-netflix-dpad.ps1` had 3038 lines at `f2e8176`; it is now an entry point of 545 lines. It keeps the help, the parameters, the setup, the one `$ExcludedSteps` list (still `@()`), the problem and verdict functions, the preflight, the `try`/`catch`/`finally` and the verdict.
- The rest moved byte for byte into `tools/check-netflix-dpad/`: two helper files dot-sourced at the top level, and eight step files dot-sourced inside the `try`, in step order. Each file opens with its steps' descriptions and a guard against being run directly.
- A missing or unparseable split file stops the run with exit 1 before anything starts.
- This pass reviewed the whole change again and patched four entries, all in the offline self-tests and in comments. No statement that the live check runs changed.

**Files changed (story, since `f2e8176`).**
- `tools/check-netflix-dpad.ps1`: the entry point. It holds the step list in the help, `$dpadDir`/`$dpadFiles` with the missing-file and parse check, and one dot-source line per file.
- `tools/check-netflix-dpad/helpers.ps1` (427 lines) and `page-expressions.ps1` (325): the shared functions and the JS templates and expressions, in their original order.
- The eight step files, `steps-01-02-start-gate.ps1` to `steps-16-17-home-restart.ps1` (93–335 lines): the steps, each with its header, guard and own functions. This pass changed only header line 3.
- `tools/check-dpad-verdict.ps1`: the checks run across the files. It has `split-files` and six copy cases; this pass added the ban on top-level `return`/`exit`, its copy case, and step ids pinned to 1..17.
- `tools/check-checks-module.ps1`: the parse, definition and `lock-callers` checks cover `check-netflix-dpad/*.ps1`, plus `dpad-files-found`. This pass only changed the help wording.

**Review (follow-up, thorough: blind-hunter, edge-case-hunter, verification-gap, intent-alignment).** 30 findings: high 0, medium 1, low 21, false 8, maybe-false 0. Four rows are `carried` from the first pass's log.
- **Patched (4 entries: medium 1, low 3):**
  - A top-level `return`/`exit` in a folder file is now a `split-files` problem (medium). It ends only that file, so later steps never ran and the run still printed `VERDICT PASS`. A copy case covers it.
  - `enter-step-ids` requires exactly 1..17 (low; Edge and Intent (e)).
  - The step header wording (low).
  - The `check-checks-module.ps1` help (low).
- **Deferred:** none.
- **Rejected, with reasons in the triage log:**
  - Cross-file script variables undocumented (low: shared at baseline, reorder caught).
  - Files read at dot-source time (low: quiet tree, script blocks forbidden).
  - `Test-ExtendedKey` copy (low: pre-existing, merging forbidden, rejected in 7.30).
  - `-BreakCase` cannot name copy cases (low).
  - Untested `split-files` branches (low: checked once).
  - Copy edits not asserted (low: loud failure).
  - Triple parse (low: negligible).
  - Hand-kept file list (low, carried).
  - "this script" in moved comments (low: byte-identity rule).
  - Harness not in the repo, from Blind and from Intent (low: one-time proof, re-run independently).
  - Empty or truncated step file (low: caught statically, a runtime problem is forbidden).
  - Guard bypass by a manual dot-source (low: outside the guard's contract).
  - Missing-file loop untested, from Verification-gap and from Intent (low, carried).
  - Cross-file function calls (low: loud failure).
  - Checks the self-test lacks (low, carried).
  - Not defects (false): Intent (a), (b), (c), (d), (f), the guard row, the live rows, and the `$ExcludedSteps` scope.

**Follow-up review recommended: false.** This is a follow-up pass and it patched no `high` entry, so the work has converged. It patched 1 medium and 3 low.

**Verification (this pass; Windows PowerShell 5.1.26100.9711 and pwsh 7.6.9).**
- `tools/check-dpad-verdict.ps1`: exit 0 in both editions, 53 PASS and 0 FAIL. That includes `split-files`, the six `split-files-*` copy cases (the new `split-files-top-level-return` among them) and `enter-step-ids (17: 1 2 ... 17)`. With `-BreakCase split-files`: exit 1 in both.
- `tools/check-checks-module.ps1`: exit 0 in both, 39 PASS, with `PASS dpad-files-found (10 check-netflix-dpad/*.ps1)`.
- `tools/check-run-entries.ps1`: exit 0 in both, 24 PASS.
- The new checks, before and after, on scratch copies (scratchpad `demo-new-checks.ps1`). `HEAD` is the pre-patch self-test.

  | Copy | `HEAD` self-test | Patched self-test |
  |---|---|---|
  | `Enter-Step` lines of 16 and 17 removed | `PASS enter-step-ids (15: ...)`, exit 0 | `FAIL enter-step-ids`, exit 1 |
  | `return` before step 13, `exit 3` in steps 14 | exit 0 | `FAIL split-files` naming both lines, exit 1 |

  Both editions behave the same, and no `check-dpad-verdict-*` temp folder is left.
- Independent equivalence check against `f2e8176` (scratchpad `equivalence2.ps1`, written in this pass): **0 differences** in both editions.
  - 82 functions with byte-identical `Extent.Text`.
  - 152 top-level statements and 664 statements of the `try` body in the same order, with the helper and step files inlined and the lines left-trimmed.
  - The same catch, finally and param block. The same 218 comments, without the help and the header blocks.
  - Sanity: a changed wait in steps 14, a changed constant in `Test-ExtendedKey` and two swapped step dot-sources are each reported, and the unchanged copy gives 0.
- Runtime, offline (scratchpad `runtime-checks.ps1`), in both editions:
  - Each of the 10 folder files run with `-File`: the guard message, exit 1.
  - On scratch copies, a removed `steps-11-search.ps1`: `missing <path>`, exit 1. A parse error in `steps-15`: `parse errors in <path>`, exit 1. The unchanged copy with `-MediaStation C:\nonexistent\MediaStation.exe`: `VERDICT not applicable: MediaStation.exe not found`, exit 2, so the helper files loaded.
  - Before and after: the same `apps.json` hash, no `apps.json.restore-bak`, no `profiles\netflix-dpad-check`, no new evidence folder, no new MediaStation or msedge process.
- Line counts: folder files 93–427 and the main script 545, all at most 600. ASCII, no BOM, CRLF in the work tree (`git ls-files --eol`: `i/lf w/crlf` for every file).
- Live `tools/check-netflix-dpad.ps1`: not re-run in this pass.
  - The last live PASS is `netflix-dpad-evidence-20261106-062934`: code 0, summary at 06:34:32 UTC, on the tree committed at 06:36:57 UTC as `3a81e1ad72c79b6ae0e7fc5e5387d79f6bf7ba5e`.
  - Since then, the only change to the files the live check loads is comment line 3 of the 8 step headers; the equivalence check confirms it. The two self-tests that changed are not loaded by the live run.
  - Preconditions held (no `foreground.lock`, no `MediaStation-PauseMeasure` task, no MediaStation process). But the console session showed input within the last minute, and a live run takes the foreground and injects keys.
  - ACs 3 and 4 stand on the first pass's live runs: baseline and split exit 0 with the same 17 step lines and 183 stages, and `-BreakStep 8` exit 1.

**Residual risks.**
- Step 15's body with `-EpisodePrompts` ran on neither side live. It is byte-identical, and the whole-epic acceptance on UM760 covers it.
- Old `file:line` citations of `tools/check-netflix-dpad.ps1` (open DW entries, "krok 15") now point into the step files. The step numbers still identify them.
- `$stepCount = 17` in `check-dpad-verdict.ps1` must be raised by any ticket that adds a step. If it is not, `enter-step-ids` fails loudly.
- Not pinned by a test, rejected as low and logged: the place of the missing-file loop, cross-file function calls, and the help's step list.
- The `bmad-build-auto` skill reported that its module record `bmod-method` is not installed beside it. The setup offers `npx skills add bmad-code-org/BMAD-METHOD --skill bmod-method`; nothing in this run depended on it.

