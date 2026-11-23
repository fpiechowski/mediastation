#!/usr/bin/env python3
# /// script
# requires-python = ">=3.11"
# ///
"""acceptance — the deterministic half of a guided acceptance session.

Log commands read JSON Lines logs (one object per line, an ISO-8601 UTC timestamp under --ts-key, a level
under --level-key) from every file matching --logs, sorted by timestamp. A window is [--since, --until):
`since` inclusive, `until` exclusive, `until` defaulting to now.

A SPEC selects log entries: comma-separated conditions, all of which must hold, with an optional count after
the last colon.
  path=value    the value at the dotted path equals value (bool as true/false, null as null)
  path!=value   the value differs or the path is absent
  path~=text    the value contains text (e.g. a commit in a version string)
  path          the path is present
  ...:N  ...:>=N  ...:<=N  ...:N-M   how many matching entries the window must hold (default >=1)
Example: "msg=action,data.kind=home,data.source=remote:1"

Commands:
  mark        print the current UTC time to use as --since
  launch      start an executable detached, mark the time, optionally wait for a ready entry
  focus       bring a process's window to the foreground and verify it (Windows)
  close       post WM_CLOSE to a process's windows and wait for it to exit (Windows)
  foreground  report the foreground window, optionally whether it belongs to --pid (Windows)
  wait        show the user's step as a hint and poll the logs from --since until it is done (--for, or --steps
              one hint after another), or --timeout; --say narrates; --countdown and --beep are the legacy cues
  press       the presenter presses keys in the app, shown as a hint; refuses unless --to owns the foreground
  say         narrate a line: its transcript on the overlay, revealed in step with the voice (--voice)
  banner      title of the feature being shown; hint, a card pointing at an element; ask, a question card;
  flash       a done or missed burst
  overlay     start/stop/clear the tutorial overlay: topmost, never activated, click-through, hidden from capture (Windows)
  screenshot  capture the screen without the overlay, to find the fractions --rect and --point take
  check       assert a window: --expect counts, --forbid-level, --forbid-key, --ordered; an empty window fails
  inventory   list the messages and field paths the runs of one build wrote, to build SPECs from
  next        report the first empty row of a plan's results table (the last table whose first column is #),
              that row's scenario cells, and problems with the plan's structure
  fill        write one row of that table, from a saved check (--from-check) or a script's --exit-code;
              a filled row is never overwritten

row:ROW and row:ROW.until (with --plan) stand for the window `fill --from-check` recorded in that row's evidence.
  new-pass    append a fresh results table for a new pass over the plan
  meta        set keys in a plan's YAML frontmatter

Output: one JSON object on stdout. Exit codes: 0 found, passed or done; 1 not found or failed (the JSON
says why); 2 a usage or environment error, with a one-line reason on stderr.
"""

from __future__ import annotations

import argparse
import glob
import json
import os
import re
import subprocess
import sys
import time
from dataclasses import dataclass, field
from datetime import datetime, timedelta, timezone
from pathlib import Path


class ScriptError(Exception):
    """A failure the user can act on. Its message is the one line printed on exit."""


# ---------------------------------------------------------------------------
# Time and log reading
# ---------------------------------------------------------------------------


def now_utc() -> datetime:
    return datetime.now(timezone.utc)


def iso(moment: datetime) -> str:
    return moment.astimezone(timezone.utc).isoformat(timespec="milliseconds").replace("+00:00", "Z")


def parse_ts(value: object) -> datetime | None:
    if not isinstance(value, str) or not value:
        return None
    try:
        moment = datetime.fromisoformat(value.replace("Z", "+00:00"))
    except ValueError:
        return None
    if moment.tzinfo is None:
        moment = moment.replace(tzinfo=timezone.utc)
    return moment


def parse_moment(value: str, option: str) -> datetime:
    moment = parse_ts(value)
    if moment is None:
        raise ScriptError(f"{option} is not an ISO-8601 time: {value}")
    return moment


@dataclass
class Entry:
    ts: datetime
    data: dict
    raw: str
    file: str


def log_files(pattern: str) -> list[str]:
    expanded = os.path.expanduser(os.path.expandvars(pattern))
    return sorted(glob.glob(expanded))


def read_log(pattern: str, ts_key: str) -> tuple[list[Entry], dict[str, int]]:
    """Every parseable entry, sorted, and per file the count of lines skipped as unparseable."""
    files = log_files(pattern)
    if not files:
        raise ScriptError(f"no log file matches {pattern}")
    entries: list[Entry] = []
    skipped: dict[str, int] = {}
    for file in files:
        # The application may be writing; Python's open() shares read and write, and a torn last line is skipped.
        with open(file, encoding="utf-8-sig", errors="replace") as handle:
            for line in handle:
                line = line.strip()
                if not line:
                    continue
                try:
                    data = json.loads(line)
                except json.JSONDecodeError:
                    data = None
                ts = parse_ts(data.get(ts_key)) if isinstance(data, dict) else None
                if ts is None:
                    skipped[file] = skipped.get(file, 0) + 1
                    continue
                entries.append(Entry(ts, data, line, file))
    if not entries and skipped:
        # A wrong --ts-key or a non-JSON log would otherwise read as an empty, passing window.
        raise ScriptError(f"{sum(skipped.values())} lines in {len(skipped)} file(s), none with a parseable '{ts_key}'")
    entries.sort(key=lambda entry: entry.ts)
    return entries, skipped


def read_entries(pattern: str, ts_key: str) -> list[Entry]:
    return read_log(pattern, ts_key)[0]


def window(entries: list[Entry], since: datetime, until: datetime | None) -> list[Entry]:
    return [entry for entry in entries if entry.ts >= since and (until is None or entry.ts < until)]


# ---------------------------------------------------------------------------
# SPEC matching
# ---------------------------------------------------------------------------

COUNT = re.compile(r"^(?:(\d+)|>=(\d+)|<=(\d+)|(\d+)-(\d+))$")
MISSING = object()


@dataclass
class Spec:
    text: str
    conditions: list[tuple[str, str, str | None]]
    low: int = 1
    high: int | None = None
    explicit_count: bool = False

    def want(self) -> str:
        if self.high is None:
            return f">={self.low}"
        if self.low == self.high:
            return str(self.low)
        if self.low == 0:
            return f"<={self.high}"
        return f"{self.low}-{self.high}"

    def count_ok(self, count: int) -> bool:
        return count >= self.low and (self.high is None or count <= self.high)


def parse_spec(text: str) -> Spec:
    body, low, high, explicit = text, 1, None, False
    head, sep, tail = text.rpartition(":")
    if sep and COUNT.match(tail.strip()):
        match = COUNT.match(tail.strip())
        assert match is not None
        exact, at_least, at_most, range_low, range_high = match.groups()
        if exact is not None:
            low = high = int(exact)
        elif at_least is not None:
            low = int(at_least)
        elif at_most is not None:
            low, high = 0, int(at_most)
        else:
            low, high = int(range_low), int(range_high)
            if low > high:
                raise ScriptError(f"count range is reversed in {text}")
        body, explicit = head, True
    conditions: list[tuple[str, str, str | None]] = []
    for part in body.split(","):
        part = part.strip()
        if not part:
            continue
        if "!=" in part:
            path, value = part.split("!=", 1)
            conditions.append((path.strip(), "!=", value.strip()))
        elif "~=" in part:
            path, value = part.split("~=", 1)
            conditions.append((path.strip(), "~=", value.strip()))
        elif "=" in part:
            path, value = part.split("=", 1)
            conditions.append((path.strip(), "=", value.strip()))
        else:
            conditions.append((part, "exists", None))
    if not conditions:
        raise ScriptError(f"spec has no condition: {text}")
    return Spec(text, conditions, low, high, explicit)


def lookup(data: object, path: str) -> object:
    current = data
    for key in path.split("."):
        if isinstance(current, dict) and key in current:
            current = current[key]
        else:
            return MISSING
    return current


def render(value: object) -> str:
    if value is MISSING:
        return "(none)"
    if value is True:
        return "true"
    if value is False:
        return "false"
    if value is None:
        return "null"
    if isinstance(value, float) and value.is_integer():
        return str(int(value))
    if isinstance(value, (dict, list)):
        return json.dumps(value, ensure_ascii=False, separators=(",", ":"))
    return str(value)


def matches(spec: Spec, data: dict) -> bool:
    for path, op, value in spec.conditions:
        found = lookup(data, path)
        if op == "exists":
            if found is MISSING:
                return False
        elif op == "=":
            if found is MISSING or render(found) != value:
                return False
        elif op == "~=":
            if found is MISSING or value not in render(found):
                return False
        elif found is not MISSING and render(found) == value:
            return False
    return True


def has_key(data: object, names: set[str]) -> list[str]:
    hits: list[str] = []
    if isinstance(data, dict):
        for key, value in data.items():
            if key in names:
                hits.append(key)
            hits.extend(has_key(value, names))
    elif isinstance(data, list):
        for item in data:
            hits.extend(has_key(item, names))
    return hits


def split_list(values: list[str] | None) -> list[str]:
    return [item.strip() for value in values or [] for item in value.split(",") if item.strip()]


# ---------------------------------------------------------------------------
# Log commands
# ---------------------------------------------------------------------------


def cmd_mark(args: argparse.Namespace) -> tuple[int, dict]:
    return 0, {"mark": iso(now_utc())}


