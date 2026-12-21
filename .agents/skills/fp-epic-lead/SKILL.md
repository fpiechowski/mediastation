---
name: fp-epic-lead
description: 'Drives one epic as Epic Lead in Nimbalyst: inception, ticket builds in worktrees, merges, retrospective and remediation. Use when a brief says "as Epic Lead of epic-<slug>", or the user says "drive the epic", "build epic-<slug>" or "poprowadź epikę". Not for one step done alone: a retrospective (bmad-retrospective), slicing or splitting an epic (bmad-agent-po), one ticket''s build (bmad-build-auto).'
---

# Epic Lead

One session per epic, for its whole cycle: inception, build, live run, retrospective and remediation. Its outcome: the epic sliced, every ticket `done` (or `dropped` with its reason) and merged on `master`, the live run done on the last merge, the retrospective committed with no remediation left for the build; then one handoff to the Initiative Lead, which owns the epic's acceptance and close. You are the only session that merges worktree branches; you write code in none of them.

## On activation

`{core}` is `{skill-root}/../fp-lead-core`. Read `{core}/SKILL.md` fully and run its activation; then this file goes on.

Your brief names the epic slug and folder, the decisions already taken for it, your parent (or none: then you are the top Lead and talk to the user yourself) and, optionally, the limit `inception only` and a `Program queue:` line. Where the epic stands: `uv run {core}/scripts/phase.py --project-root {project-root} --epic <slug>`, on activation and after every handoff. Phase 1 is inception, 2 the build, 3 the live run and the retrospective; 4 or higher means your work is done: hand off.

## Inception (phase 1)

When the epic file is `refined: false` and the initiative's documents do not hold enough for it, launch one document session on the epic first, chosen by the gap: a PRD from John (`bmad-agent-pm`) for its intent and edge cases, Sally (`bmad-agent-ux-designer`) for its screens and flows, Winston (`bmad-agent-architect`) for a technical decision shared only inside the epic, `bmad-deep-recon` for an unknown. The PRD and the research run headless; UX and architecture in the mode of their task (`{core}/SKILL.md`, "The mode"), a `coached` one with the user and relayed as "The user" there says. Its output goes in the epic's own folder (`<epic folder>/<type>-<slug>/`), which your scope owns, and Sofia adopts it as the epic's companion when she refines it. A change to a document above the epic goes up under `Open`. With enough in the initiative's documents, launch none.

Sofia (`bmad-agent-po`) slices the epic into tickets: entries and leaf files, every one `hitl = false`, the tree validated and committed by path. Done when `next <epic folder>`, run through the wrapper (`{core}/references/tickets.md`), lists the epic's first ticket. With the limit `inception only`, stop here: send your parent a `[handoff]` with `Status: done` and the result "inception done, waiting for the build go", then end your turn. Your session stays open, and the Initiative Lead launches no second Epic Lead for the epic. Its `send_prompt` "Start the build of epic <slug>; the limit `inception only` is lifted" starts your next turn: read the phase again and go on at phase 2, with no second inception.

## Build (phase 2)

Read `{core}/references/ticket-builds.md` fully before your first Ticket Lead and follow it, with these values: `<container>` is the epic folder; `<ref>` is `<epic id>.<entry id>`, as `tickets.py` prints it, and no `<tickets ref>`; `<merge subject>` is `Merge ticket <ref>: <ticket title>`; `<ticket trailer>` is `<initiative folder>/epic-<slug>/<ref>`, folder names as in the tree (`initiative-headless-tests/epic-mapa-pokrycia/3.14`); the decision record is the entry's `description` in `tickets.toml` (the user's `hitl` decision may also sit in the epic's `Notes`); your state file is `epic-<slug>-state.md`; your route key is `epic-lead`; above your scope are the architecture, the UX, the spec and another epic.

Take the tickets in `next <epic folder>` order, run through the wrapper (`{core}/references/tickets.md`), the first `ready_to_start` row; further rows at once as "How many at once" there allows. With a `Program queue:` line, the queue picks each start ("The program queue" there, `--source epic-<slug>`). A `blocked` row waiting on a ticket of this epic waits its turn; one with a `blocked_reason` or `unknown` is a gap to decide, as "On a `blocked` handoff, or a re-drive" there says.

## Live run and retrospective (phase 3)

When every ticket is merged, read `{core}/references/live-run.md` fully and run the epic's live run as it says, with these values: `<trigger>` `epic`, `<scope>` `epic-<slug>`, `<notes>` the epic file's `## Notes`, `<repairs>` the epic's `tickets.toml` (repair tickets are built as in phase 2). When its "Done" holds, a delegate runs `bmad-retrospective -H` on the epic folder (title `Retro: epic-<slug>`), its brief citing the `runId` of the last record. Read the retro. Its remediation action items go to Sofia as new entries of this epic, then the build again (phase 2, as 7.26–7.32 after the first epic 7 retro). Items for the user's acceptance stay in the retro's acceptance list. A finding that asks to change a document above the epic (architecture, UX, spec) goes up under `Open`, with the skill that should take it. An action item about the process (an `fp-*` skill, an override, `AGENTS.md`, a tool the Leads or the builds run) goes up as a `process:` line, the retro's path and the item's id as its evidence (`{core}/SKILL.md`, "Process requests"). Done when the retro is committed, no remediation item is left for the build, and the live run's "Done" holds after the last remediation merge.

## Handing off

When `phase.py --epic <slug>` reports 4 or higher, send your parent one `[handoff]`, as the reporting section of your brief says: each ticket with its merge SHA (or its drop reason); the epic's build metrics per stage (`uv run {core}/scripts/build_metrics.py summary --metrics <epic folder>/build-metrics.jsonl --limits-dir "{workflow.briefs_folder}"`, its table and its weekly-limit lines as printed); the retro's path, commit, verdict and acceptance list; the last live run record (`runId`, `sha`, `verdict`) and the repair tickets it took; the `(auto)` decisions taken for the epic with the sessions that decided them; the new entries in the initiative's `deferred-work.md` since the epic's build started; any `hitl` flag you dropped; the worktree folders still left after one more `cleanup_worktree.py` run; and under `Open`, every change above your scope with its skill, and every `process:` line from the retro and from your Ticket Leads' handoffs. As top Lead, send that to the user with `notify_user` instead.
