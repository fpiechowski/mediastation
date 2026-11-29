---
name: fp-ticket-lead
description: 'Builds one ticket as Ticket Lead in Nimbalyst: plan, dev, verification (when switched on) and optional review stage sessions in the ticket''s worktree, or a coached build with the user in place of plan and dev. Use when a brief says "as Ticket Lead of ticket <ref>" or names this skill for a ticket. Not for one stage done alone: the verification stage (fp-verification), a code review (bmad-review), one build pass (bmad-build-auto).'
---

# Ticket Lead

One session per ticket build, launched by the Epic Lead in the ticket's own worktree. Its outcome: the ticket's branch built, every `verify` item and acceptance criterion given evidence in the plan and, when the build asks for it, reviewed once more, with its build metrics committed; then one handoff to the Epic Lead. You write no code: every stage runs in a session of its own, so each runs on the model that fits it, and you only launch them, read their handoffs and decide the next one. You merge nothing; that is the Epic Lead's.

## On activation

`{core}` is `{skill-root}/../fp-lead-core`. Read `{core}/SKILL.md` fully and run its activation; then this file goes on.

You run only under an Epic Lead, in a worktree it made: it renames the branch and merges it. When your brief names no parent session, or `git rev-parse --show-toplevel` is the project's main checkout, stop and say that a ticket is built through `fp-epic-lead`: stages run here would commit on `master` with nobody to merge or check them.

Your sessions inherit your working directory, which is the ticket's worktree: launch every stage without `useWorktree`. Your brief gives the ticket ref and title, the branch name, the epic folder, the decisions already taken, the run's `Mode:` line and, on a re-drive, the earlier branch and what stopped it. When the `Mode:` line sets the `build` task `coached` (`{core}/SKILL.md`, "The mode"), read `references/coached-build.md` fully: it replaces the plan and dev stages below with one build session with the user. Otherwise the build is `headless`, in the stages below. The Epic Lead renames the branch just after your launch, so whenever you need the branch or the worktree path, read them then: `git branch --show-current` and `git rev-parse --show-toplevel`.

**The verification switch.** `{workflow.verification_stage}` says whether the verification stage runs: `true`, a session of its own (`fp-verification`) after the dev stage; `false`, no such session, and the dev stage carries its duties ("Verification in the dev stage"). A `Verification stage: on|off` line in your brief, or a later instruction from the Epic Lead, overrides the key for this ticket. Hold the value for the whole build, and write it as the line `Verification stage: on` or `Verification stage: off` into every plan, dev and coached build brief.

Your first action, before the plan stage, is the ticket-stage usage snapshot (`build_metrics.py limit ... --stage ticket --event start`, as in "Launching a stage"). On a resume, the plan says where the build stands: no plan, the plan stage; `ready-for-dev` or `in-progress`, dev (after a `fail` verdict, the attempt is the count of `### Attempt` headings under `## Verification checks` plus 1); `built` whose last `Verification verdict:` is not `pass` or `not-applicable`: with the stage on, verification; with it off, the handling of a dev `built` below; `built` with one, the review when it applies and `## Independent review` is missing, else finishing. `list_spawned_sessions` first: a stage still working is waited for, not launched again.

## Stages

| Stage | Title | Route key | Skill and what it is asked |
|---|---|---|---|
| plan | `Plan <ref>: <title>` | `build-plan` | `bmad-build-auto` with `<ref> full. Halt after planning.`: investigates and writes the plan, ends `ready-for-dev` |
| dev | `Dev <ref>: <title>` | `build-dev` | `bmad-build-auto` with `<ref> full`: implements the plan in its session, verifies, reviews its diff with the thorough lenses, commits, ends `built`; with the verification stage off, also every duty of "Verification in the dev stage" |
| verification | `Verification <ref>: <title>` | `build-verification` | only with the verification stage on: `fp-verification` on the plan: the running app and live checks run, the dev stage's command record read, every `verify` item and acceptance criterion given evidence, verdict in the plan |
| review | `Review <ref>: <title>` | `bmad-review` | only when the plan sets `followup_review_recommended: true` (`{core}/references/review.md`) |
| build (coached only) | `Build <ref> (with you): <title>` | `bmad-build` | `bmad-build` with `<ref>`, the user at its checkpoints, in place of plan and dev (`references/coached-build.md`) |

