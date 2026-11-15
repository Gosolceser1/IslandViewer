import struct, math, zlib, json, glob, sys

# property-name CRC vocabulary from the shipped PWL assets
vocab = {}
for f in glob.glob(r'pwl\**\*.json', recursive=True):
    try:
        d = json.load(open(f, encoding='utf-8-sig'))
    except Exception:
        continue
    def walk(o):
        if isinstance(o, dict):
            for k, v in o.items():
                if isinstance(v, str) and 0 < len(v) < 120 and ' ' not in v:
                    vocab[zlib.crc32(v.encode()) & 0xffffffff] = v
                walk(v)
        elif isinstance(o, list):
            for v in o:
                walk(v)
    walk(d)
# plus the names proven by direct CRC equality
for nm in ('Color', 'ColorType'):
    vocab[zlib.crc32(nm.encode()) & 0xffffffff] = nm


def dump(path):
    d = open(path, 'rb').read()
    print('=' * 78)
    print(path, len(d), 'bytes; magic', d[:5])
    print('--- printable strings (offset, len byte 2 before, type byte) ---')
    for m in range(len(d) - 3):
        n = d[m]
        if 4 <= n <= 80 and m + 2 + n <= len(d):
            s = d[m + 2:m + 2 + n]
            if all(0x20 <= c < 0x7f for c in s) and d[m + 1] == 1:
                pad = d[m - 1] if m else 0
                print('   off 0x%04x  lenbyte=0x%02x type=0x%02x  len=%d  %r' % (m, n, d[m + 1], n, s.decode()))
    print('--- u32 LE values that are CRC32 of a known schema name (records "02 00 <crc>") ---')
    for m in range(len(d) - 6):
        if d[m] == 2 and d[m + 1] == 0:
            v = struct.unpack_from('<I', d, m + 2)[0]
            if v in vocab:
                print('   off 0x%04x  %08x = %-24s next 8 bytes %s'
                      % (m, v, vocab[v], ' '.join('%02x' % c for c in d[m + 6:m + 14])))
    print('--- floats (4-byte aligned to the value start, |v|<=1e5, "round" decimals) ---')
    prev = None
    for m in range(len(d) - 3):
        v = struct.unpack_from('<f', d, m)[0]
        if not math.isfinite(v) or abs(v) > 1e5 or abs(v) < 1e-4:
            continue
        r = round(v, 4)
        if abs(v - r) > 1e-6:
            continue
        if prev is not None and m < prev[0] + 4:
            continue
        prev = (m, r)
        print('   off 0x%04x  %g   bytes %s' % (m, r, ' '.join('%02x' % c for c in d[m:m + 4])))


for p in ('notificationsscene.bin', 'ls_characternotificationscene.bin'):
    dump(p)
