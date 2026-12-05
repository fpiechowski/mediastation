import importlib.util
import json
import os
import subprocess
import sys
import tempfile
import unittest
from contextlib import redirect_stdout
from io import StringIO
from pathlib import Path

SCRIPT = Path(__file__).resolve().parents[1] / "cleanup_worktree.py"
spec = importlib.util.spec_from_file_location("cleanup_worktree", SCRIPT)
cw = importlib.util.module_from_spec(spec)
spec.loader.exec_module(cw)


class CleanupWorktreeTest(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory(prefix="cleanup wt ")  # a path with spaces
        self.addCleanup(self.tmp.cleanup)
        top = Path(self.tmp.name)
        self.repo = top / "proj"
        self.root = top / "proj_worktrees"
        self.repo.mkdir()
        self.root.mkdir()
        self.git("init", "-q", "-b", "master")
        self.git("config", "user.email", "t@example.invalid")
        self.git("config", "user.name", "t")
        self.git("config", "core.autocrlf", "false")
        (self.repo / ".gitignore").write_text("local.toml\n")
        (self.repo / "a.txt").write_text("a\n")
        self.git("add", "-A")
        self.git("commit", "-q", "-m", "base")
        self.wt = self.root / "cool-wolf"
        self.git("worktree", "add", "-q", "-b", "ticket/1-x", str(self.wt))
        self.sleeps = []

    def git(self, *args, cwd=None):
        return subprocess.run(["git", "-C", str(cwd or self.repo), *args], check=True, capture_output=True)

    def run_it(self, worktree=None, branch="ticket/1-x", **kw):
        kw.setdefault("sleep", self.sleeps.append)
        return cw.run(str(self.repo), str(worktree or self.wt), branch, tries=kw.pop("tries", 3), wait=0, **kw)

    def branch_exists(self, name):
        return subprocess.run(["git", "-C", str(self.repo), "rev-parse", "--verify", "--quiet",
                               f"refs/heads/{name}"], capture_output=True).returncode == 0

    def test_merged_clean_worktree_is_removed_with_branch(self):
        (self.wt / "local.toml").write_text("ignored\n")  # git-ignored, like config.user.toml
        r = self.run_it()
        self.assertIsNone(r["refused"])
        self.assertTrue(r["registered"])
        self.assertTrue(r["removed"])
        self.assertFalse(r["leftover"])
        self.assertEqual(r["branch_state"], "deleted")
        self.assertFalse(self.wt.exists())
        self.assertFalse(self.branch_exists("ticket/1-x"))

    def test_second_run_is_idempotent(self):
        self.run_it()
        r = self.run_it()
        self.assertIsNone(r["refused"])
        self.assertFalse(r["registered"])
        self.assertTrue(r["removed"])
        self.assertEqual(r["branch_state"], "absent")

    def test_uncommitted_work_is_refused(self):
        (self.wt / "new.txt").write_text("work\n")
        r = self.run_it()
        self.assertIn("uncommitted", r["refused"])
        self.assertTrue(self.wt.exists())
        self.assertTrue(self.branch_exists("ticket/1-x"))

    def test_other_branch_is_refused(self):
        r = self.run_it(branch="ticket/2-y")
        self.assertIn("not on ticket/2-y", r["refused"])
        self.assertTrue(self.wt.exists())

    def test_path_outside_root_is_refused(self):
        other = Path(self.tmp.name) / "elsewhere"
        other.mkdir()
        r = self.run_it(worktree=other)
        self.assertIn("directly inside the worktrees folder", r["refused"])
        self.assertTrue(other.exists())

    def test_subfolder_of_a_worktree_is_refused(self):
        sub = self.wt / "sub"
        sub.mkdir()
        (sub / "work.txt").write_text("work\n")
        r = self.run_it(worktree=sub)
        self.assertIn("directly inside", r["refused"])
        self.assertTrue((sub / "work.txt").exists())

    def test_main_checkout_and_root_are_refused(self):
        self.assertIn("main checkout", self.run_it(worktree=self.repo)["refused"])
        self.assertIn("directly inside", self.run_it(worktree=self.root)["refused"])
        self.assertIn("main checkout", self.run_it(worktree=self.root / ".." / "proj")["refused"])
        self.assertIn("main checkout", self.run_it(worktree=self.repo.parent)["refused"])
        self.assertTrue((self.repo / "a.txt").exists())

    def test_unmerged_branch_is_kept(self):
        (self.wt / "b.txt").write_text("b\n")
        self.git("add", "b.txt", cwd=self.wt)
        self.git("commit", "-q", "-m", "b", cwd=self.wt)
        r = self.run_it()
        self.assertTrue(r["removed"])
        self.assertEqual(r["branch_state"], "not-merged")
        self.assertTrue(self.branch_exists("ticket/1-x"))

    def test_checked_out_branch_is_kept(self):
        self.assertEqual(cw.GIT_ENV["LC_ALL"], "C")  # git messages in English whatever the user's language
        self.assertEqual(cw.delete_branch(str(self.repo), "master")[1], "checked-out")
        self.assertTrue(self.branch_exists("master"))

    def test_locked_folder_is_a_leftover_after_retries(self):
        def stuck(folder):
            raise PermissionError(13, "Permission denied", str(folder))

        self.git("worktree", "remove", "--force", str(self.wt))
        self.wt.mkdir()  # the empty folder that stays, as on ALDER
        r = self.run_it(remover=stuck, tries=3)
        self.assertIsNone(r["refused"])
        self.assertFalse(r["registered"])
        self.assertTrue(r["leftover"])
        self.assertFalse(r["removed"])
        self.assertEqual(r["attempts"], 3)
        self.assertEqual(len(self.sleeps), 2)  # first try at once, then a wait before each retry
        self.assertEqual(r["branch_state"], "deleted")

    def test_leftover_goes_on_a_later_run(self):
        self.git("worktree", "remove", "--force", str(self.wt))
        self.wt.mkdir()
        r = self.run_it()
        self.assertTrue(r["removed"])
        self.assertEqual(r["attempts"], 1)

    def test_folder_of_another_repository_is_refused(self):
        other = self.root / "foreign"
        subprocess.run(["git", "init", "-q", str(other)], check=True, capture_output=True)
        r = self.run_it(worktree=other, branch="nothing")
        self.assertIn("another repository", r["refused"])
        self.assertTrue(other.exists())

    @unittest.skipUnless(os.name == "nt", "Windows keeps a folder that a process has as its working folder")
    def test_working_folder_of_a_process_is_a_leftover_then_removed(self):
        holder = subprocess.Popen([sys.executable, "-c", "import time; time.sleep(30)"], cwd=str(self.wt))
        try:
            r = self.run_it(tries=2)
            self.assertIsNone(r["refused"])
            self.assertTrue(r["leftover"])
            self.assertTrue(r["notes"])
        finally:
            holder.kill()
            holder.wait()
        r = self.run_it()
        self.assertTrue(r["removed"])
        self.assertFalse(r["leftover"])

    def test_cli_prints_json_and_exit_codes(self):
        out = StringIO()
        with redirect_stdout(out):
            code = cw.main(["--repo", str(self.repo), "--wait", "0", "--worktree", str(self.wt),
                            "--branch", "ticket/1-x"])
        self.assertEqual(code, 0)
        self.assertTrue(json.loads(out.getvalue())["removed"])
        out = StringIO()
        with redirect_stdout(out):
            code = cw.main(["--repo", str(self.repo), "--worktree", str(self.repo), "--branch", "master"])
        self.assertEqual(code, 2)
        self.assertTrue(json.loads(out.getvalue())["refused"])


if __name__ == "__main__":
    unittest.main()
