import importlib.util
import os
import tempfile
import unittest
from datetime import datetime
from pathlib import Path

SCRIPT = Path(__file__).resolve().parents[1] / "lead_state.py"
spec = importlib.util.spec_from_file_location("lead_state", SCRIPT)
ls = importlib.util.module_from_spec(spec)
spec.loader.exec_module(ls)

NOW = datetime(2026, 12, 4, 13, 0)


class LeadStateTest(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory(prefix="brief folder ")  # a path with spaces
        self.addCleanup(self.tmp.cleanup)
        self.dir = Path(self.tmp.name)

    def write(self, name, text, mtime=None):
        p = self.dir / name
        p.write_bytes(text.encode("utf-8"))
        if mtime:
            os.utime(p, (mtime.timestamp(), mtime.timestamp()))
        return p

    def lead(self, name):
        return ls.read(self.dir / name, NOW)

    def test_header_running_waiting_done_archived(self):
        self.write("process-state.md", "# Process lead state\nsession: abc\nparent: def\nstatus: running\n"
                   "next_watchdog: 2026-12-04 15:00\nupdated: 2026-12-04 13:00\n\n## Requests\nstatus: done\n")
        self.write("program-state.md", "session: p\nstatus: waiting\nupdated: 2026-12-04\n")
        self.write("epic-epic-a-state.md", "status: done\n")
        self.write("initiative-x-state.md", "status: archived (2026-12-04)\n")
        p = self.lead("process-state.md")
        self.assertEqual((p["verdict"], p["status"], p["session"], p["overdue"]), ("running", "running", "abc", False))
        self.assertEqual(self.lead("program-state.md")["verdict"], "running")
        self.assertEqual(self.lead("epic-epic-a-state.md")["verdict"], "stopped")
        self.assertEqual(self.lead("initiative-x-state.md")["verdict"], "stopped")

    def test_blank_line_under_the_title_keeps_the_header(self):
        self.write("epic-epic-c-state.md", "# Epic lead state\n\nsession: x\nstatus: running\n\nphase: 2\n")
        self.assertEqual(self.lead("epic-epic-c-state.md")["verdict"], "running")

    def test_bad_now_exits_1(self):
        for bad in ("garbage", "2026-13-01 10:00", "x 2026-12-04"):
            self.assertEqual(ls.main(["--folder", str(self.dir), "--now", bad]), 1, bad)

    def test_impossible_dates_in_a_file_do_not_crash(self):
        self.write("process-state.md", "status: running\nnext_watchdog: 2026-12-04 24:00\n")
        self.write("3.3-ticket-state.md", "phase: x\nupdated: 2026-02-30 10:00\nnext watchdog: ~10:75\n")
        out = ls.scan(self.dir, [], NOW, show_all=True)
        self.assertEqual(len(out["leads"]), 2)
        self.assertEqual(self.lead("3.3-ticket-state.md")["hint"], None)

    def test_bullet_updated_line_is_read(self):
        self.write("initiative-y-state.md", "phase: 1\n- updated: 2026-12-04 12:30\n- next watchdog: +1h\n")
        e = self.lead("initiative-y-state.md")
        self.assertEqual((e["updated"], e["watchdog_at"]), ("2026-12-04 12:30", "2026-12-04 13:30"))

    def test_running_with_past_watchdog_is_overdue(self):
        self.write("backlog-state.md", "status: running\nnext_watchdog: 2026-12-04 11:00\n")
        self.assertTrue(self.lead("backlog-state.md")["overdue"])

    def test_status_below_the_header_does_not_count(self):
        self.write("backlog-state.md", "# Backlog lead state\nphase: build\n\nstatus: running\n",
                   mtime=datetime(2026, 12, 1, 20, 0))
        e = self.lead("backlog-state.md")
        self.assertEqual(e["verdict"], "unknown")
        self.assertEqual(e["phase"], "build")

    def test_free_form_falls_back_to_the_last_lines(self):
        # Appended sections: the last phase, updated and watchdog lines win.
        self.write("3.10-ticket-state.md",
                   "phase: plan stage running\nwatchdog: 1h\nupdated: 2026-12-04 10:00\n"
                   "phase: dev stage running\nnext watchdog: +1h\nupdated: 2026-12-04 12:30\n")
        e = self.lead("3.10-ticket-state.md")
        self.assertEqual((e["kind"], e["scope"], e["verdict"]), ("ticket", "3.10", "unknown"))
        self.assertEqual(e["phase"], "dev stage running")
        self.assertEqual(e["watchdog_at"], "2026-12-04 13:30")
        self.assertEqual(e["hint"], "running")

    def test_free_form_clock_and_full_date_watchdogs(self):
        self.write("2.13-ticket-state.md", "phase: plan\nnext watchdog: ~09:44\nupdated: 2026-12-03 08:44\n")
        self.write("epic-epic-b-state.md", "phase: 2\nnext watchdog: 2026-12-04 14:10 UTC (+2h)\n")
        self.assertEqual(self.lead("2.13-ticket-state.md")["hint"], "stale")
        self.assertEqual(self.lead("epic-epic-b-state.md")["watchdog_at"], "2026-12-04 14:10")
        self.assertEqual(self.lead("epic-epic-b-state.md")["hint"], "running")

    def test_date_only_updated_uses_the_file_time(self):
        self.write("backlog-30-ticket-state.md", "phase: dev\nnext watchdog: 1 h\nupdated: 2026-12-04\n",
                   mtime=datetime(2026, 12, 4, 12, 30))
        e = self.lead("backlog-30-ticket-state.md")
        self.assertEqual((e["kind"], e["scope"]), ("ticket", "backlog-30"))
        self.assertEqual(e["watchdog_at"], "2026-12-04 13:30")

    def test_no_watchdog_or_unreadable_time_gives_no_hint(self):
        self.write("2.9-ticket-state.md", "phase: dev; Plan done (fde8a2e); watchdog 1h\n")
        self.write("2.6-ticket-state.md", "phase: dev\nnext watchdog: after the dev handoff\n")
        self.write("empty-state.md", "")
        for name in ("2.9-ticket-state.md", "2.6-ticket-state.md", "empty-state.md"):
            e = self.lead(name)
            self.assertEqual((e["verdict"], e["hint"]), ("unknown", None), name)

    def test_scan_lists_only_running_unless_all(self):
        self.write("process-state.md", "status: running\n")
        self.write("epic-epic-a-state.md", "status: done\n")
        self.write("3.1-ticket-state.md", "phase: dev\nnext watchdog: 2026-12-04 14:00\n")
        self.write("3.2-ticket-state.md", "phase: dev\nnext watchdog: 2026-12-03 14:00\n")
        self.write("notes.md", "status: running\n")
        out = ls.scan(self.dir, [], NOW, show_all=False)
        self.assertEqual([Path(f).name for f in out["running"]], ["process-state.md"])
        self.assertEqual([Path(f).name for f in out["maybe_running"]], ["3.1-ticket-state.md"])
        self.assertEqual(len(out["leads"]), 2)
        self.assertEqual(len(ls.scan(self.dir, [], NOW, show_all=True)["leads"]), 4)

    def test_main_expands_vars_and_reports_a_missing_folder(self):
        os.environ["LEAD_STATE_TEST_DIR"] = str(self.dir)
        self.write("process-state.md", "status: running\n")
        self.assertEqual(ls.main(["--folder", "%LEAD_STATE_TEST_DIR%" if os.name == "nt" else "$LEAD_STATE_TEST_DIR",
                                  "--now", "2026-12-04 13:00"]), 0)
        missing = str(self.dir / "missing")
        self.assertEqual(ls.main(["--folder", missing, "--state-folder", missing]), 1)
        self.assertEqual(ls.main(["--folder", missing, "--state-folder", str(self.dir)]), 0)

    def test_both_folders_are_read_and_the_state_folder_wins(self):
        state = self.dir / "state"
        state.mkdir()
        self.write("program-state.md", "status: running\n")  # moved: the old copy does not count
        self.write("backlog-state.md", "status: running\n")  # not moved yet
        (state / "program-state.md").write_text("status: done\n", encoding="utf-8")
        (state / "process-state.md").write_text("status: running\n", encoding="utf-8")
        out = ls.scan(self.dir, [], NOW, True, state)
        self.assertEqual([(Path(e["file"]).parent.name == "state", e["kind"], e["verdict"]) for e in out["leads"]],
                         [(False, "backlog", "running"), (True, "process", "running"), (True, "program", "stopped")])
        self.assertEqual(len(ls.scan(None, [], NOW, True, state)["leads"]), 2)

    def test_relative_state_folder_starts_at_the_main_checkout(self):
        self.assertEqual(ls.state_folder(".leads"), ls.main_checkout() / ".leads")
        self.assertEqual(ls.state_folder(str(self.dir)), self.dir)

    def test_undecodable_bytes_do_not_crash(self):
        self.write("program-state.md", "")
        (self.dir / "program-state.md").write_bytes(b"status: running\n\xff\xfe\n")
        self.assertEqual(self.lead("program-state.md")["verdict"], "running")


if __name__ == "__main__":
    unittest.main()
