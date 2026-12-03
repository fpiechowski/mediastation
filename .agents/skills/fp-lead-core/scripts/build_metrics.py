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
  summary --metrics FILE [--json]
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

# USD per million tokens, Anthropic first-party API list prices (cached 2026-11-03).
# Cache writes: 1.25x input for the 5-minute TTL, 2x for the 1-hour TTL.
# The subscription is not billed per token: this is an API-equivalent figure for comparison.
PRICES = {
    "claude-opus-5-5": {"input": 4.00, "output": 20.00, "cache_read": 0.20},
    "claude-sonnet-5-5": {"input": 2.00, "output": 10.00, "cache_read": 0.10},
    "claude-haiku-5-5": {"input": 0.10, "output": 0.50, "cache_read": 0.01},
}

# Transcript entries that are part of a turn's work. `queue-operation` and the like are stamped
# when the next prompt arrives, so counting them would stretch a turn over the wait before it.
TURN_ENTRY_TYPES = ("user", "assistant", "attachment")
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
    active = sum((max(turn) - min(turn)).total_seconds() for turn in turns if turn)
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
        "Wall: first to last transcript entry. Active: the sum of its turns, prompt to last entry, so time spent waiting for a child session is left out. "
        "USD: API list prices, for comparison only. 5h pp and Weekly pp: percentage points the plan's "
        "5-hour and weekly usage windows grew between the stage's start and end snapshots; other "
        "sessions running at the same time count too, and the source reports whole percents, so a "
        "short stage often shows +0 and the weekly figure means most per ticket and per epic.",
    ]
    return "\n".join(lines)


def cmd_limit(args) -> int:
    entry = {
        "ts": dt.datetime.now(dt.timezone.utc).isoformat(timespec="seconds"),
        "ref": args.ref,
        "stage": args.stage,
        "attempt": args.attempt,
        "event": args.event,
    }
    try:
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
        for window in ("five_hour", "seven_day"):
            w = data.get(window) or {}
            entry[window] = {"utilization": w.get("utilization"), "resets_at": w.get("resets_at")}
        if entry["five_hour"]["utilization"] is None:
            raise ValueError("response has no five_hour.utilization")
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
    measured = [t for t in tickets if t["seven_day_pp"] is not None]
    weekly = {
        # During the builds: each ticket's own weekly growth, summed.
        "builds_pp": round(sum(t["seven_day_pp"] for t in measured), 1),
        "builds_tickets": [t["ref"] for t in measured],
        "builds_usd": round(sum(t["cost_usd"] or 0 for t in measured), 2),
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
        lines.append(
            f"Weekly limit during the builds: +{w['builds_pp']:g} pp over {len(w['builds_tickets'])} "
            f"tickets ({', '.join(w['builds_tickets'])}){per_pp}."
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


def main(argv: list[str] | None = None) -> int:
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
    args = p.parse_args(argv)
    return {"limit": cmd_limit, "report": cmd_report, "summary": cmd_summary}[args.cmd](args)


if __name__ == "__main__":
    sys.exit(main())
