# Merge of master

Read by the Ticket Lead (`fp-ticket-lead`) when the Epic Lead sends a `built` or `done` ticket back because `master` does not merge into the branch without conflicts (`{core}/references/ticket-builds.md`, the merge, step 2). `{core}` is `{skill-root}/../fp-lead-core`. The switches, "Launching a stage" and "Finishing" stay as `SKILL.md` says.

Do not run `bmad-build-auto` for it: on a `built` plan it starts a follow-up review pass, which no brief asks for (4.23 Dev #2 halted on it). Launch a dev attempt (`Dev <ref> #<n>: <title>`, brief `<ref>-dev-<n>.md`, the `build-dev` route), so the build metrics count it as dev, with no skill on its activation line. Its brief gives this task in place of the skill, with the other brief items of "Launching a stage":

1. `git merge --no-edit master` in the worktree. Resolve each conflict so both sides stay: the branch's change and what `master` brought. In `deferred-work.md`, keep `master`'s entries unchanged and the branch's own entries as `DW-NEW-<ref>-<k>`. Then `git diff --name-only --diff-filter=U` prints nothing, and `git grep -n -E "^(<<<<<<<|>>>>>>>)( |$)"` finds no marker.
2. When a file outside `_bmad-output/` had a conflict, review the resolution: `git show --remerge-diff <merge commit>` is the input of `bmad-review` with the adversarial and edge-case lenses, and the session triages and fixes each finding as step 4 of `bmad-build-auto` does. With conflicts in `_bmad-output/` only, no review runs. No independent review session runs for the merge, because `followup_review_recommended` is its only trigger (`{core}/references/review.md`). Before this rule, nobody reviewed the 4.23 resolution against 4.26 (2026-12-11 (auto); retro of epic-kontrakt-strony-headless, C3).
3. The ticket's tests and every entry of `{workflow.merge_checks}`, each once, with the gate rule.
4. In the plan, a `### Merge of master <date>` part under `## Verification`: the merge commit, each conflicted file and how it was resolved, the review result or why none ran, and each command with its exit code and commit. Commit by path. The status stays as it was.

On its `[handoff]`, run "Finishing" again from step 1: the new metrics line replaces the ticket's earlier one.

## Workspace is not trusted

A stage session that gets `Workspace is not trusted` on its tool calls works in a folder that was not a git worktree for a time. Nimbalyst reads the trust of a worktree from the project that the worktree's `.git` file points to. When the Epic Lead removes the worktree, the folder has no `.git`, so Nimbalyst sees an untrusted workspace of its own (4.23 Dev #2, 2026-12-11, after the merge removed `dancing-tower`). The cure is the worktree, not the trust setting. Run `git worktree list`: when the worktree is there again, launch the stage again as a new attempt; when it is not, hand off `blocked` with the reason `worktree removed`, and the Epic Lead decides.
