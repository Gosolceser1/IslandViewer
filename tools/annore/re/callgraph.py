"""Build a direct call graph from Anno1800.exe and keep the edges that touch a named method.

  * function bounds come from .pdata (RUNTIME_FUNCTION);
  * a direct call is an `E8 rel32` whose target lands exactly on a function start;
  * the caller is the .pdata function covering the `E8`.

Usage: python callgraph.py <exe> <engine-tree.tsv> <out.tsv> <summary.txt>
"""
import struct
import sys
from collections import Counter

import numpy as np

BASE = 0x140000000


def sections(b):
    e = struct.unpack_from("<I", b, 0x3C)[0]
    coff = e + 4
    nsec = struct.unpack_from("<H", b, coff + 2)[0]
    opt = coff + 20
    opt_size = struct.unpack_from("<H", b, coff + 16)[0]
    magic = struct.unpack_from("<H", b, opt)[0]
    dd = opt + (0x70 if magic == 0x20B else 0x60)
    pdata_rva, pdata_size = struct.unpack_from("<II", b, dd + 3 * 8)
    secs = []
    table = opt + opt_size
    for i in range(nsec):
        o = table + i * 40
        name = b[o:o + 8].split(b"\0")[0].decode("ascii", "ignore")
        vsize, va, rawsize, rawptr = struct.unpack_from("<IIII", b, o + 8)
        secs.append((name, va, max(vsize, rawsize), rawptr, rawsize))
    return secs, pdata_rva, pdata_size


def va_off(secs, va):
    for _n, sva, vsz, rawptr, rawsize in secs:
        if sva <= va < sva + vsz:
            return rawptr + (va - sva)
    return None


def main():
    exe, tree, out, summ = sys.argv[1], sys.argv[2], sys.argv[3], sys.argv[4]
    b = open(exe, "rb").read()
    secs, pdata_rva, pdata_size = sections(b)
    off = va_off(secs, pdata_rva)
    n = pdata_size // 12
    rf = np.frombuffer(b, dtype="<u4", count=n * 3, offset=off).reshape(n, 3)
    begins = (rf[:, 0].astype(np.uint64) + BASE)
    ends = (rf[:, 1].astype(np.uint64) + BASE)
    order = np.argsort(begins)
    begins, ends = begins[order], ends[order]

    # named functions
    named = {}
    for line in open(tree, encoding="utf-8"):
        p = line.rstrip("\n").split("\t")
        if len(p) != 5 or p[0] == "namespace":
            continue
        for f in p[4].split(","):
            if f:
                named.setdefault(int(f, 16), []).append(f"{p[0]}::{p[1]}::{p[2]}" if p[0] else f"{p[1]}::{p[2]}")

    edges = Counter()
    for name, va, vsz, rawptr, rawsize in secs:
        if name not in (".text", ".text1"):
            continue
        seg = np.frombuffer(b, dtype=np.uint8, count=rawsize, offset=rawptr)
        pos = np.nonzero(seg == 0xE8)[0]
        pos = pos[(pos + 5) < len(seg)]
        if not len(pos):
            continue
        rel = np.frombuffer(b, dtype="<i4", count=len(pos), offset=rawptr + 1)[:0]  # placeholder
        # read the 4 displacement bytes after each E8
        disp = np.array([struct.unpack_from("<i", b, rawptr + int(p) + 1)[0] for p in pos], dtype=np.int64)
        src_va = BASE + va + pos.astype(np.int64)
        dst_va = src_va + 5 + disp

        si = np.searchsorted(begins, src_va.astype(np.uint64), side="right") - 1
        si[si < 0] = 0
        src_ok = (src_va >= begins[si]) & (src_va < ends[si])
        di = np.searchsorted(begins, dst_va.astype(np.uint64))
        di = np.clip(di, 0, len(begins) - 1)
        dst_ok = begins[di] == dst_va

        ok = src_ok & dst_ok
        for s, d in zip(begins[si][ok], begins[di][ok]):
            if int(s) in named and int(d) in named:
                edges[(int(s), int(d))] += 1

    with open(out, "w", encoding="utf-8", newline="\n") as fh:
        fh.write("caller_address\tcaller\tcallee_address\tcallee\tcalls\n")
        for (s, d), c in sorted(edges.items()):
            fh.write(f"0x{s:x}\t{' | '.join(named[s])}\t0x{d:x}\t{' | '.join(named[d])}\t{c}\n")

    fan_out = Counter(s for s, _d in edges)
    fan_in = Counter(d for _s, d in edges)
    lines = [
        "direct calls between named methods",
        f"named functions: {len(named)}",
        f"edges among named functions: {len(edges)}",
        f"callers with >=1 named callee: {len(fan_out)}",
        f"callees with >=1 named caller: {len(fan_in)}",
        "top fan-out:",
    ]
    for f, c in fan_out.most_common(10):
        lines.append(f"  0x{f:x} {named[f][0]} -> {c} named callee(s)")
    lines.append("top fan-in:")
    for f, c in fan_in.most_common(10):
        lines.append(f"  0x{f:x} {named[f][0]} <- {c} named caller(s)")
    open(summ, "w", encoding="utf-8", newline="\n").write("\n".join(lines) + "\n")
    print("\n".join(lines))


if __name__ == "__main__":
    main()
