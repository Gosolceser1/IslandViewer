"""Expose the Phoenix module strings: list them, then find every 8-byte pointer to each address
(data tables/vtables) and every RIP-relative reference (code), and print the neighbouring qwords
of any table that holds several of them.
"""
import re
import struct
import sys

import numpy as np

BASE = 0x140000000
exe, inv, out = sys.argv[1], sys.argv[2], sys.argv[3]
b = open(exe, "rb").read()

rows = []
for line in open(inv, encoding="utf-8", errors="replace"):
    p = line.rstrip("\n").split("\t")
    if len(p) < 4:
        continue
    if not p[3].startswith("Phoenix::"):
        continue
    rows.append((int(p[0], 16), p[1], p[2], p[3]))
rows.sort()
print("phoenix strings:", len(rows))


def pe():
    e = struct.unpack_from("<I", b, 0x3C)[0]
    coff = e + 4
    nsec = struct.unpack_from("<H", b, coff + 2)[0]
    opt = coff + 20
    opt_size = struct.unpack_from("<H", b, coff + 16)[0]
    table = opt + opt_size
    secs = []
    for i in range(nsec):
        o = table + i * 40
        name = b[o:o + 8].split(b"\0")[0].decode("ascii", "ignore")
        vsize, va, rawsize, rawptr = struct.unpack_from("<IIII", b, o + 8)
        secs.append((name, va, max(vsize, rawsize), rawptr, rawsize))
    return secs


secs = pe()

# 1. qword pointers to any phoenix string
addrs = np.array([r[0] for r in rows], dtype=np.uint64)
qword_tables = {}
for name, va, vsz, rawptr, rawsize in secs:
    if name in (".text", ".text1", ".reloc"):
        continue
    seg = b[rawptr:rawptr + rawsize]
    n = len(seg) // 8
    if n < 1:
        continue
    q = np.frombuffer(seg, dtype="<u8", count=n)
    idx = np.searchsorted(addrs, q)
    idx = np.clip(idx, 0, len(addrs) - 1)
    hit = addrs[idx] == q
    for i in np.nonzero(hit)[0]:
        qword_tables.setdefault(int(q[i]), []).append((BASE + va + i * 8, name))

# 2. code references (RIP-relative)
code_hits = {}
for name, va, vsz, rawptr, rawsize in secs:
    if name not in (".text", ".text1"):
        continue
    seg = np.frombuffer(b, dtype=np.uint8, count=rawsize, offset=rawptr)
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
            tgt = BASE + va + pos + 4 + dd.astype(np.int64).astype(np.uint64)
            idx = np.searchsorted(addrs, tgt)
            idx = np.clip(idx, 0, len(addrs) - 1)
            match = addrs[idx] == tgt
            for i in np.nonzero(match)[0]:
                code_hits.setdefault(int(tgt[i]), []).append(BASE + int(pos[i]) + va)

lines = ["address\tencoding\tsection\tname\tqword_tables\tcode_refs"]
for addr, enc, sec, name in rows:
    qt = ";".join(f"0x{t:x}@{s}" for t, s in qword_tables.get(addr, ()))
    cr = ",".join(f"0x{c:x}" for c in sorted(set(code_hits.get(addr, ()))))
    lines.append(f"0x{addr:x}\t{enc}\t{sec}\t{name}\t{qt}\t{cr}")
open(out, "w", encoding="utf-8", newline="\n").write("\n".join(lines) + "\n")

print("with qword pointer:", sum(1 for r in rows if qword_tables.get(r[0])))
print("with code ref:", sum(1 for r in rows if code_hits.get(r[0])))
for addr, enc, sec, name in rows[:6]:
    print(f"  0x{addr:x} {name} q={qword_tables.get(addr)} code={code_hits.get(addr)}")
