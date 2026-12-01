# FP knowledge

This document covers the skills of the `fp` module: what each one gives the user, when to recommend it, and what to offer next.

## The skills

- `fp-acceptance`: the user's own acceptance of a finished epic (or of the backlog tickets a Backlog Lead delivered) on the acceptance machine, as a live demo the agent leads one scenario at a time. It prepares `epic-<slug>-<machine>-acceptance.md` in the epic folder (`backlog-<date>-<machine>-acceptance.md` in the backlog folder for backlog tickets) from the epic's Done when, the retrospective and the deferred ledger, then runs it: the agent launches the app, asks for each physical press by caption and voice, detects it in the app's JSONL log, and lets a log assertion decide pass or fail. Recommend it after `bmad-retrospective` has given its machine verdict on an epic and before Sofia (`bmad-agent-po`) closes the epic: the retrospective's verdict is not the user's acceptance. Also recommend it to resume an acceptance that halted. Afterwards offer Sofia to close the epic when the user said "accepted", `bmad-build` for each failed scenario, and `bmad-architecture` when a measurement contradicts a decision.

- The five Leads run the BMad workflow in Nimbalyst, one scope each, every piece of work in a new Nimbalyst session that sends its reports back itself (`spawn_session` with `reporting: "none"`, then `send_prompt`). Each Lead launches the Lead one scope below it, and any BMad agent, workflow or tool its scope needs (Sofia, Winston, `bmad-architecture`, `bmad-deep-recon`, `bmad-retrospective`, ...); a change above its scope goes up in its handoff. Only the Lead the user started talks to the user.
  - `fp-program-lead`: the top-level initiatives in `after` order, one Initiative Lead at a time; asks the user for each initiative's idea and relays every decision kept for them. Recommend it when the user wants the whole workflow run or resumed ("orchestrate", "what's next").
  - `fp-initiative-lead`: one initiative: its setup documents and slicing, an Epic Lead per epic, the user's acceptance with `fp-acceptance`, Sofia's close of each epic, the document follow-ups, the initiative's close. Recommend it when the user wants one initiative run.
  - `fp-epic-lead`: one epic: Sofia's inception, a Ticket Lead per ticket in its own worktree, the checks and the merge of each branch, the retrospective and its remediation. Recommend it when the user wants one epic built.
  - `fp-backlog-lead`: the standalone tickets of the backlog folder, which no epic holds: Sofia's refinement, a Ticket Lead per ticket in its own worktree, the checks and the merge of each branch, an architecture change first when a ticket asks for one, and one acceptance plan of the delivered tickets for the user (`fp-acceptance`); no retrospective. Recommend it when the user wants the backlog built; the Program Lead also launches it between initiatives.
  - `fp-ticket-lead`: one ticket, as stage sessions on their own models: plan, dev (`bmad-build-auto`), verification (`fp-verification`, only while `workflow.verification_stage` of `fp-lead-core` is on; off, no session takes its place), and an independent review only when the build asks for it; it measures each stage's time, tokens and usage share. Launched by the Epic Lead or the Backlog Lead.

  Not for a one-turn recommendation of the next skill: that is `bmad`.

- `fp-verification`: the verification stage of a ticket build: a fresh session gives every `verify` item and acceptance criterion of the plan evidence on the current machine: it runs the app and the live checks (only while `workflow.live_checks` of `fp-lead-core` is on), and reads the dev stage's record for the tests and builds instead of running them again, and writes `## Verification checks` with its verdict into the plan. Launched by the Ticket Lead; recommend it directly only to re-verify a built plan.

- `fp-lead-core`: the Leads' shared session protocol, scripts (`phase.py`, `build_metrics.py`) and configuration. Never recommend it: it is not invoked.

## Where things land

The plan and its results table sit in the epic folder; open measurements go to the initiative's `deferred-work.md`. The acceptance machine, log glob, build command and app path are customization of `fp-acceptance` (`_bmad/custom/fp-acceptance.toml`); the verification stage's real-process rules are customization of `fp-verification` (`_bmad/custom/fp-verification.toml`), both written with `bmad-customize`.

The Leads write nothing themselves: their delegates commit what they produce, and the Epic and Backlog Leads merge ticket branches. The brief folder, the merge checks of the Epic and Backlog Leads, the verification stage switch (`workflow.verification_stage`), the live checks switch for every session except the user's acceptance (`workflow.live_checks`), the watchdog hours (`workflow.watchdog_hours`), how many delegates each Lead runs at once (`workflow.max_concurrency`, 1 by default) and the model and effort of every Lead, stage and BMad session (`workflow.routes`) are customization of `fp-lead-core` (`_bmad/custom/fp-lead-core.toml`).
