"""Parse .a7m island bundles properly.

Established here:
  descriptor flags bit 0 (value 1) -> the 560-byte name table is zlib-compressed and stored
  immediately BEFORE the descriptor; sizeA = compressed length, sizeB = count * 560.
  member record: path at +0x000, offset +0x208, stored +0x210, unpacked +0x218, mtime +0x220.
  when stored != unpacked the member data is zlib-compressed.

The outer archives have flags 0/8 and stored == unpacked everywhere, so this path only appears
inside .a7m bundles.
"""
import glob
import os
import struct
import zlib

ROOT = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\maindata"
ENTRY = 560


def outer_members(path):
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


def parse_nested(blob, base, length):
    """Return [(name, offset, stored, unpacked)] for a container embedded at `base`."""
    magic = blob[base:base + 19]
    if magic.rstrip(b"\x00") != b"Resource File V2.2":
        raise ValueError("no magic")
    off = struct.unpack_from("<Q", blob, base + 0x310)[0]
    out = []
    while 0 <= off <= length - 32:
        flags, count, sa, sb, nxt = struct.unpack_from("<IIQQQ", blob, base + off)
        raw = b""
        if count:
            if flags & 1:
                raw = zlib.decompress(blob[base + off - sa: base + off])
                if len(raw) != sb:
                    raise ValueError(f"dir size {len(raw)} != sizeB {sb}")
            else:
                raw = blob[base + off - count * ENTRY: base + off]
            for i in range(count):
                rec = raw[i * ENTRY:(i + 1) * ENTRY]
                end = 0
                while end + 1 < len(rec) and rec[end:end + 2] != b"\x00\x00":
                    end += 2
                name = rec[:end].decode("utf-16-le", "replace")
                mo, st, up = struct.unpack_from("<QQQ", rec, 0x208)
                if name:
                    out.append((name, mo, st, up))
        if nxt <= off or nxt > length:
            break
        off = nxt
    return out


def main():
    bundles = []
    for arch in sorted(glob.glob(os.path.join(ROOT, "*.rda"))):
        for name, mo, st, up in outer_members(arch):
            if name.lower().endswith(".a7m"):
                bundles.append((arch, name, mo, st))
    print(f"bundles: {len(bundles)}")

    parsed = failed = 0
    name_sets = {}
    checked_data = 0
    for arch, name, mo, st in bundles:
        with open(arch, "rb") as f:
            f.seek(mo)
            blob = f.read(st)
        try:
            inner = parse_nested(blob, 0, st)
            parsed += 1
            key = tuple(sorted(n for n, *_ in inner))
            name_sets[key] = name_sets.get(key, 0) + 1
            if checked_data < 12 and inner:
                n, off, s, u = inner[0]
                if s != u:
                    raw = zlib.decompress(blob[off:off + s])
                    checked_data += 1
                    if len(raw) != u:
                        print("  SIZE MISMATCH", os.path.basename(arch), n, len(raw), u)
        except Exception as exc:
            failed += 1
            if failed <= 3:
                print(f"  parse failed {os.path.basename(arch)} {name[-40:]}: {str(exc)[:70]}")

    print(f"parsed cleanly : {parsed}/{len(bundles)}")
    print(f"failed         : {failed}")
    print("distinct member-name sets:")
    for k, v in sorted(name_sets.items(), key=lambda kv: -kv[1])[:6]:
        print(f"   {v:4d} bundles  {list(k)}")
    print(f"member payloads decompressed and size-checked: {checked_data}")


if __name__ == "__main__":
    main()
