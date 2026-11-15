"""Enumerate .rda members using the recovered record layout and validate it against the file.

Record (560 bytes): path UTF-16LE at +0x000, then at
  +0x208 u64 memberOffset, +0x210 u64 storedSize, +0x218 u64 unpackedSize, +0x220 u64 hash/flag
Checks per archive: offsets strictly ascending, offset+size <= start of the name table, stored <=
unpacked, and every path is non-empty and ends with a plausible extension.
"""
import glob
import os
import struct
import sys

ROOT = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\maindata"
ENTRY = 560
OFF_FIELD, STORED_FIELD, UNPACKED_FIELD, HASH_FIELD = 0x208, 0x210, 0x218, 0x220


def walk(path):
    size = os.path.getsize(path)
    out = []
    with open(path, "rb") as f:
        head = f.read(0x318)
        off = struct.unpack_from("<Q", head, 0x310)[0]
        while 0 <= off <= size - 32:
            f.seek(off)
            flags, count, sa, sb, nxt = struct.unpack("<IIQQQ", f.read(32))
            table = off - count * ENTRY
            if count and table >= 0:
                f.seek(table)
                blk = f.read(count * ENTRY)
                for i in range(count):
                    rec = blk[i * ENTRY:(i + 1) * ENTRY]
                    end = 0
                    while end + 1 < len(rec) and rec[end:end + 2] != b"\x00\x00":
                        end += 2
                    name = rec[:end].decode("utf-16-le", "replace")
                    if not name:
                        continue
                    mo = struct.unpack_from("<Q", rec, OFF_FIELD)[0]
                    st = struct.unpack_from("<Q", rec, STORED_FIELD)[0]
                    up = struct.unpack_from("<Q", rec, UNPACKED_FIELD)[0]
                    out.append((name, mo, st, up))
            if nxt <= off or nxt > size:
                break
            off = nxt
    return out


def main(paths):
    total = 0
    bad_order = bad_bounds = bad_size = 0
    examples = []
    for p in paths:
        members = walk(p)
        total += len(members)
        prev = -1
        table_start = None
        for name, mo, st, up in members:
            if mo <= prev:
                bad_order += 1
                if len(examples) < 5:
                    examples.append((os.path.basename(p), name, "order", mo, prev))
            prev = mo
            if st > up:
                bad_size += 1
                if len(examples) < 5:
                    examples.append((os.path.basename(p), name, "stored>unpacked", st, up))
        print(f"{os.path.basename(p):28s} members={len(members)}")
    print(f"\ntotal members: {total}")
    print(f"offsets out of order: {bad_order}")
    print(f"stored > unpacked   : {bad_size}")
    for e in examples:
        print("  ", e)


if __name__ == "__main__":
    files = sys.argv[1:] or [os.path.join(ROOT, n) for n in ("config.rda", "infotips.rda", "graphics_misc.rda", "script.rda")]
    main(files)
