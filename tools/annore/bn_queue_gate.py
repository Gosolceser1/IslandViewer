#!/usr/bin/env python3
"""Provenance gate for the undocumented-function queue.

    python -I tools/annore/bn_queue_gate.py [--exe PATH]

Binary Ninja's auto-analysis invents functions in data or mid-body; before any candidate is called an
engine function it must be *reached* by something. This scans the PE image directly (no decompiler, no
MCP) and keeps a candidate only when its start address is one of:

    export        a function export (data directory 0)
    data-pointer  an aligned qword in .xtext/.rdata/.sdata/.data that points into executable code
                  (vtable slot / function pointer table)
    call-target   the target of a direct `E8 rel32` call anywhere in .text/.text1

Input : docs/generated/anno1800-functions-undocumented.tsv (6,269 rows) + the gap TSV for autoDiscovered
Output: docs/generated/anno1800-functions-queue-gated.tsv    survivors with their provenance
        docs/generated/anno1800-functions-queue-rejected.tsv candidates with no provenance
        stdout counts and the busiest surviving windows
"""
import os
import struct
import sys
from collections import Counter

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
DEFAULT_EXE = os.path.join(ROOT, "tools", "Anno1800.exe")
UNDOC = os.path.join(ROOT, "docs", "generated", "anno1800-functions-undocumented.tsv")
GAP = os.path.join(ROOT, "docs", "generated", "anno1800-functions-gap.tsv")
GATED = os.path.join(ROOT, "docs", "generated", "anno1800-functions-queue-gated.tsv")
REJECTED = os.path.join(ROOT, "docs", "generated", "anno1800-functions-queue-rejected.tsv")


class Pe:
    def __init__(self, path):
        with open(path, "rb") as fh:
            self.data = fh.read()
        pe = struct.unpack_from("<I", self.data, 0x3C)[0]
        if self.data[pe:pe + 4] != b"PE\0\0":
            raise SystemExit("not a PE")
        coff = pe + 4
        num_sections, = struct.unpack_from("<H", self.data, coff + 2)
        size_opt, = struct.unpack_from("<H", self.data, coff + 16)
        opt = coff + 20
        magic, = struct.unpack_from("<H", self.data, opt)
        if magic != 0x20B:
            raise SystemExit("not PE32+")
        self.image_base, = struct.unpack_from("<Q", self.data, opt + 24)
        self.export_rva, self.export_size = struct.unpack_from("<II", self.data, opt + 112)
        sec = opt + size_opt
        self.sections = []
        for i in range(num_sections):
            off = sec + i * 40
            name = self.data[off:off + 8].rstrip(b"\0").decode("ascii", "replace")
            vsize, vaddr, rawsize, rawptr = struct.unpack_from("<IIII", self.data, off + 8)
            self.sections.append({"name": name, "va": self.image_base + vaddr, "vsize": vsize,
                                  "raw": self.data[rawptr:rawptr + rawsize] if rawsize else b"",
                                  "rawptr": rawptr, "rawsize": rawsize})

    def section(self, name):
        for s in self.sections:
            if s["name"] == name:
                return s
        return None

    def exports(self):
        """VA set of function exports (by address RVA)."""
        out = set()
        if not self.export_rva:
            return out
        off = self.rva_to_off(self.export_rva)
        if off is None:
            return out
        (_, _, _, _, _, _, nfuncs, _) = struct.unpack_from("<IIHHIIII", self.data, off)
        funcs_rva, = struct.unpack_from("<I", self.data, off + 28)
        foff = self.rva_to_off(funcs_rva)
        if foff is None:
            return out
        for i in range(nfuncs):
            rva, = struct.unpack_from("<I", self.data, foff + i * 4)
            if rva:
                out.add(self.image_base + rva)
        return out

    def rva_to_off(self, rva):
        for s in self.sections:
            va_rva = s["va"] - self.image_base
            if va_rva <= rva < va_rva + max(s["vsize"], s["rawsize"]):
                return s["rawptr"] + (rva - va_rva)
        return None


