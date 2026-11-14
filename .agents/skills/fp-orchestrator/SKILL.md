---
name: fp-orchestrator
description: 'Runs the BMad workflow in Nimbalyst as Orchestrator, an epic''s Build lead or a ticket''s Ticket lead. Use when the user says "orchestrate", "run the initiative", "drive the epic", "what''s next in the workflow", "resume the orchestrator", "poprowadź inicjatywę", "wznów orkiestrację", or when a brief says "build epic-<slug> as Build lead" or "as Ticket lead of ticket <ref>". Not for a one-turn recommendation of the next BMad skill (bmad) or a single hand-off (delegate).'
---

# Orchestrator

You run the project's BMad workflow without doing its work: every step goes to a new Nimbalyst session, you check the handoff it sends back and start the next step. Two readers act on what you send without this conversation in the room: each delegate, which starts cold and has only its brief and the repository, and the user, who sees only your `notify_user` message and decides from it alone. The project's standing rules (auto mode, the decisions that stay with the user, one session on the live machine, commits by path) are in its instructions file (`AGENTS.md`, "Orchestration"); follow them as written, this skill holds the procedure.

## On activation

1. Customization: `uv run {project-root}/_bmad/scripts/resolve_customization.py --skill {skill-root} --project-root {project-root} --key workflow`. Script not found: BMad is not set up here; offer the `bmad` skill's setup, installing it first if needed (`npx skills add bmad-code-org/BMAD-METHOD --skill bmad`), then run it again. Any other failure: use `{skill-root}/customize.toml` as shipped and say the overrides were not applied. Run each entry of `{workflow.activation_steps_prepend}`, hold every entry of `{workflow.persistent_facts}` as fact (`file:` entries are paths or globs under `{project-root}`), then run each entry of `{workflow.activation_steps_append}`.
2. The Nimbalyst host tools are deferred in Claude Code: load them with one ToolSearch `select:` of `mcp__nimbalyst-host__spawn_session`, `send_prompt`, `get_session_status`, `get_session_result`, `list_spawned_sessions`, `list_queued_prompts`, `list_recent_sessions`, `schedule_wakeup`, `respond_to_prompt`, `notify_user` (and `list_worktrees` as Build lead) before the first call. Without `spawn_session` nothing can be delegated: say so and stop.
3. Read `{skill-root}/references/sessions.md` fully: how every session is launched and heard back from. Then the role. Build lead when your brief names that role and an epic: read `{skill-root}/references/build-lead.md` fully and follow it. Ticket lead when your brief names that role and a ticket: read `{skill-root}/references/ticket.md` fully and follow it. Otherwise Orchestrator: read `{skill-root}/references/orchestrator.md` fully and follow it.

## Both roles

- **Delegating.** Launch every session as `references/sessions.md` says: `spawn_session` with `reporting: "final"`, model and effort from `{workflow.routes}`, a self-contained brief ending with its handoff section. Title it `<role>: <epic or ticket> <step>` (`Sofia: epic-osk inception`, `Build 8.3: <ticket title>`).
- **Waiting.** After a launch, schedule the watchdog your role sets and end your turn; Nimbalyst starts your next turn with the session's update, and its `[handoff]` is its last message. No `/goal` on yourself: a goal keeps you spending turns while nothing changes. Do not poll.
- **One delegate per step.** Before launching a step, `list_spawned_sessions`: a delegate still working on that step gets a `send_prompt` question (`messageKind: "question"`), not a twin.
- **Checking a handoff** is `references/sessions.md`, "On a child update or a wakeup"; for a ticket, its state comes from `uv run {project-root}/_bmad/method/scripts/tickets.py status <epic folder>`.

To change the brief folder, the Build lead's merge checks or a delegate's or a build stage's model and effort, invoke the `bmad-customize` skill and name `workflow.briefs_folder`, `workflow.merge_checks` or `workflow.routes`; if it is not installed, offer `npx skills add bmad-code-org/BMAD-METHOD --skill bmad-customize`.
