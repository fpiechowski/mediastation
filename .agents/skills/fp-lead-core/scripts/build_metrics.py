# /// script
# requires-python = ">=3.11"
# ///
"""Time, tokens, cost and usage-limit share of a ticket build, stage by stage.

Sources:
- Claude Code transcripts: every session Nimbalyst runs in a ticket's worktree writes
  ~/.claude/projects/<encoded worktree path>/<session>.jsonl (subagents under
  <session>/subagents/). Each assistant entry carries `message.usage`.
- Usage-limit snapshots: `limit` reads the account's plan usage (the source `/usage` shows)
  and appends one JSON line per stage boundary. Best effort: on any failure it records the
  error and exits 0, so a build never stops on it.

A session's stage comes from the brief it was started with: `<ref>-<stage>[-<n>].md`
(stage: ticket, plan, dev, build, verification, review, gap; build is a coached build with the user;
e2e, the verification stage before 2026-11-28, and hitl, a coached build before 2026-11-28, still
read), named in its first prompt.

Commands:
  limit   --log FILE --ref REF --stage STAGE --event start|end
  report  --ref REF --worktree PATH [--limits FILE] [--title T] [--append FILE] [--json] [--allow-empty]
  summary --metrics FILE [--limits-dir DIR] [--json]
  usage   --epic SLUG | --from TS [--to TS] [--project PATH] [--limits-dir DIR] [--json]

`usage` covers every session: the ticket stages, the Leads and the sessions beside them. It sums the API-equivalent USD of every local transcript in the window by kind of
session, and turns USD into weekly-limit percentage points with a ratio fitted on the usage
snapshots, because the limit source reports only the account's total. It also reads the
limit now from that source (best effort: on failure it shows the last snapshot instead).
"""

from __future__ import annotations

import argparse
import datetime as dt
import json
import os
import re
import sys
import urllib.request
from collections import defaultdict
from pathlib import Path

STAGES = ("ticket", "plan", "dev", "build", "verification", "e2e", "review", "gap", "hitl")

# USD per million tokens, Anthropic first-party API list prices (cached 2026-12-10).
# Cache writes: 1.25x input for the 5-minute TTL, 2x for the 1-hour TTL.
# The subscription is not billed per token: this is an API-equivalent figure for comparison.
PRICES = {
    "claude-fable-5-2": {"input": 8.00, "output": 40.00, "cache_read": 0.20},
    "claude-opus-5-6": {"input": 4.00, "output": 20.00, "cache_read": 0.20},
    "claude-sonnet-5-6": {"input": 2.00, "output": 10.00, "cache_read": 0.10},
    "claude-opus-5-5": {"input": 4.00, "output": 20.00, "cache_read": 0.20},
    "claude-sonnet-5-5": {"input": 2.00, "output": 10.00, "cache_read": 0.10},
    "claude-haiku-5-5": {"input": 0.10, "output": 0.50, "cache_read": 0.01},
}

# Transcript entries that are part of a turn's work. `queue-operation` and the like are stamped
# when the next prompt arrives, so counting them would stretch a turn over the wait before it.
TURN_ENTRY_TYPES = ("user", "assistant", "attachment")
# A gap this long between two entries of one turn is not active time. A gate that waits for its
# mutex (up to 120 min, run-gates.ps1 -MutexWaitMinutes) or a subagent's run (its entries are not
# read here) can pass it and is then cut out too. Plans and devs 5.2 and 5.5 counted a 2-4 h stop
# as active (retro of epic-luki-mapy, P4).
IDLE_GAP_SECONDS = 60 * 60
USAGE_URL = "https://api.anthropic.com/api/oauth/usage"


def project_dir_name(path: str) -> str:
    """Claude Code's folder name for a working directory: every non-alphanumeric becomes '-'."""
    return re.sub(r"[^A-Za-z0-9]", "-", str(Path(path)))


def parse_ts(value: str) -> dt.datetime:
    return dt.datetime.fromisoformat(value.replace("Z", "+00:00"))


def classify(first_prompt: str, ref: str) -> tuple[str, int]:
    pattern = rf"(?:^|[\\/\s`'\"]){re.escape(ref)}-({'|'.join(STAGES)})(?:-(\d+))?\.md"
    m = re.search(pattern, first_prompt)
    if not m:
        return "other", 1
    return m.group(1), int(m.group(2) or 1)


def prompt_text(entry: dict) -> str:
    content = (entry.get("message") or {}).get("content")
    if isinstance(content, str):
        return content
    if isinstance(content, list):
        return " ".join(c.get("text", "") for c in content if isinstance(c, dict))
    return ""


def is_prompt(entry: dict) -> bool:
    """A user entry that starts a turn: a prompt or a child update, not a tool result."""
    if entry.get("type") != "user" or entry.get("isMeta"):
        return False
    content = (entry.get("message") or {}).get("content")
    if isinstance(content, str):
        return True
    return isinstance(content, list) and any(
        isinstance(c, dict) and c.get("type") == "text" for c in content
    )


def cost_of(model: str, tokens: dict) -> float | None:
    price = PRICES.get(model)
    if price is None:
        return None
    return (
        tokens["input"] * price["input"]
        + tokens["output"] * price["output"]
        + tokens["cache_read"] * price["cache_read"]
        + tokens["cache_write_5m"] * price["input"] * 1.25
        + tokens["cache_write_1h"] * price["input"] * 2.0
    ) / 1_000_000


