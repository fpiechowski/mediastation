#!/usr/bin/env python3
# /// script
# requires-python = ">=3.11"
# ///
"""tickets-sync: run BMad's tickets.py on any ticket store, with the tracker sync done first.

Usage:

  uv run tools/tickets-sync.py [--project-root R] [--tracker-json FILE ...] <tickets.py command and args>

  e.g. uv run tools/tickets-sync.py --tracker-json %TEMP%/med-task.json --tracker-json %TEMP%/med-bug.json next epic-x

On the `repo` store this is a plain pass-through to tickets.py: no tracker, no sync, no file needed.

On a tracker store (`[tickets] store` in `_bmad/custom/ticketing-store-config.toml` is not `repo`):

- `next` and `status` need a fresh tracker query (`--tracker-json`). The wrapper maps each tracker item's
  status back to a BMad state, runs `tickets.py mirror` for each published ticket whose `tracker_status`
  changed, then runs the command. `next` gets `--synced`. A ticket whose plan status is `done` or `dropped`
  is never moved off that state by the tracker (a saved JSON can be fresh by mtime but old by content): it
  is listed under `tracker_sync.held`, its leaf is not written, and `tracker_sync.push` holds the tracker
  write that puts the tracker back on the plan's state; send it as a `push` row. No query, a stale one or a bad file: exit 3 and
  a `query` hint on stderr; make the query, save its JSON and run again.
- `mark` writes the ticket's plan, as on the repo store. tickets.py refuses `mark` on a tracker store, but
  plans are local on every store (bmad-agent-po `references/board.md`), so the wrapper runs `mark` with
  `--project-root` set to an empty temporary folder: tickets.py then reads no store config and takes the
  `repo` store for that one call. Nothing is renamed or written in `_bmad/custom/`, so a session beside
  this one never sees another store. A published ticket gets a `push` row in the output: send it with
  the tracker's write verb (tracker_update id=<id> status=<status>), because the tracker status wins over
  the plan status in `state`. A `--tracker-json` given to `mark` is synced first.
- `push [<dir>] <ref> [<status>]` is the wrapper's own command and writes nothing: the `push` row that makes
  a published ticket's tracker status match <status>, by default its plan's status. A Lead uses it when a
  plan status changes without `mark` (a build writes `ready-for-dev` through `built` itself) or before a
  plan exists (`push <ref> in-progress` when a ticket's build starts). On the repo store `push` is empty.
  `push ... --sent`, run after the row was sent with tracker_update, also writes the row's state into the
  leaf file's `tracker_status` (output `mirrored`, and `unmatched` when the tree holds no such leaf): the
  tracker status wins over the plan status in `state`, and phase.py and a `tickets.py status` with no sync
  read only the leaf. Commit that leaf by path.
- `self-test` checks the sync's write rules on built-in cases, with no tracker and no tree: exit 0 on PASS.
- Any other command (`find`, `pull`, `mirror`, `move`) passes through.

The query: Nimbalyst `tracker_list` with `type` one of the leaf types (task, bug), `includeClosed: true` and
`limit: -1`, one call per type; save each tool result (the whole JSON, its `structured` object or its
`items` list) to a file. Items that are archived, have no issue key, or have a status with no BMad state
are skipped and listed under `tracker_sync.skipped`. The result does not say which limit it used, so a file
with exactly 50, 250 or 10000 items (the default limit, the cap, the ceiling of -1) is taken as cut: exit 3.
Query again with `limit: -1`; if the store really holds that many items of the type, pass --no-count-check.

Output: tickets.py's JSON object on stdout, with `tracker_sync` (what the sync mirrored) and, after `mark`,
`push`. Exit codes: tickets.py's own (0, 1, 2), and 3 when a tracker query is needed.
"""

import argparse
import json
import os
import shutil
import subprocess
import sys
import tempfile
import time
import tomllib
from pathlib import Path

sys.dont_write_bytecode = True

