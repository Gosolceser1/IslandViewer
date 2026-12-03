"""Functions that LOAD every given [reg + disp8/disp32] offset as a float (movss/movups/mulss/addss/comiss sources)
- the read-side twin of fgroup.py (Anno 1800). Finds the consumer of a record by the fields it reads together.

    python -I tools/re-scan/lgroup.py 0x20 0x24 0x28 0x2c 0x30
"""
import bisect, collections, os, re, struct, sys
HERE = os.path.dirname(os.path.abspath(__file__))
d = open(os.path.join(HERE, "..", "Anno1800.exe"), "rb").read()
pe = struct.unpack_from("<I", d, 0x3C)[0]; opt = pe + 24
n = struct.unpack_from("<H", d, pe + 6)[0]; sz = struct.unpack_from("<H", d, pe + 20)[0]
secs = [struct.unpack_from("<8sIIII", d, opt + sz + i * 40) for i in range(n)]
B = 0x140000000
def v2o(v):
    for nm, vs, va, rs, ro in secs:
        if B + va <= v < B + va + rs:
            return ro + v - B - va
er, es = struct.unpack_from("<II", d, opt + 112 + 24); o = v2o(B + er)
spans = sorted((B + struct.unpack_from("<I", d, o + 12 * k)[0], B + struct.unpack_from("<I", d, o + 12 * k + 4)[0]) for k in range(es // 12))
starts = [s for s, e in spans]
def func(a):
    i = bisect.bisect_right(starts, a) - 1
    return spans[i][0] if i >= 0 and a < spans[i][1] else None
offs = [int(x, 16) for x in sys.argv[1:]]
hits = collections.defaultdict(set)
# float-source opcodes: F3/F2 [REX] 0F {10 movss, 58 add, 59 mul, 5C sub, 5D min, 5E div, 5F max, 51 sqrt}; [REX] 0F {10,28} movups/aps; 0F 2F comiss
for nm, vs, va, rs, ro in secs:
    if not nm.startswith(b".text"):
        continue
    sec = d[ro:ro + rs]
    for off in offs:
        disp, modrm = (bytes([off]), rb"([\x40-\x43\x45-\x7f])") if off < 0x80 else (struct.pack("<i", off), rb"([\x80-\x83\x85-\xbf])")
        pat = rb"(?:[\xf3\xf2][\x40-\x4f]?\x0f[\x10\x58\x59\x5c\x5d\x5e\x5f\x51]|[\x40-\x4f]?\x0f[\x10\x28\x2f])" + modrm + re.escape(disp)
        for m in re.finditer(pat, sec):
            f = func(B + va + m.start())
            if f:
                hits[f].add(off)
for f, s in sorted(hits.items()):
    if len(s) == len(offs):
        print(hex(f))