def cmd_check(args: argparse.Namespace) -> tuple[int, dict]:
    if args.out:
        # A check that errors must not leave the previous row's verdict behind for fill --from-check.
        Path(args.out).unlink(missing_ok=True)
    since = resolve_moment(args.since, "--since", args.plan)
    until = resolve_moment(args.until, "--until", args.plan) if args.until else now_utc()
    specs = [parse_spec(text) for text in args.expect or []]
    allows = [parse_spec(text) for text in args.allow or []]
    levels = {level.lower() for level in split_list(args.forbid_level)}
    keys = set(split_list(args.forbid_key))
    if not specs and not levels and not keys:
        raise ScriptError("nothing to check: give --expect, --forbid-level or --forbid-key")

    all_entries, skipped = read_log(args.logs, args.ts_key)
    entries = window(all_entries, since, until)
    result: dict = {
        "window": {"since": iso(since), "until": iso(until)},
        "files": sorted({entry.file for entry in entries}),
        "entries": len(entries),
        "skipped_lines": skipped,
        "assertion": {"expect": args.expect or [], "allow": args.allow or [], "forbid_level": sorted(levels),
                      "forbid_key": sorted(keys), "ordered": args.ordered, "allow_empty": args.allow_empty},
        "expects": [],
    }
    # A window the app wrote nothing into passes every forbid and every :0, so it fails unless that is the point.
    ok = bool(entries) or args.allow_empty
    if not entries:
        result["empty_window"] = True
    first_index: list[int | None] = []
    for spec in specs:
        hits = [index for index, entry in enumerate(entries) if matches(spec, entry.data)]
        passed = spec.count_ok(len(hits))
        ok &= passed
        first_index.append(hits[0] if hits else None)
        result["expects"].append({
            "spec": spec.text,
            "want": spec.want(),
            "count": len(hits),
            "ok": passed,
            "lines": [entries[index].raw for index in hits[: args.max_lines]],
        })

    if levels:
        bad = [
            entry for entry in entries
            if render(lookup(entry.data, args.level_key)).lower() in levels
            and not any(matches(allow, entry.data) for allow in allows)
        ]
        allowed = [
            entry for entry in entries
            if render(lookup(entry.data, args.level_key)).lower() in levels
            and any(matches(allow, entry.data) for allow in allows)
        ]
        ok &= not bad
        result["forbidden_levels"] = {
            "levels": sorted(levels),
            "allowed": [allow.text for allow in allows],
            "count": len(bad),
            "allowed_count": len(allowed),
            "ok": not bad,
            "lines": [entry.raw for entry in bad[: args.max_lines]],
        }

    if keys:
        bad_keys = [(entry, has_key(entry.data, keys)) for entry in entries]
        bad_keys = [(entry, hits) for entry, hits in bad_keys if hits]
        ok &= not bad_keys
        result["forbidden_keys"] = {
            "keys": sorted(keys),
            "count": len(bad_keys),
            "ok": not bad_keys,
            "lines": [entry.raw for entry, _ in bad_keys[: args.max_lines]],
        }

    if args.ordered:
        present = [(spec.text, index) for spec, index in zip(specs, first_index) if index is not None]
        in_order = all(earlier[1] < later[1] for earlier, later in zip(present, present[1:]))
        ok &= in_order
        result["order"] = {"ok": in_order, "first_seen": [text for text, _ in sorted(present, key=lambda item: item[1])]}

    result["verdict"] = "pass" if ok else "fail"
    if args.out:
        Path(args.out).write_text(json.dumps(result, ensure_ascii=False, indent=2), encoding="utf-8")
    return (0 if ok else 1), result


def leaf_paths(value: object, prefix: str = "") -> list[str]:
    if isinstance(value, dict) and value:
        return [path for key, item in value.items() for path in leaf_paths(item, f"{prefix}{key}.")]
    return [prefix[:-1]] if prefix else []


def cmd_inventory(args: argparse.Namespace) -> tuple[int, dict]:
    """What the build under test writes: the messages, levels and field paths in the runs whose start names it."""
    entries, skipped = read_log(args.logs, args.ts_key)
    start = parse_spec(args.start)
    runs: list[list[Entry]] = []
    versions: list[str] = []
    current: list[Entry] | None = None
    for entry in entries:
        if matches(start, entry.data):
            version = render(lookup(entry.data, args.version_path))
            versions.append(version)
            current = [entry] if args.version_contains in version else None
            if current is not None:
                runs.append(current)
        elif current is not None:
            current.append(entry)
    if not runs:
        recent = list(dict.fromkeys(reversed(versions)))[:5]
        return 1, {"runs": 0, "reason": f"no {args.start} with {args.version_path} containing {args.version_contains}", "recent_versions": recent}
    messages: dict[str, dict] = {}
    for run in runs:
        for entry in run:
            name = render(lookup(entry.data, args.msg_key))
            info = messages.setdefault(name, {"count": 0, "levels": set(), "paths": set()})
            info["count"] += 1
            info["levels"].add(render(lookup(entry.data, args.level_key)))
            info["paths"].update(path for path in leaf_paths(entry.data) if path not in {args.ts_key, args.msg_key, args.level_key})
    return 0, {
        "runs": [{"start": iso(run[0].ts), "entries": len(run)} for run in runs],
        "skipped_lines": skipped,
        "messages": {name: {"count": info["count"], "levels": sorted(info["levels"]), "paths": sorted(info["paths"])}
                     for name, info in sorted(messages.items())},
    }


CUES = {"tick": [(660, 120)], "go": [(880, 450)], "found": [(1320, 120), (1760, 160)], "timeout": [(330, 700)]}


def cue(kind: str, enabled: bool) -> str | None:
    """Play a cue; return why it could not sound, so a silent channel is reported rather than raised."""
    # The user may face a full-screen app, not the terminal, so sound is the only cue they get.
    if not enabled:
        return None
    if sys.platform != "win32":
        return "sound cues need Windows"
    import winsound

    try:
        for frequency, duration in CUES[kind]:
            winsound.Beep(frequency, duration)
    except RuntimeError as error:
        return f"beep failed: {error}"
    return None


# ---------------------------------------------------------------------------
# Overlay, voice and hints: the channel to a user facing a full-screen app instead of the conversation
# ---------------------------------------------------------------------------

OVERLAY_STATE = Path(os.environ.get("TEMP", "/tmp")) / "fp-acceptance-overlay.json"
OVERLAY_ACK = OVERLAY_STATE.with_suffix(".ack.json")
OVERLAY_LOG = OVERLAY_STATE.with_suffix(".log")
OVERLAY_HOST = Path(__file__).resolve().parent / "overlay" / "overlay.ps1"
SCENE_PARTS = ("banner", "narration", "hint", "flash", "ask", "countdown")
REGIONS = ("top-left", "top", "top-right", "left", "center", "right", "bottom-left", "bottom", "bottom-right")

# Words the overlay itself shows around the agent's text, in the user's language.
LABELS = {
    "en": {"you": "Your turn", "demo": "Watch", "speaker": "Presenter", "waiting": "waiting for your press", "step": "step {0} of {1}",
           "done": "Done", "missed": "No press seen", "ask": "Your verdict", "answer": "Answer in the conversation"},
    "pl": {"you": "Twoja kolej", "demo": "Pokazuję", "speaker": "Prezenter", "waiting": "czekam na naciśnięcie", "step": "krok {0} z {1}",
           "done": "Gotowe", "missed": "Nie widzę naciśnięcia", "ask": "Twoja ocena", "answer": "Odpowiedz w rozmowie (telefon albo drugi ekran)"},
}


def read_state() -> dict:
    try:
        return json.loads(OVERLAY_STATE.read_text(encoding="utf-8"))
    except (OSError, json.JSONDecodeError):
        return {}


def write_state(state: dict) -> None:
    temporary = OVERLAY_STATE.with_suffix(f".{os.getpid()}.tmp")
    temporary.write_text(json.dumps(state, ensure_ascii=False), encoding="utf-8")
    for _ in range(50):
        try:
            os.replace(temporary, OVERLAY_STATE)
            return
        except PermissionError:
            time.sleep(0.02)  # the overlay is reading the file this instant
    temporary.unlink(missing_ok=True)
    raise ScriptError(f"cannot replace {OVERLAY_STATE}: the overlay keeps it open")


def read_ack() -> dict:
    for _ in range(10):
        try:
            return json.loads(OVERLAY_ACK.read_text(encoding="utf-8-sig"))
        except FileNotFoundError:
            return {}
        except (OSError, json.JSONDecodeError):
            time.sleep(0.02)  # the overlay is replacing the file this instant
    return {}


def pid_alive(pid: int) -> bool:
    if not pid:
        return False
    if sys.platform != "win32":
        try:
            os.kill(pid, 0)
            return True
        except OSError:
            return False
    import ctypes

    kernel32 = ctypes.WinDLL("kernel32", use_last_error=True)
    kernel32.OpenProcess.restype = ctypes.c_void_p
    handle = kernel32.OpenProcess(SYNCHRONIZE, False, pid)
    if not handle:
        return False
    try:
        return kernel32.WaitForSingleObject(ctypes.c_void_p(handle), 0) != WAIT_OBJECT_0
    finally:
        kernel32.CloseHandle(ctypes.c_void_p(handle))


def overlay_running() -> bool:
    # The overlay acknowledges its own pid; a pid alone may since belong to another process.
    pid = int(read_state().get("pid") or 0)
    return bool(pid) and read_ack().get("pid") == pid and pid_alive(pid)


def scene(**changes: object) -> bool:
    """Set parts of the overlay's scene; a dict part gets a fresh id, None clears it. False when no overlay runs."""
    if not overlay_running():
        return False
    state = read_state()
    state["seq"] = int(state.get("seq") or 0) + 1
    for name, value in changes.items():
        if isinstance(value, dict):
            value = {"id": state["seq"], "rev": 0, **value}
        state[name] = value
    write_state(state)
    return True


def revise(name: str, **fields: object) -> bool:
    """Update the part on screen in place (same id, next rev): an active key, a step's status."""
    if not overlay_running():
        return False
    state = read_state()
    part = state.get(name)
    if not isinstance(part, dict):
        return False
    part.update(fields, rev=int(part.get("rev") or 0) + 1)
    write_state(state)
    return True


def anchor(rect: str | None = None, point: str | None = None, region: str | None = None) -> dict:
    """Where a hint points: --rect x,y,w,h or --point x,y in fractions of the screen, or a named --region."""
    def fractions(text: str, count: int, option: str) -> list[float]:
        try:
            values = [float(item) for item in text.split(",")]
        except ValueError as error:
            raise ScriptError(f"{option} takes {count} comma-separated numbers: {text}") from error
        if len(values) != count or not all(0 <= value <= 1 for value in values):
            raise ScriptError(f"{option} takes {count} fractions of the screen between 0 and 1 (from `screenshot`): {text}")
        return values

    if rect and point:
        raise ScriptError("give --rect or --point, not both")
    if region and region not in REGIONS:
        raise ScriptError(f"--region is one of {', '.join(REGIONS)}")
    result: dict = {}
    if rect:
        result["rect"] = fractions(rect, 4, "--rect")
    if point:
        result["point"] = fractions(point, 2, "--point")
    if region:
        result["region"] = region
    return result


def key_labels(text: str | None) -> list[str]:
    return [item.strip() for item in (text or "").split(",") if item.strip()]


SPEAK = (
    "Add-Type -AssemblyName System.Speech; $s = New-Object System.Speech.Synthesis.SpeechSynthesizer; "
    "$v = $s.GetInstalledVoices() | Where-Object { $_.Enabled -and ($_.VoiceInfo.Culture.Name -eq $env:FPA_VOICE "
    "-or $_.VoiceInfo.Name -eq $env:FPA_VOICE) } | Select-Object -First 1; "
    "if (-not $v) { exit 3 }; $s.SelectVoice($v.VoiceInfo.Name); $s.Speak($env:FPA_TEXT)"
)


