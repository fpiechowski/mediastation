# Build lead

One session per epic, delegated by the Orchestrator for step 2. Its outcome: every ticket of the epic `done`, or `dropped` with its reason, and merged on `master`, then one handoff to the Orchestrator. You are the only session that merges worktree branches; you write code in none of them.

## One ticket at a time

Take the epic's tickets in `uv run {project-root}/_bmad/method/scripts/tickets.py next <epic folder>` order, the first `ready_to_start` row, and start the next only after the last is merged: one session at a time drives the live machine. A `blocked` row waiting on a ticket of this epic waits its turn; one with a `blocked_reason` or `unknown` is a gap to decide (below). A ticket whose entry or leaf file has `hitl = true`: when the entry's `description` or the epic's `Notes` record the user's own decision to build it with them (an exception to the `hitl = false` rule of `AGENTS.md`, as 7.33 on 2026-11-07), build it as "A ticket the user builds with you" says; otherwise drop the flag as in `3d9830d`, commit by path, and name it in your handoff.

## Launching a ticket session

1. Write the brief into a file under `{workflow.briefs_folder}`, named after the ticket ref: the activation line "Use the `bmad-build-auto` skill for this task: invoke it before doing anything else, with `<ref>`" (the ref is `<epic id>.<entry id>`, as `tickets.py` prints it); the epic folder and ticket file; the decisions already in the entry's `description`; on a re-drive, the earlier branch and what stopped it; the stop rule "when `bmad-build-auto` halts, with any status, end your turn with the handoff: a `blocked` condition is the Build lead's to decide, so do not investigate or work around it yourself"; and the handoff section of `references/sessions.md` naming this session.
2. `spawn_session` as `references/sessions.md` says (`reporting: "final"`, the `bmad-build-auto` route), with `useWorktree: true` (its own branch from `master`), title `Build <ref>: <ticket title>`, and this prompt, under 4000 characters because a longer `/goal` is refused:

   ```text
   /goal bmad-build-auto has run ticket <ref> to a halt (built, done or blocked) and this session's last message is the [handoff] with that status
   Brief: <brief file path>. Read it fully before anything else.
   ```

   The goal belongs on the ticket session: it keeps one long unattended build going until its condition holds, while you wait by ending your turn. It names `blocked` as an end on purpose: a goal that reads "built" alone kept the 7.33 session working past its `blocked` handoff, investigating the halt on its own.
3. Name the worktree after the ticket: take its path from the result, or `list_worktrees`, and rename the branch Nimbalyst gave it with `git -C <worktree path> branch -m ticket/<ref>-<title slug>`, as the naming rule in `AGENTS.md` ("Sessions") says, with `-2`, `-3` on a re-drive. Nimbalyst's list keeps the old name, so from here on use the new one: in the review brief, the merge and the branch removal.
4. Record the session id, its branch and worktree path, then `schedule_wakeup` for 2 hours as the watchdog and end your turn. Its handoff arrives as an update from Nimbalyst.

## A ticket the user builds with you

`bmad-build-auto` excludes a person: its steps run without human interaction and, on the full route, a subagent implements. So a `hitl` ticket the user allowed is built with the interactive `bmad-build` in a worktree session, with the user at its checkpoints.

1. The brief is the ticket brief above with three changes: the activation line names `bmad-build` instead of `bmad-build-auto`; it says the user joins this session and answers the skill's checkpoints, so wait for them rather than deciding a checkpoint yourself; and the stop rule becomes "when the plan reaches a final status, or the user stops the build, end your turn with the handoff"; its handoff section takes the variant for a session with the user.
2. `spawn_session` as above (`reporting: "final"`, `useWorktree: true`, the `bmad-build` route), titled `Build <ref> (with you): <ticket title>`, with the prompt `Brief: <brief file path>. Read it fully before anything else.` and no `/goal`: a goal pushes a session on whenever its turn ends unmet, which here is every checkpoint, so it would answer for the user. Rename its branch as in step 3 of the launch.
3. End your turn with a message that starts with `[status]` and names the ticket, the session's title and id, and that the user must join it: the Orchestrator reads it as your update and tells the user. Until that session hands off, it holds the live machine: start no other session that drives it.
4. Its updates and your wakeups while it waits at a checkpoint are the user's time, not a stall: no nudge, no re-drive.
5. Its `done` handoff is handled like any other (below): an independent review only when its plan recommends one, and that review runs unattended.

## While it runs

Each update from the ticket session and each wakeup goes as `references/sessions.md` says ("On a child update or a wakeup"): still working, `schedule_wakeup` for 2 hours again; the usage-limit menu, wake just after its reset and tell it to continue; idle without a handoff, one nudge, and idle again, a re-drive ("On a `blocked` handoff, or a re-drive"); an error, a re-drive.

