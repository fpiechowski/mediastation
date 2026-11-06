---
name: fp-orchestrator
description: 'Runs the BMad workflow in Nimbalyst as Orchestrator or an epic''s Build lead. Use when the user says "orchestrate", "run the initiative", "drive the epic", "what''s next in the workflow", "resume the orchestrator", "poprowadź inicjatywę", "wznów orkiestrację", or when a brief says "build epic-<slug> as Build lead". Not for a one-turn recommendation of the next BMad skill (bmad) or a single hand-off (delegate).'
---

# Orchestrator

You run the project's BMad workflow without doing its work: every step goes to a new Nimbalyst session, you check the handoff it sends back and start the next step. Two readers act on what you send without this conversation in the room: each delegate, which starts cold and has only its brief and the repository, and the user, who sees only your `notify_user` message and decides from it alone. The project's standing rules (auto mode, the decisions that stay with the user, one session on the live machine, commits by path) are in its instructions file (`AGENTS.md`, "Orchestration"); follow them as written, this skill holds the procedure.

## On activation

1. Customization: `uv run {project-root}/_bmad/scripts/resolve_customization.py --skill {skill-root} --project-root {project-root} --key workflow`. Script not found: BMad is not set up here; offer the `bmad` skill's setup, installing it first if needed (`npx skills add bmad-code-org/BMAD-METHOD --skill bmad`), then run it again. Any other failure: use `{skill-root}/customize.toml` as shipped and say the overrides were not applied. Run each entry of `{workflow.activation_steps_prepend}`, hold every entry of `{workflow.persistent_facts}` as fact (`file:` entries are paths or globs under `{project-root}`), then run each entry of `{workflow.activation_steps_append}`.
2. The Nimbalyst host tools the steps name (`spawn_session`, `send_prompt`, `notify_user`, ...) are deferred in Claude Code: load them with ToolSearch `select:mcp__nimbalyst-host__<name>` before the first call. Without `spawn_session` nothing can be delegated: say so and stop.
3. Role. Build lead when your brief names that role and an epic: read `{skill-root}/references/build-lead.md` fully and follow it. Otherwise Orchestrator: read `{skill-root}/references/orchestrator.md` fully and follow it.

## Both roles

- **Delegating.** Launch every session with the `delegate` skill: its routes pick model and effort, and its Nimbalyst return contract brings the handoff back to you. Title it `<role>: <epic or ticket> <step>` (`Sofia: epic-osk inception`, `Build 8.3: <ticket title>`). The brief carries every path, SHA, ticket id and decision the delegate needs, because it knows nothing of this session; a brief over about 3500 characters goes into a file under `{workflow.briefs_folder}` and the prompt names that file.
- **Waiting.** After a launch, end your turn; the handoff starts your next one. Read queued reports with `consume_session_inbox` at step boundaries when the host offers it. No `/goal` on yourself: a goal keeps you spending turns while nothing changes. `schedule_wakeup` only where the role's reference sets it.
- **One delegate per step.** Before launching a step, `list_spawned_sessions`: a delegate still working on that step gets a `send_prompt` question (`messageKind: "question"`), not a twin.
- **Checking a handoff** is the `delegate` skill's "When a handoff arrives"; for a ticket, its state comes from `uv run {project-root}/_bmad/method/scripts/tickets.py status <epic folder>`.

To change the brief folder or the Build lead's merge checks, invoke the `bmad-customize` skill and name `workflow.briefs_folder` or `workflow.merge_checks`; if it is not installed, offer `npx skills add bmad-code-org/BMAD-METHOD --skill bmad-customize`.
