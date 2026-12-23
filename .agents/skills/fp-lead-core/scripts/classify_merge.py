# /// script
# requires-python = ">=3.11"
# ///
"""Classify what a branch changes before the Process Lead merges it.

  uv run classify_merge.py [--repo <checkout>] [--base master] <branch>

Reads `git diff --name-status <base>...<branch>` in `--repo` (default: the current
folder; a worktree works against the main checkout's branches, because they share
one repository). Prints JSON:

- `paths`: each changed path by class: `skill` (a file of `.agents/skills/<name>/`
  outside `scripts/`, and `skills-lock.json`), `script` (a skill's `scripts/`),
  `tools`, `override` (`_bmad/custom/*.toml`), `agents` (`AGENTS.md`), `docs`
  (`_bmad-output/`, `docs/`, other `*.md`), `other`. Each entry is
  `{"status", "path"}`, plus `"from"` for a rename or copy.
- `lead_read`: the changed paths the Leads read themselves, which need a
  `[status] instructions-changed` (fp-lead-core SKILL.md, "Instructions changed"):
  a `fp-*-lead` skill's SKILL.md and references (not fp-process-lead, which
  sends the message), fp-lead-core's SKILL.md,
  references and customize.toml, AGENTS.md, `_bmad/custom/languages.toml`,
  `_bmad/custom/fp-lead-core.toml`. `lead_customization` is true when one of the
  two toml files is among them (the Leads run their customization step again).
- `toml`: per toml file (`_bmad/custom/fp-lead-core.toml`,
  `.agents/skills/fp-lead-core/customize.toml`) that changed, the parsed values
  that differ between the merge base and the branch, as `{key: [old, new]}` (a
  missing value is null): `switches` (each `[workflow]` key with a true/false value
  at either side, and `doc_only_review`, `max_concurrency`,
  `routing_mode`, `routing_modes`), `routes`
  (`[workflow.routes]`) and `other` (the rest of `[workflow]`). `error` when a side does not parse.
- `needs_user`: true when a switch or a route changed, or a toml did not parse.
- `skills_added`, `skills_removed`: skill folders (`.agents/skills/<name>/` with a
  SKILL.md) at the branch and not at the merge base, and the other way.

Exit 0 on a result (also with `needs_user`); 1 when git fails; 2 on a bad argument.
"""

from __future__ import annotations

import argparse
import json
import re
import subprocess
import sys
import tomllib

SKILLS = ".agents/skills/"
TOMLS = ("_bmad/custom/fp-lead-core.toml", ".agents/skills/fp-lead-core/customize.toml")
# Not true/false, but switches the user owns (AGENTS.md, "Decisions"; max_concurrency, removed 2026-12-02).
USER_KEYS = {"doc_only_review", "max_concurrency", "routing_mode", "routing_mode_until", "routing_modes"}
CLASSES = ("skill", "script", "tools", "override", "agents", "docs", "other")
# The Process Lead sends instructions-changed and is not one of its readers.
LEAD_SKILL = re.compile(r"^\.agents/skills/(?!fp-process-lead/)(fp-[a-z-]+-lead|fp-lead-core)/(SKILL\.md|references/.+)$")
LEAD_FILES = {
    "AGENTS.md",
    "_bmad/custom/languages.toml",
    "_bmad/custom/fp-lead-core.toml",
    ".agents/skills/fp-lead-core/customize.toml",
}


class GitError(Exception):
    pass


def git(repo: str, *args: str, check: bool = True) -> subprocess.CompletedProcess:
    p = subprocess.run(["git", "-C", repo, *args], capture_output=True)
    if check and p.returncode != 0:
        raise GitError(f"git {' '.join(args)}: {p.stderr.decode('utf-8', 'replace').strip()}")
    return p


def name_status(repo: str, base: str, branch: str) -> list[dict]:
    out = git(repo, "diff", "--name-status", "-z", "-M", f"{base}...{branch}").stdout.decode("utf-8")
    parts = out.split("\0")
    entries, i = [], 0
    while i < len(parts) and parts[i]:
        status = parts[i]
        if status[0] in "RC":
            entries.append({"status": status[0], "from": parts[i + 1], "path": parts[i + 2]})
            i += 3
        else:
            entries.append({"status": status[0], "path": parts[i + 1]})
            i += 2
    return entries


