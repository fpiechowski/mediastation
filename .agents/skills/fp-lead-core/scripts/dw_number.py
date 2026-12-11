# /// script
# requires-python = ">=3.11"
# ///
"""Give real numbers to the DW-NEW placeholders a merged ticket branch brought in.

A session in a ticket's worktree never numbers a new deferred-work entry: two worktrees
that read the same file give the same next number (epic-bramka-i-ci, DW-406 twice). It
writes `DW-NEW-<ref>-<k>` instead (`DW-NEW-2.13-1`), in the entry's heading and in every
file that cites it. After the merge, the Lead runs this on master:

  uv run dw_number.py --deferred <deferred-work.md> [--base <rev> | --no-base] [--dry-run]
                     [--commit "<message>"] <file> ...

The files are the ones the merge changed (`git diff --name-only HEAD^1 HEAD`); the
deferred-work file is always read, and a file that does not exist is skipped. Only the
lines the merge brought in are numbered: a line that the same file already held at
`--base` (default `HEAD^1`, master before the merge) is old text, such as "formerly
DW-NEW-retro-1" in an entry numbered earlier, and stays as it is (epic-mapa-pokrycia, 3.29
and 3.30). So a placeholder the branch adds is numbered even when an old line names the
same placeholder; that old line keeps it. `--no-base` (or `--base ""`) takes every line as
new, as before 2026-12-06. A file outside a git repository has no base: all its lines are new.

Each placeholder found in a new line gets the next number after the highest `DW-<n>` in
those files, in order of first appearance in the deferred-work file, then in the other
files; each of its occurrences in a new line is replaced. Line endings and encoding stay as
they are. Prints JSON: {"next_free", "numbered": {placeholder: "DW-<n>"}, "changed": [files]},
plus "kept": [placeholders left in old lines] and "no_base": [files outside git] when not
empty. Exit 0, also when there is nothing to number; 1 on a bad argument or a base that git
cannot read in a repository.

`--commit "<message>"` commits exactly the files in `changed`, by path, in the repository of
the deferred-work file: nothing else, so other staged, modified or untracked files stay as
they are (dd21502e also took an untracked `.template.md`, because its file list came from
`git status` of a folder). No commit when `changed` is empty. The JSON then holds "commit":
the new commit's SHA, or null when there was nothing to commit. When the commit fails, the
files stay numbered, the JSON holds "commit": null and "commit_error", and the exit code is 2.
`--commit` with `--dry-run`, with an empty message, or with a deferred-work file outside git
is a bad argument.
"""

from __future__ import annotations

import argparse
import json
import re
import subprocess
import sys
from collections import Counter
from pathlib import Path

PLACEHOLDER = re.compile(r"\bDW-NEW-[A-Za-z0-9][A-Za-z0-9.-]*-\d+\b")  # greedy: backlog-14 keeps its -14
NUMBERED = re.compile(r"\bDW-(\d+)\b")
NO_REPO = None  # base_text's value for a file outside a git repository


def git(where: Path, *args: str) -> subprocess.CompletedProcess:
    return subprocess.run(["git", "-C", str(where), "-c", "core.quotepath=off", *args], capture_output=True)


def base_text(p: Path, rev: str) -> str | None:
    """The file's text at `rev`: "" when `rev` does not hold it, NO_REPO outside git; exit 1 when git cannot read `rev`."""
    where = p.resolve().parent
    if git(where, "rev-parse", "--is-inside-work-tree").returncode != 0:
        return NO_REPO
    if git(where, "rev-parse", "--verify", "--quiet", f"{rev}^{{commit}}").returncode != 0:
        raise SystemExit(f"error: git cannot read the base {rev!r} at {where}; give --base <rev>, or --no-base")
    # The path as the index spells it (Windows paths are case-blind, `git show` is not).
    listed = git(where, "ls-files", "--full-name", "--", f":(icase){p.name}").stdout.decode("utf-8").splitlines()
    exact = [x for x in listed if x.rsplit("/", 1)[-1] == p.name]
    path = (exact or listed or [None])[0] if len(exact) == 1 or len(listed) == 1 else None
    shown = git(where, "show", f"{rev}:{path}") if path else None
    return shown.stdout.decode("utf-8", errors="replace") if shown is not None and shown.returncode == 0 else ""


def new_lines(text: str, base: str | None) -> list[bool]:
    """Per line of `text` (ends kept): True when the base does not hold it (each base line answers once)."""
    lines = text.splitlines(keepends=True)
    if base is None:
        return [True] * len(lines)
    left = Counter(line.rstrip("\r\n") for line in base.splitlines())
    out = []
    for line in lines:
        key = line.rstrip("\r\n")
        out.append(left[key] <= 0)
        left[key] -= 1
    return out


