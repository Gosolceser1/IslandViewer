import zlib, json, glob, re

raw = ['662db71b', '0e7f5a6e', 'c196d333', '8913ddb0', '85ae4f7e', '94757d24',
       '7e797a2f', '3304cfed', 'bda146c3', '7d6096bb', 'a79767ed'.replace('a79767ed', 'ed6797a7')]
targets = {}
for h in raw:
    targets[int.from_bytes(bytes.fromhex(h), 'little')] = h
inv = {v: k for k, v in targets.items()}

hits = {}

def test(s, tag):
    for enc in (s, s.lower(), s.upper()):
        c = zlib.crc32(enc.encode('utf-8', 'replace')) & 0xffffffff
        if c in targets:
            hits.setdefault(c, []).append((tag, s))


# 1. all archive paths
n = 0
with open(r'C:\Users\vadim\AppData\Local\Temp\opencode\allpaths.txt', encoding='utf-8', errors='replace') as f:
    for line in f:
        parts = line.rstrip('\n').split(' | ')
        if len(parts) < 2:
            continue
        p = parts[1]
        n += 1
        test(p, 'path')
        base = p.rsplit('/', 1)[-1]
        test(base, 'leaf')
        if base.endswith('.dds'):
            test(base[:-4], 'leafnostem')
print('paths tested', n)

# 2. guids + names from pwl json
m = 0
for fp in glob.glob(r'pwl\**\*.json', recursive=True):
    try:
        d = json.load(open(fp, encoding='utf-8-sig'))
    except Exception:
        continue
    def walk(o):
        global m
        if isinstance(o, dict):
            for k, v in o.items():
                if isinstance(v, str) and len(v) < 200:
                    m += 1
                    test(v, 'json')
                    test(v.replace('-', ''), 'json-nodash')
                walk(v)
        elif isinstance(o, list):
            for v in o:
                walk(v)
    walk(d)
print('json strings tested', m)

for c, v in targets.items():
    print(v, hits.get(c, [])[:6])
