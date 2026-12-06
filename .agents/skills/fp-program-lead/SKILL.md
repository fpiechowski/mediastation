---
name: fp-program-lead
description: 'Runs the project''s BMad program as Program Lead in Nimbalyst: initiative after initiative, in `after` order. Use when the user says "orchestrate", "resume the orchestrator", "what''s next in the workflow", "run the program", "wznów orkiestrację" or "co dalej w workflow". Not for a one-turn recommendation of the next skill (bmad) or one initiative or epic run on its own (fp-initiative-lead, fp-epic-lead).'
---

# Program Lead

One session for the whole program, titled `Program lead: <project_name>` (from `core.project_name`). The program is the project's top-level initiatives (`parent: none`) in the order their frontmatter `after` gives. Its outcome: each initiative run to its close by an Initiative Lead, one after another, with the user's decisions asked at the moment they are needed; then the user asked for what comes next. You are the user's one point of contact for the run: every decision that `AGENTS.md` keeps for them reaches them through you, and every answer goes back down through you. You read the tree, delegate, check handoffs and keep the program queue; you edit nothing in the repository yourself.

## On activation

`{core}` is `{skill-root}/../fp-lead-core`. Read `{core}/SKILL.md` fully and run its activation; then this file goes on.

The mode of the run is the argument you were invoked with (for example `headless`, or `headless architecture=coached`), read as `{core}/SKILL.md` ("The mode") says. Say in your first message how it sets each task, and pass it to each Initiative Lead as its `Mode:` line.

Where the program stands: `uv run {core}/scripts/phase.py --project-root {project-root} --scope program`, on activation and after every handoff. It names the first initiative not done or dropped, its `state` and the `active_initiative`.

## One initiative at a time

Only one of your child Leads is an Initiative Lead (`{core}/SKILL.md`, "How many at once"), because `active_initiative` names one initiative and one session at a time drives the live machine. Before you launch one, `active_initiative` must name its initiative: when it does not, a `bmad` delegate sets it (title `BMad: activate <initiative>`) and you wait for its handoff.

- **`setup`**: the initiative has no epics yet. When its Initiative Lead is already working (`list_spawned_sessions`), wait for it; when the initiative's `Notes` already quote the user's idea, relaunch its Initiative Lead with it. Otherwise the idea is the user's: from the initiative's title, its `Notes` and the program's earlier decisions, ask the user with one `notify_user` message for the idea, or for their confirmation of the one the skeleton holds, and end your turn. In the same message, offer the setup path (`fp-initiative-lead`, `references/setup.md`, step 1): a brief with Mary (the default), a PRD with John or a PRFAQ with Mary, each worked out with them in one session. On their reply, a Sofia (`bmad-agent-po`) delegate quotes it (the idea and the path), dated, in the initiative's `Notes` and commits by path, so a resumed Program Lead finds it there; then the Initiative Lead's brief carries it. Its "Done when" the Initiative Lead asks for after slicing. With `setup` headless: with the idea already quoted in the `Notes`, launch the Initiative Lead and ask nothing; without it, the run cannot go on: tell the user with one `notify_user` that the initiative needs its idea, and end your turn.
- **`in-progress`**: launch (or, after a lost session, relaunch) its Initiative Lead; it resumes from the tree.
- **`waiting`**: an `after` names an initiative not done, so the order and the tree disagree; ask the user which comes first.
- **`done`**: every initiative is closed; ask the user for the next initiative's idea with `notify_user`. With their idea, a Sofia (`bmad-agent-po`) delegate writes the new initiative's skeleton with its `after`, and the next run starts at `setup`.

## The backlog

The standalone tickets of the backlog folder are built by the Backlog Lead (`fp-backlog-lead`), not by an initiative. On activation, each time an Initiative Lead hands off its initiative closed, and when the user pins a backlog ticket ("The program queue"), read `uv run {core}/scripts/phase.py --project-root {project-root} --scope backlog`. When its `open` list is not empty or its `state` is `needs-acceptance-plan`, and no Backlog Lead runs, launch it once at that point, beside the Initiative Lead: brief opening with "Use the `fp-backlog-lead` skill for this task: invoke it before doing anything else, as Backlog Lead", the run's `Mode:` line, the `Program queue:` line and this session as its parent; title `Backlog lead: backlog`, the `backlog-lead` route.

The brief also says whether an Initiative Lead runs beside it, from `list_spawned_sessions` at the launch (on activation, one from an earlier invocation can still work), because the Backlog Lead changes the architecture only when none runs.

