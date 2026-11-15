"""Cross-check the shipped .rda descriptors against the bounds enforced by rda_read_descriptor.

The 117 reader (0x14830aa30) checks, per descriptor:
    entryCount  <= 0x989680   (10,000,000)
    sizeA       <= 0xFFFFFFFF
    sizeB       <= 0xFFFFFFFF
It reads 0x20 bytes into a record at byte +0x3C0 of the object, and takes the next position from
record +0x18. That fixes the field layout: flags u32, entryCount u32, sizeA u64, sizeB u64, next u64.

If the shipped data violates any of those bounds, the model is wrong somewhere.
"""
import glob
import os
import struct
import sys

ROOT = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\maindata"


def main():
    files = sorted(glob.glob(os.path.join(ROOT, "*.rda")))
    total = 0
    max_count = 0
    max_size = 0
    over_size = []
    over_count = []
    flag_hist = {}
    stride_ok = stride_bad = 0
    notes = []

    for path in files:
        size = os.path.getsize(path)
        with open(path, "rb") as fh:
            head = fh.read(0x318)
            if len(head) < 0x318:
                notes.append(f"{os.path.basename(path)}: short header")
                continue
            off = struct.unpack_from("<Q", head, 0x310)[0]
            while 0 <= off <= size - 32:
                fh.seek(off)
                rec = fh.read(32)
                if len(rec) < 32:
                    break
                flags, count, size_a, size_b, nxt = struct.unpack("<IIQQQ", rec)
                total += 1
                flag_hist[flags] = flag_hist.get(flags, 0) + 1
                max_count = max(max_count, count)
                max_size = max(max_size, size_a, size_b)
                if count > 0x989680:
                    over_count.append((os.path.basename(path), hex(off), count))
                if size_a > 0xFFFFFFFF or size_b > 0xFFFFFFFF:
                    over_size.append((os.path.basename(path), hex(off), size_a, size_b))
                if count * 560 == size_a == size_b:
                    stride_ok += 1
                else:
                    stride_bad += 1
                if nxt <= off or nxt > size:
                    notes.append(f"{os.path.basename(path)}: bad next at 0x{off:x} -> 0x{nxt:x}")
                    break
                off = nxt

    print(f"files                : {len(files)}")
    print(f"descriptors walked   : {total}")
    print(f"flags histogram      : {dict(sorted(flag_hist.items()))}")
    print(f"max entryCount       : {max_count}   (reader bound 10000000)")
    print(f"max size field       : {max_size}    (reader bound 4294967295)")
    print(f"count * 560 == sizes : {stride_ok} ok, {stride_bad} not")
    print(f"entryCount over bound: {len(over_count)}")
    for x in over_count[:5]:
        print("   ", x)
    print(f"sizes over 0xFFFFFFFF: {len(over_size)}")
    for x in over_size[:10]:
        print("   ", x)
    print(f"notes                : {len(notes)}")
    for n in notes[:5]:
        print("   ", n)


if __name__ == "__main__":
    main()
