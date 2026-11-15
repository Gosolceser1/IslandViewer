"""Map every `namespace::Class::Method` string in Anno1800.exe to the function that references it.

Method (all from the binary, no disassembler):
  * parse the PE section table and the exception directory (.pdata, RUNTIME_FUNCTION array);
  * scan the executable sections once, vectorised, for RIP-relative operands:
        target = VA(operand) + 4 + int32(operand)
    and keep the hits whose target is one of the symbol-string addresses;
  * map each hit to the function that covers it, using the .pdata begin/end pairs.

Usage: python map_symbols.py <exe> <engine-tree.tsv> <out.tsv>
"""
import struct
import sys

import numpy as np


def pe_sections(b):
    e_lfanew = struct.unpack_from("<I", b, 0x3C)[0]
    coff = e_lfanew + 4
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


def va_to_off(secs, va):
    for _n, sva, vsz, rawptr, rawsize in secs:
        if sva <= va < sva + vsz:
            return rawptr + (va - sva)
    return None


def main():
    exe, tree, out = sys.argv[1], sys.argv[2], sys.argv[3]
    b = open(exe, "rb").read()
    secs, pdata_rva, pdata_size = pe_sections(b)
    print("sections", len(secs), "pdata", hex(pdata_rva), pdata_size)

    # .pdata -> sorted (begin, end)
    pdata_off = va_to_off(secs, pdata_rva)
    n = pdata_size // 12
    rf = np.frombuffer(b, dtype="<u4", count=n * 3, offset=pdata_off).reshape(n, 3)
    begins = rf[:, 0].astype(np.uint64) + 0x140000000
    ends = rf[:, 1].astype(np.uint64) + 0x140000000
    order = np.argsort(begins)
    begins, ends = begins[order], ends[order]
    print("functions (pdata)", n)

    # symbols
    syms = []
    for line in open(tree, encoding="utf-8"):
        p = line.rstrip("\n").split("\t")
        if len(p) != 4 or p[0] == "namespace":
            continue
        syms.append((p[0], p[1], p[2], int(p[3], 16)))
    addrs = np.array(sorted(a for _ns, _c, _m, a in syms), dtype=np.uint64)
    print("symbols", len(syms))

    code = [(name, va, vsz, rawptr, rawsize) for name, va, vsz, rawptr, rawsize in secs
            if name in (".text", ".text1")]
    hits = []  # (target, ref_va)
    for name, va, vsz, rawptr, rawsize in code:
        seg = np.frombuffer(b, dtype=np.uint8, count=rawsize, offset=rawptr)
        found = 0
        # every 4-byte window, handled by phase; chunks keep memory bounded
        for phase in range(4):
            sub = seg[phase:]
            m = len(sub) // 4
            if m == 0:
                continue
            d = np.frombuffer(sub, dtype="<i4", count=m)
            step = 8_000_000
            for start in range(0, m, step):
                end = min(m, start + step)
                dd = d[start:end]
                pos = phase + np.arange(start, end, dtype=np.uint64) * 4
                tgt = 0x140000000 + va + pos + 4 + dd.astype(np.int64).astype(np.uint64)
                idx = np.searchsorted(addrs, tgt)
                np.clip(idx, 0, len(addrs) - 1, out=idx)
                match = addrs[idx] == tgt
                if match.any():
                    sel = np.nonzero(match)[0]
                    for i in sel:
                        hits.append((int(tgt[i]), int(0x140000000 + va + pos[i])))
                    found += len(sel)
        print(name, "hits", found)

    # map ref -> function
    rows = []
    if hits:
        hv = np.array([h[1] for h in hits], dtype=np.uint64)
        fi = np.searchsorted(begins, hv, side="right") - 1
        fi[fi < 0] = 0
        covered = (hv >= begins[fi]) & (hv < ends[fi])
        print("hits inside a .pdata function", int(covered.sum()), "of", len(hits))
        fn_of = {}
        for (target, ref), f, cov in zip(hits, fi, covered):
            if not cov:
                continue
            fn_of.setdefault(target, set()).add(int(begins[f]))
    else:
        fn_of = {}

    with open(out, "w", encoding="utf-8", newline="\n") as fh:
        fh.write("namespace\tclass\tmethod\tstring_address\tfunction_addresses\n")
        mapped = 0
        for ns, cls, meth, addr in syms:
            fns = sorted(fn_of.get(addr, ()))
            if fns:
                mapped += 1
            fh.write(f"{ns}\t{cls}\t{meth}\t0x{addr:x}\t{','.join('0x%x' % f for f in fns)}\n")
    print("symbols with a function", mapped, "of", len(syms), "->", out)


if __name__ == "__main__":
    main()