def speak_without_overlay(text: str, voice: str) -> dict:
    if sys.platform != "win32":
        return {"spoken": False, "reason": "speech needs Windows"}
    env = dict(os.environ, FPA_TEXT=text, FPA_VOICE=voice)
    code = subprocess.run(["powershell", "-NoProfile", "-NonInteractive", "-Command", SPEAK], env=env,
                          capture_output=True, check=False, creationflags=subprocess.CREATE_NO_WINDOW).returncode
    if code == 0:
        return {"spoken": True}
    return {"spoken": False, "reason": f"no installed voice matches {voice}" if code == 3 else f"speech failed with exit {code}"}


def narration_ack(narration_id: int, timeout: float) -> dict:
    deadline = time.monotonic() + timeout
    while time.monotonic() < deadline:
        ack = read_ack()
        if str(ack.get("narration")) == str(narration_id):
            return ack
        if not overlay_running():
            return {"reason": "the overlay exited while narrating"}
        time.sleep(0.1)
    return {"reason": f"no end of narration within {timeout:.0f}s"}


def say(text: str, voice: str | None, hold: float = 6, place: dict | None = None, wait: bool = True) -> dict:
    """Narrate a line: the overlay shows its transcript and speaks it; without an overlay only the voice remains."""
    if not overlay_running():
        result: dict = {"captioned": False, "spoken": False}
        if voice:
            result.update(speak_without_overlay(text, voice))
        return result
    scene(narration={"text": text, "voice": voice, "hold": hold, **(place or {})})
    narration_id = read_state()["narration"]["id"]
    result = {"captioned": True, "spoken": None, "narration": narration_id}
    if wait:
        # Polish speech runs at about 13 characters a second; the margin covers a slow voice and the overlay's start.
        ack = narration_ack(narration_id, 10 + len(text) / 6)
        result["spoken"] = bool(ack.get("spoken"))
        if ack.get("reason"):
            result["reason"] = ack["reason"]
    return result


def cmd_say(args: argparse.Namespace) -> tuple[int, dict]:
    if args.clear:
        return (0 if scene(narration=None) else 1), {"cleared": overlay_running()}
    if not args.text:
        raise ScriptError("say needs the text, or --clear")
    result = say(args.text, args.voice, args.hold, anchor(args.rect, args.point, args.region))
    ok = result["captioned"] or result["spoken"]
    if not ok and "reason" not in result:
        result["reason"] = "no overlay is running and no --voice was given"
    return (0 if ok else 1), result


def scene_result(shown: bool, **result: object) -> tuple[int, dict]:
    if not shown:
        return 1, {"shown": False, "reason": "no overlay is running; start it with `overlay start`"}
    return 0, {"shown": True, **result}


def cmd_banner(args: argparse.Namespace) -> tuple[int, dict]:
    if args.clear or not args.title:
        return scene_result(scene(banner=None), cleared=True)
    return scene_result(scene(banner={"title": args.title, "kicker": args.kicker}))


def hint_part(args: argparse.Namespace, actor: str, text: str | None = None, keys: list[str] | None = None) -> dict:
    part: dict = {"actor": actor, "text": text if text is not None else args.text, "keys": keys if keys is not None else key_labels(args.keys),
                  "status": "waiting", "active": -1, **anchor(args.rect, args.point, args.region)}
    if getattr(args, "step", None):
        match = re.fullmatch(r"(\d+)/(\d+)", args.step)
        if not match or not 1 <= int(match.group(1)) <= int(match.group(2)):
            raise ScriptError(f"--step is i/n, e.g. 2/3: {args.step}")
        part["step"] = [int(match.group(1)), int(match.group(2))]
    if getattr(args, "no_dim", False):
        part["nodim"] = True
    return part


def cmd_hint(args: argparse.Namespace) -> tuple[int, dict]:
    if args.clear or not args.text:
        return scene_result(scene(hint=None), cleared=True)
    return scene_result(scene(hint=hint_part(args, args.actor)))


def cmd_ask(args: argparse.Namespace) -> tuple[int, dict]:
    if args.clear or not args.text:
        return scene_result(scene(ask=None), cleared=True)
    return scene_result(scene(ask={"text": args.text, "options": args.option or [], **anchor(region=args.region)}))


def cmd_flash(args: argparse.Namespace) -> tuple[int, dict]:
    return scene_result(scene(flash={"kind": args.kind, "text": args.text, **anchor(args.rect, args.point)}))


def cmd_overlay(args: argparse.Namespace) -> tuple[int, dict]:
    if args.action == "status":
        result = {"running": overlay_running(), "state": str(OVERLAY_STATE)}
        if OVERLAY_LOG.exists() and OVERLAY_LOG.stat().st_size:
            result["log"] = str(OVERLAY_LOG)  # errors the overlay survived, or why it exited
        return 0, result
    if args.action == "clear":
        return scene_result(scene(**{name: None for name in SCENE_PARTS}), cleared=True)
    if args.action == "stop":
        if not overlay_running():
            return 0, {"running": False, "stopped": False}
        state = read_state()
        state["stop"] = True
        write_state(state)
        deadline = time.monotonic() + 5
        while time.monotonic() < deadline and overlay_running():
            time.sleep(0.1)
        if overlay_running():
            return 1, {"running": True, "reason": "the overlay is still up after 5s"}
        return 0, {"running": False, "stopped": True}
    if sys.platform != "win32":
        raise ScriptError("the overlay needs Windows")
    if overlay_running():
        state = read_state()
        state.update(labels=LABELS[args.lang], capturable=args.capturable)
        write_state(state)
        return 0, {"running": True, "pid": state.get("pid"), "already": True}
    OVERLAY_ACK.unlink(missing_ok=True)
    if OVERLAY_LOG.exists():
        # Keep what the last overlay logged: it may say why it is gone.
        os.replace(OVERLAY_LOG, OVERLAY_LOG.with_suffix(".prev.log"))
    write_state({"pid": 0, "seq": 0, "stop": False, "labels": LABELS[args.lang], "capturable": args.capturable})
    # Windows PowerShell hosts WPF and System.Speech; CREATE_NO_WINDOW keeps a console from taking the foreground.
    command = ["powershell.exe", "-NoProfile", "-NonInteractive", "-Sta", "-ExecutionPolicy", "Bypass", "-File", str(OVERLAY_HOST),
               "-State", str(OVERLAY_STATE), "-Ack", str(OVERLAY_ACK), "-Log", str(OVERLAY_LOG)]
    flags = subprocess.CREATE_NO_WINDOW | subprocess.CREATE_NEW_PROCESS_GROUP
    try:
        process = subprocess.Popen(command, stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
                                   creationflags=flags | subprocess.CREATE_BREAKAWAY_FROM_JOB)
    except OSError:
        process = subprocess.Popen(command, stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, creationflags=flags)
    state = read_state()
    state["pid"] = process.pid
    write_state(state)
    # The first start after a change compiles the overlay, which takes a few seconds.
    deadline = time.monotonic() + args.timeout
    while time.monotonic() < deadline:
        if read_ack().get("ready"):
            return 0, {"running": True, "pid": process.pid}
        if process.poll() is not None:
            break
        time.sleep(0.2)
    log = OVERLAY_LOG.read_text(encoding="utf-8-sig", errors="replace").strip() if OVERLAY_LOG.exists() else ""
    log = "\n".join(line for line in log.splitlines() if line.strip())
    if process.poll() is None:
        process.kill()
    return 1, {"running": False, "pid": process.pid, "reason": log.splitlines()[0] if log else f"the overlay was not ready within {args.timeout}s",
               "log": str(OVERLAY_LOG) if log else None}


# ---------------------------------------------------------------------------
# Screenshot: where on screen a hint should point
# ---------------------------------------------------------------------------


def png_bytes(width: int, height: int, bgra: bytes) -> bytes:
    import zlib

    rgb = bytearray(width * height * 3)
    rgb[0::3], rgb[1::3], rgb[2::3] = bgra[2::4], bgra[1::4], bgra[0::4]
    stride = width * 3
    raw = b"".join(b"\x00" + bytes(rgb[row * stride:(row + 1) * stride]) for row in range(height))

    def chunk(kind: bytes, data: bytes) -> bytes:
        return len(data).to_bytes(4, "big") + kind + data + zlib.crc32(kind + data).to_bytes(4, "big")

    header = width.to_bytes(4, "big") + height.to_bytes(4, "big") + bytes([8, 2, 0, 0, 0])
    return b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", header) + chunk(b"IDAT", zlib.compress(raw, 6)) + chunk(b"IEND", b"")


