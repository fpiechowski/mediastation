# /// script
# requires-python = ">=3.11"
# ///
"""Say which Leads run, from their state files.

  uv run lead_state.py --folder <workflow.briefs_folder> [--all] [file ...]

Reads every `*-state.md` in the folder (or only the files named). A state file may
start with a header (references/sessions.md, "The reporting contract"): after an
optional `# ` title line and blank lines, `key: value` lines up to the next blank
line or `##` heading, among them

  session: <sessionId>
  status: running | waiting | done | archived
  next_watchdog: YYYY-MM-DD HH:MM
  updated: YYYY-MM-DD HH:MM

A file has a header when that block holds `status:` with one of those four values.

- `running`, `waiting`: verdict `running`; `"overdue": true` when `next_watchdog`
  has passed (its watchdog should have woken it).
- `done`, `archived`: verdict `stopped`.
- No header: verdict `unknown`. The last `phase:`, `updated:` and watchdog lines
  are read as they stand. `hint` is `running` when their watchdog time is still
  ahead, `stale` when it passed, null when no time can be read.

Free-form lines are a hint only; the Lead's session status decides.

The kind of Lead comes from the file name: `program-state.md`, `process-state.md`,
`backlog-state.md`, `initiative-<slug>-state.md`, `epic-<slug>-state.md`,
`<ref>-ticket-state.md`.

Prints JSON `{"now", "running": [...], "maybe_running": [...], "leads": [...]}`:
`running` the files with the verdict `running`, `maybe_running` the `unknown` files
with the hint `running`; `leads` holds those two kinds, or every file with `--all`.
Exit 0; 1 when the folder does not exist or `--now` does not parse. A file that cannot be read is an entry
with `error`, never a crash.
"""

from __future__ import annotations

import argparse
import json
import os
import re
import sys
from datetime import datetime, timedelta
from pathlib import Path

STATUSES = {"running": "running", "waiting": "running", "done": "stopped", "archived": "stopped"}
KEY_LINE = re.compile(r"^([A-Za-z_][\w -]*?):\s*(.*)$")
DATETIME = re.compile(r"(\d{4}-\d{2}-\d{2})(?:[ T](\d{1,2}):(\d{2}))?")
CLOCK = re.compile(r"(?<![\d:])~?(\d{1,2}):(\d{2})(?![\d:])")
HOURS = re.compile(r"\+\s*(\d+(?:\.\d+)?)\s*h\b|(?<![\d:.])(\d+(?:\.\d+)?)\s*h\b", re.IGNORECASE)
WATCHDOG = re.compile(r"^\s*(?:-\s*)?(?:next[ _])?watchdog\b[^:]*:\s*(.*)$", re.IGNORECASE)


def kind_of(name: str) -> tuple[str, str]:
    stem = name[: -len("-state.md")]
    if stem in ("program", "process", "backlog"):
        return stem, stem
    if stem.endswith("-ticket"):
        return "ticket", stem[: -len("-ticket")]
    for k in ("initiative", "epic"):
        if stem.startswith(k + "-"):
            return k, stem[len(k) + 1:]
    return "unknown", stem


def header(lines: list[str]) -> dict[str, str]:
    out, start = {}, 0
    if lines and lines[0].startswith("# "):
        start = 1
    while start < len(lines) and not lines[start].strip():
        start += 1  # blank lines under the title
    for line in lines[start:]:
        if not line.strip() or line.startswith("##"):
            break
        m = KEY_LINE.match(line.strip())
        if not m:
            break
        out.setdefault(m.group(1).strip().lower().replace(" ", "_"), m.group(2).strip())
    return out


def parse_datetime(text: str) -> datetime | None:
    m = DATETIME.search(text or "")
    if not m:
        return None
    try:  # the pattern matches 2026-02-30 and 24:00 too
        day = datetime.strptime(m.group(1), "%Y-%m-%d")
        return day.replace(hour=int(m.group(2)), minute=int(m.group(3))) if m.group(2) else day
    except ValueError:
        return None


def has_time(text: str) -> bool:
    m = DATETIME.search(text or "")
    return bool(m and m.group(2))


