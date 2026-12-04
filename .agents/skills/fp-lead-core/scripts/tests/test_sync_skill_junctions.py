import importlib.util
import os
import subprocess
import tempfile
import unittest
from pathlib import Path

SCRIPT = Path(__file__).resolve().parents[1] / "sync_skill_junctions.py"
spec = importlib.util.spec_from_file_location("sync_skill_junctions", SCRIPT)
sj = importlib.util.module_from_spec(spec)
spec.loader.exec_module(sj)


class SyncSkillJunctionsTest(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory(prefix="skill junctions ")  # a path with spaces
        self.addCleanup(self.tmp.cleanup)
        self.root = Path(self.tmp.name) / "main checkout"
        self.source = self.root / ".agents" / "skills"
        self.links = self.root / ".claude" / "skills"
        for name in ("kept", "new-skill"):
            (self.source / name).mkdir(parents=True)
            (self.source / name / "SKILL.md").write_text(name)
        self.links.mkdir(parents=True)
        sj.make_link(self.links / "kept", self.source / "kept")
        # A removed skill: its link points into .agents/skills, the folder is gone.
        (self.source / "gone").mkdir()
        sj.make_link(self.links / "gone", self.source / "gone")
        (self.source / "gone").rmdir()
        # A link elsewhere and a real folder: never touched.
        self.elsewhere = Path(self.tmp.name) / "elsewhere"
        self.elsewhere.mkdir()
        sj.make_link(self.links / "other", self.elsewhere)
        (self.links / "real-folder").mkdir()

    def test_dry_run_reports_and_changes_nothing(self):
        out = sj.sync(self.root, apply=False)
        self.assertEqual(out["entries"], {"ok": ["kept"], "missing": ["new-skill"], "dangling": ["gone"],
                                          "foreign": ["other", "real-folder"]})
        self.assertEqual(out["actions"], [{"create": "new-skill"}, {"remove": "gone"}])
        self.assertFalse(os.path.lexists(self.links / "new-skill"))
        self.assertTrue(os.path.lexists(self.links / "gone"))

    def test_apply_creates_and_removes_then_is_clean(self):
        out = sj.sync(self.root, apply=True)
        self.assertEqual(out["errors"], [])
        self.assertTrue(sj.is_link(self.links / "new-skill"))
        self.assertEqual((self.links / "new-skill" / "SKILL.md").read_text(), "new-skill")
        self.assertFalse(os.path.lexists(self.links / "gone"))
        self.assertTrue(sj.is_link(self.links / "other"))
        self.assertTrue((self.links / "real-folder").is_dir())
        self.assertTrue(self.elsewhere.is_dir())
        again = sj.sync(self.root, apply=False)
        self.assertEqual(again["actions"], [])
        self.assertEqual(again["entries"]["ok"], ["kept", "new-skill"])

    def test_removed_skill_with_leftovers_is_dangling(self):
        (self.source / "gone" / "scripts" / "__pycache__").mkdir(parents=True)
        out = sj.sync(self.root, apply=True)
        self.assertIn("gone", out["entries"]["dangling"])
        self.assertFalse(os.path.lexists(self.links / "gone"))

    def test_no_claude_folder_yet(self):
        for p in self.links.iterdir():
            sj.remove_link(p) if sj.is_link(p) else p.rmdir()
        self.links.rmdir()
        out = sj.sync(self.root, apply=True)
        self.assertEqual(out["entries"]["missing"], ["kept", "new-skill"])
        self.assertEqual(sorted(p.name for p in self.links.iterdir()), ["kept", "new-skill"])

    def test_no_agents_skills_is_an_error(self):
        with self.assertRaises(SystemExit):
            sj.sync(Path(self.tmp.name) / "elsewhere", apply=False)

    def test_root_defaults_to_the_main_checkout_from_a_worktree(self):
        subprocess.run(["git", "init", "-q", "-b", "master", str(self.root)], check=True)
        subprocess.run(["git", "-C", str(self.root), "-c", "user.email=t@example.invalid", "-c", "user.name=t",
                        "commit", "-q", "--allow-empty", "-m", "base"], check=True)
        wt = Path(self.tmp.name) / "a worktree"
        subprocess.run(["git", "-C", str(self.root), "worktree", "add", "-q", "-b", "wt", str(wt)], check=True)
        self.assertTrue(os.path.samefile(sj.main_checkout(wt), self.root))


if __name__ == "__main__":
    unittest.main()
