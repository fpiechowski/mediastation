# /// script
# requires-python = ">=3.11"
# ///
"""Give real numbers to the DW-NEW placeholders a merged ticket branch brought in.

A session in a ticket's worktree never numbers a new deferred-work entry: two worktrees
that read the same file give the same next number (epic-bramka-i-ci, DW-406 twice). It
writes `DW-NEW-<ref>-<k>` instead (`DW-NEW-2.13-1`), in the entry's heading and in every
file that cites it. After the merge, the Lead runs this on master:

  uv run dw_number.py --deferred <deferred-work.md> [--dry-run] <file> ...

The files are the ones the merge changed (`git diff --name-only HEAD^1 HEAD`); the
deferred-work file is always read. Each distinct placeholder gets the next number after
the highest `DW-<n>` in those files, in order of first appearance in the deferred-work
file, then in the other files. Every occurrence in every file is replaced; line endings
and encoding stay as they are. Prints JSON: {"next_free", "numbered": {placeholder: "DW-<n>"},
"changed": [files]}. Exit 0, also when there is nothing to number; 1 on a bad argument.
"""

from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

PLACEHOLDER = re.compile(r"\bDW-NEW-[A-Za-z0-9][A-Za-z0-9.-]*-\d+\b")  # greedy: backlog-14 keeps its -14
NUMBERED = re.compile(r"\bDW-(\d+)\b")


def number(deferred: Path, others: list[Path], dry_run: bool = False) -> dict:
    files = [deferred, *[p for p in others if p.resolve() != deferred.resolve()]]
    texts = {}
    for p in files:
        if p.is_file():
            texts[p] = p.read_bytes().decode("utf-8")
    if deferred not in texts:
        raise SystemExit(f"error: deferred-work file not found: {deferred}")
    highest = max((int(m) for t in texts.values() for m in NUMBERED.findall(t)), default=0)
    order: list[str] = []
    for t in texts.values():  # the deferred-work file first: its headings set the order
        for m in PLACEHOLDER.findall(t):
            if m not in order:
                order.append(m)
    mapping = {ph: f"DW-{highest + i}" for i, ph in enumerate(order, start=1)}
    changed = []
    if mapping:
        # Longest first, so DW-NEW-2.1-1 never eats the head of DW-NEW-2.1-10.
        pattern = re.compile("|".join(re.escape(k) + r"\b" for k in sorted(mapping, key=len, reverse=True)))
        for p, t in texts.items():
            new = pattern.sub(lambda m: mapping[m.group(0)], t)
            if new != t:
                changed.append(str(p))
                if not dry_run:
                    p.write_bytes(new.encode("utf-8"))
    return {"next_free": f"DW-{highest + len(mapping) + 1}", "numbered": mapping, "changed": changed}


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--deferred", required=True, type=Path, help="the initiative's deferred-work.md")
    ap.add_argument("--dry-run", action="store_true", help="print the numbers, write nothing")
    ap.add_argument("files", nargs="*", type=Path, help="the files the merge changed")
    a = ap.parse_args(argv)
    print(json.dumps(number(a.deferred, a.files, a.dry_run), ensure_ascii=False))
    return 0


if __name__ == "__main__":
    sys.exit(main())
