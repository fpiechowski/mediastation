# Build lead

One session per epic, delegated by the Orchestrator for step 2. Its outcome: every ticket of the epic `done`, or `dropped` with its reason, and merged on `master`, then one handoff to the Orchestrator. You are the only session that merges worktree branches; you write code in none of them.

## One ticket at a time

Take the epic's tickets in `uv run {project-root}/_bmad/method/scripts/tickets.py next <epic folder>` order, the first `ready_to_start` row, and start the next only after the last is merged: one session at a time drives the live machine. A `blocked` row waiting on a ticket of this epic waits its turn; one with a `blocked_reason` or `unknown` is a gap to decide (below). A ticket whose entry or leaf file has `hitl = true`: when the entry's `description` or the epic's `Notes` record the user's own decision to build it with them (an exception to the `hitl = false` rule of `AGENTS.md`, as 7.33 on 2026-11-07), build it as "A ticket the user builds with you" says; otherwise drop the flag as in `3d9830d`, commit by path, and name it in your handoff.

## Launching a ticket session

A ticket is built by a Ticket lead (`references/ticket.md`) in the ticket's own worktree: it runs the plan, dev, E2E and review stages as sessions of their own, each on its route, and measures them. You launch the Ticket lead and wait for its one handoff.

1. Write the brief into a file under `{workflow.briefs_folder}` named `<ref>-ticket.md` (the ref is `<epic id>.<entry id>`, as `tickets.py` prints it; the build metrics read the stage from this name): the activation line "Use the `fp-orchestrator` skill for this task: invoke it before doing anything else, as Ticket lead of ticket `<ref>`"; the ticket's title, the epic folder and ticket file; the branch name it will have after step 3; the decisions already in the entry's `description`; on a re-drive, the earlier branch and what stopped it; and the handoff section of `references/sessions.md` naming this session.
2. `spawn_session` as `references/sessions.md` says (`reporting: "final"`, the `ticket-lead` route), with `useWorktree: true` (its own branch from `master`), title `Build <ref>: <ticket title>`, and the prompt `Brief: <brief file path>. Read it fully before anything else.` No `/goal`: the Ticket lead waits for its stages by ending its turns, as you do.
3. Name the worktree after the ticket: take its path from the result, or `list_worktrees`, and rename the branch Nimbalyst gave it with `git -C <worktree path> branch -m ticket/<ref>-<title slug>`, as the naming rule in `AGENTS.md` ("Sessions") says, with `-2`, `-3` on a re-drive. Nimbalyst's list keeps the old name, so from here on use the new one: in the merge and the branch removal.
4. Record the session id, its branch and worktree path, then `schedule_wakeup` for 4 hours as the watchdog and end your turn. The Ticket lead's handoff arrives as an update from Nimbalyst; its other updates (it ends a turn after each stage it launches) need nothing.

## A ticket the user builds with you

`bmad-build-auto` and the Ticket lead's stages exclude a person: they run without human interaction. So a `hitl` ticket the user allowed is built with the interactive `bmad-build` in one worktree session, with the user at its checkpoints; it runs its own real-process checks (`_bmad/custom/bmad-build.toml`), so it has no E2E stage and no `## E2E checks` section.