A `done` handoff from the ticket session goes to the merge ("On a `done` handoff"), unless its plan sets `followup_review_recommended: true`: then it goes to "Independent review" first.

A prompt to a session under `/goal` waits behind its current turn, and a goal that is not met keeps that turn going: at 7.33 an instruction sat `pending` while the session worked on. So an instruction that changes a session's work (a re-drive, an unblocking decision, the launch of its review) goes with `send_prompt`, `messageKind: "instruction"` and `interrupt: true`. The queue then delivers its oldest pending prompt, so check `list_queued_prompts` before sending, and after it, that yours is no longer `pending`. A session that has just sent a handoff and ended its turn needs no interrupt.

## Independent review

The build's own review (step 4 of `bmad-build-auto`, pinned to the thorough lenses in `_bmad/custom/bmad-build-auto.toml`) is the review of every ticket. A fresh session reviews the change once more only when the build's plan sets `followup_review_recommended: true`: the build patched a `high` finding, or two `medium` ones, so its fixes carry a risk it names under `## Auto Run Result`, and the session that wrote the code also triaged the findings. That review runs `bmad-review`, which only reports findings, so the review session triages them, then applies, verifies and commits its fixes itself.

1. Write the review brief into `{workflow.briefs_folder}` as `<ref>-review.md`: the activation line "Use the `bmad-review` skill for this task: invoke it before doing anything else, on the diff of branch `<branch>` against `master`, with the plan file `<absolute plan path in the worktree>` as its `claims`" (a full review: no lenses named); that this is an independent review of a finished build, so it trusts nothing in the plan's own review section, and the risk the plan names under `## Auto Run Result` as its `also_consider`; that after the review it triages each finding as patch, defer or reject (a reason for each reject), applies the patches, runs the ticket's `verify` and every entry of `{workflow.merge_checks}`, commits by path on the branch, writes deferred findings into the initiative's `deferred-work.md` and the triage with the verification evidence under `## Independent review` in the plan; that its handoff is `done`, or `blocked` on an intent gap or failed verification; the same stop rule as the ticket brief; and the handoff section of `references/sessions.md` naming the ticket session, which launches it.
2. The review must run in the ticket's worktree, and a spawned session inherits the working directory of the session that spawns it. So `send_prompt` the ticket session (`messageKind: "instruction"`): launch with `spawn_session`, without `useWorktree`, with `reporting: "final"`, a session titled `Review <ref>: <ticket title>` with `model` and `effortLevel` from the `bmad-review` route and this prompt, then end its turn; when the review's `[handoff]` arrives, end its own turn with that handoff unchanged (`references/sessions.md`, "A delegate's own sessions"); when nudged before that, check the review with `get_session_status` and say whether it still works:

   ```text
   /goal bmad-review has reviewed branch <branch> of plan <plan path>, its findings are triaged, the patches verified and committed, and this session's last message is the [handoff] (done or blocked)
   Brief: <review brief path>. Read it fully before anything else.
   ```

3. `schedule_wakeup` for 2 hours and end your turn. The review's handoff reaches you as the ticket session's update; an update from it without one, while the review works, needs nothing.
4. A `blocked` review handoff (an intent gap, failed verification) is a `blocked` ticket: see below. A `done` review goes to the merge; there is no second review.

## On a `done` handoff

Merge only what you have checked: the plan's status is final and its `Verification` holds the evidence the ticket's `verify` asks for, as does its `## Independent review` after a review; in the worktree, every entry of `{workflow.merge_checks}` passes. Then in the main checkout `git merge --no-ff <branch>`, check that `tickets.py status` shows the ticket `done` on `master`, and remove the worktree and its branch. A merge conflict: `git merge --abort`, and re-drive from the new `master` with the branch named in the brief.

## On a `blocked` handoff, or a re-drive

Decide the gap yourself (auto mode). When it touches the architecture, a Winston (`bmad-agent-architect`) delegate decides it; when it touches the ticket's intent, a Sofia (`bmad-agent-po`) delegate. Write the decision, dated and marked `(auto)`, into the entry's `description` in `tickets.toml`, commit that by path on `master`, then launch a fresh ticket session whose brief names the earlier branch; keep that branch until the ticket is merged, because the new session may build from it. When a live observation overturns the premise of a decision, keep the decision and change only its mechanism, with the evidence in the same `description`. Two failed attempts on one decision send the ticket to Sofia to split or drop it.

## Handing off

When `tickets.py next <epic folder>` lists no open ticket of the epic, end your turn with one `[handoff]` to the Orchestrator, as the handoff section of your brief says: each ticket with its merge SHA (or its drop reason), the `(auto)` decisions taken during the build with the Sofia or Winston sessions that decided them, the new entries in the initiative's `deferred-work.md` since the epic's build started, and any `hitl` flag you dropped.
