# The ticket tree on any store

Read by every Lead before its first `tickets.py` call. `{core}` is the `fp-lead-core` folder.

A Lead never runs `_bmad/method/scripts/tickets.py` for `next`, `status` or `mark` itself. It runs the same command through the project's wrapper:

```text
uv run {project-root}/tools/tickets-sync.py --project-root {project-root} [--tracker-json <file> ...] <command> <args>
```

On the `repo` store the wrapper is a plain pass-through: same arguments, same JSON, same exit codes. On a tracker store (`[tickets] store` in `_bmad/custom/ticketing-store-config.toml` is not `repo`) it syncs first, as below. `find`, `pull`, `mirror` and `move` pass through on every store.

Every tracker call (query, publish, `push` row, sync) runs in the main checkout, never in a worktree: there the `tracker_*` tools see an empty store (`{core}/references/doc-merges.md`, "When a session needs a worktree").

## Exit 3: query the tracker

`next` and `status` on a tracker store need a fresh tracker query. Without one the wrapper exits 3 and names the query on stderr. Then:

1. Call `tracker_list` (Nimbalyst trackers, load it with ToolSearch) once for `type: task` and once for `type: bug`, each with `includeClosed: true` and `limit: -1`.
2. Write each result, as the tool returned it, to `{workflow.briefs_folder}/tracker-task.json` and `{workflow.briefs_folder}/tracker-bug.json`.
3. Run the same command again with `--tracker-json` for each file.

A file older than 10 minutes is stale: exit 3 again, so query again. A file with exactly 50, 250 or 10000 items is probably cut by a limit: exit 3 again. Check that the call had `limit: -1` and query again. If the store really holds that many items of the type, add `--no-count-check`. The sync writes only the `tracker_status` lines of leaf files whose tracker status changed. It never moves a ticket whose plan status is `done` or `dropped` off that state, because a saved file can be fresh by its time but old by its content (epic-bramka-i-ci, `9c67491`): such a ticket comes back under `tracker_sync.held`, and each row of `tracker_sync.push` goes to the tracker as "A `push` row" below says. Never save a tracker result again from memory: query again. Commit those files by path in the main checkout (`chore(tickets): mirror tracker status`), never with `git add -A`.

## A `push` row: send it

`mark` writes the plan on every store. On a tracker store its output has `push`: one row `{id, status}` per published ticket. Send each row with `tracker_update` (`id`, `status`), at once. The tracker status wins over the plan status in `state`, so a row not sent leaves the board on the old state.

`push [<dir>] <ref> [<status>]` gives the same row and writes nothing. Use it when the plan status changes without `mark`.

After each row you sent, from `mark`, from `push` or from `tracker_sync.push`, run `push [<dir>] <ref> [<status>] --sent` with the row's ticket and status, and commit the leaf file by path when its `mirrored` list is not empty. A `tracker_sync.push` row names the tracker id: `find <tracker id>`, through the wrapper, gives its `ref`. It writes the row's state into the leaf's `tracker_status` (output `mirrored`). `phase.py` and every `tickets.py` call that does no sync read only the leaf, so without it they keep the old tracker state (epic-mapa-pokrycia: 22 done leaves said `backlog`, and `phase.py` showed phase 2). `unmatched` in its output: the tree holds no leaf with that tracker id; name it in your handoff. Never run `--sent` for a row you did not send.

- **A ticket's build starts** (the Epic or Backlog Lead, before it launches the Ticket Lead, also on a re-drive): `push <ref> in-progress`, sent, then `--sent`. On a tracker store `next` reads the tracker, so a ticket whose tracker item stays `to-do` shows `ready_to_start` again. It is its own step of `{core}/references/ticket-builds.md` ("Launching a Ticket Lead", step 1).
- **A ticket is merged** (the Epic or Backlog Lead, after `git merge` and the DW numbering): `mark <ref> done` (the merged plan says `built`, which `push` would map to `in-review`), its `push` row sent, then `--sent` (`ticket-builds.md`, the merge routine, step 7).

Done and dropped come only from the user or an orchestrator (the store's write verb, `board.md`). A Lead that merged a ticket is that orchestrator; any other session sends no `done`.
