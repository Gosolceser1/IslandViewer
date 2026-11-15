"""Full-population member enumeration + validation for Anno 117 .rda.

Layout under test (recovered from config.rda): record 560 bytes, path UTF-16LE at +0x000,
memberOffset u64 at +0x208, storedSize at +0x210, unpackedSize at +0x218, hash/flags at +0x220.
Each descriptor precedes... no: the name table sits immediately BEFORE its 32-byte descriptor
(table = descriptorOffset - count*560).

Checks: offsets ascending per archive, member fits before the table start, stored <= unpacked,
path non-empty, extension histogram.
"""
import glob
import os
import struct
from collections import Counter

ROOT = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\maindata"
ENTRY = 560


def main():
    files = sorted(glob.glob(os.path.join(ROOT, "*.rda")))
    total_desc = total_members = 0
    bad_order = bad_bounds = bad_size = empty_path = 0
    ext = Counter()
    per_archive = []

    for path in files:
        size = os.path.getsize(path)
        members = 0
        descs = 0
        prev = -1
        with open(path, "rb") as f:
            head = f.read(0x318)
            off = struct.unpack_from("<Q", head, 0x310)[0]
            while 0 <= off <= size - 32:
                f.seek(off)
                flags, count, sa, sb, nxt = struct.unpack("<IIQQQ", f.read(32))
                descs += 1
                if count:
                    table = off - count * ENTRY
                    if table < 0:
                        bad_bounds += count
                    else:
                        f.seek(table)
                        blk = f.read(count * ENTRY)
                        for i in range(count):
                            rec = blk[i * ENTRY:(i + 1) * ENTRY]
                            end = 0
                            while end + 1 < len(rec) and rec[end:end + 2] != b"\x00\x00":
                                end += 2
                            name = rec[:end].decode("utf-16-le", "replace")
                            if not name:
                                empty_path += 1
                            else:
                                ext[os.path.splitext(name)[1].lower()] += 1
                            mo = struct.unpack_from("<Q", rec, 0x208)[0]
                            st = struct.unpack_from("<Q", rec, 0x210)[0]
                            up = struct.unpack_from("<Q", rec, 0x218)[0]
                            members += 1
                            if mo <= prev:
                                bad_order += 1
                            prev = mo
                            if st > up:
                                bad_size += 1
                            if mo + st > table:
                                bad_bounds += 1
                if nxt <= off or nxt > size:
                    break
                off = nxt
        total_desc += descs
        total_members += members
        per_archive.append((os.path.basename(path), descs, members))

    print(f"archives            : {len(files)}")
    print(f"descriptors         : {total_desc}")
    print(f"members             : {total_members}")
    print(f"offsets out of order: {bad_order}")
    print(f"stored > unpacked   : {bad_size}")
    print(f"member past table   : {bad_bounds}")
    print(f"empty paths         : {empty_path}")
    print("top extensions      :", ext.most_common(8))
    big = sorted(per_archive, key=lambda r: -r[2])[:5]
    print("largest archives    :", big)


if __name__ == "__main__":
    main()
