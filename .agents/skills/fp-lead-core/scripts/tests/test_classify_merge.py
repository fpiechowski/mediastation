import importlib.util
import subprocess
import tempfile
import unittest
from pathlib import Path

SCRIPT = Path(__file__).resolve().parents[1] / "classify_merge.py"
spec = importlib.util.spec_from_file_location("classify_merge", SCRIPT)
cm = importlib.util.module_from_spec(spec)
spec.loader.exec_module(cm)

OVERRIDE = """[workflow]
live_run = false
verification_stage = false
doc_only_review = "quick"
[workflow.routes]
epic-lead = { model = "claude-code:sonnet", effort = "low" }
"""


class ClassifyMergeTest(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory(prefix="classify merge ")  # a path with spaces
        self.addCleanup(self.tmp.cleanup)
        self.repo = Path(self.tmp.name) / "main checkout"
        self.repo.mkdir()
        self.git("init", "-q", "-b", "master")
        self.git("config", "user.email", "t@example.invalid")
        self.git("config", "user.name", "t")
        self.git("config", "core.autocrlf", "false")
        self.write("_bmad/custom/fp-lead-core.toml", OVERRIDE)
        self.write(".agents/skills/fp-epic-lead/SKILL.md", "epic\n")
        self.write(".agents/skills/old-skill/SKILL.md", "old\n")
        self.write("AGENTS.md", "rules\n")
        self.commit("base")
        self.git("checkout", "-q", "-b", "doc/x")

    def git(self, *args):
        return subprocess.run(["git", "-C", str(self.repo), *args], check=True, capture_output=True)

    def write(self, rel, text):
        p = self.repo / rel
        p.parent.mkdir(parents=True, exist_ok=True)
        p.write_bytes(text.encode("utf-8"))

    def commit(self, msg):
        self.git("add", "-A")
        self.git("commit", "-q", "-m", msg)

    def run_it(self):
        return cm.run(str(self.repo), "master", "doc/x")

    def test_paths_by_class_and_lead_read(self):
        self.write(".agents/skills/fp-epic-lead/SKILL.md", "epic v2\n")
        self.write(".agents/skills/fp-epic-lead/references/merge.md", "ref\n")
        self.write(".agents/skills/fp-lead-core/scripts/new tool.py", "x = 1\n")
        self.write(".agents/skills/fp-acceptance/SKILL.md", "acc\n")
        self.write("tools/check.ps1", "#\n")
        self.write("AGENTS.md", "rules v2\n")
        self.write("_bmad-output/backlog/1.md", "t\n")
        self.write("web/package.json", "{}\n")
        self.commit("change")
        out = self.run_it()
        names = {c: [e["path"] for e in out["paths"][c]] for c in out["paths"]}
        self.assertEqual(names["script"], [".agents/skills/fp-lead-core/scripts/new tool.py"])
        self.assertIn(".agents/skills/fp-acceptance/SKILL.md", names["skill"])
        self.assertEqual(names["tools"], ["tools/check.ps1"])
        self.assertEqual(names["agents"], ["AGENTS.md"])
        self.assertEqual(names["docs"], ["_bmad-output/backlog/1.md"])
        self.assertEqual(names["other"], ["web/package.json"])
        self.assertEqual(out["lead_read"], [
            ".agents/skills/fp-epic-lead/SKILL.md",
            ".agents/skills/fp-epic-lead/references/merge.md",
            "AGENTS.md",
        ])
        self.assertFalse(out["needs_user"])
        self.assertEqual(out["skills_added"], ["fp-acceptance"])

    def test_switch_change_needs_user(self):
        self.write("_bmad/custom/fp-lead-core.toml", OVERRIDE.replace("live_run = false", "live_run = true"))
        self.commit("switch")
        out = self.run_it()
        t = out["toml"]["_bmad/custom/fp-lead-core.toml"]
        self.assertEqual(t["switches"], {"live_run": [False, True]})
        self.assertEqual(t["routes"], {})
        self.assertTrue(out["needs_user"])
        self.assertTrue(out["lead_customization"])

    def test_switch_replaced_needs_user(self):
        # A key removed and another added (ticket 6.18: live_checks went, live_run came): both are switches.
        self.write("_bmad/custom/fp-lead-core.toml", OVERRIDE.replace("live_run = false", "old_switch = false"))
        self.commit("old")
        self.git("checkout", "-q", "master")
        self.git("merge", "-q", "--ff-only", "doc/x")
        self.git("checkout", "-q", "doc/x")
        self.write("_bmad/custom/fp-lead-core.toml", OVERRIDE)
        self.commit("replace")
        out = self.run_it()
        t = out["toml"]["_bmad/custom/fp-lead-core.toml"]
        self.assertEqual(t["switches"], {"live_run": [None, False], "old_switch": [False, None]})
        self.assertTrue(out["needs_user"])

    def test_route_added_or_changed_needs_user_but_comment_does_not(self):
        self.write("_bmad/custom/fp-lead-core.toml",
                   "# a comment\n" + OVERRIDE.replace('effort = "low"', 'effort = "high"')
                   + 'bmad = { model = "claude-code:haiku", effort = "low" }\n')
        self.commit("route")
        t = self.run_it()["toml"]["_bmad/custom/fp-lead-core.toml"]
        self.assertEqual(set(t["routes"]), {"epic-lead", "bmad"})
        self.assertIsNone(t["routes"]["bmad"][0])

    def test_non_switch_value_and_comment_need_no_user(self):
        self.write("_bmad/custom/fp-lead-core.toml",
                   "# why\n" + OVERRIDE.replace("[workflow]\n", "[workflow]\nbriefs_folder = 'x'\n"))
        self.commit("text")
        out = self.run_it()
        self.assertEqual(out["toml"]["_bmad/custom/fp-lead-core.toml"],
                         {"switches": {}, "routes": {}, "other": {"briefs_folder": [None, "x"]}})
        self.assertFalse(out["needs_user"])

    def test_doc_only_review_is_a_switch(self):
        self.write("_bmad/custom/fp-lead-core.toml", OVERRIDE.replace('"quick"', '""'))
        self.commit("doc only")
        out = self.run_it()
        self.assertEqual(out["toml"]["_bmad/custom/fp-lead-core.toml"]["switches"], {"doc_only_review": ["quick", ""]})
        self.assertTrue(out["needs_user"])

    def test_process_lead_files_need_no_instructions_changed(self):
        self.write(".agents/skills/fp-process-lead/SKILL.md", "process\n")
        self.commit("process")
        self.assertEqual(self.run_it()["lead_read"], [])

    def test_max_concurrency_is_the_users(self):
        self.write("_bmad/custom/fp-lead-core.toml", OVERRIDE.replace("[workflow]\n", "[workflow]\nmax_concurrency = 3\n"))
        self.commit("concurrency")
        out = self.run_it()
        self.assertEqual(out["toml"]["_bmad/custom/fp-lead-core.toml"]["switches"], {"max_concurrency": [None, 3]})
        self.assertTrue(out["needs_user"])

    def test_new_switch_in_shipped_customize_is_flagged(self):
        self.write(".agents/skills/fp-lead-core/customize.toml", "[workflow]\nnew_switch = true\n")
        self.commit("new file")
        out = self.run_it()
        t = out["toml"][".agents/skills/fp-lead-core/customize.toml"]
        self.assertEqual(t["switches"], {"new_switch": [None, True]})
        self.assertTrue(out["needs_user"])

    def test_bad_toml_needs_user(self):
        self.write("_bmad/custom/fp-lead-core.toml", "[workflow\n")
        self.commit("broken")
        out = self.run_it()
        self.assertIn("error", out["toml"]["_bmad/custom/fp-lead-core.toml"])
        self.assertTrue(out["needs_user"])

    def test_removed_skill_and_rename(self):
        self.git("rm", "-q", "-r", ".agents/skills/old-skill")
        self.git("mv", "AGENTS.md", "docs-moved.md")
        self.git("commit", "-q", "-m", "rm")
        out = self.run_it()
        self.assertEqual(out["skills_removed"], ["old-skill"])
        renamed = out["paths"]["docs"][0]
        self.assertEqual((renamed["status"], renamed["from"], renamed["path"]), ("R", "AGENTS.md", "docs-moved.md"))
        self.assertIn("AGENTS.md", out["lead_read"])  # the old name counts too

    def test_master_moving_on_is_not_the_branch_change(self):
        self.write("tools/mine.ps1", "#\n")
        self.commit("branch")
        self.git("checkout", "-q", "master")
        self.write("AGENTS.md", "master moved\n")
        self.commit("master")
        out = self.run_it()
        self.assertEqual([e["path"] for e in out["paths"]["tools"]], ["tools/mine.ps1"])
        self.assertEqual(out["lead_read"], [])

    def test_unknown_branch_exits_1(self):
        self.assertEqual(cm.main(["--repo", str(self.repo), "no-such-branch"]), 1)


if __name__ == "__main__":
    unittest.main()
