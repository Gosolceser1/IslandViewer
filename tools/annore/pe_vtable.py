"""Dump the 32-bit RVA table that contains a given function's slot.

CAVEAT (measured): this will also dump a region that is NOT a vtable. For Anno 1800's
0x140076d80 the table returned was `.pdata`: (0x19a56af4 - 0x19a52000) / 12 = 1599 exactly, i.e.
RUNTIME_FUNCTION entry 1599. A 12-byte stride of {Begin, End, UnwindInfo} is `.pdata`; a 4-byte RVA
table in a data section is a relative vtable. Check the stride before believing the dump.

Usage: python tools\annore\pe_vtable.py <exe> <va> [before] [after]
"""
import struct
import sys


def sections(path):
    with open(path, "rb") as fh:
        head = fh.read(0x2000)
    e = struct.unpack_from("<I", head, 0x3C)[0]
    coff = e + 4
    n, = struct.unpack_from("<H", head, coff + 2)
    opt_size, = struct.unpack_from("<H", head, coff + 16)
    opt = coff + 20
    magic = struct.unpack_from("<H", head, opt)[0]
    base = struct.unpack_from("<Q", head, opt + 24)[0] if magic == 0x20B else struct.unpack_from("<I", head, opt + 28)[0]
    out = []
    for i in range(n):
        off = opt + opt_size + i * 40
        name = head[off:off + 8].rstrip(b"\0").decode("ascii", "replace")
        vsize, vaddr, rawsize, rawptr = struct.unpack_from("<IIII", head, off + 8)
        out.append((name, base + vaddr, rawptr, rawsize))
    return base, out


def va_of(base, secs, file_off):
    for name, sva, raw, rawsize in secs:
        if raw <= file_off < raw + rawsize:
            return name, sva + (file_off - raw)
    return None, None


def main(path, va, before=8, after=16):
    base, secs = sections(path)
    blob = open(path, "rb").read()
    rva = va - base
    off = blob.find(struct.pack("<I", rva))
    if off < 0:
        print("slot not found")
        return
    sec, slot_va = va_of(base, secs, off)
    print(f"slot for 0x{va:x} at {sec} VA 0x{slot_va:x}")
    for k in range(-before, after + 1):
        p = off + k * 4
        r, = struct.unpack_from("<I", blob, p)
        s, addr = va_of(base, secs, p)
        marker = "  <== this function" if k == 0 else ""
        print(f"  [{k:+3d}] VA 0x{addr:x}  ->  0x{base + r:x}{marker}")


if __name__ == "__main__":
    if len(sys.argv) < 3:
        raise SystemExit(__doc__)
    main(sys.argv[1], int(sys.argv[2], 0),
         int(sys.argv[3]) if len(sys.argv) > 3 else 8,
         int(sys.argv[4]) if len(sys.argv) > 4 else 16)
