"""Extract the assets that contain a non-empty <BezierPath> element, plus a <Points> sample."""
import os
import re
import struct

P = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\maindata\config.rda"
TARGET = 15017675          # offset of <Template>BezierPath</Template> in assets.xml
ENTRY = 560


def member_text(path, target):
    size = os.path.getsize(path)
    with open(path, "rb") as f:
        head = f.read(0x318)
        off = struct.unpack_from("<Q", head, 0x310)[0]
        while 0 <= off <= size - 32:
            f.seek(off)
            flags, count, sa, sb, nxt = struct.unpack("<IIQQQ", f.read(32))
            if count:
                table = off - count * ENTRY
                f.seek(table)
                blk = f.read(count * ENTRY)
                for i in range(count):
                    rec = blk[i * ENTRY:(i + 1) * ENTRY]
                    end = 0
                    while end + 1 < len(rec) and rec[end:end + 2] != b"\x00\x00":
                        end += 2
                    name = rec[:end].decode("utf-16-le", "replace")
                    mo, st, up = struct.unpack_from("<QQQ", rec, 0x208)
                    if name and st and mo <= target < mo + st:
                        f.seek(mo)
                        return name, f.read(st).decode("utf-8", "replace")
            if nxt <= off or nxt > size:
                break
            off = nxt
    return None, None


name, txt = member_text(P, TARGET)
print("member:", name, len(txt), "chars")

blocks = re.findall(r"<Asset>(.*?)</Asset>", txt, re.S)
nonempty = [b for b in blocks if re.search(r"<BezierPath\s*>", b)]
print(f"assets with a non-empty <BezierPath>: {len(nonempty)}")
for b in nonempty[:3]:
    tmpl = re.search(r"<Template>([^<]+)</Template>", b)
    print("\n==== template:", tmpl.group(1) if tmpl else "?")
    print(b.strip()[:1200])

pts = re.findall(r"<Points>(.*?)</Points>", txt, re.S)
print(f"\n<Points> blocks: {len(pts)}")
if pts:
    print("first <Points> sample:\n", pts[0][:600])
