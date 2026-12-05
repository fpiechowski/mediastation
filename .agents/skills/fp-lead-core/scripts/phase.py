# /// script
# requires-python = ">=3.11"
# ///
"""phase — read where the BMad workflow stands, from the ticket tree and git, for one Lead's scope.

The phase is never taken from memory: a resumed Lead runs this and starts the step it names.

Initiative scope (the default; with --epic, the same walk reported for that one epic): it walks the
epics of the active initiative in build order (`tickets.py status`) and stops at the first epic that
is neither done nor dropped:

  1  the epic has no folder or no tickets                                  -> epic inception
  2  a ticket's state is neither done nor dropped                           -> epic build
  3  no committed retrospective, or one older than the last commit under
     the epic's tickets/ folder (tickets changed after the retro)          -> retrospective
  4  no acceptance plan, or its frontmatter `verdict` is not "accepted"     -> acceptance
  5  accepted, but the epic file's status is not done                       -> close
With every epic done or dropped: 6 (close the initiative) while the initiative file is not done,
0 (next initiative) once it is. No active initiative, or tickets.py failing to find one: 0. An active
initiative with no epics yet (a skeleton): 0 with the reason "initiative not set up".
With --batch-acceptance an epic at phase 4 does not stop the walk: it is listed under
`awaiting_acceptance` and the walk goes on, for an initiative whose acceptance waits for several epics.

Program scope (--scope program): the top-level initiatives (folders `initiative-*` under the output
folder whose file says `type: initiative` and `parent: none` or no parent), ordered by their
frontmatter `after`. Output: `initiative` (the first one not done or dropped, or null when all are),
its `state` (`setup`: no epics yet; `in-progress`; `waiting`: an `after` names one not done; `done`),
`active_initiative`, `evidence`, and `initiatives` (slug, title, status, after) in that order.

Backlog scope (--scope backlog): the standalone tickets of the backlog folder (`backlog` in `tickets.py
status`), for the Backlog Lead. Which ticket to refine or build next comes from `tickets.py next backlog`;
this reports what the acceptance needs. `delivered`: backlog tickets that are done, were merged into HEAD
(a merge commit's `Ticket: backlog/backlog-<id>` trailer names it; a merge with no `Ticket:` trailer, its
subject: `ticket/backlog-<id>-...` or `ticket/backlog-<id>:`), and are in no backlog acceptance plan
(`backlog-*-acceptance.md` in the backlog folder, its frontmatter `tickets` a list of ticket file names,
inline or one `- item` per line; a plan without it is an error); each carries `merge`, the merge commit.
`awaiting_acceptance`: those plans whose frontmatter `verdict` is empty (the user has not given it).
`state`: `awaiting-acceptance` when a plan waits, else `needs-acceptance-plan` when `delivered` is not
empty, else `clear`. Also `open` (tickets not done or dropped: ref, id, title, state) and `folder`.

Output (initiative scope): one JSON object on stdout: `phase`, `initiative`, `initiative_status`, `epic` (the slug the
phase is about, or null), `evidence` (what decided it), `next_epic` (slug and phase of the epic after it in
build order that is not done or dropped, or null), `epics` (slug, status, phase: 6 for a finished epic,
null for one not read).
Exit codes: 0 a phase was read; 2 a usage or environment error, with a one-line reason on stderr.
"""

from __future__ import annotations

import argparse
import json
import re
import subprocess
import sys
from pathlib import Path

FINISHED = ("done", "dropped")


class ScriptError(Exception):
    pass


def run(cmd: list[str], cwd: Path) -> subprocess.CompletedProcess:
    return subprocess.run(cmd, cwd=cwd, capture_output=True, text=True, encoding="utf-8")


def frontmatter(path: Path) -> dict[str, str]:
    """Flat `key: value` pairs of a Markdown file's YAML frontmatter; enough for status and verdict."""
    try:
        text = path.read_text(encoding="utf-8")
    except OSError:
        return {}
    match = re.match(r"^---\r?\n(.*?)\r?\n---", text, re.S)
    if not match:
        return {}
    pairs = {}
    for line in match.group(1).splitlines():
        key, sep, value = line.partition(":")
        if sep and not line.startswith((" ", "\t")):
            pairs[key.strip()] = value.strip().strip("\"'")
    return pairs


