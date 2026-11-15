"""Locate the functions that touch a struct field, two independent ways.

    .\\tools\\annore\\ghidra.ps1 --game 1800 py-query tools\\annore\\scat_scan.py --global 1462bc7d0 --offs 4d60,7f0,7fc
    .\\tools\\annore\\ghidra.ps1 --game 1800 py-query tools\\annore\\scat_scan.py --disp 7f0,804

Mode `--global G`: every RIP-relative reference to the global `G` in the executable sections is found
by exact 4-byte displacement, resolved to its containing function through `.pdata` (never through
Ghidra's function manager, which holds 1-byte stubs here), and every instruction of that function
whose text mentions one of `--offs` is printed.  A store is flagged.

Mode `--disp V`: every occurrence of the little-endian dword `V` in the executable sections is taken
as a candidate 32-bit displacement; the covering `.pdata` RUNTIME_FUNCTION is looked up by RVA
(binary search) and its function is disassembled from its BeginAddress.  Rows are printed only when
the decoded instruction actually contains the displacement at the byte offset where the dword sits,
so a hit inside an immediate or a data byte is reported as `(not on a displacement)`.

Every address printed is a VA (image base 0x140000000).  Read-only apart from the transient
disassembly transaction.
"""
import re
import struct
import sys

s = session  # noqa: F821

BASE = 0x140000000
args = sys.argv[1:]
mode = None
target_global = None
values = []
offsets = []
max_funcs = 60
require = []
i = 0
while i < len(args):
    a = args[i]
    if a == "--global":
        i += 1
        mode = "global"
        target_global = int(args[i], 16)
        if target_global < 0x100000000:
            target_global += BASE
    elif a == "--disp":
        i += 1
        mode = "disp"
        values = [int(v, 16) if v.lower().startswith("0x") else int(v, 16)
                  for v in args[i].split(",")]
    elif a == "--offs":
        i += 1
        offsets = [int(v, 16) for v in args[i].split(",")]
    elif a == "--max":
        i += 1
        max_funcs = int(args[i])
    elif a == "--require":
        i += 1
        require.extend(int(v, 16) for v in args[i].split(","))
    i += 1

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
pdata = []
blob = mm[exc_off:exc_off + exc_size]
for k in range(0, len(blob) - 11, 12):
    pdata.append(struct.unpack_from("<III", blob, k))
pdata.sort()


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
            return b, e, u
    return None


# Ops that are commonly encoded with a RIP-relative modrm; only a prefilter.
ops = pe._RIP_OPS
modrm = pe._RIP_MODRM
if isinstance(ops, str):
    ops = ops.encode("latin-1")
if isinstance(modrm, str):
    modrm = modrm.encode("latin-1")
if b"\\x" in ops:
    ops = bytes.fromhex(ops.decode().replace("\\x", ""))
if b"\\x" in modrm:
    modrm = bytes.fromhex(modrm.decode().replace("\\x", ""))
rip_rx = re.compile(b"[" + re.escape(ops) + b"][" + re.escape(modrm) + b"]")

funcs = {}
if mode == "global":
    sites = []
    for sva, raw, size in exec_secs:
        b = mm[raw:raw + size]
        for m in rip_rx.finditer(b):
            i2 = m.start()
            if i2 + 6 > len(b):
                break
            d = struct.unpack_from("<i", b, i2 + 2)[0]
            if BASE + sva + i2 + 6 + d == target_global:
                sites.append(BASE + sva + i2)
    print(f"global 0x{target_global:x}  rip-rel sites={len(sites)}")
    for site in sites:
        hit = pdata_lookup(site - BASE)
        key = (BASE + hit[0], BASE + hit[1]) if hit else (site, site + 0x400)
        funcs.setdefault(key, []).append(site)
elif mode == "disp":
    for value in values:
        pat = struct.pack("<I", value)
        print(f"== disp 0x{value:x}: scanning executable bytes for {pat.hex()}")
        for sva, raw, size in exec_secs:
            b = mm[raw:raw + size]
            p = b.find(pat)
            n = 0
            while p >= 0:
                if p >= 2 and p + 4 <= len(b):
                    hit = pdata_lookup(sva + p)
                    if hit:
                        key = (BASE + hit[0], BASE + hit[1])
                        funcs.setdefault(key, []).append(BASE + sva + p)
                p = b.find(pat, p + 1)
                n += 1
            if n:
                print(f"   section 0x{sva:x}: {n} candidate(s)")
else:
    print("usage: --global <va> --offs a,b | --disp a,b")
    raise SystemExit(2)

print(f"candidate functions={len(funcs)}")
needles = [f"+ 0x{o:x}]".upper() for o in offsets]
req = [f"+ 0x{o:x}]".upper() for o in require]
shown = 0
for n, ((lo, hi), sites) in enumerate(sorted(funcs.items())):
    if shown >= max_funcs:
        print(f"   ... stopped after {shown} printed functions of {len(funcs)} candidates (--max)")
        break
    rows = s.disasm(lo, hi)
    if req:
        texts = " ".join(t.upper() for _a, t, _f in rows)
        if not all(r in texts for r in req):
            continue
    shown += 1
    print(f"== func 0x{lo:x}..0x{hi:x} ({hi - lo:#x} B, {len(rows)} rows) sites={[hex(x) for x in sites[:8]]}")
    addrs = [int(a, 16) for a, _t, _f in rows]
    for n2, (a, text, _f) in enumerate(rows):
        up = text.upper()
        start = addrs[n2]
        end = addrs[n2 + 1] if n2 + 1 < len(addrs) else min(start + 16, hi)
        inside = [x for x in sites if start <= x < end]
        store = bool(re.match(r"(MOV|MOVSS|MOVSD|MOVUPS|VMOV|ANDPS|ORPS|XORPS|STOS)", up)) and "PTR [" in up
        if mode == "disp":
            if not inside:
                continue
            print(f"   {a}  {text}   {'STORE' if store else 'other'}"
                  f"{'  <== disp at 0x%x' % inside[0]}")
            continue
        if any(nd in up for nd in needles):
            print(f"   {a}  {text}   {'STORE' if store else 'load/lea'}")
print("done")
