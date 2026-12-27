import contextlib
import importlib.util
import io
import json
import subprocess
import tempfile
import unittest
from pathlib import Path

SCRIPT = Path(__file__).resolve().parents[1] / "program_queue.py"
spec = importlib.util.spec_from_file_location("program_queue", SCRIPT)
pq = importlib.util.module_from_spec(spec)
spec.loader.exec_module(pq)

EPIC = "epic-a"


def erow(i, **kw):
    return {"epic": EPIC, "id": i, "ref": f"4.{i}", "file": f"story-{i}.md", "type": "story",
            "title": f"epic ticket {i}", "state": "backlog", **kw}


def brow(i, **kw):
    return {"id": i, "ref": f"bug-{i}.md", "file": f"bug-{i}.md", "type": "bug",
            "title": f"backlog ticket {i}", "state": "backlog", **kw}


def next_json(ready=(), backlog=(), in_progress=(), backlog_in_progress=(), blocked=()):
    return {"folder": "initiative-x", "ready_to_start": list(ready), "in_progress": list(in_progress),
            "blocked": list(blocked), "ready_to_refine": [],
            "backlog": {"folder": "backlog", "ready_to_start": list(backlog),
                        "in_progress": list(backlog_in_progress), "blocked": [], "ready_to_refine": []}}


def git(cwd, *args):
    subprocess.run(["git", *args], cwd=cwd, check=True, capture_output=True)


