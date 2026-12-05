# /// script
# requires-python = ">=3.11"
# ///
"""Remove a merged worktree and its branch; a folder that stays is a leftover, not a failure.

  uv run cleanup_worktree.py [--repo <checkout>] [--root <worktrees folder>]
                             [--tries 3] [--wait 5] --worktree <path> --branch <branch>

Steps, in `--repo` (default: the current folder; any checkout of the repository):

1. Safety. Refuses (exit 2, nothing changed) when the path is not a folder
   directly inside the worktrees folder (default: `<main checkout>_worktrees`,
   beside the main checkout, as Nimbalyst makes it) or is the main checkout; when
   a registered worktree there is on another branch or holds uncommitted work
   (`git status --porcelain` not empty, untracked files included, ignored files
   not); when an unregistered folder is inside a registered worktree, or holds a
   `.git` that points to a git dir that exists (a worktree of another repository).
2. `git worktree remove <path>`, which checks the tree again itself; `--force`
   only when that fails on a clean tree; then `git worktree prune`. A locked
   folder makes git fail after it has unregistered the worktree: the script goes on.
3. While the folder exists: wait `--wait` seconds and remove it again, up to
   `--tries` times in all. An idle session whose working folder is there holds a
   handle that Windows releases later.
4. `git branch -d <branch>`: never `-D`, so a branch with unmerged commits stays.

Prints JSON: `worktree`, `branch`, `registered` (before the run), `removed` (the
folder is gone), `leftover` (the folder stays: write it into the state file and run
the script again later), `branch_deleted`, `branch_state` (`deleted`, `absent`,
`not-merged`, `checked-out`, `error`), `attempts`, `refused` (null or the reason),
`notes`.

Exit 0 on a result, a leftover too; 1 when git cannot run; 2 on a refusal or a bad
argument. Run it again on the same path and branch at any time: it is idempotent.
"""

from __future__ import annotations

import argparse
import json
import os
import shutil
import stat
import subprocess
import sys
import time
from pathlib import Path


class GitError(Exception):
    pass


GIT_ENV = {**os.environ, "LC_ALL": "C", "LANGUAGE": "C"}  # English messages: branch_state reads them


def git(repo: str, *args: str, check: bool = True) -> subprocess.CompletedProcess:
    try:
        p = subprocess.run(["git", "-C", repo, *args], capture_output=True, env=GIT_ENV)
    except OSError as e:
        raise GitError(f"git {' '.join(args)}: {e}") from e
    if check and p.returncode != 0:
        raise GitError(f"git {' '.join(args)}: {err(p)}")
    return p


def err(p: subprocess.CompletedProcess) -> str:
    return p.stderr.decode("utf-8", "replace").strip()


def norm(path: str | Path) -> str:
    return os.path.normcase(os.path.realpath(str(path)))


def inside(child: str, parent: str) -> bool:
    """True when `child` is strictly below `parent` (both normalized)."""
    return child != parent and child.startswith(parent.rstrip(os.sep) + os.sep)


def worktrees(repo: str) -> list[dict]:
    """`git worktree list --porcelain` as dicts; the first is the main checkout."""
    out = git(repo, "worktree", "list", "--porcelain", "-z").stdout.decode("utf-8")
    items, cur = [], {}
    for field in out.split("\0"):
        if not field:
            if cur:
                items.append(cur)
                cur = {}
            continue
        key, _, value = field.partition(" ")
        cur[key] = value or True
    if cur:
        items.append(cur)
    return items


def foreign_git(folder: Path) -> str | None:
    """The git dir an unregistered folder's `.git` points to, when that dir exists."""
    dotgit = folder / ".git"
    if dotgit.is_dir():
        return str(dotgit)
    if dotgit.is_file():
        line = dotgit.read_text("utf-8", "replace").strip()
        if line.startswith("gitdir:"):
            target = Path(line[len("gitdir:"):].strip())
            if not target.is_absolute():
                target = folder / target
            if target.exists():
                return str(target)
    return None


def _clear_readonly(func, path, exc):
    if func not in (os.unlink, os.remove, os.rmdir):
        raise exc[1] if isinstance(exc, tuple) else exc
    os.chmod(path, stat.S_IWRITE)
    func(path)


def remove_tree(folder: Path) -> None:
    """Like `Remove-Item -Recurse -Force`: read-only files are removed too."""
    if sys.version_info >= (3, 12):
        shutil.rmtree(folder, onexc=_clear_readonly)
    else:
        shutil.rmtree(folder, onerror=_clear_readonly)


