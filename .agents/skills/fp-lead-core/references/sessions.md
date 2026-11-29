# Sessions in Nimbalyst

How every Lead launches a delegate, hears back from it and keeps it moving, with Nimbalyst's own session tools. A delegate is a full Nimbalyst session the user can open and talk to, nested under yours on the Sessions board.

## How the result comes back

Launched with `reporting: "final"`, a session notifies its parent every time it ends a turn, errors or waits for input: Nimbalyst starts the parent's next turn with a `[Child Session Update]` naming the session, its status, the event (`session:completed` at a turn's end) and its recent messages. It fires on every turn, not only the last one (tested 2026-11-11, `Test A`/`Test B` sessions, ran on UM760). So the delegate's handoff is simply its last message, marked `[handoff]`; it sends nothing itself.

Two limits of that update (Nimbalyst 0.84.5, read in its code 2026-11-29, ran on UM760): it lists only the session's last 3 messages, oldest first, each cut at 2000 characters with `...`, so the `[handoff]` is the **last** item; and once the user types a message into the session directly, Nimbalyst stops its updates to the parent for good (`child-user-takeover`). So every delegate also writes its full handoff to a file (the handoff section below), and sends its handoffs itself once the user has typed into it.

Do not build on `send_prompt` with `messageKind: "report"` or `"status"`: those never wake an idle session and wait until something else starts its next turn, which left the old Orchestrator's handoffs queued for 25 to 131 minutes until the user opened its session (epic-netflix-stabilization, 2026-11-10/11).

## Launching

1. **Route.** `{workflow.routes}` maps each delegate to a `model` and an `effort`: a Lead by its key (`program-lead`, `initiative-lead`, `epic-lead`, `ticket-lead`), a ticket build's stage by its key in `fp-ticket-lead` (`build-plan`, `build-dev`, and `build-verification` while that stage is on), any other session by the skill it runs (Sofia by `bmad-agent-po`, an independent review by `bmad-review`). No key: `default`.
2. **Brief.** Self-contained, because the delegate starts cold with only the brief and the repository, in the language `_bmad/custom/languages.toml` gives agent-to-agent traffic. In this order:
   - the activation line, first: "Use the `<skill>` skill for this task: invoke it before doing anything else." In words, not `/<skill>`, which only a person's typing expands;
   - who launched it and why: your session's title and `sessionId` (`get_session_summary` with no argument prints your own title and id in its first line; in a worktree `list_recent_sessions` can return nothing). For a Lead this line is also its parent: a Lead whose brief has it relays the user's decisions to it (`{core}/SKILL.md`, "The user");
   - the task, what "done" means, and every decision already taken, so it does not ask again;
   - for a Lead, the run's mode argument, one line, as you got it: `Mode: <words>`, for example `Mode: headless architecture=coached` (`{core}/SKILL.md`, "The mode"); omit it when you got none;
   - the context: paths, SHAs, ticket ids, the machine evidence came from; quote exact text where wording matters (verdicts, log lines); check cheap facts before passing them on;
   - limits: what it must not do and what is out of scope;
   - with `{workflow.live_checks}` false, the line `Live checks: off` in the brief of every session except the user's acceptance (`fp-acceptance`), with what it means, written out: the session runs no `tools/check-*` live check (a `-SelfTest` run is a self-test, not a live check), does not launch the app or Edge and does nothing on the Netflix account; it runs only tests, builds, self-tests and simulators, leaves out of every test command the tests that need the desktop (they open a real window or an app, or take the foreground) with the filter that `{workflow.merge_checks}` names, and gives each live item `not-applicable` with the reason `live checks off`. A Lead copies the line into the brief of each Lead it launches; the Ticket Lead writes it into its stage briefs as `fp-ticket-lead` ("The switches") says;
   - its tags, one line, `Tags: wf-<step> skill-<skill> role-<role> [epic-<slug>] [ticket-<ref>]` per `AGENTS.md` ("Sessions"), with "add these with `update_session_meta` in your first call": the step is the one the session serves (a Lead, the Ticket Lead too, `wf-lead`; the stages and reviews of a ticket build `wf-build`; a retro's remediation entries by Sofia `wf-retro`, a Program Lead's research `wf-program`), the skill is the one in its activation line, the role is the words before the colon in its title, without a ticket ref;
   - the handoff section below, with your title, your id and its handoff file filled in: `{workflow.briefs_folder}/<brief name>-handoff.md`, the brief file's name without `.md` (a brief sent inline: a short name of the task).

   A brief over about 3500 characters goes into a file under `{workflow.briefs_folder}`, and the prompt names that file; a `/goal` prompt stays under 4000 characters, because a longer one is refused.
3. **Launch** with `spawn_session`: `title` per the naming rule in `AGENTS.md` ("Sessions"), `prompt`, `model` and `effortLevel` from the route, `reporting: "final"`. No `isolated` and no `besideCaller`: those report nothing back. `useWorktree: true` only where your Lead's skill says (the Epic Lead, when it launches a Ticket Lead). Nimbalyst makes that worktree from its project setting "Default base branch" (by default the remote's default branch, `origin/master` after a fetch), not from local `master`, and `spawn_session` takes no base: `fp-epic-lead` moves the worktree with `tools/ensure-worktree-base.ps1` before the first stage. Not `create_session` (a meta-agent worker with a tool scope) and not `notifyOnComplete` (its legacy form). Record the `sessionId` it returns. `spawn_session` takes no tags: the delegate adds them from its brief.
4. **Watchdog.** `schedule_wakeup` for the hours `{core}/SKILL.md` ("Waiting") gives, with a prompt naming the sessions you wait for, then end your turn. Updates arrive only while Nimbalyst runs, and a session stuck inside a turn sends none; the wakeup catches both. It replaces your earlier one, so one is pending at a time.

