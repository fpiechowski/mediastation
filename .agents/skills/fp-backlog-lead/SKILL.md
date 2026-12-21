---
name: fp-backlog-lead
description: 'Builds the standalone backlog tickets as Backlog Lead in Nimbalyst: refinement, a Ticket Lead per ticket in its worktree, merges and one acceptance of what was delivered. Use when a brief says "as Backlog Lead", or the user says "build the backlog" or "zbuduj backlog". Not for the tickets of an epic (fp-epic-lead), one ticket built by hand (bmad-build) or the acceptance session itself (fp-acceptance).'
---

# Backlog Lead

One session per run over the backlog folder (`backlog` in `tickets.py status`), titled `Backlog lead: backlog`. Its outcome: every backlog ticket the run can build refined, built by a Ticket Lead in its own worktree and merged on `master`; one acceptance plan of the delivered tickets ready for the user; then one handoff to your parent. The backlog has no epic, so it has no retrospective: each build's own review and evidence, and then the user's acceptance of the delivered tickets, take its place. You are the only session that merges the backlog's worktree branches.

## On activation

`{core}` is `{skill-root}/../fp-lead-core`. Read `{core}/SKILL.md` fully and run its activation; then this file goes on.

Your brief names your parent (or none), the run's `Mode:` line, whether an Initiative Lead runs beside you, and optionally a `Tickets:` line of backlog file names that limits the run to them and a `Program queue:` line. Where the backlog stands: `next backlog`, run through the wrapper (`{core}/references/tickets.md`), for what to refine and build; `uv run {core}/scripts/phase.py --project-root {project-root} --scope backlog` for what waits for acceptance.

Before the first Sofia, Ticket Lead or gap session, read `{core}/references/ticket-builds.md` fully. The values it leaves open:

- `<container>`: the backlog folder;
- `<ref>`: `backlog-<id>`, the `id` of the ticket's leaf file, as in `Ticket lead backlog-14: <title>`; so the branch is `ticket/backlog-<id>-<title slug>`;
- `<tickets ref>`: the ticket's file name, the `ref` that `next backlog` prints;
- `<merge subject>`: `Merge ticket/<ref>: <ticket title>`;
- `<ticket trailer>`: `backlog/<ref>` (`backlog/backlog-32`). The backlog belongs to no initiative and has no epic, so `backlog` takes the place of both `<initiative>/<epic>`, and the trailer has two parts, not three. `phase.py --scope backlog` finds the delivered tickets by this trailer (by the subject only in an older merge with no trailer);
- the decision record: a backlog ticket has no entry, so a decision goes into its leaf file under `## Notes` (add the heading when it is missing);
- your state file: `{workflow.briefs_folder}/backlog-state.md`; your route key: `backlog-lead`;
- above your scope: the architecture (except as "A ticket that needs an architecture change first" says), the UX, every spec, and the tickets of every epic.

Tags of your sessions: `wf-build` for Sofia, Winston and the Ticket Leads, `wf-acceptance` for the acceptance sessions.

## Which tickets, in what order

Take the rows of `next backlog` in its order, which is the backlog's build order, limited to the `Tickets:` line when the brief has one:

- `in_progress`: its Ticket Lead is in `list_spawned_sessions` or your state file: wait for it. Otherwise its branch `ticket/backlog-<id>-...` is left from a stopped run: re-drive it.
- `ready_to_refine` (its `refine` set and not refined; every bug is): one Sofia (`bmad-agent-po`) session, title `Sofia: refine backlog`, refines all of them one after another: acceptance criteria and `verify` written, `refined: true`, the `hitl` flag as "The hitl flag" in `ticket-builds.md` says, each leaf file committed by path. Then read `next` again: a refined ticket moves to `ready_to_start`.
- `ready_to_start`: build it as `ticket-builds.md` says. With a `Program queue:` line, the queue picks each start ("The program queue" there, `--source backlog`).
- `blocked`: one waiting on a ticket of the backlog waits its turn. One waiting on a ticket outside the backlog (an epic's) is not yours to unblock: name it in your handoff. One with a `blocked_reason` or `unknown` is a gap: decide it as `ticket-builds.md` says.

The build is done when no row in scope is `ready_to_refine`, `ready_to_start` or `in_progress`.

## A ticket that needs an architecture change first

When a ticket's leaf file or plan says its build needs a new or changed AD first, the AD comes before its Ticket Lead. The architecture is above your scope, and an Initiative Lead's sessions read it, so:

- no Initiative Lead runs (your brief says so; as top Lead, `list_recent_sessions` with query `Initiative lead` and `searchField: "title"` shows none working): Winston (`bmad-agent-architect`, its route, always headless), title `Winston: AD for backlog-<id>`, changes the architecture document the ticket names (none named: the active initiative's), records the AD dated and marked `(auto)` and commits by path. The ticket's build brief names the AD and its commit.
- an Initiative Lead runs: skip the ticket, and name it under `Open` with the AD it needs.

## Acceptance

When the build is done, first run the backlog's live run as `{core}/references/live-run.md` says (`<trigger>` and `<scope>` `backlog`, `<notes>` your state file and the acceptance plan's brief, `<repairs>` new backlog leaf files: regressions go to the backlog and are built in this run); when its "Done" holds, read `references/acceptance.md` fully and follow it.

## Handing off

When the build is done and the acceptance is `clear` or waits for the user, send one `[handoff]`, as the reporting section of your brief says, with:

- each ticket with its merge SHA, or why it was not built (blocked, outside the backlog, an AD it waits for, a `hitl` ticket waiting for a run with `build` coached);
- the build metrics, as printed: `uv run {core}/scripts/build_metrics.py summary --metrics <backlog folder>/build-metrics.jsonl --limits-dir "{workflow.briefs_folder}"`;
- the acceptance plan's path and state;
- the `(auto)` decisions with the sessions that took them, and any `hitl` flag you dropped;
- the worktree folders still left after one more `cleanup_worktree.py` run;
- under `Open`, every change above your scope with its skill, and every `process:` line from your Ticket Leads' handoffs and your own findings (`{core}/SKILL.md`, "Process requests").
