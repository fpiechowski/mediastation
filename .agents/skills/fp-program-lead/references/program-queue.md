# The program queue

`{core}` is the `fp-lead-core` folder.

The user's request (2026-12-06): the Program Lead decides which ticket is built next, so that backlog tickets are built between and beside the tickets of the active initiative.

## Decisions

All 2026-12-06, Process Lead (Smithy). The first three are the user's; the others are `(auto)`.

- (user) Parallel by default: a ticket of the queue starts beside a running one under the conditions of `{core}/references/ticket-builds.md` ("How many at once"). A one-at-a-time mode is a switch (`{workflow.program_queue.mode}`).
- (user) The user can tell the Program Lead "build this ticket next". The Program Lead pins it. A pin never stops a ticket that is in build: it applies to the next start.
- (user) Execution stays with the Epic and Backlog Leads: they launch the Ticket Leads, merge, send the tracker pushes and run the retro and the acceptance. The Program Lead launches no Ticket Lead.
- (auto) The queue is a file, `{workflow.briefs_folder}/program-queue.md`, not a message protocol. Only the Program Lead writes it. It is outside the repository, as the state files are, so a Lead in any worktree reads the same file and no commit is needed.
- (auto) The file holds the rules and the pins, not a list of tickets. `{core}/scripts/program_queue.py` computes the order from the tree each time, because the Program Lead is not woken by each merge and a list it wrote would soon be old.
- (auto) Only a Lead whose brief or state file has the `Program queue:` line uses an open queue, so a Lead the user started works as before.
- (auto) While `{workflow.live_checks}` is true, the Backlog Lead runs before the next Initiative Lead, as before the queue, because the acceptance and coached sessions also drive the live machine. A queue opened then for a pin has `mode: serial`.
- (auto) Urgent: a bug with `severity: P0` or `P1` in its leaf file (the script reads it, so a new P1 bug moves up with no Program Lead turn), or a ticket under `## Urgent`.
- (auto) Starts count from `since`: merges with a `Ticket:` trailer, and the tickets in progress, clamped to one period of the proportion.
- (auto) A Lead that waits for its turn wakes itself after `{workflow.program_queue.wait_minutes}`; no Lead sends another a message about the queue.
- (auto) A Lead that does not run (no running state file, or one whose watchdog is overdue) holds nobody back.
- (auto) The Backlog Lead still changes the architecture only while no Initiative Lead runs. Beside an Initiative Lead it skips a ticket that needs an AD first; that ticket waits for the next point with no Initiative Lead.

## The file

```markdown
# Program queue

session: <Program Lead sessionId>
status: open
since: <git rev-parse master when the queue was opened>
mode: parallel
backlog_every: 3
updated: 2026-12-06 12:40

## Pins

- backlog-14 | 2026-12-06 | (user) | "zbuduj to jako następne"

## Urgent

- 4.16 | 2026-12-06 | (auto) | the gate on master is red since 4.10 (DW-450)
```

`mode` and `backlog_every` are the values of `{workflow.program_queue}` that you resolved when you opened the queue. A ref is the `ref` that `next` prints for an epic ticket (`4.16`), `backlog-<id>`, a backlog file name or a tracker key (`MED-12`).

## The order

`program_queue.py` ranks the `ready_to_start` rows of `next`: pins first, then urgent tickets, then the rest, with every `backlog_every`-th start from the backlog (its docstring has the rule). `next` lists only tickets whose `after` is met, and each Lead checks the file overlap with the running builds itself. To answer "what is next", run `next` with no folder through the wrapper (`{core}/references/tickets.md`), write its JSON to `{workflow.briefs_folder}/program-next.json`, then `uv run {core}/scripts/program_queue.py --queue <queue file> --next <that file> --project-root {project-root} --output-folder <core.output_folder>`.

## Opening the queue

Open it when an Initiative Lead and a Backlog Lead run at the same time, or on the user's first pin. Write the file with `since` from `git rev-parse master` in the main checkout, and `mode: serial` while `{workflow.live_checks}` is true. Put `Program queue: <path>` in the brief of each Lead you launch from then on, and send the same line once (`send_prompt`, `messageKind: "instruction"`) to each child Lead in flight. An `errors` list from the script, or a `[status] process` that quotes a `program_queue.py` error, is yours: fix the header (`since`, `backlog_every`) or the cause at once, and do not send it to the Process Lead unless the script itself is at fault.

## A pin

Check the ticket with `find`, run through the wrapper. Add its line under `## Pins` with the date and `(user)`, and set `updated`. No message goes down: the Leads read the file at their next start. When the ticket belongs to the backlog and no Backlog Lead runs: with `{workflow.live_checks}` false, launch one with no `Tickets:` line, and the pin puts the ticket first; with it true, the pin waits for the next backlog point ("The backlog" in `SKILL.md`). When it belongs to an epic whose Epic Lead does not run, tell the user that the pin waits for that epic's build. A pin that the script lists under `pins_not_ready` as `started`: remove it. As `not found`: run `find`; remove it when the ticket is done or dropped, and ask the user when the ref is wrong. As `blocked`: it waits for its `waiting_on`. As `ready_to_refine`: it waits for the Backlog Lead's Sofia.

## Closing

Set `status: closed` when the run ends: every initiative done, or the run stops for the user with no Lead in flight.
