# Sessions in Nimbalyst

How every Lead launches a delegate, hears back from it and keeps it moving, with Nimbalyst's own session tools. A delegate is a full Nimbalyst session the user can open and talk to, nested under yours on the Sessions board.

## How the result comes back

Every session is launched with `reporting: "none"` and sends its reports itself: `send_prompt` to the `sessionId` of the session that launched it, `messageKind: "instruction"`, the kind that wakes an idle session at once. Not `reporting: "final"` or `"messages"`: Nimbalyst stops both for good once the user types into the child (`child-user-takeover`, Nimbalyst 0.84.5, read in its code 2026-11-29, ran on UM760), and the user talks to Leads (the user's decision, 2026-11-29). Not `messageKind: "report"` or `"status"`: those never wake an idle session, which left the old Orchestrator's handoffs queued for 25 to 131 minutes (epic-netflix-stabilization, 2026-11-10/11).

## The reporting contract

A session sends its parent only these, each once, and then ends its turn (after `[status] user-matters` it first sends its `[handoff]`):

| Message | When | Who sends it |
|---|---|---|
| `[handoff]` | the work it was given is done or stopped; a correction is a new `[handoff]` | every session |
| the answer to a `question` from its parent | always | every session |
| `[status] needs-user` | a decision that `AGENTS.md` keeps for the user | a Lead; the parent relays it up unchanged |
| `[status] join-session` | a `coached` session waits for the user | a Lead; the parent relays it up unchanged |
| `[status] user-decision` | the user decided, in this session, something in the parent's scope or above | a Lead |
| `[status] user-matters` | matters for the user still wait when the Lead ends; sent just before its last `[handoff]`, in the same turn (`{core}/SKILL.md`, "The user") | a Lead; the parent takes them over |
| `[status] process` | a defect in a skill or in the Lead tooling stops the Lead's work (`{core}/SKILL.md`, "Process requests") | a Lead; each parent relays it up unchanged to the Program Lead, which sends it to the Process Lead |

Any `[status]` may end with an `Open:` line of `process:` lines that ride on it (`{core}/SKILL.md`, "Process requests"); the Program Lead takes them out before it relays the rest.

One message goes down, not up: `[status] instructions-changed`, after the Process Lead merged a change to files the Leads read. The Process Lead sends it to the Program Lead (as top Lead, to each running Lead, `fp-process-lead`), and each Lead sends it on unchanged to its child Leads, as `{core}/SKILL.md` ("Instructions changed") says. Only Leads get it, with `send_prompt`, `messageKind: "instruction"`, so it wakes an idle Lead and reaches a working one after its turn:

    [status] instructions-changed
    From: <Process Lead title and sessionId>
    SHA: <master SHA after the last merge>
    Files: <changed paths, comma-separated>
    What: <one sentence on what changed>
    Main checkout: <absolute path>

No progress and no acknowledgement go up: the parent does not confirm a report, and a child answers only a `question`, so no loop starts. Progress goes into the Lead's state file ("The state file"), which the parent and the user read themselves.

A message stays under 1800 characters. The full `[handoff]` is first written to the session's handoff file, `{workflow.briefs_folder}/<brief name>-handoff.md` (the brief file's name without `.md`; a brief sent inline: a short name of the task), and its `Result:` starts with that path. The file holds the facts themselves, never only a pointer such as "see message": the watchdog and a resumed Lead read the file, not the message (4.2, 4.13 and 4.16; retro of epic-kontrakt-strony-headless, P5). A `send_prompt` result without `queuedPromptId`: send once more; a second failure goes into the state file, and the parent's watchdog still finds the handoff file.

## The state file

`{workflow.state_folder}/<scope>-state.md` (`program-state.md`, `initiative-<slug>-state.md`, `epic-<slug>-state.md`, `backlog-state.md`, `<ref>-ticket-state.md`, `process-state.md`). A relative folder starts at the root of the main checkout, also for a Lead in a worktree: the parent folder of `git rev-parse --path-format=absolute --git-common-dir`. Make the folder when it is missing. It is git-ignored and holds the only copy: never commit it or delete another Lead's file. Briefs, handoffs, logs and the program queue stay in `{workflow.briefs_folder}`. A Lead whose state file is still in `{workflow.briefs_folder}` (the place before 2026-12-27) moves it with the same name at its next turn, before it writes to it, and moves its open matters for the user into the section below; until then the scripts read both folders, and the state folder wins.

