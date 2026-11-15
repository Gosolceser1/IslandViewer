#!/usr/bin/env python3
"""Read or disassemble bytes at a virtual address in a PE, without Ghidra.

    python tools/annore/re/exe_bytes.py <exe> <va> [va ...] [--u32] [--f32] [--ascii] [--disasm N]

<va> is the runtime virtual address (image base + RVA), e.g. 0x141c72ad3.
The PE section table maps the RVA to a file offset; Capstone decodes x86-64.

Why this exists: values in this project are either shipped data, an engine default, or an
engine constant. The last two are instructions/globals in the exe. This reads them from the
installed file so the classification does not depend on a doc remembering an address.
"""
import argparse
import struct
import sys

try:
    from capstone import Cs, CS_ARCH_X86, CS_MODE_64
except ImportError:  # capstone is only needed for --disasm
    Cs = None


def load_sections(exe):
    with open(exe, "rb") as fh:
        data = fh.read()
    if data[:2] != b"MZ":
        raise SystemExit("not a PE: missing MZ")
    e_lfanew = struct.unpack_from("<I", data, 0x3C)[0]
    if data[e_lfanew : e_lfanew + 4] != b"PE\0\0":
        raise SystemExit("not a PE: missing PE signature")
    coff = e_lfanew + 4
    n_sections = struct.unpack_from("<H", data, coff + 2)[0]
    opt_size = struct.unpack_from("<H", data, coff + 16)[0]
    opt = coff + 20
    image_base = struct.unpack_from("<Q", data, opt + 24)[0]
    sections = []
    sec = opt + opt_size
    for i in range(n_sections):
        base = sec + i * 40
        name = data[base : base + 8].rstrip(b"\0").decode("ascii", "replace")
        vsize, vaddr, rawsize, rawptr = struct.unpack_from("<IIII", data, base + 8)
        sections.append((name, vaddr, vsize, rawptr, rawsize))
    return data, image_base, sections


def file_offset(va, image_base, sections):
    rva = va - image_base
    if rva < 0:
        raise SystemExit(f"0x{va:x} is below the image base 0x{image_base:x}")
    for name, vaddr, vsize, rawptr, rawsize in sections:
        span = max(vsize, rawsize)
        if vaddr <= rva < vaddr + span:
            return rawptr + (rva - vaddr), name
    raise SystemExit(f"0x{va:x} is not inside any section")


def main(argv):
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("exe")
    ap.add_argument("va", nargs="+", help="virtual address(es), e.g. 0x141c72ad3")
    ap.add_argument("--u32", action="store_true", help="read a little-endian uint32")
    ap.add_argument("--f32", action="store_true", help="read a little-endian float32")
    ap.add_argument("--ascii", action="store_true", help="read a NUL-terminated ASCII string")
    ap.add_argument("--disasm", type=int, metavar="N", help="disassemble N instructions")
    args = ap.parse_args(argv)

    data, image_base, sections = load_sections(args.exe)
    print(f"image base 0x{image_base:x}, {len(sections)} sections", file=sys.stderr)

    for text in args.va:
        va = int(text, 0)
        offset, section = file_offset(va, image_base, sections)

        if args.disasm:
            if Cs is None:
                raise SystemExit("capstone is required for --disasm (pip install capstone)")
            md = Cs(CS_ARCH_X86, CS_MODE_64)
            want = args.disasm
            print(f"== 0x{va:x} (.{section})")
            for insn in md.disasm(data[offset : offset + 16 * want], va):
                print(f"  0x{insn.address:x}  {insn.mnemonic} {insn.op_str}")
                want -= 1
                if want == 0:
                    break
        elif args.u32:
            value = struct.unpack_from("<I", data, offset)[0]
            print(f"0x{va:x}\t(.{section})\tu32\t{value}\t0x{value:08x}")
        elif args.f32:
            bits = struct.unpack_from("<I", data, offset)[0]
            print(f"0x{va:x}\t(.{section})\tf32\t{struct.unpack('<f', struct.pack('<I', bits))[0]!r}\t0x{bits:08x}")
        elif args.ascii:
            raw = data[offset : offset + 256].split(b"\0")[0]
            print(f"0x{va:x}\t(.{section})\tascii\t{raw.decode('ascii', 'replace')!r}")
        else:
            print(f"0x{va:x}\t(.{section})\t{data[offset:offset + 16].hex(' ')}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
