# Project instructions

## Current machine

- Before any verification, plan or document that names a machine, identify the one you are on; never assume it from this file or from earlier notes. Run `powershell -NoProfile -Command "$env:COMPUTERNAME; (Get-CimInstance Win32_BaseBoard).Product; (Get-CimInstance Win32_ComputerSystem).Model"` and record the result in the plan.
- Known machines: **UM760** is the Minisforum UM760 Slim target (host `MediaStation`, board `F7BSI`, model `EliteMini Series`); **ALDER** is the development PC (board `B760 Pro RS/D4`, Windows 11 Home). If the output matches neither, say so and ask the user instead of picking a label.
- Write the identified machine name in plans, tickets and architecture notes (for example "ran on UM760"). "Current machine" below means the machine identified this way, whichever it is.

## Orchestration

Since 2026-11-06 the agent client is Nimbalyst. One **Orchestrator** session runs the BMad workflow, initiative after initiative: it delegates every step to a new Nimbalyst session, checks the handoff that comes back and starts the next step. The user is the stakeholder: they give a new initiative its idea and accept each finished epic on UM760; the agents make every other decision.

The procedure is the `fp-orchestrator` skill (`fp` module): the workflow steps 0–6, reading the phase from the tree when a session resumes (`scripts/phase.py`), and the Build lead, its second role, which builds an epic's tickets in worktree sessions under `/goal` and merges them. The default for an epic's build is that flow; `bmad-loop` is the fallback (see "`bmad-loop` (fallback)"). It is not the `bmad` skill: `bmad` is the upstream advisor and installer, replaced on each BMad update and working in one turn. BMad stays the source of truth: `tickets.py status` and `next` (`uv run _bmad/method/scripts/tickets.py`) for the tree, and a `bmad` delegate (its help route) for the next skill at an initiative boundary. Project values of the skill (brief folder, merge checks) are in `_bmad/custom/fp-orchestrator.toml`.

### Decisions (auto mode)

