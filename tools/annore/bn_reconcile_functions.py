#!/usr/bin/env python3
"""Reconcile the Binary Ninja function export against the repo's .pdata function table (containment join).

    python -I tools/annore/bn_reconcile_functions.py

Why not an address join: engine-functions.tsv lists every PE RUNTIME_FUNCTION, which includes chained
funclets (a function split into several chunks), while Binary Ninja lists function starts. And BN's
`highestAddress` is a detection extent, not a size: ~5k auto-discovered functions span hundreds of MB.
So:

  * a BN function is *covered* when at least one .pdata entry lies inside [lowest, lowest+size);
  * a .pdata entry is *covered* when it lies inside some sane BN function range;
  * functions with size > 64 KiB (the largest real engine function is 55,876 B) are flagged suspect and
    excluded from the coverage counts, but kept in the gap table.

Outputs docs/generated/anno1800-functions-gap.tsv and prints the counts.
"""
import bisect
import os

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
BN = os.path.join(ROOT, "docs", "generated", "anno1800-functions-bn.tsv")
PDATA = os.path.join(ROOT, "docs", "anno1800", "engine", "engine-functions.tsv")
GAP = os.path.join(ROOT, "docs", "generated", "anno1800-functions-gap.tsv")
MAX_SANE = 0x10000  # 64 KiB; the largest real function is 0xDA44 = 55,876 B

SECTIONS = [
    (0x140001000, 0x144EC8FFF, ".text"),
    (0x144EC9000, 0x145E54FFF, ".xtext"),
    (0x145E55000, 0x1464D3FFF, ".rdata"),
    (0x1464D4000, 0x146807FFF, ".sxdata"),
    (0x146808000, 0x14682CFFF, ".sdata"),
    (0x14682D000, 0x159A29FFF, ".text1"),
    (0x159A2A000, 0x159D85FFF, ".data"),
    (0x159D86000, 0x159D8FFFF, ".rsrc"),
    (0x159D90000, 0x15A054FFF, ".link"),
]


def section_of(addr):
    for lo, hi, name in SECTIONS:
        if lo <= addr <= hi:
            return name
    return "?"


def load_bn():
    rows = []
    with open(BN, "r", encoding="utf-8") as fh:
        for line in fh:
            if line.startswith(("#", "address\t")):
                continue
            c = line.rstrip("\n").split("\t")
            if len(c) < 9:
                continue
            low = int(c[2], 16)
            high = int(c[3], 16)
            rows.append({
                "address": int(c[0], 16), "name": c[1], "low": low,
                "size": max(0, high - low),
                "bb": int(c[5]) if c[5].isdigit() else 0,
                "exported": c[6], "auto": c[7],
            })
    return rows


def load_pdata():
    out = []
    with open(PDATA, "r", encoding="utf-8") as fh:
        next(fh, None)
        for line in fh:
            c = line.split("\t")
            if not c or not c[0].startswith("0x"):
                continue
            try:
                out.append(int(c[0], 16))
            except ValueError:
                pass
    out.sort()
    return out


def first_in(sorted_list, lo, hi):
    """Index of the first element >= lo, or None if it is >= hi."""
    i = bisect.bisect_left(sorted_list, lo)
    return i if i < len(sorted_list) and sorted_list[i] < hi else None


