"""Member enumeration with descriptor flags carried through.

Hypothesis: descriptors with flags == 8 are tombstones (count == 1, zeroed fields). If so,
members_in_flags8 == members_total - members_in_flags0, and the ordering violations all sit in the
flags==8 set because their offset field is zero.
"""
import glob
import os
import struct

ROOT = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\maindata"
ENTRY = 560


def main():
    files = sorted(glob.glob(os.path.join(ROOT, "*.rda")))
    by_flag = {}
    order_bad = {}
    zero_field = {}
    for path in files:
        size = os.path.getsize(path)
        prev = {}
        with open(path, "rb") as f:
            head = f.read(0x318)
            off = struct.unpack_from("<Q", head, 0x310)[0]
            while 0 <= off <= size - 32:
                f.seek(off)
                flags, count, sa, sb, nxt = struct.unpack("<IIQQQ", f.read(32))
                by_flag[flags] = by_flag.get(flags, 0) + count
                if count:
                    table = off - count * ENTRY
                    f.seek(table)
                    blk = f.read(count * ENTRY)
                    for i in range(count):
                        rec = blk[i * ENTRY:(i + 1) * ENTRY]
                        mo = struct.unpack_from("<Q", rec, 0x208)[0]
                        st = struct.unpack_from("<Q", rec, 0x210)[0]
                        up = struct.unpack_from("<Q", rec, 0x218)[0]
                        if mo == 0 and st == 0 and up == 0:
                            zero_field[flags] = zero_field.get(flags, 0) + 1
                        p = prev.get(flags, -1)
                        if mo <= p and mo != 0:
                            order_bad[flags] = order_bad.get(flags, 0) + 1
                        prev[flags] = mo
                if nxt <= off or nxt > size:
                    break
                off = nxt

    print("members per descriptor flag:", by_flag)
    print("records with all-zero offset/sizes:", zero_field)
    print("ordering violations per flag :", order_bad)
    total = sum(by_flag.values())
    print("total members:", total)
    for k, v in by_flag.items():
        print(f"  flags={k}: {v}")
    print("466328 + tombstones =", 466328 + by_flag.get(8, 0))


if __name__ == "__main__":
    main()
