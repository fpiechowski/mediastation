import contextlib
import importlib.util
import io
import json
import subprocess
import tempfile
import unittest
from pathlib import Path

SCRIPT = Path(__file__).resolve().parents[1] / "dw_number.py"
spec = importlib.util.spec_from_file_location("dw_number", SCRIPT)
dw = importlib.util.module_from_spec(spec)
spec.loader.exec_module(dw)


class DwNumberTest(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.dir = Path(self.tmp.name)
        self.deferred = self.dir / "deferred-work.md"

    def write(self, name, text):
        p = self.dir / name
        p.write_bytes(text.encode("utf-8"))
        return p

    def test_placeholders_get_the_next_numbers_in_every_file(self):
        self.write("deferred-work.md",
                   "### DW-419: old\n\n### DW-420: older, see DW-405\n\n"
                   "### DW-NEW-2.13-1: first\n\n### DW-NEW-backlog-14-2: second, after DW-NEW-2.13-1\n")
        plan = self.write("plan.md", "Deferred: DW-NEW-backlog-14-2 and DW-NEW-2.13-1.\n")
        out = dw.number(self.deferred, [plan])
        self.assertEqual(out["numbered"], {"DW-NEW-2.13-1": "DW-421", "DW-NEW-backlog-14-2": "DW-422"})
        self.assertEqual(out["next_free"], "DW-423")
        self.assertIn("### DW-421: first", self.deferred.read_text(encoding="utf-8"))
        self.assertIn("### DW-422: second, after DW-421", self.deferred.read_text(encoding="utf-8"))
        self.assertEqual(plan.read_text(encoding="utf-8"), "Deferred: DW-422 and DW-421.\n")

    def test_two_branches_with_the_same_local_index_do_not_collide(self):
        # Two worktrees each wrote their first entry: -1 in both, but the refs differ.
        self.write("deferred-work.md", "### DW-406: x\n\n### DW-NEW-2.2-1: review\n\n### DW-NEW-2.12-1: sofia\n")
        out = dw.number(self.deferred, [])
        self.assertEqual(sorted(out["numbered"].values()), ["DW-407", "DW-408"])

    def test_line_endings_and_polish_text_stay(self):
        self.write("deferred-work.md", "### DW-3: żółw\r\n\r\n### DW-NEW-7.1-1: łódź\r\n")
        dw.number(self.deferred, [])
        self.assertEqual(self.deferred.read_bytes().decode("utf-8"), "### DW-3: żółw\r\n\r\n### DW-4: łódź\r\n")

    def test_nothing_to_number_writes_nothing(self):
        self.write("deferred-work.md", "### DW-12: done\n")
        out = dw.number(self.deferred, [self.dir / "missing.md"])
        self.assertEqual(out, {"next_free": "DW-13", "numbered": {}, "changed": []})

    def test_dry_run_writes_nothing(self):
        self.write("deferred-work.md", "### DW-1: a\n\n### DW-NEW-1.1-1: b\n")
        out = dw.number(self.deferred, [], dry_run=True)
        self.assertEqual(out["numbered"], {"DW-NEW-1.1-1": "DW-2"})
        self.assertIn("DW-NEW-1.1-1", self.deferred.read_text(encoding="utf-8"))

    def test_old_mentions_in_the_base_are_not_numbered(self):
        # epic-mapa-pokrycia 3.29: DW-449 says where it came from; only the branch's own entry is new.
        before = "### DW-449: retro item (formerly DW-NEW-retro-1)\n"
        self.write("deferred-work.md", before + "\n### DW-NEW-3.29-1: new\n")
        plan = self.write("plan.md", "Deferred: DW-NEW-3.29-1.\n")
        out = dw.number(self.deferred, [plan], base={self.deferred: before, plan: ""})
        self.assertEqual(out["numbered"], {"DW-NEW-3.29-1": "DW-450"})
        self.assertEqual(out["kept"], ["DW-NEW-retro-1"])
        text = self.deferred.read_text(encoding="utf-8")
        self.assertIn("(formerly DW-NEW-retro-1)", text)
        self.assertIn("### DW-450: new", text)
        self.assertEqual(plan.read_text(encoding="utf-8"), "Deferred: DW-450.\n")

    def test_a_reused_placeholder_is_numbered_in_new_lines_only(self):
        # A later retro branch starts its <k> at 1 again: the old mention stays, the new entry is numbered.
        before = "### DW-449: x (formerly DW-NEW-retro-1)\r\n"
        self.write("deferred-work.md", before + "\r\n### DW-NEW-retro-1: again\r\n")
        out = dw.number(self.deferred, [], base={self.deferred: before})
        self.assertEqual(out["numbered"], {"DW-NEW-retro-1": "DW-450"})
        self.assertEqual(out["kept"], ["DW-NEW-retro-1"])
        self.assertEqual(self.deferred.read_bytes().decode("utf-8"),
                         before + "\r\n### DW-450: again\r\n")

    def test_a_new_file_that_quotes_an_old_placeholder_keeps_it(self):
        # 4.21 (bac7981): a new plan file quoted DW-NEW-retro-kontrakt-2, numbered as DW-468 earlier;
        # every line of a new file is new, so the old rule made it DW-475, a number with no entry.
        before = ("### DW-468: stary filtr\n\n"
                  "origin: retro (dawniej `DW-NEW-retro-kontrakt-2`)\n")
        self.write("deferred-work.md", before)
        plan = self.write("plan.md", "- filtr DW-409 (DW-NEW-retro-kontrakt-2)\n"
                                     "- wpis istnieje (DW-468, dawniej `DW-NEW-retro-kontrakt-2`).\n")
        out = dw.number(self.deferred, [plan], base={self.deferred: before, plan: ""})
        self.assertEqual(out, {"next_free": "DW-469", "numbered": {}, "changed": [],
                               "kept": ["DW-NEW-retro-kontrakt-2"]})
        self.assertIn("(DW-NEW-retro-kontrakt-2)", plan.read_text(encoding="utf-8"))

    def test_only_a_heading_declares_a_placeholder(self):
        # A placeholder in an entry's body or in another file's heading is a mention, not a declaration.
        self.write("deferred-work.md", "### DW-7: a\n\n### DW-NEW-4.21-1\n\nSee DW-NEW-4.20-1.\n")
        plan = self.write("plan.md", "## DW-NEW-4.19-1: not an entry\n\nDeferred: DW-NEW-4.21-1.\n")
        out = dw.number(self.deferred, [plan], base={self.deferred: "### DW-7: a\n", plan: ""})
        self.assertEqual(out["numbered"], {"DW-NEW-4.21-1": "DW-8"})
        self.assertEqual(out["kept"], ["DW-NEW-4.20-1", "DW-NEW-4.19-1"])
        self.assertEqual(plan.read_text(encoding="utf-8"), "## DW-NEW-4.19-1: not an entry\n\nDeferred: DW-8.\n")

    def test_an_old_placeholder_heading_is_not_declared_by_this_merge(self):
        # Left unnumbered on master before: this merge only cites it, so it stays for its own merge to fix.
        before = "### DW-7: a\n\n### DW-NEW-4.1-1: left over\n"
        self.write("deferred-work.md", before + "\n### DW-NEW-4.2-1: new, after DW-NEW-4.1-1\n")
        out = dw.number(self.deferred, [], base={self.deferred: before})
        self.assertEqual(out["numbered"], {"DW-NEW-4.2-1": "DW-8"})
        self.assertEqual(out["kept"], ["DW-NEW-4.1-1"])

    def test_a_new_citation_with_no_heading_is_reported_undeclared(self):
        # A misspelt heading (l for 1): nothing is numbered, and the Lead sees it apart from old mentions.
        before = "### DW-7: a (formerly DW-NEW-retro-1)\n"
        self.write("deferred-work.md", before + "\n### DW-NEW-4.23-l: typo\n")
        plan = self.write("plan.md", "Deferred: DW-NEW-4.23-1; see DW-NEW-retro-1.\n")
        out = dw.number(self.deferred, [plan], base={self.deferred: before, plan: ""})
        self.assertEqual(out["numbered"], {})
        self.assertEqual(out["kept"], ["DW-NEW-retro-1", "DW-NEW-4.23-1"])
        self.assertEqual(out["undeclared"], ["DW-NEW-4.23-1"])

    def test_a_heading_after_a_bom_or_indent_declares(self):
        self.write("deferred-work.md", "﻿### DW-NEW-1.1-1: a\n\n  ### `DW-NEW-1.1-2`: b\n")
        out = dw.number(self.deferred, [], base={self.deferred: ""})
        self.assertEqual(out["numbered"], {"DW-NEW-1.1-1": "DW-1", "DW-NEW-1.1-2": "DW-2"})
        self.assertNotIn("undeclared", out)

    def test_a_second_deferred_work_file_declares_too(self):
        other = self.dir / "other"
        other.mkdir()
        self.write("deferred-work.md", "### DW-20: a\n\n### DW-NEW-1.1-1: here\n")
        second = self.write("other/deferred-work.md", "### DW-NEW-2.1-1: there, after DW-NEW-1.1-1\n")
        out = dw.number(self.deferred, [second], base={self.deferred: "### DW-20: a\n", second: ""})
        self.assertEqual(out["numbered"], {"DW-NEW-1.1-1": "DW-21", "DW-NEW-2.1-1": "DW-22"})
        self.assertEqual(second.read_text(encoding="utf-8"), "### DW-22: there, after DW-21\n")


class DwNumberGitTest(unittest.TestCase):
    """The command line on a real repository: the base is read from git (HEAD^1 of a merge)."""

    def git(self, *args):
        subprocess.run(["git", "-C", str(self.dir), *args], check=True, capture_output=True)

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.dir = Path(self.tmp.name)
        self.git("init", "-q", "-b", "master")
        self.git("config", "user.email", "t@example.invalid")
        self.git("config", "user.name", "t")
        self.git("config", "core.autocrlf", "false")
        self.deferred = self.dir / "deferred-work.md"
        self.deferred.write_bytes(b"### DW-449: retro item (formerly DW-NEW-retro-1)\n")
        self.git("add", "deferred-work.md")
        self.git("commit", "-q", "-m", "base")
        self.git("checkout", "-q", "-b", "ticket")
        self.deferred.write_bytes(self.deferred.read_bytes() + b"\n### DW-NEW-3.30-1: new\n")
        (self.dir / "plan.md").write_bytes(b"Deferred: DW-NEW-3.30-1.\n")
        self.git("add", "deferred-work.md", "plan.md")
        self.git("commit", "-q", "-m", "ticket")
        self.git("checkout", "-q", "master")
        self.git("merge", "-q", "--no-ff", "-m", "merge", "ticket")

    def run_cli(self, *extra):
        buf = io.StringIO()
        with contextlib.redirect_stdout(buf):
            dw.main(["--deferred", str(self.deferred), *extra, str(self.dir / "plan.md")])
        return json.loads(buf.getvalue())

    def test_default_base_is_the_master_before_the_merge(self):
        out = self.run_cli()
        self.assertEqual(out["numbered"], {"DW-NEW-3.30-1": "DW-450"})
        self.assertEqual(out["kept"], ["DW-NEW-retro-1"])
        self.assertIn(b"(formerly DW-NEW-retro-1)", self.deferred.read_bytes())

    def test_empty_base_numbers_every_placeholder_heading(self):
        # Every line is new, but "(formerly DW-NEW-retro-1)" is not a heading of its own: it stays a mention.
        out = self.run_cli("--base", "", "--dry-run")
        self.assertEqual(out["numbered"], {"DW-NEW-3.30-1": "DW-450"})
        self.assertEqual(out["kept"], ["DW-NEW-retro-1"])

    def test_no_base_flag_numbers_every_placeholder_heading(self):
        out = self.run_cli("--no-base", "--dry-run")
        self.assertEqual(out["numbered"], {"DW-NEW-3.30-1": "DW-450"})

    def test_a_new_plan_quoting_an_old_placeholder_is_not_numbered(self):
        # 4.21 on git: the merge adds a plan file that quotes a placeholder numbered long ago.
        self.git("checkout", "-q", "-b", "t421")
        (self.dir / "plan-421.md").write_bytes(b"Entry exists (DW-449, formerly `DW-NEW-retro-1`).\n")
        self.git("add", "plan-421.md")
        self.git("commit", "-q", "-m", "4.21")
        self.git("checkout", "-q", "master")
        self.git("merge", "-q", "--no-ff", "-m", "merge 4.21", "t421")
        buf = io.StringIO()
        with contextlib.redirect_stdout(buf):
            dw.main(["--deferred", str(self.deferred), "--commit", "chore(dw): 4.21", str(self.dir / "plan-421.md")])
        out = json.loads(buf.getvalue())
        self.assertEqual((out["numbered"], out["changed"], out["commit"]), ({}, [], None))
        # DW-NEW-3.30-1 came with the merge before, which nobody numbered: old text now, kept too.
        self.assertEqual(out["kept"], ["DW-NEW-retro-1", "DW-NEW-3.30-1"])

    def test_unreadable_base_stops(self):
        with self.assertRaises(SystemExit):
            self.run_cli("--base", "no-such-rev", "--dry-run")

    def test_a_deleted_path_is_skipped(self):
        out = self.run_cli("--dry-run", str(self.dir / "gone" / "old.md"))
        self.assertEqual(out["numbered"], {"DW-NEW-3.30-1": "DW-450"})

    def test_a_path_in_other_letter_case_still_finds_its_base(self):
        if not (self.dir / "DEFERRED-WORK.md").exists():
            self.skipTest("case-sensitive file system")
        buf = io.StringIO()
        with contextlib.redirect_stdout(buf):
            dw.main(["--deferred", str(self.dir / "DEFERRED-WORK.md"), "--dry-run"])
        self.assertEqual(json.loads(buf.getvalue())["kept"], ["DW-NEW-retro-1"])

    def out(self, *args):
        return subprocess.run(["git", "-C", str(self.dir), *args], check=True, capture_output=True).stdout.decode()

    def run_commit(self, message, *extra):
        buf = io.StringIO()
        with contextlib.redirect_stdout(buf):
            code = dw.main(["--deferred", str(self.deferred), "--commit", message, *extra, str(self.dir / "plan.md")])
        return code, json.loads(buf.getvalue())

    def test_commit_takes_only_the_changed_files(self):
        # dd21502e: an untracked file next to a changed one went into the DW commit.
        (self.dir / ".template.md").write_bytes(b"untracked\n")
        (self.dir / "staged.md").write_bytes(b"staged\n")
        self.git("add", "staged.md")
        merge = self.out("rev-parse", "HEAD").strip()
        code, out = self.run_commit("chore(dw): number the DW entries of 3.30")
        self.assertEqual(code, 0)
        self.assertEqual(out["commit"], self.out("rev-parse", "HEAD").strip())
        self.assertEqual(self.out("rev-parse", "HEAD^1").strip(), merge)
        self.assertEqual(sorted(self.out("show", "--name-only", "--format=", "HEAD").split()),
                         ["deferred-work.md", "plan.md"])
        self.assertEqual(self.out("log", "-1", "--format=%s"), "chore(dw): number the DW entries of 3.30\n")
        status = self.out("status", "--porcelain").splitlines()
        self.assertIn("?? .template.md", status)
        self.assertIn("A  staged.md", status)
        self.assertNotIn(" M deferred-work.md", status)

    def test_commit_with_nothing_changed_makes_no_commit(self):
        self.run_commit("first")
        head = self.out("rev-parse", "HEAD").strip()
        code, out = self.run_commit("second")
        self.assertEqual((code, out["changed"], out["commit"]), (0, [], None))
        self.assertEqual(self.out("rev-parse", "HEAD").strip(), head)

    def test_a_failed_commit_exits_non_zero_and_says_why(self):
        hook = self.dir / ".git" / "hooks" / "pre-commit"
        hook.write_bytes(b"#!/bin/sh\necho refused >&2\nexit 1\n")
        hook.chmod(0o755)
        self.git("config", "core.hooksPath", str(hook.parent))
        code, out = self.run_commit("chore(dw): x")
        self.assertEqual(code, 2)
        self.assertIsNone(out["commit"])
        self.assertIn("refused", out["commit_error"])
        self.assertEqual(out["numbered"], {"DW-NEW-3.30-1": "DW-450"})

    def test_commit_refuses_dry_run_and_an_empty_message(self):
        with self.assertRaises(SystemExit):
            self.run_commit("x", "--dry-run")
        with self.assertRaises(SystemExit):
            self.run_commit("  ")
        self.assertIn(b"DW-NEW-3.30-1", self.deferred.read_bytes())

    def test_without_commit_nothing_is_committed_and_no_commit_key(self):
        head = self.out("rev-parse", "HEAD").strip()
        out = self.run_cli()
        self.assertNotIn("commit", out)
        self.assertEqual(self.out("rev-parse", "HEAD").strip(), head)


class DwNumberNoRepoTest(unittest.TestCase):
    def test_a_file_outside_git_has_no_base(self):
        with tempfile.TemporaryDirectory() as tmp:
            deferred = Path(tmp) / "deferred-work.md"
            deferred.write_bytes(b"### DW-1: a\n\n### DW-NEW-1.1-1: b\n")
            buf = io.StringIO()
            with contextlib.redirect_stdout(buf):
                dw.main(["--deferred", str(deferred), "--dry-run"])
            out = json.loads(buf.getvalue())
            self.assertEqual(out["numbered"], {"DW-NEW-1.1-1": "DW-2"})
            self.assertEqual(out["no_base"], [str(deferred)])

    def test_commit_outside_git_is_refused_before_any_write(self):
        with tempfile.TemporaryDirectory() as tmp:
            deferred = Path(tmp) / "deferred-work.md"
            deferred.write_bytes(b"### DW-1: a\n\n### DW-NEW-1.1-1: b\n")
            with self.assertRaises(SystemExit):
                dw.main(["--deferred", str(deferred), "--commit", "x"])
            self.assertIn(b"DW-NEW-1.1-1", deferred.read_bytes())


if __name__ == "__main__":
    unittest.main()
