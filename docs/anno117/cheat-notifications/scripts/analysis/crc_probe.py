import os, json, glob, zlib, struct

PWL = r"C:\Users\vadim\AppData\Local\Temp\opencode\pwl\all"

pairs = []
for p in glob.glob(os.path.join(PWL, "*.json")):
    try:
        d = json.load(open(p, encoding="utf-8"))
    except Exception:
        continue
    def walk(o):
        if isinstance(o, dict):
            if "PropertyName" in o and "PropertyNameCrc" in o:
                pairs.append((o["PropertyName"], o["PropertyNameCrc"]))
            for v in o.values():
                walk(v)
        elif isinstance(o, list):
            for v in o:
                walk(v)
    walk(d)

print("known (name, crc) pairs:", len(pairs))
for n, c in pairs[:8]:
    print("   %-32s %d (0x%08X)" % (n, c, c))


def fnv1a32(s):
    h = 0x811C9DC5
    for b in s.encode():
        h = ((h ^ b) * 0x01000193) & 0xFFFFFFFF
    return h


def djb2(s):
    h = 5381
    for b in s.encode():
        h = ((h * 33) + b) & 0xFFFFFFFF
    return h


def fnv1_32(s):
    h = 0x811C9DC5
    for b in s.encode():
        h = ((h * 0x01000193) & 0xFFFFFFFF) ^ b
    return h


algos = {
    "crc32": lambda s: zlib.crc32(s.encode()) & 0xFFFFFFFF,
    "crc32_upper": lambda s: zlib.crc32(s.upper().encode()) & 0xFFFFFFFF,
    "fnv1a": fnv1a32,
    "fnv1": fnv1_32,
    "djb2": djb2,
}
print()
for name, fn in algos.items():
    ok = sum(1 for n, c in pairs if fn(n) == c)
    print("%-12s matches %d / %d" % (name, ok, len(pairs)))
    if ok:
        for n, c in pairs[:3]:
            print("    %-30s calc 0x%08X vs file 0x%08X" % (n, fn(n), c))