def cmd_screenshot(args: argparse.Namespace) -> tuple[int, dict]:
    ctypes, wintypes, user32, _, _ = win32()
    gdi32 = ctypes.WinDLL("gdi32", use_last_error=True)
    handle = ctypes.c_void_p
    user32.GetDC.restype = handle
    user32.GetDC.argtypes = [handle]
    user32.ReleaseDC.argtypes = [handle, handle]
    gdi32.CreateCompatibleDC.restype = handle
    gdi32.CreateCompatibleDC.argtypes = [handle]
    gdi32.CreateCompatibleBitmap.restype = handle
    gdi32.CreateCompatibleBitmap.argtypes = [handle, ctypes.c_int, ctypes.c_int]
    gdi32.SelectObject.restype = handle
    gdi32.SelectObject.argtypes = [handle, handle]
    gdi32.SetStretchBltMode.argtypes = [handle, ctypes.c_int]
    gdi32.StretchBlt.argtypes = [handle] + [ctypes.c_int] * 4 + [handle] + [ctypes.c_int] * 4 + [wintypes.DWORD]
    gdi32.GetDIBits.argtypes = [handle, handle, wintypes.UINT, wintypes.UINT, ctypes.c_void_p, ctypes.c_void_p, wintypes.UINT]
    gdi32.DeleteObject.argtypes = [handle]
    gdi32.DeleteDC.argtypes = [handle]
    if not 0.1 <= args.scale <= 1:
        raise ScriptError("--scale is between 0.1 and 1")
    user32.SetProcessDPIAware()
    width, height = user32.GetSystemMetrics(0), user32.GetSystemMetrics(1)
    out_w, out_h = max(1, round(width * args.scale)), max(1, round(height * args.scale))
    screen = user32.GetDC(None)
    memory = gdi32.CreateCompatibleDC(screen)
    bitmap = gdi32.CreateCompatibleBitmap(screen, out_w, out_h)
    try:
        gdi32.SelectObject(memory, bitmap)
        gdi32.SetStretchBltMode(memory, 4)  # HALFTONE
        # The overlay asks Windows to exclude it from capture, so the image shows the app alone.
        if not gdi32.StretchBlt(memory, 0, 0, out_w, out_h, screen, 0, 0, width, height, 0x00CC0020):
            raise ScriptError("the screen could not be copied (a locked or secure desktop?)")

        class BITMAPINFOHEADER(ctypes.Structure):
            _fields_ = [("biSize", wintypes.DWORD), ("biWidth", ctypes.c_long), ("biHeight", ctypes.c_long), ("biPlanes", wintypes.WORD),
                        ("biBitCount", wintypes.WORD), ("biCompression", wintypes.DWORD), ("biSizeImage", wintypes.DWORD),
                        ("biXPelsPerMeter", ctypes.c_long), ("biYPelsPerMeter", ctypes.c_long), ("biClrUsed", wintypes.DWORD), ("biClrImportant", wintypes.DWORD)]

        info = BITMAPINFOHEADER(biSize=ctypes.sizeof(BITMAPINFOHEADER), biWidth=out_w, biHeight=-out_h, biPlanes=1, biBitCount=32)
        buffer = ctypes.create_string_buffer(out_w * out_h * 4)
        if gdi32.GetDIBits(memory, bitmap, 0, out_h, buffer, ctypes.byref(info), 0) != out_h:
            raise ScriptError("the screen bitmap could not be read")
    finally:
        gdi32.DeleteObject(bitmap)
        gdi32.DeleteDC(memory)
        user32.ReleaseDC(None, screen)
    out = Path(args.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_bytes(png_bytes(out_w, out_h, buffer.raw))
    return 0, {"path": str(out.resolve()), "width": out_w, "height": out_h, "screen": [width, height],
               "anchors": "--rect x,y,w,h and --point x,y are fractions: pixel x / width, pixel y / height of this image"}


# ---------------------------------------------------------------------------
# Press: the presenter drives the app with injected keys (automatic presentation)
# ---------------------------------------------------------------------------

VK = {"left": 0x25, "up": 0x26, "right": 0x27, "down": 0x28, "enter": 0x0D, "return": 0x0D, "escape": 0x1B, "esc": 0x1B, "home": 0x24, "end": 0x23,
      "space": 0x20, "tab": 0x09, "backspace": 0x08, "delete": 0x2E, "insert": 0x2D, "pageup": 0x21, "pagedown": 0x22,
      "browserback": 0xA6, "browserhome": 0xAC, "playpause": 0xB3, "alt": 0x12, "ctrl": 0x11, "shift": 0x10, "win": 0x5B,
      **{f"f{n}": 0x6F + n for n in range(1, 13)}}
EXTENDED = {0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28, 0x2D, 0x2E, 0x5B, 0xA6, 0xAC, 0xB3}
GLYPHS = {"left": "←", "right": "→", "up": "↑", "down": "↓", "ok": "OK", "enter": "OK", "back": "Back", "escape": "Back", "home": "Home", "space": "Space"}


@dataclass
class Press:
    token: str
    keys: list[int]
    label: str
    repeat: int = 1
    hold_ms: int = 0


def parse_press(token: str, mapping: dict[str, str]) -> Press:
    """KEY[*N][@MS][=Label]: a key or a combination (alt+tab), N presses, held MS ms, the label the overlay shows."""
    text, _, label = token.partition("=")
    match = re.fullmatch(r"([A-Za-z0-9+_]+)(?:\*(\d+))?(?:@(\d+))?", text.strip())
    if not match:
        raise ScriptError(f"a key is KEY[*N][@MS][=Label], e.g. right*3 or ok@1500: {token}")
    name, repeat, hold = match.group(1).lower(), int(match.group(2) or 1), int(match.group(3) or 0)
    resolved = mapping.get(name, name)
    keys: list[int] = []
    for part in resolved.split("+"):
        part = part.strip().lower()
        if part in VK:
            keys.append(VK[part])
        elif re.fullmatch(r"0x[0-9a-f]{1,2}", part):
            keys.append(int(part, 16))
        elif len(part) == 1 and part.isalnum():
            keys.append(ord(part.upper()))
        else:
            raise ScriptError(f"unknown key '{part}' in {token}; use a name ({', '.join(sorted(VK))}), a letter, 0xNN, or --map ACTION=KEY")
    if not 1 <= repeat <= 50 or hold > 10000:
        raise ScriptError(f"{token}: at most 50 presses and 10000 ms of hold")
    shown = label.strip() or GLYPHS.get(name) or name.replace("+", " + ").title()
    if repeat > 1:
        shown += f" ×{repeat}"
    return Press(token, keys, shown, repeat, hold)


def press_mapping(items: list[str] | None) -> dict[str, str]:
    mapping: dict[str, str] = {}
    for item in split_list(items):
        action, sep, key = item.partition("=")
        if not sep or not action.strip() or not key.strip():
            raise ScriptError(f"--map takes ACTION=KEY: {item}")
        mapping[action.strip().lower()] = key.strip().lower()
    return mapping


def foreground_owner() -> tuple[int, str]:
    ctypes, wintypes, user32, kernel32, _ = win32()
    hwnd = user32.GetForegroundWindow()
    if not hwnd:
        return 0, ""
    pid = window_pid(user32, wintypes, ctypes, hwnd)
    return pid, process_name(ctypes, wintypes, kernel32, pid)


def send_keys(keys: list[int], hold_ms: int) -> None:
    ctypes, _, user32, _, _ = win32()
    user32.MapVirtualKeyW.argtypes = [ctypes.c_uint, ctypes.c_uint]
    for vk in keys:
        flags = 0x1 if vk in EXTENDED else 0
        user32.keybd_event(vk, user32.MapVirtualKeyW(vk, 0) & 0xFF, flags, None)
    time.sleep(max(hold_ms, 60) / 1000)
    for vk in reversed(keys):
        flags = (0x1 if vk in EXTENDED else 0) | 0x2
        user32.keybd_event(vk, user32.MapVirtualKeyW(vk, 0) & 0xFF, flags, None)


def cmd_press(args: argparse.Namespace) -> tuple[int, dict]:
    win32()
    presses = [parse_press(token, press_mapping(args.map)) for token in args.keys]
    targets = split_list(args.to)
    if not targets:
        raise ScriptError("--to names the pid or process the keys are for, e.g. --to 4242 --to msedge")

    def on_target() -> tuple[bool, int, str]:
        pid, name = foreground_owner()
        return any(target == str(pid) or target.lower() == name.lower() for target in targets), pid, name

    ok, pid, name = on_target()
    if not ok:
        # Injected keys go to whatever has the foreground; never type into the conversation or another app.
        return 1, {"pressed": [], "reason": f"the foreground is {name or '?'} (pid {pid}), not {', '.join(targets)}; nothing was pressed"}
    labels = [press.label for press in presses]
    hinted = scene(hint=hint_part(args, "demo", args.text or "", labels)) if args.text is not None or overlay_running() else False
    time.sleep(args.lead if hinted else 0)
    mark = now_utc()
    pressed: list[str] = []
    for index, press in enumerate(presses):
        if hinted:
            revise("hint", active=index)
        for count in range(press.repeat):
            ok, pid, name = on_target()
            if not ok:
                if hinted:
                    revise("hint", status="miss", active=index)
                return 1, {"mark": iso(mark), "pressed": pressed, "reason": f"the foreground moved to {name or '?'} (pid {pid}) before {press.token}; stopped"}
            send_keys(press.keys, press.hold_ms)
            if count < press.repeat - 1:
                time.sleep(args.repeat_gap)
        pressed.append(press.token)
        time.sleep(args.gap)
    if hinted:
        revise("hint", active=len(presses))
    return 0, {"mark": iso(mark), "until": iso(now_utc()), "pressed": pressed, "foreground": {"pid": pid, "process": name}, "hinted": hinted}


# ---------------------------------------------------------------------------
# Wait: the user's own press, shown as a hint and judged by the log
# ---------------------------------------------------------------------------


def load_steps(args: argparse.Namespace) -> list[dict]:
    """One step per hint: --steps FILE (a JSON list, each with `for`), or the --for SPECs as one step."""
    if not args.steps:
        if not args.for_:
            raise ScriptError("wait needs --for SPEC or --steps FILE")
        return [{"for": args.for_, "text": args.hint, "keys": key_labels(args.keys), **anchor(args.rect, args.point, args.region)}]
    if args.for_:
        raise ScriptError("give --for or --steps, not both: each step names its own `for`")
    try:
        steps = json.loads(Path(args.steps).read_text(encoding="utf-8-sig"))
    except (OSError, json.JSONDecodeError) as error:
        raise ScriptError(f"--steps {args.steps} is not a JSON list of steps: {error}") from error
    if not isinstance(steps, list) or not steps or not all(isinstance(step, dict) and step.get("for") for step in steps):
        raise ScriptError(f"--steps {args.steps}: a non-empty JSON list of objects, each with `for` (a SPEC or a list of SPECs)")
    loaded = []
    for step in steps:
        keys = step.get("keys") or []
        loaded.append({"for": [step["for"]] if isinstance(step["for"], str) else list(step["for"]), "text": step.get("text"),
                       "keys": key_labels(keys) if isinstance(keys, str) else [str(key) for key in keys], "done_text": step.get("done"),
                       **anchor(step.get("rect") and ",".join(map(str, step["rect"])), step.get("point") and ",".join(map(str, step["point"])), step.get("region"))})
    return loaded


def cmd_wait(args: argparse.Namespace) -> tuple[int, dict]:
    since = resolve_moment(args.since, "--since", args.plan)
    steps = load_steps(args)
    for step in steps:
        step["specs"] = [parse_spec(text) for text in step["for"]]
    delivered: dict = {"captioned": False, "spoken": False}
    narration = None
    if args.say:
        # With a countdown (legacy) the instruction is heard in full first; otherwise the hint and the voice run together.
        delivered = say(args.say, args.voice, wait=args.countdown > 0 or not overlay_running())
        narration = delivered.get("narration")
    sound_errors: list[str] = []
    for remaining in range(int(args.countdown), 0, -1):
        scene(countdown={"text": str(remaining)})
        sound_errors.append(cue("tick", args.beep) or "")
        time.sleep(0.88)
    if args.countdown > 0:
        scene(countdown={"text": "▶"})
    sound_errors.append(cue("go", args.beep) or "")
    delivered["beep"] = bool(args.beep) and not any(sound_errors)
    if any(sound_errors):
        delivered["beep_error"] = next(error for error in sound_errors if error)
    started = time.monotonic()
    after = since
    done: list[dict] = []
    for number, step in enumerate(steps, 1):
        # The narration's transcript already carries --say; the card shows only the step's own text and keys.
        text = step["text"] or ""
        part = {"actor": "user", "text": text, "keys": step["keys"], "status": "waiting", "active": -1,
                **{key: step[key] for key in ("rect", "point", "region") if key in step}}
        if len(steps) > 1:
            part["step"] = [number, len(steps)]
        if args.no_dim:
            part["nodim"] = True
        hinted = scene(hint=part, countdown=None) if (text or step["keys"]) else scene(countdown=None)
        delivered["hinted"] = delivered.get("hinted", False) or bool(hinted and (text or step["keys"]))
        deadline = time.monotonic() + args.timeout
        while True:
            entries = window(read_entries(args.logs, args.ts_key), after, None)
            found = {spec.text: [entry for entry in entries if matches(spec, entry.data)] for spec in step["specs"]}
            if all(found.values()):
                break
            if time.monotonic() >= deadline:
                revise("hint", status="miss")
                scene(flash={"kind": "miss"})
                cue("timeout", args.beep)
                if narration is not None and delivered.get("spoken") is None:
                    delivered["spoken"] = bool(read_ack().get("spoken")) if str(read_ack().get("narration")) == str(narration) else None
                return 1, {
                    "found": False,
                    "step": number,
                    "steps_done": done,
                    "waited_s": round(time.monotonic() - started, 1),
                    "missing": [text for text, hits in found.items() if not hits],
                    "seen": [entry.raw for entry in entries[-args.max_lines:]],
                    "cue": delivered,
                }
            time.sleep(args.poll)
        last = max(hits[0].ts for hits in found.values())
        done.append({"step": number, "first": iso(min(hits[0].ts for hits in found.values())), "lines": [hits[0].raw for hits in found.values()]})
        revise("hint", status="done")
        scene(flash={"kind": "done", "text": step.get("done_text")})
        cue("found", args.beep)
        # The next step looks only after this one's match, so one press never completes two steps.
        after = last + timedelta(microseconds=1)
        if number < len(steps):
            time.sleep(args.step_pause)
    # Settle so a second, unwanted entry from the same act lands before the caller checks the window.
    if args.settle > 0:
        time.sleep(args.settle)
    if narration is not None and delivered.get("spoken") is None:
        ack = read_ack()
        delivered["spoken"] = bool(ack.get("spoken")) if str(ack.get("narration")) == str(narration) else None
    first = min(parse_ts(step["first"]) for step in done)  # type: ignore[type-var]
    result = {
        "found": True,
        "waited_s": round(time.monotonic() - started, 1),
        "first": iso(first),  # type: ignore[arg-type]
        "until": iso(now_utc()),
        "lines": [line for step in done for line in step["lines"]],
        "cue": delivered,
    }
    if len(steps) > 1:
        result["steps"] = done
    return 0, result


# ---------------------------------------------------------------------------
# Process and window commands (Windows)
# ---------------------------------------------------------------------------


def win32():
    if sys.platform != "win32":
        raise ScriptError("this command needs Windows")
    import ctypes
    from ctypes import wintypes

    user32 = ctypes.WinDLL("user32", use_last_error=True)
    kernel32 = ctypes.WinDLL("kernel32", use_last_error=True)
    enum_proc = ctypes.WINFUNCTYPE(wintypes.BOOL, wintypes.HWND, wintypes.LPARAM)
    user32.EnumWindows.argtypes = [enum_proc, wintypes.LPARAM]
    user32.GetWindowThreadProcessId.argtypes = [wintypes.HWND, ctypes.POINTER(wintypes.DWORD)]
    user32.GetWindowThreadProcessId.restype = wintypes.DWORD
    user32.IsWindowVisible.argtypes = [wintypes.HWND]
    user32.PostMessageW.argtypes = [wintypes.HWND, wintypes.UINT, wintypes.WPARAM, wintypes.LPARAM]
    user32.GetForegroundWindow.restype = wintypes.HWND
    user32.GetWindowTextW.argtypes = [wintypes.HWND, wintypes.LPWSTR, ctypes.c_int]
    user32.GetClassNameW.argtypes = [wintypes.HWND, wintypes.LPWSTR, ctypes.c_int]
    user32.IsIconic.argtypes = [wintypes.HWND]
    user32.ShowWindow.argtypes = [wintypes.HWND, ctypes.c_int]
    user32.SetForegroundWindow.argtypes = [wintypes.HWND]
    user32.keybd_event.argtypes = [wintypes.BYTE, wintypes.BYTE, wintypes.DWORD, ctypes.c_void_p]
    kernel32.OpenProcess.argtypes = [wintypes.DWORD, wintypes.BOOL, wintypes.DWORD]
    kernel32.OpenProcess.restype = wintypes.HANDLE
    kernel32.WaitForSingleObject.argtypes = [wintypes.HANDLE, wintypes.DWORD]
    kernel32.WaitForSingleObject.restype = wintypes.DWORD
    kernel32.GetExitCodeProcess.argtypes = [wintypes.HANDLE, ctypes.POINTER(wintypes.DWORD)]
    kernel32.QueryFullProcessImageNameW.argtypes = [wintypes.HANDLE, wintypes.DWORD, wintypes.LPWSTR, ctypes.POINTER(wintypes.DWORD)]
    kernel32.CloseHandle.argtypes = [wintypes.HANDLE]
    kernel32.GetModuleHandleW.argtypes = [wintypes.LPCWSTR]
    kernel32.GetModuleHandleW.restype = wintypes.HMODULE
    return ctypes, wintypes, user32, kernel32, enum_proc


SYNCHRONIZE = 0x00100000
PROCESS_QUERY_LIMITED_INFORMATION = 0x1000
WM_CLOSE = 0x0010
WAIT_OBJECT_0 = 0


def window_pid(user32, wintypes, ctypes, hwnd) -> int:
    pid = wintypes.DWORD(0)
    user32.GetWindowThreadProcessId(hwnd, ctypes.byref(pid))
    return int(pid.value)


def window_text(user32, ctypes, hwnd, getter: str) -> str:
    buffer = ctypes.create_unicode_buffer(512)
    getattr(user32, getter)(hwnd, buffer, 512)
    return buffer.value


def process_name(ctypes, wintypes, kernel32, pid: int) -> str:
    handle = kernel32.OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, False, pid)
    if not handle:
        return ""
    try:
        buffer = ctypes.create_unicode_buffer(1024)
        size = wintypes.DWORD(1024)
        if kernel32.QueryFullProcessImageNameW(handle, 0, buffer, ctypes.byref(size)):
            return Path(buffer.value).stem
        return ""
    finally:
        kernel32.CloseHandle(handle)


