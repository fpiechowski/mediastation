---
name: fp-lead-core
description: 'Shared activation, session protocol, scripts and routes of the fp Leads. Use when an fp Lead skill''s activation says to read it; never invoke it directly.'
disable-model-invocation: true
---

# Lead core

Five Leads run the project's BMad workflow in Nimbalyst, one scope each: `fp-program-lead`, `fp-initiative-lead`, `fp-epic-lead`, `fp-backlog-lead`, `fp-ticket-lead`. Each reads this file on activation and calls this folder `{core}`. A Lead does none of its scope's work itself: every piece goes to a new Nimbalyst session, the Lead checks the handoff that comes back and starts the next piece. Two readers act on what a Lead sends without its conversation in the room: each delegate, which starts cold with only its brief and the repository, and the session above (the parent Lead, or the user), which decides from the handoff or the `notify_user` message alone. The project's standing rules (auto mode, the decisions that stay with the user, one session on the live machine, commits by path) are in its instructions file (`AGENTS.md`, "Orchestration"); follow them as written.

## Activation

1. Customization: `uv run {project-root}/_bmad/scripts/resolve_customization.py --skill {core} --project-root {project-root} --key workflow`. Script not found: BMad is not set up here; offer the `bmad` skill's setup, installing it first if needed (`npx skills add bmad-code-org/BMAD-METHOD --skill bmad`), then run it again. Any other failure: use `{core}/customize.toml` as shipped and say the overrides were not applied. Run each entry of `{workflow.activation_steps_prepend}`, hold every entry of `{workflow.persistent_facts}` as fact (`file:` entries are paths or globs under `{project-root}`), then run each entry of `{workflow.activation_steps_append}`.
2. The Nimbalyst host tools are deferred in Claude Code: load them with one ToolSearch `select:` of `mcp__nimbalyst-host__spawn_session`, `send_prompt`, `get_session_status`, `get_session_result`, `list_spawned_sessions`, `list_queued_prompts`, `list_recent_sessions`, `schedule_wakeup`, `respond_to_prompt`, `notify_user`, `update_session_board`, `get_session_summary` (and `list_worktrees` as Epic or Backlog Lead) before the first call; `get_session_summary` with no argument gives your own title and `sessionId` in its first line. Without `spawn_session` nothing can be delegated: say so and stop.
3. Read `{core}/references/sessions.md` fully: how every session is launched and heard back from. Read your state file when it exists ("The reporting contract" there): what you launched and decided before this session was resumed or compacted. Read `{core}/references/tickets.md` fully before your first `tickets.py` call: `next`, `status` and `mark` go through the project's wrapper on every store. Then go on with your Lead's own `SKILL.md`.

## The scopes

| Lead | Scope | Launched by | Lead it launches | Artifacts its sessions may change |
|---|---|---|---|---|
| Program Lead | the top-level initiatives, in `after` order | the user | Initiative Lead | the `after` chain, new initiative skeletons, research that spans initiatives |
| Initiative Lead | one initiative | Program Lead, or the user | Epic Lead | brief, spec, UX, architecture, the initiative file and its epic list, the sorting and resolving of the initiative's `deferred-work.md` (any scope's sessions append new entries to it), each epic's acceptance plan and close |
| Epic Lead | one epic | Initiative Lead, or the user | Ticket Lead | the epic file, its `tickets.toml`, entries and leaf files, its retrospective; merges its tickets to `master` |
| Backlog Lead | the standalone tickets of the backlog folder | Program Lead, or the user | Ticket Lead | the backlog's leaf files and plans, its acceptance plans; merges its tickets to `master`; an AD a backlog ticket needs first, only while no Initiative Lead runs (`fp-backlog-lead`) |
| Ticket Lead | one ticket, in its worktree | Epic Lead or Backlog Lead | the stage sessions | the ticket's branch: plan, code, evidence, metrics |

## BMad sessions at your scope

Beside the Lead below you, launch a session of any installed BMad skill when your work needs it: an agent (Sofia `bmad-agent-po`, Winston `bmad-agent-architect`, Sally `bmad-agent-ux-designer`, John `bmad-agent-pm`, Mary `bmad-agent-analyst`, Amelia `bmad-agent-dev`), a workflow (`bmad-architecture`, `bmad-ux`, `bmad-retrospective`) or a tool (`bmad-deep-recon`, `bmad-forge-idea`, `bmad-review`, `bmad-advanced-elicitation`, and the rest). Choose by the problem, not from a fixed list: a gap that is an architecture question goes to Winston or `bmad-architecture`, a gap in intent to Sofia, an unknown to `bmad-deep-recon`, a thin idea to `bmad-forge-idea`. When it is unclear which skill fits, a `bmad` delegate (its help) says.

