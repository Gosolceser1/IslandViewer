"""Collect every Warning/Error event of one viewer run into a CSV and a Markdown report.

Usage:
    python -I tools/warnings_report.py <run-dir> [out-prefix]

<run-dir> is %LOCALAPPDATA%\\IslandEditor\\log\\runs\\<session> (or the session name).
The report is written next to out-prefix as <prefix>-warnings.csv and .md.
"""
from __future__ import annotations

import collections
import csv
import json
import os
import sys

ROOT = os.path.join(os.environ.get("LOCALAPPDATA", ""), "IslandEditor", "log", "runs")


def resolve(argument: str) -> str:
    if os.path.isdir(argument):
        return argument
    candidate = os.path.join(ROOT, argument)
    if os.path.isdir(candidate):
        return candidate
    raise SystemExit(f"run directory not found: {argument}")


def read_run(run: str) -> list[dict]:
    events = os.path.join(run, "events.jsonl")
    rows = []
    if not os.path.exists(events):
        return rows
    with open(events, encoding="utf-8") as fh:
        for line in fh:
            line = line.strip()
            if not line:
                continue
            try:
                e = json.loads(line)
            except json.JSONDecodeError:
                continue
            if e.get("level") not in ("Warning", "Error"):
                continue
            rows.append(e)
    return rows


def main(argv):
    if len(argv) < 2:
        print(__doc__)
        return 2
    if argv[1] == "--all":
        prefix = argv[2] if len(argv) > 2 else os.path.join(ROOT, "warnings-all")
        since = argv[3] if len(argv) > 3 else ""
        rows = []
        sessions = 0
        for name in sorted(os.listdir(ROOT)):
            run_rows = read_run(os.path.join(ROOT, name))
            if since:
                run_rows = [e for e in run_rows if e.get("ts", "") >= since]
            if run_rows:
                sessions += 1
                rows.extend(run_rows)
        run = f"all runs since {since}" if since else "all runs"
    else:
        run = resolve(argv[1])
        prefix = argv[2] if len(argv) > 2 else os.path.join(run, os.path.basename(run))
        rows = read_run(run)
        sessions = 1
    os.makedirs(os.path.dirname(os.path.abspath(prefix)) or ".", exist_ok=True)
    with open(prefix + "-warnings.csv", "w", encoding="utf-8", newline="") as fh:
        writer = csv.writer(fh)
        writer.writerow(["ts", "session", "island", "level", "kind", "code", "file", "member", "key", "text", "evidence"])
        for e in rows:
            writer.writerow([
                e.get("ts", ""), e.get("session", ""), e.get("island", ""),
                e.get("level", ""), e.get("kind", ""), e.get("code", ""),
                e.get("file", ""), e.get("member", ""), e.get("key", ""),
                e.get("text", ""), " | ".join(e.get("evidence", []) or []),
            ])
    by_code = collections.Counter(e.get("code", "UNCODED") for e in rows)
    by_kind = collections.Counter(e.get("kind", "") for e in rows)
    by_file = collections.Counter(e.get("file", "") for e in rows)
    unique = collections.OrderedDict()
    for e in rows:
        key = (e.get("code", "UNCODED"), e.get("text", ""))
        unique[key] = unique.get(key, 0) + 1
    md = []
    md.append(f"# Viewer warnings — {os.path.basename(run)}")
    md.append("")
    md.append(f"- events: {len(rows):,} warning/error line(s)")
    md.append(f"- unique: {len(unique):,}")
    md.append(f"- run(s) with warnings: {sessions:,}")
    md.append(f"- source: `{run}`")
    md.append("")
    md.append("## By code")
    md.append("")
    md.append("| code | lines |")
    md.append("|---|---:|")
    for code, count in by_code.most_common():
        md.append(f"| `{code}` | {count} |")
    md.append("")
    md.append("## By kind")
    md.append("")
    md.append("| kind | lines |")
    md.append("|---|---:|")
    for kind, count in by_kind.most_common():
        md.append(f"| `{kind}` | {count} |")
    md.append("")
    md.append("## By source file")
    md.append("")
    md.append("| file | lines |")
    md.append("|---|---:|")
    for file, count in by_file.most_common():
        md.append(f"| `{file}` | {count} |")
    md.append("")
    md.append("## Every unique warning")
    md.append("")
    for (code, text), count in unique.items():
        md.append(f"### `{code}` ×{count}")
        md.append("")
        md.append(text)
        md.append("")
    open(prefix + "-warnings.md", "w", encoding="utf-8", newline="\n").write("\n".join(md))
    print(f"{len(rows):,} warning/error line(s), {len(unique):,} unique -> {prefix}-warnings.csv/.md")
    for code, count in by_code.most_common():
        print(f"  {count:4d}  {code}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv))
