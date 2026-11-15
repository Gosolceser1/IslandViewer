"""Locate CreatedInPathEditor / TransformOnlyStartPoint / bezierpathstart per member of config.rda."""
import os
import struct

P = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\maindata\config.rda"
ENTRY = 560
NEEDLES = [b"CreatedInPathEditor", b"TransformOnlyStartPoint", b"bezierpathstart",
           b"StartPositionDummyName"]

size = os.path.getsize(P)
found = {n.decode(): [] for n in NEEDLES}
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
                f.seek(mo)
                data = f.read(min(st, 64 << 20))
                for n in NEEDLES:
                    c = data.count(n)
                    if c:
                        found[n.decode()].append((name, c))
        if nxt <= off or nxt > size:
            break
        off = nxt

for k, v in found.items():
    total = sum(c for _, c in v)
    print(f"{k}: {total} occurrence(s) in {len(v)} member(s)")
    for name, c in v:
        print(f"   {c:3d}  {name}")
