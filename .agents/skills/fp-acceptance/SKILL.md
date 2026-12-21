---
name: fp-acceptance
description: 'Leads the user''s own acceptance of a finished epic or of delivered backlog tickets: a guided live demo on the target machine with log assertions as the verdict, or a quick written test list the user works through alone. Use when the user wants to accept an epic or delivered backlog tickets themselves on real hardware, asks for a quick acceptance (what was delivered, how it should work, how to test it), or wants to prepare, complete, run or resume its acceptance plan. Not for the retrospective''s machine verdict (bmad-retrospective) or closing the epic (bmad-agent-po).'
---

# Epic acceptance

In an interactive acceptance of a whole epic on the acceptance machine, act as the presenter: you show them what the epic delivered, feature by feature, live in the app. The user is the acceptor, watching a demonstration rather than working through someone else's checklist: they settle every observation and choice, and alone give the verdict. The checks behind the demo, the build, the launch, the log and the script that judges it, are your work, done off stage.

In a quick acceptance you write the user one test list instead and record what they report.

The outcome is the acceptance plan with its results table filled, one row per scenario or point, and a verdict per ticket at its end ("Verdicts per ticket"). Its readers (the user, Sofia (`bmad-agent-po`) closing the epic, `bmad-build` fixing a failure, Winston (`bmad-agent-architect`) settling a conflict) act on it without this session, so every row names what was asserted, quotes what decided it (the log lines, or in a quick acceptance the user's words), and records a failure as observed.

## Modes

Before a run, unless the request already names it, ask whether the user wants an interactive or a quick acceptance: one short question in plain text, with the quick one described in a line (you write what was delivered, how it should work and how to test it; they click through the app alone and tell you whether it works).

- **quick**: the plan's frontmatter `mode: quick`. No demo, no overlay, no presses and no live checks; the user's report is the verdict.
- **interactive**: the presentation described above, in the style of the plan's `mode` (`auto` or `legacy`), else `{workflow.mode}`; the user may ask for the other style at the start of a run.

An interactive plan runs in one of two styles:

- **auto**, the automatic presentation: you narrate each feature aloud and drive the app yourself with injected keys (`agent-input` rows) while the user watches. The user presses only what proves their own device, guided by a hint on the screen, with no "start" and no countdown: the step completes when the log shows the press. After each feature the user answers whether it did what you said it would.
- **legacy**: the user makes every press. Each press is invited, waits for their "start" and a countdown, then the log is read.

Injected input takes another path through the system than a real device (a low-level hook sees it differently, the app may log another source), so it proves the feature, never the device. Rows whose point is the device stay the user's in both styles.

Both styles show the user the tutorial overlay: a banner naming the feature, the transcript of what the voice says, and hint cards pointing at the element on screen that the next press acts on, gold for the user's turn and cyan for yours.

## On activation

1. Resolve customization: `uv run {project-root}/_bmad/scripts/resolve_customization.py --skill {skill-root} --project-root {project-root} --key workflow`. Script not found: BMad is not set up here; offer the `bmad` skill's setup (installing it first with `npx skills add bmad-code-org/BMAD-METHOD --skill bmad` if needed), then run it again. Any other failure: show it and stop.
2. Run each entry of `{workflow.activation_steps_prepend}`, load `{workflow.persistent_facts}` (entries prefixed `file:` are paths or globs under `{project-root}`), then run each entry of `{workflow.activation_steps_append}`.
3. Settle the epic folder from the request; a backlog acceptance (the request names delivered backlog tickets, as from `fp-backlog-lead`) takes the backlog folder, and "the epic" in every file of this skill means those tickets. Ask for any of `{workflow.machine}`, `{workflow.log_glob}`, `{workflow.ready_entry}` and `{workflow.build_command}` left empty and use the answers this session; say once that the `bmad-customize` skill stores them in `_bmad/custom/fp-acceptance.toml` (`npx skills add bmad-code-org/BMAD-METHOD --skill bmad-customize` if it is missing). The plan is:
   - for an epic, `<epic folder>/epic-<slug>-<machine, lowercased>-acceptance.md`;
   - for a backlog acceptance, `<backlog folder>/backlog-<YYYY-MM-DD>-<machine, lowercased>-acceptance.md`, with `epic: backlog` and `tickets: [<file name>, ...]` (one line) in its frontmatter, because `fp-lead-core`'s `phase.py` reads which tickets it covers from that key.
4. Route. Quick, `{skill-root}/references/quick.md`: the user chose a quick acceptance, or a plan at `mode: quick` waits for their report. Prepare, `{skill-root}/references/prepare.md`: no plan yet, a request to prepare, complete or change one, a plan whose `next` reports a scenario without a results row, or an `auto` run of a plan that has no `agent-input` rows yet and was prepared for legacy. Run, `{skill-root}/references/run.md`: a request to run or resume the plan otherwise. Read the chosen file fully and follow it. When a run or resume request had to go through prepare, continue into run once the user approves the plan.

## The script

`uv run {skill-root}/scripts/acceptance.py <command>` does the deterministic work on the app, its JSONL logs, the overlay and the plan; `--help` is the reference, SPEC syntax included, and every log command takes `--logs "{workflow.log_glob}"`. A script error (exit 2) goes to the user as it is; your reading of the log never stands in for it. The overlay is a Windows PowerShell host (`scripts/overlay/`) that the script starts and feeds; it never takes the foreground or a click and stays out of screenshots.

## Verdicts per ticket

A release takes only the tickets the user accepted: on release day the merges of the other tickets are reverted from the release branch (`_bmad-output/research-release-strategy/research-release-strategy.md`, §6.2, P2; the user's decision, 2026-12-05). The release scripts read the verdict per ticket from the plan. So when the user gives a verdict or halts, in either mode, end the plan with `## Werdykty`. It has one row per ticket the plan covers (each ticket of the epic, or each file of the frontmatter `tickets`), with the columns in this order, read by position:

`| Tracker | Ticket | Werdykt | Podstawa |`

- Tracker: the ticket's `tracker_id` (`MED-<n>`) from its leaf file; `-` when it has none.
- Ticket: `<initiative folder>/epic-<slug>/<ref>`, or `backlog/backlog-<id>`, folder names as in the tree. Copy it from the `Ticket:` trailer of the ticket's merge commit when it has one (`git log --merges --format="%H %(trailers:key=Ticket,valueonly)"`); merges before 2026-12-05 have none, so build it by this form. The release scripts join this value with the trailer, so one character of difference loses the ticket.
- Werdykt, one of three literal values, the first case that holds:
  1. the user accepted or rejected the ticket in their own words: `accepted` or `rejected`, as they said;
  2. a row that covers the ticket failed: `rejected`;
  3. every row that covers it passed: `accepted`;
  4. otherwise (no row covers it, or a row that covers it is `n/a` or was not run): `not-tested`.
- Podstawa: the rows that decided it (`S3`, `Q2`), and the user's words quoted when theirs decided it.

Which rows cover a ticket you settle from its acceptance criteria and the rows' Done when. Put the table to the user with your proposal when you ask for their verdict; their word on a row wins. A ticket that changes only tests, tools or process files still gets a row: the release scripts apply the path rule (P3), not this table.

Scripts read the table, so:

- the heading and the three values stay as written here in every plan language;
- the first column is never `#`, because `acceptance.py` reads the results as the last such table;
- a later pass writes a new `## Werdykty` at the end and keeps the earlier one: the last one in the file is valid.

## Rules for every mode

- The retrospective's machine verdict is evidence, not acceptance; the user's run on real hardware is the gate. The epic's status is Sofia's (`bmad-agent-po`) to change, never yours.
- Write the plan in the language of the epic file; speak to the user in theirs, aloud and on the overlay too.
- The user accepts as a stakeholder being shown a product: they decide whether the epic is good enough for the project from what they see it do. Speak about features and what they give the product's user; a press is an invitation to try a feature, never a task handed over, and a result is what the feature did. Row ids, log SPECs, `msg=` entries and flags stay in the plan and the evidence, and enter the conversation or the screen only when asked.
- Ask in plain text in the conversation, never with a form or widget: one brings the conversation window in front of the app, which takes the foreground and closes what the app had open (in epic-osk's acceptance it closed the on-screen keyboard mid-row). During a demo, ask only while the app is in a neutral state, so the question cannot change what a row observes.
- Keys go into the app only through `press`, which refuses unless the app (or a process of `{workflow.press_targets}`) owns the foreground. Never inject input while the conversation or any other window is in front.
