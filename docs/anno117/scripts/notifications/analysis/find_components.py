import os, json, glob, zlib, struct

PWL = r"C:\Users\vadim\AppData\Local\Temp\opencode\pwl\all"
S = r"C:\Users\vadim\AppData\Local\Temp\opencode\scenes"

names = {}
for p in glob.glob(os.path.join(PWL, "*.json")):
    try:
        d = json.load(open(p, encoding="utf-8"))
    except Exception:
        continue
    obj = d.get("PhoenixAssetData", {}).get("Object", {})
    n = obj.get("Name")
    if n:
        names[n] = os.path.basename(p)

print("PWL object names:", len(names))
crc = {n: zlib.crc32(n.encode()) & 0xFFFFFFFF for n in names}

for scene in ("notificationsscene", "textpopupscene", "daynightscene"):
    d = open(os.path.join(S, scene + ".bin"), "rb").read()
    hits = []
    for n, c in crc.items():
        i = d.find(struct.pack("<I", c))
        if i >= 0:
            hits.append((i, n, c))
    hits.sort()
    print()
    print("== %s (%d bytes): %d component names found" % (scene, len(d), len(hits)))
    for i, n, c in hits:
        print("   @0x%04x  %-28s crc 0x%08X  next bytes: %s" %
              (i, n, c, d[i+4:i+12].hex(" ")))