def main():
    bn = load_bn()
    pdata = load_pdata()
    print("BN functions:          %d" % len(bn))
    print(".pdata entries:        %d" % len(pdata))

    sane = [r for r in bn if r["size"] <= MAX_SANE]
    suspect = [r for r in bn if r["size"] > MAX_SANE]
    print("BN sane (<=64 KiB):    %d" % len(sane))
    print("BN suspect extents:    %d  (excluded from coverage)" % len(suspect))

    # BN covered: a .pdata entry inside the function's sane range
    uncovered = []
    covered = 0
    for r in sane:
        if first_in(pdata, r["low"], r["low"] + r["size"]) is None:
            uncovered.append(r)
        else:
            covered += 1
    print("\nBN sane functions with a .pdata entry inside: %d (%.1f%%)" % (covered, 100.0 * covered / max(1, len(sane))))
    print("BN sane functions with NO .pdata entry inside: %d" % len(uncovered))

    # .pdata entries not inside any sane BN function
    ranges = sorted((r["low"], r["low"] + r["size"]) for r in sane)
    starts = [a for a, _ in ranges]
    missing = []
    for p in pdata:
        i = bisect.bisect_right(starts, p) - 1
        inside = False
        while i >= 0 and ranges[i][1] > p:
            if ranges[i][0] <= p:
                inside = True
                break
            i -= 1
        if not inside:
            missing.append(p)
    print(".pdata entries not inside any sane BN function: %d" % len(missing))

    # a .pdata entry is also covered when it is itself a BN function start: the sane-range test above
    # misses a zero-extent function (low == high). Suspect extents are NOT used for containment - they
    # span hundreds of MB and would swallow the whole table.
    bn_starts = {r["address"] for r in bn} | {r["low"] for r in bn}
    starts_covered = [p for p in missing if p in bn_starts]
    truly_missing = [p for p in missing if p not in bn_starts]
    print(".pdata entries that are BN function starts (zero-extent): %d" % len(starts_covered))
    print(".pdata entries BN genuinely lacks:                         %d" % len(truly_missing))

    # a pdata entry inside a *suspect* extent is still described by a BN function (its extent is bogus,
    # not its existence), so it is not a miss
    suspect_ranges = sorted((r["low"], r["low"] + r["size"]) for r in suspect)
    suspect_starts = [a for a, _ in suspect_ranges]

    def in_suspect(p):
        i = bisect.bisect_right(suspect_starts, p) - 1
        while i >= 0 and suspect_ranges[i][1] > p:
            if suspect_ranges[i][0] <= p:
                return True
            i -= 1
        return False

    inside_suspect = [p for p in truly_missing if in_suspect(p)]
    missing = [p for p in truly_missing if not in_suspect(p)]
    print(".pdata entries inside a suspect BN extent:                  %d" % len(inside_suspect))
    print(".pdata entries with no BN function at all:                  %d" % len(missing))

    # classify the uncovered sane BN functions
    def cls(r):
        if r["exported"] == "true":
            return "exported"
        if "thunk" in r["name"] or r["name"].startswith(("j_", "thunk_")):
            return "thunk"
        if r["bb"] <= 1:
            return "leaf/1-block"
        return "multi-block"

    from collections import Counter
    counts = Counter(cls(r) for r in uncovered)
    sections = Counter(section_of(r["low"]) for r in uncovered)
    autos = sum(1 for r in uncovered if r["auto"] == "true")
    print("\nuncovered by class:")
    for k, v in counts.most_common():
        print("   %-14s %d" % (k, v))
    print("uncovered auto-discovered: %d" % autos)
    print("uncovered by section:")
    for k, v in sections.most_common():
        print("   %-8s %d" % (k, v))

    multi = [r for r in uncovered if r["bb"] > 3 and "thunk" not in r["name"]]
    print("\nuncovered multi-block (bb>3, not thunk): %d" % len(multi))
    for r in sorted(multi, key=lambda r: -r["size"])[:25]:
        print("   0x%x  %-28s bb=%-4d size=%-6d %s" % (r["low"], r["name"], r["bb"], r["size"], section_of(r["low"])))

    os.makedirs(os.path.dirname(GAP), exist_ok=True)
    with open(GAP, "w", encoding="utf-8") as fh:
        fh.write("# Generated by tools/annore/bn_reconcile_functions.py: sane BN functions with no .pdata entry inside\n")
        fh.write("address\tname\tsize\tbasicBlocks\tsection\tclass\tautoDiscovered\n")
        for r in sorted(uncovered, key=lambda r: r["low"]):
            fh.write("0x%x\t%s\t%d\t%d\t%s\t%s\t%s\n" % (
                r["low"], r["name"], r["size"], r["bb"], section_of(r["low"]), cls(r), r["auto"]))
    print("\nwrote %d rows -> %s" % (len(uncovered), GAP))
    suspect_path = GAP.replace(".tsv", "-bn-suspect.tsv")
    with open(suspect_path, "w", encoding="utf-8") as fh:
        fh.write("# BN functions whose extent (highestAddress - lowestAddress) exceeds 64 KiB: BN analysis defect, existence still real\n")
        fh.write("address\tname\tlowest\tsize\tbasicBlocks\n")
        for r in sorted(suspect, key=lambda r: r["low"]):
            fh.write("0x%x\t%s\t0x%x\t%d\t%d\n" % (r["low"], r["name"], r["low"], r["size"], r["bb"]))
    print("wrote %d suspect extents -> %s" % (len(suspect), suspect_path))
    if missing:
        miss_path = GAP.replace(".tsv", "-pdata-only.tsv")
        with open(miss_path, "w", encoding="utf-8") as fh:
            fh.write("# .pdata entries with no BN function at all (0 rows = BN covers the whole exception table)\naddress\n")
            for p in missing:
                fh.write("0x%x\n" % p)
        print("wrote %d .pdata-only rows -> %s" % (len(missing), miss_path))
    else:
        miss_path = GAP.replace(".tsv", "-pdata-only.tsv")
        with open(miss_path, "w", encoding="utf-8") as fh:
            fh.write("# .pdata entries with no BN function at all (0 rows = BN covers the whole exception table)\naddress\n")
        print("wrote 0 .pdata-only rows -> %s" % miss_path)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