## The handoff section of a brief

```markdown
## Handoff
This session was launched by the Nimbalyst session "<parent title>" (sessionId `<parent sessionId>`). Nimbalyst tells it each time you end a turn and passes on your last message, so you send nothing yourself: no `send_prompt` to it.
Write the full handoff to `<handoff file>` first (overwrite it on each correction). Then end your turn with a short `[handoff]` under 1500 characters: its `From:`, `Status:`, `Result:` and `Open:` lines, and `Result:` names that file. Your own sessionId: `get_session_summary` with no argument.
If the user types a message into this session (a prompt with no `[HH:MM · session: ...]` prefix, not a `[Child Session Update]`, not your own wakeup, no `<NIMBALYST_SYSTEM_MESSAGE>`), Nimbalyst no longer passes your turns to the session above. Then answer the user, send `<parent sessionId>` one `[status] parent-link-off`, and from then on send it each new or changed `[handoff]` and `[status]` yourself, once, with `send_prompt` (`messageKind: "instruction"`, the kind that wakes it).
Do not ask the user: when a decision is not yours to take, end with `Status: blocked` and the question under `Open`. When the work is finished, or you are blocked, or the user stops it, end your turn with exactly this message and nothing after it; if something changes afterwards, end a later turn with a corrected one:

    [handoff] <short title of the task>
    From: <this session's title and sessionId>
    Status: done | partial | blocked | stopped by the user
    Result: what you did and what came of it, in a few sentences, with the machine it ran on.
    Changes: files, commits (SHA), ticket statuses, or "none".
    Open: decisions or follow-ups left for the session that launched you, or "none".
```

For a `coached` session (`{core}/SKILL.md`, "The mode"): the acceptance session, a coached build and a coached document session, replace "Do not ask the user" with "Work with the user in this session as the skill says"; the rest stays.

## On a child update or a wakeup

Read the **last** item of the update's recent messages: that is the session's last message. When it is cut (it ends with `...`), read the session's handoff file. Read its status with `get_session_status` when the update does not say it. A `send_prompt` from a session you launched that carries its `[handoff]` or `[status]` is handled as its update, once. After its `[status] parent-link-off`, its updates no longer come: its handoffs come only by its own `send_prompt` or in its handoff file, so keep the watchdog.

On the first update from a session, check its tags: `list_recent_sessions` with its title as `query` and `searchField: "title"` prints them (`Tags: #...`). A tag from its brief's `Tags:` line missing: `update_session_board` with its `sessionId` and the full list, its current tags plus the missing ones, because the call replaces the list.

- **That last message starts with `[handoff]`**: check what is cheap to check (a SHA in `git log`, a file that should exist, a ticket's status in `status`, run through the wrapper of `{core}/references/tickets.md`), then carry on as your Lead says. Something missing or unclear: `send_prompt` it a question (`messageKind: "question"`).
- **That last message starts with `[status]`**: informational, except `[status] needs-user` and a status naming a session the user must join: relay those as `{core}/SKILL.md` ("The user") says. Act on any other only where your Lead names that status.
- **Anything else, the session still working or waiting on the user** (a `/goal` turn that goes on, a `coached` session talking with the user): nothing to do. End your turn without a tool call.
- **Anything else, the session idle and not with the user**: it stopped without a handoff. One `send_prompt` (`messageKind: "instruction"`): "finish the task and end your turn with the `[handoff]` from your brief". Idle again without one at the next update or wakeup: your Lead's re-drive, or treat it as `Status: blocked` with the reason "stopped twice without a handoff".
- **Waiting for input**: the account's usage-limit menu (`Enter to confirm · Esc to cancel`): `schedule_wakeup` just after the reset it names, then `send_prompt` it to continue. A question or permission prompt in a session not working with the user: answer with `respond_to_prompt`, the recommended option (auto mode), unless `AGENTS.md` keeps that decision for the user: then, as top Lead, `notify_user`, one short message; otherwise end your turn with `[status] needs-user` (`{core}/SKILL.md`, "The user").
- **An error**: `get_session_result` for what failed; relaunch once with the same brief plus what failed; a second error is treated as `blocked`.

On a wakeup, `list_spawned_sessions` too: a session idle with a `[handoff]` you have not handled yet is handled now (its update was missed). Schedule the next wakeup only while a session you launched is still working; nothing to wait for but the user, nothing to schedule.

Never poll: no loop of `get_session_status`, sleeps or `consume_session_inbox`. Between updates and wakeups, end your turn.

## Messages to a running delegate

A decision, an instruction or a re-drive goes with `send_prompt`, `messageKind: "instruction"`, which starts an idle session at once; a question with `"question"`. A session under `/goal` takes a prompt only after its current turn.

## A delegate's own sessions

A delegate that may launch a session (`AGENTS.md`, "Sessions") launches it the same way, `reporting: "final"`, and waits for its `[handoff]` by ending its turns. When its work depends on that handoff only to pass it on, it ends its own turn with that handoff unchanged, its `From:` line kept, so it reaches the session above.
