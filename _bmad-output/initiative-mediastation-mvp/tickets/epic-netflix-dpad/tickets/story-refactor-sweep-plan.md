---
title: 'Story 7.25: Refactor sweep (epic-netflix-dpad, closed ID list)'
type: 'refactor'
ticket: '25'
created: '2026-11-05'
status: done
baseline_revision: '0fab3749266d7adca0a71b6dec8de03ab12e3299'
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
      The rewritten AGENTS.md foreground.lock bullet no longer tells an agent outright that a live browser check waits for the lock, and it is one ~130-word bullet.
    evidence: |-
      The old bullet said "a live browser check waits until ... foreground.lock is gone or names a dead pid". The new one describes the lock and the scripted checks' Wait-ForegroundLock, but a hand-run browser session has no explicit wait rule any more. The rule is dormant while MediaStation-PauseMeasure is not installed (Get-ScheduledTask returns nothing, 2026-11-05). The fix edits an agent-context file, so it is deferred.
    location: >-
      AGENTS.md:16
    severity: low
  - summary: >-
      The AGENTS.md foreground.lock bullet misdescribes two lock cases: check-smoke.ps1 marks the step not applicable rather than stopping as could-not-run, and an unparsable lock file older than 5 s counts as dead in the runner.
    evidence: |-
      tools/check-smoke.ps1:278-291 Get-LiveBlocker returns a blocker string at the deadline, and the callers (L506, L543) turn it into a notApplicable step. tools/pause-measure.ps1:371-375 Get-ForegroundLockState returns 'dead' for a file without JSON that is older than 5 s, a fourth free case the bullet leaves out; the checks treat such a file as held until -LockWaitMinutes runs out. The fix edits an agent-context file, so it is deferred.
    location: >-
      AGENTS.md:16
    severity: low
---

<intent-contract>

## Intent

**Problem:** Entries 7.1–7.24 left 60 deferred ledger items (DW-64 to DW-123) and the inception triage handed five older ones to this epic (DW-17, DW-35, DW-40, DW-51, DW-59). Each open one needs either a fix that does not change product behaviour, or a recorded verdict. Every `[defer]` row of the plans' Review Triage Logs is already one of these DW entries: the 60 `deferred` items in the 24 plans map one-to-one onto DW-64…DW-123.

**Approach:** The closed list below was fixed at the start of the work (ran on UM760: `MEDIASTATION` / `F7BSI` / `EliteMini Series`, 2026-11-05, HEAD `0fab374`). It holds every entry of `deferred-work.md` whose `source_spec` is in this epic, or that the epic triage names, and that is still `open`. It is not extended. Nine items get a fix that touches only comments, docs, agent context, a dev dependency or check scripts. Every other item gets evidence that it is already resolved, or a reason for rejection.

## Boundaries & Constraints

**Closed list (ID → verdict):**