def last_commit(root: Path, path: Path) -> str | None:
    result = run(["git", "log", "-1", "--format=%H", "--", str(path)], root)
    if result.returncode != 0:
        raise ScriptError(f"git log failed: {result.stderr.strip()}")
    return result.stdout.strip() or None


def is_ancestor(root: Path, older: str, newer: str) -> bool:
    return older == newer or run(["git", "merge-base", "--is-ancestor", older, newer], root).returncode == 0


def is_dirty(root: Path, path: Path) -> bool:
    result = run(["git", "status", "--porcelain", "--", str(path)], root)
    return bool(result.stdout.strip())


def load_status(root: Path, status_json: Path | None) -> dict | None:
    if status_json:
        return json.loads(status_json.read_text(encoding="utf-8"))
    result = run(["uv", "run", str(root / "_bmad/method/scripts/tickets.py"), "--project-root", str(root), "status"], root)
    if result.returncode != 0:
        return None
    return json.loads(result.stdout)


def output_folder(root: Path, override: str | None) -> Path:
    if override:
        return Path(override)
    result = run(["uv", "run", str(root / "_bmad/scripts/resolve_config.py"), "--project-root", str(root), "--key", "core.output_folder"], root)
    if result.returncode != 0:
        raise ScriptError(f"resolve_config.py failed: {result.stderr.strip()}")
    value = json.loads(result.stdout).get("core.output_folder") or "{project-root}/_bmad-output"
    return Path(value.replace("{project-root}", str(root)))


def rel(root: Path, path: Path) -> str:
    try:
        return path.relative_to(root).as_posix()
    except ValueError:
        return path.as_posix()


def epic_phase(root: Path, epic_dir: Path, slug: str, tickets: list[dict]) -> tuple[int, dict]:
    if not tickets:
        return 1, {"reason": "no tickets", "folder": rel(root, epic_dir)}
    open_tickets = [{"ref": t.get("ref"), "title": t.get("title"), "state": t.get("state"), "status": t.get("status")}
                    for t in tickets if t.get("state") not in FINISHED]
    if open_tickets:
        return 2, {"reason": "tickets not done or dropped", "open": open_tickets}

    retro = epic_dir / f"{slug}-retrospective.md"
    retro_sha = last_commit(root, retro) if retro.exists() else None
    tickets_sha = last_commit(root, epic_dir / "tickets")
    if not retro_sha or is_dirty(root, retro):
        return 3, {"reason": "no committed retrospective", "retro": rel(root, retro)}
    if tickets_sha and not is_ancestor(root, tickets_sha, retro_sha):
        return 3, {"reason": "tickets changed after the retrospective", "retro_commit": retro_sha[:7], "tickets_commit": tickets_sha[:7]}
    retro_fm = frontmatter(retro)

    plans = sorted(epic_dir.glob(f"{slug}-*-acceptance.md"))
    evidence = {"retro": rel(root, retro), "retro_commit": retro_sha[:7], "retro_verdict": retro_fm.get("verdict", "")}
    if not plans:
        return 4, {**evidence, "reason": "no acceptance plan"}
    plan_fm = frontmatter(plans[-1])
    evidence |= {"plan": rel(root, plans[-1]), "plan_status": plan_fm.get("status", ""), "plan_verdict": plan_fm.get("verdict", "")}
    if plan_fm.get("verdict", "").lower() != "accepted":
        return 4, {**evidence, "reason": "acceptance plan without the user's accepted"}
    return 5, {**evidence, "reason": "accepted, epic not closed"}


