#!/usr/bin/env python3
"""Family pass: derive conservative structural labels from decompiled bodies.

    python -I tools/annore/bn_family_pass.py [--dry]

For every remaining ledger row, decompile and match a small set of *precise* templates whose
label is read off the body itself (field offsets, bit indices, stub shape, hash constants). Rows
that do not match a template are left in the ledger for manual reading.

Output: %TEMP%\\anno1800-family-pass.tsv  address, label, confidence, evidence
        stdout: per-template counts + a few samples
No ledger/identified file is modified by this script; the rows are appended only after review.
"""
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from bn_step import BnMcp  # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
LEDGER = os.path.join(ROOT, "docs", "generated", "anno1800-functions-engine-unknown.tsv")
OUT = os.path.join(os.environ.get("TEMP", "."), "anno1800-family-pass.tsv")
PSEUDO = re.compile(r"`{4}bn-pseudoc\n(.*?)`{4}", re.S)


def body_of(text):
    m = PSEUDO.search(text)
    return m.group(1) if m else None


def templates(body):
    """Return (label, confidence, evidence) or None. Order = most specific first."""
    lines = [ln.strip() for ln in body.splitlines() if ln.strip()]
    stmts = [ln for ln in lines if ln not in ("{", "}")]
    # drop the signature line
    if stmts:
        stmts = stmts[1:]

    # 1. stubs
    if not stmts:
        return ("empty default override (void)", "confirmed", "body has no statements")
    one = [s.rstrip(";").replace(" ", "") for s in stmts]
    if len(one) == 1:
        if one[0] == "return":
            return ("empty default override (void)", "confirmed", "body is a bare return")
        if one[0] in ("return0", "returnnullptr", "result=0;returnresult"):
            return ("default override returning 0/null", "confirmed", "body returns a zero/null constant")
        if one[0] == "return1":
            return ("default override returning 1", "confirmed", "body returns 1")

    # 2. grid packed-word bit test: ... >> N) & 1
    m = re.search(r">>\s*(0x[0-9a-f]+|\d+)\)\s*&\s*1", body)
    if m:
        bit = m.group(1)
        return ("grid packed-word bit %s test" % bit, "structure",
                "body returns (word >> %s) & 1" % bit)

    # 3. 0x38-stride record, field offset read
    if "0x38" in body:
        m = re.search(r"0x38\s*\+\s*\w+\s*\+\s*(0x[0-9a-f]+)\)", body)
        if not m:
            m = re.search(r"\+ (0x[0-9a-f]+)\s*\*\s*0x38", body)
        if m:
            off = m.group(1)
            return ("0x38-stride record field [%s] accessor" % off, "structure",
                    "body indexes a 0x38-stride record and reads %s" % off)

    # 4. FNV constants
    if "0x1000193" in body:
        return ("computes an FNV-1a 32 hash (purpose not classified)", "structure",
                "body contains the FNV-1a 32 prime 0x1000193")
    if "0x100000001b3" in body or "0xcbf29ce484222325" in body or "-0x340d631b7bdddcdb" in body:
        return ("computes an FNV-1a 64 hash (purpose not classified)", "structure",
                "body contains the FNV-1a 64 basis/prime")

    # 5. thread-local access
    if "gsbase" in body or "ThreadLocalStoragePointer" in body:
        return ("thread-local state access (slot not classified)", "structure",
                "body reads the TEB ThreadLocalStoragePointer")

    # 6. free helper
    if "j_j_free" in body or "__builtin_free" in body:
        return ("frees an owned pointer", "structure", "body calls the free primitive")

    # 7. guarded vtable forwarder
    m = re.search(r"/\* jump -> \*\(\*", body)
    if m:
        return ("guarded vtable forwarder", "structure", "body tail-jumps through a vtable slot")

    # 8. scope-lock guard: arg2 == &data_X ... return &data_Y
    m = re.search(r"arg2 == &(data_[0-9a-f]+)", body)
    if m:
        rets = re.findall(r"return &(?:\*\(?)?" + r"(data_[0-9a-f]+)", body)
        if rets:
            return ("scope-lock guard check (%s)" % m.group(1), "structure",
                    "guards arg2 against &%s and returns &%s" % (m.group(1), rets[0]))

    # 9. thin forwarder: one tail-call statement
    calls = re.findall(r"return (j?_?sub_[0-9a-f]+)\(", body)
    if len(calls) == 1 and body.count("return") == 1:
        return ("thin forwarder to %s" % calls[0], "structure",
                "the whole body is a tail-call to %s" % calls[0])

    return None


def main(argv):
    dry = "--dry" in argv
    rows = []
    with open(LEDGER, "r", encoding="utf-8") as fh:
        for line in fh:
            if line.startswith(("#", "address\t")):
                continue
            c = line.rstrip("\n").split("\t")
            if len(c) >= 6 and c[0].startswith("0x"):
                rows.append(c[0])

    mcp = BnMcp()
    mcp.connect()
    out = []
    counts = {}
    for addr in rows:
        try:
            text = mcp.call("bn_function_decompile", {"function": addr, "limit": 400})
        except Exception:
            continue
        body = body_of(text)
        if body is None:
            continue
        hit = templates(body)
        if not hit:
            continue
        label, conf, ev = hit
        counts[label.split(" [")[0]] = counts.get(label.split(" [")[0], 0) + 1
        out.append((addr, label, conf, ev))

    with open(OUT, "w", encoding="utf-8") as fh:
        fh.write("# Generated by tools/annore/bn_family_pass.py: template-derived rows (review before commit)\n")
        fh.write("address\tlabel\tconfidence\tevidence\n")
        for r in out:
            fh.write("%s\t%s\t%s\t%s\n" % r)

    print("scanned %d rows, matched %d (%.1f%%)" % (len(rows), len(out), 100.0 * len(out) / max(1, len(rows))))
    for k, v in sorted(counts.items(), key=lambda kv: -kv[1]):
        print("   %-52s %d" % (k, v))
    print("wrote", OUT)
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