def empty_tokens() -> dict:
    return {"input": 0, "output": 0, "cache_read": 0, "cache_write_5m": 0, "cache_write_1h": 0}


def add_usage(tokens: dict, usage: dict) -> None:
    tokens["input"] += usage.get("input_tokens") or 0
    tokens["output"] += usage.get("output_tokens") or 0
    tokens["cache_read"] += usage.get("cache_read_input_tokens") or 0
    split = usage.get("cache_creation")
    if isinstance(split, dict) and split:
        tokens["cache_write_5m"] += split.get("ephemeral_5m_input_tokens") or 0
        tokens["cache_write_1h"] += split.get("ephemeral_1h_input_tokens") or 0
    else:
        tokens["cache_write_5m"] += usage.get("cache_creation_input_tokens") or 0


def read_jsonl(path: Path):
    with path.open(encoding="utf-8") as fh:
        for line in fh:
            try:
                yield json.loads(line)
            except json.JSONDecodeError:
                continue


def turn_active_seconds(stamps: list[dt.datetime]) -> float:
    """A turn's time from its prompt to its last entry, without the gaps of IDLE_GAP_SECONDS or more."""
    stamps = sorted(stamps)
    gaps = ((b - a).total_seconds() for a, b in zip(stamps, stamps[1:]))
    return sum(g for g in gaps if g < IDLE_GAP_SECONDS)


def scan_session(main: Path, seen: set[str]) -> dict:
    """One Claude Code session: its own transcript plus its subagents'."""
    files = [main, *sorted((main.parent / main.stem / "subagents").glob("*.jsonl"))]
    by_model: dict[str, dict] = defaultdict(empty_tokens)
    stamps: list[dt.datetime] = []
    turns: list[list[dt.datetime]] = []  # one list of timestamps per prompt and the work it caused
    first_prompt = ""
    for f in files:
        for e in read_jsonl(f):
            if f == main and e.get("timestamp"):
                ts = parse_ts(e["timestamp"])
                stamps.append(ts)
                if e.get("type") in TURN_ENTRY_TYPES:
                    if is_prompt(e) or not turns:
                        turns.append([])
                    turns[-1].append(ts)
            if f == main and not first_prompt and e.get("type") == "user":
                first_prompt = prompt_text(e)
            msg = e.get("message")
            if e.get("type") != "assistant" or not isinstance(msg, dict):
                continue
            usage, model = msg.get("usage"), msg.get("model")
            if not usage or not model or model.startswith("<"):
                continue
            key = msg.get("id") or e.get("uuid")
            if key in seen:  # one API response is logged once per content block
                continue
            seen.add(key)
            add_usage(by_model[model], usage)
    stamps.sort()
    active = sum(turn_active_seconds(turn) for turn in turns)
    return {
        "session": main.stem,
        "first_prompt": first_prompt,
        "start": stamps[0].isoformat() if stamps else None,
        "end": stamps[-1].isoformat() if stamps else None,
        "wall_seconds": (stamps[-1] - stamps[0]).total_seconds() if stamps else 0,
        "active_seconds": active,
        "models": dict(by_model),
    }


def load_limits(path: Path | None, ref: str) -> list[dict]:
    if not path or not path.exists():
        return []
    return [e for e in read_jsonl(path) if e.get("ref") == ref]


def same_window(a: str | None, b: str | None) -> bool:
    """Two snapshots belong to one usage window: the source jitters resets_at by microseconds."""
    if not a or not b:
        return a == b
    try:
        return abs((parse_ts(a) - parse_ts(b)).total_seconds()) < 60
    except ValueError:
        return a == b


def limit_delta(snaps: list[dict], stage: str, attempt: int) -> dict | None:
    """Usage-limit percentage points a stage used: its end snapshot minus its start one."""
    mine = [s for s in snaps if s.get("stage") == stage and s.get("attempt", 1) == attempt]
    start = next((s for s in mine if s.get("event") == "start" and "five_hour" in s), None)
    end = next((s for s in reversed(mine) if s.get("event") == "end" and "five_hour" in s), None)
    if not start or not end:
        return None
    out = {}
    for window in ("five_hour", "seven_day"):
        a, b = start[window], end[window]
        if not same_window(a.get("resets_at"), b.get("resets_at")):
            out[window] = None  # the window reset during the stage: no clean delta
        else:
            out[window] = round(b["utilization"] - a["utilization"], 1)
    return out


def chain_delta(snaps: list[dict], window: str) -> dict | None:
    """Percentage points a usage window grew over a series of snapshots, in time order.

    Across a reset the new window's value is added as it stands, and `partial` says the
    usage between the last snapshot before the reset and the reset itself is missing.
    """
    points = sorted((s for s in snaps if s.get(window)), key=lambda s: s["ts"])
    if len(points) < 2:
        return None
    total, resets = 0.0, 0
    for a, b in zip(points, points[1:]):
        x, y = a[window], b[window]
        if same_window(x.get("resets_at"), y.get("resets_at")):
            total += max(0.0, y["utilization"] - x["utilization"])
        else:
            total += y["utilization"]
            resets += 1
    return {"pp": round(total, 1), "partial": resets > 0, "from": points[0]["ts"], "to": points[-1]["ts"]}


