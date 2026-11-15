"""PE exception-directory (.pdata) lookup and UNWIND_INFO decode - no Ghidra, no project lock.

    python -I tools\\annore\\pe_unwind.py <exe|dll> <rva|va> [<rva|va> ...]
    python -I tools\\annore\\pe_unwind.py <exe|dll> --list <rva-lo> <rva-hi>

For each address it prints the RUNTIME_FUNCTION that covers it

    { BeginAddress, EndAddress, UnwindInfoAddress }

and decodes the first byte of UNWIND_INFO (version = bits 0..2, flags = bits 3..7).  Flags bit 2
(0x4) = UNW_FLAG_EHANDLER means the function has a C++/SEH exception handler, and the dword after
the unwind codes is the handler RVA.  That is how an *exception rollback* path is told apart from a
normal cleanup path without trusting the decompiler.

Addresses above 0x100000000 are treated as VA (image base subtracted); smaller ones as RVA.
"""
import struct
import sys


class Pe:
    def __init__(self, path):
        self.path = path
        with open(path, "rb") as f:
            self.data = f.read()
        d = self.data
        e_lfanew = struct.unpack_from("<I", d, 0x3C)[0]
        assert d[e_lfanew:e_lfanew + 4] == b"PE\0\0", "not a PE"
        coff = e_lfanew + 4
        num_sections = struct.unpack_from("<H", d, coff + 2)[0]
        opt_size = struct.unpack_from("<H", d, coff + 16)[0]
        opt = coff + 20
        magic = struct.unpack_from("<H", d, opt)[0]
        assert magic == 0x20B, f"not PE32+ (magic {magic:#x})"
        self.base = struct.unpack_from("<Q", d, opt + 24)[0]
        self.size_of_image = struct.unpack_from("<I", d, opt + 56)[0]
        self.dir_va = opt + 112
        self.sections = []
        sec = opt + opt_size
        for i in range(num_sections):
            off = sec + i * 40
            name = d[off:off + 8].rstrip(b"\0").decode("latin-1")
            vsize, va, rawsize, rawptr = struct.unpack_from("<IIII", d, off + 8)
            chars = struct.unpack_from("<I", d, off + 36)[0]
            self.sections.append((name, va, vsize, rawptr, rawsize, chars))

    def rva_of(self, value):
        return value - self.base if value > 0x100000000 else value

    def va_of(self, rva):
        return rva + self.base

    def read_rva(self, rva, n):
        for name, va, vsize, rawptr, rawsize, _chars in self.sections:
            if va <= rva < va + max(vsize, rawsize):
                off = rawptr + (rva - va)
                return self.data[off:off + n], name
        return b"", "?"

    def exc_dir(self):
        rva, size = struct.unpack_from("<II", self.data, self.dir_va + 3 * 8)
        return rva, size

    def runtime_functions(self):
        rva, size = self.exc_dir()
        blob, _ = self.read_rva(rva, size)
        return [struct.unpack_from("<III", blob, i) for i in range(0, len(blob) - 11, 12)]

    def lookup(self, rva):
        for begin, end, unwind in self.runtime_functions():
            if begin <= rva < end:
                return begin, end, unwind
        return None

    def unwind_info(self, unwind_rva):
        """(version, flags, size_of_prolog, count_codes, handler_rva|None, frame_register)."""
        head, sec = self.read_rva(unwind_rva, 4)
        if len(head) < 4:
            return None
        b0 = head[0]
        version, flags = b0 & 7, b0 >> 3
        prolog = head[1]
        count = head[2]
        frame = head[3]
        handler = None
        if flags & 0x4:  # UNW_FLAG_EHANDLER
            slots = (count + 1) & ~1
            off = unwind_rva + 4 + slots * 2
            blob, _ = self.read_rva(off, 4)
            if len(blob) == 4:
                handler = struct.unpack("<I", blob)[0]
        return version, flags, prolog, count, handler, frame, sec


def main(argv):
    if len(argv) < 2:
        print(__doc__)
        return 2
    pe = Pe(argv[0])
    if argv[1] == "--list":
        lo, hi = int(argv[2], 16), int(argv[3], 16)
        n = 0
        for begin, end, unwind in pe.runtime_functions():
            if lo <= begin < hi:
                n += 1
                u = pe.unwind_info(unwind)
                h = f" handler=0x{u[4]:x}" if u and u[4] else ""
                print(f"  0x{begin:x}..0x{end:x}  size=0x{end - begin:x}  unwind=0x{unwind:x}{h}")
        print(f"TOTAL={n}")
        return 0

    for text in argv[1:]:
        raw = int(text, 16)
        rva = pe.rva_of(raw)
        hit = pe.lookup(rva)
        print(f"== 0x{rva:x} (VA 0x{pe.va_of(rva):x})")
        if hit is None:
            print("   no RUNTIME_FUNCTION covers this RVA")
            continue
        begin, end, unwind = hit
        print(f"   .pdata  begin=0x{begin:x}  end=0x{end:x}  size=0x{end - begin:x}  unwind=0x{unwind:x}")
        u = pe.unwind_info(unwind)
        if u is None:
            print("   UNWIND_INFO unreadable")
            continue
        version, flags, prolog, count, handler, frame, sec = u
        names = []
        if flags & 0x1:
            names.append("EXCEPTION")
        if flags & 0x2:
            names.append("TERMINATION")
        if flags & 0x4:
            names.append("EHANDLER")
        print(f"   unwind version={version} flags=0x{flags:x} ({','.join(names) or 'none'}) "
              f"prolog=0x{prolog:x} codes={count} frame_reg={frame:#x} in {sec}")
        if handler:
            print(f"   EXCEPTION HANDLER RVA 0x{handler:x}  (VA 0x{pe.va_of(handler):x})")
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
