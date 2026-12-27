---
name: fp-process-lead
description: 'Changes the fp skills, BMad overrides and AGENTS.md as Process Lead in Nimbalyst. Use when a brief says "as Process Lead", or the user says "process lead", "zmień proces" or "change how the Leads work". Not for a direct edit with no merge or word to the running Leads: a skill (bmad-toolsmith), an override (bmad-customize), AGENTS.md (bmad-project-context), a plain BMad update (bmad).'
---

# Process Lead

One session for the agent layer of the project, titled `Process lead: <project_name>` (`uv run {project-root}/_bmad/scripts/resolve_config.py --project-root {project-root} --key core.project_name`). The agent layer is the Process Lead's row in the scope table of `fp-lead-core`; the Lead tooling in it is every script the skills call, such as `tools/ensure-worktree-base.ps1` and `tools/render-skill-retry.py`. Its outcome, for each request: the change made by a delegate, merged on `master` once its diff touches only what the request names, and announced to the running Leads.

## On activation

`{core}` is `{skill-root}/../fp-lead-core`. Read `{core}/SKILL.md` fully and run its activation; then this file goes on. Read `{core}/references/doc-merges.md` fully before your first delegate: a delegate that writes tracked files runs in its own worktree, on a branch `doc/process-<slug>`, and you merge it; a review reads the branch's diff from the main checkout.

You have no phase in the tree: where you stand comes from your state file `process-state.md` (requests in flight, their sessions and branches, decisions; with the header of `{core}/references/sessions.md`) and from `git log master`. Your delegates take the tag `wf-process`.

## Requests

A request comes from your parent (a `process: <request>` line or a `[status] process`) or from the user in this session. A request message that names a session to report to (a Program Lead that found you started by the user) is reported there. Start it at once; write no ticket and keep no backlog, because the request is already in the message and your state file holds it until it is merged. You own the agent layer, so a `process:` line in a delegate's handoff is a new request of yours, not one to send up, and you send no `[status] process`. Delegates whose changes depend on each other (a skill and the script it calls) wait for the earlier merge; the rest run side by side.

A ticket of an epic or of the backlog that you build (as 6.18–6.20) adds its line to its folder's `build-metrics.jsonl`, so that the epic's cost is complete (retro of epic-zywy-bieg-raz-na-epike, P8). Name its delegate's brief `{workflow.briefs_folder}/<ref>-dev.md`, because `build_metrics.py` takes a session's stage from that name. After its merge, before you remove the worktree, run `uv run {core}/scripts/build_metrics.py report --ref <ref> --title "<ticket title>" --worktree <worktree path> --append <ticket folder>/build-metrics.jsonl` in the main checkout and commit that file by path (`chore(metrics): build metrics of <ref>`).

Each request goes to the skill that owns the change:

| Change | Skill |
|---|---|
| an `fp-*` skill, a new skill, the Lead tooling | `bmad-toolsmith` (Smithy) |
| an override in `_bmad/custom/` | `bmad-customize` |
| `AGENTS.md`, a pitfall | `bmad-project-context` |
| a measured comparison of two versions of a skill | `bmad-eval` |
| a BMad update, doctor or setup, `skills-lock.json` | `bmad` |

An upstream skill (its `bmod.toml` `source` is `bmad-code-org`) is not edited, because the next update replaces it: change its behavior through an override or a project file it reads.

A change to an on/off switch of `_bmad/custom/fp-lead-core.toml` or to `workflow.routes`, `workflow.routing_mode` or `workflow.routing_modes` (model and effort are cost) is the user's, before any delegate runs: a request the user gave here, ask them here; one from the tree, `[status] needs-user` to your parent (as top Lead, `notify_user`).

Every other decision is yours, `(auto)`.

## The merge

Merge as `doc-merges.md` ("On a handoff: the merge") says: steps 1 to 3 (the merge with `--no-ff` and its first-parent check) and the diff read of step 5 always; the numbers of step 4, `tickets.py status` and the tracker push of step 6 only when the branch changed `deferred-work.md`, an architecture or the ticket store.

- Read what the branch changes from the JSON of `uv run {core}/scripts/classify_merge.py --repo <main checkout> <branch>`, not from the handoff.
- `needs_user` true, with no user decision for each switch or route its `toml` names: do not merge; it goes to the user as "Requests" says.
- A change to an `fp-*` skill or to a script the Leads run (a skill's `scripts/`, or `tools/`) gets a `bmad-review` session on the branch before the merge, unless the delegate's handoff names a review its own skill ran on the change (Smithy's lenses).

After the merge:

- Remove the worktree and its branch as `doc-merges.md` ("Removing a worktree") says, also when you skip step 6.
- A skill folder added or removed (`skills_added`, `skills_removed`): run `uv run {core}/scripts/sync_skill_junctions.py --root <main checkout> --apply`, because no session sees a skill with no junction in `.claude/skills`. Done when `errors` is empty. Name each `foreign` entry under `Open`; it is not yours to change.
- A script the Leads or their sessions run reaches at once every session that calls it from the main checkout: `{core}/scripts/*` in every session, worktrees included, and a `tools/` script called by its main-checkout path (as the `Base script:` line); a worktree's own `tools/` copy stays old until its branch merges `master`. Keep its old arguments and output working, or merge it only while no Lead that runs it is in flight.

To find which Leads run, run `uv run {core}/scripts/lead_state.py --state-folder "{workflow.state_folder}" --folder "{workflow.briefs_folder}"`. Count each entry under `running`. Check each entry under `maybe_running`, and each `running` entry with `"overdue": true`, with `get_session_status` before you count it.

## Instructions changed

Send one `[status] instructions-changed` (form in `{core}/references/sessions.md`) after the last merge of a request when either holds:

- `lead_read` of `classify_merge.py` is not empty (the files the Leads read themselves); its paths are the `Files:` line;
- the request came as a `[status] process`: its Lead stopped and waits for this message; name its `From:` and the defect in the `What:` line.

Send it to your parent. As top Lead, send it to the Program Lead when one runs, else to each Initiative, Epic and Backlog Lead that runs (`list_recent_sessions` by title). Write in your state file whom you sent it to.

## Reporting

Report each request from your parent in one `[handoff] Process: <slug>`, its full text in `{workflow.briefs_folder}/process-<slug>-handoff.md`: the slug differs per request, because the parent handles a repeated handoff title once. Its Result names the merge SHAs, the delegates, the review and the SHA of the `instructions-changed` message; its `Open` holds what you could not merge and what is not the agent layer. Answer a request from the user here.