def main(argv):
    exe = DEFAULT_EXE
    if len(argv) >= 2 and argv[0] == "--exe":
        exe = argv[1]
    pe = Pe(exe)
    print("image base 0x%x  sections %d" % (pe.image_base, len(pe.sections)))

    text = pe.section(".text")
    text1 = pe.section(".text1")
    code = [s for s in (text, text1) if s]
    code_lo = min(s["va"] for s in code)
    code_hi = max(s["va"] + len(s["raw"]) for s in code)

    # E8 rel32 targets
    targets = set()
    for s in code:
        raw = s["raw"]
        base = s["va"]
        i = raw.find(b"\xe8")
        while i >= 0:
            if i + 5 <= len(raw):
                rel, = struct.unpack_from("<i", raw, i + 1)
                t = base + i + 5 + rel
                if code_lo <= t < code_hi:
                    targets.add(t)
            i = raw.find(b"\xe8", i + 1)
    print("E8 call targets in code: %d" % len(targets))

    # aligned qword pointers from data sections into code
    pointers = set()
    for s in pe.sections:
        if s["name"] not in (".xtext", ".rdata", ".sdata", ".data", ".sxdata"):
            continue
        raw = s["raw"]
        for i in range(0, len(raw) - 7, 8):
            q, = struct.unpack_from("<Q", raw, i)
            if code_lo <= q < code_hi:
                pointers.add(q)
    print("qword code pointers in data sections: %d" % len(pointers))

    exports = pe.exports()
    print("function exports: %d" % len(exports))

    auto = {}
    with open(GAP, "r", encoding="utf-8") as fh:
        for line in fh:
            if line.startswith(("#", "address\t")):
                continue
            c = line.rstrip("\n").split("\t")
            if len(c) >= 7:
                auto[int(c[0], 16)] = c[6]

    rows = []
    with open(UNDOC, "r", encoding="utf-8") as fh:
        for line in fh:
            if line.startswith(("#", "address\t")):
                continue
            c = line.rstrip("\n").split("\t")
            if len(c) < 6:
                continue
            rows.append({"address": int(c[0], 16), "name": c[1], "size": int(c[2]),
                         "bb": int(c[3]), "section": c[4], "window": c[5]})
    print("candidates: %d" % len(rows))

    gated = []
    rejected = []
    kinds = Counter()
    for r in rows:
        a = r["address"]
        if a in exports:
            kind = "export"
        elif a in pointers:
            kind = "data-pointer"
        elif a in targets:
            kind = "call-target"
        else:
            kind = "none"
        r["provenance"] = kind
        r["auto"] = auto.get(a, "?")
        kinds[kind] += 1
        (gated if kind != "none" else rejected).append(r)

    print("\nprovenance:")
    for k, v in kinds.most_common():
        print("   %-14s %d" % (k, v))
    print("survivors: %d   rejected: %d" % (len(gated), len(rejected)))

    def auto_split(lst):
        return Counter(r["auto"] for r in lst)
    print("\nsurvivors by autoDiscovered:", dict(auto_split(gated)))
    print("rejected by autoDiscovered: ", dict(auto_split(rejected)))

    windows = Counter(r["window"] for r in gated)
    print("\nbusiest surviving windows:")
    for w, n in windows.most_common(10):
        print("   %s  %d" % (w, n))

    def write(path, lst, header):
        with open(path, "w", encoding="utf-8") as fh:
            fh.write("# Generated by tools/annore/bn_queue_gate.py: " + header + "\n")
            fh.write("address\tname\tsize\tbasicBlocks\tsection\twindow\tprovenance\tautoDiscovered\n")
            for r in sorted(lst, key=lambda r: r["address"]):
                fh.write("0x%x\t%s\t%d\t%d\t%s\t%s\t%s\t%s\n" % (
                    r["address"], r["name"], r["size"], r["bb"], r["section"], r["window"],
                    r["provenance"], r["auto"]))
    write(GATED, gated, "undocumented candidates with provenance (export / data-pointer / call-target)")
    write(REJECTED, rejected, "undocumented candidates with no provenance (no call, no pointer, no export)")
    print("\nwrote %d gated -> %s" % (len(gated), GATED))
    print("wrote %d rejected -> %s" % (len(rejected), REJECTED))
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
