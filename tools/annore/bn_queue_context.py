#!/usr/bin/env python3
"""Attach call-graph context to the gated function queue.

    python -I tools/annore/bn_queue_context.py

For every survivor of tools/annore/bn_queue_gate.py, find its direct callers from the image's `E8 rel32`
edges, map each caller to the name our .pdata inventory already recorded (engine-functions.tsv, names
from the engine's log strings), and roll the callers up into a family (`rd3d::CTerrainIsland`, …). A
function with a caller family is placed in that subsystem even before its own body is named.

Input : docs/generated/anno1800-functions-queue-gated.tsv
        docs/anno1800/engine/engine-functions.tsv (address, size, section, named, names, fan_in, fan_out)
Output: docs/generated/anno1800-functions-queue-context.tsv
        stdout: caller families, per-window dominant family
"""
import bisect
import os
import struct
import sys
from collections import Counter, defaultdict

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from bn_queue_gate import Pe, DEFAULT_EXE  # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
GATED = os.path.join(ROOT, "docs", "generated", "anno1800-functions-queue-gated.tsv")
PDATA = os.path.join(ROOT, "docs", "anno1800", "engine", "engine-functions.tsv")
OUT = os.path.join(ROOT, "docs", "generated", "anno1800-functions-queue-context.tsv")


def load_pdata():
    entries = []  # (start, end, name)
    with open(PDATA, "r", encoding="utf-8") as fh:
        next(fh, None)
        for line in fh:
            c = line.rstrip("\n").split("\t")
            if len(c) < 5 or not c[0].startswith("0x"):
                continue
            try:
                start = int(c[0], 16)
                size = int(c[1])
            except ValueError:
                continue
            names = c[4].strip()
            name = names.split(";")[0].strip() if names else ""
            entries.append((start, start + max(1, size), name))
    entries.sort()
    return entries


def label(entries, starts, addr, name_map):
    if addr in name_map:
        return name_map[addr]
    i = bisect.bisect_right(starts, addr) - 1
    while i >= 0 and entries[i][1] > addr:
        if entries[i][0] <= addr and entries[i][2]:
            return entries[i][2]
        i -= 1
    return "sub_%x" % addr


def family(name):
    if "::" in name:
        return name.rsplit("::", 1)[0] + "::*"
    return name if name.startswith("sub_") else name


def main(argv):
    exe = DEFAULT_EXE
    if len(argv) >= 2 and argv[0] == "--exe":
        exe = argv[1]
    pe = Pe(exe)
    text = pe.section(".text")
    text1 = pe.section(".text1")
    code = [s for s in (text, text1) if s]
    code_lo = min(s["va"] for s in code)
    code_hi = max(s["va"] + len(s["raw"]) for s in code)

    callers = defaultdict(list)
    for s in code:
        raw = s["raw"]
        base = s["va"]
        i = raw.find(b"\xe8")
        while i >= 0:
            if i + 5 <= len(raw):
                rel, = struct.unpack_from("<i", raw, i + 1)
                t = base + i + 5 + rel
                if code_lo <= t < code_hi:
                    callers[t].append(base + i)
            i = raw.find(b"\xe8", i + 1)
    print("call edges: %d  distinct targets: %d" % (sum(len(v) for v in callers.values()), len(callers)))

    entries = load_pdata()
    starts = [e[0] for e in entries]
    name_map = {e[0]: e[2] for e in entries if e[2]}
    print(".pdata functions with a name: %d" % len(name_map))

    rows = []
    with open(GATED, "r", encoding="utf-8") as fh:
        for line in fh:
            if line.startswith(("#", "address\t")):
                continue
            c = line.rstrip("\n").split("\t")
            if len(c) < 8:
                continue
            rows.append({"address": int(c[0], 16), "name": c[1], "size": int(c[2]), "bb": int(c[3]),
                         "section": c[4], "window": c[5], "provenance": c[6], "auto": c[7]})
    print("survivors: %d" % len(rows))

    fams = Counter()
    window_fams = defaultdict(Counter)
    for r in rows:
        labels = [label(entries, starts, c, name_map) for c in callers.get(r["address"], [])]
        r["callers"] = labels
        fam_list = [family(l) for l in labels]
        for f in fam_list:
            fams[f] += 1
        for f in set(fam_list):
            window_fams[r["window"]][f] += 1
        r["family"] = Counter(fam_list).most_common(1)[0][0] if fam_list else ""

    print("\ntop caller families (a family count = survivors called by that class):")
    for f, n in fams.most_common(20):
        print("   %-58s %d" % (f, n))

    groups = Counter()
    for r in rows:
        f = r["family"]
        if not f:
            groups["no named caller"] += 1
        elif f.startswith("sub_"):
            groups["unnamed caller"] += 1
        else:
            groups[f.split("::", 1)[0]] += 1
    print("\nby top-level namespace (one primary family per survivor):")
    for g, n in groups.most_common(15):
        print("   %-24s %d" % (g, n))
    print("   %-24s %d" % ("TOTAL", sum(groups.values())))

    print("\nbusiest windows with their dominant caller family:")
    windows = Counter(r["window"] for r in rows)
    for w, n in windows.most_common(12):
        dom = window_fams[w].most_common(1)
        print("   %s  %3d  %s" % (w, n, ("%s (%d)" % (dom[0][0], dom[0][1])) if dom else "-"))

    named = sum(1 for r in rows if r["callers"])
    print("\nsurvivors with at least one named/known caller: %d (%.1f%%)" % (named, 100.0 * named / max(1, len(rows))))

    with open(OUT, "w", encoding="utf-8") as fh:
        fh.write("# Generated by tools/annore/bn_queue_context.py: gated survivors with their direct callers\n")
        fh.write("address\tname\tsize\tbasicBlocks\twindow\tprovenance\tcallerCount\tcallers\n")
        for r in sorted(rows, key=lambda r: r["address"]):
            fh.write("0x%x\t%s\t%d\t%d\t%s\t%s\t%d\t%s\n" % (
                r["address"], r["name"], r["size"], r["bb"], r["window"], r["provenance"],
                len(r["callers"]), "; ".join(r["callers"][:3])))
    print("\nwrote %d rows -> %s" % (len(rows), OUT))
    fam_path = OUT.replace(".tsv", "-families.tsv")
    with open(fam_path, "w", encoding="utf-8") as fh:
        fh.write("# Generated by tools/annore/bn_queue_context.py: survivor count per caller family\n")
        fh.write("family\tsurvivors\n")
        for f, n in fams.most_common():
            fh.write("%s\t%d\n" % (f, n))
    print("wrote %d families -> %s" % (len(fams), fam_path))
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