def read_phase(root: Path, status: dict | None, out_dir: Path, epic_slug: str | None = None,
               batch_acceptance: bool = False) -> dict:
    if not status or not status.get("folder"):
        return {"phase": 0, "initiative": None, "initiative_status": None, "epic": None,
                "evidence": {"reason": "no active initiative"}, "next_epic": None, "epics": []}
    initiative = status["folder"]
    init_dir = out_dir / initiative
    init_status = frontmatter(init_dir / f"{initiative}.md").get("status", "")
    by_epic: dict[str, list[dict]] = {}
    for ticket in status.get("tickets", []):
        by_epic.setdefault(ticket.get("epic"), []).append(ticket)

    rows, current, following, waiting = [], None, None, []
    for epic in status.get("epics", []):
        slug, folder = epic.get("slug"), epic.get("folder")
        row = {"slug": slug, "status": epic.get("status") or "", "phase": None}
        if row["status"] in FINISHED:
            row["phase"] = 6
        elif current is None or following is None or slug == epic_slug or batch_acceptance:
            epic_dir = init_dir / "tickets" / (folder or slug)
            tickets = by_epic.get(slug, []) if folder else []
            row["phase"], row["evidence"] = epic_phase(root, epic_dir, slug, tickets)
            if batch_acceptance and row["phase"] == 4:
                waiting.append(slug)
            elif current is None:
                current = row
            elif following is None:
                following = row
        rows.append(row)

    base = {"initiative": initiative, "initiative_status": init_status,
            "epics": [{k: v for k, v in r.items() if k != "evidence"} for r in rows]}
    if batch_acceptance:
        base["awaiting_acceptance"] = waiting
    if epic_slug is not None:
        mine = next((r for r in rows if r["slug"] == epic_slug), None)
        if mine is None:
            raise ScriptError(f"{epic_slug}: not an epic of {initiative}")
        evidence = mine.get("evidence") or {"reason": "epic done or dropped"}
        return {"phase": mine["phase"], "epic": epic_slug, "evidence": evidence, "next_epic": None, **base}
    if not rows and init_status not in FINISHED:
        return {"phase": 0, "epic": None, "evidence": {"reason": "initiative not set up"}, "next_epic": None, **base}
    if current is None:
        phase = 0 if init_status in FINISHED else 6
        reason = "initiative done" if phase == 0 else "every epic done or dropped, initiative not closed"
        return {"phase": phase, "epic": None, "evidence": {"reason": reason}, "next_epic": None, **base}
    next_epic = {"slug": following["slug"], "phase": following["phase"]} if following else None
    return {"phase": current["phase"], "epic": current["slug"], "evidence": current["evidence"], "next_epic": next_epic, **base}


def frontmatter_list(value: str) -> list[str]:
    """A flat YAML list such as `[a, b]`, or one bare value; empty for `[]` or nothing."""
    value = value.strip()
    if value.startswith("[") and value.endswith("]"):
        value = value[1:-1]
    items = (v.strip().strip("\"'") for v in value.split(","))
    return [v for v in items if v]


def active_initiative(root: Path) -> str | None:
    result = run(["uv", "run", str(root / "_bmad/scripts/resolve_config.py"), "--project-root", str(root),
                  "--key", "core.active_initiative"], root)
    if result.returncode != 0:
        raise ScriptError(f"resolve_config.py failed: {result.stderr.strip()}")
    try:
        return json.loads(result.stdout).get("core.active_initiative") or None
    except json.JSONDecodeError as error:
        raise ScriptError(f"resolve_config.py printed no JSON: {error}") from error


def has_epics(folder: Path) -> bool:
    """The test `tickets.py status` applies too: an epic folder, or an `[[epic]]` table in tickets.toml."""
    tickets = folder / "tickets"
    if not tickets.is_dir():
        return False
    if any(d.is_dir() for d in tickets.glob("epic-*")):
        return True
    breakdown = tickets / "tickets.toml"
    return breakdown.is_file() and re.search(r"^\s*\[\[epic\]\]", breakdown.read_text(encoding="utf-8"), re.M) is not None