def delete_branch(repo: str, branch: str) -> tuple[bool, str, str | None]:
    if git(repo, "rev-parse", "--verify", "--quiet", f"refs/heads/{branch}", check=False).returncode != 0:
        return False, "absent", None
    p = git(repo, "branch", "-d", branch, check=False)
    if p.returncode == 0:
        return True, "deleted", None
    text = err(p)
    if "not fully merged" in text:
        return False, "not-merged", text
    if "checked out" in text or "used by worktree" in text:
        return False, "checked-out", text
    return False, "error", text


def run(repo: str, worktree: str, branch: str, root: str | None = None, tries: int = 3, wait: float = 5.0,
        remover=remove_tree, sleep=time.sleep) -> dict:
    result = {
        "worktree": worktree,
        "branch": branch,
        "registered": False,
        "removed": False,
        "leftover": False,
        "branch_deleted": False,
        "branch_state": None,
        "attempts": 0,
        "refused": None,
        "notes": [],
    }
    items = worktrees(repo)
    main = norm(items[0]["worktree"])
    base = norm(root) if root else norm(Path(main).parent / (Path(main).name + "_worktrees"))
    target = norm(worktree)
    folder = Path(target)

    def refuse(reason: str) -> dict:
        result["refused"] = reason
        return result

    if target == main or inside(main, target):
        return refuse(f"the path is the main checkout or holds it: {items[0]['worktree']}")
    if norm(folder.parent) != base:
        return refuse(f"the path is not a folder directly inside the worktrees folder {base}")

    entry = next((w for w in items[1:] if norm(w["worktree"]) == target), None)
    result["registered"] = entry is not None
    if entry is None:
        holder = next((w["worktree"] for w in items[1:] if inside(target, norm(w["worktree"]))), None)
        if holder:
            return refuse(f"the path is inside the registered worktree {holder}")

    def registered() -> bool:
        return any(norm(w["worktree"]) == target for w in worktrees(repo)[1:])

    def dirty() -> str | None:
        status = git(target, "status", "--porcelain", check=False)
        if status.returncode != 0:
            return f"git status failed in the worktree: {err(status)}"
        return "the worktree holds uncommitted work" if status.stdout.strip() else None

    if entry is not None:
        head = entry.get("branch")
        if head != f"refs/heads/{branch}":
            return refuse(f"the worktree is on {head or 'a detached HEAD'}, not on {branch}")
        if folder.exists() and (reason := dirty()):
            return refuse(reason)
        # Without --force git checks the tree again itself, so work written since our check is kept.
        p = git(repo, "worktree", "remove", target, check=False)
        if p.returncode != 0:
            result["notes"].append(f"git worktree remove: {err(p)}")
            if registered() and folder.exists() and (reason := dirty()):
                return refuse(reason)
            if registered():
                p = git(repo, "worktree", "remove", "--force", target, check=False)
                if p.returncode != 0:
                    result["notes"].append(f"git worktree remove --force: {err(p)}")
        git(repo, "worktree", "prune", check=False)
        if registered():
            return refuse("git still lists the worktree after remove and prune")
    elif folder.exists():
        other = foreign_git(folder)
        if other:
            return refuse(f"the folder is a worktree of another repository: {other}")

    # A registered worktree had its first removal from git, so wait before each attempt;
    # an unregistered leftover is tried at once, then after each wait.
    while folder.exists() and result["attempts"] < tries:
        if result["attempts"] or entry is not None:
            sleep(wait)
        result["attempts"] += 1
        try:
            remover(folder)
        except OSError as e:
            result["notes"].append(f"attempt {result['attempts']}: {e}")
    result["removed"] = not folder.exists()
    result["leftover"] = folder.exists()

    result["branch_deleted"], result["branch_state"], note = delete_branch(repo, branch)
    if note:
        result["notes"].append(f"git branch -d: {note}")
    return result


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--repo", default=".", help="a checkout of the repository (default: current folder)")
    ap.add_argument("--root", help="the worktrees folder (default: <main checkout>_worktrees)")
    ap.add_argument("--worktree", required=True, help="the worktree folder to remove")
    ap.add_argument("--branch", required=True, help="the branch to delete with git branch -d")
    ap.add_argument("--tries", type=int, default=3, help="folder removals in all (default: 3)")
    ap.add_argument("--wait", type=float, default=5.0, help="seconds between removals (default: 5)")
    a = ap.parse_args(argv)
    if a.tries < 1 or a.wait < 0:
        ap.error("--tries must be 1 or more and --wait 0 or more")
    try:
        result = run(a.repo, a.worktree, a.branch, a.root, a.tries, a.wait)
    except GitError as e:
        print(f"error: {e}", file=sys.stderr)
        return 1
    print(json.dumps(result, ensure_ascii=False, indent=1))
    return 2 if result["refused"] else 0


if __name__ == "__main__":
    sys.exit(main())
