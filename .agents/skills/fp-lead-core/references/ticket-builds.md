# Ticket builds

Read by the Epic Lead and the Backlog Lead before their first Ticket Lead: how each builds its tickets, one Ticket Lead per ticket in its own worktree, and merges them. `{core}` is the `fp-lead-core` folder. Your Lead's skill gives the values this file leaves open:

- `<container>`: the folder that holds the tickets (the epic folder, or the backlog folder), which `next` takes and where `build-metrics.jsonl` sits;
- `<ref>`: the short ref of a ticket, in its titles, brief names, metrics and branch;
- `<tickets ref>`: the ticket as `tickets.py` takes it (the `ref` that `next` prints), when it differs from `<ref>`;
- the decision record: where a decision about one ticket is written and committed by path on `master`;
- your state file and your route key;
- the artifacts above your scope.

## The hitl flag

A ticket whose entry or leaf file has `hitl = true`:

- its decision record or your scope's notes record the user's own decision to build it with them (an exception to the `hitl = false` rule of `AGENTS.md`, as 7.33 on 2026-11-07), and `build` is coached (`{core}/SKILL.md`, "The mode"): launch its Ticket Lead with `build=coached` added to the `Mode:` line of its brief, so it builds the ticket with the user;
- that decision is recorded, but `build` is headless: keep the flag, build the other tickets, and name it in your handoff as waiting for a run with `build` coached;
- no such decision: drop the flag as in `3d9830d`, commit by path, and name it in your handoff.

## How many at once

No setting caps the Ticket Leads you run at once (`{core}/SKILL.md`, "How many at once"). Launch a further one, beside a running one, only while all of these hold:

- `{workflow.live_checks}` is false: with it true, one session at a time drives the live machine, so the next ticket starts only after the last is merged;
- neither ticket waits on the other;
- the files they will change, as their entries, leaf files and plans name them, do not overlap: a shared file conflicts at the merge and costs a re-drive;
- the last `five_hour` utilization in each running ticket's `<ref>-limits.jsonl` is below 50%, because two builds spend the 5-hour usage limit about twice as fast (epic-daily-use hit it at about 17:00; 2026-11-30 (auto)).

## Launching a Ticket Lead

1. Write the brief into `{workflow.briefs_folder}/<ref>-ticket.md` (the build metrics read the stage from this name): the activation line "Use the `fp-ticket-lead` skill for this task: invoke it before doing anything else, as Ticket Lead of ticket `<ref>`"; the ticket's title, `<container>` and the ticket file; the line `Tickets ref: <tickets ref>` when there is one; the branch name it will have after step 3; the decisions already in its decision record; your `Mode:` line; the lines `Verification stage: on|off` and `Live checks: on|off`, from `{workflow.verification_stage}` and `{workflow.live_checks}` as you resolved them, or as this ticket must differ (a worktree made before a change of a key reads the old value, so the lines always go in); the lines `Base: <sha>` (`git rev-parse master` in the main checkout, just before the launch) and `Base script: <main checkout>\tools\ensure-worktree-base.ps1` (an absolute path, because the worktree can start on a tree without that script); on a re-drive, the earlier branch and what stopped it; and the other brief items of `{core}/references/sessions.md` ("Launching", step 2: this session as its parent, tags, the reporting section).
2. On a tracker store, send the row of `push <tickets ref> in-progress` (`{core}/references/tickets.md`). Then `spawn_session` as `{core}/references/sessions.md` says (`reporting: "none"`, the `ticket-lead` route), with `useWorktree: true` (its own branch; Nimbalyst makes it from its "Default base branch" setting, by default `origin/master`, which can be far behind local `master`; step 3 moves it), title `Ticket lead <ref>: <ticket title>`, and the prompt `Brief: <brief file path>. Read it fully before anything else.` No `/goal`: the Ticket Lead waits for its stages by ending its turns, as you do.
3. Name the worktree after the ticket: take its path from the result, or `list_worktrees`, and rename the branch Nimbalyst gave it with `git -C <worktree path> branch -m ticket/<ref>-<title slug>`, as the naming rule in `AGENTS.md` ("Sessions") says, with `-2`, `-3` on a re-drive. Nimbalyst's list keeps the old name, so from here on use the new one: in the merge and the branch removal. Then put it on the base, in the main checkout: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/ensure-worktree-base.ps1 -Worktree <worktree path> -Base <Base sha>`. It moves a worktree that has no commits and no files of its own to the base, does nothing when the branch is already on it, and refuses otherwise. The Ticket Lead runs the same script before its first stage, so no plan starts on an old tree whichever run comes first. Exit 0: record its `HEAD now:` line. Exit 1 or 2: the Ticket Lead stops at its own run; read the output, then treat it as a re-drive.
4. Record the session id, its branch and worktree path in your state file, then the watchdog. Handle the Ticket Lead's reports and your wakeups as `{core}/references/sessions.md` says ("On a report or a wakeup"); its full handoff is in `<ref>-ticket-handoff.md`, and its state file `<ref>-ticket-state.md` says which stage runs. A `[status] join-session` for a coached build: relay it as `{core}/SKILL.md` ("The user") says, and start no other session that drives the live machine until the Ticket Lead hands off. Its stages are its own: you talk to the Ticket Lead, never to them. Where `sessions.md` says a re-drive, launch a fresh Ticket Lead as "On a `blocked` handoff, or a re-drive" says.

