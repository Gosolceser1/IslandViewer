"""Find every RIP-relative reference to a VA inside a PE file, from the bytes on disk.

No MCP, no GUI, no xref database: parse the PE section table, walk the executable sections, decode
`REX 8D /r disp32` (lea) and `REX 8B /r disp32` (mov) forms, and compare the computed target against
the addresses of interest. Prints the VA of every instruction whose operand points at a target.

Usage:  python tools\annore\pe_refs.py <exe> <target-va> [<target-va> ...]
"""
import re
import struct
import sys

IMAGE_BASE_DEFAULT_MASK = 0xFFFFFFFFFFFFF000


def sections(path):
    with open(path, "rb") as fh:
        data = fh.read(0x2000)
    e_lfanew = struct.unpack_from("<I", data, 0x3C)[0]
    assert data[e_lfanew:e_lfanew + 4] == b"PE\0\0", "not a PE"
    coff = e_lfanew + 4
    num_sections, = struct.unpack_from("<H", data, coff + 2)
    opt_size, = struct.unpack_from("<H", data, coff + 16)
    opt = coff + 20
    magic = struct.unpack_from("<H", data, opt)[0]
    image_base = struct.unpack_from("<Q", data, opt + 24)[0] if magic == 0x20B else struct.unpack_from("<I", data, opt + 28)[0]
    sect = opt + opt_size
    out = []
    for i in range(num_sections):
        off = sect + i * 40
        name = data[off:off + 8].rstrip(b"\0").decode("ascii", "replace")
        vsize, vaddr, rawsize, rawptr = struct.unpack_from("<IIII", data, off + 8)
        chars, = struct.unpack_from("<I", data, off + 36)
        out.append({"name": name, "va": vaddr, "vsize": vsize, "raw": rawptr,
                    "rawsize": rawsize, "exec": bool(chars & 0x20000000)})
    return image_base, out


def scan(path, targets):
    image_base, secs = sections(path)
    print(f"image base 0x{image_base:x}, sections {len(secs)}")
    hits = {t: [] for t in targets}
    for s in secs:
        if not s["exec"] or s["rawsize"] == 0:
            continue
        base_va = image_base + s["va"]
        with open(path, "rb") as fh:
            fh.seek(s["raw"])
            buf = fh.read(s["rawsize"])
        for m in re.finditer(rb"[\x40-\x4f][\x8d\x8b]", buf):
            i = m.start()
            rex = buf[i]
            op = buf[i + 1]
            if i + 6 >= len(buf):
                continue
            modrm = buf[i + 2]
            if (modrm & 0xC7) != 0x05:          # mod=00, r/m=101 -> RIP-relative
                continue
            disp, = struct.unpack_from("<i", buf, i + 3)
            instr_va = base_va + i
            target = instr_va + 7 + disp
            if target in hits:
                hits[target].append((instr_va, "lea" if op == 0x8D else "mov"))
    for t, v in hits.items():
        print(f"\ntarget 0x{t:x}: {len(v)} reference(s)")
        for va, kind in sorted(v)[:40]:
            print(f"  {kind} at 0x{va:x}")


if __name__ == "__main__":
    if len(sys.argv) < 3:
        raise SystemExit(__doc__)
    scan(sys.argv[1], [int(a, 0) for a in sys.argv[2:]])
