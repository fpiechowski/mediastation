# /// script
# requires-python = ">=3.11"
# ///
"""Say which ticket of the program is built next, from the program queue and `next`.

  uv run program_queue.py --queue <file> --next <file> [--project-root <dir>]
                          [--source backlog|epic-<slug>] [--started <ref> ...]

The program queue (`fp-program-lead`, references/program-queue.md) is a Markdown file that the
Program Lead writes in the brief folder. After an optional `# ` title, a header of `key: value`
lines up to the first blank line or `##` heading:

  session: <Program Lead sessionId>
  status: open | closed
  since: <master SHA when the queue was opened>
  mode: parallel | serial
  backlog_every: <N>
  updated: YYYY-MM-DD HH:MM

then the sections `## Pins` and `## Urgent`, one `- <ref> | <date> | (user) or (auto) | <note>`
line per ticket. A ref is a ticket's `ref` from `next` (`4.16`), `backlog-<id>`, a backlog file
name or a tracker key (`MED-12`).

`--next` is the JSON of `next` with no folder, run through the tickets wrapper: the active
initiative's epics and, under `backlog`, the backlog folder. The candidates are its
`ready_to_start` rows. They are ranked, strongest first:

  1. pins, in the file's order;
  2. urgent: the `## Urgent` lines in the file's order, then each bug whose leaf file has
     `severity: P0` or `P1` (P0 first), in `next` order;
  3. the rest, the two sources interleaved: the backlog is due when
     epic starts >= (backlog_every - 1) * (backlog starts + 1); within a source, `next` order.
     `backlog_every: 0` puts every epic row before the backlog rows.

A start is a ticket merged on `master` after `since` (the first segment of its `Ticket:` trailer
says `backlog` or not), a row `in_progress` now, or a `--started` ref. Each ranked ticket counts as
one more start of its source for the ones below it.

`owner_running` says whether the Lead that builds the row has a running state file in the
queue's folder (`lead_state.py`: `epic-<slug>-state.md`, `backlog-state.md`).

With `--source`, `verdict` is for that Lead's first row in the order (`ticket`):
  none     the source has no ready row;
  start    no row of a running Lead is ranked above it (serial mode: and no build runs);
  beside   parallel mode, rows of other running Leads are ranked above it (`ahead`): start it only
           when it can run beside each of them and each running build ("How many at once");
  wait     serial mode, and a build runs or a row of another running Lead is ranked above it.
With no queue file, or `status: closed`, `active` is false and the verdict for a source with a
ready row is `start`: the Lead works as with no queue.

Prints one JSON object. Exit 0; 2 when `--next` cannot be read or a usage error.
"""

from __future__ import annotations

import argparse
import importlib.util
import json
import os
import re
import subprocess
import sys
from datetime import datetime
from pathlib import Path

DEFAULT_MODE = "parallel"
DEFAULT_BACKLOG_EVERY = 3
URGENT_SEVERITIES = ("P0", "P1")
KEY_LINE = re.compile(r"^([A-Za-z_][\w-]*):\s*(.*)$")
SEVERITY = re.compile(r"^severity:\s*\"?(P\d)\"?\s*$", re.MULTILINE)


def _lead_state():
    spec = importlib.util.spec_from_file_location("lead_state", Path(__file__).with_name("lead_state.py"))
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


def read_queue(path: Path) -> dict | None:
    """The queue file as {header..., pins: [...], urgent: [...]}; None when there is no file."""
    try:
        text = path.read_bytes().decode("utf-8-sig", "replace")
    except FileNotFoundError:
        return None
    lines = text.splitlines()
    start = 1 if lines and lines[0].startswith("# ") else 0
    while start < len(lines) and not lines[start].strip():
        start += 1
    q: dict = {"pins": [], "urgent": []}
    i = start
    while i < len(lines) and lines[i].strip() and not lines[i].startswith("##"):
        m = KEY_LINE.match(lines[i].strip())
        if not m:
            break
        q.setdefault(m.group(1).lower(), m.group(2).strip())
        i += 1
    section = None
    for line in lines[i:]:
        if line.startswith("## "):
            name = line[3:].strip().lower()
            section = "pins" if name.startswith("pin") else "urgent" if name.startswith("urgent") else None
            continue
        s = line.strip()
        if section and s.startswith(("- ", "* ")):
            parts = [p.strip() for p in s[2:].split("|")]
            if parts[0]:
                q[section].append({"ref": parts[0].strip("`"), "date": parts[1] if len(parts) > 1 else "",
                                   "by": parts[2] if len(parts) > 2 else "",
                                   "note": " | ".join(parts[3:]) if len(parts) > 3 else ""})
    return q


