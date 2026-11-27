#!/usr/bin/env python
"""Resolve every name in ENGINE-NAMES.tsv to the code that loads it, in one pass.

`ghidra.ps1 whereis --raw <name>` answers this per name; with ~4.6k names that is one process per
question. This does the same resolution in bulk from the bytes:

  1. read the name index (name -> string VA);
  2. scan the executable sections for `LEA r64,[rip+disp32]` (48/4C 8D 05/0D/15/1D) and compute
     the target VA — the same instruction `whereis` reports;
  3. when the target is one of the indexed strings, keep the site;
  4. disassemble forward from the site to the first CALL and record its target — the function that
     *consumes* the name, which is the reader/loader candidate.

Output: data/ENGINE-NAME-SITES.tsv (kind, name, string_va, site_va, callee_va, distance).

It resolves *where a name is used*, not what the consumer does: the catalogue then decompiles the
call targets. Nothing here is a typed list — the input is the index the exe itself produced.
"""
import argparse
import collections
import os
import re
import struct
import sys

from capstone import Cs, CS_ARCH_X86, CS_MODE_64
from capstone.x86 import X86_OP_IMM

ROOT = r"C:\Users\vadim\Desktop\IslandEditor-Old"
EXE = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\Bin\Win64\Anno1800.exe"
NAMES = os.path.join(ROOT, "docs", "anno1800", "readers", "data", "ENGINE-NAMES.tsv")
OUT = os.path.join(ROOT, "docs", "anno1800", "readers", "data", "ENGINE-NAME-SITES.tsv")
IMAGE_BASE = 0x140000000

LEA = re.compile(rb"[\x48\x4c]\x8d[\x05\x0d\x15\x1d]")


def sections(data):
    e = struct.unpack_from("<I", data, 0x3C)[0]
    n = struct.unpack_from("<H", data, e + 6)[0]
    optsz = struct.unpack_from("<H", data, e + 0x14)[0]
    base = e + 0x18 + optsz
    out = []
    for i in range(n):
        o = base + i * 40
        name = data[o:o + 8].rstrip(b"\x00").decode(errors="replace")
        vsize, va, rawsize, raw = struct.unpack_from("<IIII", data, o + 8)
        out.append((name, vsize, va, rawsize, raw))
    return out


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--exe", default=EXE)
    ap.add_argument("--names", default=NAMES)
    ap.add_argument("--out", default=OUT)
    args = ap.parse_args(argv)

    names = {}
    kinds = {}
    with open(args.names, encoding="utf-8") as fh:
        next(fh)
        for line in fh:
            parts = line.rstrip("\n").split("\t")
            if len(parts) < 3 or not parts[2]:
                continue
            kind, name, va = parts[0], parts[1], int(parts[2], 16)
            names.setdefault(va, (kind, name))
            kinds[va] = kind

    data = open(args.exe, "rb").read()
    secs = sections(data)
    code = [(n, va, raw, rawsize) for n, vs, va, rawsize, raw in secs
            if n in (".text", ".xtext", ".text1") and rawsize]
    print(f"names with a VA: {len(names):,}   code sections: {[(n, rawsize) for n, _, _, rawsize in code]}")

    md = Cs(CS_ARCH_X86, CS_MODE_64)
    md.detail = True
    rows = []
    hits = 0
    for sec_name, sec_va, sec_raw, sec_size in code:
        blob = data[sec_raw:sec_raw + sec_size]
        base_va = IMAGE_BASE + sec_va
        for m in LEA.finditer(blob):
            off = m.start()
            if off + 7 > len(blob):
                continue
            disp = struct.unpack_from("<i", blob, off + 3)[0]
            site = base_va + off
            target = site + 7 + disp
            info = names.get(target)
            if info is None:
                continue
            hits += 1
            # first call after the site, within 80 bytes
            callee = ""
            dist = 0
            start = off
            for ins in md.disasm(blob[start:start + 96], site):
                if ins.mnemonic == "call":
                    if ins.operands and ins.operands[0].type == X86_OP_IMM:
                        callee = f"0x{ins.operands[0].imm:X}"
                        dist = ins.address - site
                    break
            rows.append((info[0], info[1], target, site, callee, dist))

    with open(args.out, "w", encoding="utf-8", newline="\n") as fh:
        fh.write("kind\tname\tstring_va\tsite_va\tcallee_va\tdistance\n")
        for kind, name, target, site, callee, dist in sorted(rows, key=lambda r: (r[0], r[1], r[3])):
            fh.write(f"{kind}\t{name}\t0x{target:X}\t0x{site:X}\t{callee}\t{dist}\n")

    with_call = [r for r in rows if r[4]]
    print(f"LEA sites resolving to an indexed name: {len(rows):,}")
    print(f"  of those with a call after them:      {len(with_call):,}")
    print(f"  distinct names with a site:           {len({r[1] for r in rows}):,} / {len(names):,}")
    by_kind = collections.Counter(r[0] for r in rows)
    print("  by kind:", dict(by_kind.most_common()))
    print(f"wrote {args.out}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())

