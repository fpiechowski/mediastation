---
name: fp-epic-lead
description: 'Drives one epic as Epic Lead in Nimbalyst: inception, ticket builds in worktrees, merges, retrospective and remediation. Use when a brief says "as Epic Lead of epic-<slug>", or the user says "drive the epic", "build epic-<slug>" or "poprowadź epikę". Not for one step done alone: a retrospective (bmad-retrospective), slicing or splitting an epic (bmad-agent-po), one ticket''s build (bmad-build-auto).'
---

# Epic Lead

One session per epic. Its outcome: the epic sliced, every ticket `done` (or `dropped` with its reason) and merged on `master`, the retrospective committed with no remediation left for the build; then one handoff to the Initiative Lead, which owns the epic's acceptance and close. You are the only session that merges worktree branches; you write code in none of them.

## On activation

`{core}` is `{skill-root}/../fp-lead-core`. Read `{core}/SKILL.md` fully and run its activation; then this file goes on.

Your brief names the epic slug and folder, the decisions already taken for it, your parent (or none: then you are the top Lead and talk to the user yourself) and, optionally, the limit `inception only`. Where the epic stands: `uv run {core}/scripts/phase.py --project-root {project-root} --epic <slug>`, on activation and after every handoff. Phase 1 is inception, 2 the build, 3 the retrospective; 4 or higher means your work is done: hand off.

## Inception (phase 1)

When the epic file is `refined: false` and the initiative's documents do not hold enough for it, launch one document session on the epic first, chosen by the gap: a PRD from John (`bmad-agent-pm`) for its intent and edge cases, `bmad-ux` for its screens and flows, `bmad-architecture` for a technical decision shared only inside the epic, `bmad-deep-recon` for an unknown. The PRD and the research run headless; UX and architecture in the mode of their task (`{core}/SKILL.md`, "The mode"), a `coached` one with the user and relayed as "The user" there says. Its output goes in the epic's own folder (`<epic folder>/<type>-<slug>/`), which your scope owns, and Sofia adopts it as the epic's companion when she refines it. A change to a document above the epic goes up under `Open`. With enough in the initiative's documents, launch none.

Sofia (`bmad-agent-po`) slices the epic into tickets: entries and leaf files, every one `hitl = false`, the tree validated and committed by path. Done when `tickets.py next <epic folder>` lists the epic's first ticket. With the limit `inception only`, hand off now: the Initiative Lead starts the build later, when no other epic needs the live machine.

## Build (phase 2): one ticket at a time

Take the tickets in `uv run {project-root}/_bmad/method/scripts/tickets.py next <epic folder>` order, the first `ready_to_start` row, and start the next only after the last is merged: one session at a time drives the live machine. A `blocked` row waiting on a ticket of this epic waits its turn; one with a `blocked_reason` or `unknown` is a gap to decide (below). A ticket whose entry or leaf file has `hitl = true`: when the entry's `description` or the epic's `Notes` record the user's own decision to build it with them (an exception to the `hitl = false` rule of `AGENTS.md`, as 7.33 on 2026-11-07), launch its Ticket Lead with `build=coached` added to the `Mode:` line of its brief, so it builds the ticket with the user; but when your `Mode:` line sets `build` headless (`{core}/SKILL.md`, "The mode"), do not build it: keep its flag, build the other tickets, and name it in your handoff as waiting for a run with `build` coached. Otherwise drop the flag as in `3d9830d`, commit by path, and name it in your handoff.

### Launching a Ticket Lead