def rows(next_json: dict, state: str) -> list[dict]:
    """The rows of one state, epic rows first, then backlog rows, each with `source` and `key`."""
    out = []
    for r in next_json.get(state, []) or []:
        if r.get("epic"):
            out.append({**r, "source": r["epic"], "key": str(r.get("ref"))})
    for r in (next_json.get("backlog") or {}).get(state, []) or []:
        out.append({**r, "source": "backlog", "key": f"backlog-{r.get('id')}"})
    return out


def names(row: dict) -> set[str]:
    n = {row["key"], str(row.get("ref", "")), str(row.get("file", "")), str(row.get("tracker_id", ""))}
    if row.get("file"):
        n.add(Path(row["file"]).stem)
    return {x.lower() for x in n if x}


def find(ref: str, pool: list[dict]) -> dict | None:
    want = ref.lower()
    return next((r for r in pool if want in names(r)), None)


def severity(row: dict, project_root: Path, output_folder: str, initiative: str, backlog_folder: str) -> str:
    if row.get("type") != "bug" or not row.get("file"):
        return ""
    out = project_root / output_folder
    if row["source"] == "backlog":
        leaf = out / backlog_folder / row["file"]
    else:
        leaf = out / initiative / "tickets" / row["source"] / "tickets" / row["file"]
    try:
        m = SEVERITY.search(leaf.read_text(encoding="utf-8", errors="replace").split("\n---", 1)[0])
    except OSError:
        return ""
    return m.group(1) if m else ""


def merged_starts(project_root: Path, since: str) -> tuple[dict, str | None]:
    counts = {"epic": 0, "backlog": 0}
    if not since:
        return counts, None
    p = subprocess.run(["git", "log", "--first-parent", "--merges", f"{since}..master",
                        "--format=%(trailers:key=Ticket,valueonly,separator=)"],
                       cwd=project_root, capture_output=True, text=True, encoding="utf-8")
    if p.returncode != 0:
        return counts, f"git log {since}..master failed: {p.stderr.strip()[:200]}"
    for line in p.stdout.splitlines():
        t = line.strip()
        if t:
            counts["backlog" if t.split("/")[0] == "backlog" else "epic"] += 1
    return counts, None


def kind(source: str) -> str:
    return "backlog" if source == "backlog" else "epic"


def rank(candidates: list[dict], queue: dict, counts: dict, backlog_every: int, sev: dict) -> list[dict]:
    left = list(candidates)
    order: list[dict] = []
    c = dict(counts)

    def take(row: dict, why: str):
        left.remove(row)
        order.append({**row, "why": why})
        c[kind(row["source"])] += 1

    for pin in queue.get("pins", []):
        r = find(pin["ref"], left)
        if r:
            take(r, f"pin {pin['date']} {pin['by']}".strip())
    for u in queue.get("urgent", []):
        r = find(u["ref"], left)
        if r:
            take(r, f"urgent {u['date']} {u['by']}".strip())
    for level in URGENT_SEVERITIES:
        for r in [r for r in left if sev.get(r["key"]) == level]:
            take(r, f"urgent: bug {level}")
    epic = [r for r in left if kind(r["source"]) == "epic"]
    back = [r for r in left if kind(r["source"]) == "backlog"]
    while epic or back:
        due_backlog = backlog_every > 0 and c["epic"] >= (backlog_every - 1) * (c["backlog"] + 1)
        if back and (due_backlog or not epic):
            take(back.pop(0), "backlog due" if due_backlog else "next order")
        else:
            take(epic.pop(0), "epic due" if backlog_every > 0 and back else "next order")
    return order


def verdict(source: str, order: list[dict], running: list[dict], mode: str, active: bool) -> dict:
    mine_i = next((i for i, r in enumerate(order) if r["source"] == source), None)
    if mine_i is None:
        return {"verdict": "none", "ticket": None, "ahead": []}
    mine = order[mine_i]["key"]
    if not active:
        return {"verdict": "start", "ticket": mine, "ahead": []}
    ahead = [r["key"] for r in order[:mine_i] if r["source"] != source and r.get("owner_running")]
    if mode == "serial":
        if running:
            return {"verdict": "wait", "ticket": mine, "ahead": ahead, "reason": "a build runs (serial mode)"}
        return {"verdict": "wait" if ahead else "start", "ticket": mine, "ahead": ahead}
    return {"verdict": "beside" if ahead else "start", "ticket": mine, "ahead": ahead}


