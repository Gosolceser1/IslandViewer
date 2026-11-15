"""Report where an 8-byte pointer to a VA appears in a PE file (vtable slot discovery).

Usage: python tools\annore\pe_find_qword.py <exe> <va> [<va> ...]
"""
import struct
import sys


def sections(path):
    with open(path, "rb") as fh:
        data = fh.read(0x2000)
    e = struct.unpack_from("<I", data, 0x3C)[0]
    coff = e + 4
    n, = struct.unpack_from("<H", data, coff + 2)
    opt_size, = struct.unpack_from("<H", data, coff + 16)
    opt = coff + 20
    magic = struct.unpack_from("<H", data, opt)[0]
    base = struct.unpack_from("<Q", data, opt + 24)[0] if magic == 0x20B else struct.unpack_from("<I", data, opt + 28)[0]
    out = []
    for i in range(n):
        off = opt + opt_size + i * 40
        name = data[off:off + 8].rstrip(b"\0").decode("ascii", "replace")
        vsize, vaddr, rawsize, rawptr = struct.unpack_from("<IIII", data, off + 8)
        out.append((name, base + vaddr, rawptr, rawsize))
    return base, out


def find(path, vas):
    base, secs = sections(path)
    with open(path, "rb") as fh:
        blob = fh.read()
    for va in vas:
        needle = struct.pack("<Q", va)
        hits = []
        start = 0
        while True:
            i = blob.find(needle, start)
            if i < 0:
                break
            for name, sva, raw, rawsize in secs:
                if raw <= i < raw + rawsize:
                    hits.append((name, sva + (i - raw)))
                    break
            start = i + 1
        print(f"\nqword 0x{va:x}: {len(hits)} occurrence(s)")
        for name, addr in hits[:20]:
            print(f"  {name} VA 0x{addr:x}   (slot offset within a table: {'?'})")


if __name__ == "__main__":
    if len(sys.argv) < 3:
        raise SystemExit(__doc__)
    find(sys.argv[1], [int(a, 0) for a in sys.argv[2:]])