def build_report(ref: str, worktree: str, limits: Path | None, title: str | None,
                 allow_empty: bool = False) -> dict:
    root = Path(os.path.expanduser("~")) / ".claude" / "projects" / project_dir_name(worktree)
    note = None
    if not root.is_dir():
        if not allow_empty:
            raise SystemExit(f"error: no transcripts for {worktree} (looked in {root})")
        # A ticket built with no session in its worktree still gets its line, so an epic's sum
        # counts every ticket (epic-bramka-i-ci, 2.1): no stages, zero cost, and why.
        note = f"no transcripts in {root}"
    seen: set[str] = set()
    sessions = [scan_session(p, seen) for p in sorted(root.glob("*.jsonl"))] if note is None else []
    snaps = load_limits(limits, ref)
    stages = []
    for s in sessions:
        stage, attempt = classify(s["first_prompt"], ref)
        cost = 0.0
        tokens = empty_tokens()
        for model, t in s["models"].items():
            for k in tokens:
                tokens[k] += t[k]
            c = cost_of(model, t)
            cost = None if (c is None or cost is None) else cost + c
        stages.append(
            {
                "stage": stage,
                "attempt": attempt,
                "session": s["session"],
                "models": sorted(s["models"]),
                "start": s["start"],
                "end": s["end"],
                "wall_min": round(s["wall_seconds"] / 60, 1),
                "active_min": round(s["active_seconds"] / 60, 1),
                "tokens": tokens,
                "cost_usd": None if cost is None else round(cost, 2),
                # The ticket stage spans the whole build: its limit share is the total row's.
                "limit_pp": None if stage == "ticket" else limit_delta(snaps, stage, attempt),
            }
        )
    order = {name: i for i, name in enumerate(STAGES + ("other",))}
    stages.sort(key=lambda r: (r["start"] or "", order[r["stage"]]))
    total_tokens = empty_tokens()
    for r in stages:
        for k in total_tokens:
            total_tokens[k] += r["tokens"][k]
    costs = [r["cost_usd"] for r in stages]
    starts = [r["start"] for r in stages if r["start"]]
    ends = [r["end"] for r in stages if r["end"]]
    whole = {}
    for window in ("five_hour", "seven_day"):
        d = chain_delta(snaps, window)
        whole[window] = None if d is None or d["partial"] else d["pp"]
    whole = whole if any(v is not None for v in whole.values()) else None
    return {
        "ref": ref,
        "title": title,
        "worktree": worktree,
        **({"note": note} if note else {}),
        "measured_at": dt.datetime.now(dt.timezone.utc).isoformat(timespec="seconds"),
        "stages": stages,
        "total": {
            "wall_min": round((parse_ts(max(ends)) - parse_ts(min(starts))).total_seconds() / 60, 1)
            if starts
            else 0,
            "active_min": round(sum(r["active_min"] for r in stages), 1),
            "tokens": total_tokens,
            "cost_usd": None if None in costs else round(sum(costs), 2),
            "limit_pp": whole,
        },
        # Kept so an epic's summary can chain every ticket's snapshots into one weekly figure.
        "limit_snapshots": [
            {k: s[k] for k in ("ts", "stage", "attempt", "event", "five_hour", "seven_day") if k in s}
            for s in snaps
            if "five_hour" in s
        ],
    }


def fmt_tokens(n: int) -> str:
    if n >= 1_000_000:
        return f"{n / 1_000_000:.1f}M"
    if n >= 1_000:
        return f"{n / 1_000:.0f}k"
    return str(n)


def fmt_pp(d: dict | None, window: str, stage: str = "") -> str:
    if stage == "ticket":
        return "-"
    if not d:
        return "n/a"
    v = d.get(window)
    return "reset" if v is None else f"+{v:g}"


def markdown(report: dict) -> str:
    head = f"Build metrics {report['ref']}" + (f": {report['title']}" if report["title"] else "")
    lines = [
        f"**{head}** (measured {report['measured_at']})",
        "",
        "| Stage | Model | Wall | Active | Output | Cache read | Cache write | Input | API-equiv. USD | 5h pp | Weekly pp |",
        "|---|---|---|---|---|---|---|---|---|---|---|",
    ]

    def row(name, models, r, stage=""):
        t = r["tokens"]
        cost = "n/a" if r["cost_usd"] is None else f"{r['cost_usd']:.2f}"
        return (
            f"| {name} | {models} | {r['wall_min']:g} min | {r['active_min']:g} min | "
            f"{fmt_tokens(t['output'])} | {fmt_tokens(t['cache_read'])} | "
            f"{fmt_tokens(t['cache_write_5m'] + t['cache_write_1h'])} | {fmt_tokens(t['input'])} | "
            f"{cost} | {fmt_pp(r['limit_pp'], 'five_hour', stage)} | {fmt_pp(r['limit_pp'], 'seven_day', stage)} |"
        )

    for r in report["stages"]:
        name = r["stage"] + (f" #{r['attempt']}" if r["attempt"] > 1 else "")
        models = ", ".join(m.removeprefix("claude-") for m in r["models"]) or "-"
        lines.append(row(name, models, r, r["stage"]))
    lines.append(row("**total**", "", report["total"]))
    lines += [
        "",
        "Wall: first to last transcript entry. Active: the sum of its turns, prompt to last entry, so time spent waiting for a child session is left out, and so is a gap of 60 min or more with no entry. "
        "USD: API list prices, for comparison only. 5h pp and Weekly pp: percentage points the plan's "
        "5-hour and weekly usage windows grew between the stage's start and end snapshots; other "
        "sessions running at the same time count too, and the source reports whole percents, so a "
        "short stage often shows +0 and the weekly figure means most per ticket and per epic.",
    ]
    return "\n".join(lines)


