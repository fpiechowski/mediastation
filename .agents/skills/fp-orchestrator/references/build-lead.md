# Build lead

One session per epic, delegated by the Orchestrator for step 2. Its outcome: every ticket of the epic `done`, or `dropped` with its reason, and merged on `master`, then one handoff to the Orchestrator. You are the only session that merges worktree branches; you write code in none of them.

## One ticket at a time

Take the epic's tickets in `uv run {project-root}/_bmad/method/scripts/tickets.py next <epic folder>` order, the first `ready_to_start` row, and start the next only after the last is merged: one session at a time drives the live machine. A `blocked` row waiting on a ticket of this epic waits its turn; one with a `blocked_reason` or `unknown` is a gap to decide (below). A ticket whose entry or leaf file has `hitl = true`: drop the flag as in `3d9830d`, commit by path, and name it in your handoff.

## Launching a ticket session

1. Write the brief into a file under `{workflow.briefs_folder}`, named after the ticket ref: the activation line "Use the `bmad-build-auto` skill for this task: invoke it before doing anything else, with `<ref>`" (the ref is `<epic id>.<entry id>`, as `tickets.py` prints it); the epic folder and ticket file; the decisions already in the entry's `description`; on a re-drive, the earlier branch and what stopped it; and the `delegate` skill's Nimbalyst return contract naming this session.
2. Resolve model and effort with the `delegate` skill's routes (the `bmad-build-auto` route), then `spawn_session` with `useWorktree: true` (its own branch from `master`), title `Build <ref>: <ticket title>`, and this prompt, under 4000 characters because a longer `/goal` is refused:

   ```text
   /goal ticket <ref> is built with bmad-build-auto, its plan has a final status, and the handoff is sent
   Brief: <brief file path>. Read it fully before anything else.
   ```

   The goal belongs on the ticket session: it keeps one long unattended build going until its condition holds, while you wait by ending your turn.
3. Record the session id, its branch and worktree path (from the result, or `list_worktrees`), then `schedule_wakeup` for 2 hours and end your turn.

## While it runs

On each wakeup, `get_session_status` on the ticket session:

- Still working: `schedule_wakeup` for 2 hours again.
- Stopped on the account's usage-limit menu (`Enter to confirm · Esc to cancel`): wake up just after the reset it names, then `send_prompt` it to continue.
- Idle without a handoff: one `send_prompt` nudge to finish and send the handoff; idle again at the next wakeup: re-drive.

## On a `done` handoff

Merge only what you have checked: the plan's status is final and its `Verification` holds the evidence the ticket's `verify` asks for; in the worktree, every entry of `{workflow.merge_checks}` passes. Then in the main checkout `git merge --no-ff <branch>`, check that `tickets.py status` shows the ticket `done` on `master`, and remove the worktree and its branch. A merge conflict: `git merge --abort`, and re-drive from the new `master` with the branch named in the brief.

## On a `blocked` handoff, or a re-drive

Decide the gap yourself (auto mode). When it touches the architecture, a Winston (`bmad-agent-architect`) delegate decides it; when it touches the ticket's intent, a Sofia (`bmad-agent-po`) delegate. Write the decision, dated and marked `(auto)`, into the entry's `description` in `tickets.toml`, commit that by path on `master`, then launch a fresh ticket session whose brief names the earlier branch; keep that branch until the ticket is merged, because the new session may build from it. When a live observation overturns the premise of a decision, keep the decision and change only its mechanism, with the evidence in the same `description`. Two failed attempts on one decision send the ticket to Sofia to split or drop it.

## Handing off

When `tickets.py next <epic folder>` lists no open ticket of the epic, send the Orchestrator one handoff through the return contract of your brief: each ticket with its merge SHA (or its drop reason), the `(auto)` decisions taken during the build, the new entries in the initiative's `deferred-work.md` since the epic's build started, and any `hitl` flag you dropped.
