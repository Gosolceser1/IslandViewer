"""Full RTTI/vtable scan of Anno1800.exe.

Model (validated in rtti_probe.py against 24,963 locators whose pSelf equals their own RVA):
  TypeDescriptor   { void* vftable; void* spare=0; char name[]; }   name starts ".?A"
  CompleteObjectLocator x64 { u32 sig=1; u32 offset; u32 cdOffset; u32 tdRva; u32 cdRva; u32 selfRva; }
  vtable           qword[-1] = locator VA, qword[0..] = function pointers

Outputs: a TSV of every vtable (address, locator, class name, slots, first/last slot, naming) and a
summary printed to stdout.
"""
import struct
import sys
from collections import Counter
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[3]
DOCS = ROOT / "docs" / "anno1800" / "engine"

BASE = 0x140000000
exe, out = sys.argv[1], sys.argv[2]
b = open(exe, "rb").read()

e = struct.unpack_from("<I", b, 0x3C)[0]
coff = e + 4
nsec = struct.unpack_from("<H", b, coff + 2)[0]
opt = coff + 20
opt_size = struct.unpack_from("<H", b, coff + 16)[0]
magic = struct.unpack_from("<H", b, opt)[0]
dd = opt + (0x70 if magic == 0x20B else 0x60)
secs = []
table = opt + opt_size
for i in range(nsec):
    o = table + i * 40
    name = b[o:o + 8].split(b"\0")[0].decode("ascii", "ignore")
    vsize, va, rawsize, rawptr = struct.unpack_from("<IIII", b, o + 8)
    secs.append((name, va, max(vsize, rawsize), rawptr, rawsize))

sec_by_name = {s[0]: s for s in secs}


def va_off(va):
    for _n, sva, vsz, rawptr, rawsize in secs:
        if sva <= va - BASE < sva + vsz:
            return rawptr + (va - BASE - sva)
    return None


def in_sec(va):
    return va_off(va) is not None


def cstr(va, limit=256):
    o = va_off(va)
    if o is None:
        return None
    end = b.find(b"\0", o, o + limit)
    if end < 0:
        return None
    try:
        return b[o:end].decode("ascii")
    except UnicodeDecodeError:
        return None


# A vtable slot is a code pointer. Code lives in .text and .text1 - every one of the 279,568
# .pdata functions is there. .xtext is executable but holds RTTI/vtables/strings and has ZERO
# .pdata entries; pointers into it are data. Validation: the documented rd3d::CMessageQueue
# vtable 0x1451f1a60 has 11 slots under this rule, matching the Ghidra dump; including .xtext
# would count data qwords after it as slots 12+.
code_ranges = []
for nm, sva, vsz, rawptr, rawsize in secs:
    if nm in (".text", ".text1"):
        code_ranges.append((BASE + sva, BASE + sva + vsz))


