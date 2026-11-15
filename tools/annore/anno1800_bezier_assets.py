"""Extract the BezierPath template block from an Anno 1800 data pack."""
import glob
import os
import re
import struct

ROOT = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\maindata"
ENTRY = 560
NEEDLE = b"<Template>BezierPath</Template>"


def find_member(path, needle):
    size = os.path.getsize(path)
    with open(path, "rb") as f:
        data = f.read()
    pos = data.find(needle)
    if pos < 0:
        return None, None
    # walk members to find the one containing pos
    off = struct.unpack_from("<Q", data, 0x310)[0]
    while 0 <= off <= size - 32:
        flags, count, sa, sb, nxt = struct.unpack_from("<IIQQQ", data, off)
        if count:
            table = off - count * ENTRY
            for i in range(count):
                rec = data[table + i * ENTRY: table + (i + 1) * ENTRY]
                end = 0
                while end + 1 < len(rec) and rec[end:end + 2] != b"\x00\x00":
                    end += 2
                name = rec[:end].decode("utf-16-le", "replace")
                mo, st, up = struct.unpack_from("<QQQ", rec, 0x208)
                if name and st and mo <= pos < mo + st:
                    return name, data[mo:mo + st].decode("utf-8", "replace")
        if nxt <= off or nxt > size:
            break
        off = nxt
    return None, None


for pack in ("data26.rda", "data33.rda"):
    path = os.path.join(ROOT, pack)
    if not os.path.exists(path):
        continue
    name, txt = find_member(path, NEEDLE)
    if not txt:
        print(pack, "no container member found")
        continue
    blocks = re.findall(r"<Asset>(.*?)</Asset>", txt, re.S)
    defs = [b for b in blocks if "<Template>BezierPath</Template>" in b]
    uses = [b for b in blocks if re.search(r"<BezierPath\s*/>", b)]
    print(f"=== {pack} member {name}: {len(blocks)} assets, {len(defs)} template def, {len(uses)} users")
    if defs:
        print(defs[0].strip()[:700])
    if uses:
        tmpl = re.search(r"<Template>([^<]+)</Template>", uses[0])
        print("first user template:", tmpl.group(1) if tmpl else "?")
