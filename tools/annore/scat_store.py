"""Every memory store in the image whose destination span overlaps a struct field.

    .\\tools\\annore\\ghidra.ps1 --game 1800 py-query tools\\annore\\scat_store.py 7f0 7fc 804

Why not "scan for the 4-byte displacement": a float field at +0x7f0 can be covered by a 16-byte
`MOVUPS [reg+0x7f0]`, an 8-byte `MOVSD [reg+0x7ec]`, a 4-byte `MOVSS [reg+0x7f0]`, or an indexed
store `MOVSS [reg+rcx*4+0x700]`.  This decodes every store encoding below and compares the *byte
span*, so an overlapping wider store is never missed.

    F3 0F 11  MOVSS   4 B      F2 0F 11  MOVSD      8 B
    0F 11     MOVUPS  16 B     0F 13     MOVLPS     8 B
    F3 0F 7F  MOVDQU  16 B     66 0F 7F  MOVDQA    16 B
    66 0F 11  MOVUPD  16 B     C7 /0     MOV imm32  4 B

Read-only.
"""
import struct
import sys

s = session  # noqa: F821

BASE = 0x140000000
fields = [int(a, 16) for a in sys.argv[1:] if not a.startswith("--")]

pe = s.pe
mm = pe._mm
hdr = mm[:0x1000]
e_lfanew = struct.unpack_from("<I", hdr, 0x3C)[0]
nsec = struct.unpack_from("<H", hdr, e_lfanew + 6)[0]
opt = e_lfanew + 24
so = opt + 240
secs = []
for k in range(nsec):
    p = so + k * 40
    vsize, sva, rsize, raw = struct.unpack_from("<IIII", hdr, p + 8)
    flags = struct.unpack_from("<I", hdr, p + 36)[0]
    secs.append((sva, vsize, rsize, raw, flags))
exec_secs = [(sva, raw, min(rsize, max(vsize, rsize))) for sva, vsize, rsize, raw, f in secs
             if f & 0x20000000 and rsize]

dd = opt + 112
exc_rva, exc_size = struct.unpack_from("<II", hdr, dd + 3 * 8)


def rva_to_off(rva):
    for sva, vsize, rsize, raw, f in secs:
        if sva <= rva < sva + max(vsize, rsize):
            return raw + (rva - sva)
    return None


exc_off = rva_to_off(exc_rva)
blob_exc = mm[exc_off:exc_off + exc_size]
pdata = sorted(struct.unpack_from("<III", blob_exc, k) for k in range(0, len(blob_exc) - 11, 12))


def pdata_lookup(rva):
    lo, hi = 0, len(pdata) - 1
    while lo <= hi:
        mid = (lo + hi) // 2
        b, e, u = pdata[mid]
        if rva < b:
            hi = mid - 1
        elif rva >= e:
            lo = mid + 1
        else:
            return b, e
    return None


# (prefix bytes, kind, width)
FAMILIES = [
    (b"\xf3\x0f\x11", "MOVSS", 4),
    (b"\xf2\x0f\x11", "MOVSD", 8),
    (b"\x0f\x11", "MOVUPS", 16),
    (b"\x66\x0f\x11", "MOVUPD", 16),
    (b"\xf3\x0f\x7f", "MOVDQU", 16),
    (b"\x66\x0f\x7f", "MOVDQA", 16),
    (b"\x0f\x13", "MOVLPS", 8),
]

hits = []
for sva, raw, size in exec_secs:
    b = mm[raw:raw + size]
    for prefix, kind, width in FAMILIES:
        i = 0
        while True:
            i = b.find(prefix, i)
            if i < 0:
                break
            site = i
            i += 1
            j = site + len(prefix)
            if j + 1 >= len(b):
                continue
            modrm = b[j]
            mod, reg, rm = modrm >> 6, (modrm >> 3) & 7, modrm & 7
            if rm == 5 and mod == 0:
                continue          # RIP-relative, not a struct field
            if mod == 2:
                p = j + 1 + (1 if rm == 4 else 0)
                if p + 4 > len(b):
                    continue
                disp = struct.unpack_from("<i", b, p)[0]
                hits.append((BASE + sva + site, disp, width, kind + (" [sib]" if rm == 4 else "")))
            elif mod == 1:
                p = j + 1 + (1 if rm == 4 else 0)
                if p + 1 > len(b):
                    continue
                disp = struct.unpack_from("<b", b, p)[0]
                hits.append((BASE + sva + site, disp, width, kind + " [d8]"))
            elif mod == 0:
                hits.append((BASE + sva + site, 0, width, kind + (" [sib0]" if rm == 4 else " [0]")))
    # ---- C7 /0 imm32  (mov dword ptr [reg+disp32], imm32)
    i = 0
    while True:
        i = b.find(b"\xc7", i)
        if i < 0:
            break
        site = i
        i += 1
        j = site + 1
        if j >= len(b):
            continue
        modrm = b[j]
        mod, reg, rm = modrm >> 6, (modrm >> 3) & 7, modrm & 7
        if reg != 0 or (rm == 5 and mod == 0):
            continue
        if mod == 2:
            p = j + 1 + (1 if rm == 4 else 0)
            if p + 4 > len(b):
                continue
            disp = struct.unpack_from("<i", b, p)[0]
            hits.append((BASE + sva + site, disp, 4, "MOV imm32" + (" [sib]" if rm == 4 else "")))
        elif mod == 1:
            p = j + 1 + (1 if rm == 4 else 0)
            if p + 1 > len(b):
                continue
            disp = struct.unpack_from("<b", b, p)[0]
            hits.append((BASE + sva + site, disp, 4, "MOV imm32 [d8]"))

print(f"fields={[hex(f) for f in fields]}  stores_decoded={len(hits)}")
for field in fields:
    rows = []
    for site, disp, width, kind in hits:
        if disp < -0x200 or disp > 0x8000:
            continue
        if disp + width > field and disp <= field + 3:
            rows.append((site, disp, width, kind))
    print(f"== field +0x{field:x}  overlapping stores={len(rows)}")
    for site, disp, width, kind in sorted(rows):
        got = pdata_lookup(site - BASE)
        fn = f"0x{BASE + got[0]:x}..0x{BASE + got[1]:x}" if got else "-"
        print(f"   0x{site:x}  disp=+0x{disp:x} w={width:<2} {kind:<22} func {fn}")
print("done")