| ID | Verdict | Evidence / reason |
|----|---------|-------------------|
| DW-64, DW-122 | **fix** (AGENTS.md) | see Always, AGENTS.md |
| DW-66 | **fix** (comments) | see Always, lock order |
| DW-71 | **fix** (comment) | see Always, `CdpLost` |
| DW-80 | **fix** (dev dependency) | `web/package.json` + lock to Vitest `5.0.5`, the Stack pin (`architecture-mediastation.md:608`, memlog L42/L77). The Stack is the decision, and the package drifted from it |
| DW-92 | **fix** (checks) | see Always, `Get-RunEntries` |
| DW-76, DW-120 | **fix** (checks) | see Always, DPI. DW-76's five `check-browserhost-*` scripts with `SetProcessDPIAware` already capture full size, so what is left is `check-browserhost-tracer.ps1`, `check-browserhost-errors.ps1` and `check-moonlight-return.ps1` (DW-120) |
| DW-108 | **fix** (check) | `check-browserhost-restart.ps1` gets the `PSModulePath` reset that `check-browserhost-reload.ps1:52-53` already has |
| DW-75 | **partly fixed** | the script now warns. The target decision (switch to the `remote` device, or drop the targets) is the user's, so it stays open for them |
| DW-68 | resolved in 7.3 | `e44b7dc`: `StepToAttempt` waits for `HasTimerDueAt(target)` before advancing the clock (`BrowserHostTests.cs:72-87`). This sweep adds a fresh stress run as evidence |
| DW-35 | resolved in 7.21 | the condition held: 7.21 changed `tokens.css` and ran one `bmad-review` of `ShellBridge`/`ShellOutbox`/`ShellWindow`/`tokens.css` before that change. Its plan's Implementation Notes record it, and the findings became DW-114…DW-117 |
| DW-78 | resolved in 7.7 | the Netflix driver handles `action`/`back` with no `console.info` (tests `driver.test.ts` "nie zostawia wiersza w console.info" and `runtime.test.ts` "action %s idzie do drivera usługi, a console.info milczy"). Only a service without a driver logs, which is the sample driver of the checks |
| DW-82, DW-83 | resolved in 7.8 | the dump review and the closed attribute value sets in `fixture-guard.ts` (7.8 plan, "Przegląd zrzutów (DW-82, DW-83)"). The Stack text now names closed sets including `data-uia` |
| DW-77 | resolved for `/browse` in 7.7 | RTT measured, p50 1.7–2.4 ms, delivery ends before key-up. The `/watch` part is DW-81 |
| DW-102 | resolved by its own entry | it is an open ledger entry now, and `fp-acceptance` (`references/prepare.md:15`) reads open entries that defer to the acceptance |
| DW-40, DW-51, DW-59, DW-70, DW-73, DW-79, DW-81, DW-84, DW-85, DW-86, DW-87, DW-88, DW-89, DW-90, DW-91, DW-95, DW-97, DW-100, DW-101, DW-103, DW-104, DW-105, DW-106, DW-111, DW-121, DW-123 | rejected: UM760 whole-epic acceptance | each entry's own settle condition is a live observation with the TV, the remote, the real account, a real `limit`/PIN/kids profile, sleep, or listening. None is a code change without new behaviour |
| DW-72, DW-93, DW-94, DW-96, DW-98, DW-99, DW-107, DW-113, DW-114, DW-115, DW-116, DW-117, DW-119 | rejected: needs a new entry | each fix changes product behaviour (the adoption question, new `watch` screens, the focus engine, `lastInSeason`, a log for missing `playback`, close timing, shell bridge error handling, tile truncation, the `pause` deadline) or what a check proves (DW-96 follows DW-94; DW-113's cause is one sample). DW-117's style move has no visual baseline. DW-94 and DW-96 are `high` and named in the handoff |
| DW-118 | rejected: user decision | the entry itself sends the fix (a `screen` signal to the Orchestrator, outside AD-7) to the user at acceptance |
| DW-17, DW-109, DW-110, DW-112 | rejected: epic-osk | owner epic-osk (triage 2026-10-30; AD-9 "Co zostaje dla epic-osk") |

**Always:**
- **AGENTS.md (DW-64, DW-122):** rewrite the single `foreground.lock` bullet under "Acceptance and verification". It says that the measurement has not been scheduled since 2026-11-05, because 7.24 unregistered `MediaStation-PauseMeasure`, and gives the rule for when it is installed again:
  - only the runner writes the lock, and only while it needs the foreground, so the lock is free during the hold;
  - the lock is free when the file is gone, its `pid` is dead, or that process started after `startedAt` (pid reuse, `Get-ForegroundLockState` in `tools/pause-measure.ps1`);
  - the checks' `Wait-ForegroundLock` know only the first two cases and wait at most `-LockWaitMinutes` (240 by default, 30 in `check-smoke.ps1`), then stop as could-not-run;
  - a Netflix `limit` screen during the measurement makes a live check not applicable with that reason, not a failure, because the measurement holds one of the plan's 2 screens.
  No other line changes.
- **Lock order (DW-66):** the order is always host `_gate` → session `_gate`. `WatchExit` calls `TryMarkExited` and `Renew` calls `DetachCurrent` under the host lock, and `Session` holds no host reference, so it cannot take the host lock. State this on both field docs: `BrowserHost.cs:118` and `BrowserHost.Session.cs:13`. In `BrowserHost.Stop.cs:24-25,76`, write "`_gate` hosta" where the text means the host lock. Comments in Polish, as in the files.
- **`CdpLost` (DW-71):** the `Messages.cs:80-84` summary names all three senders:
  - a reconnect that did not return within `cdpReconnectTimeout` (`BrowserHost.Reconnect.cs:157`);
  - a successful reconnect after which the reloaded document sent no `hello` by the same deadline (`BrowserHost.Document.cs:114`);
  - an adoption with no CDP while the root is alive (`BrowserHost.Probe.cs:316`).
  The Orchestrator sentence stays. Comment only: no JSON schema or TS type carries this text (grep).
- **`Get-RunEntries` (DW-92):** in `check-netflix-dpad.ps1` and its 7 byte-identical copies (`check-browserhost-action`, `-reload`, `-restart`, `check-foreground-report`, `check-netflix-pause`, `-playback`, `-screens`), look for the run's `start {pid}` line in the newest log file, then in the one before it. When the start is in the older file, the entries are the older file from the start line onward, followed by the whole newest file. Same scan and stop rules as now. At most 2 files are read, because a check run never spans two midnights. The other `Get-RunEntries` variants (earlier epics: tracer, errors, reconnect, adopt, home-s10, moonlight-return, smoke, inject-power, spike-3-11) stay unchanged.
- **DPI (DW-76, DW-120):** copy the pattern of `check-netflix-pause.ps1:1045-1061`. Add `SetThreadDpiAwarenessContext` to the script's native type, call it with `[IntPtr](-4)` only around the capture, and restore it in `finally`. In `check-moonlight-return.ps1` `Save-Shot`, the scope also covers `GetWindowRect`, so the rect and the capture are in the same pixels. Geometry and verdict code elsewhere stays in its current DPI context.
- **DW-75:** add a pure function `Get-InjectHomeWarning` (`$Targets`, `$InjectHome`, `$Restore`). It returns a warning text when an S10 pass (not `-Restore`) injects Home over `edge`, `moonlight` or `desktop`: the AD-8 gate (`foregroundGate {managed:false}`) turns a keyboard Home over a foreign window into no action, so those presses fail without a regression. Otherwise it returns `$null`. `Note` it right after the `S10 check:` line, add `-SelfTest` expectations, and add one `.NOTES` line.
- Product behaviour does not change. Under `src/`, the diff is only comments. Nothing changes under `web/page` or `web/shell`. Every existing test passes unchanged.

**Never:**
- New items or items outside the list. A new defect found on the way goes into the Auto Run Result as a candidate new entry, and is not fixed.
- Code changes for rejected items, a changed check verdict or exit-code rule, or any change to `src/` logic, `web/page`, `web/shell`, contracts or schemas.
- Edits to `deferred-work.md` or ticket files (`tickets.toml`, the epic file): the PO closes entries.
- Running the Netflix checks (`check-netflix-*`, `--smoke netflix`) on the real account for this sweep. Their only change is `Get-RunEntries`, and the harness below covers it.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Run within one day | only the newest file has `start {pid}` | entries as before | — |
| Run across UTC midnight | `start {pid}` in `mediastation-D.jsonl`, later entries in `D+1` | entries from the start line in D through the end of D+1, in order | — |
| Start not logged yet | neither file has the pid's start | empty list, as before | — |
| Another process starts later | a `start` of another pid after ours (same file or the next) | stop at that line, as before | — |
| Only one log file | a single file exists | as before | — |
| S10 inject over foreign windows | `-InjectHome -Targets edge` (no `-Restore`) | warning noted, verdicts unchanged | — |
| S10 no warning | `-InjectHome -Targets shell-hung`, or `-Restore -InjectHome` | no warning | — |
| Capture at 200% | 3840x2160 screen at 200% scale, logical 1920x1080 | tracer/errors PNG is 3840x2160 | screenshot failure stays a recorded problem |

</intent-contract>

## Code Map

- `AGENTS.md:16` -- the `foreground.lock` bullet (DW-64/122). The runner's lock: `tools/pause-measure.ps1:13,125,353-410` (`Get-ForegroundLockState` L364, `Test-LockOwnerAlive`). The checks' wait: `Wait-ForegroundLock` (e.g. `tools/check-browserhost-action.ps1:163-178`).
- `src/MediaStation.App/Hosts/Browser/BrowserHost.cs:118` (host `_gate`), `BrowserHost.Session.cs:13` (session `_gate`), `BrowserHost.Stop.cs:23-26,76-77` (comments) -- DW-66. Read only: `BrowserHost.Renew.cs:26-50`, `BrowserHost.PageMessages.cs:306-313`.
- `src/MediaStation.Core/Contracts/Messages.cs:80-85` -- `CdpLost` summary (DW-71). Senders: `BrowserHost.Reconnect.cs:157`, `BrowserHost.Document.cs:107-114` (and its summary L42), `BrowserHost.Probe.cs:281-316`.
- `web/package.json:35`, `web/package-lock.json` (`node_modules/vitest` L2209 and its `@vitest/*` entries) -- DW-80. Use `npm install --save-exact vitest@5.0.5` in `web/`; `node_modules` is not installed in this worktree yet (`npm ci` first).
- `tools/check-netflix-dpad.ps1:361-381` `Get-RunEntries`, plus the identical copies in `check-browserhost-action.ps1:180`, `check-browserhost-reload.ps1:159`, `check-browserhost-restart.ps1:134`, `check-foreground-report.ps1:341`, `check-netflix-pause.ps1:652`, `check-netflix-playback.ps1:180`, `check-netflix-screens.ps1` -- DW-92. Log name: `src/MediaStation.Core/Logging/LogFileName.cs` (`mediastation-yyyy-MM-dd.jsonl`, UTC, no rotation).
- `tools/check-browserhost-tracer.ps1:61-75` (native type), `:163-180` `Save-Evidence`; `tools/check-browserhost-errors.ps1:60` (native type), `:180-192` `Save-Evidence`; `tools/check-moonlight-return.ps1:48-60` (native type), `:172-194` `Save-Shot` -- DW-120. Golden example: `tools/check-netflix-pause.ps1:541,1045-1061`.
- `tools/check-browserhost-restart.ps1` after `$ErrorActionPreference = 'Stop'` -- DW-108. Copy `tools/check-browserhost-reload.ps1:52-53` verbatim.
- `tools/check-home-s10.ps1`: `.NOTES` L49-52, `Invoke-SelfTest` L651+ (`& $expect '<name>' <actual> <expected>`), the S10 start `Note` L1652 -- DW-75.
- `tests/MediaStation.Core.Tests/BrowserHostTests.Session.cs:89` `Stale_session_traffic_after_replacement_is_ignored`, `BrowserHostTests.Reconnect.cs:113` `Setup_failure_on_reconnect_disposes_the_transport_and_keeps_trying` -- DW-68, stress run only, no edit.
- Evidence for the resolved verdicts (read only): the 7.21 plan `story-kafelek-w-tle-pokazuje-tytu-wstrzymanej-tresci-plan.md:83,146,167`; the 7.8 plan `story-driver-rozpoznaje-ekrany-netflixa-na-oczyszczonych-fixture-a-plan.md:148,169,391`; the 7.7 plan `story-tracer-d-pad-przesuwa-fokus-po-browse-a-ok-otwiera-karte-plan.md:470`; `web/page/runtime/runtime.ts:136-159`.

## Tasks & Acceptance

**Execution:**
- [x] `AGENTS.md` -- rewrite the `foreground.lock` bullet -- DW-64, DW-122.
- [x] `src/MediaStation.App/Hosts/Browser/BrowserHost.cs`, `BrowserHost.Session.cs`, `BrowserHost.Stop.cs` -- lock order comments -- DW-66.
- [x] `src/MediaStation.Core/Contracts/Messages.cs` -- `CdpLost` summary -- DW-71.
- [x] `web/package.json`, `web/package-lock.json` -- Vitest 5.0.5 -- DW-80.
- [x] `tools/check-netflix-dpad.ps1` + 7 copies -- two-file `Get-RunEntries` -- DW-92.
- [x] `tools/check-browserhost-tracer.ps1`, `check-browserhost-errors.ps1`, `check-moonlight-return.ps1` -- thread DPI context around the capture -- DW-76, DW-120.
- [x] `tools/check-browserhost-restart.ps1` -- `PSModulePath` reset -- DW-108.
- [x] `tools/check-home-s10.ps1` -- `Get-InjectHomeWarning`, the note, `-SelfTest` cases, the `.NOTES` line -- DW-75.
- [x] Scratchpad harness (not committed): for each of the 8 scripts, take `Get-RunEntries` out of the AST, run it on a temp `LogsDir` with synthetic files for every Matrix row, and assert. Also run it against the unchanged baseline text (`git show 0fab374:<path>`), where the midnight row must fail. Record the output in Implementation Notes.
- [x] Fill a **Sweep ledger** table in Implementation Notes, one row per list ID, with the final verdict and the concrete evidence (commit, test name, command output, evidence folder).

**Acceptance Criteria:**
- Given the closed list, when the sweep ends, then every ID has a Sweep ledger row with evidence of execution or a rejection reason, and the diff has no change outside those rows.
- Given the baseline, when `git diff 0fab374 -- src web/page web/shell` is read, then it contains only comment lines.
- Given `dotnet build MediaStation.slnx -c Release`, `dotnet test --solution MediaStation.slnx -c Release --no-build`, and `npm ci` then `npm test` in `web/` (Vitest 5.0.5), when they run, then all pass with the same skip as before, and no existing test is changed.
- Given a published Release build, when `check-browserhost-tracer.ps1` and `check-browserhost-errors.ps1` run, then each exits 0 and its PNGs are 3840x2160 on this 200% screen.
- Given PowerShell 7, when it starts `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-restart.ps1`, then it exits 0, with no `Get-FileHash` error.

## Implementation Notes

Ran on UM760: `MEDIASTATION` / `F7BSI` / `EliteMini Series` (checked at the start, 2026-11-05), worktree at `0fab374`. `MediaStation-PauseMeasure` is not registered (`Get-ScheduledTask` returns nothing), and `foreground.lock` was absent before every live check.

**What changed**
- `AGENTS.md:16`: the `foreground.lock` bullet is rewritten as the Always rule says (not scheduled since 2026-11-05, only the runner writes the lock, the three free cases, the checks' two cases and `-LockWaitMinutes` 240/30, `limit` during the measurement means not applicable). No other line changed.
- DW-66: doc comments on both `_gate` fields (`BrowserHost.cs`, `BrowserHost.Session.cs`) give the order host `_gate` → session `_gate`. In `BrowserHost.Stop.cs` the three places that mean the host lock now say "`_gate` hosta". **Premise fix:** the plan says `Renew` calls `DetachCurrent` under the host lock. It does not: `RenewCore` (`BrowserHost.Renew.cs:26-28`) releases the host lock before `session.DetachCurrent()` (L50). The comments therefore name only `WatchExit` → `TryMarkExited`. I checked every `lock (_gate)` in `Hosts/Browser` (`BrowserHost.cs:243`, `Launch.cs:57,239`, `Probe.cs:19,38,116,166`, `PageMessages.cs:306`, `Transport.cs:120`, `Stop.cs:28,66,78`), and `WatchExit` is the only one that takes a session lock inside. `Stop.cs:80` reads the volatile `ExitReported` with no session lock.
- DW-71: the `CdpLost` summary in `Messages.cs` names the three senders. The Orchestrator sentence is unchanged. Grep: no `.json`/`.ts` file carries `CdpLost`/`cdpLost` or the old text.
- DW-80: `npm install --save-exact vitest@5.0.5`. The lock moves `vitest`, `@vitest/mocker` and `@vitest/spy` to 5.0.5, and also two transitive packages that npm re-resolved within their ranges: `@types/estree` 1.0.9 → 1.0.10 and `magic-string` 1.4.4 → 1.4.5.
- DW-92: `Get-RunEntries` in the 8 scripts (all 8 hashed identical before and after) reads the newest file, then, if the start is not there, the one before it, and joins them as `older + newest`. The scan and stop rules are unchanged. With no log file at all it now throws `no mediastation-*.jsonl in <dir>` instead of the earlier `ArgumentNullException` from `File.Open($null)`. Both are terminating errors, so the outcome is the same.
- DW-76/DW-120: `SetThreadDpiAwarenessContext` is added to the native types of `check-browserhost-tracer.ps1`, `check-browserhost-errors.ps1` and `check-moonlight-return.ps1`. `[IntPtr](-4)` is set only around the capture and restored in `finally`. In `Save-Shot` the scope also covers `GetWindowRect`. A `CopyFromScreen` error still propagates as before (`try/finally`, no `catch`).
- DW-108: the two lines of `check-browserhost-reload.ps1:51-52` are copied verbatim after `$ErrorActionPreference = 'Stop'`.
- DW-75: added `Get-InjectHomeWarning` (pure; `[string[]]$Targets`, `[switch]$InjectHome`, `[switch]$Restore`), a `Note` right after `S10 check:`, 5 `-SelfTest` cases and one `.NOTES` line.

**Verification (UM760)**

| Command | Result |
|---|---|
| `dotnet build MediaStation.slnx -c Release` | 0 warnings, 0 errors |
| `dotnet test --solution MediaStation.slnx -c Release --no-build` | 2687 total, 2687 passed, 0 failed, 0 skipped. No test file changed |
| `web/`: `npm ci`, `npx vitest --version`, `npm test` | `vitest/5.0.5`; 39 files, 1536 tests passed. On the baseline lock (5.0.4) before the change: the same 39/1536 |
| DW-68 stress: `scratchpad/stress-dw68.ps1`, 60 rounds × 16 parallel `dotnet test --project tests/MediaStation.Core.Tests -c Release --no-build --filter-method …` | 960 processes, 0 failed processes, 4800 test runs passed (each process: `Stale_session_traffic_after_replacement_is_ignored` + 4 cases of `Setup_failure_on_reconnect_disposes_the_transport_and_keeps_trying`), 0 failed, 538 s |
| `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` | exit 0 |
| `check-browserhost-tracer.ps1` (from pwsh 7.6.9 via `powershell -NoProfile -ExecutionPolicy Bypass -File`) | exit 0, `browserhost-tracer-evidence-20261105-195206`: 5 PNGs, all **3840x2160**. Before the change: `browserhost-tracer-evidence-20261031-102311` was 1920x1080 |
| `check-browserhost-errors.ps1` | exit 0, `browserhost-errors-evidence-20261105-195249`: `A-after-start.png` and `E-after-cdp-unavailable.png`, both **3840x2160** |
| `check-browserhost-reconnect.ps1` | 1st run: exit 1, "shell is not foreground after the limit" (`browserhost-reconnect-evidence-20261105-195359`). The foreground at `after-limit` was pid 5104, `T3 Code (Beta)`, a desktop app that has been running since 2026-10-29, not MediaStation or Edge. The script is unchanged in this sweep. Re-run: exit 0 (`browserhost-reconnect-evidence-20261105-195514`) |
| `check-browserhost-adopt.ps1` | exit 0, `browserhost-adopt-evidence-20261105-195442` |
| `check-browserhost-restart.ps1` from pwsh 7 | exit 0, no `Get-FileHash` line (`browserhost-restart-evidence-20261105-195559`). Also exit 0 with a PS7-only `PSModulePath` (`…-195825`) |
| `check-home-s10.ps1 -SelfTest` (Windows PowerShell 5.1) | exit 0, "Self-test passed.", 81 expectations including the 5 new ones |
| S10 start note, no hardware: `-MediaStation <missing exe>` with `-InjectHome -Targets edge` / `-InjectHome -Targets shell-hung` / `-Targets edge` | Only the first run logs `warning: -InjectHome over edge: the AD-8 gate …` right after `S10 check:`. All three then stop on the missing exe as before |
| `Get-RunEntries` harness `scratchpad/harness-run-entries.ps1`, PS 5.1.26100 and PS 7.6.9 | exit 0 on both. New code: 80/80 rows pass (10 rows × 8 scripts: one-day, midnight, midnight-msg, not-logged, other-later-same-file, other-later-next-file, only-one-file, only-one-file-no-start, three-files-start-in-oldest, pid-in-both-newest-wins). Baseline (`git show 0fab374:<path>`): fails exactly the 3 rows whose start is in the older file (midnight, midnight-msg, other-later-next-file) in all 8 scripts, and passes the other 7 |
| `check-moonlight-return.ps1` | not applicable: no Sunshine host and no `MEDIASTATION_HARNESS_MOONLIGHT` on UM760. Fallback `scratchpad/saveshot-tray.ps1` takes the native type and `Save-Shot` out of the AST and runs them on `Shell_TrayWnd` in PS 5.1. New code: rect **3840x96**; baseline: 1920x48. `GetWindowRect` in the process context before and after the call: 1920x48 (the thread context is restored) |
| `git diff 0fab374 -- src web/page web/shell` | 4 files under `src`, every changed line is a `//` comment or blank; nothing under `web/page` or `web/shell` |

The first attempt of the harness had a broken fixture for `other-later-same-file` (`@(@(…))` flattened into four one-line files), so both variants "failed" that row. With the fixture fixed (`@(, @(…))`), both variants pass it.

**DW-108 reproduction:** I could not reproduce the original failure on UM760. The baseline restart script (`git show 0fab374:…` run from the scratchpad with `-MediaStation`) also exits 0 from pwsh 7.6.9 (Store install), both with the inherited `PSModulePath` and with the Windows PowerShell entries removed (`browserhost-restart-evidence-20261105-195747`). The fix is applied as specified. Evidence that it makes a difference has to come from an environment where the failure reproduces.

**Sweep ledger**

| ID | Final verdict | Evidence |
|---|---|---|
| DW-64 | fixed | `AGENTS.md:16` rewritten (pid reuse via `startedAt`, free during the hold, wait limit `-LockWaitMinutes` 240/30, `limit` = not applicable) |
| DW-122 | fixed | same bullet: "has not been scheduled since 2026-11-05: 7.24 unregistered the task"; `Get-ScheduledTask MediaStation-PauseMeasure` returns nothing |
| DW-66 | fixed | `_gate` doc comments in `BrowserHost.cs` and `BrowserHost.Session.cs`, "`_gate` hosta" in `BrowserHost.Stop.cs` (×3); build 0 warnings, tests 2687/2687 |
| DW-71 | fixed | `Messages.cs` `CdpLost` summary names `Reconnect.cs:157`, `Document.cs:114`, `Probe.cs:316`; grep: no schema/TS copy |
| DW-80 | fixed | `web/package.json` `"vitest": "5.0.5"` + lock; `npx vitest --version` → `vitest/5.0.5`; `npm test` 39/1536 |
| DW-92 | fixed | two-file `Get-RunEntries` in 8 scripts; harness 80/80 on PS 5.1 and 7, baseline fails the 3 cross-midnight rows |
| DW-76 | fixed | tracer PNGs 3840x2160 (`browserhost-tracer-evidence-20261105-195206`); the five `SetProcessDPIAware` scripts were already full size |
| DW-120 | fixed | errors PNGs 3840x2160 (`browserhost-errors-evidence-20261105-195249`); moonlight `Save-Shot` rect 3840x96 vs 1920x48 baseline (live check not applicable, no Sunshine) |
| DW-108 | fixed (not reproduced here) | reset copied from `check-browserhost-reload.ps1`; restart exit 0 from pwsh 7, no `Get-FileHash` error; the baseline also passes on UM760, see above |
| DW-75 | partly fixed, stays open for the user | `Get-InjectHomeWarning` + note + 5 SelfTest cases + `.NOTES` line; the target decision (move to the `remote` device or drop the targets) is the user's |
| DW-68 | resolved in 7.3 | `e44b7dc` `StepToAttempt` waits for `HasTimerDueAt(target)` (`BrowserHostTests.cs:72-87`); fresh stress: 960 processes, 4800 runs, 0 failures |
| DW-35 | resolved in 7.21 | 7.21 plan L83 (condition holds), L146 (task done), L167 (`bmad-review` before the `tokens.css` change); findings became DW-114…DW-117 |
| DW-78 | resolved in 7.7 | `driver.test.ts:627` "nie zostawia wiersza w console.info", `runtime.test.ts:276` "action %s idzie do drivera usługi, a console.info milczy" (pass in `npm test`); 7.7 plan L470 |
| DW-82 | resolved in 7.8 | 7.8 plan L148, L169 "Przegląd zrzutów (DW-82, DW-83)", L391; closed sets in `fixture-guard.ts` |
| DW-83 | resolved in 7.8 | same evidence as DW-82; the Stack text names closed sets including `data-uia` (`architecture-mediastation.md:457`) |
| DW-77 | resolved for `/browse` in 7.7 | 7.7 plan L470 (RTT p50 1.7–2.4 ms, delivery ends before key-up); `/watch` is DW-81 |
| DW-102 | resolved by its own entry | the entry is open, and `.agents/skills/fp-acceptance/references/prepare.md:15` reads the open entries that defer to the acceptance |
| DW-40, DW-51, DW-59, DW-70, DW-73, DW-79, DW-81, DW-84, DW-85, DW-86, DW-87, DW-88, DW-89, DW-90, DW-91, DW-95, DW-97, DW-100, DW-101, DW-103, DW-104, DW-105, DW-106, DW-111, DW-121, DW-123 | rejected: UM760 whole-epic acceptance | each one settles only by a live observation (TV, remote, real account, `limit`/PIN/kids profile, sleep, listening); no code change without new behaviour |
| DW-72, DW-93, DW-94, DW-96, DW-98, DW-99, DW-107, DW-113, DW-114, DW-115, DW-116, DW-117, DW-119 | rejected: needs a new entry | each fix changes product behaviour or what a check proves (see the closed list); DW-117 has no visual baseline. **DW-94 and DW-96 are `high`**, for the handoff |
| DW-118 | rejected: user decision | the entry sends the `screen` signal to the Orchestrator (outside AD-7) to the user at acceptance |
| DW-17, DW-109, DW-110, DW-112 | rejected: epic-osk | owner epic-osk (triage 2026-10-30; AD-9 "Co zostaje dla epic-osk") |

Coverage check: the 61 IDs above are exactly the open entries of `deferred-work.md` in DW-17/35/40/51/59 and DW-64…DW-123 (DW-65, DW-67, DW-69 and DW-74 are already `done`). `deferred-work.md` and the ticket files are not edited.

**Candidate new entries (not fixed)**
- `check-browserhost-reconnect.ps1` reports another app taking the foreground (here `T3 Code (Beta)`) as FAIL "shell is not foreground after the limit", not as could-not-run. On a dev machine with other windows open, the check is flaky.
- Local Node is v24.20.0, while `web/package.json` `engines` requires `>=24.22.0`. `npm ci` only warns, so the pin does not protect anything.
- DW-108 does not reproduce on UM760 with pwsh 7.6.9 (Store). The original environment is not recorded in the entry.

## Plan Change Log

- 2026-11-05, implementation (UM760): Always "Lock order (DW-66)" says that `Renew` calls `DetachCurrent` under the host lock. The code does not (`BrowserHost.Renew.cs:26-28` releases the lock before L50), so the comments name only `WatchExit` → `TryMarkExited` as the nested case. The order rule itself (host → session, never the other way) is unchanged.
- 2026-11-05, review fixes (UM760):
  - The `Get-RunEntries` harness is now committed as `tools/check-run-entries.ps1`. It runs 10 cases × 8 scripts on the working tree, checks that the copies are identical, and accepts an optional `-Baseline <rev>` (informational only). In PS 5.1 it exits 0 with 80/80 PASS and identical copies; with `-Baseline 0fab374`, only midnight, midnight-msg and other-later-next-file fail.
  - The `CdpLost` summary now says the host "lost or never got" the bridge, and that the `hello` wait is `cdpReconnectTimeout` counted from the reload.
  - The comment on the `PSModulePath` reset in `check-browserhost-restart.ps1` names NetTCPIP/`Get-NetTCPConnection` and Microsoft.PowerShell.Utility/`Get-FileHash`.

## Review Triage Log

### 2026-11-05 — Review pass
- verdicts: 30 findings — high 0, medium 3, low 22, false 5, maybe-false 0
- findings:
  - `[low]` `[reject]` Blind: `Get-RunEntries` can match an older run with a reused pid in a non-adjacent older file — real, but it needs a reused pid plus a poll in the few ms before this run's `start` is written; the same-file risk existed before; a date-adjacency or start-time guard adds branches.
  - `[medium]` `[patch]` Blind: the harness that proves DW-92 is not committed and the 8 copies have no drift guard — committed as `tools/check-run-entries.ps1` (10 cases × 8 scripts, identical-copies check, optional `-Baseline`); 80/80 PASS in PS 5.1, exit 0.
  - `[low]` `[reject]` Blind: after midnight every poll reads two whole files — the newest file was already re-read on every poll; the cost doubles only for the rest of a run that crossed midnight; caching would add state.
  - `[low]` `[reject]` Blind: a failing `SetThreadDpiAwarenessContext` call is outside `try` and is not recorded — every documented launch is a fresh `powershell -File` process, so the old native type cannot be loaded; `-4` is valid on this OS and the captures are 3840x2160; same shape as the golden example in `check-netflix-pause.ps1`.
  - `[low]` `[reject]` Blind: evidence records mix physical PNGs with logical geometry — intended (Design Notes): verdicts use only the geometry, which stays in one space; recording a scale adds fields for a reader nobody named.
  - `[low]` `[patch]` Blind: `PSModulePath` reset has no edition guard and its comment names only NetTCPIP — the comment now names NetTCPIP/`Get-NetTCPConnection` and Microsoft.PowerShell.Utility/`Get-FileHash`. No guard: every documented and e2e launch is `powershell.exe` (`check-browserhost-e2e.ps1:557`), and `check-browserhost-reload.ps1` has the same line.
  - `[low]` `[reject]` Blind: DW-108 is marked fixed without evidence — the Sweep ledger already says "fixed (not reproduced here)" and the Implementation Notes record the non-reproduction; a wording change would edit this plan.
  - `[low]` `[patch]` Blind: the `CdpLost` summary's first sentence is wrong for adoption, where the host never had a bridge — reworded to "stracił … albo go nie dostał".
  - `[low]` `[defer]` Blind: the AGENTS.md bullet drops the explicit wait rule for agents and is one long bullet — agent-context file; deferred.
  - `[low]` `[reject]` Blind: the checks missing pid reuse is not listed as a candidate entry — AGENTS.md now states it ("know only the first two cases"); adding a row would edit this plan.
  - `[false]` `[reject]` Blind: `Get-InjectHomeWarning` misses `chrome` — `chrome` is a `-Restore` target only; as an S10 target it falls to `default { return [IntPtr]::Zero }` (`check-home-s10.ps1:1146`), so no S10 press runs over it.
  - `[low]` `[reject]` Blind: lock file moves `@types/estree` and `magic-string` outside the list — npm re-resolved them within ranges while installing Vitest 5.0.5 (`vitest` needs `magic-string ^1.4.3`); recorded in Implementation Notes, tests pass on the same 39/1536.
  - `[low]` `[reject]` Blind: the plan contradicts itself (empty triage log while in review, `:52-53` vs `:51-52`, Renew text) — the fixes edit this plan; the Change Log already records the Renew premise.
  - `[low]` `[reject]` Edge: pid-reuse start in the older file when this run's start is not logged yet — same root cause as the first Blind row; rejected there.
  - `[low]` `[reject]` Edge: the two newest files can be days apart — same root cause as the first Blind row.
  - `[low]` `[reject]` Edge: native type already loaded without the new method — same as the Blind DPI row.
  - `[low]` `[reject]` Edge: `SetThreadDpiAwarenessContext` returning zero goes unrecorded — same as the Blind DPI row.
  - `[low]` `[patch]` Edge: `PSModulePath` reset under pwsh directly — same entry as the Blind `PSModulePath` row (comment fixed, no guard).
  - `[low]` `[defer]` Edge: AGENTS.md says `check-smoke.ps1` stops as could-not-run after 30 min, but its `Get-LiveBlocker` makes the step not applicable (`check-smoke.ps1:278-291,506`) — agent-context file; deferred.
  - `[low]` `[defer]` Edge: AGENTS.md omits that an unparsable lock older than 5 s counts as dead (`pause-measure.ps1:371-375`) — same deferred entry as the row above.
  - `[low]` `[patch]` Edge: `CdpLost` "w tym samym terminie" is wrong, the reload arms a new `cdpReconnectTimeout` (`BrowserHost.Document.cs:50`) — now "w `cdpReconnectTimeout` liczonym od reloadu".
  - `[medium]` `[patch]` Verification gap: two-file `Get-RunEntries` has no committed test — same entry as the second Blind row; `tools/check-run-entries.ps1` committed.
  - `[medium]` `[patch]` Intent: most "fixed" evidence exists only as prose in the plan — for `Get-RunEntries` the evidence is now a committed script; the DPI and restart evidence needs a live screen and stays as recorded evidence folders.
  - `[false]` `[reject]` Intent: "Refactor" title versus a triage pass — the description limits the work to deferred items and review findings ("wyłącznie"), and the verify line forbids behaviour change, so a product refactor beyond the list is excluded by the intent itself.
  - `[low]` `[reject]` Intent: the epic Notes' Deferred bullets are not rows of the closed list — real (the ticket references the Notes); the fix would edit this plan. Their verdicts are recorded under Auto Run Result.
  - `[false]` `[reject]` Intent: DW-62/DW-63 excluded without a reason — the inception triage puts them "poza epiką … dla następnego sweepu, bez związku z R8 inicjatywy", and their `source_spec` is outside this epic; the closed list takes only this epic's entries.
  - `[low]` `[reject]` Intent: candidate new entries stay prose — the ledger belongs to the PO/orchestrator and this run may not edit it; they go into the handoff.
  - `[false]` `[reject]` Intent: the 13 "needs a new entry" items create no entries — this workflow forbids writing ticket files (`tickets.toml`); "staje się nowym wpisem" is met by handing them off, not by this session.
  - `[low]` `[reject]` Intent: some verdicts (DW-75, DW-108, DW-102, acceptance items) are neither execution nor rejection — each row states its evidence or its reason; a rewording would edit this plan.
  - `[false]` `[reject]` Intent: the plan premise about `Renew` was corrected during the work — no defect: the comments match the code, and the Change Log records it.

## Design Notes

- The fix list is short on purpose. The verify line says "bez zmiany zachowania", and DW-72 records that the sweep (entry 25) does not change behaviour. So defects in product code, even `high` ones (DW-94), get a candidate new entry, not a patch.
- DW-92 covers the identical copies because the ledger names a defect of the function, and the copies are byte-identical (same hash). The variants from earlier epics differ in shape and have their own owners.
- The DPI change is thread-scoped, like 7.21. A process-wide `SetProcessDPIAware` would move every `GetWindowRect`/monitor value the verdicts read into physical pixels, and that changes what the checks compare.

## Verification

**Commands:**
- `dotnet build MediaStation.slnx -c Release` -- expected: 0 errors.
- `dotnet test --solution MediaStation.slnx -c Release --no-build` -- expected: all pass, only the pre-existing skip.
- In `web/`: `npm ci`, then `npm test` -- expected: all files pass, `npx vitest --version` prints 5.0.5.
- DW-68 stress: 16 parallel `dotnet test --project tests/MediaStation.Core.Tests -c Release --no-build` processes filtered to the two tests, repeated to at least 960 runs of each -- expected: 0 failures.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` -- expected: exit 0. Then, from PowerShell 7, run `tools/check-browserhost-tracer.ps1`, `-errors`, `-reconnect`, `-adopt` and `-restart` through `powershell -NoProfile -ExecutionPolicy Bypass -File` -- expected: each exits 0. Read the PNG sizes from the evidence folders.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-home-s10.ps1 -SelfTest` -- expected: exit 0 with the new warning cases.
- The `Get-RunEntries` harness -- expected: every row passes on the new code, and the midnight row fails on the baseline.
- Before any live check: `%LOCALAPPDATA%\MediaStation\pause-measure\foreground.lock` is absent.

**Manual checks (if no CLI):**
- `check-moonlight-return.ps1` needs a Sunshine host and `MEDIASTATION_HARNESS_MOONLIGHT`. If they are unavailable, record not applicable and run the extracted `Save-Shot` with its native type on the taskbar window (`Shell_TrayWnd`): the rect width must be the physical width (3840), not 1920.

## Auto Run Result

Status: built

**Summary.** Story 7.25 settles the closed list of 61 open ledger IDs, fixed at the start (ran on UM760, 2026-11-05, HEAD `0fab374`): 9 items fixed without product behaviour change, 7 resolved earlier with evidence, 45 rejected with reasons (see Sweep ledger). Under `src/`, only comments changed.

**Files changed**
- `AGENTS.md` -- `foreground.lock` bullet rewritten (DW-64, DW-122).
- `src/MediaStation.App/Hosts/Browser/BrowserHost.cs`, `BrowserHost.Session.cs`, `BrowserHost.Stop.cs` -- lock order comments (DW-66).
- `src/MediaStation.Core/Contracts/Messages.cs` -- `CdpLost` summary names its three senders (DW-71).
- `web/package.json`, `web/package-lock.json` -- Vitest 5.0.5 (DW-80).
- `tools/check-netflix-dpad.ps1`, `check-browserhost-action.ps1`, `check-browserhost-reload.ps1`, `check-browserhost-restart.ps1`, `check-foreground-report.ps1`, `check-netflix-pause.ps1`, `check-netflix-playback.ps1`, `check-netflix-screens.ps1` -- two-file `Get-RunEntries` (DW-92).
- `tools/check-run-entries.ps1` -- new self-test for the 8 `Get-RunEntries` copies (DW-92, review).
- `tools/check-browserhost-tracer.ps1`, `check-browserhost-errors.ps1`, `check-moonlight-return.ps1` -- physical-pixel capture (DW-76, DW-120).
- `tools/check-browserhost-restart.ps1` -- `PSModulePath` reset (DW-108).
- `tools/check-home-s10.ps1` -- `-InjectHome` warning over foreign targets, self-test cases (DW-75).
- this plan.

**Review.** 30 findings: 4 entries patched (1 medium: the committed `Get-RunEntries` self-test; 3 low: two `CdpLost` wording fixes and the restart comment); 2 deferred (AGENTS.md wording, low); the rest rejected, each with its reason in the Review Triage Log (pid reuse in the older log, the cost of a two-file read, DPI call placement, mixed pixel spaces, the lock file's transitive bumps, plan-text edits, and five `false`). Patched by verdict: high 0, medium 1, low 3. Follow-up review: false (no high patched, one medium entry).

**Epic Notes Deferred bullets (not in the closed list, recorded here):**
- kebab-case `appId` rule for `--smoke` (F2, retro epic-foundation-contracts): resolved in 7.22, `CliArgs.Parse` rejects a non-kebab-case `appId` (`src/MediaStation.Core/Cli/CliArgs.cs:107`).
- The Deferred bullets about TV/DW-40, DW-59, DW-51 and the acceptance checks (real sleep, real `limit`/`error`, the 7.3 result) belong to the UM760 whole-epic acceptance, as their ledger rows do.

**Verification (UM760).**
- Build: 0 warnings, 0 errors.
- `dotnet test`: 2687/2687.
- `npm test` (Vitest 5.0.5): 39 files, 1536 tests.
- DW-68 stress: 960 processes, 0 failures.
- `tools/check-run-entries.ps1`: 80/80, exit 0.
- `check-home-s10.ps1 -SelfTest`: exit 0.
- Live checks:
  - tracer, errors: exit 0, PNGs 3840x2160 (were 1920x1080).
  - adopt, restart (from pwsh 7): exit 0.
  - reconnect: exit 0 on the re-run. The first run failed because a foreign desktop app held the foreground.
- `check-moonlight-return.ps1`: not applicable, no Sunshine host. The extracted `Save-Shot` rect is 3840x96 (was 1920x48).
- Netflix checks were not run on the real account. Their only change is `Get-RunEntries`, which the self-test covers.

**Residual risks / handoff**
- DW-94 and DW-96 are `high` and stay open. They need a new entry: the ring leaves the screen on the `progress-card` row, and `check-netflix-dpad.ps1` exits 1 until that is fixed.
- DW-108's failure does not reproduce on UM760, so the reset is applied but not proven to matter here.
- Candidate new entries:
  - `check-browserhost-reconnect.ps1` fails, instead of reporting could-not-run, when a foreign window holds the foreground.
  - Local Node 24.20.0 is below `engines` `>=24.22.0`.
- UM760 acceptance items stay with the user: the 26 IDs listed in the Sweep ledger, plus DW-75's target decision and DW-118's decision.
