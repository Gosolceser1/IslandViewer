"""Compile every pass entry point reported by preprocess.py with DXC and summarise the result.

This answers one question with a number: how much of the game's rendering code can we actually
build? Each (effect file, stage, entry point) triple is compiled from the ORIGINAL source name
(the pre-processed tree mirrors the shipped tree), so a failure names the real shipped pass.

Usage:
    python compile_all.py --prepped <dir> --effects <effects.json> [--dxc <path>] [--json <out>]
"""
from __future__ import annotations

import argparse
import json
import subprocess
import sys
from pathlib import Path


def find_dxc() -> str | None:
    roots = [
        Path(r"C:\Program Files (x86)\Windows Kits\10\bin"),
        Path(r"C:\Program Files\Windows Kits\10\bin"),
    ]
    best = None
    for root in roots:
        if not root.is_dir():
            continue
        for candidate in root.glob("*/x64/dxc.exe"):
            if best is None or str(candidate) > str(best):
                best = candidate
    return str(best) if best else None


def first_error(text: str) -> tuple[str, str]:
    """Return (raw first error line, folded message for grouping).

    The raw line keeps the symbol the compiler names — blanking it (as an earlier version did)
    destroys the only datum that identifies the missing symbol.
    """
    for line in text.splitlines():
        if "error:" in line:
            raw = line.split("error:", 1)[1].strip()
            out, in_q = [], False
            for ch in raw:
                if ch == "'":
                    in_q = not in_q
                    out.append("'X'")
                elif in_q:
                    continue
                else:
                    out.append(ch)
            return raw, "".join(out).strip()
    return "", ""


def main(argv=None) -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--prepped", required=True)
    ap.add_argument("--effects", required=True)
    ap.add_argument("--dxc", default=None)
    ap.add_argument("--json", default=None)
    ap.add_argument("--limit", type=int, default=0, help="compile at most N entries (0 = all)")
    args = ap.parse_args(argv)

    dxc = args.dxc or find_dxc()
    if not dxc:
        print("dxc.exe not found", file=sys.stderr)
        return 2

    prepped = Path(args.prepped)
    effects = json.loads(Path(args.effects).read_text(encoding="utf-8"))

    jobs = []
    for rel, techniques in effects.items():
        seen = set()
        for tech in techniques:
            for e in tech["entries"]:
                key = (e["stage"], e["entry"])
                if key in seen:
                    continue
                seen.add(key)
                jobs.append((rel, tech["technique"], e["stage"], e["entry"]))
    if args.limit:
        jobs = jobs[: args.limit]

    results = []
    for rel, tech, stage, entry in jobs:
        fx = prepped / rel
        cwd = fx.parent
        proc = subprocess.run(
            [dxc, "-T", stage, "-E", entry, fx.name, "-Fo", "NUL"],
            cwd=str(cwd),
            capture_output=True,
            text=True,
            errors="replace",
        )
        raw, err = first_error(proc.stdout + proc.stderr)
        results.append(
            {
                "file": rel,
                "technique": tech,
                "stage": stage,
                "entry": entry,
                "ok": proc.returncode == 0,
                "error": err,
                "error_raw": raw,
            }
        )

    ok = sum(1 for r in results if r["ok"])
    by_stage = {}
    for r in results:
        s = by_stage.setdefault(r["stage"], [0, 0])
        s[1] += 1
        if r["ok"]:
            s[0] += 1
    errs = {}
    for r in results:
        if not r["ok"] and r["error"]:
            errs[r["error"]] = errs.get(r["error"], 0) + 1

    print(f"entry points compiled: {len(results)}")
    print(f"  pass: {ok}")
    print(f"  fail: {len(results) - ok}")
    print("\nby stage  pass/total")
    for stage, (p, t) in sorted(by_stage.items()):
        print(f"  {stage:<8} {p}/{t}")
    print("\ntop failure reasons")
    for msg, n in sorted(errs.items(), key=lambda kv: -kv[1])[:12]:
        print(f"  {n:4}x  {msg[:110]}")

    if args.json:
        Path(args.json).parent.mkdir(parents=True, exist_ok=True)
        Path(args.json).write_text(json.dumps(results, indent=1), encoding="utf-8")
        print(f"\nresults -> {args.json}")
    return 0 if ok == len(results) else 1


if __name__ == "__main__":
    raise SystemExit(main())
