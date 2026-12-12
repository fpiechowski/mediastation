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

    def test_gap_without_entries_is_not_active(self):
        # Dev 5.2 and 5.5 (epic-luki-mapy, P4): a turn stood 4 h with no entry and counted as active.
        model = "claude-sonnet-5-5"
        self.write(self.root / "a.jsonl", [
            user("2026-12-11T19:00:00Z", "Brief: C:\\b\\5.2-dev.md. Read it"),
            assistant("2026-12-11T19:10:00Z", "m1", model, 10),
            assistant("2026-12-11T19:50:00Z", "m2", model, 10),  # 40 min gate wait: still active
            assistant("2026-12-11T23:40:00Z", "m3", model, 10),  # 3 h 50 min with no entry: not active
            assistant("2026-12-11T23:45:00Z", "m4", model, 10),
        ])
        dev = bm.build_report("5.2", WORKTREE, None, None)["stages"][0]
        self.assertEqual(dev["wall_min"], 285.0)
        self.assertEqual(dev["active_min"], 55.0)  # 10 + 40 + 5

    def test_summary_counts_overlapping_tickets_once(self):
        def rep(ref, points):
            snaps = [{"ts": ts, "stage": "ticket", "attempt": 1, "event": "start",
                      "five_hour": {"utilization": 0, "resets_at": "r"},
                      "seven_day": {"utilization": pct, "resets_at": "w"}} for ts, pct in points]
            first, last = points[0][1], points[-1][1]
            return {"ref": ref, "total": {"cost_usd": 1.0, "limit_pp": {"seven_day": last - first}},
                    "stages": [], "limit_snapshots": snaps}
        # 5.2 and 5.5 ran together: the account grew 50 -> 65; summed alone they gave 7 + 15 = 22.
        a = rep("5.2", [("2026-12-11T16:41:00+00:00", 50), ("2026-12-11T23:00:00+00:00", 57)])
        b = rep("5.5", [("2026-12-11T16:42:00+00:00", 50), ("2026-12-12T00:40:00+00:00", 65)])
        c = rep("5.6", [("2026-12-12T01:00:00+00:00", 65), ("2026-12-12T02:00:00+00:00", 67)])
        w = bm.summarize([c, a, b])["weekly"]
        self.assertEqual(w["builds_pp"], 17)  # 15 for 5.2 and 5.5 together, 2 for 5.6
        self.assertEqual(sorted(w["builds_tickets"]), ["5.2", "5.5", "5.6"])
        self.assertEqual(w["builds_overlaps"], [["5.2", "5.5"]])
        self.assertEqual(w["builds_usd"], 3.0)
        path = self.home / "m.jsonl"
        path.write_text("\n".join(json.dumps(r) for r in [a, b, c]), encoding="utf-8")
        with mock.patch("builtins.print") as out:
            bm.cmd_summary(bm.argparse.Namespace(metrics=str(path), limits_dir=None, json=False))
        self.assertIn("+17 pp over 3 tickets", out.call_args[0][0])
        self.assertIn("counted once while they ran at the same time: 5.2 and 5.5.", out.call_args[0][0])

    def test_session_kind(self):
        pre = bm.project_dir_name(r"C:\Users\x\mediastation")
        wt = bm.project_dir_name(r"C:\Users\x\mediastation_worktrees\quiet-fox")
        kind = lambda prompt, project=wt: bm.session_kind(project, pre, prompt, {"epic-a", "epic-a-b"})
        self.assertEqual(kind("[12:00 · session: Ticket lead 4.2: T (1a2b3c4d)]\nBrief: C:\\b\\4.2-dev-2.md."),
                         "ticket builds 4.x")
        self.assertEqual(kind("Brief: C:\\b\\backlog-35-ticket.md. Read it"), "ticket builds backlog")
        self.assertEqual(kind("<command-message>fp-program-lead</command-message>\n"
                              "<command-name>/fp-program-lead</command-name>", pre), "lead: program")
        self.assertEqual(kind("[22:18 · session: Initiative lead: i (1a2c6216)]\nUse the `fp-epic-lead` skill "
                              "for this task: invoke it before doing anything else, as Epic Lead of epic `epic-a`"),
                         "lead: epic-a")
        self.assertEqual(kind("/fp-process-lead", pre), "lead: process")
        self.assertEqual(kind("[01:00 · session: Epic lead: epic-z (aaaaaaaa)]\nUse the `bmad-retrospective` skill"),
                         "beside: epic-z")
        self.assertEqual(kind("[01:00 · session: Initiative lead: i (aaaaaaaa)]\nSofia: close epic-a-b now"),
                         "beside: epic-a-b")
        self.assertEqual(kind("[01:00 · session: Process lead: mediastation (bb3a9211)]\nUse the "
                              "`bmad-toolsmith` skill. Launched by \"Process lead\", see fp-process-lead"),
                         "beside: process lead")
        self.assertEqual(kind("Popraw proszę diagram", pre), "beside: user")
        self.assertEqual(kind("Brief: 4.2-dev.md", "C--Users-x-other"), "other projects")
        self.assertEqual(kind("Brief: 4.2-dev.md", pre + "2"), "other projects")
        self.assertEqual(kind("x", pre.lower()), "beside: user")  # the drive letter's case does not matter
        self.assertEqual(kind("<command-name>/fp-epic-lead</command-name>\n<command-args>epic-x</command-args>",
                              pre), "lead: epic-x")
        self.assertEqual(kind("Use the `fp-backlog-lead` skill. Old briefs: 4.2-dev.md", pre), "lead: backlog")
        self.assertEqual(kind("[01:00 · session: Ticket lead 4.2: T (aaaaaaaa)]\nUse the `bmad-review` skill"),
                         "ticket builds 4.x")
        self.assertEqual(kind("[01:00 · session: Initiative lead: i (aaaaaaaa)]\nSofia: slice epic-a and epic-a-b"),
                         "beside: initiative lead")

    def usage_world(self):
        """Two projects' transcripts and a limits log: 5 stretches of 4 pp, each with 40 USD of output."""
        projects = self.home / ".claude" / "projects"
        main = bm.project_dir_name(r"C:\p\ms")
        opus = "claude-opus-5-5"  # 2M output tokens = 40 USD
        def turn(ts, mid):
            return assistant(ts, mid, opus, 2_000_000)
        self.write(projects / main / "lead.jsonl", [
            user("2026-12-01T00:00:00Z", "Use the `fp-epic-lead` skill for this task: invoke it before doing "
                                         "anything else, as Epic Lead of epic `epic-a`"),
            turn("2026-12-01T00:30:00Z", "l1"), turn("2026-12-01T01:30:00Z", "l2"),
        ])
        self.write(projects / (main + "-worktrees-fox") / "tl.jsonl", [
            user("2026-12-01T00:00:00Z", "[00:00 · session: Epic lead: epic-a (abcdef12)]\nBrief: x\\1.1-ticket.md."),
        ])
        self.write(projects / (main + "-worktrees-zz") / "tl.jsonl", [  # an older epic with the same group
            user("2026-11-25T00:00:00Z", "[00:00 · session: Epic lead: epic-old (abcdef12)]\nBrief: x\\1.1-ticket.md."),
        ])
        self.write(projects / (main + "-worktrees-fox") / "dev.jsonl", [
            user("2026-12-01T00:00:00Z", "[00:00 · session: Ticket lead 1.1: T (abcdef12)]\nBrief: x\\1.1-dev.md."),
            turn("2026-12-01T02:30:00Z", "d1"), turn("2026-12-01T03:30:00Z", "d2"),
        ])
        self.write(projects / main / "lead" / "subagents" / "agent-1.jsonl", [turn("2026-12-01T04:30:00Z", "s1")])
        self.write(projects / "C--elsewhere" / "o.jsonl", [user("2026-12-01T00:00:00Z", "hi"),
                                                            turn("2026-12-01T09:00:00Z", "o1")])
        limits = self.home / "briefs"
        limits.mkdir()
        snaps = [{"ts": f"2026-12-01T0{h}:00:00+00:00", "ref": "1.1", "stage": "dev", "event": "end",
                  "five_hour": {"utilization": 0, "resets_at": "r"},
                  "seven_day": {"utilization": 10 + 4 * h, "resets_at": "2099-01-01T15:00:00+00:00"}}
                 for h in range(6)]
        (limits / "1.1-limits.jsonl").write_text("\n".join(json.dumps(s) for s in snaps), encoding="utf-8")
        return limits

    def test_usage_splits_every_session_and_converts_to_weekly_pp(self):
        limits = self.usage_world()
        start, end = bm.parse_ts("2026-12-01T00:00:00Z"), bm.parse_ts("2026-12-01T08:00:00Z")
        u = bm.build_usage(start, end, r"C:\p\ms", limits, epic="epic-a")
        self.assertEqual(u["epic"]["kinds"], ["ticket builds 1.x", "lead: epic-a"])
        self.assertEqual((u["epic"]["weekly_pp"], u["epic"]["fits_now"]), (20.0, True))  # 70 pp left
        self.assertIn("another epic of this size fits in the pp left now", bm.usage_markdown(u))
        self.assertEqual(u["ratio"]["usd_per_pp"], 10.0)  # 200 USD over 20 pp
        self.assertEqual(u["ratio"]["stretches"], 5)
        rows = {r["kind"]: r for r in u["kinds"]}
        self.assertEqual(list(rows), ["ticket builds 1.x", "lead: epic-a"])  # the other project is past `end`
        self.assertEqual((rows["lead: epic-a"]["usd"], rows["lead: epic-a"]["weekly_pp"]), (120.0, 12.0))
        self.assertEqual(rows["ticket builds 1.x"]["sessions"], 1)
        self.assertEqual(u["total"]["weekly_pp"], 20.0)
        self.assertEqual(u["measured_weekly"]["pp"], 20)
        self.assertEqual(u["weekly_now"]["utilization"], 30)
        text = bm.usage_markdown(u)
        self.assertIn("| lead: epic-a | 1 | 120.00 | 12 | 60% |", text)
        self.assertIn("USD / 10 USD per weekly pp, fitted over 5 stretches", text)
        self.assertIn("30% used, 70 pp left", text)

    def test_usage_without_enough_snapshots_gives_no_pp(self):
        limits = self.usage_world()
        log = limits / "1.1-limits.jsonl"
        log.write_text("\n".join(log.read_text(encoding="utf-8").splitlines()[:3]), encoding="utf-8")
        u = bm.build_usage(bm.parse_ts("2026-12-01T00:00:00Z"), bm.parse_ts("2026-12-01T10:00:00Z"),
                           r"C:\p\ms", limits)
        self.assertIsNone(u["ratio"])
        self.assertIsNone(u["total"]["weekly_pp"])
        self.assertIn("other projects", [r["kind"] for r in u["kinds"]])
        self.assertIn("Weekly pp (est.): n/a", bm.usage_markdown(u))

    def test_weekly_now_ignores_an_expired_snapshot(self):
        at = bm.parse_ts("2026-12-08T00:00:00Z")
        last = {"ts": "2026-12-06T00:00:00+00:00",
                "seven_day": {"utilization": 97, "resets_at": "2026-12-07T15:00:00+00:00"}}
        w = bm.weekly_now(None, last, at)
        self.assertIsNone(w["pp_left"])
        self.assertIn("has reset", w["source"])
        self.assertEqual(bm.weekly_now(None, last, bm.parse_ts("2026-12-06T01:00:00Z"))["pp_left"], 3)
        live = {"seven_day": {"utilization": 20, "resets_at": "2026-12-14T15:00:00+00:00"}}
        self.assertEqual(bm.weekly_now(live, last, at)["source"], "live")
        self.assertIsNone(bm.weekly_now(None, None, at))

    def test_fit_skips_a_weekly_reset(self):
        def s(h, pct, reset):
            return {"ts": f"2026-12-01T{h:02d}:00:00+00:00", "seven_day": {"utilization": pct, "resets_at": reset}}
        snaps = [s(0, 90, "w1"), s(1, 2, "w2")] + [s(2 + i, 6 + 4 * i, "w2") for i in range(5)]
        events = [{"ts": bm.parse_ts(f"2026-12-01T{h:02d}:30:00Z"), "usd": 8.0} for h in range(7)]
        f = bm.fit_ratio(snaps, events)
        self.assertEqual((f["stretches"], f["usd_per_pp"]), (5, 2.0))  # 01-02 (4 pp) to 05-06; 00-01 is a reset

    def test_usage_epic_window_and_cli(self):
        limits = self.usage_world()
        self.assertEqual(bm.epic_window("epic-a"), (bm.parse_ts("2026-12-01T00:00:00Z"),
                                                    bm.parse_ts("2026-12-01T01:30:00Z")))
        self.assertIsNone(bm.epic_window("epic-none"))
        args = ["usage", "--epic", "epic-a", "--project", r"C:\p\ms", "--limits-dir", str(limits), "--json"]
        with mock.patch.object(bm, "fetch_windows", side_effect=OSError("offline")), \
                mock.patch("builtins.print") as out:
            self.assertEqual(bm.main(args), 0)
        u = json.loads(out.call_args[0][0])
        self.assertEqual([r["kind"] for r in u["kinds"]], ["lead: epic-a"])
        self.assertTrue(u["weekly_now"]["source"].startswith("snapshot"))
        with self.assertRaises(SystemExit):
            bm.main(["usage", "--epic", "epic-none"])
        with self.assertRaises(SystemExit):
            bm.main(["usage", "--from", "2026-12-02T00:00:00Z", "--to", "2026-12-01T00:00:00Z"])


if __name__ == "__main__":
    unittest.main()