def classify(path: str) -> str:
    if path.startswith(SKILLS):
        rest = path[len(SKILLS):].split("/")
        return "script" if len(rest) > 2 and rest[1] == "scripts" else "skill"
    if path == "skills-lock.json":
        return "skill"
    if path.startswith("tools/"):
        return "tools"
    if path.startswith("_bmad/custom/") and path.endswith(".toml"):
        return "override"
    if path == "AGENTS.md":
        return "agents"
    if path.startswith(("_bmad-output/", "docs/")) or path.endswith(".md"):
        return "docs"
    return "other"


def lead_reads(path: str) -> bool:
    return path in LEAD_FILES or bool(LEAD_SKILL.match(path))


def toml_at(repo: str, rev: str, path: str) -> dict:
    if git(repo, "cat-file", "-e", f"{rev}:{path}", check=False).returncode != 0:
        return {}  # not in that revision
    return tomllib.loads(git(repo, "show", f"{rev}:{path}").stdout.decode("utf-8"))


def key_changes(old: dict, new: dict, pick) -> dict:
    keys = sorted(k for k in set(old) | set(new) if pick(k, old.get(k), new.get(k)))
    return {k: [old.get(k), new.get(k)] for k in keys if old.get(k) != new.get(k)}


def is_switch(key, a, b) -> bool:
    return key in USER_KEYS or isinstance(a, bool) or isinstance(b, bool)


def toml_changes(repo: str, base: str, head: str, path: str) -> dict:
    try:
        old, new = toml_at(repo, base, path), toml_at(repo, head, path)
    except (tomllib.TOMLDecodeError, UnicodeDecodeError) as e:
        return {"error": str(e)}
    ow, nw = old.get("workflow", {}), new.get("workflow", {})
    return {
        "switches": key_changes(ow, nw, is_switch),
        "routes": key_changes(ow.get("routes", {}), nw.get("routes", {}), lambda k, a, b: True),
        "other": key_changes(ow, nw, lambda k, a, b: k != "routes" and not is_switch(k, a, b)),
    }


def skill_folders(repo: str, rev: str) -> set[str]:
    out = git(repo, "ls-tree", "-r", "--name-only", "-z", rev, "--", SKILLS).stdout.decode("utf-8")
    return {p[len(SKILLS):].split("/")[0] for p in out.split("\0") if p.count("/") == 3 and p.endswith("/SKILL.md")}


def run(repo: str, base: str, branch: str) -> dict:
    merge_base = git(repo, "merge-base", base, branch).stdout.decode().strip()
    entries = name_status(repo, base, branch)
    paths = {c: [] for c in CLASSES}
    for e in entries:
        paths[classify(e["path"])].append(e)
    touched = {e["path"] for e in entries} | {e["from"] for e in entries if "from" in e}
    lead_read = sorted(p for p in touched if lead_reads(p))
    toml = {p: toml_changes(repo, merge_base, branch, p) for p in TOMLS if p in touched}
    needs_user = any(t.get("error") or t.get("switches") or t.get("routes") for t in toml.values())
    old_skills, new_skills = skill_folders(repo, merge_base), skill_folders(repo, branch)
    return {
        "base": base,
        "branch": branch,
        "merge_base": merge_base,
        "paths": paths,
        "lead_read": lead_read,
        "lead_customization": any(p in TOMLS for p in lead_read),
        "toml": toml,
        "needs_user": bool(needs_user),
        "skills_added": sorted(new_skills - old_skills),
        "skills_removed": sorted(old_skills - new_skills),
    }


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--repo", default=".", help="a checkout of the repository (default: current folder)")
    ap.add_argument("--base", default="master", help="the branch to merge into (default: master)")
    ap.add_argument("branch", help="the branch to classify")
    a = ap.parse_args(argv)
    try:
        result = run(a.repo, a.base, a.branch)
    except GitError as e:
        print(f"error: {e}", file=sys.stderr)
        return 1
    print(json.dumps(result, ensure_ascii=False, indent=1))
    return 0


if __name__ == "__main__":
    sys.exit(main())
