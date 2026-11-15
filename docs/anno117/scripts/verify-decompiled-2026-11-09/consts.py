import struct, sys, pefile
pe = pefile.PE(sys.argv[1], fast_load=True)
base = pe.OPTIONAL_HEADER.ImageBase
for a in sys.argv[2:]:
    va = int(a, 16)
    b = pe.get_data(va - base, 8)
    print(f"{va:#x}: u32={struct.unpack('<I', b[:4])[0]:#010x} f32={struct.unpack('<f', b[:4])[0]!r} f64={struct.unpack('<d', b)[0]!r}")
def fnv1a(s, lower=False):
    h = 0x811c9dc5
    for c in (s.lower() if lower else s).encode():
        h = ((h ^ c) * 0x01000193) & 0xffffffff
    return h
def fnv1(s, lower=False):
    h = 0x811c9dc5
    for c in (s.lower() if lower else s).encode():
        h = (h * 0x01000193) & 0xffffffff
        h ^= c
    return h
want = {"TangentScale": 0x126529b8, "SegmentMinimum": 0x176a370a, "SegmentThreshold": 0x9a4cd221,
        "Minimum": 0x1a238a97, "Maximum": 0xe2955e21, "Closed": 0x3201cae5, "BezierCurve": 0xbe3851b9,
        "PathColor": 0xaa5c7b59}
for k, v in want.items():
    r = {n: f(k, lo) for n, f in (("fnv1a", fnv1a), ("fnv1", fnv1)) for lo in (False, True) for n in [n + ("_lower" if lo else "")]}
    print(k, f"{v:#x}", [n for n, x in r.items() if x == v] or "no FNV match")
