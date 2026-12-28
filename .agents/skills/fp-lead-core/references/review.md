# Independent review

Read by the Ticket Lead after a verification `done`, or after a dev or coached build `built` when the verification stage is off, for a headless and a coached build alike. `{core}` is the `fp-lead-core` folder, `{skill-root}/../fp-lead-core` from a Lead skill.

## When it runs

The dev stage's own review (step 4 of `bmad-build-auto`, the thorough lenses pinned in `_bmad/custom/bmad-build-auto.toml`) is the review of every ticket. A fresh session reviews the change once more only when the plan sets `followup_review_recommended: true`: the build patched a `high` finding, or two `medium` ones, and the session that wrote the code also triaged them; or the risks of the plan name a behaviour of the changed code that no test, self-test or simulator runs (the user's decision, 2026-12-25: late reviews of 1.5, 1.7 and 1.8 found a clock error that tests, gate and self-review had missed). It runs `bmad-review`, which only reports findings, so the review session triages them, then applies, verifies and commits its fixes itself.

That flag is the only trigger (the user's decision, 2026-11-15): a review asked for on other grounds, such as `risk = high`, the path the change touches, a brief, an entry's `description`, an epic's `Notes` or a retrospective's lesson, does not run, and your handoff says it was skipped and why. One exception, only with `{workflow.doc_only_review}` set: a dev stage that ran with the lighter review of `fp-ticket-lead` ("Doc-only review") and changed a file that is not a Markdown file outside `tools/` gets this review too, because its own review was lighter than the change needed (2026-12-03 (auto); with the key empty it never applies). Only the dev stage's Finalize sets the flag: no stage brief asks for a review or tells a stage to set it (the one exception: the merge attempt of `fp-ticket-lead`, `references/merge-master.md`, step 2, reviews its own conflict resolution as part of the attempt; that review does not read or set the flag), and a plan whose flag the plan stage already set to `true` with such a reason, with no patched findings and no untested behaviour behind it under `## Auto Run Result`, counts as `false`. Flag `false`: no review; finish.

## The brief

`{workflow.briefs_folder}/<ref>-review.md`, in this order:

- the activation line "Use the `bmad-review` skill for this task: invoke it before doing anything else, on the diff of branch `<branch>` against `master`, with the plan file `<absolute plan path>` as its `claims`" (a full review: no lenses named);
- that this is an independent review of a finished build, so it trusts nothing in the plan's own review section, and the risk the plan names under `## Auto Run Result` as its `also_consider`;
- that after the review it triages each finding as patch, defer or reject (a reason for each reject), applies the patches, runs the ticket's `verify` and, when it changed code, the checks of the changed paths that `_bmad/custom/bmad-build-auto.toml` lists (never the full gate), commits by path on the branch, writes deferred findings into the initiative's `deferred-work.md` and the triage with the verification evidence under `## Independent review` in the plan;
- that it does not run the full gate (`tools/run-gates.ps1`): it runs only at the merge (the user's decision, 2026-12-28);
- that it runs no live item of the ticket's `verify` and no test that needs the desktop (one that opens a real window or an app, or takes the foreground; the merge checks name the filter that leaves them out), and marks each live item `not-applicable` with the reason `live checks off`;
- the rules of "Launching a stage" in `fp-ticket-lead` (step 1), each written out as its own line: after the handoff (no command, edit or commit in the worktree), commits (git on the command line, by path) and long commands (in the background, waited for in the same turn);
- that its handoff is `done`, or `blocked` on an intent gap or failed verification;
- the stop rule: "when the skill halts, with any status, send the handoff: a `blocked` condition is the launching session's to decide or pass to its Lead, so do not investigate or work around it yourself";
- the other brief items of `{core}/references/sessions.md` ("Launching", step 2: who launched it, tags, the reporting section).

## The launch

The Ticket Lead first takes the start usage snapshot (`--stage review`), as step 2 of "Launching a stage" in `fp-ticket-lead` says; the end snapshot follows the review's handoff. Then the launch, from the ticket's worktree, with no `useWorktree`, as `{core}/references/sessions.md` says: title `Review <ref>: <ticket title>`, `model` and `effortLevel` from the `bmad-review` route in `{workflow.routes}`, `reporting: "none"`, and this prompt:

```text
/goal bmad-review has reviewed branch <branch> of plan <plan path>, its findings are triaged, the patches verified and committed, and this session has sent its [handoff] (done or blocked) with send_prompt to the Ticket Lead
Brief: <review brief path>. Read it fully before anything else.
```
