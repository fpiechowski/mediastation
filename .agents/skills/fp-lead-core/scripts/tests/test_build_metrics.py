import importlib.util
import json
import os
import tempfile
import unittest
from pathlib import Path
from unittest import mock

SCRIPT = Path(__file__).resolve().parents[1] / "build_metrics.py"
spec = importlib.util.spec_from_file_location("build_metrics", SCRIPT)
bm = importlib.util.module_from_spec(spec)
spec.loader.exec_module(bm)

WORKTREE = r"C:\Users\Użytkownik\mediastation-worktrees\quiet-fox"


def user(ts, text):
    return {"type": "user", "timestamp": ts, "message": {"role": "user", "content": text}}


def assistant(ts, mid, model, out, read=0, write=0, split=None):
    usage = {"input_tokens": 1, "output_tokens": out, "cache_read_input_tokens": read,
             "cache_creation_input_tokens": write}
    if split is not None:
        usage["cache_creation"] = split
    return {"type": "assistant", "timestamp": ts,
            "message": {"id": mid, "model": model, "usage": usage}}


class BuildMetricsTest(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.home = Path(self.tmp.name)
        self.root = self.home / ".claude" / "projects" / bm.project_dir_name(WORKTREE)
        self.root.mkdir(parents=True)
        patcher = mock.patch.dict(os.environ, {"USERPROFILE": str(self.home), "HOME": str(self.home)})
        patcher.start()
        self.addCleanup(patcher.stop)
        self.addCleanup(self.tmp.cleanup)

    def write(self, path: Path, entries):
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text("\n".join(json.dumps(e) for e in entries) + "\n", encoding="utf-8")

    def test_project_dir_name_matches_claude_code(self):
        self.assertEqual(bm.project_dir_name(WORKTREE), "C--Users-U-ytkownik-mediastation-worktrees-quiet-fox")

    def test_classify_by_brief_name(self):
        self.assertEqual(bm.classify(r"Brief: C:\tmp\briefs\8.3-plan.md. Read it", "8.3"), ("plan", 1))
        self.assertEqual(bm.classify("Brief: /tmp/8.3-dev-2.md.", "8.3"), ("dev", 2))
        self.assertEqual(bm.classify("Brief: /tmp/8.3-verification-2.md.", "8.3"), ("verification", 2))
        self.assertEqual(bm.classify("Brief: /tmp/8.3-e2e.md.", "8.3"), ("e2e", 1))
        self.assertEqual(bm.classify("Brief: /tmp/8.3-build-2.md.", "8.3"), ("build", 2))
        self.assertEqual(bm.classify("Brief: /tmp/18.3-dev.md.", "8.3"), ("other", 1))
        self.assertEqual(bm.classify("Brief: /tmp/8.3.md.", "8.3"), ("other", 1))

    def test_report_dedupes_blocks_and_splits_stages(self):
        model = "claude-sonnet-5-5"
        self.write(self.root / "a.jsonl", [
            user("2026-11-14T10:00:00Z", "/goal x\nBrief: C:\\b\\8.3-dev.md. Read it"),
            assistant("2026-11-14T10:01:00Z", "m1", model, 100, read=1000, write=10),
            assistant("2026-11-14T10:01:00Z", "m1", model, 100, read=1000, write=10),  # same response, 2nd block
            {"type": "user", "timestamp": "2026-11-14T10:02:00Z",
             "message": {"content": [{"type": "tool_result", "content": "ok"}]}},  # same turn
            {"type": "queue-operation", "timestamp": "2026-11-14T10:28:59Z"},  # stamped at the next prompt
            user("2026-11-14T10:29:00Z", "[Child Session Update] ..."),  # 27 min waiting, then a new turn
            assistant("2026-11-14T10:30:00Z", "m2", model, 50),
        ])
        self.write(self.root / "a" / "subagents" / "agent-1.jsonl", [
            assistant("2026-11-14T10:05:00Z", "s1", model, 7),
        ])
        self.write(self.root / "b.jsonl", [
            user("2026-11-14T09:00:00Z", "Brief: C:\\b\\8.3-plan.md."),
            assistant("2026-11-14T09:10:00Z", "p1", "claude-opus-5-5", 1000,
                      split={"ephemeral_5m_input_tokens": 0, "ephemeral_1h_input_tokens": 1000}),
        ])
        rep = bm.build_report("8.3", WORKTREE, None, "T")
        stages = {r["stage"]: r for r in rep["stages"]}
        self.assertEqual([r["stage"] for r in rep["stages"]], ["plan", "dev"])
        dev = stages["dev"]
        self.assertEqual(dev["tokens"]["output"], 157)
        self.assertEqual(dev["tokens"]["cache_read"], 1000)
        self.assertEqual(dev["wall_min"], 30.0)
        self.assertEqual(dev["active_min"], 3.0)  # 10:00-10:02 and 10:29-10:30
        plan = stages["plan"]
        self.assertEqual(plan["tokens"]["cache_write_1h"], 1000)
        # opus: 1 input * 4 + 1000 out * 20 + 1000 1h-write * 8, per million
        self.assertAlmostEqual(plan["cost_usd"], round((4 + 20000 + 8000) / 1e6, 2))
        self.assertEqual(rep["total"]["wall_min"], 90.0)
        self.assertIn("| dev |", bm.markdown(rep))

    def test_ticket_with_no_stage_sessions_gets_a_ticket_line(self):
        # A doc-only ticket the Ticket Lead finished with no stage session (epic-bramka-i-ci, 2.1).
        self.write(self.root / "t.jsonl", [
            user("2026-12-02T04:00:00Z", "Brief: C:\\b\\2.1-ticket.md. Read it fully"),
            assistant("2026-12-02T04:20:00Z", "t1", "claude-opus-5-5", 100),
        ])
        rep = bm.build_report("2.1", WORKTREE, None, "doc")
        self.assertEqual([r["stage"] for r in rep["stages"]], ["ticket"])
        self.assertEqual(rep["total"]["wall_min"], 20.0)
        self.assertEqual(bm.summarize([rep])["stages"]["ticket"]["runs"], 1)

    def test_no_transcripts_fails_unless_allowed(self):
        other = r"C:\nowhere\worktree"
        with self.assertRaises(SystemExit):
            bm.build_report("2.1", other, None, None)
        rep = bm.build_report("2.1", other, None, "doc", allow_empty=True)
        self.assertEqual(rep["stages"], [])
        self.assertEqual(rep["total"]["cost_usd"], 0)
        self.assertIn("no transcripts", rep["note"])
        self.assertIn("**total**", bm.markdown(rep))
        self.assertEqual(bm.summarize([rep])["tickets"], ["2.1"])

    def test_unknown_model_has_no_cost(self):
        self.write(self.root / "a.jsonl", [
            user("2026-11-14T10:00:00Z", "8.3-e2e.md"),
            assistant("2026-11-14T10:01:00Z", "m1", "claude-new-9", 10),
        ])
        rep = bm.build_report("8.3", WORKTREE, None, None)
        self.assertIsNone(rep["stages"][0]["cost_usd"])
        self.assertIsNone(rep["total"]["cost_usd"])

    def test_limit_delta_and_reset(self):
        def snap(stage, event, pct, reset="r1", attempt=1):
            return {"ref": "8.3", "stage": stage, "attempt": attempt, "event": event,
                    "five_hour": {"utilization": pct, "resets_at": reset},
                    "seven_day": {"utilization": pct / 2, "resets_at": "w"}}
        snaps = [snap("plan", "start", 10, reset="2026-11-14T15:30:00.069504+00:00"),
                 snap("plan", "end", 14, reset="2026-11-14T15:29:59.657930+00:00"),
                 snap("dev", "start", 14, reset="2026-11-14T15:30:00+00:00"), snap("dev", "end", 3, reset="2026-11-14T20:30:00+00:00"),
                 {"ref": "8.3", "stage": "e2e", "attempt": 1, "event": "start", "error": "HTTPError"}]
        self.assertEqual(bm.limit_delta(snaps, "plan", 1), {"five_hour": 4, "seven_day": 2})
        self.assertEqual(bm.limit_delta(snaps, "dev", 1)["five_hour"], None)
        self.assertIsNone(bm.limit_delta(snaps, "e2e", 1))
        self.assertIsNone(bm.limit_delta(snaps, "plan", 2))

    def test_chain_delta_spans_snapshots_and_flags_resets(self):
        def s(ts, pct, reset):
            return {"ts": ts, "seven_day": {"utilization": pct, "resets_at": reset}}
        w1, w2 = "2026-11-19T15:00:00.1+00:00", "2026-11-26T15:00:00+00:00"
        d = bm.chain_delta([s("2026-11-15T03:00", 40, w1), s("2026-11-15T01:00", 30, w1),
                            s("2026-11-15T02:00", 36, "2026-11-19T15:00:00.9+00:00")], "seven_day")
        self.assertEqual((d["pp"], d["partial"]), (10, False))
        d = bm.chain_delta([s("2026-11-19T14:00", 90, w1), s("2026-11-19T16:00", 3, w2)], "seven_day")
        self.assertEqual((d["pp"], d["partial"]), (3, True))
        self.assertIsNone(bm.chain_delta([s("2026-11-15T01:00", 30, w1)], "seven_day"))

    def test_summary_reports_weekly_lines(self):
        def snap(ts, stage, event, pct):
            return {"ts": ts, "ref": "8.3", "stage": stage, "attempt": 1, "event": event,
                    "five_hour": {"utilization": pct, "resets_at": "r"},
                    "seven_day": {"utilization": pct, "resets_at": "w"}}
        report = {"ref": "8.3", "total": {"cost_usd": 10.0, "limit_pp": None},
                  "stages": [{"stage": "ticket", "wall_min": 1, "active_min": 1, "tokens": bm.empty_tokens(),
                              "cost_usd": 1.0, "limit_pp": None}]}
        limits = self.home / "briefs"
        limits.mkdir()
        (limits / "8.3-limits.jsonl").write_text("\n".join(json.dumps(x) for x in [
            snap("2026-11-15T01:00", "ticket", "start", 40), snap("2026-11-15T02:00", "ticket", "end", 45)]),
            encoding="utf-8")
        metrics = self.home / "m.jsonl"
        metrics.write_text(json.dumps(report), encoding="utf-8")
        with mock.patch("builtins.print") as out:
            bm.cmd_summary(bm.argparse.Namespace(metrics=str(metrics), limits_dir=str(limits), json=False))
        text = out.call_args[0][0]
        self.assertIn("| ticket | 1 |", text)
        self.assertIn("| - | - |", text)
        self.assertIn("Weekly limit during the builds: +5 pp over 1 tickets (8.3), 2.00 USD", text)
        self.assertIn("gaps between tickets and other sessions included: +5 pp.", text)

    def test_limit_failure_is_recorded_not_raised(self):
        log = self.home / "limits.jsonl"
        args = bm.argparse.Namespace(log=str(log), ref="8.3", stage="plan", attempt=1, event="start")
        self.assertEqual(bm.cmd_limit(args), 0)  # no credentials file in the fake home
        entry = json.loads(log.read_text(encoding="utf-8"))
        self.assertIn("error", entry)
        self.assertNotIn("five_hour", entry)

    def test_summary_keeps_latest_report_per_ticket(self):
        def rep(ref, out):
            return {"ref": ref, "stages": [{"stage": "dev", "wall_min": 10, "active_min": 5,
                                            "tokens": {**bm.empty_tokens(), "output": out},
                                            "cost_usd": 1.0, "limit_pp": {"five_hour": 2}}]}
        s = bm.summarize([rep("8.1", 5), rep("8.2", 7)])
        self.assertEqual(s["stages"]["dev"]["runs"], 2)
        self.assertEqual(s["stages"]["dev"]["tokens"]["output"], 12)
        path = self.home / "m.jsonl"
        path.write_text("\n".join(json.dumps(r) for r in [rep("8.1", 5), rep("8.1", 9)]), encoding="utf-8")
        with mock.patch("builtins.print") as out:
            bm.cmd_summary(bm.argparse.Namespace(metrics=str(path), limits_dir=None, json=True))
        self.assertEqual(json.loads(out.call_args[0][0])["stages"]["dev"]["tokens"]["output"], 9)


if __name__ == "__main__":
    unittest.main()