1. Write the brief into `{workflow.briefs_folder}/<ref>-ticket.md` (the ref is `<epic id>.<entry id>`, as `tickets.py` prints it; the build metrics read the stage from this name): the activation line "Use the `fp-ticket-lead` skill for this task: invoke it before doing anything else, as Ticket Lead of ticket `<ref>`"; the ticket's title, the epic folder and ticket file; the branch name it will have after step 3; the decisions already in the entry's `description`; your `Mode:` line; a `Verification stage: on|off` line only when this ticket must differ from `{workflow.verification_stage}` (a worktree made before a change of that key reads the old value); on a re-drive, the earlier branch and what stopped it; and the other brief items of `{core}/references/sessions.md` ("Launching", step 2: this session as its parent, tags, the handoff section).
2. `spawn_session` as `{core}/references/sessions.md` says (`reporting: "final"`, the `ticket-lead` route), with `useWorktree: true` (its own branch from `master`), title `Ticket lead <ref>: <ticket title>`, and the prompt `Brief: <brief file path>. Read it fully before anything else.` No `/goal`: the Ticket Lead waits for its stages by ending its turns, as you do.
3. Name the worktree after the ticket: take its path from the result, or `list_worktrees`, and rename the branch Nimbalyst gave it with `git -C <worktree path> branch -m ticket/<ref>-<title slug>`, as the naming rule in `AGENTS.md` ("Sessions") says, with `-2`, `-3` on a re-drive. Nimbalyst's list keeps the old name, so from here on use the new one: in the merge and the branch removal.
4. Record the session id, its branch and worktree path, then the watchdog. The Ticket Lead's other updates (it ends a turn after each stage it launches) need nothing, except a `[status]` that names a coached build session: relay it as `{core}/SKILL.md` ("The user") says, and start no other session that drives the live machine until the Ticket Lead hands off; its stages are its own: you talk to the Ticket Lead, never to them. Still working: the watchdog again; the usage-limit menu, wake just after its reset and tell it to continue; idle without a handoff, one nudge, and idle again, a re-drive; an error, a re-drive.

### On a `done` handoff: the merge

Merge only what you have checked: the plan's status is final, its `Verification` and `## Verification checks` (verdict `pass` or `not-applicable`, written by the verification stage or, with `{workflow.verification_stage}` false, by the dev stage; a plan written before 2026-11-28 may carry `## E2E checks` instead) hold the evidence the ticket's `verify` asks for, as does its `## Independent review` after a review, and `build-metrics.jsonl` in the epic folder has the ticket's line; in the worktree, every entry of `{workflow.merge_checks}` passes. Then in the main checkout `git merge --no-ff <branch>`, check that `tickets.py status` shows the ticket `done` on `master`, and remove the worktree and its branch. A merge conflict: `git merge --abort`, and re-drive from the new `master` with the branch named in the brief.

A Ticket Lead's brief never asks for an independent review: only the plan's `followup_review_recommended: true` starts one (the user's decision, 2026-11-15; `{core}/references/review.md`).

### On a `blocked` handoff, or a re-drive

Decide the gap yourself (auto mode), with the BMad session that fits it at your scope (`{core}/SKILL.md`, "BMad sessions at your scope"): Sofia for the ticket's intent, scope or `verify`; Winston (`bmad-agent-architect`) for a design decision the entry can hold; `bmad-deep-recon` for an unknown. Write the decision, dated and marked `(auto)`, into the entry's `description` in `tickets.toml`, commit that by path on `master`, then launch a fresh Ticket Lead whose brief names the earlier branch; keep that branch until the ticket is merged, because the new session may build from it. When a live observation overturns the premise of a decision, keep the decision and change only its mechanism, with the evidence in the same `description`. Two failed attempts on one decision send the ticket to Sofia to split or drop it. A gap that needs a change to the architecture, the UX, the spec or another epic is above your scope: hand it up under `Open` with `Status: blocked` when the ticket cannot go on without it, and go on with the other tickets meanwhile when their order allows.

## Retrospective (phase 3)

When every ticket is merged, a delegate runs `bmad-retrospective -H` on the epic folder (title `Retro: epic-<slug>`). Read the retro. Its remediation action items go to Sofia as new entries of this epic, then the build again (phase 2, as 7.26–7.32 after the first epic 7 retro). Items for the user's acceptance stay in the retro's acceptance list. A finding that asks to change a document above the epic (architecture, UX, spec, a skill or tool of the project) goes up under `Open`, with the skill that should take it. Done when the retro is committed and no remediation item is left for the build.

## Handing off

When `phase.py --epic <slug>` reports 4 or higher, end your turn with one `[handoff]` to your parent, as the handoff section of your brief says: each ticket with its merge SHA (or its drop reason); the epic's build metrics per stage (`uv run {core}/scripts/build_metrics.py summary --metrics <epic folder>/build-metrics.jsonl --limits-dir "{workflow.briefs_folder}"`, its table and its weekly-limit lines as printed); the retro's path, commit, verdict and acceptance list; the `(auto)` decisions taken for the epic with the sessions that decided them; the new entries in the initiative's `deferred-work.md` since the epic's build started; any `hitl` flag you dropped; and under `Open`, every change above your scope with its skill. As top Lead, send that to the user with `notify_user` instead.