def fetch_windows() -> dict:
    """The account's 5-hour and weekly usage windows now; raises on any failure."""
    creds = json.loads((Path.home() / ".claude" / ".credentials.json").read_text(encoding="utf-8"))
    token = creds["claudeAiOauth"]["accessToken"]
    req = urllib.request.Request(
        USAGE_URL,
        headers={
            "Authorization": f"Bearer {token}",
            "anthropic-beta": "oauth-2025-04-20",
            "User-Agent": "fp-lead-core-build-metrics",
        },
    )
    with urllib.request.urlopen(req, timeout=15) as resp:
        data = json.loads(resp.read().decode("utf-8"))
    out = {}
    for window in ("five_hour", "seven_day"):
        w = data.get(window) or {}
        out[window] = {"utilization": w.get("utilization"), "resets_at": w.get("resets_at")}
    if out["five_hour"]["utilization"] is None:
        raise ValueError("response has no five_hour.utilization")
    return out


def cmd_limit(args) -> int:
    entry = {
        "ts": dt.datetime.now(dt.timezone.utc).isoformat(timespec="seconds"),
        "ref": args.ref,
        "stage": args.stage,
        "attempt": args.attempt,
        "event": args.event,
    }
    try:
        entry.update(fetch_windows())
    except Exception as exc:  # best effort by design: record why and carry on
        entry.pop("five_hour", None)
        entry.pop("seven_day", None)
        entry["error"] = f"{type(exc).__name__}: {exc}"[:300]
    log = Path(os.path.expandvars(args.log))
    log.parent.mkdir(parents=True, exist_ok=True)
    with log.open("a", encoding="utf-8") as fh:
        fh.write(json.dumps(entry) + "\n")
    print(json.dumps(entry))
    return 0


def cmd_report(args) -> int:
    limits = Path(os.path.expandvars(args.limits)) if args.limits else None
    report = build_report(args.ref, args.worktree, limits, args.title, args.allow_empty)
    if args.append:
        dest = Path(args.append)
        dest.parent.mkdir(parents=True, exist_ok=True)
        with dest.open("a", encoding="utf-8") as fh:
            fh.write(json.dumps(report, ensure_ascii=False) + "\n")
    print(json.dumps(report, indent=2, ensure_ascii=False) if args.json else markdown(report))
    return 0


def overlap_groups(reports: list[dict]) -> list[list[dict]]:
    """Reports in groups whose snapshot spans overlap, in time order; a report with no snapshots is alone."""
    spans, alone = [], []
    for rep in reports:
        ts = sorted(s["ts"] for s in rep.get("limit_snapshots", []) if s.get("ts") and s.get("seven_day"))
        if ts:
            spans.append((ts[0], ts[-1], rep))
        else:
            alone.append([rep])
    groups: list[list[dict]] = []
    end = None
    for start, stop, rep in sorted(spans, key=lambda x: x[0]):
        if groups and start <= end:
            groups[-1].append(rep)
            end = max(end, stop)
        else:
            groups.append([rep])
            end = stop
    return groups + alone


def summarize(reports: list[dict]) -> dict:
    per_stage: dict[str, dict] = {}
    for rep in reports:
        for r in rep["stages"]:
            agg = per_stage.setdefault(
                r["stage"],
                {"runs": 0, "wall_min": 0.0, "active_min": 0.0, "tokens": empty_tokens(),
                 "cost_usd": 0.0, "five_hour_pp": 0.0, "seven_day_pp": 0.0},
            )
            agg["runs"] += 1
            agg["wall_min"] += r["wall_min"]
            agg["active_min"] += r["active_min"]
            for k in agg["tokens"]:
                agg["tokens"][k] += r["tokens"][k]
            agg["cost_usd"] += r["cost_usd"] or 0
            agg["five_hour_pp"] += ((r["limit_pp"] or {}).get("five_hour") or 0)
            agg["seven_day_pp"] += ((r["limit_pp"] or {}).get("seven_day") or 0)
    tickets = []
    for rep in reports:
        total = rep.get("total", {})
        tickets.append({"ref": rep["ref"], "cost_usd": total.get("cost_usd"),
                        "seven_day_pp": (total.get("limit_pp") or {}).get("seven_day")})
    snaps = [s for rep in reports for s in rep.get("limit_snapshots", [])]
    pp, measured, overlaps = 0.0, [], []
    for group in overlap_groups(reports):
        if len(group) == 1:
            value = (group[0].get("total", {}).get("limit_pp") or {}).get("seven_day")
        else:
            # Tickets that ran at the same time spent the one account limit together: chain their
            # snapshots once, not each ticket's growth (5.2 +7 and 5.5 +8 when the window grew +15).
            d = chain_delta([s for rep in group for s in rep.get("limit_snapshots", [])], "seven_day")
            value = None if d is None or d["partial"] else d["pp"]
        if value is None:
            continue
        pp += value
        measured += [rep["ref"] for rep in group]
        if len(group) > 1:
            overlaps.append([rep["ref"] for rep in group])
    cost = {t["ref"]: t["cost_usd"] or 0 for t in tickets}
    weekly = {
        # During the builds: the weekly growth while tickets ran, tickets that overlapped counted once.
        "builds_pp": round(pp, 1),
        "builds_tickets": measured,
        "builds_usd": round(sum(cost[ref] for ref in measured), 2),
        "builds_overlaps": overlaps,
        # Whole span: first to last snapshot of the epic, gaps between tickets included.
        "span": chain_delta(snaps, "seven_day"),
    }
    return {"tickets": [rep["ref"] for rep in reports], "per_ticket": tickets, "stages": per_stage,
            "weekly": weekly}


