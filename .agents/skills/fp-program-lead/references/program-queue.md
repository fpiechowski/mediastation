# The program queue

Read by the Program Lead before it opens the queue, and when the user pins a ticket. `{core}` is the `fp-lead-core` folder.

The user's request (2026-12-06, (user)): the decision "which ticket is built next" moves up to the Program Lead, so that backlog tickets are built between and beside the tickets of the active initiative. Only this decision moves. The Epic Lead and the Backlog Lead still launch the Ticket Leads, merge, send the tracker pushes and run the retro and the acceptance. The Program Lead launches no Ticket Lead.

## Decisions

All 2026-12-06, Process Lead (Smithy). The first three are the user's; the others are `(auto)`.

- (user) Parallel by default: a ticket of the queue starts beside a running one under the conditions of `{core}/references/ticket-builds.md` ("How many at once"). A one-at-a-time mode is a switch.
- (user) The user can tell the Program Lead "build this ticket next". The Program Lead pins it. A pin never stops a ticket that is in build: it applies to the next start.
- (user) Execution stays with the Epic and Backlog Leads.
- (auto) The queue is a file, not messages: `{workflow.briefs_folder}/program-queue.md`. Only the Program Lead writes it. The Epic and Backlog Leads read it at each ticket start and after each merge. The brief folder is outside the repository, as the state files are, so a Lead in any worktree reads the same file, and the file needs no commit.
- (auto) The file does not list the tickets. It holds the rules and the user's pins; the order is computed each time from the tree by `{core}/scripts/program_queue.py`. The Program Lead is not woken by each merge of a ticket, so a list that it wrote would soon be old.
- (auto) A Lead uses the queue only when its brief has the line `Program queue: <path>` (or its state file recorded it) and the file is open. A Lead the user started has no such line and works as before. With no file, or `status: closed`, every Lead works as before.
- (auto) Urgent is a bug with `severity: P0` or `P1` in its leaf file, or a ticket the Program Lead puts under `## Urgent` (a bug that blocks the gate or CI). The script reads the severity, so a new P1 bug moves up with no Program Lead turn.
- (auto) The proportion counts starts since the queue opened: merges on `master` after `since` (the `Ticket:` trailer says `backlog/...` or an epic) and the tickets in progress.
- (auto) A Lead that must wait for the queue, with no build of its own in flight, schedules a wakeup after `{workflow.program_queue.wait_minutes}` and ends its turn. No Lead sends another Lead a message about the queue.
- (auto) A row of a Lead that does not run (no running state file) does not hold the others back.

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

- `mode` and `backlog_every` are the values of `{workflow.program_queue.mode}` and `{workflow.program_queue.backlog_every}` that the Program Lead resolved. With `{workflow.live_checks}` true, `mode` is `serial`, because one session at a time drives the live machine.
- A ref is the `ref` that `next` prints for an epic ticket (`4.16`), `backlog-<id>`, a backlog file name or a tracker key (`MED-12`).
- `status: closed` turns the queue off. The Program Lead sets it when the program run ends.

## The order

`program_queue.py` ranks the `ready_to_start` rows of `next` (no folder: the active initiative's epics and the backlog), strongest first:

1. pins, in the file's order;
2. urgent tickets;
3. the rest, the backlog every `backlog_every`-th start (`0`: every epic row first, as before the queue); in each source, the `next` order.

Dependencies (`after`) and the file overlap with running builds are not in the rank. `next` gives only tickets whose `after` is met, and the Lead checks the overlap, as "How many at once" says. A pin of a ticket that waits on another ticket stays in the file, and the script lists it under `pins_not_ready` with its `waiting_on`.

## The verdict for a Lead

`--source backlog` or `--source epic-<slug>` gives the asking Lead its first row (`ticket`) and a verdict:

| Verdict | What the Lead does |
|---|---|
| `start` | start it, as "How many at once" allows with the builds that run |
| `beside` | rows of other running Leads are above it (`ahead`); start it only when it can run beside each of them and each running build ("How many at once"), else wait |
| `wait` | serial mode: wait |
| `none` | the Lead has no ready row |

## Opening the queue

The Program Lead opens it when it launches the Backlog Lead while an Initiative Lead runs, or the Initiative Lead while a Backlog Lead runs: it writes the file with `since` from `git rev-parse master` in the main checkout, puts `Program queue: <path>` in the brief of that Lead, and sends the same line once (`send_prompt`, `messageKind: "instruction"`) to each child Lead that already runs. Each Lead records the line in its state file, and the Initiative Lead copies it into the brief of each Epic Lead it launches and sends it to the Epic Lead in build.

## A pin

The user says "build <ticket> next" to the Program Lead (or to a Lead below, which sends it up as `[status] user-decision`). The Program Lead checks the ticket with `find`, run through the wrapper, adds the line under `## Pins` with the date and `(user)`, and sets `updated`. No message goes down: the Leads read the file at their next start. When the ticket belongs to the backlog and no Backlog Lead runs, launch one with no `Tickets:` line: the pin puts the ticket first. When it belongs to an epic whose Epic Lead does not run, tell the user that the pin waits for that epic's build. Remove a pin when the script lists it as `started`, or when its ticket is done or dropped.