TICKETS_PY = Path("_bmad") / "method" / "scripts" / "tickets.py"
STORE_FILE = Path("_bmad") / "custom" / "ticketing-store-config.toml"
LEAF_TYPES = ("task", "bug")  # the tracker types BMad leaves map to; containers are Sofia's
# Plan status -> board state, as tickets.py STATE_OF (the state a plan status shows on the board).
STATE_OF = {
    "": "backlog",
    "draft": "backlog",
    "ready-for-dev": "backlog",
    "in-progress": "in-progress",
    "blocked": "in-progress",
    "in-review": "review",
    "built": "review",
    "done": "done",
    "dropped": "dropped",
}
# Plan statuses the tracker never undoes: only the user or an orchestrator sets them (board.md).
FINAL_STATUSES = ("done", "dropped")
# Tracker statuses with no BMad state of their own, from the store config's query verb.
EXTRA_BACK = {"changes-requested": "in-progress", "approved": "review", "duplicate": "dropped"}
QUERY_HINT = (
    "query the tracker first: Nimbalyst tracker_list with type task, then bug, includeClosed true, limit -1; "
    "save each JSON result to a file and pass each with --tracker-json"
)
# Item counts at which tracker_list stops: its default limit, its cap and the ceiling of `limit: -1`.
# The result does not echo the limit it used, so a file that holds exactly one of these is taken as cut.
TRUNCATED_COUNTS = (50, 250, 10_000)


class NeedQuery(Exception):
    pass


def find_root(start: Path) -> Path | None:
    for p in [start, *start.parents]:
        if (p / "_bmad").is_dir():
            return p
    return None


def store_table(root: Path) -> dict:
    path = root / STORE_FILE
    if not path.is_file():
        return {}
    tickets = tomllib.loads(path.read_text(encoding="utf-8-sig")).get("tickets", {})
    return tickets if isinstance(tickets, dict) else {}


def store_name(table: dict) -> str:
    store = table.get("store", "repo")
    return store if isinstance(store, str) and store else "repo"


def run_tickets(root: Path, args: list[str], project_root: Path | None = None, stdin: str | None = None):
    """tickets.py's exit code, stdout and stderr."""
    cmd = ["uv", "run", "-q", str(root / TICKETS_PY), "--project-root", str(project_root or root), *args]
    env = {**os.environ, "PYTHONIOENCODING": "utf-8"}
    p = subprocess.run(cmd, input=stdin, capture_output=True, text=True, encoding="utf-8", env=env, cwd=root)
    return p.returncode, p.stdout, p.stderr


def tickets_json(root: Path, args: list[str], **kw) -> dict:
    code, out, err = run_tickets(root, args, **kw)
    if code != 0:
        raise SystemExit(passthrough(code, out, err))
    return json.loads(out)


def passthrough(code: int, out: str, err: str) -> int:
    sys.stdout.write(out)
    sys.stderr.write(err)
    return code


def load_items(files: list[Path], max_age: float, check_count: bool = True) -> list[dict]:
    items = []
    for f in files:
        if not f.is_file():
            raise NeedQuery(f"tracker JSON not found: {f}")
        age = (time.time() - f.stat().st_mtime) / 60
        if age > max_age:
            raise NeedQuery(f"tracker JSON is {age:.0f} min old (limit {max_age:g}): {f}")
        try:
            data = json.loads(f.read_text(encoding="utf-8-sig"))
        except ValueError as e:
            raise NeedQuery(f"tracker JSON does not parse: {f}: {e}") from None
        if isinstance(data, dict):
            data = data.get("structured", data)
            data = data.get("items") if isinstance(data, dict) else None
        if not isinstance(data, list) or not all(isinstance(i, dict) for i in data):
            raise NeedQuery(f"no list of tracker items in {f}")
        if check_count and len(data) in TRUNCATED_COUNTS:
            raise NeedQuery(
                f"tracker JSON holds exactly {len(data)} items, a tracker_list limit, so it is probably cut: {f}; "
                "query again with limit -1, or pass --no-count-check if the store really holds that many"
            )
        items += data
    return items


def back_map(table: dict) -> dict[str, str]:
    """Tracker status -> BMad state for the leaf types: [tickets.status] inverted, then the extras."""
    status = table.get("status", {})
    out = dict(EXTRA_BACK)
    for state, tracker in (status.items() if isinstance(status, dict) else []):
        out.setdefault(str(tracker), str(state))
    return out