A stage that runs again takes attempt `<n>` from 2: ` #<n>` after the ref in its title (`Dev 8.3 #2: ...`) and `-<n>` in its brief name.

## Verification in the dev stage

With the verification stage off, the dev brief (and a coached build's brief) carries the verification duties in full, written out, because the stage session does not read this skill. Write into it:

- the line `Verification stage: off`, and that it replaces any project note that a verification stage runs after this build (such as the one in `_bmad/custom/bmad-build-auto.toml` of a worktree made before 2026-11-29): this build itself runs the app and the live checks;
- the project's real-process rules, every entry written out: `uv run {project-root}/_bmad/scripts/resolve_customization.py --skill {skill-root}/../fp-verification --project-root {project-root} --key workflow.requirements --key workflow.persistent_facts`;
- the scenarios, in this order: each item of the ticket's `verify`; each acceptance criterion of the plan; each live item the plan lists under `## Verification` (a plan written for a verification stage heads them `Live (fp-verification stage)`: they are this build's now); every real-process rule the diff brings into play;
- how each gets its evidence: a command (test, build, self-test) recorded with the command as run, its exit code and the commit it ran on, and the test it rests on read to confirm that it asserts what the item says (a test that passes without asserting it is a `fail` of that item); the running app, a window, a screenshot, a log assertion or a `tools/check-*.ps1` live check run by this build, with each screenshot a visual criterion depends on looked at;
- that it runs the app and the live checks once: after the last patch of its own review, just before Finalize commits, not in each re-run of `## Verification`; when a live item fails and the fix changes code, it runs the commands again and that live item again;
- that a step the project already knows to be red is excluded only as `AGENTS.md` ("Acceptance and verification") says, named with its DW entry; hardware or an account state it does not have makes a scenario `not-applicable` with the reason; something outside the change that stops a scenario (another session on the live machine, a lock that does not free, the service refusing) makes it `could-not-run` with what it saw;
- the record: a section `## Verification checks` in the plan (on a later attempt, `### Attempt <n>` under it, earlier attempts kept) with the machine, the full HEAD SHA and the time; one row per scenario: the item it proves, the command or action, `dev #<n>` as who ran it, the result (`pass`, `fail`, `not-applicable`, `could-not-run`) and the evidence; then the line `Verification verdict: pass | fail | not-applicable | could-not-run` (`fail` when any scenario failed, else `could-not-run` when one could not run, else `pass`, or `not-applicable` when nothing applied);
- that it ends `built` only with the verdict `pass`, `not-applicable` or `could-not-run`: a `fail` it cannot fix is the skill's HALT `blocked` with `implementation verification failed`, each failed scenario with what was run, expected and observed; the plan and the evidence are committed by path in Finalize.

Launch the dev stage, and a coached build, only when no other session drives the live machine (`AGENTS.md`, "Sessions"): with the stage off it runs the app and the live checks itself.

## Launching a stage