The file holds the phase, the sessions in flight (title, id, since when), the last report handled from each, the decisions taken in the session (`(auto)` and the user's), and the header and the matters for the user below; the Lead writes it after every launch, every report handled and every wakeup. It is the session's memory, not the source of the phase, which still comes from the tree.

Start the state file with this header after its `# ` title line: `key: value` lines up to the first blank line. `{core}/scripts/lead_state.py` reads it to tell the Process Lead which Leads run. Overwrite the values in place.

    session: <your sessionId>
    status: running | waiting | done | archived
    next_watchdog: YYYY-MM-DD HH:MM
    updated: YYYY-MM-DD HH:MM

`running`: you wait on a session you launched; `waiting`: you wait only on the user or on a go from your parent; `done`: you sent your last handoff; `archived`: the session is archived. A state file without the header stays valid.

At each of those writes, set `updated` to now (`Get-Date -Format "yyyy-MM-dd HH:mm"`) and `next_watchdog` to the time of the wakeup you just scheduled (`(Get-Date).AddHours(<its hours>).ToString("yyyy-MM-dd HH:mm")`; `none` when you scheduled none). Take both from the clock, never estimate them (a header of 2026-12-12 said `updated: 13:35` at 13:21); set `status: done` before your last handoff. Free-form entries go below the older ones, in time order. Your parent reads `next_watchdog` to find a wakeup that did not come ("On a report or a wakeup"). In epic-luki-mapy the header said `next_watchdog: 18:50` for the whole run while the wakeup of 18:58 did not come until 23:33, and two ended Ticket Leads still said `running` (retro of epic-luki-mapy, P3).

Below the header comes the section with the matters for the user (`{core}/SKILL.md`, "The user"), then a `## ` heading, then the free-form text: the section ends only at the next `## ` heading. The heading and the field names are fixed, because `{core}/scripts/user_actions.py` reads them. The id holds a-z, 0-9, `.` and `-`, does not change and is unique over all state files, so start it with your scope. Indent by two spaces each line that continues a field. Leave the section empty when nothing waits.

    ## Sprawy do użytkownika

    ### program-podpis-instalatora: Certyfikat do podpisu instalatora

    - Co zrobić: Wybierz A (kup certyfikat, zalecane) albo B (wydanie bez podpisu). Odpowiedz w sesji „Program lead: mediastation”.
    - Dlaczego: Bez podpisu Windows ostrzega przed instalatorem.
    - Od kiedy: 2026-12-27
    - Co blokuje: Ticket 6.4 i wydanie 1.0.

    ## Dziennik

## Launching

1. **Route.** `{workflow.routes}` maps each delegate to a `model` and an `effort`: a Lead by its key (`program-lead`, `initiative-lead`, `epic-lead`, `backlog-lead`, `ticket-lead`, `process-lead`), a ticket build's stage by its key in `fp-ticket-lead` (`build-plan`, `build-dev`, and `build-verification` while that stage is on), any other session by the skill it runs (Sofia by `bmad-agent-po`, an independent review by `bmad-review`). No key: `default`. Then apply the routing mode: just before each launch, read `routing_mode` in `_bmad/custom/fp-lead-core.toml` of the main checkout (not the value from your activation; a missing key is `optimal`; when `routing_mode_until` is set and the current time (`Get-Date`, with its offset) is past it, the mode is `optimal`), and replace the route's `model` with its entry in `{workflow.routing_modes}.<routing_mode>`; a model with no entry stays, and `effort` does not change. A mode with no table: use `optimal` and say so in your handoff.
2. **Brief.** Self-contained, because the delegate starts cold with only the brief and the repository, in the language `_bmad/custom/languages.toml` gives agent-to-agent traffic. In this order:
   - the activation line, first: "Use the `<skill>` skill for this task: invoke it before doing anything else." In words, not `/<skill>`, which only a person's typing expands;
   - who launched it and why: your session's title and `sessionId` (`get_session_summary` with no argument prints your own title and id in its first line; in a worktree `list_recent_sessions` can return nothing). For a Lead this line is also its parent: a Lead whose brief has it relays the user's decisions to it (`{core}/SKILL.md`, "The user");
   - the task, what "done" means, and every decision already taken, so it does not ask again;
   - for a Lead, the run's mode argument, one line, as you got it: `Mode: <words>`, for example `Mode: headless architecture=coached` (`{core}/SKILL.md`, "The mode"); omit it when you got none; and the line `Program queue: <path>` when you have one (`{core}/SKILL.md`, "The program queue");
   - the context: paths, SHAs, ticket ids, the machine evidence came from; quote exact text where wording matters (verdicts, log lines); check cheap facts before passing them on. A fact about the tree (the state of a file, the owner of a DW entry, a count) comes from the tree at the time you write the brief, not from memory or an earlier report: read it then and give its file and line (retro of epic-mapa-pokrycia, P4: three briefs gave facts that were no longer true);
   - limits: what it must not do and what is out of scope;
   - for a session that works in a ticket's worktree (a Ticket Lead, its stages, a review) or in a document worktree (`{core}/references/doc-merges.md`), the DW rule, written out: a new entry in `deferred-work.md` gets no number, but the placeholder `DW-NEW-<ref>-<k>` (`<k>` counts the entries this branch adds, from 1), at the start of its heading (`### DW-NEW-<ref>-<k>: <title>`) and wherever it is cited, because two worktrees that read the same file give the same next number (epic-bramka-i-ci, DW-406 twice); the owner of a new entry is never the ticket that is merged or "Epic Lead": name the ticket that will repair it, or `backlog`; the Lead that merges the branch numbers it (`{core}/references/ticket-builds.md`, "On a `done` handoff"; for a document branch `{core}/references/doc-merges.md`, which also gives the same rule for AD numbers). A session in the main checkout numbers its new entry itself: the next number after the highest `DW-<n>` in the file at HEAD, in the same commit as the entry;
   - its tags, one line, `Tags: wf-<step> skill-<skill> role-<role> [epic-<slug>] [ticket-<ref>]` per `AGENTS.md` ("Sessions"), with "add these with `update_session_meta` in your first call": the step is the one the session serves (a Lead, the Ticket Lead too, `wf-lead`; the stages and reviews of a ticket build `wf-build`; a retro's remediation entries by Sofia `wf-retro`, a Program Lead's research `wf-program`, a Process Lead's delegates `wf-process`), the skill is the one in its activation line, the role is the words before the colon in its title, without a ticket ref;
   - the reporting section below, with your title, your id and its handoff file filled in.

   A brief over about 3500 characters goes into a file under `{workflow.briefs_folder}`, and the prompt names that file; a `/goal` prompt stays under 4000 characters, because a longer one is refused. Write the whole brief, and its file when it has one, before you call `spawn_session`: the session reads it when it starts (retro of epic-mapa-pokrycia, P4: brief 3.22 was written after its session started).
3. **Launch** with `spawn_session`: `title` per the naming rule in `AGENTS.md` ("Sessions"), `prompt`, `model` and `effortLevel` from the route, `reporting: "none"`. No `isolated` and no `besideCaller`: the session stays under yours, where `list_spawned_sessions` finds it. `useWorktree: true` only where your Lead's skill says (the Epic or Backlog Lead, when it launches a Ticket Lead) and for a BMad session that writes files, as `{core}/references/doc-merges.md` says. Nimbalyst makes that worktree from its project setting "Default base branch" (by default the remote's default branch, `origin/master` after a fetch), not from local `master`, and `spawn_session` takes no base: `{core}/references/ticket-builds.md` moves the worktree with `tools/ensure-worktree-base.ps1` before the first stage. On exit 0 that script also copies the git-ignored `_bmad/custom/config.user.toml` from the main checkout when the worktree has none (its `CONFIG` line); without that file `tickets.py find` in the worktree stops with "no active initiative". Not `create_session` (a meta-agent worker with a tool scope) and not `notifyOnComplete` (the legacy form of `final`). Record the `sessionId` it returns in your state file. `spawn_session` takes no tags: the delegate adds them from its brief. It refuses a fifth child in flight and a 51st unarchived child of one parent (Nimbalyst 0.84.5): near 50, say so in your state file and under `Open`.
4. **Watchdog.** `schedule_wakeup` for the hours `{core}/SKILL.md` ("Waiting") gives, with a prompt naming the sessions you wait for, then end your turn. It is the only sign of a session that stopped without a report: stuck inside a turn, at a usage limit, waiting for a permission, or in error. It replaces your earlier one, so one is pending at a time.

## The reporting section of a brief

```markdown
## Reporting
This session was launched by the Nimbalyst session "<parent title>" (sessionId `<parent sessionId>`). Nimbalyst passes nothing on by itself: send each report yourself with `send_prompt` to `<parent sessionId>`, `messageKind: "instruction"`, once, then end your turn (after `[status] user-matters`, first send the `[handoff]`). Send only the `[handoff]` below, the answer to a question from that session and, as a Lead, `[status] needs-user`, `[status] join-session`, `[status] user-decision`, `[status] user-matters` and `[status] process` and, as Process Lead, `[status] instructions-changed` (`fp-lead-core`, `references/sessions.md`, "The reporting contract"); no progress and no acknowledgement. Your own sessionId: `get_session_summary` with no argument, first line.
Write the full handoff to `<handoff file>` first (overwrite it on each correction). The message stays under 1800 characters, and its `Result:` starts with that path.
Do not ask the user: when a decision is not yours to take, hand off with `Status: blocked` and the question under `Open`. When the work is finished, or you are blocked, or the user stops it, send this handoff; if something changes afterwards, send a corrected one:

    [handoff] <short title of the task>
    From: <this session's title and sessionId>
    Status: done | partial | blocked | stopped by the user
    Result: what you did and what came of it, in a few sentences, with the machine it ran on.
    Changes: files, commits (SHA), ticket statuses, or "none".
    Open: decisions or follow-ups left for the session that launched you, or "none".
```

For a `coached` session (`{core}/SKILL.md`, "The mode"): the acceptance session, a coached build and a coached document session, replace "Do not ask the user" with "Work with the user in this session as the skill says"; the rest stays.

## On a report or a wakeup

A report is a prompt that starts with `[HH:MM · session: <title> (<id>)]` from a session in `list_spawned_sessions`, its text starting with `[handoff]` or `[status]`. The same `From:`, title and `Status:` a second time: handle it once. When the message does not hold what you need, read the handoff file its `Result:` names.

On the first report or wakeup that concerns a session, check its tags: `list_recent_sessions` with its title as `query` and `searchField: "title"` prints them (`Tags: #...`). A tag from its brief's `Tags:` line missing: `update_session_board` with its `sessionId` and the full list, its current tags plus the missing ones, because the call replaces the list.

- **`[handoff]`**: check what is cheap to check (a SHA in `git log`, a file that should exist, a ticket's status in `status`, run through the wrapper of `{core}/references/tickets.md`), then carry on as your Lead says. Something missing or unclear: `send_prompt` it a question (`messageKind: "question"`).
- **`[status] needs-user`, `[status] join-session`**: relay as `{core}/SKILL.md` ("The user") says.
- **`[status] process`**: relay it up unchanged, its `From:` line kept; the Program Lead sends it to the Process Lead (`fp-program-lead`).
- **`[status] instructions-changed`**: from your parent; act and send it on as `{core}/SKILL.md` ("Instructions changed") says.
- **`[status] user-decision`**: record it where its owner keeps it (or send it to the session that owns that artifact), dated and marked `(user)`; one above your scope goes up the same way, its `From:` line kept.
- **`[status] user-matters`**: add the entries to your own state file as `{core}/SKILL.md` ("The user") says; the `[handoff]` of the same Lead follows. When that message was lost, take the entries from the Lead's handoff file.

After every launch and every report handled, update your state file and schedule the watchdog.

On a wakeup, and on a turn the user starts, `list_spawned_sessions`, then for each session you launched that has not handed off (`get_session_status` for its state and last response):

| What you find | What to do |
|---|---|
| working | nothing |
| a `coached` session with the user | nothing: that is the user's time |
| waiting for a permission or a question | `respond_to_prompt`, the recommended option (auto mode), unless `AGENTS.md` keeps that decision for the user: then `[status] needs-user` (as top Lead, `notify_user`) |
| the usage-limit message or menu (`Enter to confirm · Esc to cancel`) | `schedule_wakeup` just after the reset it names, then `send_prompt` it to continue |
| idle, its handoff file newer than the last report you handled from it | handle the file as its `[handoff]`: the message was lost |
| an idle Lead whose state file says `status: running` and a `next_watchdog` ahead, or less than 15 min ago | nothing: it waits on its own sessions |
| an idle Lead whose state file has no header and a watchdog line still ahead (`lead_state.py` gives the hint `running`) | nothing: it waits on its own sessions |
| an idle Lead whose state file says `status: running` and a `next_watchdog` 15 min ago or more (`uv run {core}/scripts/lead_state.py --state-folder "{workflow.state_folder}" --folder "{workflow.briefs_folder}"` lists it under `running` with its `next_watchdog`; compare that with the `now` it prints) | its wakeup did not come: one `send_prompt` (`messageKind: "instruction"`): "Your wakeup of <next_watchdog> did not come: do your wakeup now (`fp-lead-core`, `references/sessions.md`, "On a report or a wakeup")." Write it into your state file. The same Lead overdue again at your next wakeup, with no new `updated`: send it once more, and put `process: wakeup of <its title> lost twice (<both next_watchdog times>)` under `Open` of your next message up |
| an idle Epic Lead after its handoff "inception done, waiting for the build go" | nothing: it waits for your build go, which you send to this same session |
| idle otherwise, without a handoff | one `send_prompt` (`messageKind: "instruction"`): "finish the task and send the `[handoff]` from your brief"; the second time, your Lead's re-drive, or `Status: blocked` with the reason "stopped twice without a handoff" |
| an error | `get_session_result` for what failed (on a stage session only: a Lead's result is too large to read); relaunch once with the same brief plus what failed; a second error is `blocked` |

A restart of the machine or of Nimbalyst loses the pending wakeups, and no session starts again by itself: on 2026-12-12 ALDER restarted at 09:14 and stopped at 11:34 (Kernel-Power 41), and no Lead woke for about 3.5 h. Then the user's turn starts the top Lead, which wakes the Leads below it by the rows above, and each of them does the same.

On a wakeup, also run `cleanup_worktree.py` again for each path on the `leftover folders:` line of your state file (`{core}/references/doc-merges.md`, "Removing a worktree"). A leftover alone is no reason to schedule a wakeup.

Schedule the next wakeup only while a session you launched is still working, or while you wait for your turn in the program queue (`{core}/references/ticket-builds.md`, "The program queue"); nothing to wait for but the user, nothing to schedule.

Never poll: no loop of `get_session_status`, sleeps or `consume_session_inbox`. Between reports and wakeups, end your turn.

## Messages to a running delegate

A decision, an instruction or a re-drive goes with `send_prompt`, `messageKind: "instruction"`, which starts an idle session at once; a question with `"question"`. A session under `/goal` takes a prompt only after its current turn; a stage reads its queue with `list_queued_prompts` before a gate or a full test run (`fp-ticket-lead`, "The queue").

## A delegate's own sessions

A delegate that may launch a session (`AGENTS.md`, "Sessions") launches it the same way, `reporting: "none"` with a reporting section naming itself, and waits for its `[handoff]` by ending its turns. When its work depends on that handoff only to pass it on, it sends that handoff on unchanged to its own parent, its `From:` line kept.