def read_program(out_dir: Path, active: str | None) -> dict:
    found = {}
    for folder in sorted(out_dir.glob("initiative-*")):
        fm = frontmatter(folder / f"{folder.name}.md")
        if fm.get("type") != "initiative" or fm.get("parent", "none") not in ("", "none"):
            continue
        found[folder.name] = {"slug": folder.name, "title": fm.get("title", ""), "status": fm.get("status", ""),
                              "after": [a for a in frontmatter_list(fm.get("after", "")) if a != folder.name],
                              "has_epics": has_epics(folder)}
    ordered, placed = [], set()
    while len(ordered) < len(found):
        ready = [s for s in found if s not in placed and all(a in placed or a not in found for a in found[s]["after"])]
        if not ready:  # a cycle in `after`: take the rest in name order rather than fail
            ready = [s for s in found if s not in placed]
        placed.add(ready[0])
        ordered.append(found[ready[0]])

    rows = [{k: r[k] for k in ("slug", "title", "status", "after")} for r in ordered]
    base = {"scope": "program", "active_initiative": active, "initiatives": rows}
    current = next((r for r in ordered if r["status"] not in FINISHED), None)
    if current is None:
        return {"initiative": None, "state": "done", "evidence": {"reason": "every top-level initiative done or dropped"}, **base}
    unmet = [a for a in current["after"] if a in found and found[a]["status"] not in FINISHED]
    if unmet:
        state, evidence = "waiting", {"reason": "after names an initiative not done", "after": unmet}
    elif not current["has_epics"]:
        state, evidence = "setup", {"reason": "no epics yet"}
    else:
        state, evidence = "in-progress", {"reason": "epics not all done"}
    return {"initiative": current["slug"], "state": state, "evidence": evidence, **base}


# The branch in a merge subject: `Merge branch 'ticket/backlog-14-slug'` or `Merge ticket/backlog-32: title`.
BACKLOG_BRANCH = re.compile(r"ticket/backlog-(\d+)(?=[-:'\s]|$)")
# The `Ticket:` trailer of a backlog merge: `backlog/backlog-32` (ticket-builds.md, "The merge message").
BACKLOG_TRAILER = re.compile(r"backlog/backlog-(\d+)")


def merged_backlog_ids(root: Path) -> dict[int, str]:
    """Id -> newest merge commit on HEAD of each backlog ticket. A merge with a `Ticket:` trailer is
    read from the trailer only (an epic ticket's trailer names no backlog ticket); a merge without
    one from the branch its subject names."""
    if run(["git", "rev-parse", "--verify", "-q", "HEAD"], root).returncode != 0:
        if run(["git", "rev-parse", "--git-dir"], root).returncode != 0:
            raise ScriptError(f"{root} is not a git repository")
        return {}  # no commits yet: nothing merged
    fmt = "--format=%H%x1f%s%x1f%(trailers:key=Ticket,valueonly,separator=%x1f)%x1e"
    result = run(["git", "log", "--merges", fmt, "HEAD"], root)
    if result.returncode != 0:
        raise ScriptError(f"git log failed: {result.stderr.strip()}")
    merged: dict[int, str] = {}
    for record in result.stdout.split("\x1e"):
        fields = record.strip("\r\n").split("\x1f")
        if len(fields) < 2:
            continue
        sha, subject = fields[0], fields[1]
        trailers = [t.strip() for t in fields[2:] if t.strip()]
        if trailers:
            ids = [m.group(1) for t in trailers if (m := BACKLOG_TRAILER.fullmatch(t))]
        else:
            ids = [m.group(1) for m in BACKLOG_BRANCH.finditer(subject)]
        for n in ids:
            merged.setdefault(int(n), sha)  # git log lists the newest first
    return merged