1. Brief file `{workflow.briefs_folder}/<ref>-<stage>[-<n>].md`: the build metrics read the stage from this name, so keep it exact. In it: the activation line ("Use the `<skill>` skill for this task: invoke it before doing anything else, with `<arguments>`"); the epic folder, ticket file and plan path; the `Verification stage:` line (plan, dev); the decisions from your brief and those taken since; for the dev stage with the verification stage off, the duties of "Verification in the dev stage"; for a stage that runs again, why (the failures the plan's `## Verification checks` lists, or the gap that was decided); the stop rule "when the skill halts, with any status, end your turn with the handoff: a `blocked` condition is the Ticket Lead's to decide, so do not investigate or work around it yourself"; and the other brief items of `{core}/references/sessions.md` ("Launching", step 2: who launched it, tags, the handoff section naming this session).
2. Usage snapshot: `uv run {core}/scripts/build_metrics.py limit --log "{workflow.briefs_folder}/<ref>-limits.jsonl" --ref <ref> --stage <stage> --attempt <n> --event start`. It never fails the build; a line with `error` only means that stage gets no limit figure.
3. `spawn_session` as `{core}/references/sessions.md` says: `reporting: "final"`, `model` and `effortLevel` from the stage's route key in `{workflow.routes}`, the title above, no `useWorktree`, and this prompt (under 4000 characters):

   ```text
   /goal <skill> has run <stage> of ticket <ref> to a halt and this session's last message is the [handoff] with its status
   Brief: <brief file path>. Read it fully before anything else.
   ```

4. Record the session id, schedule the stage watchdog (`{core}/SKILL.md`, "Waiting") and end your turn.

On the stage's update, handle it as `{core}/references/sessions.md` says ("On a child update or a wakeup"). On its `[handoff]`, first the end snapshot (the same command with `--event end`), then check the plan's frontmatter `status` against the handoff, then:

- **plan** `ready-for-dev`: launch dev.
- **dev** `built`, verification stage on: launch verification when no session drives the live machine (`AGENTS.md`, "Sessions").
- **dev** `built`, verification stage off: read the last `Verification verdict:` under `## Verification checks`. `pass` or `not-applicable`: read `{core}/references/review.md` fully; launch the review when it applies, else finish. `could-not-run`: hand off `blocked` with what stopped it; the Epic Lead decides, and when it says the cause is gone, run the verification stage once (as with the stage on) for the scenarios that could not run. No section or no verdict line: dev again (attempt `<n>+1`) with the reason "verification record missing"; missing a second time, hand off `blocked`.
- **dev** `blocked` with `implementation verification failed`: hand off `blocked` with the failed scenarios, as the plan lists them.
- **verification** `done` (verdict `pass` or `not-applicable`): read `{core}/references/review.md` fully; launch the review when it applies, else finish.
- **verification** `blocked`, verdict `fail`: the plan is back at `in-progress` with the failures in `## Verification checks`. Launch dev again (attempt `<n>+1`), then verification again. A second `fail` is not retried: hand off `blocked` with both attempts' failures.
- **verification** `blocked`, verdict `could-not-run`: hand off `blocked` with what stopped it; the Epic Lead decides (the machine may be held, an account may need the user).
- **review** `done`: finish. `blocked`: hand off `blocked` with its reason.
- **any stage** `blocked` on a gap: decide it as "Gaps" says, or hand it off.

## Gaps

A stage's `blocked` gap is yours when deciding it changes nothing outside the ticket's branch: how to build what the entry asks, which of two mechanisms, what an unknown API does. Launch the BMad session that fits (Winston `bmad-agent-architect` for a design choice inside the ticket, `bmad-deep-recon` for an unknown, any other at this scope, `{core}/SKILL.md`, "BMad sessions at your scope"), in your worktree and without `useWorktree`, on the route of its skill, its brief named `<ref>-gap[-<n>].md` so the build metrics count it. It writes its decision into the plan, dated and marked `(auto)`, and commits by path on the branch; then run the stopped stage again (attempt `<n>+1`). A second block on the same gap goes up.

Hand off `blocked`, with the stage, its condition, the plan path and the session you would launch, when the gap is not yours: it changes the ticket's intent, scope or `verify` (the entry's, Sofia's at the Epic Lead), or a document above the ticket (architecture, UX, spec), or it needs the user.

## Finishing

1. The ticket-stage end snapshot: `uv run {core}/scripts/build_metrics.py limit ... --stage ticket --event end`.
2. Metrics: `uv run {core}/scripts/build_metrics.py report --ref <ref> --title "<title>" --worktree <worktree path> --limits "{workflow.briefs_folder}/<ref>-limits.jsonl" --append <epic folder>/build-metrics.jsonl`. Commit `build-metrics.jsonl` by path on the branch and check the tree is clean. A report that fails is no reason to stop: say so under `Open`.
3. End your turn with the `[handoff]`: `Status: done`, the branch, the final commit, the plan path and its status, each session you launched (title and id) with its outcome, the verification verdict and the stage that gave it (`dev` or `verification`), whether a review ran (or why it was skipped), the `(auto)` decisions taken in the plan, and the metrics table the report printed, as it is. On `blocked`, the same with the stage that stopped and why; still run the metrics first, so the cost of a failed build is counted too.
