import re, zlib, sys

exe = r'C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\Bin\Win64\Anno117.exe'
targets = {}
raw = ['662db71b', '0e7f5a6e', 'c196d333', '8913ddb0', '85ae4f7e', '94757d24',
       '7e797a2f', '3304cfed', 'bda146c3', '7d6096bb']
for h in raw:
    targets[int.from_bytes(bytes.fromhex(h), 'little')] = h
inv = {v: k for k, v in targets.items()}

print('reading', exe, flush=True)
d = open(exe, 'rb').read()
print('size', len(d), flush=True)

# ascii strings
hits = {}
pat = re.compile(rb'[\x20-\x7e]{4,64}')
n = 0
for m in pat.finditer(d):
    n += 1
    s = m.group()
    c = zlib.crc32(s) & 0xffffffff
    if c in targets:
        hits.setdefault(c, []).append((m.start(), s.decode()))
print('ascii strings scanned', n, 'hits', len(hits), flush=True)

for c, lst in hits.items():
    print(targets[c], hex(m.start() if False else 0), lst[:5])

# utf16
pat16 = re.compile(rb'(?:[\x20-\x7e]\x00){4,64}')
m2 = 0
for m in pat16.finditer(d):
    m2 += 1
    s = m.group().decode('utf-16-le')
    c = zlib.crc32(s.encode()) & 0xffffffff
    if c in targets:
        hits.setdefault(c, []).append((m.start(), 'U16:' + s))
print('utf16 strings scanned', m2, 'hits', len(hits), flush=True)

for c in targets:
    print(targets[c], hex(c), hits.get(c, []))