def number(deferred: Path, others: list[Path], dry_run: bool = False,
           base: dict[Path, str | None] | None = None) -> dict:
    """`base`: each file's text before the merge (None: no base); a line the base holds is not numbered."""
    files = [deferred, *[p for p in others if p.resolve() != deferred.resolve()]]
    texts = {}
    for p in files:
        if p.is_file():
            texts[p] = p.read_bytes().decode("utf-8")
    if deferred not in texts:
        raise SystemExit(f"error: deferred-work file not found: {deferred}")
    base = base or {}
    fresh = {p: new_lines(t, base.get(p)) for p, t in texts.items()}
    highest = max((int(m) for t in texts.values() for m in NUMBERED.findall(t)), default=0)
    order: list[str] = []
    old: list[str] = []
    for p, t in texts.items():  # the deferred-work file first: its headings set the order
        for line, is_new in zip(t.splitlines(keepends=True), fresh[p]):
            for m in PLACEHOLDER.findall(line):
                target = order if is_new else old
                if m not in target:
                    target.append(m)
    mapping = {ph: f"DW-{highest + i}" for i, ph in enumerate(order, start=1)}
    changed = []
    if mapping:
        # Longest first, so DW-NEW-2.1-1 never eats the head of DW-NEW-2.1-10.
        pattern = re.compile("|".join(re.escape(k) + r"\b" for k in sorted(mapping, key=len, reverse=True)))
        for p, t in texts.items():
            lines = t.splitlines(keepends=True)
            new = "".join(pattern.sub(lambda m: mapping[m.group(0)], line) if is_new else line
                          for line, is_new in zip(lines, fresh[p]))
            if new != t:
                changed.append(str(p))
                if not dry_run:
                    p.write_bytes(new.encode("utf-8"))
    out = {"next_free": f"DW-{highest + len(mapping) + 1}", "numbered": mapping, "changed": changed}
    if old:
        out["kept"] = old  # each still stands in an old line
    return out


def commit(deferred: Path, changed: list[str], message: str) -> tuple[str | None, str | None]:
    """Commit only `changed`, by path: (sha, None), or (None, error) when git fails."""
    where = deferred.resolve().parent
    paths = [str(Path(c).resolve()) for c in changed]
    # --only: the commit takes these paths and nothing else the index holds.
    for args in (("add", "--", *paths), ("commit", "--only", "-m", message, "--", *paths)):
        r = git(where, *args)
        if r.returncode != 0:
            text = (r.stderr or r.stdout).decode("utf-8", errors="replace").strip()
            return None, f"git {args[0]} failed: {text}"
    return git(where, "rev-parse", "HEAD").stdout.decode("ascii").strip(), None


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--deferred", required=True, type=Path, help="the initiative's deferred-work.md")
    ap.add_argument("--base", default="HEAD^1", help="the revision before the merge (default HEAD^1)")
    ap.add_argument("--no-base", action="store_true", help="take every line as new (as --base \"\")")
    ap.add_argument("--dry-run", action="store_true", help="print the numbers, write nothing")
    ap.add_argument("--commit", metavar="MESSAGE", help="commit the changed files by path, nothing else")
    ap.add_argument("files", nargs="*", type=Path, help="the files the merge changed")
    a = ap.parse_args(argv)
    if a.commit is not None:
        if a.dry_run:
            raise SystemExit("error: --commit cannot go with --dry-run")
        if not a.commit.strip():
            raise SystemExit("error: --commit needs a message")
        if a.deferred.is_file() and base_text(a.deferred, "HEAD") is NO_REPO:
            raise SystemExit(f"error: --commit needs the deferred-work file in a git repository: {a.deferred}")
    files = [p for p in [a.deferred, *a.files] if p.is_file()]
    base: dict[Path, str | None] = {}
    no_base: list[str] = []
    if a.base and not a.no_base:
        for p in files:
            base[p] = base_text(p, a.base)
            if base[p] is NO_REPO:
                no_base.append(str(p))
    out = number(a.deferred, a.files, a.dry_run, base)
    if no_base:
        out["no_base"] = no_base
    code = 0
    if a.commit is not None:
        out["commit"] = None
        if out["changed"]:
            out["commit"], error = commit(a.deferred, out["changed"], a.commit)
            if error:
                out["commit_error"] = error
                code = 2
    print(json.dumps(out, ensure_ascii=False))
    return code


if __name__ == "__main__":
    sys.exit(main())
