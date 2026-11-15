"""List direct `call rel32` sites to an address, with the instructions that set up RCX/RDX.

    .\\tools\\annore\\ghidra.ps1 --game 1800 py-query tools\\annore\\scat_callers.py 141da2ef0 141da2e10

For each site: the caller's `.pdata` function, and the 14 instructions before the call, so the
argument registers are read instead of assumed.  Read-only.
"""
import struct
import sys

s = session  # noqa: F821

BASE = 0x140000000
targets = [int(a, 16) for a in sys.argv[1:] if not a.startswith("--")]
BACK = 14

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


blob_exc = mm[rva_to_off(exc_rva):rva_to_off(exc_rva) + exc_size]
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


for target in targets:
    print(f"== callers of 0x{target:x}")
    sites = []
    for sva, raw, size in exec_secs:
        b = mm[raw:raw + size]
        i = b.find(b"\xe8")
        while i >= 0:
            if i + 5 <= len(b):
                rel = struct.unpack_from("<i", b, i + 1)[0]
                if (BASE + sva + i + 5 + rel) == target:
                    sites.append(BASE + sva + i)
            i = b.find(b"\xe8", i + 1)
    for site in sites:
        got = pdata_lookup(site - BASE)
        if not got:
            print(f"  0x{site:x}  (no .pdata function)")
            continue
        lo, hi = BASE + got[0], BASE + got[1]
        rows = s.disasm(lo, hi)
        addrs = [int(a, 16) for a, _t, _f in rows]
        idx = None
        for n, a in enumerate(addrs):
            if a == site:
                idx = n
                break
        print(f"  0x{site:x}  in 0x{lo:x}..0x{hi:x}")
        if idx is None:
            print("     site not decoded in that range")
            continue
        for a, text, _f in rows[max(0, idx - BACK):idx + 1]:
            print(f"     {a}  {text}")
    if not sites:
        print("   none")
print("done")
