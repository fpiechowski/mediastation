# /// script
# requires-python = ">=3.11"
# ///
"""Build USER-ACTIONS.md, the one view of all matters that wait for the user.

  uv run user_actions.py [--state-folder <workflow.state_folder>]

Reads every `*-state.md` in the state folder and writes the view in the root of the main
checkout. Both are found from the repository that holds this script, also in a worktree. The
view is git-ignored. Do not edit it: the next run writes it again.

A Lead keeps its matters in one section of its own state file. The section ends at the next
`# ` or `## ` heading:

  ## Sprawy do użytkownika

  ### <id>: <title>

  - Co zrobić: <text>
  - Dlaczego: <text>
  - Od kiedy: YYYY-MM-DD
  - Co blokuje: <text>

`<id>` holds a-z, 0-9, `.` and `-`. It is stable and used once in the folder. A line that
starts with two or more spaces continues the field above it (a list of steps, for example).

The view has the oldest matter first. Each is a `## <title>` section with the lines `- Id:` and
`- Właściciel:` (the owner, from the file name: `program`, `epic-<slug>`, `ticket-<ref>`), then
the fields above.

A matter with a wrong form still goes into the view, with what can be read, so that one bad
entry hides nothing. Prints JSON, UTF-8: `view` (the path), `matters` (`id`, `title`, `owner`,
`file`, `todo`, `why`, `since`, `blocks`; "" for a missing one) and `problems` (`file`,
`problem`): the owner of that file repairs it. Exit 0, also with problems; 1 with
`error: ...` on stderr when the view was not written.

Safe side by side: a run takes an operating-system lock, reads all files, then replaces the
view in one step. So the last of several runs has read all of them. The system releases the
lock when its process ends; its file `.user-actions.lock` stays in the state folder.
"""

from __future__ import annotations

import argparse
import contextlib
import datetime
import importlib.util
import json
import os
import re
import sys
import time
from pathlib import Path

VIEW_NAME = "USER-ACTIONS.md"
LOCK_NAME = ".user-actions.lock"
LOCK_TIMEOUT = 30.0
REPLACE_TIMEOUT = 5.0  # an editor or a virus scanner can hold the view for a moment
SECTION = "## sprawy do użytkownika"
LABELS = {"todo": "Co zrobić", "why": "Dlaczego", "since": "Od kiedy", "blocks": "Co blokuje"}
KEYS = {label.lower(): key for key, label in LABELS.items()}
FIELD = re.compile(r"[-*] (" + "|".join(LABELS.values()) + r"):(.*)", re.IGNORECASE)
HEADING = re.compile(r"([a-z0-9]+(?:[.-][a-z0-9]+)*): *(\S.*)")
INTRO = """# Sprawy do Ciebie

Te sprawy czekają na Ciebie. Właściciel to Lead, który zapisał sprawę i usuwa ją, gdy jest załatwiona.
Nie zmieniaj tego pliku. Tworzy go skrypt `user_actions.py` (skill `fp-lead-core`) z plików stanu Leadów.
"""
EMPTY = "Żadna sprawa nie czeka na Ciebie."


def lead_state():
    spec = importlib.util.spec_from_file_location("lead_state", Path(__file__).with_name("lead_state.py"))
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


def owner_of(kind: str, scope: str) -> str:
    if kind == "ticket":
        return f"ticket-{scope}"
    if kind in ("epic", "initiative") and not scope.startswith(kind + "-"):
        return f"{kind}-{scope}"
    return scope  # epic-epic-osk-state.md, as the Leads write it, is epic-osk


def parse(text: str) -> tuple[list[dict], list[str]]:
    """The matters in a state file's section, and what is wrong with their form."""
    matters: list[dict] = []
    problems: list[str] = []
    inside, key = False, None
    for line in text.splitlines():
        if line.startswith(("# ", "## ")):
            inside, key = line.strip().lower().rstrip(":") == SECTION, None
            if not inside and line.lower().startswith("## sprawy"):
                problems.append(f"heading is not `## Sprawy do użytkownika`, its text is not in the view: {line}")
        elif not inside or not line.strip():
            continue
        elif line.startswith("### "):
            m = HEADING.fullmatch(line[4:].strip())
            if not m:
                problems.append(f"heading is not `### <id>: <title>`: {line}")
            matters.append({"id": m[1] if m else "", "title": (m[2] if m else line[4:]).strip(),
                            **dict.fromkeys(LABELS, "")})
            key = None
        elif matters and (m := FIELD.fullmatch(line.rstrip())):
            key = KEYS[m[1].lower()]
            if matters[-1][key]:
                problems.append(f"{matters[-1]['id']}: `{LABELS[key]}` is there twice, the last one counts")
            matters[-1][key] = m[2].strip()
        elif key and line.startswith("  "):
            matters[-1][key] = (matters[-1][key] + "\n" + line.rstrip()).strip("\n")
        else:
            problems.append(f"line is not a field, it is not in the view: {line}")
    for x in matters:
        for k, label in LABELS.items():
            if not x[k].strip():
                problems.append(f"{x['id'] or x['title']}: `{label}` is missing")
        try:
            datetime.date.fromisoformat(x["since"] or "2000-01-01")
        except ValueError:
            problems.append(f"{x['id'] or x['title']}: `{LABELS['since']}` is not YYYY-MM-DD: {x['since']}")
    return matters, problems