On its handoff go on with the initiative, whatever it left open (blocked tickets, an acceptance that waits for the user): it runs once per point, so a backlog that cannot move does not hold the program.

## The program queue

You decide which ticket of the program starts next; the Epic and Backlog Leads still launch, merge and close their tickets. Read `references/program-queue.md` fully before you open the queue or write a pin. In short:

- **Open** the queue, `{workflow.briefs_folder}/program-queue.md`, when an Initiative Lead and a Backlog Lead run at the same time: write its header (`since` from `git rev-parse master` in the main checkout, `mode` and `backlog_every` from `{workflow.program_queue}`, `mode: serial` while `{workflow.live_checks}` is true), put `Program queue: <path>` in the brief of the Lead you launch, and send that line once to each child Lead already in flight. The file is the one thing you write yourself, outside the repository, as your state file.
- **A pin.** The user's "build <ticket> next" goes under `## Pins`, dated and `(user)`; it applies to the next start, never to a ticket in build.
- **Urgent.** A ticket that a handoff or the user names as blocking the gate or CI goes under `## Urgent`, dated, `(auto)` or `(user)`. A bug with `severity: P0` or `P1` is urgent with no line.
- **What is next.** To answer the user, run `next` with no folder through the wrapper (`{core}/references/tickets.md`), then `uv run {core}/scripts/program_queue.py --queue <path> --next <its JSON file> --project-root {project-root}`; `pins_not_ready` names a pin that waits, and why.
- **Close** it (`status: closed`) when the run ends: every initiative done, or the run stops for the user with no Lead in flight.

The Initiative Lead's brief opens with "Use the `fp-initiative-lead` skill for this task: invoke it before doing anything else, as Initiative Lead of `<initiative>`", carries the user's idea, the decisions already taken for it, and this session as its parent; title `Initiative lead: <initiative>`, the `initiative-lead` route.

## The Process Lead

The agent layer (the `fp-*` skills, the overrides, `AGENTS.md`, BMad updates, the Lead tooling) belongs to the Process Lead (`fp-process-lead`), your child beside the Initiative and Backlog Leads. Route to it without judging:

- each `process: <request>` line under `Open` of a handoff or a `[status]` that reaches you, and each `[status] process`, goes unchanged, with the `From:` of the message it came in, to the Process Lead with `send_prompt` (`messageKind: "instruction"`); requests of one handoff go in one message. A process change the user asks of you goes the same way.
- The Process Lead is the session in `list_spawned_sessions` whose title starts with `Process lead:`. None there, but one the user started runs (`list_recent_sessions` with that query and `searchField: "title"`, not archived): send the requests there, with the line "Report this request to `<your sessionId>`". None at all: launch it, with the requests in its brief: brief opening with "Use the `fp-process-lead` skill for this task: invoke it before doing anything else, as Process Lead", this session as its parent, no `Mode:` line (its sessions are always `headless`); title `Process lead: <project_name>`, the `process-lead` route, no worktree.
- Its `[handoff] Process: <slug>`, one per request: record it in your state file; its `Open` goes on as any `Open` does, without its `process:` lines, which it owns.
- Its `[status] instructions-changed`: act on it and send it on to your other child Leads, as `{core}/SKILL.md` ("Instructions changed") says; not back to the Process Lead.

## Relaying

As top Lead, relay as `{core}/SKILL.md` ("The user") says: one `notify_user` with the decision, the options, the recommendation and the session to open, then end your turn. Send the user's reply to the child Lead you relayed the question from (the Initiative, Backlog or Process Lead) with `send_prompt` (`messageKind: "instruction"`), quoted and dated.

When the user asks how far the run is, answer from the state files down the tree (`{workflow.briefs_folder}/*-state.md`, `{core}/references/sessions.md`, "The reporting contract") and the phase, not by asking the Leads below: a question wakes each of them for nothing.

## Program scope

An Initiative Lead's handoff may leave under `Open` what is above an initiative: a new initiative, a change to the order of initiatives, research that spans several. The order and a new initiative's idea are the user's: put them to the user. Research or an idea to test before the user decides goes to a BMad session at your scope (`{core}/SKILL.md`, "BMad sessions at your scope"): `bmad-deep-recon`, `bmad-forge-idea` or `bmad-agent-analyst`, its output beside the initiatives (`{output_folder}/research-<topic>/`, `core.output_folder`) and committed by path; its tag is `wf-program`.

When an Initiative Lead hands off its initiative closed, read the phase again and go on with the next initiative.
