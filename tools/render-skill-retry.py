#!/usr/bin/env python3
# /// script
# requires-python = ">=3.11"
# dependencies = ["jinja2>=3.1"]
# ///
"""Run BMad's `_bmad/scripts/render_skill.py` with a retried publish rename.

In a fresh worktree the first render of a skill halts with `[WinError 5]` at
`os.rename(staging, destination)` in `_publish`: something (the Nimbalyst file
watcher or Defender, unconfirmed) still holds the staging folder it just wrote.
Retrying the rename for a few seconds lets it through (seen in a fresh worktree,
ticket 7.33, UM760, 2026-11-07). `render_skill.py` is upstream and is replaced
on each BMad update, so the retry lives here.

Takes exactly the arguments of `render_skill.py` and prints what it prints:

    uv run --no-cache tools/render-skill-retry.py --project-root <root> --skill <skill dir> [--set ...]
"""

from __future__ import annotations

import os
import sys
import time
from pathlib import Path

ATTEMPTS = 40
DELAY_S = 0.25


def _project_root(argv: list[str]) -> Path:
    for i, arg in enumerate(argv):
        if arg == "--project-root" and i + 1 < len(argv):
            return Path(argv[i + 1])
        if arg.startswith("--project-root="):
            return Path(arg.split("=", 1)[1])
    sys.stdout.write("HALT: --project-root is required\n")
    raise SystemExit(1)


def _retrying(real_rename):
    def rename(src, dst, *args, **kwargs):
        for _ in range(ATTEMPTS - 1):
            try:
                return real_rename(src, dst, *args, **kwargs)
            except PermissionError:
                # A destination that appeared meanwhile is render_skill's own case: let it handle it.
                if os.path.exists(dst):
                    raise
                time.sleep(DELAY_S)
        return real_rename(src, dst, *args, **kwargs)

    return rename


def main() -> int:
    scripts = _project_root(sys.argv[1:]).resolve() / "_bmad" / "scripts"
    if not (scripts / "render_skill.py").is_file():
        sys.stdout.write(f"HALT: no render_skill.py in {scripts}\n")
        return 1
    sys.path.insert(0, str(scripts))
    os.rename = _retrying(os.rename)
    import render_skill  # noqa: E402  (found through the path set above)

    return render_skill.main()


if __name__ == "__main__":
    if sys.platform == "win32":
        reconfigure = getattr(sys.stdout, "reconfigure", None)
        if reconfigure is not None:
            reconfigure(encoding="utf-8")
    sys.exit(main())
