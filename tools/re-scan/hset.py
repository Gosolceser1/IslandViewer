import bisect, collections, os, re, struct, sys

# Functions that set effect handles stored at ALL of the given [reg + disp8] offsets: a
# `mov rcx, [reg + off]` (48/49 8B 4x off) followed within 24 bytes by `call qword [rax + 0x10]` (FF 50 10),
# which is the engine's handle->Set(resource, ...) call (see sub_141d1a460 / sub_141ec5540).
#
#   python -I tools/re-scan/hset.py 0x20 0x28 0x30 0x38 0x40 0x48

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
    for m in re.finditer(rb"[\x48\x49]\x8b([\x48-\x4b\x4d-\x4f])(.)", sec, re.S):
        off = m.group(2)[0]
        if off not in offsets:
            continue
        if sec.find(b"\xff\x50\x10", m.end(), m.end() + 24) < 0:
            continue
        f = func(B + va + m.start())
        if f:
            hits[f].add(off)
for f, s in sorted(hits.items()):
    if len(s) == len(offsets):
        print(hex(f))
