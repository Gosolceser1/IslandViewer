import zlib, sys, csv

targets = {}
for h in ['662db71b','0e7f5a6e','c196d333','ed6797a7','8913ddb0','85ae4f7e',
          '94757d24','7e797a2f','3304cfed','bda146c3','7d6096bb','bda146c3']:
    targets[h] = int.from_bytes(bytes.fromhex(h), 'little')

tsv = r'C:\Users\vadim\AppData\Local\Temp\opencode\annore\inventory-117\strings.tsv'
hits = {}
n = 0
with open(tsv, encoding='utf-8', errors='replace') as f:
    next(f)
    for line in f:
        n += 1
        parts = line.rstrip('\n').split('\t')
        if len(parts) < 4:
            continue
        text = parts[3]
        c = zlib.crc32(text.encode('utf-8', 'replace')) & 0xffffffff
        if c in targets.values():
            hits.setdefault(c, []).append((parts[0], text))
        # also try lowercase and uppercase
        for v in (text.lower(), text.upper(), text.strip()):
            cv = zlib.crc32(v.encode('utf-8', 'replace')) & 0xffffffff
            if cv in targets.values():
                hits.setdefault(cv, []).append((parts[0], v))

print('scanned', n)
inv = {}
for h, v in targets.items():
    inv[v] = h
for v, lst in hits.items():
    print(inv[v], hex(v), lst[:6])
