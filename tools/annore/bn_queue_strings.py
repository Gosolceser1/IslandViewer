#!/usr/bin/env python3
"""Label the gated function queue by the strings its body references.

    python -I tools/annore/bn_queue_strings.py

The engine's own log strings (`namespace::Class::Method`), data paths and config keys are RIP-relative
loads in the body. This scans every `LEA`/`MOV` r64,[rip+disp] in the code sections, keeps the targets
that point at printable ASCII in the data sections, and attributes each reference to the function whose
extent contains the instruction. A survivor that loads `data/shaders/fx/water_ocean.fx` is renderer code
even before its body is read.

Input : docs/generated/anno1800-functions-queue-context.tsv (gated survivors)
Output: docs/generated/anno1800-functions-queue-strings.tsv
        stdout: survivors with strings, top windows by dominant string
"""
import bisect
import os
import struct
import sys
from collections import Counter, defaultdict

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from bn_queue_gate import Pe, DEFAULT_EXE  # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
CTX = os.path.join(ROOT, "docs", "generated", "anno1800-functions-queue-context.tsv")
OUT = os.path.join(ROOT, "docs", "generated", "anno1800-functions-queue-strings.tsv")
REX = (0x48, 0x4C, 0x49, 0x4D)
DATA_NAMES = (".rdata", ".xtext", ".data", ".sdata")
DATA = []      # sorted (lo, hi, section bytes, section VA)
DATA_LO = []


def printable(va):
    """The ASCII string at va, or None; only data sections qualify (a 'string' in code is a misdecode)."""
    i = bisect.bisect_right(DATA_LO, va) - 1
    if i < 0:
        return None
    lo, hi, raw, base = DATA[i]
    if not (lo <= va < hi):
        return None
    off = va - lo
    end = raw.find(b"\0", off, min(len(raw), off + 200))
    if end < 0:
        return None
    text = raw[off:end]
    if len(text) >= 6 and all(0x20 <= c < 0x7F for c in text):
        return text.decode("ascii")
    return None


def main(argv):
    exe = DEFAULT_EXE
    if len(argv) >= 2 and argv[0] == "--exe":
        exe = argv[1]
    pe = Pe(exe)
    for s in pe.sections:
        if s["name"] in DATA_NAMES and s["raw"]:
            DATA.append((s["va"], s["va"] + len(s["raw"]), s["raw"], s["va"]))
    DATA.sort()
    DATA_LO.extend(d[0] for d in DATA)
    code = [s for s in (pe.section(".text"), pe.section(".text1")) if s]

    refs = defaultdict(list)  # instruction VA -> strings
    total = 0
    for s in code:
        raw = s["raw"]
        base = s["va"]
        for op in (b"\x8d", b"\x8b"):
            i = raw.find(op)
            while i >= 0:
                if i >= 1 and i + 6 < len(raw):
                    rex = raw[i - 1]
                    modrm = raw[i + 1]
                    if rex in REX and (modrm & 0xC7) == 0x05:
                        disp, = struct.unpack_from("<i", raw, i + 2)
                        t = base + i + 6 + disp
                    elif rex not in REX and modrm == 0x05:
                        disp, = struct.unpack_from("<i", raw, i + 2)
                        t = base + i + 6 + disp
                    else:
                        i = raw.find(op, i + 1)
                        continue
                    s_text = printable(t)
                    if s_text:
                        refs[base + i - (1 if raw[i - 1] in REX else 0)].append(s_text)
                        total += 1
                i = raw.find(op, i + 1)
    print("string references: %d  instructions: %d" % (total, len(refs)))

    rows = []
    with open(CTX, "r", encoding="utf-8") as fh:
        for line in fh:
            if line.startswith(("#", "address\t")):
                continue
            c = line.rstrip("\n").split("\t")
            if len(c) < 8:
                continue
            rows.append({"address": int(c[0], 16), "name": c[1], "size": int(c[2]), "bb": int(c[3]),
                         "window": c[4], "provenance": c[5]})
    print("survivors: %d" % len(rows))

    # instruction -> containing survivor, via sorted extents
    rows.sort(key=lambda r: r["address"])
    starts = [r["address"] for r in rows]
    strings_of = defaultdict(list)
    for va, texts in refs.items():
        i = bisect.bisect_right(starts, va) - 1
        while i >= 0 and rows[i]["address"] + max(1, rows[i]["size"]) > va:
            if rows[i]["address"] <= va:
                strings_of[rows[i]["address"]].extend(texts)
                break
            i -= 1

    have = [r for r in rows if strings_of.get(r["address"])]
    print("survivors with at least one string: %d (%.1f%%)" % (len(have), 100.0 * len(have) / max(1, len(rows))))

    window_str = defaultdict(Counter)
    for r in rows:
        for t in set(strings_of.get(r["address"], [])):
            window_str[r["window"]][t] += 1

    print("\nbusiest windows with their dominant string:")
    windows = Counter(r["window"] for r in rows)
    for w, n in windows.most_common(12):
        dom = window_str[w].most_common(1)
        print("   %s  %3d  %s" % (w, n, dom[0][0][:70] if dom else "-"))

    with open(OUT, "w", encoding="utf-8") as fh:
        fh.write("# Generated by tools/annore/bn_queue_strings.py: strings referenced inside each survivor\n")
        fh.write("address\tname\tsize\twindow\tstrings\n")
        for r in rows:
            texts = strings_of.get(r["address"], [])
            uniq = []
            for t in texts:
                if t not in uniq:
                    uniq.append(t)
            fh.write("0x%x\t%s\t%d\t%s\t%s\n" % (r["address"], r["name"], r["size"], r["window"], "; ".join(uniq[:4])))
    print("\nwrote %d rows -> %s" % (len(rows), OUT))
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
