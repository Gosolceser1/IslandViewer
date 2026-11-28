import os, re, glob, struct, uuid, collections

PWL = r"C:\Users\vadim\AppData\Local\Temp\opencode\pwl\all"
S = r"C:\Users\vadim\AppData\Local\Temp\opencode\scenes"
scene = open(os.path.join(S, "notificationsscene.bin"), "rb").read()

guids = {}
for p in glob.glob(os.path.join(PWL, "*.json")):
    m = re.search(r"_([0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12})\.json$", p)
    if m:
        name = os.path.basename(p).split("_")[0]
        guids[name] = uuid.UUID(m.group(1))

print("PWL assets:", len(guids))

def probe(label, fn):
    hits = []
    for name, u in guids.items():
        pat = fn(u)
        i = scene.find(pat)
        if i >= 0:
            hits.append((i, name, pat.hex(" ")))
    hits.sort()
    print("%-22s hits %d %s" % (label, len(hits), hits[:5]))

probe("bytes_le[0:4]", lambda u: u.bytes_le[0:4])
probe("bytes_le[4:8]", lambda u: u.bytes_le[4:8])
probe("bytes_le[0:8]", lambda u: u.bytes_le[0:8])
probe("bytes_le[8:12]", lambda u: u.bytes_le[8:12])
probe("bytes [0:4]", lambda u: u.bytes[0:4])

# invert: list the repeated 6-byte patterns in the scene and their counts
cnt = collections.Counter()
for i in range(len(scene) - 6):
    cnt[scene[i:i+6]] += 1
rep = [(c, p.hex(" ")) for p, c in cnt.items() if c >= 3]
rep.sort(reverse=True)
print()
print("6-byte sequences occurring 3+ times:", len(rep))
for c, p in rep[:12]:
    print("   %2d x  %s" % (c, p))