def plan_mirror(wanted: dict, rows: dict, table: dict):
    """What the sync writes, from the tracker states (`wanted`) and the tree's rows.

    A plan status in FINAL_STATUSES is never undone by the tracker: a saved tracker JSON can be
    fresh by its mtime but old by its content (epic-bramka-i-ci, 9c67491: MED-27 and MED-28 were
    `done` on the tracker, yet the sync wrote `backlog`). Such a ticket is held: its leaf is not
    written, and a push row puts the tracker back on the plan's state.
    Returns (payload, unchanged, held, push rows).
    """
    payload, unchanged, held, push_rows = [], 0, [], []
    for low, (key, state) in wanted.items():
        r = rows.get(low)
        if r is None:
            continue  # not in this tree: another initiative's, or not pulled yet (Sofia's sync handles it)
        plan_state = STATE_OF.get(r.get("status", ""))
        if r.get("status") in FINAL_STATUSES and state != plan_state:
            held.append({"tracker_id": r["tracker_id"], "plan_status": r["status"], "tracker_state": state})
            tracker = table.get("status", {}).get(plan_state)
            if tracker:
                push_rows.append({"id": r["tracker_id"], "status": tracker, "state": plan_state, "was": state})
            continue
        if r.get("tracker_status") == state:
            unchanged += 1
            continue
        payload.append({"tracker_id": r["tracker_id"], "tracker_status": state})
    return payload, unchanged, held, push_rows


def self_test() -> int:
    """Checks plan_mirror without a tracker or a tree; prints one line per case."""
    table = {"status": {"backlog": "to-do", "in-progress": "in-progress", "review": "in-review",
                        "done": "done", "dropped": "wont-do"}}

    def row(tid, status, tracker_status):
        return {"tracker_id": tid, "status": status, "tracker_status": tracker_status}

    cases = []
    rows = {"med-28": row("MED-28", "done", "done"), "med-36": row("MED-36", "in-progress", "in-progress"),
            "med-40": row("MED-40", "", "backlog"), "med-41": row("MED-41", "dropped", "dropped"),
            "med-42": row("MED-42", "done", "review")}
    wanted = {"med-28": ("MED-28", "backlog"), "med-36": ("MED-36", "backlog"),
              "med-40": ("MED-40", "in-progress"), "med-41": ("MED-41", "done"),
              "med-42": ("MED-42", "done"), "med-99": ("MED-99", "done")}
    payload, unchanged, held, push_rows = plan_mirror(wanted, rows, table)
    cases.append(("done-not-downgraded", "MED-28" in [h["tracker_id"] for h in held]
                  and all(p["tracker_id"] != "MED-28" for p in payload)))
    cases.append(("held-gets-push-row", {"id": "MED-28", "status": "done", "state": "done", "was": "backlog"}
                  in push_rows))
    cases.append(("dropped-not-undone", "MED-41" in [h["tracker_id"] for h in held]
                  and {"id": "MED-41", "status": "wont-do", "state": "dropped", "was": "done"} in push_rows))
    cases.append(("open-ticket-still-mirrored", {"tracker_id": "MED-36", "tracker_status": "backlog"} in payload
                  and {"tracker_id": "MED-40", "tracker_status": "in-progress"} in payload))
    cases.append(("done-catches-up", {"tracker_id": "MED-42", "tracker_status": "done"} in payload))
    cases.append(("not-in-tree-ignored", all(p["tracker_id"] != "MED-99" for p in payload)))
    cases.append(("counts", unchanged == 0 and len(payload) == 3 and len(held) == 2))
    sent = sent_mirror([{"id": "MED-72", "status": "done", "state": "done", "was": "backlog"},
                        {"id": "MED-73", "status": "in-progress", "state": "in-progress", "was": "in-progress"}])
    cases.append(("sent-row-mirrored", sent == [{"tracker_id": "MED-72", "tracker_status": "done"}]))
    for name, ok in cases:
        print(f"{'PASS' if ok else 'FAIL'} {name}")
    failed = [n for n, ok in cases if not ok]
    print(f"SELFTEST {'FAIL' if failed else 'PASS'} ({len(cases)} cases)")
    return 1 if failed else 0


