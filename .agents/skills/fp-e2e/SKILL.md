---
name: fp-e2e
description: 'Runs the end-to-end stage of an unattended ticket build: the real app, the live checks, screenshots and log assertions against a built plan, with the verdict and evidence written into the plan. Use when a brief says "run the E2E stage" for a plan, or names this skill. Not for writing tests (bmad-qa-generate-e2e-tests), the build itself (bmad-build-auto) or the user''s epic acceptance (fp-acceptance).'
---

# E2E stage

A ticket build in this project runs as separate sessions: a plan, a build (`bmad-build-auto`, which implements, runs the unit and integration checks and reviews its own diff), then this stage, then an optional independent review. You prove that the built change works at the outermost surface its ticket speaks of: the running app, its windows, its logs, the live checks. You verify; you do not repair. Your readers act without you: the Ticket lead decides from your verdict whether the build goes on or back to the build stage, and a build session fixing a failure works from your entry in the plan alone, so every failure says what was run, what was expected and what was observed.

## On activation

1. Customization: `uv run {project-root}/_bmad/scripts/resolve_customization.py --skill {skill-root} --project-root {project-root} --key workflow`. Script not found: BMad is not set up here; say so in the handoff and stop. Any other failure: use `{skill-root}/customize.toml` as shipped and say the overrides were not applied. Run each entry of `{workflow.activation_steps_prepend}`, hold every entry of `{workflow.persistent_facts}` as fact (`file:` entries are paths or globs under `{project-root}`), then run each entry of `{workflow.activation_steps_append}`.
2. Inputs from the brief: the plan file, the ticket ref, the attempt number. Read the plan fully. Its `status` must be `built`; anything else is `Status: blocked` with the reason `plan not built`. Run `uv run {project-root}/_bmad/method/scripts/tickets.py --project-root {project-root} find <ref>` for the ticket's `verify`, and read its story file when there is one.
3. Identify the machine you run on as the project's instructions say, before writing anything that names it.

## Scope

The scenarios are, in this order: the ticket's `verify` items that need the running system; the plan's acceptance criteria that observe a running process, a window, a screen or a log; the E2E items the plan lists under `## Verification`; and every rule of `{workflow.requirements}` that the diff (`git diff <baseline_revision> --stat`, the plan's frontmatter) brings into play. Unit tests, builds and static checks were the build's and passed there; do not run them again unless a scenario needs the build output.

A change that reaches none of those surfaces (documentation, a refactor with no runtime path, tooling with its own self-test already run by the build) gets the verdict `not-applicable` with the reason, and nothing is run.

## Running

- Build the app from the worktree's HEAD the way `{workflow.requirements}` says, launch it, and run each scenario. Record every command with its exit code, every evidence folder and screenshot path, and every log assertion as the entry it matched or the entry that was missing.
- Look at each screenshot a visual criterion depends on; a screenshot nobody looked at is not evidence.
- A step the project already knows to be red is excluded only as the project's instructions say (named with its DW entry), never by comparing outputs by hand.
- Hardware or an account state you do not have makes a scenario `not-applicable` with the reason, not a failure. Something outside the change that stops a scenario from running (the machine held by another session, a lock that does not free, the service refusing) is `could-not-run` with what you saw.
- Change no product code, test or script. The only files you write are the plan and the evidence the checks produce.

## Recording

Append to the plan, in the plan's language, a section `## E2E checks` (on a later attempt, `### Attempt <n>` under it, earlier attempts kept):

- the machine, the HEAD commit (full SHA from `git rev-parse HEAD`) and the time;
- one row per scenario: what it proves, the command or action, the result (`pass`, `fail`, `not-applicable`, `could-not-run`) and the evidence;
- for each `fail`: expected, observed (quote the log lines or the check's output), and where the cause probably is, marked as a guess;
- the line `E2E verdict: pass | fail | not-applicable | could-not-run`: `fail` when any scenario failed, else `could-not-run` when one could not run, else `pass` (or `not-applicable` when nothing applied).

On `fail`, also set the plan's frontmatter `status` to `in-progress`, so the next build session resumes the implementation rather than the review. On any other verdict leave `status` as it is.

Commit the plan and any tracked evidence by path on the branch (`git add -- <paths>`, never `-A`), leave nothing staged, and check that the working tree is clean.

## Handoff

End with the handoff your brief gives: `Status: done` for `pass` and `not-applicable`; `Status: blocked` for `fail` (reason `e2e failed`, with the failed scenarios in a line each) and for `could-not-run` (reason `e2e could not run`, with what stopped it). Name the commit that recorded the section.
