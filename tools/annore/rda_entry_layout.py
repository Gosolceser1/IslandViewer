"""Recover the 560-byte member record layout from a shipped archive, using printable paths as anchors.

A descriptor says: entryCount entries of 560 bytes follow (size == count * 560, verified on 24,023
descriptors). This dumps the first entries of one descriptor with their ASCII strings and the offset
of each string inside the record, so the path field position can be read off the data.
"""
import struct
import sys

PATH = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\maindata\config.rda"
ENTRY = 560


def strings(buf, min_len=4):
    out = []
    cur = b""
    start = 0
    for i, b in enumerate(buf):
        if 32 <= b < 127:
            if not cur:
                start = i
            cur += bytes([b])
        else:
            if len(cur) >= min_len:
                out.append((start, cur.decode("ascii")))
            cur = b""
    if len(cur) >= min_len:
        out.append((start, cur.decode("ascii")))
    return out


def main():
    with open(PATH, "rb") as fh:
        head = fh.read(0x318)
        off = struct.unpack_from("<Q", head, 0x310)[0]
        fh.seek(off)
        flags, count, size_a, size_b, nxt = struct.unpack("<IIQQQ", fh.read(32))
        print(f"descriptor @0x{off:x}: flags={flags} count={count} sizeA={size_a} sizeB={size_b} next=0x{nxt:x}")
        fh.seek(off + 32)
        data = fh.read(min(count, 4) * ENTRY)
    for n in range(min(count, 4)):
        rec = data[n * ENTRY:(n + 1) * ENTRY]
        print(f"\n--- entry {n} (first 96 bytes) ---")
        print(rec[:96].hex(" "))
        qs = struct.unpack_from("<QQQQ", rec, 0)
        print("qwords:", [hex(q) for q in qs])
        ss = strings(rec, 4)
        print("strings (offset, text):")
        for off_s, text in ss[:6]:
            print(f"   +0x{off_s:03x}  {text[:80]}")


if __name__ == "__main__":
    main()