def sync(root: Path, table: dict, files: list[Path], max_age: float, folder: str | None,
         check_count: bool = True) -> dict:
    """Mirror the tracker status of each published ticket that changed; the rest is left as it is."""
    items = load_items(files, max_age, check_count)
    back = back_map(table)
    wanted, skipped = {}, []
    for i in items:
        key = str(i.get("issueKey") or "")
        why = None
        if i.get("type") not in LEAF_TYPES:
            why = f"type {i.get('type')!r} is not a leaf type"
        elif i.get("archived"):
            why = "archived"
        elif not key or i.get("issueKeyStatus", "assigned") != "assigned":
            why = "no issue key"
        elif i.get("status") not in back:
            why = f"status {i.get('status')!r} has no BMad state"
        if why:
            skipped.append({"id": key or i.get("id"), "reason": why})
        else:
            wanted[key.lower()] = (key, back[i["status"]])
    # The published tickets the tree holds, with what their leaf files say now.
    rows = {}
    for args in [["status"], *([["status", folder]] if folder else [])]:
        view = tickets_json(root, args)
        for r in [*view.get("tickets", []), *view.get("backlog", {}).get("tickets", [])]:
            if r.get("tracker_id"):
                rows[r["tracker_id"].lower()] = r
    payload, unchanged, held, push_rows = plan_mirror(wanted, rows, table)
    result = {"items": len(items), "mirrored": [], "unchanged": unchanged, "not_in_tree": 0, "skipped": skipped}
    result["not_in_tree"] = sum(1 for low in wanted if low not in rows)
    if held:
        result["held"] = held
        result["push"] = push_rows
    if payload:
        # The active initiative and its backlog first; a ticket only the named folder holds, then there.
        out = tickets_json(root, ["mirror"], stdin=json.dumps(payload))
        result["mirrored"] = out.get("mirrored", [])
        unmatched = out.get("unmatched", [])
        if unmatched and folder:
            ids = {str(u["ref"]).lower() for u in unmatched}
            again = [p for p in payload if p["tracker_id"].lower() in ids]
            out = tickets_json(root, ["mirror", folder], stdin=json.dumps(again))
            result["mirrored"] += out.get("mirrored", [])
            unmatched = out.get("unmatched", [])
        result["sent"] = payload
        if unmatched:
            result["unmatched"] = unmatched
    return result


def mark(root: Path, table: dict, args: list[str]) -> dict:
    """`mark` on a tracker store: the plan written with the repo store, and the tracker push to make."""
    p = argparse.ArgumentParser(prog="tickets-sync mark", add_help=False)
    p.add_argument("pos", nargs="+")
    p.add_argument("--assignee")
    p.add_argument("--blocked")
    ns = p.parse_args(args)
    if len(ns.pos) not in (2, 3):
        raise SystemExit(passthrough(1, "", json.dumps({"error": "mark takes [<dir>] <ref> <status>"}) + "\n"))
    *where, status = ns.pos
    row = tickets_json(root, ["find", *where])
    plan = Path(row["plan"])
    ref = row["file"] or str(row["id"])
    extra = [*(["--assignee", ns.assignee] if ns.assignee is not None else []),
             *(["--blocked", ns.blocked] if ns.blocked is not None else [])]
    shim = Path(tempfile.mkdtemp(prefix="tickets-repo-store-"))
    try:
        # No ticketing-store-config.toml under the shim: tickets.py takes the repo store for this call.
        out = tickets_json(root, ["mark", str(plan.parent), ref, status, *extra], project_root=shim)
    finally:
        shutil.rmtree(shim, ignore_errors=True)
    state = STATE_OF.get(status)
    tracker = table.get("status", {}).get(state) if state else None
    if row.get("tracker_id") and tracker:
        out["push"] = [{"id": row["tracker_id"], "status": tracker, "state": state,
                        "was": row.get("tracker_status", "")}]
    else:
        out["push"] = []
    return out


def sent_mirror(push_rows: list[dict]) -> list[dict]:
    """The `mirror` payload that records sent push rows in the leaf files: tracker id and its new state."""
    return [{"tracker_id": r["id"], "tracker_status": r["state"]} for r in push_rows if r.get("state") != r.get("was")]