def cmd_foreground(args: argparse.Namespace) -> tuple[int, dict]:
    ctypes, wintypes, user32, kernel32, _ = win32()
    hwnd = user32.GetForegroundWindow()
    if not hwnd:
        return 1, {"hwnd": None, "reason": "no foreground window"}
    pid = window_pid(user32, wintypes, ctypes, hwnd)
    result = {
        "hwnd": hex(hwnd),
        "pid": pid,
        "process": process_name(ctypes, wintypes, kernel32, pid),
        "title": window_text(user32, ctypes, hwnd, "GetWindowTextW"),
        "class": window_text(user32, ctypes, hwnd, "GetClassNameW"),
    }
    if args.pid is None:
        return 0, result
    result["is_pid"] = pid == args.pid
    return (0 if result["is_pid"] else 1), result


def process_windows(ctypes, wintypes, user32, enum_proc, pid: int) -> list[int]:
    windows: list[int] = []

    def collect(hwnd, _):
        if user32.IsWindowVisible(hwnd) and window_pid(user32, wintypes, ctypes, hwnd) == pid:
            windows.append(hwnd)
        return True

    user32.EnumWindows(enum_proc(collect), 0)
    return windows


def cmd_focus(args: argparse.Namespace) -> tuple[int, dict]:
    ctypes, wintypes, user32, kernel32, enum_proc = win32()
    windows = [hwnd for hwnd in process_windows(ctypes, wintypes, user32, enum_proc, args.pid)
               if window_text(user32, ctypes, hwnd, "GetWindowTextW")]
    if not windows:
        raise ScriptError(f"pid {args.pid} has no visible titled window")
    hwnd = windows[0]
    if user32.IsIconic(hwnd):
        user32.ShowWindow(hwnd, 9)
    # A process started from a terminal does not take the foreground by itself; Windows lets the caller hand it
    # over right after an Alt press.
    user32.keybd_event(0x12, 0, 0, None)
    user32.keybd_event(0x12, 0, 2, None)
    user32.SetForegroundWindow(hwnd)
    time.sleep(0.5)
    current = user32.GetForegroundWindow()
    on_top = bool(current) and window_pid(user32, wintypes, ctypes, current) == args.pid
    result = {"pid": args.pid, "hwnd": hex(hwnd), "title": window_text(user32, ctypes, hwnd, "GetWindowTextW"), "foreground": on_top}
    if not on_top:
        result["reason"] = "the window did not come to the foreground"
    return (0 if on_top else 1), result


def cmd_close(args: argparse.Namespace) -> tuple[int, dict]:
    ctypes, wintypes, user32, kernel32, enum_proc = win32()
    handle = kernel32.OpenProcess(SYNCHRONIZE | PROCESS_QUERY_LIMITED_INFORMATION, False, args.pid)
    if not handle:
        raise ScriptError(f"no running process with pid {args.pid}")
    try:
        windows = process_windows(ctypes, wintypes, user32, enum_proc, args.pid)
        for hwnd in windows:
            user32.PostMessageW(hwnd, WM_CLOSE, 0, 0)
        exited = kernel32.WaitForSingleObject(handle, int(args.timeout * 1000)) == WAIT_OBJECT_0
        exit_code = None
        code = wintypes.DWORD(0)
        if exited and kernel32.GetExitCodeProcess(handle, ctypes.byref(code)):
            exit_code = int(code.value)
    finally:
        kernel32.CloseHandle(handle)
    result = {"pid": args.pid, "windows": len(windows), "exited": exited, "exit_code": exit_code}
    if not exited:
        result["reason"] = f"still running after {args.timeout}s; nothing was killed"
    return (0 if exited else 1), result