def build(queue_path: Path, next_json: dict, project_root: Path, source: str | None, started: list[str],
          output_folder: str) -> dict:
    queue = read_queue(queue_path)
    active = bool(queue) and queue.get("status", "open").split()[0].lower() != "closed"
    q = queue if active else {"pins": [], "urgent": []}
    mode = (q.get("mode") or DEFAULT_MODE).split()[0].lower()
    try:
        every = int((q.get("backlog_every") or str(DEFAULT_BACKLOG_EVERY)).split()[0])
    except ValueError:
        every = DEFAULT_BACKLOG_EVERY
    warnings = []
    if mode not in ("parallel", "serial"):
        warnings.append(f"unknown mode {mode!r}: read as parallel")
        mode = "parallel"
    candidates = rows(next_json, "ready_to_start")
    in_progress = rows(next_json, "in_progress")
    extra = [r for r in candidates if any(s.lower() in names(r) for s in started)]
    for r in extra:
        candidates.remove(r)
    running = in_progress + extra

    counts, err = merged_starts(project_root, q.get("since", "")) if active else ({"epic": 0, "backlog": 0}, None)
    if err:
        warnings.append(err)
    for r in running:
        counts[kind(r["source"])] += 1

    initiative = next_json.get("folder", "")
    backlog_folder = (next_json.get("backlog") or {}).get("folder", "backlog")
    sev = {r["key"]: severity(r, project_root, output_folder, initiative, backlog_folder) for r in candidates}
    order = rank(candidates, q, counts, every if active else 0, sev)

    owners: set[str] = set()
    try:
        state = _lead_state().scan(queue_path.parent, [], _now(), False)
        for e in state["leads"]:
            if e["kind"] == "backlog":
                owners.add("backlog")
            elif e["kind"] == "epic":  # epic-<slug>-state.md; the slug may keep its `epic-` prefix
                owners.add(e["scope"] if e["scope"].startswith("epic-") else f"epic-{e['scope']}")
    except Exception as e:  # a state folder that cannot be read: nobody counts as running
        warnings.append(f"lead_state: {e}")
    for r in order:
        r["owner_running"] = r["source"] in owners

    pins = []
    for pin in q.get("pins", []):
        if any(r["why"].startswith("pin") and pin["ref"].lower() in names(r) for r in order):
            continue
        r = find(pin["ref"], running)
        if r:
            pins.append({**pin, "state": "started", "ticket": r["key"]})
            continue
        for group in ("blocked", "ready_to_refine"):
            b = find(pin["ref"], rows(next_json, group))
            if b:
                pins.append({**pin, "state": group, "ticket": b["key"], "waiting_on": b.get("waiting_on", []),
                             "blocked_reason": b.get("blocked_reason", "")})
                break
        else:
            pins.append({**pin, "state": "not found"})

    out = {
        "queue": str(queue_path), "active": active, "mode": mode, "backlog_every": every if active else 0,
        "counts": counts, "running": [{"ticket": r["key"], "source": r["source"]} for r in running],
        "order": [{"ticket": r["key"], "source": r["source"], "title": r.get("title", ""), "why": r["why"],
                   "owner_running": r["owner_running"]} for r in order],
        "pins_not_ready": pins, "warnings": warnings,
    }
    if source:
        out["for"] = {"source": source, **verdict(source, order, running, mode, active)}
    return out


def _now():
    return datetime.now().replace(second=0, microsecond=0)


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--queue", required=True, help="the program queue file; %%VAR%% expands")
    ap.add_argument("--next", required=True, help="a file with the JSON of `next` (no folder), from the wrapper")
    ap.add_argument("--project-root", default=".", help="the repository (git log, leaf files)")
    ap.add_argument("--output-folder", default="_bmad-output", help="core.output_folder, relative to the root")
    ap.add_argument("--source", help="the asking Lead's source: backlog or epic-<slug>")
    ap.add_argument("--started", action="append", default=[], help="a ref started in this turn, not yet in `next`")
    a = ap.parse_args(argv)
    try:
        next_json = json.loads(Path(os.path.expandvars(a.next)).read_bytes().decode("utf-8-sig"))
    except (OSError, ValueError) as e:
        print(f"error: cannot read --next: {e}", file=sys.stderr)
        return 2
    if not isinstance(next_json, dict):
        print("error: --next is not a JSON object", file=sys.stderr)
        return 2
    out = build(Path(os.path.expandvars(a.queue)), next_json, Path(a.project_root), a.source, a.started,
                a.output_folder)
    print(json.dumps(out, ensure_ascii=False, indent=1))
    return 0


if __name__ == "__main__":
    sys.exit(main())
