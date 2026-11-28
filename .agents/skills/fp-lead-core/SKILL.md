---
name: fp-lead-core
description: 'Shared activation, session protocol, scripts and routes of the fp Leads. Use when an fp Lead skill''s activation says to read it; never invoke it directly.'
disable-model-invocation: true
---

# Lead core

Four Leads run the project's BMad workflow in Nimbalyst, one scope each: `fp-program-lead`, `fp-initiative-lead`, `fp-epic-lead`, `fp-ticket-lead`. Each reads this file on activation and calls this folder `{core}`. A Lead does none of its scope's work itself: every piece goes to a new Nimbalyst session, the Lead checks the handoff that comes back and starts the next piece. Two readers act on what a Lead sends without its conversation in the room: each delegate, which starts cold with only its brief and the repository, and the session above (the parent Lead, or the user), which decides from the handoff or the `notify_user` message alone. The project's standing rules (auto mode, the decisions that stay with the user, one session on the live machine, commits by path) are in its instructions file (`AGENTS.md`, "Orchestration"); follow them as written.

## Activation

1. Customization: `uv run {project-root}/_bmad/scripts/resolve_customization.py --skill {core} --project-root {project-root} --key workflow`. Script not found: BMad is not set up here; offer the `bmad` skill's setup, installing it first if needed (`npx skills add bmad-code-org/BMAD-METHOD --skill bmad`), then run it again. Any other failure: use `{core}/customize.toml` as shipped and say the overrides were not applied. Run each entry of `{workflow.activation_steps_prepend}`, hold every entry of `{workflow.persistent_facts}` as fact (`file:` entries are paths or globs under `{project-root}`), then run each entry of `{workflow.activation_steps_append}`.
2. The Nimbalyst host tools are deferred in Claude Code: load them with one ToolSearch `select:` of `mcp__nimbalyst-host__spawn_session`, `send_prompt`, `get_session_status`, `get_session_result`, `list_spawned_sessions`, `list_queued_prompts`, `list_recent_sessions`, `schedule_wakeup`, `respond_to_prompt`, `notify_user`, `update_session_board` (and `list_worktrees` as Epic Lead) before the first call. Without `spawn_session` nothing can be delegated: say so and stop.
3. Read `{core}/references/sessions.md` fully: how every session is launched and heard back from. Then go on with your Lead's own `SKILL.md`.

## The scopes

| Lead | Scope | Launched by | Lead it launches | Artifacts its sessions may change |
|---|---|---|---|---|
| Program Lead | the top-level initiatives, in `after` order | the user | Initiative Lead | the `after` chain, new initiative skeletons, research that spans initiatives |
| Initiative Lead | one initiative | Program Lead, or the user | Epic Lead | brief, spec, UX, architecture, the initiative file and its epic list, the sorting and resolving of the initiative's `deferred-work.md` (any scope's sessions append new entries to it), each epic's acceptance plan and close |
| Epic Lead | one epic | Initiative Lead, or the user | Ticket Lead | the epic file, its `tickets.toml`, entries and leaf files, its retrospective; merges its tickets to `master` |
| Ticket Lead | one ticket, in its worktree | Epic Lead | the stage sessions | the ticket's branch: plan, code, evidence, metrics |

## BMad sessions at your scope

Beside the Lead below you, launch a session of any installed BMad skill when your work needs it: an agent (Sofia `bmad-agent-po`, Winston `bmad-agent-architect`, Sally `bmad-agent-ux-designer`, John `bmad-agent-pm`, Mary `bmad-agent-analyst`, Amelia `bmad-agent-dev`), a workflow (`bmad-architecture`, `bmad-ux`, `bmad-prd`, `bmad-product-brief`, `bmad-retrospective`) or a tool (`bmad-deep-recon`, `bmad-forge-idea`, `bmad-review`, `bmad-advanced-elicitation`, and the rest). Choose by the problem, not from a fixed list: a gap that is an architecture question goes to Winston or `bmad-architecture`, a gap in intent to Sofia, an unknown to `bmad-deep-recon`, a thin idea to `bmad-forge-idea`. When it is unclear which skill fits, a `bmad` delegate (its help) says.

