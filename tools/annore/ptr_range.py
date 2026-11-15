"""Find every code/data site whose encoded pointer falls inside a 64 KiB address RANGE.

    .\\tools\\annore\\ghidra.ps1 --game 117 py-query tools\\annore\\ptr_range.py 1457e3400 1457e3800

Why: `refs <addr>` matches one exact target.  A vtable is often materialised as `vtable + n*8` (a
secondary / `this`-adjusted subobject vtable) or the object is built by copying a nearby table, so
searching for the exact base returns nothing while the object is in fact constructed.  This scans

  * `lea r64,[rip+disp32]` / `mov r64,[rip+disp32]` whose effective address lands in the range,
  * `mov r64,imm64` (48 B8+r) with a value in the range,
  * 8-byte-aligned qwords in data blocks whose value is in the range,

and reports each site, its kind and the owning function.  Read-only.

The range must lie inside one 64 KiB page so that one 6-byte tail pattern finds every candidate in
a single pass; a wider range needs two calls.
"""
import re
import struct
import sys

s = session  # noqa: F821

lo = int(sys.argv[1], 16)
hi = int(sys.argv[2], 16)
assert hi - lo <= 0x10000, "keep the range inside one 64 KiB page"

pe = s.pe
mm = pe._mm
def _hexset(value):
    """`_RIP_OPS` is the literal text b'\\\\x8d\\\\x8b...' (escaped), not raw bytes."""
    if isinstance(value, bytes):
        text = value.decode("latin-1")
    else:
        text = value
    if "\\x" in text:
        return bytes.fromhex(text.replace("\\x", ""))
    return bytes(value)


rip_ops = _hexset(pe._RIP_OPS)
rip_modrm = _hexset(pe._RIP_MODRM)
rx = re.compile(b"[" + re.escape(rip_ops) + b"][" + re.escape(rip_modrm) + b"]")
tail6 = struct.pack("<Q", lo & 0xFFFFFFFFFFFF0000)[2:]   # bytes 2..7 of any address in the page

print(f"range 0x{lo:x}..0x{hi:x}")


def owner(va):
    f = s.function_before(va)
    return f"{s.hex(f.getEntryPoint())} {f.getName()}" if f else "-"


hits = []
for name, va, raw, size in pe.exec_sections:
    blob = mm[raw:raw + size]
    for m in rx.finditer(blob):
        i = m.start()
        if i + 6 > len(blob):
            break
        disp = struct.unpack_from("<i", blob, i + 2)[0]
        t = va + i + 6 + disp
        if lo <= t < hi:
            start = i - 1 if i >= 1 and 0x40 <= blob[i - 1] <= 0x4F else i
            hits.append((va + start, t, f"rip-rel op{blob[i]:02x}", True))
    p = blob.find(tail6)
    while p >= 0:
        q = p - 2
        if q >= 0 and q + 8 <= len(blob):
            t = struct.unpack_from("<Q", blob, q)[0]
            if lo <= t < hi and q >= 2 and blob[q - 2] == 0x48 and 0xB8 <= blob[q - 1] <= 0xBF:
                hits.append((va + q - 2, t, "mov r64,imm64", True))
        p = blob.find(tail6, p + 1)

for name, va, raw, size in pe.data_sections:
    blob = mm[raw:raw + size]
    p = blob.find(tail6)
    while p >= 0:
        q = p - 2
        if q >= 0 and q + 8 <= len(blob) and q % 8 == 0:
            t = struct.unpack_from("<Q", blob, q)[0]
            if lo <= t < hi:
                hits.append((va + q, t, "qword", False))
        p = blob.find(tail6, p + 1)

if not hits:
    print("  no site materialises an address in this range")
for site, target, kind, is_code in hits:
    fn = f"  [{owner(site)}]" if is_code else ""
    print(f"  0x{site:x} -> 0x{target:x}  {kind}{fn}")
print(f"TOTAL={len(hits)}")