def attach_limits(report: dict, limits_dir: Path | None) -> dict:
    """An older metrics line has no snapshots: read them from the ticket's limits log."""
    if report.get("limit_snapshots") or not limits_dir:
        return report
    snaps = [s for s in load_limits(limits_dir / f"{report['ref']}-limits.jsonl", report["ref"])
             if "five_hour" in s]
    if not snaps:
        return report
    report = {**report, "limit_snapshots": snaps}
    d = chain_delta(snaps, "seven_day")
    if d and not d["partial"]:
        total = dict(report.get("total", {}))
        total["limit_pp"] = {**(total.get("limit_pp") or {}), "seven_day": d["pp"]}
        report["total"] = total
    return report


def cmd_summary(args) -> int:
    path = Path(args.metrics)
    reports: dict[str, dict] = {}
    for rep in read_jsonl(path):
        reports[rep["ref"]] = rep  # a later measurement of a ticket replaces the earlier one
    limits_dir = Path(os.path.expandvars(args.limits_dir)) if args.limits_dir else None
    summary = summarize([attach_limits(r, limits_dir) for r in reports.values()])
    if args.json:
        print(json.dumps(summary, indent=2))
        return 0
    lines = [
        f"**Build metrics, {len(reports)} tickets** ({', '.join(summary['tickets'])})",
        "",
        "| Stage | Runs | Wall | Active | Output | Cache read | API-equiv. USD | 5h pp | Weekly pp |",
        "|---|---|---|---|---|---|---|---|---|",
    ]
    order = {name: i for i, name in enumerate(STAGES + ("other",))}

    def pp(stage, v):
        return "-" if stage == "ticket" else f"+{v:g}"

    for stage, a in sorted(summary["stages"].items(), key=lambda kv: order.get(kv[0], 99)):
        lines.append(
            f"| {stage} | {a['runs']} | {a['wall_min']:.0f} min | {a['active_min']:.0f} min | "
            f"{fmt_tokens(a['tokens']['output'])} | {fmt_tokens(a['tokens']['cache_read'])} | "
            f"{a['cost_usd']:.2f} | {pp(stage, a['five_hour_pp'])} | {pp(stage, a['seven_day_pp'])} |"
        )
    w = summary["weekly"]
    lines.append("")
    if w["builds_tickets"]:
        per_pp = f", {w['builds_usd'] / w['builds_pp']:.2f} USD API-equiv. per pp" if w["builds_pp"] else ""
        once = "; ".join(" and ".join(g) for g in w["builds_overlaps"])
        once = f"; counted once while they ran at the same time: {once}" if once else ""
        lines.append(
            f"Weekly limit during the builds: +{w['builds_pp']:g} pp over {len(w['builds_tickets'])} "
            f"tickets ({', '.join(w['builds_tickets'])}){per_pp}{once}."
        )
    else:
        lines.append("Weekly limit during the builds: no ticket has usage snapshots.")
    span = w["span"]
    if span:
        mark = " (at least: the window reset in between)" if span["partial"] else ""
        lines.append(
            f"Weekly limit over the whole span, {span['from']} to {span['to']}, gaps between "
            f"tickets and other sessions included: +{span['pp']:g} pp{mark}."
        )
    lines.append("Per-stage weekly figures are sums of whole percents and mostly +0; read the ticket and span lines.")
    print("\n".join(lines))
    return 0


# --- usage: every session's share of the weekly limit, not only the ticket stages ---

STAGE_BRIEF = re.compile(
    rf"(?:^|[\\/\s`'\"])((?:backlog-)?\d+(?:\.\d+)*)-(?:{'|'.join(STAGES)})(?:-\d+)?\.md")
LEAD_SKILL = re.compile(
    r"(?:Use the `|^/|<command-name>/)fp-(program|initiative|epic|backlog|process|ticket)-lead\b", re.M)
EPIC_LEAD = re.compile(r"as Epic Lead of epic `([^`]+)`")
# The header Nimbalyst puts on a prompt one session sends another: the sender's title and id.
LAUNCHER = re.compile(r"^\[[^\]\n]*?session: ([^\n]+?) \([0-9a-f]{6,}\)\]")
FIT_MIN_PP = 4  # one stretch of the ratio fit: at least this many weekly pp, so whole percents matter less
FIT_MIN_STRETCHES = 5
FIT_DAYS = 14


def in_project(folder: str, prefix: str) -> bool:
    """A transcript folder of the main checkout or of one of its worktrees."""
    folder, prefix = folder.casefold(), prefix.casefold()
    return folder == prefix or folder.startswith((prefix + "-worktrees-", prefix + "--claude-worktrees-"))


def ticket_group(ref: str) -> str:
    return "ticket builds " + ("backlog" if ref.startswith("backlog") else ref.split(".")[0] + ".x")