# --- .pdata function bodies: the only addresses a vtable slot may legally hold
pdata_rva, pdata_size = struct.unpack_from("<II", b, dd + 3 * 8)
po = va_off(pdata_rva + BASE)
rf = np.frombuffer(b, dtype="<u4", count=(pdata_size // 12) * 3, offset=po).reshape(-1, 3)
order = np.argsort(rf[:, 0])
begins = rf[order, 0].astype(np.uint64) + np.uint64(BASE)
ends = rf[order, 1].astype(np.uint64) + np.uint64(BASE)
print(f".pdata functions: {len(begins)}")


def is_function(va):
    i = int(np.searchsorted(begins, np.uint64(va), side="right")) - 1
    return i >= 0 and begins[i] <= va < ends[i]


def is_code(va):
    return any(a <= va < z for a, z in code_ranges)



# ---- TypeDescriptors
tds = {}
for name, sva, vsz, rawptr, rawsize in secs:
    if name in (".text", ".text1"):
        continue
    seg = b[rawptr:rawptr + rawsize]
    start = 0
    while True:
        i = seg.find(b".?A", start)
        if i < 0:
            break
        start = i + 1
        if i < 16 or i + 32 > len(seg):
            continue
        vft = struct.unpack_from("<Q", b, rawptr + i - 16)[0]
        spare = struct.unpack_from("<Q", b, rawptr + i - 8)[0]
        if spare != 0 or not in_sec(vft):
            continue
        nm = cstr(BASE + sva + i)
        if not nm or not nm.startswith(".?A"):
            continue
        tds[BASE + sva + i - 16] = nm
print(f"type descriptors: {len(tds)}")

# ---- locators
td_rvas = {va - BASE for va in tds}
cols = {}
for name, sva, vsz, rawptr, rawsize in secs:
    if name in (".text", ".text1"):
        continue
    seg = b[rawptr:rawptr + rawsize]
    n = len(seg) // 4
    a = np.frombuffer(seg, dtype="<u4", count=n)
    for i in np.nonzero(a == 1)[0]:
        off = rawptr + i * 4
        if i * 4 + 24 > rawsize:
            continue
        sig, offset, cd, td_rva, cd_rva, self_rva = struct.unpack_from("<IIIIII", b, off)
        if td_rva not in td_rvas:
            continue
        col_va = BASE + sva + i * 4
        cols[col_va] = td_rva
print(f"locators: {len(cols)}   self-consistent: {sum(1 for va in cols if struct.unpack_from('<I', b, va_off(va) + 20)[0] == va - BASE)}")

# ---- find qword references to locators, anywhere
col_arr = np.array(sorted(cols), dtype=np.uint64)
hits = []
for name, sva, vsz, rawptr, rawsize in secs:
    seg = b[rawptr:rawptr + rawsize]
    n = len(seg) // 8
    if n == 0:
        continue
    q = np.frombuffer(seg, dtype="<u8", count=n)
    idx = np.searchsorted(col_arr, q)
    idx = np.clip(idx, 0, len(col_arr) - 1)
    ok = col_arr[idx] == q
    for i in np.nonzero(ok)[0]:
        hits.append((BASE + sva + int(i) * 8, int(q[i]), name))
print(f"qword references to a locator: {len(hits)}")
print("  by section:", Counter(h[2] for h in hits))

# ---- count slots after each reference
vt = []
for at, col_va, secname in hits:
    vt_va = at + 8
    slots = []
    p = vt_va
    while True:
        o = va_off(p)
        if o is None or o + 8 > len(b):
            break
        v = struct.unpack_from("<Q", b, o)[0]
        if not is_code(v):
            break
        slots.append(v)
        p += 8
    vt.append((vt_va, col_va, secname, slots))

print(f"vtables: {len(vt)}")
print("  slot counts:", Counter(len(s[3]) for s in vt).most_common(12))
print("  zero-slot:", sum(1 for s in vt if not s[3]))
print("  classes with >1 vtable:", sum(1 for _c, n in Counter(s[1] for s in vt).items() if n > 1))
print("  distinct locators used:", len({s[1] for s in vt}))

# named-slot cross reference
named = {}
for line in open(DOCS / "engine-tree.tsv", encoding="utf-8"):
    p = line.rstrip("\n").split("\t")
    if len(p) != 5 or p[0] == "namespace":
        continue
    for f in p[4].split(","):
        if f:
            named.setdefault(int(f, 16), []).append(f"{p[0]}::{p[1]}::{p[2]}" if p[0] else f"{p[1]}::{p[2]}")

named_vt = [(v, c, s, sl) for v, c, s, sl in vt if any(x in named for x in sl)]
print(f"  vtables with >=1 named slot: {len(named_vt)}")

zero = [(v, c, s) for v, c, s, sl in vt if not sl]
print(f"  zero-slot vtables: {len(zero)}")
for v, c, s in zero[:8]:
    q0 = struct.unpack_from("<Q", b, va_off(v))[0]
    print(f"    vt=0x{v:x} loc=0x{c:x} slot0=0x{q0:x} func={is_function(q0)}")

with open(out, "w", encoding="utf-8", newline="\n") as fh:
    fh.write("vtable\tsection\tlocator\ttype_descriptor\tclass\tclass_code\tslots\tfirst_slot\tlast_slot\tnamed_slot\tnamed_name\n")
    for vt_va, col_va, secname, slots in sorted(vt):
        if not slots:
            continue
        td_va = BASE + cols.get(col_va, 0)
        cls = tds.get(td_va, "")
        code = cls[4:].split("@")[0] if cls.startswith(".?AV") else ""
        named_slot = ""
        named_name = ""
        for k, s in enumerate(slots):
            if s in named:
                named_slot = k
                named_name = " | ".join(named[s])
                break
        fh.write(
            f"0x{vt_va:x}\t{secname}\t0x{col_va:x}\t0x{td_va:x}\t{cls}\t{code}\t{len(slots)}\t"
            f"0x{slots[0]:x}\t0x{slots[-1]:x}\t{named_slot}\t{named_name}\n"
        )
print("wrote", out)
