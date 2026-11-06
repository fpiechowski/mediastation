# /// script
# requires-python = ">=3.11"
# ///
"""phase — read the workflow phase of the active initiative from the ticket tree and git.

The phase is never taken from memory: a resumed orchestrator runs this and starts the step it names.
It walks the epics of the active initiative in build order (`tickets.py status`) and stops at the first
epic that is neither done nor dropped:

  1  the epic has no folder or no tickets                                  -> epic inception
  2  a ticket's state is neither done nor dropped                           -> epic build
  3  no committed retrospective, or one older than the last commit under
     the epic's tickets/ folder (tickets changed after the retro)          -> retrospective
  4  no acceptance plan, or its frontmatter `verdict` is not "accepted"     -> acceptance
  5  accepted, but the epic file's status is not done                       -> close
With every epic done or dropped: 6 (close the initiative) while the initiative file is not done,
0 (next initiative) once it is. No active initiative, or tickets.py failing to find one: 0.

Output: one JSON object on stdout: `phase`, `initiative`, `initiative_status`, `epic` (the slug the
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


def read_phase(root: Path, status: dict | None, out_dir: Path) -> dict:
    if not status or not status.get("folder"):
        return {"phase": 0, "initiative": None, "initiative_status": None, "epic": None,
                "evidence": {"reason": "no active initiative"}, "next_epic": None, "epics": []}
    initiative = status["folder"]
    init_dir = out_dir / initiative
    init_status = frontmatter(init_dir / f"{initiative}.md").get("status", "")
    by_epic: dict[str, list[dict]] = {}
    for ticket in status.get("tickets", []):
        by_epic.setdefault(ticket.get("epic"), []).append(ticket)

    rows, current, following = [], None, None
    for epic in status.get("epics", []):
        slug, folder = epic.get("slug"), epic.get("folder")
        row = {"slug": slug, "status": epic.get("status") or "", "phase": None}
        if row["status"] in FINISHED:
            row["phase"] = 6
        elif current is None or following is None:
            epic_dir = init_dir / "tickets" / (folder or slug)
            tickets = by_epic.get(slug, []) if folder else []
            row["phase"], row["evidence"] = epic_phase(root, epic_dir, slug, tickets)
            if current is None:
                current = row
            else:
                following = row
        rows.append(row)

    base = {"initiative": initiative, "initiative_status": init_status,
            "epics": [{k: v for k, v in r.items() if k != "evidence"} for r in rows]}
    if current is None:
        phase = 0 if init_status in FINISHED else 6
        reason = "initiative done" if phase == 0 else "every epic done or dropped, initiative not closed"
        return {"phase": phase, "epic": None, "evidence": {"reason": reason}, "next_epic": None, **base}
    next_epic = {"slug": following["slug"], "phase": following["phase"]} if following else None
    return {"phase": current["phase"], "epic": current["slug"], "evidence": current["evidence"], "next_epic": next_epic, **base}


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--project-root", type=Path, default=Path.cwd(), help="the folder holding _bmad/ (default: cwd)")
    parser.add_argument("--status-json", type=Path, help="read tickets.py status output from this file instead of running it")
    parser.add_argument("--output-folder", help="the BMad output folder (default: core.output_folder from resolve_config.py)")
    args = parser.parse_args(argv)
    try:
        root = args.project_root.resolve()
        result = read_phase(root, load_status(root, args.status_json), output_folder(root, args.output_folder))
    except (ScriptError, OSError, json.JSONDecodeError) as error:
        print(f"phase: {error}", file=sys.stderr)
        return 2
    sys.stdout.reconfigure(encoding="utf-8")
    print(json.dumps(result, ensure_ascii=False, indent=2))
    return 0


if __name__ == "__main__":
    sys.exit(main())