def watchdog_time(text: str, base: datetime) -> datetime | None:
    """The time a free-form watchdog line names, read against `base` (its updated time)."""
    if has_time(text):
        return parse_datetime(text)
    m = HOURS.search(text)
    if m:
        return base + timedelta(hours=float(m.group(1) or m.group(2)))
    m = CLOCK.search(text)
    if m and int(m.group(1)) < 24 and int(m.group(2)) < 60:
        t = base.replace(hour=int(m.group(1)), minute=int(m.group(2)), second=0, microsecond=0)
        return t + timedelta(days=1) if t < base - timedelta(hours=12) else t
    return None


def last(lines: list[str], key: str) -> str | None:
    found = None
    for line in lines:
        m = KEY_LINE.match(line.strip().lstrip("-* ").strip())  # also a bullet line
        if m and m.group(1).strip().lower() == key:
            found = m.group(2).strip()
    return found


def read(path: Path, now: datetime) -> dict:
    kind, scope = kind_of(path.name)
    entry = {"file": str(path), "kind": kind, "scope": scope}
    try:
        text = path.read_bytes().decode("utf-8", "replace")
        mtime = datetime.fromtimestamp(path.stat().st_mtime)
    except OSError as e:
        return {**entry, "verdict": "unknown", "hint": None, "error": str(e)}
    lines = text.splitlines()
    h = header(lines)
    status = h.get("status", "").split()[0].lower() if h.get("status") else ""
    if status in STATUSES:
        entry.update(verdict=STATUSES[status], status=status, session=h.get("session"),
                     updated=h.get("updated"), next_watchdog=h.get("next_watchdog"))
        at = parse_datetime(h.get("next_watchdog", "")) if has_time(h.get("next_watchdog", "")) else None
        entry["overdue"] = bool(STATUSES[status] == "running" and at and at < now)
        return entry
    updated = last(lines, "updated")
    wd_lines = [m.group(1).strip() for m in map(WATCHDOG.match, lines) if m]
    wd = wd_lines[-1] if wd_lines else None
    base = parse_datetime(updated) if has_time(updated) else None
    if base is None:
        day = parse_datetime(updated)
        # A date with no time: the file's last write is the closest time of that line.
        base = mtime if day is None or day.date() == mtime.date() else day
    at = watchdog_time(wd, base) if wd else None
    entry.update(verdict="unknown", phase=last(lines, "phase"), updated=updated, watchdog=wd,
                 watchdog_at=at.strftime("%Y-%m-%d %H:%M") if at else None,
                 hint=None if at is None else ("running" if at >= now else "stale"))
    return entry


def scan(folder: Path, files: list[Path], now: datetime, show_all: bool) -> dict:
    paths = files or sorted(folder.glob("*-state.md"))
    entries = [read(p, now) for p in paths]
    running = [e["file"] for e in entries if e["verdict"] == "running"]
    maybe = [e["file"] for e in entries if e["verdict"] == "unknown" and e.get("hint") == "running"]
    shown = entries if show_all else [e for e in entries if e["file"] in running or e["file"] in maybe]
    return {"now": now.strftime("%Y-%m-%d %H:%M"), "running": running, "maybe_running": maybe, "leads": shown}


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--folder", required=True, help="the brief folder; %%VAR%% expands")
    ap.add_argument("--all", action="store_true", help="list every state file, not only the running ones")
    ap.add_argument("--now", help="the time to compare with, YYYY-MM-DD HH:MM (default: now, local)")
    ap.add_argument("files", nargs="*", type=Path, help="state files to read (default: all in the folder)")
    a = ap.parse_args(argv)
    folder = Path(os.path.expandvars(a.folder))
    if not a.files and not folder.is_dir():
        print(f"error: no folder {folder}", file=sys.stderr)
        return 1
    if a.now:
        now = parse_datetime(a.now) if DATETIME.fullmatch(a.now.strip()) else None
    else:
        now = datetime.now().replace(second=0, microsecond=0)
    if now is None:
        print(f"error: --now is not YYYY-MM-DD HH:MM: {a.now}", file=sys.stderr)
        return 1
    print(json.dumps(scan(folder, a.files, now, a.all), ensure_ascii=False, indent=1))
    return 0


if __name__ == "__main__":
    sys.exit(main())
