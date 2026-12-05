---
name: fp-ticket-lead
description: 'Builds one ticket as Ticket Lead in Nimbalyst: plan, dev, verification (when switched on) and optional review stage sessions in the ticket''s worktree, or a coached build with the user in place of plan and dev. Use when a brief says "as Ticket Lead of ticket <ref>" or names this skill for a ticket. Not for one stage done alone: the verification stage (fp-verification), a code review (bmad-review), one build pass (bmad-build-auto).'
---

# Ticket Lead

One session per ticket build, launched by the Epic Lead or the Backlog Lead in the ticket's own worktree; below, "the Epic Lead" is whichever of them launched you, and for a backlog ticket "the epic folder" is the backlog folder. Its outcome: the ticket's branch built, its evidence in the plan (the dev stage's tests and builds; with the verification stage on, also that stage's verdict) and, when the build asks for it, reviewed once more, with its build metrics committed; then one handoff to the Epic Lead. You write no code: every stage runs in a session of its own, so each runs on the model that fits it, and you only launch them, read their handoffs and decide the next one. You merge nothing; that is the Epic Lead's.

## On activation

`{core}` is `{skill-root}/../fp-lead-core`. Read `{core}/SKILL.md` fully and run its activation; then this file goes on.

You run only under an Epic Lead or the Backlog Lead, in a worktree it made: it renames the branch and merges it. When your brief names no parent session, or `git rev-parse --show-toplevel` is the project's main checkout, stop and say that a ticket is built through `fp-epic-lead` or `fp-backlog-lead`: stages run here would commit on `master` with nobody to merge or check them.

