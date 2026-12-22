# Ticket builds

Read by the Epic Lead and the Backlog Lead before their first Ticket Lead: how each builds its tickets, one Ticket Lead per ticket in its own worktree, and merges them. `{core}` is the `fp-lead-core` folder. Your Lead's skill gives the values this file leaves open:

- `<container>`: the folder that holds the tickets (the epic folder, or the backlog folder), which `next` takes and where `build-metrics.jsonl` sits;
- `<ref>`: the short ref of a ticket, in its titles, brief names, metrics and branch;
- `<tickets ref>`: the ticket as `tickets.py` takes it (the `ref` that `next` prints), when it differs from `<ref>`;
- `<merge subject>` and `<ticket trailer>`: the subject and the `Ticket:` trailer of the merge commit ("The merge message");
- the decision record: where a decision about one ticket is written and committed by path on `master`;
- your state file and your route key;
- the artifacts above your scope.

## The hitl flag

A ticket whose entry or leaf file has `hitl = true`:

- its decision record or your scope's notes record the user's own decision to build it with them (an exception to the `hitl = false` rule of `AGENTS.md`, as 7.33 on 2026-11-07), and `build` is coached (`{core}/SKILL.md`, "The mode"): launch its Ticket Lead with `build=coached` added to the `Mode:` line of its brief, so it builds the ticket with the user;
- that decision is recorded, but `build` is headless: keep the flag, build the other tickets, and name it in your handoff as waiting for a run with `build` coached;
- no such decision: drop the flag as in `3d9830d`, commit by path, and name it in your handoff.

## How many at once

No setting caps the Ticket Leads you run at once (`{core}/SKILL.md`, "How many at once"). Launch a further one beside a running one, or the first two together, only while all of these hold:

- neither ticket waits on the other;
- the files they will change, as their entries, leaf files and plans name them, do not overlap: a shared file conflicts at the merge and costs a re-drive;
- a `five_hour` reading you take just before the launch is below 50%, because two builds spend the 5-hour usage limit about twice as fast (epic-daily-use hit it at about 17:00; 2026-11-30 (auto); 5.2 and 5.5 started together at 72-74%, and their plans took 130 min, not 4-9; retro of epic-luki-mapy, P1). Take it with `uv run {core}/scripts/build_metrics.py limit --log "{workflow.briefs_folder}/<state name>-limits.jsonl" --ref <state name> --stage ticket --event start`, `<state name>` your state file's name without `-state.md`, and read `five_hour.utilization` in the line it prints. A line with `error` counts as 50% or more.

**The gate queue** (2026-12-22, from the 7.3/7.6, backlog-39 and backlog-44 runs): every gate takes the mutex Local\MediaStation.Gate, so with many builds the gate queue, not the weekly limit, sets the pace. With 6 builds at once the merge gates of 7.3 and 7.6 waited from 09:36 to about 13:00, backlog-39 waited 78 min, and waiting gates were killed by the 2 h cap.

- A background gate waits for the mutex inside its 2 h cap. Start a gate only when you expect the mutex within about 1 h; otherwise wait and ask your Lead.
- The mutex goes in this order: the merge gate of a ticket in its quiet window, then review gates, then dev gates. A Lead that holds a quiet window may ask the other Leads to hold new gates until its merge gate ends.
- Do not launch another Ticket Lead while 2 or more gates wait for the mutex.
- Do not run a test run beside a gate: it caused a DW-494 flake in 7.3.

**Self-tests in a fresh worktree** (backlog-48, 2026-12-23): before `tools/run-all-check-selftests.ps1` in a fresh worktree, run `npm ci` and `npm run contracts` in `web/`, and `dotnet build MediaStation.slnx`; without them the self-tests fail on missing files, not on your code. Run the self-tests when no gate holds the mutex `Local\MediaStation.Gate`, as with any test run (see "The gate queue").

## The program queue

