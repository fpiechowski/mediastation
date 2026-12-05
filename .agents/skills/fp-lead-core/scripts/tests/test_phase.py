import json
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

SCRIPT = Path(__file__).resolve().parents[1] / "phase.py"
INIT = "initiative-x"


def git(root: Path, *args: str) -> None:
    subprocess.run(["git", "-c", "user.name=t", "-c", "user.email=t@t", *args], cwd=root, check=True, capture_output=True)


class PhaseTest(unittest.TestCase):
    def setUp(self) -> None:
        self.tmp = tempfile.TemporaryDirectory()
        self.root = Path(self.tmp.name)
        git(self.root, "init", "-q")
        self.out = self.root / "out"
        self.epics = self.out / INIT / "tickets"
        self.write(self.out / INIT / f"{INIT}.md", "---\ntype: initiative\n---\n")
        self.status = {"folder": INIT, "epics": [], "tickets": []}

    def tearDown(self) -> None:
        self.tmp.cleanup()

    def write(self, path: Path, text: str) -> Path:
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(text, encoding="utf-8")
        return path

    def commit(self, message: str) -> None:
        git(self.root, "add", "-A")
        git(self.root, "commit", "-q", "-m", message)

    def epic(self, slug: str, status: str = "", states: tuple[str, ...] = ()) -> Path:
        folder = self.epics / slug
        self.write(folder / f"{slug}.md", f"---\ntype: epic\nstatus: {status}\n---\n")
        self.status["epics"].append({"slug": slug, "folder": slug, "status": status})
        for n, state in enumerate(states, 1):
            self.write(folder / "tickets" / f"story-{n}-plan.md", f"---\nstatus: {state}\n---\n")
            self.status["tickets"].append({"epic": slug, "ref": f"{slug}.{n}", "title": f"t{n}", "state": state, "status": state})
        return folder

    def phase(self, *extra: str) -> dict:
        status = self.write(self.root / "status.json", json.dumps(self.status))
        result = subprocess.run([sys.executable, str(SCRIPT), "--project-root", str(self.root), "--status-json", str(status),
                                 "--output-folder", str(self.out), *extra], capture_output=True, text=True, encoding="utf-8", check=False)
        self.assertEqual(result.returncode, 0, result.stderr)
        return json.loads(result.stdout)

    def test_no_active_initiative_is_phase_0(self) -> None:
        self.status = {}
        self.assertEqual(self.phase()["phase"], 0)

    def test_epic_without_tickets_is_inception(self) -> None:
        self.epic("epic-a", "done", ("done",))
        self.epic("epic-b")
        self.commit("tree")
        result = self.phase()
        self.assertEqual((result["phase"], result["epic"]), (1, "epic-b"))

    def test_open_ticket_is_build(self) -> None:
        self.epic("epic-a", states=("done", "in-progress", "dropped"))
        self.commit("tree")
        result = self.phase()
        self.assertEqual(result["phase"], 2)
        self.assertEqual([t["ref"] for t in result["evidence"]["open"]], ["epic-a.2"])

    def test_retro_missing_or_older_than_tickets_is_retro(self) -> None:
        folder = self.epic("epic-a", states=("done",))
        self.commit("built")
        self.assertEqual(self.phase()["phase"], 3)
        self.write(folder / "epic-a-retrospective.md", "---\nverdict: rejected\n---\n")
        self.commit("retro")
        self.assertEqual(self.phase()["phase"], 4)
        self.write(folder / "tickets" / "story-1-plan.md", "---\nstatus: done\n---\nremediated\n")
        self.commit("remediation built")
        self.assertEqual(self.phase()["evidence"]["reason"], "tickets changed after the retrospective")

    def test_uncommitted_retro_is_retro(self) -> None:
        folder = self.epic("epic-a", states=("done",))
        self.commit("built")
        self.write(folder / "epic-a-retrospective.md", "---\nverdict: accepted\n---\n")
        self.assertEqual(self.phase()["phase"], 3)

    def test_acceptance_verdict_decides_4_or_5(self) -> None:
        folder = self.epic("epic-a", states=("done",))
        self.write(folder / "epic-a-retrospective.md", "---\nverdict: accepted-with-open-items\n---\n")
        self.commit("retro")
        plan = self.write(folder / "epic-a-um760-acceptance.md", "---\nstatus: executed\nverdict: rejected\n---\n")
        self.assertEqual(self.phase()["phase"], 4)
        self.write(plan, "---\nstatus: executed\nverdict: accepted\n---\n")
        result = self.phase()
        self.assertEqual(result["phase"], 5)
        self.assertEqual(result["evidence"]["retro_verdict"], "accepted-with-open-items")

    def test_next_epic_carries_its_phase(self) -> None:
        self.epic("epic-a", states=("in-progress",))
        self.epic("epic-b")
        self.commit("tree")
        self.assertEqual(self.phase()["next_epic"], {"slug": "epic-b", "phase": 1})

    def test_all_epics_done_closes_then_opens_initiatives(self) -> None:
        self.epic("epic-a", "done", ("done",))
        self.epic("epic-b", "dropped")
        self.commit("tree")
        self.assertEqual(self.phase()["phase"], 6)
        self.write(self.out / INIT / f"{INIT}.md", "---\ntype: initiative\nstatus: done\n---\n")
        self.assertEqual(self.phase()["phase"], 0)

    def test_initiative_without_epics_is_not_set_up(self) -> None:
        self.commit("skeleton")
        result = self.phase()
        self.assertEqual((result["phase"], result["evidence"]["reason"]), (0, "initiative not set up"))

    def accepted_retro(self, slug: str) -> None:
        folder = self.epic(slug, states=("done",))
        self.write(folder / f"{slug}-retrospective.md", "---\nverdict: accepted\n---\n")

    def test_epic_option_reports_that_epic(self) -> None:
        self.epic("epic-a", states=("in-progress",))
        self.accepted_retro("epic-b")
        self.commit("tree")
        result = self.phase("--epic", "epic-b")
        self.assertEqual((result["phase"], result["epic"]), (4, "epic-b"))

    def test_batch_acceptance_walks_past_phase_4(self) -> None:
        self.accepted_retro("epic-a")
        self.epic("epic-b")
        self.commit("tree")
        self.assertEqual(self.phase()["epic"], "epic-a")
        result = self.phase("--batch-acceptance")
        self.assertEqual((result["phase"], result["epic"], result["awaiting_acceptance"]), (1, "epic-b", ["epic-a"]))

    def initiative(self, slug: str, after: str = "[]", status: str = "", epics: bool = False) -> None:
        self.write(self.out / slug / f"{slug}.md", f"---\ntype: initiative\nparent: none\nafter: {after}\nstatus: {status}\n---\n")
        if epics:
            self.write(self.out / slug / "tickets" / "epic-a" / "epic-a.md", "---\ntype: epic\n---\n")

    def program(self) -> dict:
        result = subprocess.run([sys.executable, str(SCRIPT), "--project-root", str(self.root), "--scope", "program",
                                 "--output-folder", str(self.out), "--active-initiative", "initiative-b"],
                                capture_output=True, text=True, encoding="utf-8", check=False)
        self.assertEqual(result.returncode, 0, result.stderr)
        return json.loads(result.stdout)

    def test_program_orders_by_after_and_names_the_first_open(self) -> None:
        self.write(self.out / INIT / f"{INIT}.md", "---\ntype: initiative\nparent: initiative-p\n---\n")
        self.initiative("initiative-c", after="[initiative-b]")
        self.initiative("initiative-b", after="[initiative-a]", epics=True)
        self.initiative("initiative-a", status="done", epics=True)
        result = self.program()
        self.assertEqual([r["slug"] for r in result["initiatives"]], ["initiative-a", "initiative-b", "initiative-c"])
        self.assertEqual((result["initiative"], result["state"], result["active_initiative"]),
                         ("initiative-b", "in-progress", "initiative-b"))

    def test_program_skeleton_is_setup_and_all_done_is_done(self) -> None:
        self.write(self.out / INIT / f"{INIT}.md", "---\ntype: initiative\nparent: initiative-p\n---\n")
        self.initiative("initiative-a", status="done", epics=True)
        self.initiative("initiative-b", after="[initiative-a]")
        self.assertEqual(self.program()["state"], "setup")
        self.initiative("initiative-b", after="[initiative-a]", status="dropped")
        result = self.program()
        self.assertEqual((result["initiative"], result["state"]), (None, "done"))

    def backlog(self, tickets: list[tuple[int, str]]) -> dict:
        self.status = {"backlog": {"folder": "backlog", "tickets": [
            {"epic": "backlog", "id": n, "file": f"bug-{n}.md", "ref": f"bug-{n}.md", "title": f"b{n}", "state": state}
            for n, state in tickets]}}
        return self.phase("--scope", "backlog")

    def merge(self, branch: str, message: str | None = None) -> None:
        git(self.root, "checkout", "-q", "-b", branch)
        self.write(self.root / f"{branch.replace('/', '-')}.txt", "x")
        self.commit(f"build {branch}")
        git(self.root, "checkout", "-q", "-")
        how = ["-m", message] if message else ["--no-edit"]
        git(self.root, "-c", "user.name=t", "-c", "user.email=t@t", "merge", "-q", "--no-ff", *how, branch)

    def test_backlog_merge_is_read_from_trailer_then_both_subject_forms(self) -> None:
        self.commit("base")
        self.merge("ticket/backlog-7-fix-it")  # Merge branch 'ticket/backlog-7-fix-it'
        self.merge("ticket/backlog-12-sharp", "Merge ticket/backlog-12: sharp at 300%")
        self.merge("ticket/backlog-1-x", "Merge ticket/backlog-1: one\n\nTicket: backlog/backlog-13\nTracker: MED-9")
        self.merge("ticket/backlog-2-y", "Merge ticket/backlog-2: epic trailer wins\n\nTicket: initiative-a/epic-e/3.14")
        result = self.backlog([(n, "done") for n in (1, 2, 7, 12, 13)])
        # 1 and 2: the trailer is read, not the subject; 13 comes from a trailer; 7 and 12 from the subject.
        self.assertEqual(sorted(t["id"] for t in result["delivered"]), [7, 12, 13])

    def test_backlog_delivered_needs_a_plan_then_waits_for_the_verdict(self) -> None:
        self.commit("base")
        self.merge("ticket/backlog-7-fix-it")
        result = self.backlog([(7, "done"), (8, "done"), (9, "backlog")])
        self.assertEqual(result["state"], "needs-acceptance-plan")
        self.assertEqual([t["id"] for t in result["delivered"]], [7])  # 8 is done but was not built from a backlog branch
        self.assertEqual(len(result["delivered"][0]["merge"]), 40)
        self.assertEqual([t["id"] for t in result["open"]], [9])
        plan = self.write(self.out / "backlog" / "backlog-2026-12-01-alder-acceptance.md",
                          "---\ntickets: [bug-7.md]\nverdict:\n---\n")
        result = self.backlog([(7, "done"), (9, "backlog")])
        self.assertEqual((result["state"], result["delivered"]), ("awaiting-acceptance", []))
        self.assertEqual(result["awaiting_acceptance"][0]["tickets"], ["bug-7.md"])
        self.write(plan, "---\ntickets: [bug-7.md]\nverdict: accepted\n---\n")
        self.assertEqual(self.backlog([(7, "done")])["state"], "clear")

    def test_backlog_plan_with_a_block_list_covers_its_tickets(self) -> None:
        self.commit("base")
        self.merge("ticket/backlog-7-fix-it")
        self.write(self.out / "backlog" / "backlog-2026-12-01-alder-acceptance.md",
                   "---\nepic: backlog\ntickets:\n  - bug-7.md\nverdict: accepted\n---\n")
        self.assertEqual(self.backlog([(7, "done")])["state"], "clear")

    def test_backlog_plan_without_tickets_is_an_error(self) -> None:
        self.write(self.out / "backlog" / "backlog-2026-12-01-alder-acceptance.md", "---\nepic: backlog\n---\n")
        status = self.write(self.root / "status.json", json.dumps({"backlog": {"folder": "backlog", "tickets": []}}))
        result = subprocess.run([sys.executable, str(SCRIPT), "--project-root", str(self.root), "--status-json", str(status),
                                 "--output-folder", str(self.out), "--scope", "backlog"], capture_output=True, text=True, check=False)
        self.assertEqual(result.returncode, 2)
        self.assertIn("no `tickets` list", result.stderr)

    def test_backlog_with_no_commits_is_clear(self) -> None:
        self.assertEqual(self.backlog([(1, "backlog")])["state"], "clear")


if __name__ == "__main__":
    unittest.main()