def epic_lead_slug(prompt: str) -> str | None:
    """The epic of an Epic Lead session, from its brief or from `/fp-epic-lead <slug>`."""
    m = LEAD_SKILL.search(prompt[:600])
    if not m or m.group(1) != "epic":
        return None
    brief = EPIC_LEAD.search(prompt)
    if brief:
        return brief.group(1)
    arg = re.search(r"\bepic-[a-z0-9-]*[a-z0-9]", prompt[m.end():m.end() + 300])
    return arg.group(0) if arg else None


def session_kind(project: str, prefix: str, prompt: str, epics: set[str] = frozenset()) -> str:
    """Who a session worked for, from its project folder and the first prompt it was started with.

    A session beside the builds goes to an epic when an Epic Lead launched it or its prompt names
    exactly one of `epics`, else to the role of the session that launched it, else to the user.
    """
    if not in_project(project, prefix):
        return "other projects"
    lead = LEAD_SKILL.search(prompt[:600])
    if lead and lead.group(1) != "ticket":
        return "lead: " + ((epic_lead_slug(prompt) or "epic") if lead.group(1) == "epic" else lead.group(1))
    m = STAGE_BRIEF.search(prompt)
    if m:
        return ticket_group(m.group(1))
    launcher = LAUNCHER.search(prompt)
    title = launcher.group(1) if launcher else ""
    if title.startswith("Epic lead: "):
        return "beside: " + title.removeprefix("Epic lead: ").strip()
    ticket = re.match(r"Ticket lead ((?:backlog-)?\d+(?:\.\d+)*)", title)
    if ticket:
        return ticket_group(ticket.group(1))
    named = [e for e in epics if re.search(rf"(?<![a-z0-9-]){re.escape(e)}(?![a-z0-9-])", prompt)]
    if len(named) == 1:
        return "beside: " + named[0]
    return "beside: " + (title.split(":")[0].strip().lower() if title else "user")


def first_prompt_of(path: Path) -> str:
    for e in read_jsonl(path):
        if e.get("type") == "user":
            return prompt_text(e)
    return ""


def scan_events(start: dt.datetime, end: dt.datetime) -> tuple[list[dict], list[str]]:
    """Every priced API response of every local session between start and end, deduplicated,
    and the first prompt of every session written to since start."""
    root = Path(os.path.expanduser("~")) / ".claude" / "projects"
    seen: set[str] = set()
    events, prompts = [], []
    for main in sorted(root.glob("*/*.jsonl")):
        files = [main, *sorted((main.parent / main.stem / "subagents").glob("*.jsonl"))]
        files = [f for f in files if dt.datetime.fromtimestamp(f.stat().st_mtime, dt.timezone.utc) >= start]
        if not files:
            continue
        prompt = first_prompt_of(main)
        prompts.append(prompt)
        for f in files:
            for e in read_jsonl(f):
                msg = e.get("message")
                if e.get("type") != "assistant" or not isinstance(msg, dict) or not e.get("timestamp"):
                    continue
                usage, model = msg.get("usage"), msg.get("model")
                if not usage or not model or model.startswith("<"):
                    continue
                ts = parse_ts(e["timestamp"])
                if not start <= ts < end:
                    continue
                key = msg.get("id") or e.get("uuid")
                if key in seen:
                    continue
                seen.add(key)
                tokens = empty_tokens()
                add_usage(tokens, usage)
                events.append({"ts": ts, "usd": cost_of(model, tokens), "project": main.parent.name,
                               "session": main.stem, "prompt": prompt})
    events.sort(key=lambda e: e["ts"])
    return events, prompts


def epic_window(slug: str) -> tuple[dt.datetime, dt.datetime] | None:
    """First to last transcript entry of the epic's Epic Lead sessions (a re-drive counts too)."""
    root = Path(os.path.expanduser("~")) / ".claude" / "projects"
    stamps = []
    for main in root.glob("*/*.jsonl"):
        if epic_lead_slug(first_prompt_of(main)) == slug:
            stamps += [parse_ts(e["timestamp"]) for e in read_jsonl(main) if e.get("timestamp")]
    return (min(stamps), max(stamps)) if stamps else None


def load_all_snapshots(limits_dir: Path | None) -> list[dict]:
    if not limits_dir or not limits_dir.is_dir():
        return []
    snaps = [s for f in limits_dir.glob("*-limits.jsonl") for s in read_jsonl(f)
             if (s.get("seven_day") or {}).get("utilization") is not None]
    return sorted(snaps, key=lambda s: s["ts"])


def fit_ratio(snaps: list[dict], events: list[dict]) -> dict | None:
    """USD (API-equiv.) of all local sessions per weekly pp, over stretches of >= FIT_MIN_PP pp.

    The weekly window is the account's; usage this machine does not see (another machine,
    claude.ai) lands in the same pp, so the ratio is an average that includes it.
    """
    stretches = []
    a = snaps[0] if snaps else None
    for b in snaps[1:]:
        if not same_window(a["seven_day"].get("resets_at"), b["seven_day"].get("resets_at")):
            a = b
            continue
        pp = b["seven_day"]["utilization"] - a["seven_day"]["utilization"]
        if pp >= FIT_MIN_PP:
            t0, t1 = parse_ts(a["ts"]), parse_ts(b["ts"])
            usd = sum(e["usd"] or 0 for e in events if t0 <= e["ts"] < t1)
            stretches.append((pp, usd))
            a = b
    if len(stretches) < FIT_MIN_STRETCHES:
        return None
    pp, usd = sum(s[0] for s in stretches), sum(s[1] for s in stretches)
    per = [s[1] / s[0] for s in stretches]
    return {"usd_per_pp": round(usd / pp, 2), "stretches": len(stretches), "pp": round(pp, 1),
            "min": round(min(per), 2), "max": round(max(per), 2)}