- Agents decide on their own recommendation and do not ask the user, unless this file or the user says otherwise for that decision. When a skill offers options or asks for approval, take its recommended option and say which one in the handoff.
- Record a decision where its owner keeps it (a ticket's `description`, an epic's or the initiative's `Notes`, an AD in the architecture) with the date and `(auto)`. The orchestrator lists the epic's `(auto)` decisions in the acceptance handoff, so the user can overturn one there.
- Still the user's: the idea and the "Done when" of a new initiative; the acceptance verdict of an epic (only their "accepted" closes it); what to do with uncommitted files no agent of this run created; a `v<semver>` tag (it publishes a GitHub Release); anything on the real Netflix account beyond what the live checks already do.
- To reach the user, the orchestrator uses `notify_user` with one short message, then ends its turn. Delegates never ask the user, except the session that runs the user's acceptance with `fp-acceptance`; a delegate that cannot decide reports `Status: blocked` with the question under `Open`, and the session that launched it decides it.

### Sessions

- Delegates are launched with the `delegate` skill on the Nimbalyst adapter (routes in `.agents/skills/delegate/config.yaml`) and end with one `[delegate-handoff]` sent with `send_prompt` (`messageKind: "report"`) to the session that launched it.
- Only one session at a time drives the live machine (the MediaStation app, Edge on port 9222, the foreground, the Netflix account): ticket builds and live checks run one after another. Planning and document sessions may run beside them.
- Sessions in the main checkout commit by path and leave nothing staged; only the Build lead merges worktree branches. Never `git add -A` in the main checkout.

## Acceptance and verification

- Per ticket, verify on the current machine (see "Current machine") with automated tests, builds, app runs, and log assertions. Record the evidence in the plan.
- Do not park or block a ticket for UM760 or other operator-only hardware checks. If a check needs unavailable hardware, mark it not applicable with the reason and continue with the strongest automated evidence.
- The user performs the whole-epic acceptance on UM760 after delivery, testing the entire epic at once. Do not mark the epic accepted or close it; pause at the epic boundary with the acceptance handoff that `fp-orchestrator` describes (its step 4).
- When a ticket text still names UM760, treat the per-ticket part as current-machine/best-effort; reserve the UM760 wording for the user's whole-epic acceptance.
- Whole-epic acceptance on UM760 runs through the `fp-acceptance` skill: it prepares `epic-<slug>-um760-acceptance.md` and leads the session; the retro's machine verdict is not the user's acceptance, and only the user's "accepted" lets Sofia close the epic.
- A live check (`tools/check-*`) with a known red step is excluded from its verdict explicitly: name the step and its DW entry in the plan (e.g. step 5 of `tools/check-netflix-dpad.ps1`, DW-96), so the script's exit code still gates regressions. Do not compare problem lists by hand in each ticket entry.
- The multi-hour Netflix pause measurement (`tools/pause-measure.ps1`, scheduled task `MediaStation-PauseMeasure`) has not been scheduled since 2026-11-05: 7.24 unregistered the task. When it is installed again, these rules hold. Only the runner writes `%LOCALAPPDATA%\MediaStation\pause-measure\foreground.lock`, and only while it needs the foreground, so the lock is free during the hold. The lock is free when the file is gone, when its `pid` is dead, or when that process started after the lock's `startedAt` (pid reuse; `Get-ForegroundLockState` in `tools/MediaStation.Checks.psm1`, the module that `pause-measure.ps1` and the checks import). The checks' `Wait-ForegroundLock` (same module) knows all three cases, and also treats an unreadable lock file older than 5 s as free; it waits at most `-LockWaitMinutes` (240 by default, 30 in `check-smoke.ps1`), then the check stops as could-not-run. The measurement holds one of the 2 screens of the Netflix plan, so a Netflix `limit` screen during the measurement makes a live check not applicable with that reason, not a failure.

## Web tests

- In the main checkout, run `npm ci` in `web/` after any change to its lockfile; a stale `node_modules` fails `vitest run` on a missing package such as `jsdom`.
- Run `npm run contracts` before `npm run typecheck`: the generated types are not in the repo, so `typecheck` exits 2 without them. Script names are in `web/package.json`.

## Agent tooling (BMad)

- The BMad skills are tracked in `.agents/skills/` (pinned by `skills-lock.json`); `_bmad/` holds the module config. `.claude/` is git-ignored: it contains junctions with absolute paths and `bmad-loop` hooks that point at one user's `uv` install.
- This project is built unattended (`fp-orchestrator`, or `bmad-loop` as the fallback), so `hitl` tickets are unwanted: a `hitl = true` entry halts the build (in `bmad-loop`, a `ticket-hitl` pause) until a person builds it. When slicing, refining or planning tickets, write every entry as `hitl = false`; do not set the flag to mark a ticket that needs real hardware or physical input. Put that check in the ticket's `verify` as best-effort on the current machine and in the epic's UM760 acceptance (see "Acceptance and verification"). If you find a `hitl = true` entry in a ticket you are about to build, drop the flag as in `3d9830d` and `2a7f81e`, and say so in the handoff.
- On a fresh clone (e.g. UM760) run `powershell -NoProfile -ExecutionPolicy Bypass -File tools/link-agent-skills.ps1` to create the `.claude/skills` junctions. `bmad-loop` hooks are only needed for unattended loop runs; set them up with `bmad-loop-setup`.

## `bmad-loop` (fallback)

Used only when `fp-orchestrator` sends an epic to it. Checked in the epic 7 run (2026-10-30 to 2026-11-05, UM760). `bmad-loop` is 0.13.2; re-check an option before relying on it after an upgrade.

- Run `bmad-loop` (`run`, `resume`, `resolve`) only from the PowerShell tool, never from Git Bash: psmux takes its pane shell from the inherited `SHELL` variable, so a Bash launch starts `pwsh -EncodedCommand` inside bash, the dev session crashes and the run pauses. Before the command run `Remove-Item Env:SHELL -ErrorAction SilentlyContinue`.
- Keep `scm.isolation = "worktree"` in `.bmad-loop/policy.toml`: with `none` a story commit runs `git add -A` and squashes from the start SHA, which swept 26 foreign files into `3cf71e4` and dropped `ec50bad` from master. `bmad-loop run` and `sweep` refuse a tree with any uncommitted or untracked file except `policy.toml`; if files you did not create block the start, ask the user what to do with them instead of committing or stashing them yourself. During a run, commit parallel work on master by path and leave nothing else in the main checkout: a dirty file the story also changes is parked in `refs/merge-preflight-preserve/*` and reverted, a staged file elsewhere pauses the merge, and any dirt skips the epic retro and the sweep.
- Start `run` and `resume` as a detached process, not as a background command of the tool shell: `Start-Process pwsh -WindowStyle Hidden -ArgumentList '-NoProfile','-Command',"Remove-Item Env:SHELL -ErrorAction SilentlyContinue; Set-Location '<repo>'; bmad-loop resume <run-id> *>> '<log>'"`. A tool background command is killed at its time limit (2 h at most) and takes the engine and the dev session in progress with it. `resume` needs the run id (`bmad-loop status`). Keep regex literals such as `\s` out of a command that also contains `Remove-Item`: the tool rejects it as a path deletion.
- Before `bmad-loop stop`, read the ticket's phase in `status`. Stopping in `review-running` discards a finished dev session and the review in progress. The engine reads `policy.toml` only at start, so a limit change needs a stop and a `resume`.
- `limits.session_timeout_min` is a hard wall clock: it kills a session that is still working, then the next attempt starts on a clean worktree. 90 killed four sessions of epic 7; with 240 every session finished in one attempt (longest 105 min). `max_dev_attempts` stays 2.
- A session that stops on a menu with `Enter to confirm · Esc to cancel` hit the account's weekly usage limit (`/rate-limit-options`; the log names the reset time). The loop cannot answer it and parks the ticket. After the reset, re-arm and resume it as below; nothing is wrong with the ticket.
- An escalated ticket (a stall, a `blocked` intent gap, a failed check) is re-driven on a fresh worktree from `master`: the dev rolls its code back before it halts, and `--restore-patch` is refused under `scm.isolation = "worktree"`. `--reverify` is refused for these escalations too. What works: `bmad-loop resolve <run-id> --story <key> --no-interactive --resume` (re-arms to `pending`, prints that it did not resume), then `bmad-loop resume <run-id>` as above. `resolve` without `--resume` asks for confirmation and cancels without a terminal. Do not use `--adopt-branch` to save the work: it commits without review.
- The re-drive prompt does not name the earlier attempt for an escalated ticket (it did for automatic retries of 7.4 and 7.5). Carry the work over yourself before re-arming: save the worktree as a ref (`git add -A -- . ':(exclude).codex'`, `git write-tree`, `git commit-tree -p HEAD`, `git update-ref refs/epic7-attempts/<ticket>-attempt<n> <commit>`, `git reset -q`; the dev leaves its code as a `*.patch` in the ticket folder), then name the ref in the entry's `description` in `tickets.toml` together with the decision that unblocked it, and commit that by path on `master` first. The session reads the committed ticket, so the decision must be there. A build that started from the ref took 38 min instead of 77 (7.23).
- Intent gaps are decided in auto mode, as the Build lead of `fp-orchestrator` decides them.
- `.codex/` (loop relay hooks) is git-ignored. The TUI rewrites `left_width` in `policy.toml` when someone resizes a pane; that is dirt in the main checkout, so commit it by path.
