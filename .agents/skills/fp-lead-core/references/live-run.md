# The live run

Read by the Epic Lead when every ticket of its epic is merged, by the Backlog Lead when its build is done, and by the Initiative Lead for the stop signal. `{core}` is the `fp-lead-core` folder. The rules are AD-21 ("Kto woła skrypt", "`could-not-run` i ponowienie") and AD-22 ("Raport", "Regresja i sygnał stopu") of `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`; this file is how a Lead follows them. No ticket build runs a live check (`AGENTS.md`, "Acceptance and verification"): this run, once per epic or backlog run, is the only one. Your Lead's skill gives the values:

- `<trigger>` and `<scope>`: the script's `-Trigger` and `-Scope` (`epic` and `epic-<slug>`; `backlog` and `backlog`);
- `<notes>`: where each attempt is recorded (the epic file's `## Notes`; the Backlog Lead: its state file, and the brief of its acceptance plan, which copies the records into the plan's `Notes`);
- `<repairs>`: where a repair ticket goes (the epic's `tickets.toml`; a backlog leaf file).

## Running it

1. Only through the script, only from the main checkout: `pwsh -NoProfile -File tools/live-run.ps1 -Trigger <trigger> -Scope <scope>`. Never a `tools/check-*` live check, a `Category=Desktop` test or a Node probe by itself (AD-21, "Tylko przez skrypt"). The script reads the switch `live_run` itself; do not read it in its place.
2. One call can take up to 30 min, so run it in the background with the longest time limit your shell tool allows, its output into `{workflow.briefs_folder}/<state name>-live-run-<n>.log`. Write the attempt and its log into your state file, schedule the watchdog as for a Lead, and end your turn: the end of the command starts your next one.
3. The last line is `LIVE-RUN <verdict> <path of report.json>`; the exit code is 0 `green`, 1 `red`, 2 `could-not-run`. Read `report.json`: `runId`, `sha`, `verdict`, and `items[]` with `id`, `result` and `reason`. A refusal prints `REFUSED <reason>: <detail>` and `LIVE-RUN could-not-run none`. No `LIVE-RUN` line (a time limit or the end of the session stopped it) is an attempt that could not run, retried as `busy` is.

## Recording it

Record each attempt in `<notes>` at once, one line, and commit it by path (`chore(<scope>): live run <runId>`):

    - Live run <YYYY-MM-DD> (auto), <your title>: runId <runId>, sha <sha>, verdict <verdict>, fail <id, ...|none>, could-not-run <id reason, ...|none>.

- `REFUSED live-run-off`: record `runId none, sha <master sha>, verdict not-applicable (live run off)` and do not try again. Until the user sets `live_run = true` (theirs alone, `AGENTS.md`), that record takes the place of the green run of "Done".
- `REFUSED worktree`: your call was wrong. Run it again from the main checkout; record nothing.

## What each result asks

`not-applicable` and `excluded` items never block. For the others:

- **A defect: repair it.** Every `fail` (any reason: also `no-reason`, `not-selected`, `bad-run`, `no-map-item`), and every `could-not-run` whose reason the next item does not list (`no-build`, `no-step-line`, `no-test`, `skipped`): a defect of the product, a check, the map or the script, so running again changes nothing. A Sofia (`bmad-agent-po`) delegate writes one repair ticket per item in `<repairs>`, `hitl = false`, its `description` starting `Repair of live run <runId>, item <id>:`, with the result, the reason and the evidence from `report.json`. Its build adds an L0–L4 test and sets the item to `covered`, or keeps it `live-only` with a `reason` that says why no such test catches it (AD-22). Build and merge the repairs as `{core}/references/ticket-builds.md` says, then run again.
- **A state of the machine: try again.** `could-not-run` with `busy`, `locked`, `limit`, `no-session`, `no-profile`, `foreground-refused`, `user-returned`, `lock` or `prepare-failed` (the run tree could not be prepared, AD-21 step 4, DW-521): run again in the next idle window, `schedule_wakeup` 1 h later. At most 3 attempts on one `sha`; after the third, send `[status] needs-user` (as top Lead, `notify_user`) with each `id` and its reason, and wait for the answer. Exception: `user-returned` that the run hook raised during the L5 case `input-hook-setcursorpos-injected` (a `SetCursorPos` call without the injected flag, backlog-43 D6) is not a state of the machine: do not retry it; list it under `Open` as a defect for a repair ticket, because the same call stops the same case on every run.
- **The drift probe item (`drift-probe`, a run with `-Trigger probe`; AD-21 step 5, AD-23, ticket 7.7).** It captures a page of the real account and assesses it offline. `fail drift` and `fail error` are not a defect to repair and not a state to retry: do not run again and do not write a repair ticket for them; list them under `Open` for Sofia (AD-23, "Czytelnik raportu") with the `evidence` line. `could-not-run busy` means the probe report of this night already exists (a second probe run in one night): do not retry before the next night; do not count it as an attempt. A capture that stops with `limit`, `no-session`, `no-profile`, `lock`, `locked` or `user-returned` follows the state rule above (retry, 3 attempts); `no-window` (outside the hours in `tools/drift-probe.config.json`) shows as `fail error`: run the probe in its window. The nightly probe is its own trigger: `tools/live-run.ps1 -Trigger probe` (no `-Scope`); the Program Lead, and the Backlog Lead between initiatives, read the nightly probe reports at each start and wakeup (AD-23, "Czytelnik raportu") and list what they show under `Open` for Sofia.

A run with both kinds: the repairs first; the run after them tries the other items again.

## Done

The run is done when the last record in `<notes>` is `green` on a `sha` that holds the scope's last ticket merge (`git merge-base --is-ancestor <last merge sha> <sha>` exits 0), or is a `live run off` record made after that merge. Only then does the Epic Lead start the retrospective, and only then does it hand off: a remediation ticket merged after the retro moves the last merge, so run again. The Backlog Lead prepares its acceptance plan only then. The retro's brief and the acceptance handoff cite the `runId` (AD-22).

## The stop signal (C5)

Count from the records and the repair tickets of your scope:

- a return: an `id` that fails again after its repair ticket was merged, whatever its map status is now;
- the repair builds since the scope's first live run (the tickets whose `description` starts `Repair of live run`).

A return, or a run that asks for a 4th repair build: build no more repairs, send `[status] needs-user` (as top Lead, `notify_user`) with the `id`s that came back or the count, the records, and the question of C5: should live runs run more often than once per epic? Wait for the answer.

The Initiative Lead counts returns across epics: on each Epic Lead handoff, an `id` that fails in this epic's records and had a repair ticket in an earlier epic (`git grep -n "Repair of live run" -- <initiative folder>`) is a return, and it asks the user the same question.

## The foreground lock and the pause measurement

The multi-hour Netflix pause measurement (`tools/pause-measure.ps1`, scheduled task `MediaStation-PauseMeasure`) has not been scheduled since 2026-11-05: 7.24 unregistered the task. When it is installed again, these rules hold. Only the live-run script `tools/live-run.ps1` writes `%LOCALAPPDATA%\MediaStation\pause-measure\foreground.lock` (`New-LiveRunLockSeam`), for the whole run; `pause-measure.ps1` only reads it, so the lock is not free during the hold. The lock is free when the file is gone, when its `pid` is dead, when that process started after the lock's `startedAt` (pid reuse; `Get-ForegroundLockState` in `tools/MediaStation.Checks.psm1`, the module that `pause-measure.ps1` and the checks import), or when its `pid` is the value of `MS_FOREGROUND_LOCK_OWNER` (a child of the live-run script; an unreadable file stays taken, also with the variable). The checks' `Wait-ForegroundLock` (same module) knows these cases, and also treats an unreadable lock file older than 5 s as free; it waits at most `-LockWaitMinutes` (240 by default, 30 in `check-smoke.ps1`), then the check stops as could-not-run. The measurement holds one of the 2 screens of the Netflix plan, so a Netflix `limit` screen during the measurement makes a live check not applicable with that reason, not a failure.
