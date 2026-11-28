import os, re, glob, uuid, struct, collections

SCENES = r"C:\Users\vadim\AppData\Local\Temp\opencode\scenes"
PWL = r"C:\Users\vadim\AppData\Local\Temp\opencode\pwl\all"

scene = open(os.path.join(SCENES, "notificationsscene.bin"), "rb").read()
print("scene bytes:", len(scene))

# GUIDs from the PWL JSON filenames
pwl_guids = {}
for p in glob.glob(os.path.join(PWL, "*.json")):
    m = re.search(r"_([0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12})\.json$", p)
    if m:
        name = os.path.basename(p).split("_")[0]
        pwl_guids[m.group(1)] = name
print("PWL guids:", len(pwl_guids))

def variants(g):
    u = uuid.UUID(g)
    b = u.bytes_le
    return [b, u.bytes]

found = []
for g, name in pwl_guids.items():
    for tag, raw in zip(("le", "be"), variants(g)):
        for pat in (raw, raw[::-1]):
            i = scene.find(pat)
            if i >= 0:
                found.append((i, name, g, tag))
found.sort()
print("PWL guids found in scene:", len(found))
for i, name, g, tag in found[:20]:
    print("  @0x%04x  %-28s %s (%s)" % (i, name, g, tag))

# crude GUID census: any 16-byte window that parses as a v4-ish uuid is meaningless;
# instead print the 32 possible 16-byte GUIDs aligned every 16 bytes after the header
print()
print("first 0x200 bytes as hex:")
for off in range(0, 0x200, 16):
    chunk = scene[off:off+16]
    print("  %04x  %s  %s" % (off, chunk.hex(" "), "".join(chr(c) if 32 <= c < 127 else "." for c in chunk)))
