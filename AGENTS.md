# Project instructions

## Current machine

- Before any verification, plan or document that names a machine, identify the one you are on; never assume it from this file or from earlier notes. Run `powershell -NoProfile -Command "$env:COMPUTERNAME; (Get-CimInstance Win32_BaseBoard).Product; (Get-CimInstance Win32_ComputerSystem).Model"` and record the result in the plan.
- Known machines: **UM760** is the Minisforum UM760 Slim target (host `MediaStation`, board `F7BSI`, model `EliteMini Series`); **ALDER** is the development PC (board `B760 Pro RS/D4`, Windows 11 Home). If the output matches neither, say so and ask the user instead of picking a label.
- Write the identified machine name in plans, tickets and architecture notes (for example "ran on UM760"). "Current machine" below means the machine identified this way, whichever it is.

## Orchestration

Since 2026-11-06 the agent client is Nimbalyst. One **Orchestrator** session runs the BMad workflow, initiative after initiative: it delegates every step to a new Nimbalyst session, checks the handoff that comes back and starts the next step. The user is the stakeholder: they give a new initiative its idea and accept each finished epic on UM760; the agents make every other decision.

The procedure is the `fp-orchestrator` skill (`fp` module): the workflow steps 0–6, reading the phase from the tree when a session resumes (`scripts/phase.py`), and the Build lead, its second role, which builds an epic's tickets in worktree sessions under `/goal` and merges them. That flow is how an epic is built. It is not the `bmad` skill: `bmad` is the upstream advisor and installer, replaced on each BMad update and working in one turn. BMad stays the source of truth: `tickets.py status` and `next` (`uv run _bmad/method/scripts/tickets.py`) for the tree, and a `bmad` delegate (its help route) for the next skill at an initiative boundary. Project values of the skill (brief folder, merge checks) are in `_bmad/custom/fp-orchestrator.toml`.

### Decisions (auto mode)

- Agents decide on their own recommendation and do not ask the user, unless this file or the user says otherwise for that decision. When a skill offers options or asks for approval, take its recommended option and say which one in the handoff.
- Record a decision where its owner keeps it (a ticket's `description`, an epic's or the initiative's `Notes`, an AD in the architecture) with the date and `(auto)`. The orchestrator lists the epic's `(auto)` decisions in the acceptance handoff, so the user can overturn one there.
- Still the user's: the idea and the "Done when" of a new initiative; the acceptance verdict of an epic (only their "accepted" closes it); what to do with uncommitted files no agent of this run created; a `v<semver>` tag (it publishes a GitHub Release); anything on the real Netflix account beyond what the live checks already do.
- To reach the user, the orchestrator uses `notify_user` with one short message, then ends its turn. Delegates never ask the user, except the session that runs the user's acceptance with `fp-acceptance` and the session that builds a `hitl` ticket the user allowed (see "Agent tooling"); a delegate that cannot decide reports `Status: blocked` with the question under `Open`, and the session that launched it decides it.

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

- The BMad skills are tracked in `.agents/skills/` (pinned by `skills-lock.json`); `_bmad/` holds the module config. `.claude/` is git-ignored: it contains junctions with absolute paths and absolute-path hooks.
- This project is built unattended (`fp-orchestrator`), so `hitl` tickets are unwanted: a `hitl = true` entry halts the build until a person builds it. When slicing, refining or planning tickets, write every entry as `hitl = false`; do not set the flag to mark a ticket that needs real hardware or physical input. Put that check in the ticket's `verify` as best-effort on the current machine and in the epic's UM760 acceptance (see "Acceptance and verification"). If you find a `hitl = true` entry in a ticket you are about to build, drop the flag as in `3d9830d` and `2a7f81e`, and say so in the handoff. The one exception is the user's: a ticket they decide to build with them keeps `hitl = true`, the decision is recorded in its entry's `description` or the epic's `Notes` with its date (as 7.33, 2026-11-07), and `fp-orchestrator`'s Build lead builds it with the interactive `bmad-build`. An agent never sets that flag itself.
- In a fresh worktree a BMad skill's render command (`uv run --no-cache .../_bmad/scripts/render_skill.py ...`) can halt with `[WinError 5]` at the publish rename (`os.rename(staging, destination)`): a transient handle on the folder it just wrote, seen at 7.33 on UM760. Do not halt on it: run the same command with `tools/render-skill-retry.py` in place of `_bmad/scripts/render_skill.py`, same arguments, and follow its output as the skill says. It retries the rename for up to 10 s; `render_skill.py` is upstream, so it is not patched.
- On a fresh clone (e.g. UM760) run `powershell -NoProfile -ExecutionPolicy Bypass -File tools/link-agent-skills.ps1` to create the `.claude/skills` junctions.