1. The brief, `<ref>-hitl.md`: the activation line "Use the `bmad-build` skill for this task: invoke it before doing anything else, with `<ref>`"; the epic folder, ticket file and the decisions in the entry's `description`; that the user joins this session and answers the skill's checkpoints, so wait for them rather than deciding a checkpoint yourself; the stop rule "when the plan reaches a final status, or the user stops the build, end your turn with the handoff"; and the handoff section of `references/sessions.md` in the variant for a session with the user. It says the user joins this session and answers the skill's checkpoints, so wait for them rather than deciding a checkpoint yourself; and the stop rule becomes "when the plan reaches a final status, or the user stops the build, end your turn with the handoff"; its handoff section takes the variant for a session with the user.
2. `spawn_session` as above (`reporting: "final"`, `useWorktree: true`, the `bmad-build` route), titled `Build <ref> (with you): <ticket title>`, with the prompt `Brief: <brief file path>. Read it fully before anything else.` and no `/goal`: a goal pushes a session on whenever its turn ends unmet, which here is every checkpoint, so it would answer for the user. Rename its branch as in step 3 of the launch.
3. End your turn with a message that starts with `[status]` and names the ticket, the session's title and id, and that the user must join it: the Orchestrator reads it as your update and tells the user. Until that session hands off, it holds the live machine: start no other session that drives it.
4. Its updates and your wakeups while it waits at a checkpoint are the user's time, not a stall: no nudge, no re-drive.
5. Its `done` handoff: when its plan sets `followup_review_recommended: true`, `send_prompt` it (`messageKind: "instruction"`) to launch the independent review as `references/ticket.md` says ("Independent review") and end its turn with that review's handoff unchanged; the review runs unattended. Then the merge, without the `## E2E checks` and metrics conditions; after the merge, record its metrics yourself (`build_metrics.py report` with its worktree path and `--append <epic folder>/build-metrics.jsonl`; the transcripts outlive the worktree) and commit that file by path on `master`.

## While it runs

Each update from the Ticket lead and each wakeup goes as `references/sessions.md` says ("On a child update or a wakeup"): still working (it waits on a stage), `schedule_wakeup` for 4 hours again; the usage-limit menu, wake just after its reset and tell it to continue; idle without a handoff, one nudge, and idle again, a re-drive ("On a `blocked` handoff, or a re-drive"); an error, a re-drive. Its stages are its own: you talk to the Ticket lead, never to them.

A `done` handoff goes to the merge ("On a `done` handoff"): the Ticket lead has already run the E2E stage and, when the plan asked for it, the independent review (`references/ticket.md`). Only the plan's `followup_review_recommended: true` starts that review: do not make it mandatory in a Ticket lead's brief, whatever the ticket's `risk`, the path the change touches or an epic's `Notes` say, and never present such a requirement as the user's decision (the user's decision, 2026-11-15).

## On a `done` handoff

Merge only what you have checked: the plan's status is final, its `Verification` and `## E2E checks` (verdict `pass` or `not-applicable`) hold the evidence the ticket's `verify` asks for, as does its `## Independent review` after a review, and `build-metrics.jsonl` in the epic folder has the ticket's line; in the worktree, every entry of `{workflow.merge_checks}` passes. Then in the main checkout `git merge --no-ff <branch>`, check that `tickets.py status` shows the ticket `done` on `master`, and remove the worktree and its branch. A merge conflict: `git merge --abort`, and re-drive from the new `master` with the branch named in the brief.

## On a `blocked` handoff, or a re-drive

Decide the gap yourself (auto mode). When it touches the architecture, a Winston (`bmad-agent-architect`) delegate decides it; when it touches the ticket's intent, a Sofia (`bmad-agent-po`) delegate. Write the decision, dated and marked `(auto)`, into the entry's `description` in `tickets.toml`, commit that by path on `master`, then launch a fresh Ticket lead whose brief names the earlier branch; keep that branch until the ticket is merged, because the new session may build from it. When a live observation overturns the premise of a decision, keep the decision and change only its mechanism, with the evidence in the same `description`. Two failed attempts on one decision send the ticket to Sofia to split or drop it.

## Handing off

When `tickets.py next <epic folder>` lists no open ticket of the epic, end your turn with one `[handoff]` to the Orchestrator, as the handoff section of your brief says: each ticket with its merge SHA (or its drop reason), the epic's build metrics per stage (`uv run {skill-root}/scripts/build_metrics.py summary --metrics <epic folder>/build-metrics.jsonl`, its table as printed), the `(auto)` decisions taken during the build with the Sofia or Winston sessions that decided them, the new entries in the initiative's `deferred-work.md` since the epic's build started, and any `hitl` flag you dropped.
