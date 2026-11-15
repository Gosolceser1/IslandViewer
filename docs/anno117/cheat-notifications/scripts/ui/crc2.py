import json, glob, os, zlib, re

names = {}
for f in glob.glob(r'pwl\**\*.json', recursive=True):
    try:
        d = json.load(open(f, encoding='utf-8-sig'))
    except Exception as e:
        print('ERR', f, e); continue
    def walk(o):
        if isinstance(o, dict):
            if 'PropertyName' in o and 'PropertyNameCrc' in o:
                names[o['PropertyName']] = o['PropertyNameCrc']
            for v in o.values(): walk(v)
        elif isinstance(o, list):
            for v in o: walk(v)
    walk(d)

print('dictionary size', len(names))
# verify crc convention
bad = 0
for n, c in list(names.items())[:4000]:
    if zlib.crc32(n.encode()) != c:
        bad += 1
        if bad < 6: print('MISMATCH', n, c, zlib.crc32(n.encode()))
print('crc mismatches in sample:', bad)

# observed ids from notificationsscene (file byte order)
obs = ['662db71b','0e7f5a6e','c196d333','ed6797a7','8913ddb0','85ae4f7e',
       '94757d24','7e797a2f','3304cfed','bda146c3','7d6096bb']
rev = {bytes.fromhex(h)[::-1].hex(): h for h in obs}   # LE value hex -> file order
for h in obs:
    v = bytes.fromhex(h)[::-1]
    val = int.from_bytes(v, 'little')
    hit = [n for n, c in names.items() if c == val]
    print(h, '->', hex(val), hit)
