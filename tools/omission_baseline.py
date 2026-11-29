"""Code-based omission baseline for the all-island gate.

Every viewer run writes %LOCALAPPDATA%\\IslandEditor\\log\\runs\\<session>\\summary.json with a
`codes` table (RO-* omissions, NF-* not-found, CLAMP-* clamps, ...) and the `island` it ran.
Codes come from Log.OmissionCode / Log.NotFoundCode, so they survive changes to the wording of a
log line, unlike the events.jsonl `key` (call site + template).

  build    newest run per island (optionally since a time) -> one baseline JSON
  compare  the same collection against a baseline: a code an island did not have is a FAILURE,
           a changed count is a DELTA (reported, not failed); missing islands are listed

  python -I tools/omission_baseline.py build   --since 2026-11-07T05:00 --out docs/anno1800/audit/OMISSION-BASELINE-2026-11-07.json
  python -I tools/omission_baseline.py compare --since 2026-11-08T00:00 --baseline docs/anno1800/audit/OMISSION-BASELINE-2026-11-07.json

Exit code: 0 = no new code, 1 = at least one new code (or an uncoded RO-OTHER/NF-OTHER), 2 = usage.
"""
import argparse
import datetime as dt
import json
import os
import sys

RUNS = os.path.join(os.environ.get("LOCALAPPDATA", ""), "IslandEditor", "log", "runs")
# RunRetention archives each pruned run's summary.json here (the run folder's trace.tsv is tens of MB,
# the summary is a few KB). A 300-island gate has more runs than the retention window, so without this
# archive a population baseline could never be built.
SUMMARIES = os.path.join(os.environ.get("LOCALAPPDATA", ""), "IslandEditor", "log", "summaries")


def parse_finished(value):
    """`finished` is written as ISO by current builds and as MM/dd/yyyy HH:mm:ss by older ones.

    Comparing the strings lexicographically drops every locale-formatted run ('1' < '2'), which
    made a 300-island gate look like 257. Parse both forms; an unparsable value sorts first.
    """
    text = (value or "")[:19]
    for fmt in ("%Y-%m-%dT%H:%M:%S", "%m/%d/%Y %H:%M:%S"):
        try:
            return dt.datetime.strptime(text, fmt)
        except ValueError:
            pass
    return dt.datetime.min


def collect(since):
    """Newest summary per island: {island: {"codes": {...}, "session": str, "finished": str, "lint": [...]}}.

    Reads both live run folders (`runs/<session>/summary.json`) and the retention archive
    (`summaries/<session>.json`), so a population gate larger than the retention window is still
    fully representable.
    """
    since_time = parse_finished(since) if since else dt.datetime.min
    best = {}

    def offer(path, session):
        try:
            with open(path, encoding="utf-8") as f:
                s = json.load(f)
        except (OSError, json.JSONDecodeError):
            return
        island = s.get("island") or ""
        finished = s.get("finished") or ""
        if not island or parse_finished(finished) < since_time:
            return
        if island not in best or parse_finished(finished) > parse_finished(best[island]["finished"]):
            best[island] = {"codes": s.get("codes") or {}, "session": session, "finished": finished,
                            "lint": s.get("lint") or [], "result": s.get("result")}

    for session in os.listdir(RUNS) if os.path.isdir(RUNS) else []:
        path = os.path.join(RUNS, session, "summary.json")
        if os.path.isfile(path):
            offer(path, session)
    for name in os.listdir(SUMMARIES) if os.path.isdir(SUMMARIES) else []:
        path = os.path.join(SUMMARIES, name)
        if os.path.isfile(path) and name.endswith(".json"):
            offer(path, name[:-5])
    return best


def build(args):
    runs = collect(args.since)
    if not runs:
        print(f"NOT FOUND  no summary.json with an island under {RUNS}" + (f" since {args.since}" if args.since else ""))
        return 2
    baseline = {
        "_meta": {"built": dt.datetime.now().isoformat(timespec="seconds"), "since": args.since,
                  "islands": len(runs), "source": RUNS, "rule": "per island: no new code; counts are deltas"},
        "islands": {i: dict(sorted(r["codes"].items())) for i, r in sorted(runs.items())},
    }
    os.makedirs(os.path.dirname(os.path.abspath(args.out)), exist_ok=True)
    with open(args.out, "w", encoding="utf-8", newline="\n") as f:
        json.dump(baseline, f, indent=2)
    codes = sorted({c for r in runs.values() for c in r["codes"]})
    print(f"baseline {args.out}: {len(runs)} island(s), {len(codes)} distinct code(s)")
    return 0


def compare(args):
    with open(args.baseline, encoding="utf-8") as f:
        base = json.load(f)["islands"]
    runs = collect(args.since)
    new_codes, deltas, uncoded = [], [], []
    for island, run in sorted(runs.items()):
        before = base.get(island)
        if before is None:
            deltas.append(f"{island}: not in the baseline (new island, {len(run['codes'])} code(s))")
            continue
        for code, count in sorted(run["codes"].items()):
            if code in ("RO-OTHER", "NF-OTHER"):
                uncoded.append(f"{island}: {code} x{count} (session {run['session']})")
            if code not in before:
                new_codes.append(f"{island}: NEW {code} x{count} (session {run['session']})")
            elif before[code] != count:
                deltas.append(f"{island}: {code} {before[code]} -> {count}")
        for code in sorted(set(before) - set(run["codes"])):
            deltas.append(f"{island}: {code} gone ({before[code]} -> 0)")
    missing = sorted(set(base) - set(runs))
    print(f"compare {len(runs)} run island(s) against {len(base)} baseline island(s)")
    for line in new_codes:
        print("FAIL  " + line)
    for line in uncoded:
        print("FAIL  uncoded " + line)
    for line in deltas:
        print("delta " + line)
    if missing:
        print(f"NOT FOUND  {len(missing)} baseline island(s) have no run" + (f" since {args.since}" if args.since else "")
              + ": " + ", ".join(missing[:20]) + (" ..." if len(missing) > 20 else ""))
    print(f"result: {len(new_codes)} new code(s), {len(uncoded)} uncoded, {len(deltas)} delta(s), {len(missing)} missing island(s)")
    return 1 if new_codes or uncoded else 0


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = p.add_subparsers(dest="cmd", required=True)
    b = sub.add_parser("build"); b.add_argument("--since"); b.add_argument("--out", required=True)
    c = sub.add_parser("compare"); c.add_argument("--since"); c.add_argument("--baseline", required=True)
    args = p.parse_args()
    return build(args) if args.cmd == "build" else compare(args)


if __name__ == "__main__":
    sys.exit(main())