def cmd_launch(args: argparse.Namespace) -> tuple[int, dict]:
    exe = Path(args.exe)
    if not exe.is_file():
        raise ScriptError(f"executable not found: {exe}")
    env = os.environ.copy()
    for pair in args.env or []:
        key, sep, value = pair.partition("=")
        if not sep or not key:
            raise ScriptError(f"--env needs KEY=VALUE: {pair}")
        env[key] = value
    for key in args.unset or []:
        env.pop(key, None)
    ready = parse_spec(args.ready) if args.ready else None
    mark = now_utc()
    process = start_detached([str(exe.resolve()), *(args.arg or [])], env, str(exe.resolve().parent))
    result: dict = {"pid": process.pid, "mark": iso(mark), "exe": str(exe.resolve()), "args": args.arg or []}
    if ready is None:
        return 0, result
    deadline = time.monotonic() + args.timeout
    log_error = None
    while time.monotonic() < deadline:
        code = process.poll()
        try:
            entries = window(read_entries(args.logs, args.ts_key), mark, None)
            log_error = None
        except ScriptError as error:
            entries, log_error = [], str(error)
        hits = [entry for entry in entries if matches(ready, entry.data)]
        if hits:
            result["ready"] = hits[0].raw
            return 0, result
        if code is not None:
            result.update(exited=True, exit_code=code, seen=[entry.raw for entry in entries[-args.max_lines:]])
            result["reason"] = f"process exited with {code} before {ready.text}"
            if log_error:
                result["log_error"] = log_error
            return 1, result
        time.sleep(0.25)
    # Point at the glob when no log was readable, not at the app.
    result["reason"] = log_error or f"no {ready.text} within {args.timeout}s; the process is still running"
    return 1, result


def start_detached(command: list[str], env: dict, cwd: str) -> subprocess.Popen:
    if sys.platform != "win32":
        return subprocess.Popen(command, env=env, cwd=cwd, stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL,
                                stderr=subprocess.DEVNULL, start_new_session=True)
    # Break away from the job of `uv run` and the agent's shell, which may kill the tree when they exit.
    flags = subprocess.DETACHED_PROCESS | subprocess.CREATE_NEW_PROCESS_GROUP
    try:
        return subprocess.Popen(command, env=env, cwd=cwd, stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL,
                                stderr=subprocess.DEVNULL, creationflags=flags | subprocess.CREATE_BREAKAWAY_FROM_JOB)
    except OSError:
        return subprocess.Popen(command, env=env, cwd=cwd, stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL,
                                stderr=subprocess.DEVNULL, creationflags=flags)


# ---------------------------------------------------------------------------
# Plan commands
# ---------------------------------------------------------------------------


def split_row(line: str) -> list[str]:
    body = line.strip()
    if body.startswith("|"):
        body = body[1:]
    if body.endswith("|") and not body.endswith("\\|"):
        body = body[:-1]
    cells = re.split(r"(?<!\\)\|", body)
    return [cell.strip() for cell in cells]


def is_separator(cells: list[str]) -> bool:
    return bool(cells) and all(re.fullmatch(r":?-{3,}:?", cell) for cell in cells)


@dataclass
class Table:
    start: int
    header: list[str]
    rows: list[tuple[int, list[str]]] = field(default_factory=list)


def find_tables(lines: list[str]) -> list[Table]:
    tables: list[Table] = []
    index = 0
    while index < len(lines):
        if lines[index].lstrip().startswith("|") and index + 1 < len(lines) and is_separator(split_row(lines[index + 1])):
            table = Table(index, split_row(lines[index]))
            index += 2
            while index < len(lines) and lines[index].lstrip().startswith("|"):
                table.rows.append((index, split_row(lines[index])))
                index += 1
            tables.append(table)
        else:
            index += 1
    return tables


def results_table(lines: list[str], plan: Path) -> Table:
    # The results table is the last one whose first column is `#`; columns are read by position, not by name,
    # so a plan in any language works: 1 id, 2 result, 3 evidence.
    candidates = [table for table in find_tables(lines) if table.header and table.header[0] == "#" and len(table.header) >= 3]
    if not candidates:
        raise ScriptError(f"no results table (first column '#', at least 3 columns) in {plan}")
    return candidates[-1]


def read_plan(path: str) -> tuple[Path, list[str]]:
    plan = Path(path)
    if not plan.is_file():
        raise ScriptError(f"plan not found: {plan}")
    return plan, plan.read_text(encoding="utf-8").splitlines()


def frontmatter(lines: list[str]) -> tuple[int, int] | None:
    if not lines or lines[0].strip() != "---":
        return None
    for index in range(1, len(lines)):
        if lines[index].strip() == "---":
            return 0, index
    return None


def front_value(lines: list[str], key: str) -> str | None:
    bounds = frontmatter(lines)
    if bounds is None:
        return None
    for line in lines[bounds[0] + 1: bounds[1]]:
        name, sep, value = line.partition(":")
        if sep and name.strip() == key:
            return value.strip()
    return None


ACTORS = {"agent", "agent-input", "user-hardware", "observation"}
# `row:S1`, not `@S1`: PowerShell reads an unquoted @name as splatting and passes nothing.
ROW_REF = re.compile(r"^row:([^.\s]+)(?:\.(since|until))?$")


def resolve_moment(value: str, option: str, plan_path: str | None) -> datetime:
    """An ISO time, or `row:S1` / `row:S1.until`: the window that `fill --from-check` recorded in that row's evidence."""
    ref = ROW_REF.match(value.strip())
    if not ref:
        return parse_moment(value, option)
    if not plan_path:
        raise ScriptError(f"{option} {value} names a row; give --plan")
    row, bound = ref.group(1), ref.group(2) or "since"
    plan, lines = read_plan(plan_path)
    rows = [cells for _, cells in results_table(lines, plan).rows if cells and (cells[0] == row or cells[0].startswith(f"{row} (rerun"))]
    if not rows:
        raise ScriptError(f"row {row} is not in the results table of {plan}")
    found = re.search(rf"\b{bound} (\d{{4}}-\d\d-\d\dT[\d:.]+Z)", rows[-1][2] if len(rows[-1]) > 2 else "")
    if not found:
        raise ScriptError(f"row {row} records no {bound} time (fill --from-check writes one)")
    return parse_moment(found.group(1), option)


PLAN_KEYS = ["epic", "type", "machine", "base_head", "created", "status"]
QUOTED_SPEC = re.compile(r"--(expect|for|allow|ready)[ =](\"[^\"]*\"|'[^']*')")


def row_problems(cells: list[str]) -> list[str]:
    """What keeps one row of a seven-column scenarios table from running as written."""
    row_id, actor = cells[0], cells[2] if len(cells) > 2 else ""
    assertion = cells[4].strip() if len(cells) > 4 else ""
    problems: list[str] = []
    if actor not in ACTORS:
        problems.append(f"{row_id}: Actor '{actor}' is not one of {', '.join(sorted(ACTORS))}")
    if actor != "observation" and assertion in {"", "—", "-"}:
        problems.append(f"{row_id}: no Assertion")
    # A check script that cues the user itself stands in for `wait --for`.
    if actor == "agent-input" and "press" not in assertion:
        problems.append(f"{row_id}: an agent-input row names no `press` keys")
    if actor == "user-hardware" and "--for" not in assertion and "--steps" not in assertion and not re.search(r"\.(ps1|py|sh|cmd|bat)\b", assertion):
        problems.append(f"{row_id}: a user-hardware row names no `wait --for` SPEC or `--steps` file")
    for _, quoted in QUOTED_SPEC.findall(assertion.replace("\\|", "|")):
        try:
            parse_spec(quoted[1:-1])
        except ScriptError as error:
            problems.append(f"{row_id}: {error}")
    return problems


def is_quick(lines: list[str]) -> bool:
    return (front_value(lines, "mode") or "").lower() == "quick"


def scenario_table(lines: list[str], plan: Path) -> Table | None:
    # The scenarios table is the first `#` table with at least five columns; preparation and results tables have three.
    # A quick plan's points table is the last such table above the results, since a quick pass may be appended
    # under an interactive plan whose scenarios table stays where it was.
    results = results_table(lines, plan)
    tables = [table for table in find_tables(lines)
              if table.header and table.header[0] == "#" and len(table.header) >= 5 and table.start != results.start]
    if is_quick(lines):
        above = [table for table in tables if table.start < results.start]
        return above[-1] if above else None
    return tables[0] if tables else None


def cmd_next(args: argparse.Namespace) -> tuple[int, dict]:
    plan, lines = read_plan(args.plan)
    table = results_table(lines, plan)
    filled = [cells[0] for _, cells in table.rows if len(cells) > 1 and cells[1]]
    empty = [cells[0] for _, cells in table.rows if len(cells) < 2 or not cells[1]]
    upcoming = empty[0] if empty else None
    scenarios = scenario_table(lines, plan)
    quick = is_quick(lines)
    problems: list[str] = []
    row: dict | list | None = None
    if scenarios is None:
        problems.append("no points table (first column '#', five or more columns) above the results table" if quick
                        else "no scenarios table (first column '#', five or more columns)")
    else:
        header = scenarios.header
        if quick:
            pass  # A quick plan's points carry no Actor or Assertion: the user tests and judges them alone.
        elif len(header) < 7:
            problems.append(f"the scenarios table has {len(header)} columns, without Actor and Assertion: derive both at each announcement")
        else:
            for _, cells in scenarios.rows:
                problems += row_problems(cells)
        result_ids = {cells[0] for _, cells in table.rows if cells}
        problems += [f"{cells[0]} has no row in the results table" for _, cells in scenarios.rows if cells and cells[0] not in result_ids]
        known = {cells[0] for _, cells in scenarios.rows if cells}
        steps = {cells[0].split(".")[0] for other in find_tables(lines) if other.header and other.header[0] == "#"
                 and other.start not in {table.start, scenarios.start} for _, cells in other.rows if cells}
        problems += [f"results row {row_id} has no scenario or preparation step" for row_id in result_ids
                     if " (rerun" not in row_id and row_id not in known | steps]
    missing_keys = [key for key in PLAN_KEYS if front_value(lines, key) is None]
    if missing_keys:
        problems.append(f"frontmatter lacks {', '.join(missing_keys)}")
    if scenarios is not None:
        for _, cells in scenarios.rows:
            if cells and cells[0] == upcoming:
                row = dict(zip(scenarios.header, cells))
    if row is None and upcoming:
        # A preparation row such as P0 stands for its steps P0.1, P0.2, ...
        steps = [dict(zip(other.header, cells)) for other in find_tables(lines)
                 if other.header and other.header[0] == "#" and other.start != table.start
                 for _, cells in other.rows if cells and cells[0].startswith(f"{upcoming}.")]
        row = steps or None
    result = {
        "plan": str(plan),
        "status": front_value(lines, "status"),
        "next": upcoming,
        "row": row,
        "filled": filled,
        "empty": empty,
        "problems": problems,
    }
    return 0, result


def cell(text: str) -> str:
    return text.strip().replace("\r\n", "\n").replace("|", "\\|").replace("\n", "<br>")