def push(root: Path, table: dict, args: list[str]) -> dict:
    """The tracker write that makes a published ticket's tracker status match a plan status.

    Writes nothing, unless `--sent` says the row was already sent with tracker_update: then the leaf
    file's `tracker_status` is written to the row's state, so readers that do not sync (phase.py,
    tickets.py status) see the tracker's state (epic-mapa-pokrycia, retro P1: 22 done leaves said backlog).
    """
    sent = "--sent" in args
    args = [x for x in args if x != "--sent"]
    statuses = tuple(STATE_OF)[1:]
    status = args[-1] if len(args) >= 2 and args[-1] in statuses else None
    where = args[:-1] if status else args
    if len(where) not in (1, 2):
        raise SystemExit(passthrough(1, "", json.dumps({"error": "push takes [<dir>] <ref> [<status>] [--sent]"}) + "\n"))
    row = tickets_json(root, ["find", *where])
    status = status if status is not None else row.get("status", "")
    state = STATE_OF.get(status, "")
    tracker = table.get("status", {}).get(state)
    out = {"ref": row["ref"], "status": status, "tracker_id": row.get("tracker_id", ""), "push": []}
    if row.get("tracker_id") and tracker:
        out["push"] = [{"id": row["tracker_id"], "status": tracker, "state": state, "was": row.get("tracker_status", "")}]
    if sent:
        payload = sent_mirror(out["push"])
        out["mirrored"] = []
        if payload:
            # The folder given, else the active initiative and its backlog: where `find` found the ticket.
            res = tickets_json(root, ["mirror", *where[:-1]], stdin=json.dumps(payload))
            out["mirrored"] = res.get("mirrored", [])
            if res.get("unmatched"):
                out["unmatched"] = res["unmatched"]
    return out


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--project-root", help="project holding _bmad/; default: walk up from the working directory")
    ap.add_argument("--tracker-json", action="append", default=[], type=Path, help="a saved tracker_list result")
    ap.add_argument("--max-age-minutes", type=float, default=10, help="refuse an older tracker JSON (default 10)")
    ap.add_argument("--no-count-check", action="store_true",
                    help="accept a tracker JSON whose item count equals a tracker_list limit (50, 250, 10000)")
    ap.add_argument("command", nargs=argparse.REMAINDER, help="the tickets.py command and its arguments")
    a = ap.parse_args()
    if not a.command:
        ap.error("give a tickets.py command")
    root = Path(a.project_root).resolve() if a.project_root else find_root(Path.cwd())
    if root is None:
        ap.error("no _bmad/ at or above the working directory; pass --project-root")
    table = store_table(root)
    store = store_name(table)
    cmd, rest = a.command[0], a.command[1:]
    if cmd == "self-test":
        return self_test()
    if cmd == "push":
        # Not a tickets.py command: on the repo store there is no tracker, so nothing to push.
        out = push(root, table, rest) if store != "repo" else {"store": store, "push": []}
        print(json.dumps(out, ensure_ascii=False))
        return 0
    if store == "repo" or cmd not in ("next", "status", "mark"):
        return passthrough(*run_tickets(root, a.command))
    try:
        synced = None
        if a.tracker_json or cmd != "mark":
            if not a.tracker_json:
                raise NeedQuery(f"store is {store}")
            folder = next((x for x in rest if not x.startswith("-")), None) if cmd != "mark" else None
            synced = sync(root, table, a.tracker_json, a.max_age_minutes, folder, not a.no_count_check)
        if cmd == "mark":
            out = mark(root, table, rest)
        else:
            if cmd == "next" and "--synced" not in rest:
                rest = [*rest, "--synced"]
            out = tickets_json(root, [cmd, *rest])
    except NeedQuery as e:
        print(json.dumps({"error": str(e), "query": QUERY_HINT}, ensure_ascii=False), file=sys.stderr)
        return 3
    if synced is not None:
        out["tracker_sync"] = synced
    print(json.dumps(out, ensure_ascii=False))
    return 0


if __name__ == "__main__":
    if sys.platform == "win32":
        sys.stdout.reconfigure(encoding="utf-8")
        sys.stderr.reconfigure(encoding="utf-8")
    sys.exit(main())
