# Document worktrees

Read by every Lead before it launches its first BMad session that writes files (Sofia, Winston, Sally, John, Mary, Amelia, `bmad-retrospective`, and the rest). Since 2026-12-03 (the user's decision) such a session runs in its own worktree. Many can work at once, also on the same document. The Lead that launched a session merges its branch into `master`. `{core}` is the `fp-lead-core` folder. Ticket builds keep their own rules in `{core}/references/ticket-builds.md`.

## When a session needs a worktree

- It writes or changes files that are tracked in git: yes.
- It only reads, or only sends a report: no. It stays in the main checkout.
- Its whole change is one short edit (for example one `tickets.py mark`): no. It commits by path in the main checkout, as before.
- Your own state file (`{workflow.state_folder}`), briefs and handoff files (`{workflow.briefs_folder}`): you write them in the main checkout, as before. Git tracks none of them.
- It uses the Nimbalyst tracker (`tracker_*` tools: publish, sync, `write`, or `tickets-sync.py` with tracker JSON): no, never. It runs in the main checkout and commits by path. The tracker tools are bound to the session's workspace and take no path: in a worktree they see an empty store, and a `tracker_create` there writes new ids with no parents, so duplicates (2026-12-04, a Sofia session on `doc/initiative-headless-tests-tracker-sync`). When its other work needs a worktree, split the task: the worktree session writes the files without the tracker, and after its branch is merged a second session in the main checkout does the tracker part. Say this in both briefs.

When in doubt, use a worktree, except for tracker work.

## What does not change

- The scope table in `{core}/SKILL.md` still says which artifacts your sessions may change. A session of yours changes only those. The worktree does not widen it.
- A session that needs the result of another session waits until that result is merged into `master`. The branch of a session sees only what was in `master` when it started, and what the session merged in later. Examples: Sofia slices epics after the architecture is merged; an Epic Lead's inception starts after the epic file is merged.
- Each session records its decision where its owner keeps it, dated and marked `(auto)`.

## Launching

1. Write the brief as `{core}/references/sessions.md` says. Add the lines `Base: <sha>` (`git rev-parse master` in the main checkout, just before the launch), `Base script: <main checkout>\tools\ensure-worktree-base.ps1` (an absolute path), `Branch: doc/<scope>-<slug>` and `Worktree: yes`. Add the rules of "In the worktree" below, written out, and this one: "First command, before any read of the tree: run the `Base script` with `-Worktree <your worktree> -Base <Base>`, then check `git merge-base --is-ancestor <Base> HEAD` (exit 0); a new worktree can start on a stale commit (epic 7: 1b431986)." the session does not read this file.
2. `spawn_session` with `useWorktree: true`, `reporting: "none"`, and the rest as in `sessions.md`. Nimbalyst makes the worktree from its own base setting, not from local `master`, and names the branch itself.
3. Take the worktree path from the result, or from `list_worktrees`. Rename the branch: `git -C <worktree path> branch -m doc/<scope>-<slug>` (add `-2`, `-3` when the name exists). Then, in the main checkout, move the worktree to the base: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/ensure-worktree-base.ps1 -Worktree <worktree path> -Base <Base sha>`. Exit 0: go on; the script also copied the git-ignored `_bmad/custom/config.user.toml` (without it `tickets.py` fails with "no active initiative"). Its `CONFIG WARN` line: copy that file from the main checkout into the worktree yourself, and do not commit it. Exit 1 or 2: read the output and launch the session again.
4. Write the session id, the branch and the worktree path into your state file.

## In the worktree

Write these into the brief:

- Run a BMad render command through `tools/render-skill-retry.py` when it stops with `[WinError 5]` (`AGENTS.md`, "Agent tooling").
- Commit by path on the branch (`git add -- <paths>`, never `-A`) and leave nothing staged.
- Do not call a `tracker_*` tool here, also where a skill says "on a tracker, publish": the tracker sees an empty store in a worktree. Write the files only, and name the tracker step under `Open` for a session in the main checkout.
- A new `deferred-work.md` entry gets the placeholder `DW-NEW-<slug>-<k>`, and a new AD gets the placeholder `AD-NEW-<slug>-<k>` (`<k>` counts the entries this branch adds, from 1). Use it at the start of the heading (`### DW-NEW-<slug>-<k>: <title>`; only that heading lets `dw_number.py` number it) and wherever the text cites it. Two worktrees that read the same file give the same next number; the Lead gives the real number at the merge.
- Before the handoff: `git merge master` into the branch, and settle every conflict yourself. You know what your change means; the Lead does not. When two changes contradict each other (not only overlap as text), keep the earlier one in `master` and change yours to fit it, unless the earlier one is wrong: then say so under `Open` and stop.
- Report as in `sessions.md`: the handoff names the branch, its head commit and the files it changed.

## On a handoff: the merge

Merge only what you have checked. One merge at a time: when another Lead is merging, wait for it to finish.

1. The branch has no uncommitted files in its worktree, and `git merge-base --is-ancestor master <branch>` exits 0 in the main checkout. Exit 1: another merge landed after the session's last `git merge master`. Send the session back to update its branch, or do it yourself in the worktree when the new `master` changed no file the branch changed.
2. The main checkout has no uncommitted tracked change, and no untracked file at a path the merge writes. Files of another session are not yours to commit or remove: wait, or say so under `Open`.
3. Write down `git rev-parse master`, then `git merge --no-ff <branch>` in the main checkout, never a plain `git merge` or `--ff-only`. The branch head is often the session's "Merge branch 'master' into doc/..." commit, and a fast-forward makes `master` that commit, whose first parent is the document branch: `git log --first-parent master`, which `tools/release-manifest.ps1` and `program_queue.py` read, then skips the merges under it (936c857e and f1f44da6 hid the merge 1c556532 of 6.16; retro of epic-zywy-bieg-raz-na-epike, P2). Check: `git rev-parse HEAD^1` prints the SHA you wrote down. Another SHA: before any other commit on `master`, `git reset --keep <that SHA>`, and merge again with `--no-ff`. A conflict now (a race with another merge): `git merge --abort` and go back to step 1.
4. Give the real numbers. DW: as `{core}/references/ticket-builds.md` says (`dw_number.py` with `--commit "chore(dw): number the DW entries of <slug>"`; the script commits its `changed` files and nothing else). AD: take the highest `AD-<n>` in the architecture file at HEAD, give each `AD-NEW-<slug>-<k>` the next number in order of `<k>`, change every citation of it in the files the branch changed (`git diff --name-only HEAD^1 HEAD`), and commit by path only the files you edited, never a list from `git status` (`chore(ad): number the AD entries of <slug>`).
5. Check the result, not only the text merge:
   - `uv run _bmad/method/scripts/tickets.py status` (through the project's wrapper, as `{core}/references/tickets.md` says) reports no error;
   - read the diff of each shared document the branch changed (the architecture, the initiative file, `deferred-work.md`): look for two statements that contradict each other, a number used twice, and a reference to something that was removed. A finding is not a reason to undo the merge; fix it with a follow-up session of the owner skill, or under `Open`.
6. On a tracker store send the row of `push <tickets ref>` as `tickets.md` says, when the branch changed a ticket's state. Remove the worktree and its branch as "Removing a worktree" below says.

## Removing a worktree

After a merge, in the main checkout: `uv run {core}/scripts/cleanup_worktree.py --worktree <worktree path> --branch <branch>`. An idle session whose working folder is the worktree can hold the folder until Windows releases it (backlog-35, 2026-12-05).

- `leftover: true`: not a failure. Write the path and branch on a `leftover folders:` line of your state file. Run the script again for it at your next wakeup or merge. Remove the entry when the result says `removed: true`. Your last handoff names the folders still left, as a note.
- `refused` (exit 2): the script changed nothing. Read the reason. Uncommitted work or another branch in the worktree: find out whose they are; do not remove them. Write it under `Open`.
- `branch_state` `not-merged`, `checked-out` or `error`: the branch stays. Check that the merge landed, and write the branch under `Open`. Do not delete it with `-D`.

A branch that cannot be merged after one return to its session: ask the session to rebase on `master` again with the new facts. A second failure goes under `Open` of your handoff.

## Cost and limit

A worktree costs a start (steps 2 and 3 of "Launching") and a merge. It buys isolation and parallel work. It does not buy parallel work on a chain of dependent documents: brief, PRD, UX and architecture, slicing. Those still wait for each other. Launch sessions side by side only for work that does not wait: for example Winston and Sally on the same PRD, Mary's research beside a document, the retro of epic N beside the inception of epic N+1.

Sessions in flight count against the limits of `sessions.md` ("Launching", step 3) as before.