def write_lines(plan: Path, lines: list[str]) -> None:
    plan.write_text("\n".join(lines) + "\n", encoding="utf-8")


def clip(raw: str, limit: int = 240) -> str:
    return raw if len(raw) <= limit else raw[: limit - 1] + "…"


def check_evidence(check: dict) -> str:
    """The window, the assertion with its counts and up to three decisive lines, rendered the same way every time."""
    parts = [f"window since {check['window']['since']} until {check['window']['until']}"]
    decisive: list[str] = []
    if check.get("empty_window"):
        parts.append("empty window")
    for item in check.get("expects", []):
        parts.append(f"`{item['spec']}` want {item['want']}, got {item['count']}")
        if not item["ok"] or not decisive:
            decisive += item["lines"][:1]
    levels = check.get("forbidden_levels")
    if levels:
        allowed = f" (allowed: {'; '.join(levels['allowed'])}, {levels['allowed_count']})" if levels["allowed"] else ""
        parts.append(f"forbid {','.join(levels['levels'])}: {levels['count']}{allowed}")
        decisive = levels["lines"][:2] + decisive
    keys = check.get("forbidden_keys")
    if keys:
        parts.append(f"forbid keys {','.join(keys['keys'])}: {keys['count']}")
        decisive = keys["lines"][:1] + decisive
    order = check.get("order")
    if order:
        parts.append("order ok" if order["ok"] else f"order broken, first seen: {', '.join(order['first_seen'])}")
    lines = "\n".join(f"`{clip(line)}`" for line in decisive[:3])
    return "; ".join(parts) + (f"\n{lines}" if lines else "")


def frozen_assertion(lines: list[str], plan: Path, row: str) -> str | None:
    """The row's Assertion cell, when the plan has one (column 5 of a seven-column scenarios table)."""
    scenarios = scenario_table(lines, plan)
    if scenarios is None or len(scenarios.header) < 7:
        return None
    for _, cells in scenarios.rows:
        if cells and cells[0] == row and len(cells) > 4:
            text = cells[4].strip()
            return text if text and text not in {"—", "-"} else None
    return None


def codes(text: str, option: str) -> set[int]:
    try:
        return {int(item) for item in split_list([text])}
    except ValueError as error:
        raise ScriptError(f"{option} takes comma-separated integers: {text}") from error


def quoted_lines(log: str, pattern: str) -> list[str]:
    try:
        text = Path(log).read_text(encoding="utf-8-sig", errors="replace")
    except OSError as error:
        raise ScriptError(f"--log {log} cannot be read: {error}") from error
    try:
        matcher = re.compile(pattern)
    except re.error as error:
        raise ScriptError(f"--quote is not a regular expression: {error}") from error
    return [line.strip() for line in text.splitlines() if matcher.search(line)][-3:]


def verdict_cells(args: argparse.Namespace, lines: list[str], plan: Path) -> tuple[str, str]:
    """Result and evidence for a row: from a saved check, from a check script's exit code, or as given."""
    if not (args.from_check or args.exit_code is not None):
        if args.result is None or args.evidence is None:
            raise ScriptError("give --from-check or --exit-code, or both --result and --evidence")
        return args.result, args.evidence
    if args.from_check:
        try:
            check = json.loads(Path(args.from_check).read_text(encoding="utf-8"))
            verdict, evidence = check["verdict"], check_evidence(check)
            expects = check.get("assertion", {}).get("expect", [])
        except (OSError, json.JSONDecodeError, KeyError, TypeError, AttributeError) as error:
            raise ScriptError(f"--from-check {args.from_check} is not a saved check: {error}") from error
        frozen = frozen_assertion(lines, plan, args.row)
        if frozen is not None:
            # The assertion was frozen at the announcement; a SPEC edited after the outcome is a reinterpretation.
            stray = [spec for spec in expects if spec not in frozen]
            if stray:
                raise ScriptError(f"{', '.join(stray)} is not in the Assertion of {args.row}: {frozen}")
    else:
        passing, failing = codes(args.pass_codes, "--pass-codes"), codes(args.fail_codes, "--fail-codes")
        if args.exit_code in passing:
            verdict = "pass"
        elif args.exit_code in failing:
            verdict = "fail"
        else:
            raise ScriptError(f"exit {args.exit_code} is neither a pass ({args.pass_codes}) nor a fail ({args.fail_codes}) code: a script error, not a verdict")
        evidence = f"exit {args.exit_code}" + (f"; run log {args.log}" if args.log else "")
        if args.quote:
            if not args.log:
                raise ScriptError("--quote needs --log")
            evidence += "".join(f"\n`{clip(line)}`" for line in quoted_lines(args.log, args.quote))
    if args.measured:
        # A measurement records a value and fails nothing; the counts stay in the evidence.
        verdict = "measured"
    note = (args.result or "").strip()
    # Anything after "user:" is the user's own verdict, which may differ from the script's.
    claimed = set(re.findall(r"\b(pass|fail)\b", note.split("user:", 1)[0].lower()))
    if claimed - {verdict}:
        raise ScriptError(f"--result says '{', '.join(sorted(claimed))}' but the script's verdict is '{verdict}'; a user's rejection is written as 'user: ...'")
    return f"{verdict} {note}".strip(), evidence + (f"\n{args.evidence}" if args.evidence else "")


def cmd_fill(args: argparse.Namespace) -> tuple[int, dict]:
    plan, lines = read_plan(args.plan)
    table = results_table(lines, plan)
    rows = [(index, cells) for index, cells in table.rows if cells and cells[0] == args.row]
    if not rows:
        raise ScriptError(f"row {args.row} is not in the results table of {plan}")
    index, cells = rows[0]
    width = len(table.header)
    result_text, evidence_text = verdict_cells(args, lines, plan)
    values = [args.row, cell(result_text), cell(evidence_text)] + [""] * (width - 3)
    if len(cells) > 1 and cells[1]:
        if not args.rerun:
            raise ScriptError(f"row {args.row} is already filled; a result is never overwritten (use --rerun for an explicit repeat)")
        reruns = [cells for _, cells in table.rows if cells and cells[0].startswith(f"{args.row} (rerun")]
        values[0] = f"{args.row} (rerun {len(reruns) + 1})"
        insert_at = max(i for i, c in table.rows if c and (c[0] == args.row or c[0].startswith(f"{args.row} (rerun"))) + 1
        lines.insert(insert_at, "| " + " | ".join(values) + " |")
        result = {"plan": str(plan), "row": values[0], "line": insert_at + 1, "rerun": True}
    else:
        lines[index] = "| " + " | ".join(values) + " |"
        result = {"plan": str(plan), "row": args.row, "line": index + 1, "rerun": False}
    write_lines(plan, lines)
    if args.from_check:
        # A saved check fills one row; a later row that forgot --out then finds no file instead of this verdict.
        Path(args.from_check).unlink(missing_ok=True)
    return 0, result


def cmd_new_pass(args: argparse.Namespace) -> tuple[int, dict]:
    plan, lines = read_plan(args.plan)
    table = results_table(lines, plan)
    ids = [cells[0] for _, cells in table.rows if cells and " (rerun" not in cells[0]]
    width = len(table.header)
    while lines and not lines[-1].strip():
        lines.pop()
    lines += ["", f"## {args.heading}", ""]
    if args.note:
        lines += [args.note, ""]
    lines += ["| " + " | ".join(table.header) + " |", "|" + "|".join(["---"] * width) + "|"]
    lines += ["| " + " | ".join([row_id] + [""] * (width - 1)) + " |" for row_id in ids]
    write_lines(plan, lines)
    return 0, {"plan": str(plan), "heading": args.heading, "rows": ids}


def cmd_meta(args: argparse.Namespace) -> tuple[int, dict]:
    plan, lines = read_plan(args.plan)
    bounds = frontmatter(lines)
    if bounds is None:
        raise ScriptError(f"{plan} has no YAML frontmatter")
    changed: dict[str, str] = {}
    for pair in args.set:
        key, sep, value = pair.partition("=")
        key = key.strip()
        if not sep or not key:
            raise ScriptError(f"meta needs KEY=VALUE: {pair}")
        start, end = frontmatter(lines)  # type: ignore[misc]
        for index in range(start + 1, end):
            name, colon, _ = lines[index].partition(":")
            if colon and name.strip() == key:
                lines[index] = f"{key}: {value.strip()}"
                break
        else:
            lines.insert(end, f"{key}: {value.strip()}")
        changed[key] = value.strip()
    write_lines(plan, lines)
    return 0, {"plan": str(plan), "set": changed}


# ---------------------------------------------------------------------------
# Entry point
# ---------------------------------------------------------------------------


