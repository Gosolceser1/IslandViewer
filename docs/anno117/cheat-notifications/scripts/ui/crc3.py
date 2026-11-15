import json, glob, zlib

names = {}
props = {}
for f in glob.glob(r'pwl\**\*.json', recursive=True):
    try:
        d = json.load(open(f, encoding='utf-8-sig'))
    except Exception:
        continue
    def walk(o):
        if isinstance(o, dict):
            if 'PropertyName' in o and isinstance(o['PropertyName'], str):
                props[o['PropertyName']] = zlib.crc32(o['PropertyName'].encode()) & 0xffffffff
            if 'Name' in o and isinstance(o['Name'], str):
                names[o['Name']] = zlib.crc32(o['Name'].encode()) & 0xffffffff
            for v in o.values():
                walk(v)
        elif isinstance(o, list):
            for v in o:
                walk(v)
    walk(d)

print('property names', len(props), 'all Name fields', len(names))

obs = ['662db71b', '0e7f5a6e', 'c196d333', '8913ddb0', '85ae4f7e', '94757d24',
       '7e797a2f', '3304cfed', 'bda146c3', '7d6096bb']
rev = {v: k for k, v in props.items()}
revn = {v: k for k, v in names.items()}
for h in obs:
    val = int.from_bytes(bytes.fromhex(h), 'little')
    print('%s  %08x  prop=%s  name=%s' % (h, val, rev.get(val), revn.get(val)))

print()
print('--- all 232 property names with crc (for reference) ---')
for n, c in sorted(props.items()):
    print('%-40s %08x' % (n, c))