Your sessions inherit your working directory, which is the ticket's worktree: launch every stage without `useWorktree`. Your brief gives the ticket ref and title, the branch name, the epic folder, the decisions already taken, the run's `Mode:` line and, on a re-drive, the earlier branch and what stopped it. When the `Mode:` line sets the `build` task `coached` (`{core}/SKILL.md`, "The mode"), read `references/coached-build.md` fully: it replaces the plan and dev stages below with one build session with the user. Otherwise the build is `headless`, in the stages below. A `Tickets ref:` line in your brief is the ticket as `bmad-build-auto` and `tickets.py` take it (a backlog ticket's file name): use it in place of `<ref>` in the skill arguments of the Stages table; titles, brief names, `build_metrics.py --ref` and `<ref>-limits.jsonl` keep `<ref>`. Each stage feeds the next, so the stage sessions run one after another. The Epic Lead renames the branch just after your launch, so whenever you need the branch or the worktree path, read them then: `git branch --show-current` and `git rev-parse --show-toplevel`.

**The switches.** Two keys set how a build is verified. A line in your brief, or a later instruction from the Epic Lead, overrides each key for this ticket. Hold both values for the whole build, also after a `[status] instructions-changed` (`{core}/SKILL.md`, "Instructions changed"; you have no child Lead to send it on to), and write both lines (`Verification stage: on|off`, `Live checks: on|off`) into every stage brief: plan, dev, verification, review, gap and coached build.

- `{workflow.verification_stage}`, the line `Verification stage:`. On: a verification session (`fp-verification`) runs after the dev stage. Off: none runs, and nothing takes its place. The dev stage does only its usual tests, builds, self-tests and simulators, the plan's live items are `not-applicable` with the reason `verification stage off`, and no `Verification verdict:` is needed.
- `{workflow.live_checks}`, the line `Live checks:`. Off: no stage runs the app, Edge with a window, the `account-read` mode, the `account-manual` mode, anything on the Netflix account, a `tools/check-*.ps1` live check (a `-SelfTest` run is a self-test, not a live check) or a test that needs the desktop (it opens a real window or an app, or takes the foreground; Edge with `--headless=new` in L3 and L4 tests on fixtures is not such a test and not a live check, because it uses no account and does not take the foreground (AD-18, AD-19); each test command leaves those out with the filter that `{workflow.merge_checks}` names), and each live item is `not-applicable` with the reason `live checks off`. A verification stage that runs with live checks off still reads the dev stage's record and checks the other items.

**The base.** Nimbalyst can make your worktree on an old commit (its default base is `origin/master`, not local `master`). So before anything below, on a resume too, run `powershell -NoProfile -ExecutionPolicy Bypass -File "<Base script>" -Worktree "<git rev-parse --show-toplevel>" -Base <Base>` with the `Base:` and `Base script:` lines of your brief. It moves a worktree with no commits and no files of its own to the base, and does nothing when the branch is already on it (the Epic Lead runs it too). Exit 0: go on. Exit 1 or 2: launch no stage; hand off `Status: blocked`, with the script's last line under `Open`. A brief without those lines: `Base` is `master`, and the script is `tools\ensure-worktree-base.ps1` in the folder above `git rev-parse --path-format=absolute --git-common-dir`. Write the line `Base: <sha>` into every stage brief, with the instruction to run `git merge-base --is-ancestor <sha> HEAD` first and, on a non-zero exit, to hand off at once with `Status: blocked`, reason `worktree not on base`.

Your first action after the base, before the plan stage, is the ticket-stage usage snapshot (`build_metrics.py limit ... --stage ticket --event start`, as in "Launching a stage"). On a resume, the plan says where the build stands: no plan, the plan stage; `ready-for-dev` or `in-progress`, dev (after a verification `fail`, the attempt is the count of `### Attempt` headings under `## Verification checks` plus 1); `built` with the verification stage on and no last `Verification verdict:` of `pass` or `not-applicable`, verification; `built` otherwise, the review when it applies and `## Independent review` is missing, else finishing. `list_spawned_sessions` first: a stage still working is waited for, not launched again.

## Stages

| Stage | Title | Route key | Skill and what it is asked |
|---|---|---|---|
| plan | `Plan <ref>: <title>` | `build-plan` | `bmad-build-auto` with `<ref> full. Halt after planning.`: investigates and writes the plan, ends `ready-for-dev` |
| dev | `Dev <ref>: <title>` | `build-dev` | `bmad-build-auto` with `<ref> full`: implements the plan in its session, verifies, reviews its diff with the thorough lenses, commits, ends `built` |
| verification | `Verification <ref>: <title>` | `build-verification` | only with the verification stage on: `fp-verification` on the plan: the running app and live checks run (only with live checks on), the dev stage's command record read, every `verify` item and acceptance criterion given evidence, verdict in the plan |
| review | `Review <ref>: <title>` | `bmad-review` | only when the plan sets `followup_review_recommended: true` (`{core}/references/review.md`) |
| build (coached only) | `Build <ref> (with you): <title>` | `bmad-build` | `bmad-build` with `<ref>`, the user at its checkpoints, in place of plan and dev (`references/coached-build.md`) |

**Doc-only review.** With `{workflow.doc_only_review}` set to `quick`, the dev stage's arguments are `<ref> full quick` when both hold: the ticket's entry has `risk = low` (`tickets.py find`), and every file the plan's `## Code Map` names to change is a Markdown file (`*.md`) outside `tools/`. A ticket that changes code or any file under `tools/` never gets it. Otherwise, and with the key empty, the arguments stay as the table gives them. After a dev stage that ran with `quick`, run `git diff --name-only <Base>..HEAD`: a file that is not a Markdown file outside `tools/` means the lighter review did not fit, so launch the review stage whatever the plan's flag (`{core}/references/review.md`). Name the choice in your handoff.

A stage that runs again takes attempt `<n>` from 2: ` #<n>` after the ref in its title (`Dev 8.3 #2: ...`) and `-<n>` in its brief name.

## Launching a stage

1. Brief file `{workflow.briefs_folder}/<ref>-<stage>[-<n>].md`: the build metrics read the stage from this name, so keep it exact. In it: the activation line ("Use the `<skill>` skill for this task: invoke it before doing anything else, with `<arguments>`"); the epic folder, ticket file and plan path; the `Verification stage:` and `Live checks:` lines ("The switches"); the decisions from your brief and those taken since; for a stage that runs again, why (the failures the plan's `## Verification checks` lists, or the gap that was decided); the stop rule "when the skill halts, with any status, send the handoff: a `blocked` condition is the Ticket Lead's to decide, so do not investigate or work around it yourself"; the test log rule "write the whole output of each full test run (`dotnet test`, `npm test`) to `{workflow.briefs_folder}/<ref>-<stage>[-<n>]-test-<k>.log`, `<k>` counting the runs, and record that path and the name of each red test in the plan", because a red run with no output leaves the failing test unknown and the run is not repeated for it (retro of epic-daily-use, C3); and the other brief items of `{core}/references/sessions.md` ("Launching", step 2: who launched it, the DW rule, tags, the reporting section naming this session).
2. Usage snapshot: `uv run {core}/scripts/build_metrics.py limit --log "{workflow.briefs_folder}/<ref>-limits.jsonl" --ref <ref> --stage <stage> --attempt <n> --event start`. It never fails the build; a line with `error` only means that stage gets no limit figure.
3. `spawn_session` as `{core}/references/sessions.md` says: `reporting: "none"`, `model` and `effortLevel` from the stage's route key in `{workflow.routes}`, the title above, no `useWorktree`, and this prompt (under 4000 characters):

   ```text
   /goal <skill> has run <stage> of ticket <ref> to a halt and this session has sent its [handoff] with its status to the Ticket Lead with send_prompt
   Brief: <brief file path>. Read it fully before anything else.
   ```

4. Record the session id in your state file (`<ref>-ticket-state.md`), schedule the stage watchdog (`{core}/SKILL.md`, "Waiting") and end your turn.

Handle the stage's reports as `{core}/references/sessions.md` says ("On a report or a wakeup"); its full handoff is in the stage's handoff file. On its `[handoff]`, first the end snapshot (the same command with `--event end`), then check the plan's frontmatter `status` against the handoff, then:

- **plan** `ready-for-dev`: launch dev.
- **dev** `built`, verification stage on: launch verification; with live checks on, only when no session drives the live machine (`AGENTS.md`, "Sessions").
- **dev** `built`, verification stage off: check that the plan's `## Verification` records each command it ran (the command, its exit code, the commit) and gives each live item `not-applicable` with the reason of the switch. Then read `{core}/references/review.md` fully; launch the review when it applies, else finish. No such record: dev again (attempt `<n>+1`) with the reason "verification record missing"; missing a second time, hand off `blocked`.
- **verification** `done` (verdict `pass` or `not-applicable`): read `{core}/references/review.md` fully; launch the review when it applies, else finish.
- **verification** `blocked`, verdict `fail`: the plan is back at `in-progress` with the failures in `## Verification checks`. Launch dev again (attempt `<n>+1`), then verification again. A second `fail` is not retried: hand off `blocked` with both attempts' failures.
- **verification** `blocked`, verdict `could-not-run`: hand off `blocked` with what stopped it; the Epic Lead decides (the machine may be held, an account may need the user).
- **review** `done`: finish. `blocked`: hand off `blocked` with its reason.
- **any stage** `blocked` on a gap: decide it as "Gaps" says, or hand it off.

## Gaps

A stage's `blocked` gap is yours when deciding it changes nothing outside the ticket's branch: how to build what the entry asks, which of two mechanisms, what an unknown API does. Launch the BMad session that fits (Winston `bmad-agent-architect` for a design choice inside the ticket, `bmad-deep-recon` for an unknown, any other at this scope, `{core}/SKILL.md`, "BMad sessions at your scope"), in your worktree and without `useWorktree`, on the route of its skill, its brief named `<ref>-gap[-<n>].md` so the build metrics count it. It writes its decision into the plan, dated and marked `(auto)`, and commits by path on the branch; then run the stopped stage again (attempt `<n>+1`). A second block on the same gap goes up.

Hand off `blocked`, with the stage, its condition, the plan path and the session you would launch, when the gap is not yours: it changes the ticket's intent, scope or `verify` (the entry's, Sofia's at the Epic Lead), or a document above the ticket (architecture, UX, spec), or it needs the user.

## Finishing

1. The plan check (retro of epic-mapa-pokrycia, P8). Read the plan and the lines this branch adds to `deferred-work.md` (`git diff <Base>..HEAD`):
   - Each item of the plan's `deferred` list with `severity` `medium` or `high` names a `DW-NEW-<ref>-<k>` entry that the branch adds, and each entry that the branch adds is an item of that list. When one side is missing, write it yourself from the other side (its summary, evidence, location and severity, with the plan as its source), with the DW rule of your brief; `deferred: []` beside new entries gets one item for each entry.
   - No task of the plan's `## Tasks & Acceptance` stays `- [ ]`. When the dev handoff and the diff show that a task is done, tick it; when a task is not done, launch dev again (attempt `<n>+1`) with that reason.
   Commit what you changed by path on the branch, and name each fix in your handoff.
2. The ticket-stage end snapshot: `uv run {core}/scripts/build_metrics.py limit ... --stage ticket --event end`.
3. Metrics: `uv run {core}/scripts/build_metrics.py report --ref <ref> --title "<title>" --worktree <worktree path> --limits "{workflow.briefs_folder}/<ref>-limits.jsonl" --append <epic folder>/build-metrics.jsonl`. Run it also when no stage session ran (a ticket finished without plan and dev): the line then has the `ticket` stage alone, and an epic's sum still counts every ticket (epic-bramka-i-ci, 2.1 had none). When it fails with `no transcripts`, run it again with `--allow-empty`, which writes a line with no stages and a `note`. Commit `build-metrics.jsonl` by path on the branch and check the tree is clean. A report that fails otherwise is no reason to stop: say so under `Open`.
4. Send the Epic Lead the `[handoff]`: `Status: done`, the branch, the final commit, the plan path and its status, each session you launched (title and id) with its outcome, the values of both switches, the verification verdict (with the stage on) or `verification stage off`, whether a review ran (or why it was skipped), the `(auto)` decisions taken in the plan, the metrics table the report printed, as it is, and under `Open` a `process:` line for each defect of a skill or tool that the build met (`{core}/SKILL.md`, "Process requests"). On `blocked`, the same with the stage that stopped and why; still run the metrics first, so the cost of a failed build is counted too.
