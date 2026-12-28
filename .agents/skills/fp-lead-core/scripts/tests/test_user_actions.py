import importlib.util
import json
import os
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

SCRIPT = Path(__file__).resolve().parents[1] / "user_actions.py"
spec = importlib.util.spec_from_file_location("user_actions", SCRIPT)
ua = importlib.util.module_from_spec(spec)
spec.loader.exec_module(ua)

HEADER = "# Epic lead state\n\nsession: s\nstatus: running\n\n"


def matter(mid="podpis", title="Podpis instalatora", todo="Wybierz „certyfikat”: źdźbło, żółć.",
           since="2026-12-20", blocks="Wydanie 1.0"):
    return (f"### {mid}: {title}\n\n- Co zrobić: {todo}\n- Dlaczego: Windows ostrzega.\n"
            f"- Od kiedy: {since}\n- Co blokuje: {blocks}\n\n")


def section(*matters):
    return "## Sprawy do użytkownika\n\n" + "".join(matters) + "## Dziennik\n\n- Co zrobić: to nie jest sprawa\n"


class UserActionsTest(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory(prefix="user actions ")  # a path with spaces
        self.addCleanup(tmp.cleanup)
        self.tmp = Path(tmp.name).resolve()
        self.root = self.tmp / "main checkout"
        subprocess.run(["git", "init", "-q", "-b", "master", str(self.root)], check=True)
        self.script = self.install(self.root)
        self.leads = self.root / ".leads"
        self.leads.mkdir()
        self.view = self.root / ua.VIEW_NAME

    def install(self, checkout):
        folder = checkout / "scripts"
        folder.mkdir()
        shutil.copy(SCRIPT.with_name("lead_state.py"), folder)
        return Path(shutil.copy(SCRIPT, folder))

    def write(self, name, text):
        (self.leads / name).write_bytes(text.encode("utf-8"))

    def run_script(self, *args, script=None):
        # A legacy code page for Python: the script itself must select UTF-8.
        p = subprocess.run([sys.executable, str(script or self.script), *args], capture_output=True, cwd=self.tmp,
                           env={**os.environ, "PYTHONIOENCODING": "cp1252", "PYTHONUTF8": "0"})
        self.assertEqual(p.returncode, 0, p.stderr.decode("utf-8", "replace"))
        return json.loads(p.stdout.decode("utf-8"))

    def test_view_has_each_matter_with_its_owner_oldest_first(self):
        self.write("epic-epic-osk-state.md", HEADER + section(matter()))
        self.write("program-state.md", HEADER + section(matter("trasa", "Trasa", since="2026-12-01")))
        self.write("4.2-ticket-state.md", HEADER + section(matter("bilet", "Bilet", since="2026-12-25")))
        self.write("backlog-state.md", HEADER + "phase: 1\n")
        out = self.run_script()
        self.assertEqual([(m["id"], m["owner"]) for m in out["matters"]],
                         [("trasa", "program"), ("podpis", "epic-osk"), ("bilet", "ticket-4.2")])
        self.assertEqual(out["problems"], [])
        text = self.view.read_bytes().decode("utf-8")
        self.assertIn("## Podpis instalatora\n\n- Id: podpis\n- Właściciel: epic-osk\n"
                      "- Co zrobić: Wybierz „certyfikat”: źdźbło, żółć.\n- Dlaczego: Windows ostrzega.\n"
                      "- Od kiedy: 2026-12-20\n- Co blokuje: Wydanie 1.0\n", text)
        self.assertNotIn("to nie jest sprawa", text)

    def test_resolved_matter_disappears_and_no_matter_says_so(self):
        self.write("program-state.md", HEADER + section(matter()))
        self.run_script()
        self.write("program-state.md", HEADER + section())
        self.assertEqual(self.run_script()["matters"], [])
        text = self.view.read_text(encoding="utf-8")
        self.assertNotIn("podpis", text)
        self.assertIn(ua.EMPTY, text)

    def test_missing_state_folder_gives_an_empty_view(self):
        self.leads.rmdir()
        self.assertEqual(self.run_script()["matters"], [])
        self.assertTrue(self.view.is_file())

    def test_steps_on_indented_lines_and_crlf(self):
        text = HEADER + section(matter(todo="\n  1. Otwórz sesję.\n  2. Odpowiedz."), matter("b", todo="Wybierz:\n  - A\n  - B"))
        self.write("program-state.md", text.replace("\n", "\r\n"))
        out = self.run_script()
        self.assertEqual(out["problems"], [])
        self.assertEqual(out["matters"][0]["todo"], "  1. Otwórz sesję.\n  2. Odpowiedz.")
        view = self.view.read_bytes().decode("utf-8")
        self.assertIn("- Co zrobić:\n  1. Otwórz sesję.\n  2. Odpowiedz.\n- Dlaczego:", view)
        self.assertIn("- Co zrobić: Wybierz:\n  - A\n  - B\n", view)

    def test_wrong_form_is_reported_and_stays_in_the_view(self):
        self.write("program-state.md", HEADER + section("### Bez id\n\n- Co zrobić: Coś.\nluźny tekst\n\n",
                                                        matter("data", since="20.12.2026")))
        self.write("backlog-state.md", HEADER + section(matter("data")))
        out = self.run_script()
        text = "\n".join(p["problem"] for p in out["problems"])
        for part in ("heading is not", "`Dlaczego` is missing", "luźny tekst", "not YYYY-MM-DD: 20.12.2026", "id data is also in"):
            self.assertIn(part, text)
        self.assertEqual(len(out["matters"]), 3)
        self.assertIn("## Bez id\n", self.view.read_text(encoding="utf-8"))

    def test_misspelt_section_heading_is_reported(self):
        self.write("program-state.md", HEADER + section(matter()).replace("użytkownika", "uzytkownika"))
        self.assertIn("## Sprawy do uzytkownika", self.run_script()["problems"][0]["problem"])

    def test_unresolved_state_folder_is_refused_and_keeps_the_view(self):
        self.view.write_text("old", encoding="utf-8")
        for value in ("{workflow.state_folder}", ""):
            p = subprocess.run([sys.executable, str(self.script), "--state-folder", value], capture_output=True)
            self.assertEqual(p.returncode, 1)
        self.assertEqual(self.view.read_text(encoding="utf-8"), "old")

    def test_a_worktree_uses_the_main_checkout(self):
        subprocess.run(["git", "-C", str(self.root), "-c", "user.email=t@example.invalid", "-c", "user.name=t",
                        "commit", "-q", "--allow-empty", "-m", "base"], check=True)
        wt = self.tmp / "a worktree"
        subprocess.run(["git", "-C", str(self.root), "worktree", "add", "-q", "-b", "wt", str(wt)], check=True)
        self.write("program-state.md", HEADER + section(matter()))
        out = self.run_script(script=self.install(wt))
        self.assertEqual(len(out["matters"]), 1)
        self.assertTrue(os.path.samefile(out["view"], self.view))
        self.assertFalse((wt / ua.VIEW_NAME).exists() or (wt / ".leads").exists())

    def test_runs_side_by_side_lose_no_matter(self):
        # Each writer changes its own state file, then runs the script, as a Lead does.
        code = ("import subprocess, sys; from pathlib import Path\n"
                "Path(sys.argv[2]).write_bytes(sys.stdin.buffer.read())\n"
                "sys.exit(subprocess.run([sys.executable, sys.argv[1]], stdout=subprocess.DEVNULL).returncode)\n")
        running = []
        for i in range(10):
            p = subprocess.Popen([sys.executable, "-c", code, str(self.script), str(self.leads / f"epic-e{i}-state.md")],
                                 stdin=subprocess.PIPE)
            p.stdin.write((HEADER + section(matter(f"sprawa-{i}"))).encode("utf-8"))
            p.stdin.close()
            running.append(p)
        self.assertEqual([p.wait() for p in running], [0] * 10)
        text = self.view.read_text(encoding="utf-8")
        for i in range(10):
            self.assertIn(f"- Id: sprawa-{i}\n", text)
        self.assertEqual(list(self.root.glob("*.tmp")), [])

    def test_a_live_lock_blocks_and_the_lock_of_a_dead_process_does_not(self):
        lock = self.leads / ua.LOCK_NAME
        code = ("import importlib.util, sys, time; from pathlib import Path\n"
                "s = importlib.util.spec_from_file_location('ua', sys.argv[1]); ua = importlib.util.module_from_spec(s)\n"
                "s.loader.exec_module(ua)\n"
                "with ua.locked(Path(sys.argv[2])):\n    print('locked', flush=True); time.sleep(60)\n")
        holder = subprocess.Popen([sys.executable, "-c", code, str(SCRIPT), str(lock)], stdout=subprocess.PIPE)
        try:
            self.assertEqual(holder.stdout.readline().strip(), b"locked")
            with self.assertRaises(SystemExit):
                with ua.locked(lock, timeout=0.2):
                    pass
        finally:
            holder.kill()
            holder.wait()
            holder.stdout.close()
        self.assertTrue(lock.exists())
        self.run_script()


if __name__ == "__main__":
    unittest.main()
