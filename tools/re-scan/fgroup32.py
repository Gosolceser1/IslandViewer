import bisect, collections, os, re, struct, sys

# fgroup.py for 32-bit displacements: functions that store to ALL of the given [reg + disp32] field offsets
# (integer mov 89 / C7 with REX.W or not, and SSE movss/movsd/movups/movaps/movq stores). Offsets >= 0x80 are
# encoded with a 32-bit displacement, which fgroup.py (disp8 only) cannot see. Function bounds come from .pdata.
#
#   python -I tools/re-scan/fgroup32.py 0x80 0x88 0x90 0x98 0xc0

HERE = os.path.dirname(os.path.abspath(__file__))
d = open(os.path.join(HERE, "..", "Anno1800.exe"), "rb").read()
pe = struct.unpack_from("<I", d, 0x3C)[0]
opt = pe + 24
n = struct.unpack_from("<H", d, pe + 6)[0]
sz = struct.unpack_from("<H", d, pe + 20)[0]
secs = [struct.unpack_from("<8sIIII", d, opt + sz + i * 40) for i in range(n)]
B = 0x140000000


def v2o(v):
    for nm, vs, va, rs, ro in secs:
        if B + va <= v < B + va + rs:
            return ro + v - B - va
    return None


exc_rva, exc_size = struct.unpack_from("<II", d, opt + 112 + 3 * 8)
o = v2o(B + exc_rva)
spans = sorted((B + struct.unpack_from("<I", d, o + 12 * k)[0], B + struct.unpack_from("<I", d, o + 12 * k + 4)[0]) for k in range(exc_size // 12))
starts = [s for s, e in spans]


def func(a):
    i = bisect.bisect_right(starts, a) - 1
    return spans[i][0] if i >= 0 and a < spans[i][1] else None


offsets = [int(x, 16) for x in sys.argv[1:]]
hits = collections.defaultdict(set)
for nm, vs, va, rs, ro in secs:
    if not nm.startswith(b".text"):
        continue
    sec = d[ro:ro + rs]
    for off in offsets:
        disp = struct.pack("<i", off)
        # ModRM mod=10, rm != 4 (no SIB), any reg; then disp32.
        pattern = rb"(?:[\xf3\xf2\x66][\x40-\x4f]?\x0f[\x11\x29\xd6]|\x0f[\x11\x29]|[\x40-\x4f]?[\x89\xc7])([\x80-\x83\x85-\xbf])" + re.escape(disp)
        for m in re.finditer(pattern, sec):
            if m.group(1)[0] & 7 == 4:
                continue
            f = func(B + va + m.start())
            if f:
                hits[f].add(off)
for f, s in sorted(hits.items()):
    if len(s) == len(offsets):
        print(hex(f))
