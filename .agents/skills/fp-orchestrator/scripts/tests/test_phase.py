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

    def phase(self) -> dict:
        status = self.write(self.root / "status.json", json.dumps(self.status))
        result = subprocess.run([sys.executable, str(SCRIPT), "--project-root", str(self.root), "--status-json", str(status),
                                 "--output-folder", str(self.out)], capture_output=True, text=True, encoding="utf-8", check=False)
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


if __name__ == "__main__":
    unittest.main()