def collect(folder: Path) -> tuple[list[dict], list[dict]]:
    ls = lead_state()
    matters, problems = [], []
    seen: dict[str, str] = {}
    for p in sorted(folder.glob("*-state.md")):
        try:
            found, wrong = parse(p.read_bytes().decode("utf-8-sig", "replace"))
        except OSError as e:
            found, wrong = [], [f"cannot read: {e}"]
        for x in found:
            if x["id"] and x["id"] in seen:
                wrong.append(f"id {x['id']} is also in {seen[x['id']]}")
            seen.setdefault(x["id"], p.name)
            matters.append({"id": x["id"], "title": x["title"], "owner": owner_of(*ls.kind_of(p.name)),
                            "file": str(p), **{k: x[k] for k in LABELS}})
        problems += [{"file": str(p), "problem": w} for w in wrong]
    return sorted(matters, key=lambda x: x["since"]), problems


def render(matters: list[dict]) -> str:
    out = [INTRO]
    for x in matters:
        lines = [f"## {x['title']}", "", f"- Id: {x['id']}", f"- Właściciel: {x['owner']}"]
        for key, label in LABELS.items():
            if x[key]:
                gap = "\n" if x[key].startswith("  ") else " "  # only steps under the label
                lines.append(f"- {label}:{gap}{x[key]}")
        out.append("\n".join(lines) + "\n")
    return "\n".join(out if matters else [INTRO, EMPTY + "\n"])


def try_lock(fd: int) -> bool:
    try:
        if os.name == "nt":
            import msvcrt
            os.lseek(fd, 0, os.SEEK_SET)
            msvcrt.locking(fd, msvcrt.LK_NBLCK, 1)
        else:
            import fcntl
            fcntl.flock(fd, fcntl.LOCK_EX | fcntl.LOCK_NB)
        return True
    except (PermissionError, BlockingIOError):
        return False


@contextlib.contextmanager
def locked(lock: Path, timeout: float = LOCK_TIMEOUT):
    fd = os.open(lock, os.O_RDWR | os.O_CREAT, 0o644)
    try:
        end = time.monotonic() + timeout
        while not try_lock(fd):
            if time.monotonic() >= end:
                raise SystemExit(f"error: another process held {lock} for {timeout:g} s; run the command again")
            time.sleep(0.05)
        yield
    finally:
        os.close(fd)  # this also releases the lock


def replace(view: Path, text: str) -> None:
    tmp = view.with_name(view.name + ".tmp")  # a fixed name: only the holder of the lock writes it
    tmp.write_bytes(text.encode("utf-8"))
    end = time.monotonic() + REPLACE_TIMEOUT
    while True:
        try:
            os.replace(tmp, view)
            return
        except PermissionError as e:
            if time.monotonic() >= end:
                tmp.unlink(missing_ok=True)
                raise SystemExit(f"error: cannot replace {view}: {e}")
            time.sleep(0.1)


def main(argv: list[str] | None = None) -> int:
    for stream in (sys.stdout, sys.stderr):
        if hasattr(stream, "reconfigure"):
            stream.reconfigure(encoding="utf-8")
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--state-folder", default=".leads",
                    help="the Leads' state folder, relative to the main checkout; %%VAR%% expands (default .leads)")
    a = ap.parse_args(argv)
    ls = lead_state()
    folder = ls.state_folder(a.state_folder)
    view = ls.main_checkout() / VIEW_NAME
    folder.mkdir(parents=True, exist_ok=True)
    with locked(folder / LOCK_NAME):
        matters, problems = collect(folder)
        replace(view, render(matters))
    print(json.dumps({"view": str(view), "matters": matters, "problems": problems}, ensure_ascii=False, indent=1))
    return 0


if __name__ == "__main__":
    sys.exit(main())
