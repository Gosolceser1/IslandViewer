#!/usr/bin/env python3
"""Export one decompiled view (Pseudo C / HLIL / MLIL / LLIL) for every function in an address range.

    python -I tools/annore/bn_range_corpus.py --start 0x140c50000 --end 0x140c80000
    python -I tools/annore/bn_range_corpus.py --start 0x141d00000 --end 0x141dd0000 --level hlil

The result is one grep-able file with `// ==== 0xADDR name (start..end)` headers, so a whole subsystem
can be searched at once (`rg "\\+0x70" corpus.c`) instead of paying one MCP round-trip per question.
Functions come from `docs/generated/anno1800-functions-bn.tsv` (the full Binary Ninja export); the
decompiler is queried by function start, which is what `bn_function_decompile` requires.

Resumable: addresses already present in the output file are skipped, so a dropped MCP session costs
only the current row. The default output lives under `%TEMP%\\opencode\\bncorpus\\`, not in the repo.
"""
import argparse
import os
import re
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from bn_step import BnMcp  # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
INDEX = os.path.join(ROOT, "docs", "generated", "anno1800-functions-bn.tsv")
MARK = re.compile(r"^// ==== 0x([0-9a-f]+)", re.M)
BLOCK = re.compile(r"````[a-z0-9-]*\n(.*?)````", re.S)


def load_rows(path, lo, hi):
    rows = []
    with open(path, "r", encoding="utf-8") as fh:
        for line in fh:
            if line.startswith("#") or not line.strip():
                continue
            cells = line.rstrip("\n").split("\t")
            if len(cells) < 4 or not cells[0].startswith("0x"):
                continue
            try:
                addr = int(cells[0], 16)
                low = int(cells[2], 16)
                high = int(cells[3], 16)
            except ValueError:
                continue
            if lo <= addr < hi:
                rows.append((addr, cells[1], low, high))
    rows.sort()
    return rows


def done_addresses(path):
    done = set()
    if not os.path.exists(path):
        return done
    with open(path, "r", encoding="utf-8") as fh:
        for line in fh:
            m = MARK.match(line)
            if m:
                done.add(int(m.group(1), 16))
    return done


def extract(text):
    m = BLOCK.search(text)
    return m.group(1).rstrip() if m else text.strip()


def main(argv):
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--start", required=True, help="first function address, VA")
    ap.add_argument("--end", required=True, help="exclusive end, VA")
    ap.add_argument("--level", default="pseudo", choices=["pseudo", "hlil", "mlil", "llil"])
    ap.add_argument("--out", help="output file (default: %%TEMP%%\\opencode\\bncorpus\\<range>-<level>.c)")
    ap.add_argument("--limit", type=int, default=0, help="stop after N new functions (0 = all)")
    ap.add_argument("--sleep", type=float, default=0.0)
    ap.add_argument("--index", default=INDEX)
    args = ap.parse_args(argv)

    lo, hi = int(args.start, 0), int(args.end, 0)
    if hi <= lo:
        raise SystemExit("--end must be above --start")
    if not args.out:
        out_dir = os.path.join(os.environ.get("TEMP", "."), "opencode", "bncorpus")
        out = os.path.join(out_dir, "%x-%x-%s.c" % (lo, hi, args.level))
    else:
        out = os.path.abspath(args.out)
    os.makedirs(os.path.dirname(out), exist_ok=True)

    rows = load_rows(args.index, lo, hi)
    done = done_addresses(out)
    todo = [row for row in rows if row[0] not in done]
    if args.limit:
        todo = todo[: args.limit]
    print("range 0x%x..0x%x: %d function(s), %d already in corpus, %d to fetch -> %s" % (
        lo, hi, len(rows), len(done), len(todo), out), file=sys.stderr)
    if not todo:
        return 0

    mcp = BnMcp()
    mcp.connect()
    mode = "a" if os.path.exists(out) else "w"
    failed = 0
    with open(out, mode, encoding="utf-8", newline="\n") as fh:
        for i, (addr, name, low, high) in enumerate(todo, 1):
            hexaddr = "0x%x" % addr
            try:
                if args.level == "pseudo":
                    text = mcp.call("bn_function_decompile", {"function": hexaddr, "limit": 4000})
                else:
                    text = mcp.call("bn_function_il", {"function": hexaddr, "level": args.level})
                body = extract(text)
            except Exception as exc:  # MCP error, timeout, session drop: keep the row and continue
                body = "// ERROR: %s" % str(exc).replace("\n", " ")[:300]
                failed += 1
            fh.write("// ==== 0x%x %s (%s..%s)\n" % (addr, name, "0x%x" % low, "0x%x" % high))
            fh.write(body.rstrip() + "\n\n")
            fh.flush()
            if i % 25 == 0 or i == len(todo):
                print("  %d/%d (%.1f%%) failed=%d" % (i, len(todo), 100.0 * i / len(todo), failed),
                      file=sys.stderr)
            if args.sleep:
                time.sleep(args.sleep)
    print("done: %d fetched, %d failed -> %s" % (len(todo), failed, out), file=sys.stderr)
    return 0 if failed == 0 else 1


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
