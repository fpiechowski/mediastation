import importlib.util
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


if __name__ == "__main__":
    unittest.main()