class ProgramQueueTest(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory(prefix="queue folder ")  # a path with spaces
        self.addCleanup(self.tmp.cleanup)
        self.root = Path(self.tmp.name) / "repo"
        self.briefs = Path(self.tmp.name) / "briefs"
        self.briefs.mkdir()
        (self.root / "_bmad-output" / "backlog").mkdir(parents=True)
        git(self.root, "init", "-q", "-b", "master")
        git(self.root, "-c", "user.name=t", "-c", "user.email=t@t", "commit", "-q", "--allow-empty", "-m", "root")
        self.since = subprocess.run(["git", "rev-parse", "HEAD"], cwd=self.root, capture_output=True,
                                    text=True).stdout.strip()
        self.queue = self.briefs / "program-queue.md"
        self.running("backlog-state.md")
        self.running(f"epic-{EPIC}-state.md")

    def running(self, name):
        (self.briefs / name).write_text("session: s\nstatus: running\n", encoding="utf-8")

    def write_queue(self, pins=(), urgent=(), **header):
        h = {"session": "p", "status": "open", "since": self.since, "mode": "parallel", "backlog_every": "3", **header}
        text = "# Program queue\n\n" + "".join(f"{k}: {v}\n" for k, v in h.items())
        text += "\n## Pins\n\n" + "".join(f"- {p} | 2026-12-06 | (user) | note\n" for p in pins)
        text += "\n## Urgent\n\n" + "".join(f"- {u} | 2026-12-06 | (auto)\n" for u in urgent)
        self.queue.write_text(text, encoding="utf-8")

    def merge(self, trailer):
        git(self.root, "-c", "user.name=t", "-c", "user.email=t@t", "commit", "-q", "--allow-empty",
            "-m", "side")
        side = subprocess.run(["git", "rev-parse", "HEAD"], cwd=self.root, capture_output=True, text=True).stdout.strip()
        git(self.root, "reset", "-q", "--hard", "HEAD^")
        git(self.root, "-c", "user.name=t", "-c", "user.email=t@t", "merge", "-q", "--no-ff", side,
            "-m", f"Merge ticket\n\nTicket: {trailer}")

    def run_q(self, nj, source=None, started=()):
        return pq.build(self.queue, nj, self.root, source, list(started), "_bmad-output")

    def order(self, out):
        return [(o["ticket"], o["why"]) for o in out["order"]]

    def test_no_queue_file_keeps_old_behaviour(self):
        out = self.run_q(next_json([erow(1), erow(2)], [brow(7)]), source="backlog")
        self.assertFalse(out["active"])
        self.assertEqual([o["ticket"] for o in out["order"]], ["4.1", "4.2", "backlog-7"])
        self.assertEqual((out["for"]["verdict"], out["for"]["ticket"]), ("start", "backlog-7"))

    def test_closed_queue_is_inactive(self):
        self.write_queue(pins=["backlog-7"], status="closed")
        out = self.run_q(next_json([erow(1)], [brow(7)]), source=EPIC)
        self.assertFalse(out["active"])
        self.assertEqual(out["for"]["verdict"], "start")

    def test_proportion_interleaves_every_third_start(self):
        self.write_queue()
        out = self.run_q(next_json([erow(i) for i in range(1, 6)], [brow(7), brow(8)]))
        self.assertEqual([o["ticket"] for o in out["order"]],
                         ["4.1", "4.2", "backlog-7", "4.3", "4.4", "backlog-8", "4.5"])

    def test_proportion_counts_merges_since_and_running(self):
        self.write_queue()
        self.merge("initiative-x/epic-a/4.1")
        self.merge("initiative-x/epic-a/4.2")
        out = self.run_q(next_json([erow(3)], [brow(7)]))
        self.assertEqual(out["counts"], {"epic": 2, "backlog": 0})
        self.assertEqual(self.order(out)[0], ("backlog-7", "backlog due"))
        self.merge("backlog/backlog-6")
        out = self.run_q(next_json([erow(3)], [brow(7)]))
        self.assertEqual(out["order"][0]["ticket"], "4.3")

    def test_backlog_every_zero_puts_epic_first(self):
        self.write_queue(backlog_every="0")
        out = self.run_q(next_json([erow(1), erow(2)], [brow(7)]))
        self.assertEqual([o["ticket"] for o in out["order"]], ["4.1", "4.2", "backlog-7"])

    def test_pin_wins_over_urgent_and_proportion(self):
        (self.root / "_bmad-output" / "backlog" / "bug-8.md").write_text(
            "---\nid: 8\ntype: bug\nseverity: P1\n---\n# x\n", encoding="utf-8")
        self.write_queue(pins=["4.3"])
        out = self.run_q(next_json([erow(1), erow(2), erow(3)], [brow(7), brow(8)]))
        self.assertEqual(self.order(out)[:2], [("4.3", "pin 2026-12-06 (user)"), ("backlog-8", "urgent: bug P1")])

    def test_pin_by_file_name_and_tracker_key(self):
        self.write_queue(pins=["bug-7.md", "MED-12"])
        out = self.run_q(next_json([erow(1), erow(2, tracker_id="MED-12")], [brow(7)]))
        self.assertEqual([o["ticket"] for o in out["order"]][:2], ["backlog-7", "4.2"])

    def test_explicit_urgent_line_and_p2_is_not_urgent(self):
        (self.root / "_bmad-output" / "backlog" / "bug-7.md").write_text(
            "---\nseverity: P2\n---\n", encoding="utf-8")
        self.write_queue(urgent=["4.2"])
        out = self.run_q(next_json([erow(1), erow(2)], [brow(7)]))
        self.assertEqual(self.order(out)[0], ("4.2", "urgent 2026-12-06 (auto)"))
        self.assertNotIn("urgent", dict(self.order(out))["backlog-7"])

    def test_pin_not_ready_is_reported(self):
        self.write_queue(pins=["4.5", "4.6", "backlog-99"])
        nj = next_json([erow(1)], blocked=[erow(5, waiting_on=[4])], in_progress=[erow(6)])
        out = self.run_q(nj)
        states = {p["ref"]: p["state"] for p in out["pins_not_ready"]}
        self.assertEqual(states, {"4.5": "blocked", "4.6": "started", "backlog-99": "not found"})
        self.assertEqual(out["pins_not_ready"][0]["waiting_on"], [4])

    def test_parallel_beside_when_another_lead_is_ahead(self):
        self.write_queue(pins=["4.1"])
        out = self.run_q(next_json([erow(1)], [brow(7)]), source="backlog")
        self.assertEqual((out["for"]["verdict"], out["for"]["ahead"]), ("beside", ["4.1"]))
        out = self.run_q(next_json([erow(1)], [brow(7)]), source=EPIC)
        self.assertEqual((out["for"]["verdict"], out["for"]["ticket"]), ("start", "4.1"))

    def test_row_of_a_lead_that_does_not_run_is_not_ahead(self):
        (self.briefs / f"epic-{EPIC}-state.md").write_text("session: s\nstatus: done\n", encoding="utf-8")
        self.write_queue(pins=["4.1"])
        out = self.run_q(next_json([erow(1)], [brow(7)]), source="backlog")
        self.assertFalse(out["order"][0]["owner_running"])
        self.assertEqual(out["for"]["verdict"], "start")

    def test_epic_state_file_without_doubled_prefix(self):
        (self.briefs / f"epic-{EPIC}-state.md").unlink()  # setUp writes epic-epic-a-state.md, as the Leads do
        self.running("epic-a-state.md")
        self.write_queue()
        out = self.run_q(next_json([erow(1)], []))
        self.assertTrue(out["order"][0]["owner_running"])

    def test_serial_waits_while_a_build_runs_or_another_is_ahead(self):
        self.write_queue(mode="serial")
        out = self.run_q(next_json([erow(2)], [brow(7)], in_progress=[erow(1)]), source=EPIC)
        self.assertEqual(out["for"]["verdict"], "wait")
        out = self.run_q(next_json([erow(2)], [brow(7)]), source="backlog")
        self.assertEqual((out["for"]["verdict"], out["for"]["ahead"]), ("wait", ["4.2"]))
        out = self.run_q(next_json([erow(2)], [brow(7)]), source=EPIC)
        self.assertEqual(out["for"]["verdict"], "start")

    def test_started_ref_counts_as_running(self):
        self.write_queue()
        out = self.run_q(next_json([erow(1), erow(2)], [brow(7)]), source=EPIC, started=["4.1"])
        self.assertEqual([(r["ticket"], r["source"]) for r in out["running"]], [("4.1", EPIC)])
        self.assertEqual(out["for"]["ticket"], "4.2")

    def test_none_when_the_source_has_no_ready_row(self):
        self.write_queue()
        out = self.run_q(next_json([erow(1)], []), source="backlog")
        self.assertEqual(out["for"]["verdict"], "none")

    def test_queue_file_with_bom_and_crlf(self):
        self.write_queue(pins=["backlog-7"])
        text = self.queue.read_text(encoding="utf-8").replace("\n", "\r\n")
        self.queue.write_bytes(b"\xef\xbb\xbf" + text.encode("utf-8"))
        out = self.run_q(next_json([erow(1)], [brow(7)]))
        self.assertTrue(out["active"])
        self.assertEqual(self.order(out)[0], ("backlog-7", "pin 2026-12-06 (user)"))

    def test_empty_status_line_reads_as_open(self):
        self.write_queue(status="")
        self.assertTrue(self.run_q(next_json([erow(1)]))["active"])

    def test_backlog_error_in_next_is_an_error_verdict(self):
        self.write_queue()
        nj = next_json([erow(1)])
        nj["backlog"] = {"folder": "backlog", "error": "malformed leaf"}
        out = self.run_q(nj, source="backlog")
        self.assertEqual(out["for"]["verdict"], "error")
        self.assertIn("next: backlog: malformed leaf", out["errors"])

    def test_backlog_error_is_only_a_warning_for_an_epic(self):
        self.write_queue()
        nj = next_json([erow(1)])
        nj["backlog"] = {"folder": "backlog", "error": "malformed leaf"}
        out = self.run_q(nj, source=EPIC)
        self.assertEqual((out["for"]["verdict"], out["errors"]), ("start", []))
        self.assertIn("next: backlog: malformed leaf", out["warnings"])

    def test_state_folder_wins_over_the_queue_folder(self):
        self.write_queue()
        state = Path(self.tmp.name) / "state"
        state.mkdir()
        (state / "backlog-state.md").write_text("session: s\nstatus: done\n", encoding="utf-8")
        out = pq.build(self.queue, next_json([erow(1)], [brow(7)]), self.root, None, [], "_bmad-output",
                       state_folder=state)
        self.assertEqual({o["ticket"]: o["owner_running"] for o in out["order"]}, {"4.1": True, "backlog-7": False})

    def test_skip_line_in_a_state_file_and_skip_argument(self):
        (self.briefs / f"epic-{EPIC}-state.md").write_text(
            "session: s\nstatus: running\n\nqueue skip: 4.9\n- queue skip: 4.1, `4.3`\n", encoding="utf-8")
        self.write_queue(mode="serial", pins=["4.1"])
        nj = next_json([erow(1), erow(2), erow(3)], [brow(7)])
        out = self.run_q(nj, source=EPIC)
        self.assertEqual((out["for"]["verdict"], out["for"]["ticket"]), ("start", "4.2"))
        self.assertEqual(out["skipped"], ["4.1", "4.3"])
        out = pq.build(self.queue, nj, self.root, "backlog", [], "_bmad-output", skip=["backlog-7"])
        self.assertEqual(out["for"]["verdict"], "none")

    def test_bad_since_is_an_error_verdict(self):
        self.write_queue(since="0123456789abcdef0123456789abcdef01234567")
        out = self.run_q(next_json([erow(1)]), source=EPIC)
        self.assertEqual(out["for"]["verdict"], "error")
        self.assertTrue(out["errors"][0].startswith("git log"))

    def test_missing_backlog_every_is_an_error(self):
        self.write_queue(backlog_every="")
        self.assertEqual(self.run_q(next_json([erow(1)]), source=EPIC)["for"]["verdict"], "error")

    def test_epic_leaf_severity_and_p0_before_p1(self):
        leaves = self.root / "_bmad-output" / "initiative-x" / "tickets" / EPIC / "tickets"
        leaves.mkdir(parents=True)
        (leaves / "bug-e.md").write_text("---\ntype: bug\nseverity: 'p1' # gate\n---\n", encoding="utf-8")
        (self.root / "_bmad-output" / "backlog" / "bug-9.md").write_text("---\nseverity: P0\n---\n",
                                                                         encoding="utf-8")
        self.write_queue()
        out = self.run_q(next_json([erow(1), erow(2, type="bug", file="bug-e.md")], [brow(9)]))
        self.assertEqual(self.order(out)[:2], [("backlog-9", "urgent: bug P0"), ("4.2", "urgent: bug P1")])

    def test_overdue_lead_is_not_running(self):
        (self.briefs / f"epic-{EPIC}-state.md").write_text(
            "session: s\nstatus: running\nnext_watchdog: 2020-01-01 10:00\n", encoding="utf-8")
        self.write_queue(pins=["4.1"])
        out = self.run_q(next_json([erow(1)], [brow(7)]), source="backlog")
        self.assertEqual(out["for"]["verdict"], "start")

    def test_burst_is_clamped_to_one_period(self):
        self.write_queue()
        for i in range(1, 7):
            self.merge(f"initiative-x/epic-a/4.{i}")
        out = self.run_q(next_json([erow(7), erow(8)], [brow(1), brow(2), brow(3)]))
        self.assertEqual([o["ticket"] for o in out["order"]],
                         ["backlog-1", "4.7", "4.8", "backlog-2", "backlog-3"])

    def test_backlog_every_one_puts_backlog_first(self):
        self.write_queue(backlog_every="1")
        out = self.run_q(next_json([erow(1)], [brow(7), brow(8)]))
        self.assertEqual([o["ticket"] for o in out["order"]], ["backlog-7", "backlog-8", "4.1"])

    def test_serial_ignores_a_build_of_a_lead_that_does_not_run(self):
        (self.briefs / "backlog-state.md").unlink()
        self.write_queue(mode="serial")
        out = self.run_q(next_json([erow(1)], backlog_in_progress=[brow(9)]), source=EPIC)
        self.assertEqual(out["for"]["verdict"], "start")
        self.assertFalse(out["running"][0]["owner_running"])

    def test_running_entry_carries_last_five_hour(self):
        (self.briefs / "4.1-limits.jsonl").write_text(
            '{"event": "start", "five_hour": {"utilization": 30.0}}\n'
            '{"event": "end", "five_hour": {"utilization": 61.0}}\n{"event": "x"}\n', encoding="utf-8")
        self.write_queue()
        out = self.run_q(next_json([erow(2)], in_progress=[erow(1)]))
        self.assertEqual(out["running"][0]["five_hour"], 61.0)

    def test_cli_bad_next_file_exits_2_and_good_one_prints_json(self):
        bad = self.briefs / "next.json"
        bad.write_text("not json", encoding="utf-8")
        self.assertEqual(pq.main(["--queue", str(self.queue), "--next", str(bad)]), 2)
        bad.write_text(json.dumps(next_json([erow(1)])), encoding="utf-8")
        with contextlib.redirect_stdout(io.StringIO()) as buf:
            code = pq.main(["--queue", str(self.queue), "--next", str(bad), "--project-root", str(self.root),
                            "--source", EPIC])
        self.assertEqual((code, json.loads(buf.getvalue())["for"]["verdict"]), (0, "start"))


if __name__ == "__main__":
    unittest.main()
