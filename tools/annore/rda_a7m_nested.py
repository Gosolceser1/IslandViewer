"""Parse .a7m island bundles in place: they are RDA members whose contents are themselves an RDA.

Because stored == unpacked on every 117 record, a member is a straight byte range, so the nested
header and descriptor chain can be read at memberOffset without extracting anything.
"""
import glob
import os
import struct

ROOT = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\maindata"
ENTRY = 560


def members(path):
    """Yield (name, offset, stored, unpacked) for every member with data."""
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
                    if name and st:
                        yield name, mo, st, up
            if nxt <= off or nxt > size:
                break
            off = nxt


def nested(path, base, length):
    """Parse an embedded RDA at absolute offset `base` with total size `length`."""
    with open(path, "rb") as f:
        f.seek(base)
        head = f.read(0x318)
        magic = head[:19]
        if magic[:19].rstrip(b"\x00") != b"Resource File V2.2":
            return None
        off = struct.unpack_from("<Q", head, 0x310)[0]
        out = []
        while 0 <= off <= length - 32:
            f.seek(base + off)
            flags, count, sa, sb, nxt = struct.unpack("<IIQQQ", f.read(32))
            if count:
                table = off - count * ENTRY
                f.seek(base + table)
                blk = f.read(count * ENTRY)
                for i in range(count):
                    rec = blk[i * ENTRY:(i + 1) * ENTRY]
                    end = 0
                    while end + 1 < len(rec) and rec[end:end + 2] != b"\x00\x00":
                        end += 2
                    name = rec[:end].decode("utf-16-le", "replace")
                    mo, st, up = struct.unpack_from("<QQQ", rec, 0x208)
                    if name and st:
                        out.append((name, st))
            if nxt <= off or nxt > length:
                break
            off = nxt
        return out


def main():
    found = []
    for arch in sorted(glob.glob(os.path.join(ROOT, "*.rda"))):
        for name, mo, st, up in members(arch):
            if name.lower().endswith(".a7m"):
                found.append((arch, name, mo, st))
    print(f".a7m members found: {len(found)}")
    for arch, name, mo, st in found[:6]:
        inner = nested(arch, mo, st)
        if inner is None:
            print(f"  {os.path.basename(arch)}: {name[-50:]} -> NOT an RDA")
            continue
        print(f"  {os.path.basename(arch)}: {name[-52:]}  size={st}  inner members={len(inner)}")
        for n, s in inner[:4]:
            print(f"      {n[-60:]:60s} {s}")


if __name__ == "__main__":
    main()