def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(prog="acceptance", description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    commands = parser.add_subparsers(dest="command", required=True)

    def logs(sub: argparse.ArgumentParser) -> None:
        sub.add_argument("--logs", required=True, help="glob of the JSONL logs; %%VAR%%, $VAR and ~ are expanded")
        sub.add_argument("--ts-key", default="ts", help="timestamp key (default ts)")
        sub.add_argument("--max-lines", type=int, default=5, help="log lines quoted per finding (default 5)")

    commands.add_parser("mark", help="print the current UTC time")

    launch = commands.add_parser("launch", help="start an executable detached and wait for a ready entry")
    launch.add_argument("--exe", required=True, help="path of the executable")
    launch.add_argument("--arg", action="append", help="one argument for the executable; repeat for more")
    launch.add_argument("--env", action="append", help="KEY=VALUE set for the process; repeat for more")
    launch.add_argument("--unset", action="append", help="environment variable removed for the process")
    launch.add_argument("--ready", help="SPEC of the entry that means the app is ready; omit to return at once")
    launch.add_argument("--timeout", type=float, default=30, help="seconds to wait for --ready (default 30)")
    logs(launch)

    close = commands.add_parser("close", help="post WM_CLOSE to a process's windows and wait for exit")
    close.add_argument("--pid", type=int, required=True)
    close.add_argument("--timeout", type=float, default=10, help="seconds to wait for exit (default 10)")

    focus = commands.add_parser("focus", help="bring a process's window to the foreground and verify it")
    focus.add_argument("--pid", type=int, required=True)

    foreground = commands.add_parser("foreground", help="report the foreground window")
    foreground.add_argument("--pid", type=int, help="exit 1 unless the foreground window belongs to this pid")

    def place(sub: argparse.ArgumentParser) -> None:
        sub.add_argument("--rect", help="x,y,w,h of the element the hint is about, in fractions of the screen (see `screenshot`)")
        sub.add_argument("--point", help="x,y of the spot the hint is about, in fractions of the screen")
        sub.add_argument("--region", choices=REGIONS, help="where the card stands when it points at nothing")

    wait = commands.add_parser("wait", help="show the user's step as a hint and poll the logs until it is done")
    wait.add_argument("--since", required=True, help="ISO time, usually a mark, or row:ROW with --plan")
    wait.add_argument("--plan", help="plan whose results rows row:ROW refers to")
    wait.add_argument("--for", dest="for_", action="append", help="SPEC to wait for; repeat for more (one step)")
    wait.add_argument("--steps", help="JSON list of steps, each {for, text, keys, rect|point|region, done}: one hint per step, "
                                      "each completed by its own entry after the previous one")
    wait.add_argument("--hint", help="the step's text on the hint card (default: --say)")
    wait.add_argument("--keys", help="comma-separated keycaps the hint shows, e.g. 'Home' or '→,OK'")
    place(wait)
    wait.add_argument("--no-dim", action="store_true", help="do not darken the screen around --rect/--point (for an observation of the picture)")
    wait.add_argument("--timeout", type=float, default=60, help="seconds per step before giving up (default 60)")
    wait.add_argument("--settle", type=float, default=2, help="seconds to keep waiting after the match (default 2)")
    wait.add_argument("--step-pause", type=float, default=1.2, help="seconds between a step's done burst and the next hint (default 1.2)")
    wait.add_argument("--say", help="narration, spoken (with --voice) with its transcript on the overlay")
    wait.add_argument("--voice", help="installed voice culture or name, e.g. pl-PL; omit for the transcript only")
    wait.add_argument("--beep", action="store_true", help="sound cues: ticks, a long go tone, a rising tone on a match, a low tone on timeout")
    wait.add_argument("--countdown", type=float, default=0, help="legacy mode: seconds of ticks before the go tone (default 0, none)")
    wait.add_argument("--poll", type=float, default=0.25, help=argparse.SUPPRESS)
    logs(wait)

    press = commands.add_parser("press", help="the presenter presses keys in the app, shown as a hint (automatic presentation)")
    press.add_argument("keys", nargs="+", help="KEY[*N][@MS][=Label]: a key name, letter, 0xNN, a combination (alt+tab) "
                                               "or an action from --map; *N presses, @MS held, =Label shown on the keycap")
    press.add_argument("--to", action="append", required=True, help="pid or process name that must own the foreground; repeat for more")
    press.add_argument("--map", action="append", help="ACTION=KEY, e.g. ok=enter,back=escape,home=home; repeat or comma-separate")
    press.add_argument("--text", help="what the presenter is doing, on the hint card")
    place(press)
    press.add_argument("--no-dim", action="store_true", help="do not darken the screen around --rect/--point")
    press.add_argument("--lead", type=float, default=1.0, help="seconds the hint shows before the first key (default 1)")
    press.add_argument("--gap", type=float, default=0.9, help="seconds after each key so the viewer sees what it did (default 0.9)")
    press.add_argument("--repeat-gap", type=float, default=0.25, help="seconds between the presses of KEY*N (default 0.25)")

    check = commands.add_parser("check", help="assert a window of the logs")
    check.add_argument("--since", required=True, help="ISO time, inclusive; or row:ROW (that row's recorded since) with --plan")
    check.add_argument("--until", help="ISO time, exclusive (default now); or row:ROW.until with --plan")
    check.add_argument("--plan", help="plan whose results rows row:ROW refers to")
    check.add_argument("--allow-empty", action="store_true", help="a window without any entry may pass (it fails by default)")
    check.add_argument("--out", help="also save the JSON here, for fill --from-check")
    check.add_argument("--expect", action="append", help="SPEC with its count; repeat for more")
    check.add_argument("--forbid-level", action="append", help="levels that fail the window, e.g. warn,error")
    check.add_argument("--allow", action="append", help="SPEC exempt from --forbid-level (a deliberate warn)")
    check.add_argument("--forbid-key", action="append", help="keys that must not appear anywhere in an entry, e.g. vk,scan")
    check.add_argument("--ordered", action="store_true", help="the --expect specs must first appear in the given order")
    check.add_argument("--level-key", default="level", help="level key (default level)")
    logs(check)

    inventory = commands.add_parser("inventory", help="messages and field paths in the runs of one build")
    inventory.add_argument("--version-contains", required=True, help="text the start entry's version must contain, e.g. a short HEAD")
    inventory.add_argument("--start", default="msg=start", help="SPEC of the entry that starts a run (default msg=start)")
    inventory.add_argument("--version-path", default="data.version", help="path of the version in that entry (default data.version)")
    inventory.add_argument("--msg-key", default="msg", help="message key (default msg)")
    inventory.add_argument("--level-key", default="level", help="level key (default level)")
    logs(inventory)

    say_parser = commands.add_parser("say", help="narrate a line: the transcript on the overlay, spoken with --voice")
    say_parser.add_argument("text", nargs="?")
    say_parser.add_argument("--voice", help="installed voice culture or name, e.g. pl-PL; omit for the transcript only")
    say_parser.add_argument("--hold", type=float, default=6, help="seconds the transcript stays after the voice ends (default 6; -1 until the next)")
    place(say_parser)
    say_parser.add_argument("--clear", action="store_true", help="take the transcript off the screen")

    banner = commands.add_parser("banner", help="title of the feature being shown, across the top of the screen")
    banner.add_argument("title", nargs="?")
    banner.add_argument("--kicker", help="small line above the title, e.g. 'Part 3 of 11'")
    banner.add_argument("--clear", action="store_true")

    hint = commands.add_parser("hint", help="a hint card pointing at an element, without waiting for anything")
    hint.add_argument("text", nargs="?")
    hint.add_argument("--actor", choices=["user", "demo"], default="user", help="user: the user's turn (gold); demo: the presenter acts (cyan)")
    hint.add_argument("--keys", help="comma-separated keycaps, e.g. '→,OK'")
    hint.add_argument("--step", help="i/n: progress pips")
    place(hint)
    hint.add_argument("--no-dim", action="store_true")
    hint.add_argument("--clear", action="store_true")

    ask = commands.add_parser("ask", help="a question card while the user answers in the conversation")
    ask.add_argument("text", nargs="?")
    ask.add_argument("--option", action="append", help="an answer shown on the card; repeat for more")
    ask.add_argument("--region", choices=REGIONS, default="bottom-right")
    ask.add_argument("--clear", action="store_true")

    flash = commands.add_parser("flash", help="a done or missed burst, with an optional line")
    flash.add_argument("kind", choices=["done", "miss"])
    flash.add_argument("--text")
    flash.add_argument("--rect")
    flash.add_argument("--point")

    overlay = commands.add_parser("overlay", help="start, stop, clear or query the tutorial overlay (Windows)")
    overlay.add_argument("action", choices=["start", "stop", "clear", "status"])
    overlay.add_argument("--lang", choices=sorted(LABELS), default="en", help="language of the overlay's own words (default en)")
    overlay.add_argument("--capturable", action="store_true", help="show the overlay in screenshots too, to check its look (default: hidden from capture)")
    overlay.add_argument("--timeout", type=float, default=40, help="seconds for the overlay to come up; the first start compiles it (default 40)")

    shot = commands.add_parser("screenshot", help="capture the screen without the overlay, to find where a hint points")
    shot.add_argument("--out", required=True, help="PNG path")
    shot.add_argument("--scale", type=float, default=0.5, help="size of the image relative to the screen (default 0.5)")

    nxt = commands.add_parser("next", help="first empty row of the results table, its scenario row and the plan's problems; "
                                           "a `mode: quick` plan reads its points table, the last one above the results")
    nxt.add_argument("plan")

    fill = commands.add_parser("fill", help="write one row of the results table")
    fill.add_argument("plan")
    fill.add_argument("row", help="the row id in the first column, e.g. S3")
    source = fill.add_mutually_exclusive_group()
    source.add_argument("--from-check", help="JSON saved by check --out: writes the verdict and the evidence from it, then deletes it")
    source.add_argument("--exit-code", type=int, help="a check script's exit code, judged by --pass-codes and --fail-codes")
    fill.add_argument("--pass-codes", default="0", help="with --exit-code: codes that mean pass (default 0)")
    fill.add_argument("--fail-codes", default="1", help="with --exit-code: codes that mean fail (default 1); any other code is a script error")
    fill.add_argument("--log", help="with --exit-code: the script's run log")
    fill.add_argument("--quote", help="with --log: regex of the run log's verdict lines to quote (the last three matches)")
    fill.add_argument("--measured", action="store_true", help="a measurement row: writes 'measured' instead of pass/fail")
    fill.add_argument("--result", help="the result; with --from-check or --exit-code, a note after the verdict")
    fill.add_argument("--evidence", help="the evidence; with --from-check or --exit-code, added after the rendered one")
    fill.add_argument("--rerun", action="store_true", help="the user asked to repeat a filled row: add a new row after it")

    new_pass = commands.add_parser("new-pass", help="append an empty results table for a new pass; next and fill then use it")
    new_pass.add_argument("plan")
    new_pass.add_argument("--heading", required=True, help="heading of the new section, e.g. the date and HEAD of the pass")
    new_pass.add_argument("--note", help="one line under the heading: why this pass starts")

    meta = commands.add_parser("meta", help="set frontmatter keys")
    meta.add_argument("plan")
    meta.add_argument("--set", action="append", required=True, help="KEY=VALUE; repeat for more")
    return parser


HANDLERS = {
    "mark": cmd_mark, "launch": cmd_launch, "focus": cmd_focus, "close": cmd_close, "foreground": cmd_foreground,
    "wait": cmd_wait, "check": cmd_check, "inventory": cmd_inventory, "say": cmd_say, "overlay": cmd_overlay, "next": cmd_next, "fill": cmd_fill,
    "new-pass": cmd_new_pass, "meta": cmd_meta, "press": cmd_press, "banner": cmd_banner, "hint": cmd_hint, "ask": cmd_ask, "flash": cmd_flash,
    "screenshot": cmd_screenshot,
}


def main(argv: list[str] | None = None) -> int:
    parser = build_parser()
    args = parser.parse_args(argv)
    try:
        code, result = HANDLERS[args.command](args)
    except ScriptError as error:
        print(f"acceptance {args.command}: {error}", file=sys.stderr)
        return 2
    except Exception as error:  # noqa: BLE001 - a crash must never read as exit 1, a failed verdict
        print(f"acceptance {args.command}: unexpected {type(error).__name__}: {error}", file=sys.stderr)
        return 2
    sys.stdout.reconfigure(encoding="utf-8")
    print(json.dumps(result, ensure_ascii=False, indent=2))
    return code


if __name__ == "__main__":
    raise SystemExit(main())