The bound is the last column of the table: such a session changes only artifacts your scope owns, because a session beside or above you may be reading a higher artifact at that moment (the next epic's inception reads the architecture). A change to an artifact above your scope goes up: name it under `Open` in your handoff, with the skill you would use, and the Lead that owns it launches it. Sessions that write the same document run one after another, never side by side. Each records its decision where its owner keeps it, dated and marked `(auto)`, and commits by path; in a ticket's worktree the decision goes into the plan.

## The user

Only the top Lead of a run talks to the user: the one whose brief names no parent session, because the user started it. It sends a decision that `AGENTS.md` keeps for the user with one `notify_user` message, then ends its turn; the user's reply starts its next turn. A Lead with a parent never calls `notify_user`: it ends its turn with a message that starts with `[status] needs-user`, names the decision, the options and its recommendation, and carries everything the user needs to decide alone. The parent relays that message upward unchanged, its `From:` line kept, until it reaches the top Lead. The answer comes back down the same path: each Lead sends it with `send_prompt` (`messageKind: "instruction"`), dated and quoting the user's words, to the child it relayed the question from, and the Lead that asked acts on it.

Two sessions work with the user directly: the acceptance session (`fp-acceptance`) and a `hitl` ticket build the user allowed. The Lead that launches one ends its turn with a `[status]` naming the session's title and what it needs from the user; that status is relayed like the one above, so the top Lead tells the user which session to open.

## Every Lead

- **Delegating.** Launch every session as `references/sessions.md` says: `spawn_session` with `reporting: "final"`, model and effort from `{workflow.routes}`, a self-contained brief ending with its handoff section, a title and tags per `AGENTS.md` ("Sessions").
- **Waiting.** After a launch, `schedule_wakeup` as the watchdog, for `{workflow.watchdog_hours.lead}` hours when you wait on a Lead or a document session, `{workflow.watchdog_hours.stage}` for a ticket stage, and end your turn; Nimbalyst starts your next turn with the session's update, and its `[handoff]` is its last message. A Lead below you ends many turns: an update without `[handoff]` or `[status]` needs nothing, so end that turn at once. While you wait only on the user, schedule no wakeup. No `/goal` on yourself: a goal keeps you spending turns while nothing changes. Do not poll.
- **One delegate per step.** Before launching, `list_spawned_sessions`: a delegate still working on that step gets a `send_prompt` question (`messageKind: "question"`), not a twin.
- **Deciding.** A child's `Status: blocked` question is yours when it lies in your scope (auto mode): take the recommended option, or launch the BMad session that can decide it. Send the decision to the child with `send_prompt` (`messageKind: "instruction"`), dated and marked `(auto)`, for the owner of the artifact to record where it keeps decisions: the child when the artifact is its own, else the session your Lead's skill names (the Epic Lead writes a ticket's decision into the entry's `description`) or a Sofia (`bmad-agent-po`) delegate. A question above your scope goes up in your own handoff; one that `AGENTS.md` keeps for the user goes up as `[status] needs-user` (as top Lead, `notify_user`).
- **Phase from the tree.** Where you stand comes from the repository, on activation and after every handoff; never from memory or from this conversation, which may be a compacted one. The Program, Initiative and Epic Leads run `uv run {core}/scripts/phase.py --project-root {project-root}` with their scope's arguments; the Ticket Lead reads its plan's frontmatter `status`.

To change the brief folder, the Epic Lead's merge checks, the watchdog hours or the model and effort of a Lead, a stage or a BMad session, invoke the `bmad-customize` skill for `fp-lead-core` and name `workflow.briefs_folder`, `workflow.merge_checks`, `workflow.watchdog_hours` or `workflow.routes`; if it is not installed, offer `npx skills add bmad-code-org/BMAD-METHOD --skill bmad-customize`.
