"""Dump every .pdata fragment inside an address range, fragment by fragment.

    .\\tools\\annore\\ghidra.ps1 --game 1800 py-query tools\\annore\\scat_dump.py 141da2e00 141da3600

Why: `DisassembleCommand(start, set, followFlow=True)` stops at the first instruction whose flow
leaves the set (a RET, a JMP to another function), so one call never covers several functions, and
the projects here hold 0 instructions until something disassembles them.  A `.pdata` BeginAddress
is a real instruction boundary (PE directory 3), so decoding each fragment from its own begin is
safe and the recorded EndAddress bounds it.  Fragments whose flow leaves early are reported with
the bytes actually decoded, never padded with a made-up decode of the gap.

Arguments
    <lo> <hi>     VA range (hex, 0x optional).  RVAs are accepted too (image base added).
    --filter S    only print rows whose text contains S (case-insensitive)
    --bytes       also print the fragment extents and decoded coverage
"""
import struct
import sys

s = session  # noqa: F821

args = sys.argv[1:]
filt = None
show_bytes = False
pos = []
i = 0
while i < len(args):
    if args[i] == "--filter":
        i += 1
        filt = args[i].upper()
    elif args[i] == "--bytes":
        show_bytes = True
    else:
        pos.append(args[i])
    i += 1

BASE = 0x140000000
lo = int(pos[0], 16)
hi = int(pos[1], 16)
if lo < 0x100000000:
    lo += BASE
if hi < 0x100000000:
    hi += BASE

pe = s.pe
mm = pe._mm
hdr = mm[:0x1000]
e_lfanew = struct.unpack_from("<I", hdr, 0x3C)[0]
nsec = struct.unpack_from("<H", hdr, e_lfanew + 6)[0]
opt = e_lfanew + 24
dd = opt + 112
exc_rva, exc_size = struct.unpack_from("<II", hdr, dd + 3 * 8)

# .pdata -> file offset
def rva_to_off(rva):
    sec = opt + struct.unpack_from("<H", hdr, e_lfanew + 20)[0] if False else None
    o = e_lfanew + 24 + struct.unpack_from("<H", hdr, e_lfanew + 20)[0]
    for k in range(nsec):
        p = e_lfanew + 24 + struct.unpack_from("<H", hdr, e_lfanew + 20)[0] + k * 40
        vsize, va, rsize, raw = struct.unpack_from("<IIII", hdr, p + 8)
        if va <= rva < va + max(vsize, rsize):
            return raw + (rva - va)
    return None


off = rva_to_off(exc_rva)
blob = mm[off:off + exc_size]
frags = []
for k in range(0, len(blob) - 11, 12):
    b, e, u = struct.unpack_from("<III", blob, k)
    va = BASE + b
    if lo <= va < hi:
        frags.append((va, BASE + e, u))

print(f"range 0x{lo:x}..0x{hi:x}  fragments={len(frags)}")
total_bytes = 0
total_instr = 0
for begin, end, unwind in frags:
    rows = s.disasm(begin, end)
    # decoded byte extent = last instruction address + its length, taken from the next row
    got = 0
    for a, t, _f in rows:
        got += 1
    total_instr += got
    total_bytes += end - begin
    head = f"== 0x{begin:x}..0x{end:x} ({end - begin:#x} B) unwind=0x{unwind:x} rows={got}"
    if show_bytes:
        print(head)
    elif not rows:
        print(head + "   (no instructions decoded)")
    for a, t, _f in rows:
        if filt and filt not in t.upper():
            continue
        print(f"   {a}  {t}")
print(f"TOTAL fragments={len(frags)} bytes={total_bytes} rows={total_instr}")