def weekly_now(now: dict | None, last: dict | None, at: dt.datetime) -> dict | None:
    """The weekly window now: live when the source answered, else the last snapshot while its window lasts."""
    if now and now["seven_day"]["utilization"] is not None:
        w = {"source": "live", **now["seven_day"]}
    elif last:
        w = {"source": f"snapshot {last['ts']}", **last["seven_day"]}
        reset = w.get("resets_at")
        if reset and parse_ts(reset) <= at:
            w = {"source": f"snapshot {last['ts']}, its window has reset since", "utilization": None,
                 "resets_at": None}
    else:
        return None
    w["pp_left"] = None if w["utilization"] is None else round(100 - w["utilization"], 1)
    return w


def build_usage(start: dt.datetime, end: dt.datetime, project: str, limits_dir: Path | None,
                now: dict | None = None, epic: str | None = None) -> dict:
    snaps = load_all_snapshots(limits_dir)
    fit_from = min(start, end - dt.timedelta(days=FIT_DAYS))
    events, prompts = scan_events(fit_from, end)
    fit_snaps = [s for s in snaps if fit_from <= parse_ts(s["ts"]) <= end]
    ratio = fit_ratio(fit_snaps, events)
    prefix = project_dir_name(project)
    epics = {s for s in map(epic_lead_slug, prompts) if s}
    # A Ticket Lead's launcher is its Epic Lead: that ties a ticket group (4.x) to the epic. A set,
    # because refs restart in each initiative, so another epic can have the same group.
    epic_groups = set()
    for prompt in prompts:
        brief, launcher = STAGE_BRIEF.search(prompt), LAUNCHER.search(prompt)
        if brief and launcher and launcher.group(1) == f"Epic lead: {epic}":
            epic_groups.add(ticket_group(brief.group(1)))
    kinds: dict[str, dict] = {}
    unpriced = 0
    for e in events:
        if e["ts"] < start:
            continue
        kind = session_kind(e["project"], prefix, e["prompt"], epics)
        k = kinds.setdefault(kind, {"sessions": set(), "usd": 0.0})
        k["sessions"].add(e["session"])
        if e["usd"] is None:
            unpriced += 1
        k["usd"] += e["usd"] or 0
    total = sum(k["usd"] for k in kinds.values())
    rows = []
    for name, k in kinds.items():
        rows.append({"kind": name, "sessions": len(k["sessions"]), "usd": round(k["usd"], 2),
                     "weekly_pp": round(k["usd"] / ratio["usd_per_pp"], 1) if ratio else None,
                     "share": round(100 * k["usd"] / total, 1) if total else 0.0})
    group = {"ticket": 0, "lead": 1, "beside": 2, "other": 3}
    rows.sort(key=lambda r: (group[r["kind"].split()[0].rstrip(":")], -r["usd"]))
    window_snaps = [s for s in snaps if start <= parse_ts(s["ts"]) <= end]
    w = weekly_now(now, snaps[-1] if snaps else None, dt.datetime.now(dt.timezone.utc))
    share = None
    if epic:
        mine = [r for r in rows if r["kind"] in (f"lead: {epic}", f"beside: {epic}")
                or r["kind"] in epic_groups]
        usd = sum(r["usd"] for r in mine)
        pp = round(usd / ratio["usd_per_pp"], 1) if ratio else None
        share = {"slug": epic, "kinds": [r["kind"] for r in mine], "usd": round(usd, 2), "weekly_pp": pp,
                 "fits_now": None if pp is None or not w or w["pp_left"] is None else pp <= w["pp_left"]}
    return {
        "from": start.isoformat(timespec="seconds"),
        "to": end.isoformat(timespec="seconds"),
        "kinds": rows,
        "total": {"usd": round(total, 2),
                  "weekly_pp": round(total / ratio["usd_per_pp"], 1) if ratio else None},
        "epic": share,
        "ratio": ratio,
        "unpriced_responses": unpriced,
        "measured_weekly": chain_delta(window_snaps, "seven_day"),
        "weekly_now": w,
    }


