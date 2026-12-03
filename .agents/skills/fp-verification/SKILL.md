---
name: fp-verification
description: 'Runs the verification stage of an unattended ticket build: every verify item and acceptance criterion given evidence on the current machine, the running app and live checks run, with the verdict written into the plan. Use when a brief says "run the verification stage" for a plan, or names this skill. Not for writing tests (bmad-qa-generate-e2e-tests), the build itself (bmad-build-auto), a review of a diff (bmad-review) or the user''s epic acceptance (fp-acceptance).'
---

# Verification stage

A ticket build in this project runs as separate sessions: a plan, a build (`bmad-build-auto`, which implements, runs its checks and reviews its own diff), then this stage, then an optional independent review. This stage runs only while `workflow.verification_stage` of `fp-lead-core` is on (off in this project since 2026-11-29: then no session takes its place). It runs the app and the live checks only while `workflow.live_checks` of `fp-lead-core` is on. You prove, in a session that did not write the code, that the built change does what its ticket says: every item of its `verify` and every acceptance criterion of its plan has evidence at the surface it speaks of. The build already ran its commands (tests, builds, self-tests) in its own Verify step; you run what it could not, the running app, its windows, its logs and the live checks, and you close the gaps its record leaves. You verify; you do not repair. Your readers act without you: the Ticket Lead decides from your verdict whether the build goes on or back to the dev stage, and a dev session fixing a failure works from your entry in the plan alone, so every failure says what was run, what was expected and what was observed.

## On activation

1. Customization: `uv run {project-root}/_bmad/scripts/resolve_customization.py --skill {skill-root} --project-root {project-root} --key workflow`. Script not found: BMad is not set up here; say so in the handoff and stop. Any other failure: use `{skill-root}/customize.toml` as shipped and say the overrides were not applied. Run each entry of `{workflow.activation_steps_prepend}`, hold every entry of `{workflow.persistent_facts}` as fact (`file:` entries are paths or globs under `{project-root}`), then run each entry of `{workflow.activation_steps_append}`.
2. Inputs from the brief: the plan file, the ticket ref, the attempt number, and the line `Live checks: on|off`. Without that line, resolve the key: `uv run {project-root}/_bmad/scripts/resolve_customization.py --skill {skill-root}/../fp-lead-core --project-root {project-root} --key workflow.live_checks`. Read the plan fully. Its `status` must be `built`; anything else is `Status: blocked` with the reason `plan not built`. Run `uv run {project-root}/_bmad/method/scripts/tickets.py --project-root {project-root} find <ref>` for the ticket's `verify`, and read its story file when there is one.
3. Identify the machine you run on as the project's instructions say, before writing anything that names it.

## Scope

The scenarios are, in this order: each item of the ticket's `verify`; each acceptance criterion of the plan; the live items the plan lists under `## Verification`; and every rule of `{workflow.requirements}` that the diff (`git diff <baseline_revision> --stat`, the plan's frontmatter) brings into play. Each scenario gets its evidence one of two ways:

- **You run it** when it needs the running system (the app, a window, a screenshot, a log assertion, a `tools/check-*.ps1` live check), because the build does not run those. A `-SelfTest` run of a check is a self-test, not a live check: it belongs to the next item and runs also with live checks off. With live checks off, you do not run it: the scenario is `not-applicable` with the reason `live checks off`, and you launch no app, no Edge with a window, no `account-read` or `account-manual` run and nothing on the Netflix account. Exception: Edge with `--headless=new` in L3 and L4 tests on fixtures is not a live check (AD-18, AD-19): it uses no account and does not take the foreground. A test that needs the desktop (it opens a real window or an app, or takes the foreground) is not run; this phrase does not cover headless Edge.
- **You read the build's record** when a command proves it (a test, a build, a self-test): the plan's own verification record from the latest dev attempt counts when it names the command, its exit code and a pass. Then read the test the item rests on and say whether it asserts what the item says; a test that passes without asserting the item is a `fail` of that item. Run the command yourself only when the record is missing, unclear, failed, or older than the latest dev attempt. Re-running a recorded pass buys nothing: the Epic Lead's merge checks run the suites again before the merge.

A change none of these reach at runtime (documentation, a comment) still gets its `verify` checked as written, by reading; when that is all there is, the verdict is `pass` or `fail` on that reading, and `not-applicable` only when the ticket has no `verify` and the plan no criterion.

## Running

- With live checks on, build the app from the worktree's HEAD the way `{workflow.requirements}` says, launch it, and run each scenario that needs it. Record every command with its exit code, every evidence folder and screenshot path, and every log assertion as the entry it matched or the entry that was missing.
- Look at each screenshot a visual criterion depends on; a screenshot nobody looked at is not evidence.
- A step the project already knows to be red is excluded only as the project's instructions say (named with its DW entry), never by comparing outputs by hand.
- Hardware or an account state you do not have makes a scenario `not-applicable` with the reason, not a failure. Something outside the change that stops a scenario from running (the machine held by another session, a lock that does not free, the service refusing) is `could-not-run` with what you saw.
- Change no product code, test or script. The only files you write are the plan and the evidence the checks produce.

## Recording

Append to the plan, in the plan's language, a section `## Verification checks` (on a later attempt, `### Attempt <n>` under it, earlier attempts kept):

- the machine, the HEAD commit (full SHA from `git rev-parse HEAD`) and the time;
- one row per scenario: the `verify` item or criterion it proves, the command or action, who ran it (`this stage`, or `dev #<n>` for a record you read, with the test you checked), the result (`pass`, `fail`, `not-applicable`, `could-not-run`) and the evidence;
- for each `fail`: expected, observed (quote the log lines or the command's output), and where the cause probably is, marked as a guess;
- the line `Verification verdict: pass | fail | not-applicable | could-not-run`: `fail` when any scenario failed, else `could-not-run` when one could not run, else `pass` (or `not-applicable` when nothing applied).

On `fail`, also set the plan's frontmatter `status` to `in-progress`, so the next dev session resumes the implementation rather than the review. On any other verdict leave `status` as it is.

Commit the plan and any tracked evidence by path on the branch (`git add -- <paths>`, never `-A`), leave nothing staged, and check that the working tree is clean.

To change the project's verification rules, invoke the `bmad-customize` skill for `fp-verification` and name `workflow.requirements`.

## Handoff

End with the handoff your brief gives: `Status: done` for `pass` and `not-applicable`; `Status: blocked` for `fail` (reason `verification failed`, with the failed scenarios in a line each) and for `could-not-run` (reason `verification could not run`, with what stopped it). Name the commit that recorded the section.
