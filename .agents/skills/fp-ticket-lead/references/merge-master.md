# Merge of master, and an untrusted workspace

`{core}` is `{skill-root}/../fp-lead-core`. The Epic Lead or the Backlog Lead sent a `built` or `done` ticket back to you because `master` does not merge into the branch without conflicts.

## The merge attempt

Launch a dev attempt with no skill: title `Dev <ref> #<n>: <title>`, brief `<ref>-dev-<n>.md`, the `build-dev` route, so the build metrics count it as dev. Do not use `bmad-build-auto` here: on a `built` plan it starts a follow-up review pass, which nobody asked for (4.23 Dev #2 halted on it). The brief has the items of "Launching a stage" in `SKILL.md`, with this task in place of the activation line, and without the gate line. Its tags have no `skill-` tag, or `skill-bmad-review` when step 2 runs. Its prompt:

```text
/goal master is merged into <branch>, the merge is recorded in the plan, and this session has sent its [handoff] to the Ticket Lead with send_prompt
Brief: <brief file path>. Read it fully before anything else.
```

The task:

1. Run `git merge --no-edit master` in the worktree. At once, write the output of `git diff --name-only --diff-filter=U` to `{workflow.briefs_folder}/<ref>-dev-<n>-conflicts.txt`. Resolve each conflict so that both sides stay: the branch's change and the change from `master`. In `deferred-work.md`, keep the entries of `master` unchanged and the branch's own entries as `DW-NEW-<ref>-<k>`. Before you commit the merge, `git diff --name-only --diff-filter=U` prints nothing, and both `git diff --check` and `git grep -n -E "^(<<<<<<<|=======|>>>>>>>)( |$)" -- <the files of the conflicts file>` print nothing (a lone `=======` line in a Markdown file may be a heading underline: check it by eye, do not skip it). A marker or a `diff --check` finding: do not commit; resolve it first. One merge commit once held markers and two gates ran on it for nothing (backlog-36, fixed in `f51dd88d`; 2026-12-12 (auto)).
2. When the conflicts file names a file outside `_bmad-output/`, review the resolution: run `bmad-review` with the adversarial and edge-case lenses on `git show --remerge-diff <merge commit>`. Give each finding one of three routes: patch (apply it), defer (a `DW-NEW-<ref>-<k>` entry, as the DW rule of the brief says) or reject (with a reason). This review is part of the attempt. It is not the independent review, so it does not read or set `followup_review_recommended` (`{core}/references/review.md`; 4.23 against 4.26, retro of epic-kontrakt-strony-headless, C3; 2026-12-11 (auto)).
3. Run the ticket's own test commands of the plan's `## Verification` once, with the test log rule. Do not run the full gate: the Epic Lead runs it on the merged tree before its merge (`{core}/references/ticket-builds.md`, the merge, step 3), and a second run costs a gate slot for no new evidence (2026-12-11 (auto)).
4. In the plan, under `## Verification`, add a part `### Merge of master <date>`: the merge commit, each file of the conflicts file and how it was resolved, the routes of the review findings or why no review ran, and each command with its exit code and commit. Commit by path. The plan status does not change.

On its `[handoff]`, run "Finishing" of `SKILL.md` again from step 1. The report appends a new line, and the epic summary counts it in place of the earlier line of the ticket.

## Workspace is not trusted

A stage that gets `Workspace is not trusted` on its tool calls lost its worktree for a time. Nimbalyst reads the trust of a worktree through the worktree's `.git` file, and the Epic Lead's merge removes the worktree (4.23 Dev #2, 2026-12-11). Keep the trust setting as it is: the worktree is the problem. Run `git -C <main checkout> worktree list` (the main checkout is the folder above `tools\` in the `Base script:` line of your brief, because a git command in a removed worktree fails), and look for the branch from your state file:

- The worktree is there: launch the stage again as a new attempt.
- It is not there: hand off `blocked` with the reason `worktree removed`.