A Ticket Lead's brief never asks for an independent review: only the plan's `followup_review_recommended: true` starts one (the user's decision, 2026-11-15; `{core}/references/review.md`).

## On a `done` handoff: the merge

Merge only what you have checked: the plan's status is final; its `## Verification` holds the unit and integration evidence the ticket's `verify` asks for (each test, build, self-test and simulator command with its exit code and a pass) and, with a switch off, gives each live item `not-applicable` with that switch's reason; with the verification stage on, its `## Verification checks` also has the verdict `pass` or `not-applicable` (a plan written before 2026-11-28 may carry `## E2E checks` instead); its `## Independent review` holds the evidence after a review; `<container>/build-metrics.jsonl` has the ticket's line, also for a ticket built with no stage session (missing: send the Ticket Lead back to its Finishing, step 2); and in the worktree, every entry of `{workflow.merge_checks}` passes, each run once, in the form it gives for the `{workflow.live_checks}` value you hold: with live checks off, no test that needs the desktop (one that opens a real window or an app, or takes the foreground) runs, and a flaky test is a DW entry, not a reason to run a check again. Then in the main checkout `git merge --no-ff <branch>`, and number the branch's new deferred-work entries (the DW rule of `{core}/references/sessions.md`, "Launching"): `uv run {core}/scripts/dw_number.py --deferred <the initiative's deferred-work.md> <each file of git diff --name-only HEAD^1 HEAD>`; when its `changed` list is not empty, commit those files by path (`chore(dw): number the DW entries of <ref>`). On a tracker store send the row of `push <tickets ref>`; check that `status`, run through the wrapper, shows the ticket `done` on `master`, and remove the worktree and its branch. A merge conflict: `git merge --abort`, and re-drive from the new `master` with the branch named in the brief. `build-metrics.jsonl` does not conflict: `.gitattributes` merges it by union, so each branch's line is kept.

## On a `blocked` handoff, or a re-drive

Decide the gap yourself (auto mode), with the BMad session that fits it at your scope (`{core}/SKILL.md`, "BMad sessions at your scope"). Write the decision, dated and marked `(auto)`, into its decision record, commit that by path on `master`, then launch a fresh Ticket Lead whose brief names the earlier branch; keep that branch until the ticket is merged, because the new session may build from it. When a live observation overturns the premise of a decision, keep the decision and change only its mechanism, with the evidence in the same record. Two failed attempts on one decision send the ticket to Sofia to split or drop it. A gap that needs a change to an artifact above your scope goes up under `Open` with `Status: blocked` when the ticket cannot go on without it; go on with the other tickets meanwhile when their order allows.