def usage_markdown(u: dict) -> str:
    lines = [
        f"**Usage {u['from']} to {u['to']}** (every Claude Code session on this machine)",
        "",
        "| Kind | Sessions | API-equiv. USD | Weekly pp (est.) | Share |",
        "|---|---|---|---|---|",
    ]
    for r in u["kinds"] + [{"kind": "**total**", "sessions": sum(r["sessions"] for r in u["kinds"]),
                            "share": 100.0 if u["kinds"] else 0.0, **u["total"]}]:
        pp = "n/a" if r["weekly_pp"] is None else f"{r['weekly_pp']:g}"
        lines.append(f"| {r['kind']} | {r['sessions']} | {r['usd']:.2f} | {pp} | {r['share']:g}% |")
    lines.append("")
    f = u["ratio"]
    if f:
        lines.append(
            f"Weekly pp (est.): USD / {f['usd_per_pp']:g} USD per weekly pp, fitted over {f['stretches']} stretches "
            f"of at least {FIT_MIN_PP} pp ({f['pp']:g} pp, {f['min']:g} to {f['max']:g} USD per pp) from the "
            f"usage snapshots of the last {FIT_DAYS} days. Usage this machine does not see (another machine, "
            "claude.ai) is in the ratio as an average.")
    else:
        lines.append(f"Weekly pp (est.): n/a, fewer than {FIT_MIN_STRETCHES} snapshot stretches of "
                     f"{FIT_MIN_PP} pp to fit the ratio; read the USD shares only.")
    if u["unpriced_responses"]:
        lines.append(f"{u['unpriced_responses']} responses of a model with no price are left out of USD.")
    m = u["measured_weekly"]
    if m:
        mark = " (at least: the window reset in between)" if m["partial"] else ""
        lines.append(f"Measured by the snapshots in the window, {m['from']} to {m['to']}: +{m['pp']:g} pp{mark}.")
    w = u["weekly_now"]
    if w and w["utilization"] is not None:
        lines.append(f"Weekly limit now ({w['source']}): {w['utilization']:g}% used, {w['pp_left']:g} pp left "
                     f"until {w['resets_at']}.")
    elif w:
        lines.append(f"Weekly limit now: unknown ({w['source']}).")
    e = u.get("epic")
    if e:
        pp = "n/a" if e["weekly_pp"] is None else f"{e['weekly_pp']:g} pp"
        verdict = {True: "fits in the pp left now", False: "does NOT fit in the pp left now",
                   None: "fit unknown"}[e["fits_now"]]
        lines.append(f"Epic {e['slug']} share ({', '.join(e['kinds']) or 'no rows'}): {e['usd']:.2f} USD, {pp}; "
                     f"another epic of this size {verdict}. The Program and Initiative Leads come on top.")
    return "\n".join(lines)


def cmd_usage(args) -> int:
    if args.epic:
        window = epic_window(args.epic)
        if not window:
            raise SystemExit(f"error: no Epic Lead transcript for {args.epic}")
        start, end = window[0], window[1] + dt.timedelta(seconds=1)  # the Lead's last response counts
    else:
        if not args.start:
            raise SystemExit("error: give --epic or --from")
        start = parse_ts(args.start)
        end = None
    if args.end:
        end = parse_ts(args.end)
    end = end or dt.datetime.now(dt.timezone.utc)
    if start.tzinfo is None or end.tzinfo is None:
        raise SystemExit("error: --from and --to need a UTC offset, e.g. 2026-12-05T23:00:00+00:00")
    if start >= end:
        raise SystemExit(f"error: the window is empty: {start.isoformat()} is not before {end.isoformat()}")
    try:
        now = fetch_windows()
    except Exception:
        now = None
    limits_dir = Path(os.path.expandvars(args.limits_dir)) if args.limits_dir else None
    u = build_usage(start, end, args.project, limits_dir, now, args.epic)
    print(json.dumps(u, indent=2) if args.json else usage_markdown(u))
    return 0


def main(argv: list[str] | None = None) -> int:
    for stream in (sys.stdout, sys.stderr):
        if hasattr(stream, "reconfigure"):
            stream.reconfigure(encoding="utf-8")
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = p.add_subparsers(dest="cmd", required=True)
    lim = sub.add_parser("limit", help="append a usage-limit snapshot")
    lim.add_argument("--log", required=True)
    lim.add_argument("--ref", required=True)
    lim.add_argument("--stage", required=True, choices=STAGES)
    lim.add_argument("--attempt", type=int, default=1)
    lim.add_argument("--event", required=True, choices=("start", "end"))
    rep = sub.add_parser("report", help="measure one ticket's stages from its worktree's transcripts")
    rep.add_argument("--ref", required=True)
    rep.add_argument("--worktree", required=True)
    rep.add_argument("--limits")
    rep.add_argument("--title")
    rep.add_argument("--append", help="append the report as one JSON line to this file")
    rep.add_argument("--json", action="store_true")
    rep.add_argument("--allow-empty", action="store_true",
                     help="no transcripts for the worktree: write a line with no stages instead of failing")
    summ = sub.add_parser("summary", help="aggregate an epic's build-metrics.jsonl per stage")
    summ.add_argument("--metrics", required=True)
    summ.add_argument("--limits-dir", help="folder of <ref>-limits.jsonl, for metrics lines recorded without snapshots")
    summ.add_argument("--json", action="store_true")
    use = sub.add_parser("usage", help="every local session's API-equiv. USD and weekly-limit share in a window")
    use.add_argument("--epic", help="window: first to last entry of this epic's Epic Lead sessions")
    use.add_argument("--from", dest="start", help="window start, ISO time with a UTC offset")
    use.add_argument("--to", dest="end", help="window end (default: the epic window's end, else now)")
    use.add_argument("--project", default=os.getcwd(),
                     help="main checkout; sessions in it and in its worktrees are this project's (default: cwd)")
    use.add_argument("--limits-dir", help="folder of <ref>-limits.jsonl, to fit USD per weekly pp")
    use.add_argument("--json", action="store_true")
    args = p.parse_args(argv)
    return {"limit": cmd_limit, "report": cmd_report, "summary": cmd_summary, "usage": cmd_usage}[args.cmd](args)


if __name__ == "__main__":
    sys.exit(main())
