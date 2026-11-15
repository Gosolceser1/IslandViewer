import os, json, glob, struct, collections

PWL = r"C:\Users\vadim\AppData\Local\Temp\opencode\pwl\all"
S = r"C:\Users\vadim\AppData\Local\Temp\opencode\scenes"

pairs = []
for p in glob.glob(os.path.join(PWL, "*.json")):
    d = json.load(open(p, encoding="utf-8"))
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
crc = {c: n for n, c in pairs}
print("known property CRCs:", len(crc))

scene = open(os.path.join(S, "notificationsscene.bin"), "rb").read()
# collect all 4-byte windows and see which are known CRCs
hits = collections.defaultdict(list)
for i in range(len(scene) - 4):
    v = struct.unpack_from("<I", scene, i)[0]
    if v in crc:
        hits[v].append(i)
print("scene 4-byte windows matching a known property CRC:", len(hits))
for v, offs in list(hits.items())[:20]:
    print("   %-26s crc 0x%08X at %s" % (crc[v], v, [hex(o) for o in offs[:4]]))

# also: the repeated 6-byte values seen in the stream
cands = [bytes.fromhex("cf ed 09 7f"), bytes.fromhex("bd a1 46 c3"),
         bytes.fromhex("0e 7f 5a 6e"), bytes.fromhex("66 2d b7 1b"),
         bytes.fromhex("89 13 dd b0"), bytes.fromhex("85 ae 4f 7e"),
         bytes.fromhex("33 04 cf ed"), bytes.fromhex("c1 96 d3 33"), bytes.fromhex("ed 67 97 a7")]
print()
for c in cands:
    v = struct.unpack("<I", c)[0]
    name = crc.get(v, "-")
    print("   %s -> 0x%08X  %s" % (c.hex(" "), v, name))
