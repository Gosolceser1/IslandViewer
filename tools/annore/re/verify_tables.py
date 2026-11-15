"""Structural validation of the published RTTI/vtable/hierarchy tables against the executable.

For a sample of rows it re-reads the binary and checks every field, rather than trusting the
generator's own output.

Usage:
    python verify_tables.py <Anno1800.exe>
"""
import random
import struct
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
DOCS = ROOT / "docs" / "anno1800" / "engine"
BASE = 0x140000000
b = open(sys.argv[1], "rb").read()

e = struct.unpack_from("<I", b, 0x3C)[0]
coff = e + 4
n = struct.unpack_from("<H", b, coff + 2)[0]
opt = coff + 20
osz = struct.unpack_from("<H", b, coff + 16)[0]
t = opt + osz
secs = []
for i in range(n):
    o = t + i * 40
    nm = b[o:o + 8].split(b"\0")[0].decode()
    vs, va, rs, rp = struct.unpack_from("<IIII", b, o + 8)
    secs.append((nm, va, max(vs, rs), rp, rs))


def off(va):
    for nm, sva, vsz, rp, rs in secs:
        if sva <= va - BASE < sva + vsz:
            return rp + (va - BASE - sva)
    return None


def q(va):
    return struct.unpack_from("<Q", b, off(va))[0]


def u32(va):
    return struct.unpack_from("<I", b, off(va))[0]


def cstr(va):
    o = off(va)
    end = b.find(b"\0", o)
    return b[o:end].decode("ascii", "ignore")


def incode(va):
    for nm, sva, vsz, rp, rs in secs:
        if nm in (".text", ".text1") and sva <= va - BASE < sva + vsz:
            return True
    return False


random.seed(7)
vt = [l.rstrip("\n").split("\t") for l in open(DOCS / "engine-vtables.tsv", encoding="utf-8")][1:]
bad = 0
for r in random.sample(vt, 25):
    vtable = int(r[0], 16)
    loc = int(r[2], 16)
    td = int(r[3], 16)
    slots = int(r[6])
    ok = True
    ok &= q(vtable - 8) == loc
    ok &= bool(u32(loc) == 1)
    ok &= BASE + u32(loc + 12) == td
    ok &= cstr(td + 16) == r[4]
    k = 0
    while incode(q(vtable + k * 8)):
        k += 1
    ok &= k == slots
    if not ok:
        bad += 1
        print("VTBAD", r[:7], "recount", k)
print(f"vtables: 25 sampled, {25 - bad} pass")

types = [l.rstrip("\n").split("\t") for l in open(DOCS / "engine-rtti-types.tsv", encoding="utf-8")][1:]
bad = 0
for r in random.sample(types, 25):
    td = int(r[0], 16)
    ok = cstr(td + 16) == r[1]
    ok &= struct.unpack_from("<Q", b, off(td) + 8)[0] == 0
    if r[4] == "yes":
        ok &= int(r[5], 16) - 8 and q(int(r[5], 16) - 8) != 0
    if not ok:
        bad += 1
        print("TDBAD", r)
print(f"types: 25 sampled, {25 - bad} pass")

edges = [l.rstrip("\n").split("\t") for l in open(DOCS / "engine-class-hierarchy.tsv", encoding="utf-8")][1:]
bad = 0
for r in random.sample(edges, 25):
    child = int(r[0], 16)
    parent = int(r[2], 16)
    # find the child's locator via its type file row
    row = next(x for x in types if int(x[0], 16) == child)
    vtable = int(row[5], 16)
    col = q(vtable - 8)
    cd = BASE + u32(col + 16)
    nbase = u32(cd + 8)
    arr = u32(cd + 12)
    bases = [BASE + u32(BASE + u32(BASE + arr + 4 * k)) for k in range(nbase)]
    ok = bases[0] == child and parent in bases[1:]
    if not ok:
        bad += 1
        print("EDGEBAD", r, len(bases))
print(f"hierarchy: 25 sampled, {25 - bad} pass")

reg = [l.rstrip("\n").split("\t") for l in open(DOCS / "engine-phoenix-registry.tsv", encoding="utf-8")][1:]
bad = 0
for r in random.sample(reg, 25):
    if cstr(int(r[4], 16)) != r[3]:
        bad += 1
        print("REGBAD", r)
print(f"registry: 25 sampled, {25 - bad} pass")