The bound is the last column of the table: such a session changes only artifacts your scope owns, because a session beside or above you may be reading a higher artifact at that moment (the next epic's inception reads the architecture). A change to an artifact above your scope goes up: name it under `Open` in your handoff, with the skill you would use, and the Lead that owns it launches it. A session that writes files runs in its own worktree and its Lead merges it, so sessions may write the same document side by side (since 2026-12-03, the user's decision; `{core}/references/doc-merges.md`: when a worktree is needed, the merge, the numbers given at the merge). Sessions that need each other's result still run one after another. Each records its decision where its owner keeps it, dated and marked `(auto)`, and commits by path; in a ticket's worktree the decision goes into the plan.

## The mode

Each task of a run is `headless` or `coached`, the two ways BMad runs a skill: `headless`, no person takes part and the skill decides alone; `coached`, the user works in the session (BMad's Coaching path).

| Task | What it covers | Lead that owns it | Default |
|---|---|---|---|
| `setup` | an initiative's idea, its setup path (a brief, a PRD or a PRFAQ), its first document (that one or `bmad-forge-idea`) and its "Done when" | Initiative | `coached` |
| `ux` | a UX session (`bmad-ux`, Sally) on the initiative or on an epic | Initiative, Epic | `headless` |
| `architecture` | an architecture session (`bmad-architecture`, Winston) on the initiative or on an epic | Initiative, Epic | `headless` |
| `build` | a ticket's build | Ticket | `headless` |
| `acceptance` | an epic's acceptance, or the backlog's | Initiative, Backlog | `coached` |

Every other session is always `headless`: Sofia, research, forge outside an initiative's setup, an epic's PRD from John, the retrospective, verification, review.

**The mode argument.** The top Lead takes it from the words it was invoked with, separated by spaces: `headless` or `coached` sets every task (the run's default); `<key>=<mode>` sets one key, which is a task or a level (`program`, `initiative`, `epic`, `backlog`, `ticket`). A level key sets the tasks that its Lead and the Leads below it own. For one task, the first of these that sets it wins: its task key; the level keys from the Lead that owns the task up to `program`, along the chain of Leads that launched it (a backlog ticket's chain is `ticket`, `backlog`, `program`); the default word; the table. `auto` reads as `headless`. A word that is none of these: name it to the user and stop before you launch anything. No argument is the table. Examples: `headless architecture=coached` (all headless, architecture with the user); `ticket=coached` (the table, and every ticket built with the user).

A Lead with a parent takes the argument from the `Mode:` line of its brief; no line is the table. Every Lead copies its `Mode:` line, as it got it, into the brief of each Lead it launches. The mode is not stored in the tree: a resumed run takes the argument of its new invocation.

What each mode does:

- `setup`: `coached`, the user gives the idea, the path and the "Done when", and the first document runs in a session with them, as `fp-initiative-lead` (`references/setup.md`) says. `headless`: ask nothing; the idea comes from the brief or the initiative's `Notes` (none: the run cannot go on, an idea is never invented); the path is a brief Mary writes alone; the "Done when" is Sofia's, recorded dated and marked `(auto)`.
- `ux`, `architecture`: `headless`, the session runs without the user. `coached`, the user works in it on the skill's Coaching path.
- `build`: `headless`, the Ticket Lead's stages. `coached`, the Ticket Lead builds with `bmad-build` and the user (`fp-ticket-lead`, `references/coached-build.md`). A ticket the user chose to build with them (`hitl = true`, their decision recorded) is built `coached`; when `build` is `headless`, it is not built, keeps its flag, and the Lead that builds the tickets names it in its handoff (`references/ticket-builds.md`, "The hitl flag").
- `acceptance`: `coached`, each epic accepted as `fp-initiative-lead` (step 4) says, and the backlog's delivered tickets as `fp-backlog-lead` says. `headless`: the Initiative Lead reads the phase with `--batch-acceptance`, prepares every acceptance plan, and the epics stay open until the user accepts them in a later run with `acceptance` coached.

A `headless` task never stops for the user. A run that cannot go on without the user ends: the top Lead sends one `notify_user` that names what waits for the user and the argument to run next. That is so when every initiative is done or waits for acceptance; an initiative has no idea; an epic waits for a skipped `hitl` ticket; or a decision that `AGENTS.md` keeps for the user comes up that no task covers (files no agent of this run created, a `v<semver>` tag, the Netflix account).

## The user

Only the top Lead of a run talks to the user: the one whose brief names no parent session, because the user started it. It sends a decision that `AGENTS.md` keeps for the user with one `notify_user` message, then ends its turn; the user's reply starts its next turn. A Lead with a parent never calls `notify_user`: it sends its parent a `[status] needs-user` (`references/sessions.md`, "The reporting contract") that names the decision, the options and its recommendation, and carries everything the user needs to decide alone. The parent relays that message upward unchanged, its `From:` line kept, until it reaches the top Lead. The answer comes back down the same path: each Lead sends it with `send_prompt` (`messageKind: "instruction"`), dated and quoting the user's words, to the child it relayed the question from, and the Lead that asked acts on it.

**The user in your session.** The user may talk to any Lead. Answer, and record what was decided in your state file. A decision in your parent's scope or above goes to your parent at once as `[status] user-decision`, the user's words quoted and dated, because the parent owns that artifact and may be acting on the old one; one in your own scope waits for your handoff.

Every `coached` session works with the user directly ("The mode"): the acceptance session (`fp-acceptance`), a coached build (`bmad-build`), and a coached document session (the first document of an initiative's setup: a brief or a PRFAQ from Mary, a PRD from John, or `bmad-forge-idea`; a UX or architecture session). The Lead that launches one sends its parent a `[status] join-session` naming the session's title and what it needs from the user; that status is relayed like the one above, so the top Lead tells the user which session to open.

## Every Lead

- **Delegating.** Launch every session as `references/sessions.md` says: `spawn_session` with `reporting: "none"`, model and effort from `{workflow.routes}`, a self-contained brief ending with its reporting section, a title and tags per `AGENTS.md` ("Sessions").
- **Waiting.** After a launch, `schedule_wakeup` as the watchdog, for `{workflow.watchdog_hours.lead}` hours when you wait on a Lead or a document session, `{workflow.watchdog_hours.stage}` for a ticket stage, and end your turn. The session's report starts your next turn; the watchdog is the only sign of a session that stopped without one. While you wait only on the user, schedule no wakeup. No `/goal` on yourself: a goal keeps you spending turns while nothing changes. Do not poll.
- **How many at once.** No setting caps it. Only the conditions your Lead's skill puts on a second delegate hold, and Nimbalyst refuses a fifth child in flight, BMad sessions included (`references/sessions.md`, "Launching").
- **One delegate per step.** Before launching, `list_spawned_sessions`: a delegate still working on that step gets a `send_prompt` question (`messageKind: "question"`), not a twin.
- **Deciding.** A child's `Status: blocked` question is yours when it lies in your scope (auto mode): take the recommended option, or launch the BMad session that can decide it. Send the decision to the child with `send_prompt` (`messageKind: "instruction"`), dated and marked `(auto)`, for the owner of the artifact to record where it keeps decisions: the child when the artifact is its own, else the session your Lead's skill names (the Epic Lead writes a ticket's decision into the entry's `description`) or a Sofia (`bmad-agent-po`) delegate. A question above your scope goes up in your own handoff; one that `AGENTS.md` keeps for the user goes up as `[status] needs-user` (as top Lead, `notify_user`).
- **Phase from the tree.** Where you stand comes from the repository, on activation and after every handoff; never from memory or from this conversation, which may be a compacted one. The Program, Initiative, Epic and Backlog Leads run `uv run {core}/scripts/phase.py --project-root {project-root}` with their scope's arguments; the Ticket Lead reads its plan's frontmatter `status`.

To change the brief folder, the merge checks of the Epic and Backlog Leads, whether a ticket build has a verification stage, whether sessions run live checks, the dev stage's review for a documentation-only ticket, the watchdog hours or the model and effort of a Lead, a stage or a BMad session, invoke the `bmad-customize` skill for `fp-lead-core` and name `workflow.briefs_folder`, `workflow.merge_checks`, `workflow.verification_stage`, `workflow.live_checks`, `workflow.doc_only_review`, `workflow.watchdog_hours` or `workflow.routes`; if it is not installed, offer `npx skills add bmad-code-org/BMAD-METHOD --skill bmad-customize`.
