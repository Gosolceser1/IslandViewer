"""Read little-endian dwords/floats at VAs from a PE file (no Ghidra).

    python -I tools\\annore\\pe_floats.py <exe> 14550d4bc 14550d7fc ...
    python -I tools\\annore\\pe_floats.py <exe> --dword 14550da78
"""
import struct
import sys

path = sys.argv[1]
words = [a for a in sys.argv[2:] if not a.startswith("--")]
as_dword = "--dword" in sys.argv

with open(path, "rb") as f:
    data = f.read()

e = struct.unpack_from("<I", data, 0x3C)[0]
nsec = struct.unpack_from("<H", data, e + 6)[0]
opt = e + 24
base = struct.unpack_from("<Q", data, opt + 24)[0]
so = opt + 240


def off_of(va):
    rva = va - base
    for i in range(nsec):
        p = so + i * 40
        vsize, sva, rsize, raw = struct.unpack_from("<IIII", data, p + 8)
        if sva <= rva < sva + max(vsize, rsize):
            return raw + (rva - sva)
    return None


for text in words:
    va = int(text, 16)
    if va < 0x100000000:
        va += base
    o = off_of(va)
    if o is None:
        print(f"0x{va:x}  not mapped")
        continue
    raw = data[o:o + 8]
    d0, d1 = struct.unpack("<II", raw)
    f0, f1 = struct.unpack("<ff", raw)
    print(f"0x{va:x}  dword=0x{d0:08x} ({d0})  float={f0!r}   next: 0x{d1:08x} {f1!r}")
