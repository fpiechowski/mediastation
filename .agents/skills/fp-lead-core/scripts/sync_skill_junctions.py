# /// script
# requires-python = ">=3.11"
# ///
"""Reconcile `<main checkout>/.claude/skills` with `<main checkout>/.agents/skills`.

  uv run sync_skill_junctions.py [--root <main checkout>] [--apply]

Sessions load skills only through `.claude/skills/<name>`, a junction to
`.agents/skills/<name>`; `.claude/` is git-ignored, so a merge that adds or removes
a skill folder does not add or remove its junction. `--root` defaults to the main
checkout of the repository the current folder is in (the parent of
`git rev-parse --git-common-dir`), so a run from a worktree acts on the main
checkout.

Each entry of either folder gets one state:
- `ok`: a link (junction or symbolic link) to its own `.agents/skills/<name>`;
- `missing`: a skill folder (one with a SKILL.md) with no entry in `.claude/skills` (`--apply` makes a junction);
- `dangling`: a link to `.agents/skills/<name>`, which is gone (`--apply` removes the link);
- `foreign`: a link elsewhere, or a real file or folder (reported, never touched).

Dry run by default. Prints JSON `{"root", "applied", "entries": {state: [names]},
"actions": [...], "errors": [...]}`. Exit 0, also with `foreign` entries; 1 when the
root has no `.agents/skills`, or an action failed.
"""

from __future__ import annotations

import argparse
import json
import os
import stat
import subprocess
import sys
from pathlib import Path


def main_checkout(cwd: Path) -> Path:
    p = subprocess.run(["git", "-C", str(cwd), "rev-parse", "--path-format=absolute", "--git-common-dir"],
                       capture_output=True, text=True)
    if p.returncode != 0:
        raise SystemExit(f"error: not in a git repository: {cwd}")
    return Path(p.stdout.strip()).parent


def is_link(p: Path) -> bool:
    try:
        st = os.lstat(p)
    except FileNotFoundError:
        return False
    tag = getattr(st, "st_reparse_tag", 0)
    return stat.S_ISLNK(st.st_mode) or tag == getattr(stat, "IO_REPARSE_TAG_MOUNT_POINT", -1)


def norm(p: str | Path) -> str:
    s = str(p)
    for prefix in ("\\\\?\\", "\\??\\"):
        if s.startswith(prefix):
            s = s[len(prefix):]
    return os.path.normcase(os.path.normpath(s))


def points_to(link: Path, source: Path, name: str) -> bool:
    """True when the link's target is `<source>/<name>`, written in any form of that path."""
    target = Path(norm(os.readlink(link)))
    if not target.is_absolute():
        target = link.parent / target
    if norm(target.name) != norm(name):
        return False
    try:
        return os.path.samefile(target.parent, source)
    except OSError:
        return False


def make_link(link: Path, target: Path) -> None:
    if os.name == "nt":
        import _winapi
        _winapi.CreateJunction(str(target), str(link))
    else:
        os.symlink(target, link, target_is_directory=True)


def remove_link(link: Path) -> None:
    try:
        os.rmdir(link)  # a junction or a directory symlink; the target stays
    except NotADirectoryError:
        os.unlink(link)


def scan(root: Path) -> dict[str, list[str]]:
    source, links = root / ".agents" / "skills", root / ".claude" / "skills"
    # A skill is a folder with a SKILL.md: a removed skill can leave untracked leftovers (__pycache__).
    skills = {p.name for p in source.iterdir() if (p / "SKILL.md").is_file()}
    present = {p.name for p in links.iterdir()} if links.is_dir() else set()
    states = {s: [] for s in ("ok", "missing", "dangling", "foreign")}
    for name in sorted(skills | present):
        link = links / name
        if name not in present:
            states["missing"].append(name)
        elif not is_link(link):
            states["foreign"].append(name)
        elif not points_to(link, source, name):
            states["foreign"].append(name)
        elif name in skills:
            states["ok"].append(name)
        else:
            states["dangling"].append(name)
    return states


def sync(root: Path, apply: bool) -> dict:
    source, links = root / ".agents" / "skills", root / ".claude" / "skills"
    if not source.is_dir():
        raise SystemExit(f"error: no .agents/skills under {root}")
    states = scan(root)
    actions = [{"create": n} for n in states["missing"]] + [{"remove": n} for n in states["dangling"]]
    errors = []
    if apply and actions:
        try:
            links.mkdir(parents=True, exist_ok=True)
        except OSError as e:
            return {"root": str(root), "applied": apply, "entries": states, "actions": actions,
                    "errors": [{"mkdir": str(links), "error": str(e)}]}
        for a in actions:
            name = a.get("create") or a.get("remove")
            try:
                if "create" in a:
                    make_link(links / name, source / name)
                else:
                    remove_link(links / name)
            except OSError as e:
                errors.append({**a, "error": str(e)})
    return {"root": str(root), "applied": apply, "entries": states, "actions": actions, "errors": errors}


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--root", type=Path, help="the main checkout (default: from git, also in a worktree)")
    ap.add_argument("--apply", action="store_true", help="create missing junctions, remove dangling ones")
    a = ap.parse_args(argv)
    root = Path(os.path.abspath(a.root or main_checkout(Path.cwd())))
    result = sync(root, a.apply)
    print(json.dumps(result, ensure_ascii=False, indent=1))
    return 1 if result["errors"] else 0


if __name__ == "__main__":
    sys.exit(main())