The Program Lead decides which ticket of the program starts next (`fp-program-lead`, `references/program-queue.md`; the user's decision, 2026-12-06). This section holds only while you have a `Program queue: <path>` line (`{core}/SKILL.md`, "The program queue") and that file exists without `status: closed`. Otherwise take your rows in `next` order, as your Lead's skill says.

Before each ticket start, and after each merge:

1. Run `next` with no folder, through the wrapper (`{core}/references/tickets.md`): it gives the active initiative's epics and, under `backlog`, the backlog. Write its JSON to `{workflow.briefs_folder}/<your state file's name without -state.md>-next.json`.
2. Run `uv run {core}/scripts/program_queue.py --queue <path> --next <that file> --project-root {project-root} --output-folder <core.output_folder> --source <backlog, or epic-<slug> as the epic folder is named>`, with `--started <ref>` for each ticket you started earlier in this turn.
3. Act on `for.verdict` for its `for.ticket`. "How many at once" holds against your own builds and each build in `running` whose `owner_running` is true, also those of the other Lead; each entry carries its `five_hour`. A `for.ticket` you cannot build now (a `hitl` ticket in a run with `build` headless, a backlog ticket that waits for an AD): add it to the line `queue skip: <ref>, ...` of your state file, so that no Lead waits for it, and run step 2 again.

| Verdict | What you do |
|---|---|
| `start` | build it, as "How many at once" allows |
| `beside` | tickets of another running Lead are ranked above it (`for.ahead`): build it only when it can run beside each of them and each build in `running`; else wait |
| `wait` | serial mode: wait |
| `error` | start nothing; write `errors` into your state file and wait; the same error at the next wakeup goes to your parent as `[status] process` with the error quoted |
| `none` | you have no ready ticket: go on as your Lead's skill says for the other rows |

To wait with a build of your own in flight, do nothing: its merge reads the queue again. With none, write `queue: waiting for <for.ahead>` into your state file, keep its `status: running` and set `next_watchdog` to the wakeup, `schedule_wakeup` after `{workflow.program_queue.wait_minutes}` minutes, and end your turn.

The queue never stops a running build. The tracker pushes, the merge and the decisions stay yours.

## Launching a Ticket Lead

1. **The tracker: `in-progress`.** Before the brief, also on a re-drive. On a tracker store: send the row of `push <tickets ref> in-progress` with `tracker_update`, then run `push <tickets ref> in-progress --sent`; when its `mirrored` list is not empty, commit the leaf file by path (`chore(tickets): mirror tracker status of <ref>`; `{core}/references/tickets.md`, "A `push` row: send it"). Write `in-progress sent: <tracker_id>` into your state file. On the repo store there is no row: write `in-progress sent: repo store`. Without this line in the state file, do not launch: a ticket whose tracker item stays `to-do` shows `ready_to_start` again (epic-mapa-pokrycia: missed for 3.1-3.28). This step comes first so that the leaf commit is in the `Base:` of step 2.
2. Write the brief into `{workflow.briefs_folder}/<ref>-ticket.md` (the build metrics read the stage from this name): the activation line "Use the `fp-ticket-lead` skill for this task: invoke it before doing anything else, as Ticket Lead of ticket `<ref>`"; the ticket's title, `<container>` and the ticket file; the line `Tickets ref: <tickets ref>` when there is one; the branch name it will have after step 4; the decisions already in its decision record; your `Mode:` line; the line `Verification stage: on|off`, from `{workflow.verification_stage}` as you resolved it, or as this ticket must differ (a worktree made before a change of the key reads the old value, so the line always goes in); the lines `Base: <sha>` (`git rev-parse master` in the main checkout, just before the launch) and `Base script: <main checkout>\tools\ensure-worktree-base.ps1` (an absolute path, because the worktree can start on a tree without that script); on a re-drive, the earlier branch and what stopped it; and the other brief items of `{core}/references/sessions.md` ("Launching", step 2: this session as its parent, tags, the reporting section).
3. `spawn_session` as `{core}/references/sessions.md` says (`reporting: "none"`, the `ticket-lead` route), with `useWorktree: true` (its own branch; Nimbalyst makes it from its "Default base branch" setting, by default `origin/master`, which can be far behind local `master`; step 4 moves it), title `Ticket lead <ref>: <ticket title>`, and the prompt `Brief: <brief file path>. Read it fully before anything else.` No `/goal`: the Ticket Lead waits for its stages by ending its turns, as you do.
4. Name the worktree after the ticket: take its path from the result, or `list_worktrees`, and rename the branch Nimbalyst gave it with `git -C <worktree path> branch -m ticket/<ref>-<title slug>`, as the naming rule in `AGENTS.md` ("Sessions") says, with `-2`, `-3` on a re-drive. Nimbalyst's list keeps the old name, so from here on use the new one: in the merge and the branch removal. Then put it on the base, in the main checkout: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/ensure-worktree-base.ps1 -Worktree <worktree path> -Base <Base sha>`. It moves a worktree that has no commits and no files of its own to the base, does nothing when the branch is already on it, and refuses otherwise. The Ticket Lead runs the same script before its first stage, so no plan starts on an old tree whichever run comes first. Exit 0: record its `HEAD now:` line. Exit 1 or 2: the Ticket Lead stops at its own run; read the output, then treat it as a re-drive.
5. Record the session id, its branch and worktree path in your state file, then the watchdog. Handle the Ticket Lead's reports and your wakeups as `{core}/references/sessions.md` says ("On a report or a wakeup"); its full handoff is in `<ref>-ticket-handoff.md`, and its state file `<ref>-ticket-state.md` says which stage runs. A `[status] join-session` for a coached build: relay it as `{core}/SKILL.md` ("The user") says, and start no other session that drives the live machine until the Ticket Lead hands off. Its stages are its own: you talk to the Ticket Lead, never to them. Where `sessions.md` says a re-drive, launch a fresh Ticket Lead as "On a `blocked` handoff, or a re-drive" says.

A Ticket Lead's brief never asks for an independent review: only the plan's `followup_review_recommended: true` starts one (the user's decision, 2026-11-15; `{core}/references/review.md`).

## The gate's time

The gate (`tools/run-gates.ps1`, which `{workflow.merge_checks}` calls) runs before every merge and in CI, so a ticket that adds a gate step or a pure check makes every merge slower. That ticket is your decision, not an `(auto)` decision of its Ticket Lead: decide it before its launch, record it in your scope's notes, and name it in the brief (retro of epic-bramka-i-ci, P3 and L1; AD-20, "Czas bramki"). Measure the gate once per epic (the Backlog Lead: once per run), on the same machine: one gate run on `master` in the main checkout before your first merge, and one after your last. A figure from an earlier epic or from your scope's notes is no baseline: run the gate on `master`, and run it again when the gate's environment changes during the epic (a variable such as `__COMPAT_LAYER`, the .NET SDK, the machine), so that the figures you compare come from one environment. Write each figure into your scope's notes with its `master` SHA, date, machine, its `DOTNET-SDK version=` line and the value of `$env:__COMPAT_LAYER` in the shell that ran it; before you compare two figures, check that these match, else run the gate on `master` again first (retro of epic-luki-mapy, A6: 1357 s was measured with `__COMPAT_LAYER` and gave no comparison, and the notes called 1211 s, a gate of 5.7, the end of epic 4). When the time grew by more than 2 min, or passed 80% of the gate's budget (`-GateBudgetMinutes`; the script has no budget until DW-410 lands, so until then only the 2 min rule applies), record a decision in your scope's notes: keep the growth with its reason, or a follow-up that cuts it.

## On a `done` handoff: the merge

The merge routine, in this order; write each step's result into your state file as you go. Each commit on `master` in it takes the paths a script gave or the files you edited. Never build a commit's file list from `git status` of a folder: it also lists untracked files of other sessions (`dd21502e` took a `.template.md` this way).

1. **Check the handoff.** Merge only what you have checked: the branch is `ticket/<ref>-<title slug>` (`git -C <worktree path> branch --show-current`; a `worktree/*` name means step 4 of "Launching a Ticket Lead" was skipped, as for 6.6 and 6.7: rename it now, retro of epic-zywy-bieg-raz-na-epike, P8); the plan's status is final; its `## Verification` holds the unit and integration evidence the ticket's `verify` asks for (each test, build, self-test and simulator command with its exit code and a pass) and gives each live item `not-applicable` with the reason `live checks off`; with the verification stage on, its `## Verification checks` also has the verdict `pass` or `not-applicable` (a plan written before 2026-11-28 may carry `## E2E checks` instead); its `## Independent review` holds the evidence after a review; `<container>/build-metrics.jsonl` has the ticket's line, also for a ticket built with no stage session (missing: send the Ticket Lead back to its Finishing, step 2).
2. **Put the current `master` into the branch.** The checks pass only on a tree that holds the current `master` (AD-20, "Bramka na wyniku scalenia"). Run `git merge-base --is-ancestor master <branch>` in the main checkout. When it exits 1, merge `master` into the branch in the worktree: `git -C <worktree path> merge --no-edit master`. Then, before any check, look at the result: `git -C <worktree path> diff --name-only --diff-filter=U` prints nothing, and `git -C <worktree path> grep -n -E "^(<<<<<<<|>>>>>>>)( |$)"` (the working tree; exit 1 means none) finds no conflict marker. An unmerged path or a marker: `git -C <worktree path> merge --abort` when the merge is still open, and send the ticket back (below). A gate on an unfinished merge is not a gate (epic-mapa-pokrycia 3.16: one of 4 runs was invalid for this reason).

   **Send the ticket back** for a merge of `master`, not a re-drive: the Ticket Lead resolves the conflict with the intent of its plan, on its own branch, and checks for conflict markers (`git diff --check`, `git grep`) before it commits the merge (`fp-ticket-lead`, `references/merge-master.md`; retro of epic-kontrakt-strony-headless, C3, 2026-12-11 (auto)). A branch that only lacks newer `master` commits needs no send-back: this step merges them. `send_prompt` to the Ticket Lead, `messageKind: "instruction"`: "`master` `<sha>` does not merge into `<branch>` without conflicts in `<files>`. Run the merge of master and send a new `[handoff]`." Write it into your state file and schedule the watchdog. On its new `done` handoff, start this routine again from step 1. Re-drive only when it hands off `blocked`, when its session is gone or in error, or when the second send-back for the same ticket fails.
3. **Run the checks.** In the worktree, every entry of `{workflow.merge_checks}` passes, each run once; no test that needs the desktop (one that opens a real window or an app, or takes the foreground) runs. A check runs once more only as "A red the ticket did not cause" below says for the gate. A `FAIL gate-mutex` line means another gate held the machine for the whole wait: the gate could not run, the ticket is not red. Run the gate again later, and write no DW entry for it.
   **Ask for a quiet window before the last gate** when another Lead (Epic or Backlog Lead) runs at the same time (2026-12-13 (auto); backlog-36 and 37 each lost a gate to a moving `master`, backlog-38 asked and lost none). `send_prompt` to it, `messageKind: "instruction"`: "Do not merge into master during my gate window (about 25 min); I will tell you when master is free." The other Lead replies and holds its merges; it may still do "merge master" into its own branches. It sends the first Lead `master moves: <reason>` only for an urgent merge, and that merge moves the first gate (steps 2 and 3 again). The first Lead sends "master wolny" to it after its merge, or when it gives up the window. No lock file: this is a message, not a script. Write the window and its end into your state file.
4. **Check `master` again.** Just before the merge, run `git merge-base --is-ancestor master <branch>` again. Exit 0: go to step 5. Exit 1: `master` moved during the checks. Merge without a new gate only when the rule "`master` moved by files the gate does not read" below allows it. Else do steps 2 and 3 again: that is a run after a code change, not a run to hide a flaky test.
5. **Merge.** In the main checkout `git merge --no-ff -F <message file> <branch>`, with the message of "The merge message" below, and the first-parent check of `{core}/references/doc-merges.md` ("On a handoff: the merge", step 3). A merge conflict (`master` moved after step 4): `git merge --abort`, and go back to step 2. `build-metrics.jsonl` does not conflict: `.gitattributes` merges it by union, so each branch's line is kept.
6. **Number the DW entries** the branch brought in (the DW rule of `{core}/references/sessions.md`, "Launching"): `uv run {core}/scripts/dw_number.py --deferred <the initiative's deferred-work.md> <each file of git diff --name-only HEAD^1 HEAD>`, right after the merge, while `HEAD^1` is the `master` before it. Write the merge commit's SHA into your state file; when another commit came onto `master` before this step (a resumed session), add `--base <merge sha>^1`. It numbers a placeholder only when the merge added its entry heading (`### DW-NEW-<ref>-<k>`) to a `deferred-work.md`, and replaces it only in the lines the merge brought in. Every other placeholder is a mention and keeps its text, which is listed under `kept`: an older line, such as "formerly `DW-NEW-retro-1`" in a numbered entry, and a new line that quotes an old placeholder (4.21: a new plan file that named `DW-NEW-retro-kontrakt-2`). A placeholder under `undeclared` is cited by the merge but has no entry heading: correct the heading or the citation in the working tree, then run the script again with `--base <merge sha>^1`. Add `--commit "chore(dw): number the DW entries of <ref>"`: the script commits exactly the files of its `changed` list, by path, and nothing else (no commit when the list is empty). Its JSON gives the SHA under `commit`. Exit 2: the files are numbered but not committed; read `commit_error`, fix the cause and commit the `changed` files by path.
7. **The tracker: `done`.** On a tracker store: send the row of `push <tickets ref>` (it maps the plan's `done`) with `tracker_update`, then run `push <tickets ref> --sent`; when its `mirrored` list is not empty, commit the leaf file by path (`chore(tickets): mirror tracker status of <ref>`). Check with `find <tickets ref>`, run through the wrapper (no tracker query needed), that its `state` is `done`. Without `--sent` the leaf keeps its old `tracker_status`, which wins over the plan's `done`: `phase.py` and `next` then see an open ticket (epic-mapa-pokrycia: 22 done leaves said `backlog`).
8. **Remove the worktree** and its branch as `{core}/references/doc-merges.md` ("Removing a worktree") says.

### A red the ticket did not cause

One rule for your merge checks and for the gate of a dev stage (`fp-ticket-lead` puts it into the dev brief; retro of epic-luki-mapy, P2 and P5: 5.8 wrote DW-483 and ran once more, 5.5 ran again with no entry). The cause is outside the ticket's code only when the log of the red step shows it: an error of the system (as `Start-Process` "A device attached to the system is not functioning" in 5.8), or a timeout while a load run that did not hold the gate mutex ran beside it (the other session's plan or handoff names the run and its times). Then:

1. First the DW entry of the flaky test or step: the step, the log line, the cause. In the ticket's worktree it is `DW-NEW-<ref>-<k>`, `<k>` the next after the branch's own (the DW rule of `{core}/references/sessions.md`, "Launching"), committed by path on the branch; step 6 numbers it. An entry for that cause exists already: cite it and write none.
2. Then one more run of the gate on the same code. Green: go on, and name the entry in your state file and handoff. Red again: the ticket is red.

A red whose log shows no such cause is the ticket's: do not run it again.

A known flaky test is the one exception, and it is your decision, not one more run. Merge after a red gate only when all of these hold: each red test of that gate has a DW entry for its flakiness; each passes when run alone on the same code (the command and its exit code recorded); and the branch changes nothing under `src/` and `tests/` (`git diff --name-only <base> <branch> -- src tests` prints nothing). Before the merge, write it into your scope's notes as a dated `(auto)` decision, committed by path on `master`: the ticket, each gate log with its last line, each red test with its DW entry and its alone run. A ticket that hands off `blocked` on such a red (the gate of a review stage, as 6.16) is merged only with that record; without it, it is a `blocked` handoff (below). 6.16 was merged after two red gates on DW-520 and DW-485 with no record (retro of epic-zywy-bieg-raz-na-epike, P3 and P4).

### `master` moved by files the gate does not read

Decision 2026-12-06 (auto), Process Lead (Smithy), on the Epic Lead's rule of epic-mapa-pokrycia (its `Notes`, 2026-12-05: merge without a new gate when the new `master` commits touch only files disjoint from the branch and come from other Leads' gated tickets). Accepted with a narrower condition. Files that are disjoint are not enough: a backlog ticket that changes a C# type or a check module in another file can break the branch's tests, and each ticket's own gate ran without the other's change. The merge result would then be a tree that no gate saw, which is what AD-20 forbids. Only a change that the gate does not read cannot make the merge result red.

In step 4, merge without a new gate only when each path of `git diff --name-only <base> master` (in the main checkout; `<base>` is `git merge-base master <branch>`, the `master` the gate saw) is one of these:

- under `.agents/` or `_bmad/`, or `AGENTS.md`, `skills-lock.json`; but not `_bmad/custom/fp-lead-core.toml`, which holds `{workflow.merge_checks}`: a new check there must run on the branch;
- under `_bmad-output/`, except the UX folders (`ux-*`): a test reads `DESIGN.md` there (`OskWindowSourceTests`).

Any other path (`src/`, `tests/`, `tools/`, `web/`, `.github/`, a project or build file, a UX document): do steps 2 and 3 again. Write into your state file the commits you merged over and the result of the path check. The rule takes the files the gate reads today (`tools/run-gates.ps1` and its tests read none of the listed folders except UX). A Lead that sees a ticket make the gate read one of them names it as a `process:` line under `Open`, and the Process Lead removes that folder from the list. AD-20 has no such exception yet: the Initiative Lead takes it to Winston.

### The merge message

A release takes from `master` only the tickets the user accepted and reverts the merges of the others, so the release scripts read from each merge commit which ticket it brought and its tracker item (`_bmad-output/research-release-strategy/research-release-strategy.md`, §6.2, P1; the user's decision, 2026-12-05). Without the trailers they can only guess from the subject, and only for the active initiative. Write the message into a file in `{workflow.briefs_folder}`:

```text
<merge subject>

Ticket: <ticket trailer>
Tracker: <tracker_id>
```

- `<tracker_id>` is the ticket's own tracker key (`MED-<n>`), from the `tracker_id` in its leaf file's frontmatter. A ticket with no `tracker_id` (never published) gets no `Tracker:` line; write no key you did not read.
- Check right after the merge: `git log -1 --format="Ticket=%(trailers:key=Ticket,valueonly,separator=)|Tracker=%(trailers:key=Tracker,valueonly,separator=)"` prints exactly `Ticket=<ticket trailer>|Tracker=<tracker_id>` (`Tracker=` empty only for a ticket with no `tracker_id`). Any other output: `git commit --amend -F <fixed file>` before the next commit on `master`.

## On a `blocked` handoff, or a re-drive

Decide the gap yourself (auto mode), with the BMad session that fits it at your scope (`{core}/SKILL.md`, "BMad sessions at your scope"). Write the decision, dated and marked `(auto)`, into its decision record, commit that by path on `master`, then launch a fresh Ticket Lead whose brief names the earlier branch; keep that branch until the ticket is merged, because the new session may build from it. When a live observation overturns the premise of a decision, keep the decision and change only its mechanism, with the evidence in the same record. Two failed attempts on one decision send the ticket to Sofia to split or drop it. A gap that needs a change to an artifact above your scope goes up under `Open` with `Status: blocked` when the ticket cannot go on without it; go on with the other tickets meanwhile when their order allows.