def frontmatter_block_list(path: Path, key: str) -> list[str]:
    """A frontmatter list in either form: `key: [a, b]` or `key:` followed by `  - a` lines."""
    try:
        text = path.read_text(encoding="utf-8")
    except OSError:
        return []
    match = re.match(r"^---\r?\n(.*?)\r?\n---", text, re.S)
    if not match:
        return []
    lines = match.group(1).splitlines()
    for i, line in enumerate(lines):
        name, sep, value = line.partition(":")
        if sep and name.strip() == key and not line.startswith((" ", "\t")):
            if value.strip():
                return frontmatter_list(value)
            items = []
            for item in lines[i + 1:]:
                stripped = item.strip()
                if not stripped.startswith("- "):
                    break
                items.append(stripped[2:].strip().strip("\"'"))
            return [v for v in items if v]
    return []


def read_backlog(root: Path, status: dict | None, out_dir: Path) -> dict:
    view = (status or {}).get("backlog") or {}
    if view.get("error"):
        raise ScriptError(f"tickets.py could not read the backlog: {view['error']}")
    folder = out_dir / (view.get("folder") or "backlog")
    tickets = view.get("tickets", [])
    covered, waiting = set(), []
    for plan in sorted(folder.glob("backlog-*-acceptance.md")):
        fm = frontmatter(plan)
        names = frontmatter_block_list(plan, "tickets")
        if not names:
            raise ScriptError(f"{rel(root, plan)}: no `tickets` list in its frontmatter")
        covered.update(names)
        if not fm.get("verdict", "").strip():
            waiting.append({"plan": rel(root, plan), "tickets": names, "status": fm.get("status", "")})
    merged = merged_backlog_ids(root)
    delivered = [{"ref": t.get("ref") or t.get("file"), "id": t.get("id"), "title": t.get("title"),
                  "merge": merged[_int(t.get("id"))]}
                 for t in tickets
                 if t.get("state") == "done" and _int(t.get("id")) in merged and (t.get("file") or t.get("ref")) not in covered]
    open_tickets = [{"ref": t.get("ref") or t.get("file"), "id": t.get("id"), "title": t.get("title"), "state": t.get("state")}
                    for t in tickets if t.get("state") not in FINISHED]
    if waiting:
        state, reason = "awaiting-acceptance", "an acceptance plan has no verdict from the user"
    elif delivered:
        state, reason = "needs-acceptance-plan", "delivered tickets are in no acceptance plan"
    else:
        state, reason = "clear", "no delivered ticket waits for acceptance"
    return {"scope": "backlog", "folder": rel(root, folder), "state": state, "evidence": {"reason": reason},
            "delivered": delivered, "awaiting_acceptance": waiting, "open": open_tickets}


def _int(value) -> int | None:
    try:
        return int(value)
    except (TypeError, ValueError):
        return None


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--project-root", type=Path, default=Path.cwd(), help="the folder holding _bmad/ (default: cwd)")
    parser.add_argument("--status-json", type=Path, help="read tickets.py status output from this file instead of running it")
    parser.add_argument("--output-folder", help="the BMad output folder (default: core.output_folder from resolve_config.py)")
    parser.add_argument("--scope", choices=("initiative", "program", "backlog"), default="initiative", help="the Lead's scope (default: initiative)")
    parser.add_argument("--epic", help="initiative scope: report the phase of this epic slug")
    parser.add_argument("--batch-acceptance", action="store_true", help="initiative scope: an epic at phase 4 does not stop the walk")
    parser.add_argument("--active-initiative", help="program scope: the active initiative (default: core.active_initiative)")
    args = parser.parse_args(argv)
    try:
        root = args.project_root.resolve()
        out_dir = output_folder(root, args.output_folder)
        if args.scope == "program":
            result = read_program(out_dir, args.active_initiative or active_initiative(root))
        elif args.scope == "backlog":
            result = read_backlog(root, load_status(root, args.status_json), out_dir)
        else:
            result = read_phase(root, load_status(root, args.status_json), out_dir, args.epic, args.batch_acceptance)
    except (ScriptError, OSError, json.JSONDecodeError) as error:
        print(f"phase: {error}", file=sys.stderr)
        return 2
    sys.stdout.reconfigure(encoding="utf-8")
    print(json.dumps(result, ensure_ascii=False, indent=2))
    return 0


if __name__ == "__main__":
    sys.exit(main())
