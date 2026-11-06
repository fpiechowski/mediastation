---
title: 'Story 7.30: tools/check-* scripts share one PowerShell module instead of copies'
type: 'refactor'
ticket: '30'
created: '2026-11-06'
status: done
baseline_revision: '5a3e6731f7a920c91b289408034e53b7e3a48b43'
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
deferred:
  - summary: >-
      Test-LockOwnerAlive treats a pid whose StartTime cannot be read (reused by a protected or other-user process) as alive, so the lock stays held until the timeout.
    evidence: |-
      tools/MediaStation.Checks.psm1 Test-LockOwnerAlive returns $true from its catch; Get-Process StartTime throws Access is denied for such processes. Moved verbatim from tools/pause-measure.ps1 (pre-existing); still better than the old copies, which held for any live pid.
    location: >-
      tools/MediaStation.Checks.psm1 (Test-LockOwnerAlive)
    severity: low
  - summary: >-
      check-smoke Save-Screenshot is DPI-unaware and captures the top-left quarter of the screen at 200%.
    evidence: |-
      tools/check-smoke.ps1:201-205 uses [System.Windows.Forms.Screen]::PrimaryScreen.Bounds without SetProcessDPIAware or a thread DPI context; in this process SystemInformation.VirtualScreen is 1920x1080 on the 3840x2160 UM760 screen. Not Save-Evidence, so outside 7.30.
    location: >-
      tools/check-smoke.ps1:201
    severity: low
  - summary: >-
      No project rule tells new tools/*.ps1 scripts to import MediaStation.Checks.psm1 instead of copying helpers, or to run check-checks-module.ps1 and check-run-entries.ps1 when tools/ changes.
    evidence: |-
      AGENTS.md mentions the module only in the foreground-lock sentence; retro A6/F9 shows copies drift when nothing points at the shared place. The fix edits agent context (AGENTS.md).
    location: >-
      AGENTS.md
    severity: low
  - summary: >-
      Note with NoteFile writes through Add-Content -Encoding UTF8, so Windows PowerShell 5.1 starts the file with a BOM and pwsh 7 does not.
    evidence: |-
      tools/MediaStation.Checks.psm1 Note; the same call as the old copies in check-home-s10.ps1 and spike-3-11.ps1 (pre-existing).
    location: >-
      tools/MediaStation.Checks.psm1 (Note)
    severity: low
  - summary: >-
      Merged-rule changes in checks without a live run in 7.30 (browserhost-errors, reconnect, reload, restart, e2e, moonlight-return, foreground-report, netflix-pause, netflix-playback, netflix-screens, inject-power) are unverified live.
    evidence: |-
      Changes: Set-Front without an Alt tap over a window already on top, the extended flag in errors, the run cut at another pid's start, two log files, 100 ms polling. Live in 7.30 only check-netflix-dpad, check-browserhost-tracer, check-browserhost-adopt and check-home-s10 -Targets shell-hung (all exit 0). Settled by one live run of each listed check on UM760.
    location: >-
      tools/check-*.ps1
    severity: medium (unverified)
  - summary: >-
      check-browserhost-errors, -reconnect, -restart, -tracer, check-home-s10 and check-moonlight-return take the foreground but never wait for foreground.lock, so once the pause measurement is installed again they can take the foreground during its hold.
    evidence: |-
      None of the six scripts calls Wait-ForegroundLock or sets LockPath, at 5a3e673 (0 matches each) and after 7.30; the other foreground checks do (`$lockReason = Wait-ForegroundLock` then `if ($lockReason) { Stop-CouldNotRun $lockReason }`). Pre-existing, not caused by 7.30; AGENTS.md's lock rule speaks of "the checks' Wait-ForegroundLock". The measurement has not been scheduled since 2026-11-05 (7.24). Found by blind-hunter in the 7.30 follow-up review.
    location: >-
      tools/check-browserhost-errors.ps1, tools/check-browserhost-reconnect.ps1, tools/check-browserhost-restart.ps1, tools/check-browserhost-tracer.ps1, tools/check-home-s10.ps1, tools/check-moonlight-return.ps1
    severity: medium
---

<intent-contract>

## Intent

**Problem:** Nine helpers (`Note`, `Wait-For`, `Get-RunEntries`, `Add-Jsonl`, `Send-Key`, `Set-Front`, `Stop-Profile`, `Save-Evidence`, `Wait-ForegroundLock`) are copied into 7–19 scripts in `tools/` (plus an inline lock wait in `check-smoke.ps1` `Get-LiveBlocker`), and the copies have drifted: some screenshots are not DPI-aware (DW-76, DW-120), some `Get-RunEntries` read only the newest log file (DW-92), and no copy of the lock wait knows pid reuse (AGENTS.md). Retro A6 / F9 of this epic, A3 of epic-browserhost.

**Approach:** One module `tools/MediaStation.Checks.psm1` holds one merged version of each helper plus `Get-ForegroundLockState` and `Test-LockOwnerAlive` moved out of `tools/pause-measure.ps1`. Every `tools/*.ps1` that had a copy imports it. The module reads per-script state from a context set once per script with `Set-CheckContext`, so call sites stay the same. Every behaviour difference between the copies is settled by one rule, named under Design Notes.

## Boundaries & Constraints

**Always:**
- Machine: planned on UM760 (`MEDIASTATION`, board `F7BSI`, `EliteMini Series`). Re-identify before verification and record it.
- Module and every touched script parse and run in Windows PowerShell 5.1 and PowerShell 7 (no ternary, no `??`, no `-Parallel`). `pause-measure.ps1` stays `#Requires -Version 7.0`.
- Import as `Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking`, placed before the first call to a module function.
- The module sets `$ErrorActionPreference = 'Stop'` at module scope (every caller does; a module does not inherit it). It owns its own interop type (`Add-Type -Namespace MediaStationChecks -Name Native`, guarded with `-as [type]`). It never reads caller variables implicitly: only through `Set-CheckContext`, explicit parameters, or callback scriptblocks.
- Verdicts, exit codes, step ids, PROBLEM texts and evidence file names of every check stay the same. Evidence records may gain fields.
- Remove the copies. Script-specific helpers that are not on the list (`Get-ProfileProcesses`, `Get-Foreground*`, `Get-Geometry`, `Stop-CouldNotRun`, `Add-ProblemRecord`, `Test-ExtendedKey`, `Send-KeyDown/Up`) stay in the scripts.

**Never:**
- No change under `src/`, `web/` or `tests/`. No split of `check-netflix-dpad.ps1` (entry 31). Its `$ExcludedSteps` stays empty.
- Do not dot-source a `.ps1` instead of the module. Do not use `$PSCmdlet.SessionState` lookups of caller variables.
- Never call `exit` inside the module.
- Do not touch `check-smoke.ps1`'s own screenshot helper or `check-moonlight-return.ps1`'s capture: they are not `Save-Evidence`.
- The implementer runs no live check (`check-netflix-*`, `check-browserhost-*` without `-SelfTest`, `check-smoke`, `check-home-s10` live passes). The orchestrating session runs them.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Run across UTC midnight | start line in the older of 2 files | entries from start, then the newest file (every script) | — |
| Rejected second instance | `check-smoke` main run, then another pid's `start`…`stop`, then a main `appLaunch` | `Get-RunEntries -ThroughOtherStarts` still returns the `appLaunch` | — |
| Lock pid reused | lock `pid` alive but started after `startedAt` | `Wait-ForegroundLock` returns `''` (free) and logs a note | — |
| Lock held | live foreign owner | waits in 15 s polls, then returns `foreground.lock still held after N minutes` | caller turns the reason into its could-not-run, as today |
| Screenshot at 200 % | per-monitor DPI | full physical virtual screen (3840×2160 on UM760) | failure → `OnProblem` callback `"<stage>: screenshot failed: …"` |
| Condition true at deadline | `Wait-For` | `$true` after one last check | `-What` set → `timeout: <What>` on `$false` |

</intent-contract>

## Code Map

- Copies to remove: `grep -n "^\s*function <name>\b" tools/*.ps1` (19 `Note`, 18 `Wait-For`, 17 `Get-RunEntries`, 14 `Add-Jsonl`, 12 `Send-Key`, 12 `Set-Front`, 12 `Stop-Profile`, 9 `Save-Evidence`, 8 `Wait-ForegroundLock`). Also `check-smoke.ps1:278` `Get-LiveBlocker` (inline lock wait) and `:124` `Get-RunLines`.
- `tools/pause-measure.ps1:355-380` -- `Test-LockOwnerAlive` and `Get-ForegroundLockState` move to the module. `Enter/Exit-ForegroundLock` and the lock writing stay. `-SelfTest` (`:1661`, lock asserts `:1814-1851`, stubs in `Invoke-StubbedSelfTest :1154`) must stay green.
- Per-script state behind the copies: `$evidenceDir`, `$evidenceJsonl` (`$stepsJsonl` in check-smoke), `$utf8`, `$problems`, `$native`, `$LogsDir`, `$lockPath`/`$LockPath`, `$LockWaitMinutes`, `$profileDir` via `Get-ProfileProcesses`, `$Out` (Note file in `check-home-s10`, `spike-3-11`). Assigned once near the top of each script (e.g. `check-netflix-dpad.ps1:306-327`).
- `tools/check-run-entries.ps1` -- today AST-extracts `Get-RunEntries` from 8 scripts. Its `-Baseline` mode reads old revisions and stays.
- `tools/check-dpad-verdict.ps1:42` -- AST-extracts `Note` from `check-netflix-dpad.ps1`. After the move it gets `Note` from the module.
- `Get-RunEntries` callers with other semantics: `check-home-s10.ps1:182` (`-Entries` fixture mode at `:702`), `inject-power.ps1:164` (`-AppProcessId`), `spike-3-11.ps1:162` (`-Entries`, self-test `:233-234` expects counts), `check-smoke.ps1:156`.
- `Save-Evidence` callers that use the returned record: adopt, errors, reconnect, restart, tracer (e.g. `check-browserhost-reconnect.ps1:294`).
- `AGENTS.md:17` -- says the checks' lock wait knows only two cases; also check-smoke help `:33-34`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-76 (`:708`), DW-92 (`:823`), DW-120 (`:1046`). Resolution format: `status: done <date>` plus a `resolution:` line (see DW-96 `:862`).

## Tasks & Acceptance

**Execution:**
- [x] `tools/MediaStation.Checks.psm1` (new) -- `Set-CheckContext` (named params: `LogsDir`, `EvidenceDir`, `EvidenceJsonl`, `LockPath`, `LockWaitMinutes`, `NoteFile`, `OnProblem`, `Foreground`, `Geometry`, `ProfileProcesses`; it merges, so a later call changes one key) plus the nine merged helpers, `Get-ForegroundLockState` and `Test-LockOwnerAlive`, implemented by the rules in Design Notes; `Export-ModuleMember` for exactly these -- single source.
- [x] Every `tools/*.ps1` listed in the Code Map -- import the module, call `Set-CheckContext` once the state exists, delete the copies, adapt the call sites below. Keep call sites unchanged otherwise. Bare `Wait-ForegroundLock` calls become `$r = Wait-ForegroundLock; if ($r) { Stop-CouldNotRun $r }`. `Get-LiveBlocker` uses `Wait-ForegroundLock`. `check-smoke` uses `Get-RunEntries -ThroughOtherStarts` and drops `Get-RunLines` (`-Raw` where it needs lines). `Save-Evidence` calls whose value is used get `-PassThru`. `check-home-s10` and `spike-3-11` fixture or self-test reads use `-Path` (spike writes its synthetic entries to a temp `mediastation-*.jsonl`). Their expected counts follow the start-line rule. `inject-power` uses `-ProcessId`. Help text that describes a removed copy is updated -- ticket scope.
- [x] `tools/pause-measure.ps1` -- import the module and delete the two moved functions. `-SelfTest` under pwsh exit 0. If a stub in its self-test must reach the moved function, the test passes the stub explicitly. It does not redefine the module function.
- [x] `tools/check-run-entries.ps1` -- import the module and run the existing cases against `Get-RunEntries -LogsDir <temp>`. Add cases for `-ThroughOtherStarts` (rejected instance inside the main run; own `stop` ends the run), `-Path`, `-Raw`. Replace the "copies identical" check with "no `tools/*.ps1` except the module defines `Get-RunEntries`" -- ticket: tests the module, not copies.
- [x] `tools/check-checks-module.ps1` (new, pattern of `check-run-entries.ps1`: PASS/FAIL per case, exit 0/1, nothing started) -- every `tools/*.ps1` and the module parse without errors. No `tools/*.ps1` other than the module defines any of the 11 moved names (AST). Module imports in the running edition. Cases: `Wait-ForegroundLock` free / dead pid / pid reuse (lock `startedAt` before this process's start) / empty file older than 5 s / held (`LockWaitMinutes 0` returns the reason) / `own`. `Get-ForegroundLockState` states. `Wait-For` final check and `timeout: <What>`. `Add-Jsonl` writes UTF-8 without BOM with a non-ASCII path. `Note` with and without `NoteFile`. `Save-Evidence` without a window writes a record with `screenshot` or reports through `OnProblem`, and `-PassThru` returns it.
- [x] `tools/check-dpad-verdict.ps1` -- take `Note` from the module, not from the script's AST. All cases stay green.
- [x] `AGENTS.md` -- the lock sentence: the checks' `Wait-ForegroundLock` (module) knows all three cases. Update the path of `Get-ForegroundLockState` -- the docs must not contradict the code.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-76, DW-92 and DW-120 become `status: done 2026-11-06` with a `resolution:` naming ticket 7.30, the module and the evidence. The orchestrating session fills in the live evidence.

**Acceptance Criteria:**
- Given the tree after the change, when `tools/check-checks-module.ps1` runs under Windows PowerShell 5.1 and under pwsh 7, then it exits 0, including the parse check and the "no definition outside the module" check.
- Given the tree, when `tools/check-run-entries.ps1`, `tools/check-dpad-verdict.ps1` and every `-SelfTest` that passed at baseline run (`pause-measure` in pwsh only; the others in 5.1 and 7), then each exits 0.
- Given a Release publish, when the orchestrating session runs `tools/check-netflix-dpad.ps1`, `tools/check-smoke.ps1` and `tools/check-home-s10.ps1 -InjectHome` on the current machine, then each exits 0. For the D-pad check, code 2 from `noGate`/`promptGaps` alone also counts (entry 26). A check that cannot start (no session, `limit`, a held lock) is recorded as not applicable with its reason.
- Given a `Save-Evidence` screenshot on UM760 at 200 %, when its PNG is inspected, then it is 3840×2160 (DW-76, DW-120).

## Implementation Notes

Machine: ran on UM760 (`MEDIASTATION`, board `F7BSI`, `EliteMini Series`), identified 2026-11-06 before verification.

- Module `tools/MediaStation.Checks.psm1`: `Set-CheckContext` plus the 11 names, exactly these exported. Internal helpers `Read-LogLines`, `Read-LockRecord`, `Test-DefaultExtendedKey` stay private. Context defaults: `LockPath` = the real `foreground.lock`, `LockWaitMinutes` = 240.
- `Wait-ForegroundLock` notes: dead pid `foreground.lock names the dead pid N`; reuse `... the dead pid N: that process started after the lock`; old unreadable file `foreground.lock is an unreadable file older than 5 s`.
- `Save-Evidence` always writes `iconic` and `visible` (`false` for a zero or dead window, as the copies did); `browserWindow`, `browserWindowAlive` and `geometry` only with a non-zero window (review).
- `Save-Evidence` with no `OnProblem` set writes the failure as a `PROBLEM` note. Every script that had a copy sets `OnProblem` (`$problems.Add`, or `Add-ProblemRecord` in check-netflix-dpad), `Foreground` (`Get-Foreground` or `Get-ForegroundPid`), `Geometry` where it had `Get-Geometry` (restart, errors, tracer), `ProfileProcesses`.
- `Get-RunEntries` keeps the throw of the 7.25 rule when the directory has no `mediastation-*.jsonl` (smoke's `Get-RunLines` and the all-files readers of home-s10, inject-power and spike returned nothing there). Live, the log of the process exists before the first read.
- `-ThroughOtherStarts` keeps the lines of a nested start...stop (as `Get-RunLines` did); only the end detection skips them.
- e2e: `Invoke-TaskKill` is equivalent to the module's kill (`taskkill /PID /T /F` under a local `Continue`, errors swallowed), so `Stop-Profile` comes from the module. `Invoke-TaskKill` stays for its other caller (the phase process tree on timeout).
- home-s10: `Get-LogPaths` was used only by the removed copy and went too; its self-test reads the fixture with `-Path` (run entries 10 with the start line, no expected count changes). inject-power: `Read-LogEntries` went with the copy; `Get-LogPaths` and `Read-LogLines` stay; every `Get-RunEntries` call passes `-Path @(Get-LogPaths)`, so it still reads all log files oldest first (review: it attaches to a shell that may have started days ago), and `-ThroughOtherStarts`, so a second instance that was started and rejected meanwhile does not end the run (follow-up review; the baseline copy read every line after the shell's last start); its help says both. `check-run-entries.ps1` case `through-other-starts-callers` pins the switch at every call in check-smoke and inject-power. spike-3-11: the self-test writes its lines to a temp `mediastation-spike-selftest-*.jsonl`, expected run count 6 -> 7 (start line).
- pause-measure: imports the module from `$PSScriptRoot`. `-Action Install` now also copies the module next to the runner copy (`runner\MediaStation.Checks.psm1`), because the task runs the copy; the install self-test asserts both copies (`copy,copy,register`). No stub reaches the moved functions.
- check-checks-module parse check: a file with `#Requires -Version` above the running edition (pause-measure.ps1, 7.0, `0x80000003u` literals that 5.1 cannot parse, also at baseline) is parsed only in pwsh and named in an `info:` line under 5.1.
- check-smoke help (lines 33-35) and AGENTS.md describe the module's lock rule.
- `lock-callers` (follow-up review): an assigned reason counts only when the very next statement is an `if` on that variable whose body has `Stop-CouldNotRun`, `return`, `throw` or `exit`; a call used as an `if` condition needs such a body too. The self-test's own calls are skipped, and `lock-callers-rule` runs the rule on 7 short sources (3 pass, 4 fail).

## Verification Evidence (implementer, UM760, 2026-11-06)

- `tools/check-checks-module.ps1`: exit 0 in Windows PowerShell 5.1.26100 and pwsh 7.6.9 (after the review: also a minimized form of its own for Save-Evidence, Stop-Profile with a dead and a live root and without a callback, and `lock-callers`, the AST case that no `Wait-ForegroundLock` is a bare statement). Its `Save-Evidence` screenshot (no window) is 3840x2160 at 200% on UM760 in both editions.
- `tools/check-run-entries.ps1`: exit 0 in 5.1 and 7 (22 module cases, including LogsDir from Set-CheckContext and after a one-key call, + single-source); `-Baseline 5a3e673` runs the old copies, informational.
- `tools/check-dpad-verdict.ps1`: exit 0 in 5.1 and 7; `-BreakCase counted-problem` exit 1.
- `-SelfTest` exit 0 in 5.1 and 7: check-home-s10, check-netflix-pause, check-foreground-report, check-browserhost-cdp-reset, check-browserhost-e2e, check-shell-long-title, inject-power, spike-3-11, check-netflix-preflight. `pwsh -NoProfile -File tools/pause-measure.ps1 -SelfTest`: VERDICT PASS, exit 0.
- The plan's `grep -nE "^\s*function (Note|...|Test-LockOwnerAlive)\b" tools/*.ps1`: no output.
- No change under `src/`, `web/`, `tests/`.
- Not run by the implementer (plan: orchestrating session): Release publish, `tools/check-netflix-dpad.ps1`, `tools/check-smoke.ps1`, `tools/check-home-s10.ps1 -InjectHome`; their exit codes, evidence dirs and one live `Save-Evidence` PNG size go here and into the `resolution:` of DW-76, DW-92 and DW-120.

## Verification Evidence (orchestrating session, ran on UM760, 2026-11-06)

Machine identified before verification: `MEDIASTATION`, board `F7BSI`, `EliteMini Series` (UM760). Before the live runs, `foreground.lock` was absent, `MediaStation-PauseMeasure` was not registered, no other check was running, and the console session was active.

- After the review patches, every offline command of `## Verification` gives exit 0, in Windows PowerShell 5.1 and pwsh 7 (`pause-measure` in pwsh only). That includes the new `save-evidence-physical-pixels` (screenshot 3840x2160 vs display mode 3840x2160; a DPI-unaware process sees 1920x1080), `save-evidence-window`, `save-evidence-window-gone`, the `stop-profile-*` cases and `lock-callers`. The definition grep finds nothing, and no ping.exe is left over.
- `dotnet restore tests/MediaStation.Core.Tests` and `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`: exit 0.
- Live `tools/check-netflix-dpad.ps1`: **exit 0**, 04:53:22–04:58:13 UTC, `VERDICT PASS`, evidence `%LOCALAPPDATA%\MediaStation\logs\netflix-dpad-evidence-20261106-045323`. All 17 PNGs are 3840x2160 (module `Save-Evidence`), and the gate ran, so there was no noGate.
- Live `tools/check-smoke.ps1`: **exit 2, not applicable**. Reason: `CDP port 9222 is already listening`. The listener is `Nimbalyst.exe` (pid 13316, another app of the user, running since 2026-11-05 22:10, not closed). The offline steps pass: bad arguments, unknown app, not web (they read runs through `Get-RunEntries -ThroughOtherStarts`). Evidence `smoke-evidence-20261106-045929`. A first attempt exited 1 with `Get-FileHash` not recognized. The cause was the launch, not the change: a powershell.exe started under the session's pwsh inherited PowerShell 7's `PSModulePath`. The relaunch cleared it.
- Live `tools/check-home-s10.ps1 -InjectHome`, default targets: exit 1. Shell hung 4/16 and shell on top 4/4. `edge`/`desktop` gave "no action" and `moonlight` "no target window": this is by design, per the script's help (AD-8 gate drops an injected Home over a foreign window, DW-75; Moonlight not open). With `-InjectHome -Targets shell-hung`: **exit 0**, shell hung 4/4, shell on top 4/4, pass 2 `stop exitCode 0`. Log: `check-home-s10-20261106-050742.log`.
- Extra live runs of non-Netflix checks that use the most merged helpers (`Set-Front`, `Send-Key`, `Save-Evidence` with window and geometry, `Get-RunEntries` cut at another pid's start):
  - `tools/check-browserhost-tracer.ps1 -CdpPort 9230`: **exit 0**, PASS, evidence `browserhost-tracer-evidence-20261106-050846`. `re-entry-3.png` (the DW-76 file) and every other PNG are 3840x2160. On 9222 it first refused with "Port 9222 is already listening" (the same app).
  - `tools/check-browserhost-adopt.ps1 -CdpPort 9230`: **exit 0**, PASS, evidence `browserhost-adopt-evidence-20261106-050936`.
- Cleanup after the runs: no MediaStation process and no Edge on a MediaStation check profile; the check profiles are gone, and `apps.json` is unchanged (2026-10-28).
- DW-76, DW-92 and DW-120 `resolution:` lines carry this evidence.

## Verification Evidence (follow-up review, ran on UM760, 2026-11-06)

Machine identified before verification: `MEDIASTATION`, board `F7BSI`, `EliteMini Series` (UM760). `foreground.lock` absent, `MediaStation-PauseMeasure` not registered, no other check running, console session active. CDP port 9222 is still held by `Nimbalyst.exe` (pid 13316, since 2026-11-05 22:10).

- The defect before the patch, live: a scratch driver started the published `MediaStation.exe` (pid 22556), launched a second plain instance (pid 7628: `start`, `instanceRejected {mode: run}`, `stop {exitCode: 3}`), then ran `tools/inject-power.ps1` at `3b6175a` in 5.1: **exit 1**, `powerSignalInjected: expected 3, got 0`, `powerSignal (injected): expected 3, got 0`, `systemResumed: expected 2, got 0`, `WARN: no stop entry`. Yet the log held all 3 markers, their `powerSignal`/`systemResumed`/`snapshotPublished` and `stop {exitCode: 0}`.
- After the patch (`-ThroughOtherStarts` in inject-power), with the same driver and a rejected second instance: **exit 0** in Windows PowerShell 5.1 (shell pid 22508, rejected 23436) and **exit 0** in pwsh 7 (shell 23600, rejected 11636). Both runs print `OK: 3 powerSignal, 2 systemResumed ..., 3 powerSignalInjected` and `stop: exitCode 0`. Without a second instance: **exit 0** in 5.1. Afterwards no MediaStation process is left. One driver attempt did not start inject-power because of a broken path in the driver; the shell it had started was closed with `stop {exitCode: 0}`.
- Offline, after the patches, both editions: every command of `## Verification` gives exit 0 (`pause-measure -SelfTest` in pwsh only), the definition grep gives no output, and no ping.exe is left over. New: `PASS lock-callers` (9 calls), `PASS lock-callers-rule` and `PASS through-other-starts-callers`. `save-evidence-physical-pixels`: 3840x2160 in both editions.
- Mutants on a temp copy of `tools/`, both editions: with line 1247 of `check-netflix-pause.ps1` removed, the module self-test prints `FAIL lock-callers: 9 call(s); not stopping on the reason: check-netflix-pause.ps1:1246` (exit 1); before this pass `lock-callers` accepted that shape. With `-ThroughOtherStarts` dropped at `check-smoke.ps1:465` and at one inject-power call, `check-run-entries.ps1` prints `FAIL through-other-starts-callers: ... check-smoke.ps1:465, inject-power.ps1:292` (exit 1).
- Not re-run: the live checks of the first pass. This pass changes only a comment in the module, plus inject-power and two self-tests, so their results stand. `check-smoke` live: still not applicable, because port 9222 is held.

## Plan Change Log

## Review Triage Log

### 2026-11-06 — Review pass
- verdicts: 27 findings — high 0, medium 8, low 16, false 2, maybe-false 1
- findings:
  - `[low]` `[reject]` Blind: spike-3-11 `.md` report (heading, `Format-Row` table rows, `<!-- -->` comments) gains a `HH:mm:ss.fff` prefix through `Note` — real (`spike-3-11.ps1:321,340,348,359`), but spike-3-11 is the finished epic-3 spike, not run in any check or acceptance; the fix needs a second writer or a new `Note` switch (public surface).
  - `[medium]` `[patch]` Blind: inject-power attaches to an already-running instance (it does not start one), so with the two-newest-files rule a shell up for more than two UTC midnights (normal on UM760) has no `start` line → empty run → false `No snapshotPublished` — patch: every `Get-RunEntries` call in inject-power passes `-Path @(Get-LogPaths)` (all files, as before), help text restored.
  - `[low]` `[reject]` Blind: `save-evidence-physical-pixels` is skipped (info line) when the capture fails or WMI has no mode, so exit 0 alone need not prove DPI — on UM760 the case ran and passed in both editions (3840x2160 vs mode 3840x2160); a hard fail would break the test in a session without a desktop; not met in everyday use.
  - `[low]` `[defer]` Blind: `Test-LockOwnerAlive` returns `$true` from its `catch` when `StartTime` is unreadable (pid reused by a protected or other-user process), so the lock stays `held` until the timeout — pre-existing in the function moved verbatim from `pause-measure.ps1`; for the checks it is still strictly better than before (any live pid was `held`).
  - `[low]` `[patch]` Blind: no test calls `Get-RunEntries` without `-LogsDir`/`-Path`, the path every converted script uses (LogsDir from `Set-CheckContext`, kept across a later one-key call) — patch: context cases in `check-run-entries.ps1`.
  - `[medium]` `[patch]` Blind: `Stop-Profile`, `Send-Key`, `Set-Front` and `Save-Evidence` with a real window are not tested; callers read `iconic`/`visible`/`geometry` from the record — patch (grouped with the two verification-gap rows below): window and `Stop-Profile` cases in `check-checks-module.ps1`; `Send-Key`/`Set-Front` stay with the live checks (they inject real keys and change the foreground).
  - `[low]` `[patch]` Blind: records with `Window = 0` lose `iconic`/`visible` that the copies in action, adopt, reload, check-netflix-dpad and check-netflix-pause always wrote (`false`) — evidence-only (no verdict reads them from a zero-window record), but the plan allows only gained fields — patch: the module always writes `iconic`/`visible` (`false` for a zero or dead window).
  - `[low]` `[defer]` Blind: `check-smoke.ps1` `Save-Screenshot` (`:201-205`, `PrimaryScreen.Bounds`, no DPI awareness) captures the top-left quarter at 200% — pre-existing, not `Save-Evidence`; recorded as deferred so it gets a ledger entry.
  - `[low]` `[reject]` Blind: other copies remain (`Test-ExtendedKey` in 5 scripts and privately in the module, `Send-KeyDown/Up`, `Get-Foreground*`, `Stop-CouldNotRun`), plus unused `$utf8`/`$SW_RESTORE` — the ticket names the nine helpers. The two key tables have the same values today. Sharing them needs a new export (public surface), and the unused variables harm nothing.
  - `[medium]` `[patch]` Blind: DW-76, DW-92, DW-120 are `done` and point at live evidence the plan does not hold yet — patch: the orchestrating session runs the live checks and writes their exit codes, evidence dirs and PNG size into the plan and the three `resolution:` lines before commit.
  - `[low]` `[reject]` Blind: home-s10 and spike now throw `no mediastation-*.jsonl` inside a `Wait-For` poll where the old readers returned nothing — needs a LogsDir with no MediaStation log at all (a machine where the app never ran); the 7.25 rule already threw for 8 scripts; not met in everyday use.
  - `[low]` `[defer]` Blind: no project rule tells new `tools/*.ps1` to import the module or to run its self-tests — the fix edits AGENTS.md (agent context).
  - `[low]` `[defer]` Blind: `Note` with `NoteFile` uses `Add-Content -Encoding UTF8`, so 5.1 writes a BOM and pwsh does not — pre-existing: the same call as home-s10's and spike's copies.
  - `[low]` `[reject]` Blind: plan gaps (empty triage log while lenses ran, a missing blank line, preflight self-test listed) — fix edits this build's plan; the triage log is this entry.
  - `[medium]` `[patch]` Edge: inject-power long-running instance — same defect and patch as the Blind row above.
  - `[low]` `[reject]` Edge: spike-3-11 report timestamp — same as the Blind row above.
  - `[false]` `[reject]` Edge: a lock without `startedAt` makes a live owner `dead` — `[DateTimeOffset]$null` throws (`Cannot convert null to type "System.DateTimeOffset"`, checked in 5.1), the `catch` in `Test-LockOwnerAlive` returns `$true`, so the lock is `held`.
  - `[low]` `[patch]` Edge: `check-checks-module.ps1` help says "two short cmd.exe processes" while it starts cmd.exe and a 600 s ping.exe — patch: help text names both processes and the kill in `finally`.
  - `[medium]` `[patch]` Verification gap: `Save-Evidence` with a window (`browserWindowAlive`, `iconic`, `visible`, `geometry`) has no test, though tracer, adopt, errors and restart verdicts read them — patch: a WinForms window case (minimized → `iconic`, `Geometry` gets the handle) and a destroyed-handle case.
  - `[medium]` `[patch]` Verification gap: the module's `Stop-Profile` is never run by a test — patch: dead-pid root does not throw in 5.1, a live root is gone, no callback throws.
  - `[medium]` `[patch]` Verification gap: nothing checks that callers act on `Wait-ForegroundLock`'s returned reason; a bare call would run on while the lock is held — patch: AST case `lock-callers` in `check-checks-module.ps1`.
  - `[low]` `[reject]` Verification gap (other): spike-3-11 report timestamp — same as the Blind row above.
  - `[medium]` `[patch]` Intent: the live checks that the intent's verify names are not in the diff — same as the DW evidence row; the orchestrating session runs them before commit.
  - `[false]` `[reject]` Intent: DW-120's moonlight part is closed on an unchecked claim — `tools/check-moonlight-return.ps1:183-193` sets `SetThreadDpiAwarenessContext(-4)` around its `CopyFromScreen` and restores it in `finally`.
  - `[low]` `[reject]` Intent: spike-3-11 report timestamp effect not named — same as the Blind row above.
  - `[low]` `[patch]` Intent: `iconic`/`visible` can disappear from records — same as the Blind row above.
  - `[maybe-false]` `[defer]` Intent: browserhost-errors, reconnect, tracer, adopt, moonlight and inject-power carry merged-rule changes (`Set-Front` without Alt over a window already on top, extended flag, the run cut at another pid's start, 2 files) that only their live runs would show — if true, medium (unverified); settled by a live run of each of those checks on UM760.

### 2026-11-06 — Review pass
- verdicts: 46 findings — high 0, medium 8, low 24, false 13, maybe-false 1
- findings:
  - `[low]` `[reject]` Blind: the spike-3-11 `.md` report (heading, table rows, comments, blank lines) gets the `HH:mm:ss.fff` prefix through the shared `Note` — carried: same claim as the first pass's row. spike-3-11 is the finished epic-3 spike, and the fix needs a second writer or a `Note` switch (public surface).
  - `[medium]` `[patch]` Blind: inject-power ends its run at another pid's `start`, so a second instance that was rejected after the shell started hides every later marker and signal — reproduced live on UM760 at `3b6175a` with shell 22556 and rejected pid 7628 (`start`/`instanceRejected`/`stop exitCode 3`): exit 1, `powerSignalInjected: expected 3, got 0`, although the log held all 3 markers and `stop exitCode 0`. Patch: the 5 `Get-RunEntries` calls pass `-ThroughOtherStarts` (the baseline copy read every line after the shell's last start), and the help says why. Regression case `through-other-starts-callers` in `check-run-entries.ps1`. Live after the patch: exit 0 in 5.1 and in 7 with a rejected instance, and exit 0 without one.
  - `[false]` `[reject]` Blind: inject-power polls expensively (no `-Msg`, 100 ms instead of 200 ms; other scripts re-read twice as often) — per poll, inject-power now stops reading at the file that holds the start line and parses only the run's lines. The baseline copy (`Read-LogEntries` over every file) parsed every line of every file. The 100 ms interval is a named Design Notes diff, and no wait or verdict changes.
  - `[low]` `[reject]` Blind: DW-142 in `deferred-work.md` has a cut-off heading, no `severity:` line and an incomplete list — real, but DW-142 is a ledger entry that the orchestrator wrote and owns, and this run must not rewrite existing ledger entries (invocation). The plan's frontmatter item carries the full summary and `medium (unverified)`. Noted for the orchestrator under Residual risks.
  - `[low]` `[reject]` Blind: DW-120 is `done` without a live run of check-browserhost-errors, and its resolution contradicts its reason on moonlight — the fix is the one module `Save-Evidence` that errors now calls. It is proven live at 3840x2160 (dpad, tracer, adopt) and offline in both editions. Errors' live run is tracked by DW-142. The moonlight part was found false in the first pass (moonlight wraps its capture). The ledger belongs to the orchestrator (invocation).
  - `[low]` `[reject]` Blind: the DPI-aware capture cannot be reused, so `check-foreground-report` keeps its `Save-Screenshot` and check-smoke its DPI-unaware one, and DW-139 names a line number — foreground-report calls `SetProcessDPIAware` (`:284`) before its capture, so it already captures physical pixels. A capture-only export would be new public surface. The smoke part is DW-139 (deferred in the first pass), and DW-139's text belongs to the orchestrator.
  - `[low]` `[reject]` Blind: key-sending and log-reader look-alikes remain (`Test-ExtendedKey`, `Send-KeyDown/Up`, `Write-Jsonl`, `Invoke-TaskKill`, `Set-FrontWindow`, `Read-LogEntries`, `Read-JsonLines`, `Read-LogLines`), and the lint matches exact names — carried: same claim as the first pass's "other copies remain" row. The ticket names the nine helpers.
  - `[medium]` `[defer]` Blind: check-browserhost-errors, -reconnect, -restart, -tracer, check-home-s10 and check-moonlight-return take the foreground but never wait for `foreground.lock` — pre-existing: none of the six had a lock wait at `5a3e673` (0 matches each). It matters once the pause measurement is installed again. Deferred (frontmatter).
  - `[medium]` `[patch]` Blind: `check-checks-module.ps1` has no `Send-Key`/`Set-Front` cases — carried: same claim as the first pass's row, whose patch left `Send-Key`/`Set-Front` with the live checks; not patched again.
  - `[low]` `[reject]` Blind: `save-evidence-physical-pixels` passes trivially at 100 % scaling — at 100 % an unaware capture already has the physical size, so PASS is correct there. The DW-76/DW-120 evidence was taken at 200 % on UM760 (3840x2160, where an unaware view is 1920x1080). Telling 100 % apart adds a branch.
  - `[false]` `[reject]` Blind: the module has no guard for missing context (`EvidenceDir`, `EvidenceJsonl`, `LogsDir`) — checked per script: every script that calls `Save-Evidence`/`Add-Jsonl` sets `EvidenceDir` and `EvidenceJsonl`, every `Get-RunEntries` caller sets `LogsDir`, and every `Stop-Profile` caller sets `ProfileProcesses`. The parameter-binding error needs a state that no script reaches.
  - `[low]` `[reject]` Blind: `Get-RunEntries` throws on an empty or missing logs directory, where the home-s10, spike and inject-power copies waited — carried: same claim as the first pass's row. It needs a LogsDir without any MediaStation log.
  - `[low]` `[patch]` Blind: the `Save-Evidence` comment says every copy wrote `iconic`/`visible`, but restart's copy left them out for a zero window and reconnect's wrote `browserWindow`/`browserWindowAlive` for one — restart's windowless records gain `iconic`/`visible`, which is allowed (records may gain fields). Reconnect passes only the attached hwnd (`:166`), so it loses nothing. Patch: the comment names restart's exception.
  - `[low]` `[reject]` Blind: `Wait-ForegroundLock` reads the lock again for its note, so a file or pid that changes in between gives the wrong note text — only the note can be wrong; the return is `''` either way. It needs the change within milliseconds, and the fix reshapes `Get-ForegroundLockState`'s return value.
  - `[low]` `[defer]` Blind: DW-140 is deferred although this diff edits AGENTS.md — carried: same claim as the first pass's AGENTS.md-rule row (DW-140). The fix edits agent context; not deferred again.
  - `[medium]` `[patch]` Edge: the inject-power run is cut at another pid's `start` — same defect and patch as the Blind inject-power row.
  - `[low]` `[reject]` Edge: `Get-RunEntries -Path @()` (Get-LogPaths found nothing) falls back to LogsDir and throws — `Get-LogPaths` and the fallback read the same directory, so an empty list means there is no log at all. A running shell (inject-power's precondition) always has one. It is the same throw as the carried no-log row, and a guard adds a branch.
  - `[false]` `[reject]` Edge: a lock with a `pid` and no `startedAt` makes a live owner `dead` — carried: same claim as the first pass's false row. `[DateTimeOffset]$null` throws in 5.1 and in 7 (checked again), the `catch` returns `$true`, and the lock is `held`.
  - `[false]` `[reject]` Edge: a non-numeric or out-of-range lock `pid` throws InvalidCast out of `Wait-ForegroundLock` — the only writer (`pause-measure.ps1:362`) writes `pid = $OwnerPid`, an [int], so the loud failure is on a state that nothing produces.
  - `[low]` `[reject]` Edge: the module self-test's minimized form can take the foreground while a live check runs — the self-test runs offline, in dev sessions and before the live checks, and the plan runs those with no other check. A show without activation needs a ShowWindow path, which is more than a direct correction.
  - `[low]` `[reject]` Edge: DW-142's heading is cut mid-list and it has no severity line — same as the Blind DW-142 row.
  - `[low]` `[reject]` Edge: spike-3-11 report lines get the timestamp (the removed `Note`) — carried, same as the Blind spike row.
  - `[false]` `[reject]` Edge: spike-3-11's Home (0x24) now gets the extended flag, which changes the measured input — the flag leaves the VK at 0x24. The app's hook reads only `LLKHF_INJECTED` (`InputHub.cs:460`), and the spike counts by VK. The navigation-cluster Home key arrives extended, and the diff is named in Design Notes.
  - `[false]` `[reject]` Edge: the module's `Read-LogLines` has no `Test-Path` guard, so a log file deleted between listing and opening aborts inject-power — the app never deletes its log files (there is no delete or retention code for logs under `src/`), so a listed file does not vanish.
  - `[low]` `[reject]` Edge: the old readers returned nothing when LogsDir held no `mediastation-*.jsonl` — carried, same as the Blind no-log row.
  - `[low]` `[reject]` Edge (claim): the plan says the module self-test starts nothing, but it starts cmd.exe, two ping.exe and a WinForms window — the script's help (lines 6-10) names each process and the window. Only the plan's task line is stale, and a fix would edit this build's plan.
  - `[medium]` `[patch]` Verification gap: `lock-callers` accepts any assigned reason, so `$r = Wait-ForegroundLock` without the `if` would carry on while the lock is held — patch: the assigned variable must be tested by the next statement's `if`, whose body has `Stop-CouldNotRun`, `return`, `throw` or `exit`; a call used as an if condition needs a stopping body too. The self-test's own calls are skipped. The new `lock-callers-rule` runs the rule on 7 short sources. Mutant (line 1247 of `check-netflix-pause.ps1` removed, on a temp copy): `FAIL lock-callers ... check-netflix-pause.ps1:1246`, exit 1 in 5.1 and 7.
  - `[medium]` `[patch]` Verification gap: nothing pins `-ThroughOtherStarts` at check-smoke's `Get-RunEntries` calls — patch: case `through-other-starts-callers` in `check-run-entries.ps1` (AST: every call in check-smoke.ps1 and inject-power.ps1 carries the switch). Mutant (switch dropped at smoke `:465` and at one inject-power call, on a temp copy): FAIL naming both, exit 1 in 5.1 and 7.
  - `[low]` `[reject]` Verification gap: nothing pins `-PassThru` at the `Save-Evidence` calls whose record is used — a dropped switch gives `$null`, and every such record has a read that turns `$null` into a PROBLEM on the next live run (adopt `:360`, errors `:280`/`:434`, restart `:446`, tracer `:196`/`:258`, reconnect `:238`). So it does not stay hidden, and an AST case would be new test logic.
  - `[medium]` `[patch]` Verification gap (other): inject-power has no `-ThroughOtherStarts` — same defect and patch as the Blind inject-power row.
  - `[low]` `[reject]` Verification gap (other): `tools/netflix-dump-screens.mjs` keeps the old lock rule (an unreadable file is always held, and so is a reused pid) — it is a Node tool, not one of the PowerShell helpers. Its rule only waits longer and never takes the foreground early. The measurement is not scheduled, and porting the rule adds code.
  - `[maybe-false]` `[defer]` Intent: verdict invariance is shown live for four checks only, while errors, reconnect, reload, restart, e2e, moonlight, foreground-report, netflix-pause/-playback/-screens, inject-power and action carry merged-rule changes — carried: same claim as the first pass's row (DW-142). This pass adds live inject-power runs (exit 0 with and without a rejected instance).
  - `[false]` `[reject]` Intent: no baseline run shows that home-s10's exit 1 with the default targets is unchanged — the help at `5a3e673` (line 53) already says that `-InjectHome` over `edge`, `moonlight` or `desktop` fails by design (DW-75). So exit 1 with the default targets is the documented baseline.
  - `[low]` `[reject]` Intent: check-smoke was not applicable (CDP port 9222 held by the user's `Nimbalyst.exe`), so its live-instance step and `-ThroughOtherStarts` ran only on synthetic logs — the port is still held at this pass (pid 13316, since 2026-11-05 22:10), and closing the user's app is not this run's call. Per the ticket's verify, a check that cannot start is not applicable with its reason. This pass ran the rule live against a real rejected instance through inject-power.
  - `[false]` `[reject]` Intent: `Wait-For -Seconds` changed from [int] to [double] without being named — no caller passes a fractional value, so every call behaves as before.
  - `[false]` `[reject]` Intent: `Save-Evidence` with a zero window drops `browserWindow`/`browserWindowAlive` (reconnect) and `geometry` (errors, tracer) — reconnect, errors and tracer pass the hwnd of `appWindowAttached` to every call (reconnect `:166`, errors `:275`/`:412`, tracer `:165`), never zero.
  - `[false]` `[reject]` Intent: `Get-LiveBlocker` now prints its waiting note before the deadline check — that is one more note line before the could-not-run reason. No verdict or exit code reads it, and `wait-held` asserts the note.
  - `[low]` `[reject]` Intent: live runs in both editions are not shown — the module's live-only paths are P/Invoke and cmdlets common to both editions. check-checks-module runs the window, screenshot, lock, process and log paths in 5.1 and 7, and this pass ran inject-power live in both. No edition-specific failure path was found.
  - `[false]` `[reject]` Intent: DW-92's "two files in every script" diverges: inject-power reads all files, and home-s10 and spike narrow to two — inject-power uses the one module `Get-RunEntries`. `-Path` with every file is needed because it attaches to a shell whose start can be older than two files (first-pass medium row). home-s10 and spike start their own instance (`check-home-s10.ps1:1349`, spike `$MediaStation`), so two files hold their run.
  - `[low]` `[reject]` Intent: `spike/helpers/s9-run.ps1` and `s10-run.ps1` still define their own `Note` — they are outside `tools/*.ps1`, the scope of the ticket's verify. They are finished epic-3 spike helpers that no check runs, and moving them adds an import path into `spike/`.
  - `[low]` `[reject]` Intent: the module self-test starts cmd.exe, ping.exe and a window, though the plan says nothing is started — same as the Edge claim row.
  - `[medium]` `[patch]` Intent: `Send-Key` and `Set-Front` have no offline test — carried, same as the Blind `Send-Key`/`Set-Front` row; not patched again.
  - `[low]` `[reject]` Intent: DW-142's title is cut off and it has no severity — same as the Blind DW-142 row.
  - `[false]` `[reject]` Intent: the AGENTS.md lock sentence was changed without a request — the plan's task requires it, and the old sentence ("know only the first two cases", `Get-ForegroundLockState` in `pause-measure.ps1`) would now contradict the code.
  - `[low]` `[reject]` Intent: look-alikes under other names remain (`Set-FrontWindow`, `Send-KeyPress`, `Read-LogLines`, `Read-LogEntries`, `Invoke-TaskKill`) — carried, same as the Blind look-alikes row.
  - `[false]` `[reject]` Intent: `pause-measure -Action Install` now copies the module, and only the stubbed install exercises it — it is a plain `Copy-Item` next to the runner copy (`pause-measure.ps1:1116-1118`). The runner imports from its own `$PSScriptRoot` (`:83`), and the stub asserts source and destination (`:1634`). A real install would register the scheduled task that 7.24 removed.

## Design Notes

Merged rules. Each sentence after "Diff:" is a behaviour change, and each one is named here.

- **Note** `[string]$Message`: `HH:mm:ss.fff` (InvariantCulture) + message, written with `Write-Host`. With `NoteFile` set, the same line also goes through `Add-Content -Encoding UTF8`. Diff: `spike-3-11` lines gain the timestamp.
- **Wait-For** `Condition, [double]Seconds = 10, [string]What = ''`: polls every 100 ms and makes one last check after the deadline. On `$false` with `What` set it writes `timeout: <What>`. Diff: scripts that polled at 200 ms now poll at 100 ms. `check-home-s10`, `inject-power` and `spike-3-11` gain the last check (UtcNow instead of `Get-Date` in inject-power).
- **Get-RunEntries** `ProcessId, Msg = '', LogsDir (context), [string[]]Path, [switch]ThroughOtherStarts, [switch]Raw`: the 7.25 rule in `check-netflix-dpad.ps1:531` (newest 2 files, the start line included, the run ends at another pid's `start`). `-Path` sets the files (oldest first). `-ThroughOtherStarts` applies `check-smoke`'s `Get-RunLines` rule: the run ends at its own `stop`, nested start/stop pairs are skipped (check-smoke, and inject-power since the follow-up review). `-Raw` returns lines. Diff: adopt, errors, reconnect, tracer, moonlight, home-s10, inject-power and spike now read 2 files. Errors, reconnect, tracer, moonlight, home-s10 and spike now end at another pid's start. Home-s10, inject-power and spike now include the start line. Check each caller and filter `msg -ne 'start'` where a count or the first entry would change. The `-Entries` in-memory mode goes away.
- **Add-Jsonl** `Record, Path (context EvidenceJsonl)`: UTF-8 without BOM, `-Depth 8`. No diff.
- **Send-Key** `[byte]Vk, [int]HoldMs = 60, Extended` (if not bound: extended for 0x21–0x28, 0x2D, 0x2E): uses `keybd_event`. Diff: `check-browserhost-errors` and `spike-3-11` now set the extended flag for those keys.
- **Set-Front** `[Alias('Hwnd')][IntPtr]Handle`: restores (9) if iconic. If the window is already in the foreground it returns, else Alt tap + `SetForegroundWindow`. Diff: adopt, errors, reconnect, reload, restart and tracer no longer tap Alt over a window that is already on top.
- **Stop-Profile**: `taskkill /PID /T /F` (with a local `Continue`) for each root (no `--type=`) from the `ProfileProcesses` callback, then `Wait-For` 10 s until it returns none. Diff: e2e's `Invoke-TaskKill` replaced if equivalent, else e2e keeps it as the callback's kill. Record which.
- **Save-Evidence** `Stage, Window, Extra = @{}, Shot = $Stage, [switch]PassThru`: thread DPI context −4 around the capture, restored in `finally`. Record: `utc, stage, screenshot, foreground` (callback). With a non-zero window: `browserWindow`, `browserWindowAlive` (`IsWindow`), `iconic`/`visible` (false when dead), `geometry` when a `Geometry` callback is set. Then `Extra`, then `Add-Jsonl`. Diff: DPI-aware everywhere (DW-76, DW-120). New fields where they were missing. The record is returned only with `-PassThru`.
- **Wait-ForegroundLock** `LockPath, LockWaitMinutes` (context or params): uses `Get-ForegroundLockState -OwnerPid $PID`. `free`/`own`/`dead` returns `''` (dead → the existing note text with the pid, plus "started after the lock" for reuse). `held` → a note once, polls every 15 s, returns the reason at the deadline. Diff: pid reuse and an unreadable file older than 5 s are now free, where the copies waited for them.

## Verification

**Commands:**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1` and the same with `pwsh -NoProfile -File` -- expected: exit 0.
- `tools/check-run-entries.ps1`, `tools/check-dpad-verdict.ps1` in both editions -- expected: exit 0.
- `-SelfTest` of `check-home-s10`, `check-netflix-pause`, `check-foreground-report`, `check-browserhost-cdp-reset`, `check-browserhost-e2e`, `check-shell-long-title`, `inject-power`, `spike-3-11`, `check-netflix-preflight` in both editions, and `pwsh -NoProfile -File tools/pause-measure.ps1 -SelfTest` -- expected: exit 0 (baseline at `5a3e673`: all 0).
- `grep -nE "^\s*function (Note|Wait-For|Get-RunEntries|Add-Jsonl|Send-Key|Set-Front|Stop-Profile|Save-Evidence|Wait-ForegroundLock|Get-ForegroundLockState|Test-LockOwnerAlive)\b" tools/*.ps1` -- expected: no output.
- Orchestrating session only, with no other live check running: `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`, then `tools/check-netflix-dpad.ps1`, `tools/check-smoke.ps1`, `tools/check-home-s10.ps1 -InjectHome` -- expected: as in the third AC. Record exit codes, evidence dirs and the PNG size of one `Save-Evidence` screenshot.

## Auto Run Result

Status: built. Follow-up review pass, ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), 2026-11-06.

**Summary.** Story 7.30 moves the nine copied helpers (`Note`, `Wait-For`, `Get-RunEntries`, `Add-Jsonl`, `Send-Key`, `Set-Front`, `Stop-Profile`, `Save-Evidence`, `Wait-ForegroundLock`) into one module, `tools/MediaStation.Checks.psm1`. `Get-ForegroundLockState` and `Test-LockOwnerAlive` also move there, out of `pause-measure.ps1`. Every `tools/*.ps1` that had a copy imports the module and passes its state through `Set-CheckContext`. Each difference between the copies is settled by one rule, listed under Design Notes: DPI-aware `Save-Evidence` (DW-76, DW-120), two-file `Get-RunEntries` (DW-92), and a lock wait that knows pid reuse.

This pass fixed four things:
- inject-power now reads its run with `-ThroughOtherStarts`. Before the fix, a rejected second launch ended the run, and the check failed falsely. This was reproduced live, and the patched check passes live.
- `lock-callers` now requires the stored reason to stop the run.
- A new AST case pins `-ThroughOtherStarts` at every call in check-smoke and inject-power.
- One wrong comment in the module is corrected.

**Files changed (story).**
- `tools/MediaStation.Checks.psm1` (new): the shared module. In this pass, one comment was corrected (restart's copy is the exception to "iconic and visible always").
- `tools/check-checks-module.ps1` (new): offline self-test of the module. In this pass, `lock-callers` became stricter (an assigned reason must be tested by the next `if`, and that `if` must stop the run), and `lock-callers-rule` was added (the rule on 7 short sources). The help text was updated.
- `tools/check-run-entries.ps1`: tests the module instead of the copies. In this pass, the case `through-other-starts-callers` was added (AST), and the help text was updated.
- `tools/inject-power.ps1`: imports the module and reads all log files with `-Path`. In this pass, all 5 `Get-RunEntries` calls gained `-ThroughOtherStarts`, and the help says why.
- `tools/check-dpad-verdict.ps1`: takes `Note` from the module.
- `tools/pause-measure.ps1`: imports the module, and `-Action Install` copies the module next to the runner copy.
- Other check and tool scripts: 19 (`check-browserhost-*` ×9, `check-foreground-report`, `check-home-s10`, `check-moonlight-return`, `check-netflix-dpad/pause/playback/screens`, `check-shell-long-title`, `check-smoke`, `spike-3-11`). Each imports the module, its copies are removed, and its call sites are adapted.
- `AGENTS.md`: the lock sentence names the module and its three free cases.
- `_bmad-output/.../deferred-work.md`: DW-76, DW-92 and DW-120 are done, with live evidence (first pass). DW-138 to DW-142 were promoted by the orchestrator and are left untouched by this pass.

**Review (follow-up, thorough: blind-hunter, edge-case-hunter, verification-gap, intent-alignment).** 46 findings: high 0, medium 8, low 24, false 13, maybe-false 1.

Patched (4 entries):
- inject-power `-ThroughOtherStarts` (medium; Blind, Edge and Verification-gap other rows).
- Stricter `lock-callers` with `lock-callers-rule` (medium).
- `through-other-starts-callers` (medium).
- `Save-Evidence` comment (low).

Carried from the first pass, not acted on again:
- `Send-Key`/`Set-Front` without an offline test (medium patch row; they stay with the live checks).
- DW-140, the AGENTS.md rule (defer).
- DW-142, the unverified live runs (maybe-false, defer).
- The spike-3-11 report timestamp, other look-alikes, and the throw with no log (low, reject).
- A lock without `startedAt` (false).

Deferred (new frontmatter item): six foreground checks (errors, reconnect, restart, tracer, home-s10, moonlight) never wait for `foreground.lock`. Medium, pre-existing.

Rejected, with reasons in the triage log:
- DW-142's cut heading and missing severity, DW-120's evidence wording, and DW-139's line number: these are ledger entries the orchestrator owns.
- The capture is not reusable: foreground-report is already DPI-aware, and an export would add public surface.
- `save-evidence-physical-pixels` at 100 %: the evidence was taken at 200 %.
- The `Wait-ForegroundLock` note race: note text only.
- `Get-RunEntries -Path @()`: no log at all.
- The self-test window taking the foreground: offline only, and the fix is not direct.
- The self-test starting processes against the plan's "nothing started": the fix would edit the plan, and the help names every process.
- `-PassThru` callers: a missing switch turns into a loud PROBLEM.
- `netflix-dump-screens.mjs`: a Node tool, and its rule only waits longer.
- check-smoke not applicable: port 9222 is held by the user's app.
- Both editions live: no edition-specific path, and inject-power ran in both.
- `spike/helpers` `Note`: outside `tools/`.

False findings:
- inject-power polling cost: lower per poll than the baseline.
- Missing context guards: every script sets its keys.
- Non-numeric lock pid: the only writer writes an int.
- spike Home extended: the VK is unchanged, and the hook reads only the injected flag.
- `Read-LogLines` guard: the app never deletes logs.
- home-s10 exit 1 by default: documented at baseline.
- `Wait-For` [double]: no fractional caller.
- Zero-window fields: those callers always pass the attached hwnd.
- `Get-LiveBlocker` note order: only one extra note line.
- DW-92 for inject-power: `-Path` is needed.
- The AGENTS.md edit: required by the plan.
- Install copy: a plain `Copy-Item`, and the stub asserts it.

**Follow-up review recommended: false.** This is a follow-up pass, and it patched no high entry (patched by verdict: high 0, medium 3, low 1), so the work has converged.

**Verification (this pass).**
- Offline: every `## Verification` command exits 0 in Windows PowerShell 5.1.26100 and pwsh 7.6.9 (`pause-measure` in pwsh only). The definition grep gives no output, and no ping.exe is left over.
- Mutants on a temp copy: the stricter `lock-callers` and `through-other-starts-callers` both fail (exit 1) on the regressions they target.
- Live inject-power, against the published `MediaStation.exe`:
  - Before the patch, with a rejected second instance: exit 1.
  - After the patch, with a rejected second instance: exit 0 in 5.1 and exit 0 in 7.
  - After the patch, without a second instance: exit 0.
  - Details are under "Verification Evidence (follow-up review)".
- The live checks of the first pass were not re-run, because their code is unchanged in this pass: `check-netflix-dpad` exit 0, `check-home-s10 -InjectHome -Targets shell-hung` exit 0, and `check-browserhost-tracer`/`-adopt` exit 0, all with PNGs at 3840x2160. `check-smoke` was not applicable.

**Residual risks.**
- `check-smoke`'s live steps 3–4 still need a run with CDP port 9222 free. The user's `Nimbalyst.exe` (pid 13316) still holds the port, so this belongs in the UM760 acceptance.
- The other changed checks without a live run (DW-142) are still covered only by parsing and `-SelfTest`. inject-power now has live runs.
- For the orchestrator: DW-142's ledger heading is cut off mid-list ("…netflix-screens,") and has no `severity:` line. The frontmatter item has the full text and `medium (unverified)`.
- `check-browserhost-tracer` still uses the real `profiles\netflix` by default, as at baseline.
