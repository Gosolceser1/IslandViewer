"""Find the members of config.rda whose text contains a non-empty <BezierPath> element."""
import os
import re
import struct

P = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\maindata\config.rda"
ENTRY = 560
RX = re.compile(r"<BezierPath\s*>(.{0,400}?)</BezierPath>", re.S)

size = os.path.getsize(P)
with open(P, "rb") as f:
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
                if not (name and st):
                    continue
                if not name.lower().endswith((".xml", ".cfg", ".txt", ".ini", ".json", ".a7")):
                    continue
                f.seek(mo)
                raw = f.read(min(st, 32 << 20))
                try:
                    txt = raw.decode("utf-8")
                except UnicodeDecodeError:
                    continue
                for m in RX.finditer(txt):
                    print(f"\n=== {name} ===")
                    print(m.group(0)[:600])
        if nxt <= off or nxt > size:
            break
        off = nxt
