"""PE exception-directory (.pdata) lookup and UNWIND_INFO decode - no Ghidra, no project lock.

    python -I tools\\annore\\pe_unwind.py <exe|dll> <rva|va> [<rva|va> ...]
    python -I tools\\annore\\pe_unwind.py <exe|dll> --list <rva-lo> <rva-hi>

For each address it prints the RUNTIME_FUNCTION that covers it, { BeginAddress, EndAddress,
UnwindInfoAddress }, the decoded UNWIND_INFO, and the ENTRY of the function the address belongs to.

UNWIND_INFO byte 0: version = bits 0..2, flags = bits 3..7 (x64 exception-handling ABI):
    0x1 UNW_FLAG_EHANDLER   an exception handler follows the unwind codes (RVA)
    0x2 UNW_FLAG_UHANDLER   a termination (unwind) handler follows the unwind codes (RVA)
    0x4 UNW_FLAG_CHAININFO  a RUNTIME_FUNCTION of the PARENT follows the unwind codes: this entry is
                            a chunk of that function, and its BeginAddress is NOT a function start.
Checked on Anno1800.exe (2026-11-24): all 66,456 entries with flag 0x4 are followed by a valid
RUNTIME_FUNCTION whose BeginAddress is another .pdata begin; all 110,058 entries with 0x1/0x2 are
followed by a mapped handler RVA. (This file's earlier version read 0x4 as "EHANDLER" and printed the
parent's begin as a "handler RVA"; 0x1/0x2 were never given a handler line.)

Leaf functions that touch no stack need no unwind data and have no entry: an address in one is "not
covered", and the address the caller gave must itself be checked as a start (CALL target, vtable slot).

Addresses above 0x100000000 are treated as VA (image base subtracted); smaller ones as RVA.
Used by ghidra.ps1 `entry` and by ghidra_session.pdata_entry (decomp/disasm resolve through it).
"""
import bisect
import mmap
import struct
import sys

UNW_FLAG_EHANDLER = 0x1
UNW_FLAG_UHANDLER = 0x2
UNW_FLAG_CHAININFO = 0x4


class Pe:
    """Sorted RUNTIME_FUNCTION table of one PE32+ image, read straight from the file (memory-mapped)."""

    def __init__(self, path):
        self.path = path
        with open(path, "rb") as f:
            self.data = mmap.mmap(f.fileno(), 0, access=mmap.ACCESS_READ)
        d = self.data
        e_lfanew = struct.unpack_from("<I", d, 0x3C)[0]
        assert d[e_lfanew:e_lfanew + 4] == b"PE\0\0", "not a PE"
        coff = e_lfanew + 4
        num_sections = struct.unpack_from("<H", d, coff + 2)[0]
        opt_size = struct.unpack_from("<H", d, coff + 16)[0]
        opt = coff + 20
        assert struct.unpack_from("<H", d, opt)[0] == 0x20B, "not PE32+"
        self.image_base = struct.unpack_from("<Q", d, opt + 24)[0]
        self.dir_va = opt + 112
        self.sections = []  # (name, rva, vsize, raw, rsize)
        sec = opt + opt_size
        for i in range(num_sections):
            o = sec + 40 * i
            name = d[o:o + 8].rstrip(b"\0").decode("latin1")
            vsize, rva, rsize, raw = struct.unpack_from("<IIII", d, o + 8)
            self.sections.append((name, rva, vsize, raw, rsize))
        self._entries = None
        self._begins = None

    def rva_of(self, value):
        return value - self.image_base if value >= 0x100000000 else value

    def va_of(self, rva):
        return self.image_base + rva

    def file_offset(self, rva):
        for _name, srva, vsize, raw, rsize in self.sections:
            if srva <= rva < srva + max(vsize, rsize) and rva - srva < rsize:
                return raw + (rva - srva)
        return None

    def section_of(self, rva):
        for name, srva, vsize, _raw, rsize in self.sections:
            if srva <= rva < srva + max(vsize, rsize):
                return name
        return "?"

    def read_rva(self, rva, n):
        off = self.file_offset(rva)
        if off is None:
            return b"", "?"
        return bytes(self.data[off:off + n]), self.section_of(rva)

    def exc_dir(self):
        return struct.unpack_from("<II", self.data, self.dir_va + 3 * 8)

    def runtime_functions(self):
        """Every RUNTIME_FUNCTION (begin, end, unwind) RVAs, sorted by begin."""
        if self._entries is None:
            rva, size = self.exc_dir()
            off = self.file_offset(rva)
            entries = []
            if off is not None:
                for i in range(size // 12):
                    b, e, u = struct.unpack_from("<III", self.data, off + 12 * i)
                    if b and e > b:
                        entries.append((b, e, u))
            entries.sort()
            self._entries = entries
            self._begins = [x[0] for x in entries]
        return self._entries

    def lookup(self, rva):
        """The RUNTIME_FUNCTION whose [begin, end) holds `rva`, or None (binary search)."""
        entries = self.runtime_functions()
        i = bisect.bisect_right(self._begins, rva) - 1
        if i >= 0 and entries[i][0] <= rva < entries[i][1]:
            return entries[i]
        return None

    def unwind_info(self, unwind_rva):
        """(version, flags, size_of_prolog, count_codes, handler_rva|None, frame_register, section,
        chained_parent (begin, end, unwind)|None)."""
        head, sec = self.read_rva(unwind_rva & ~1, 4)
        if len(head) < 4:
            return None
        version, flags = head[0] & 7, head[0] >> 3
        prolog, count, frame = head[1], head[2], head[3]
        after = (unwind_rva & ~1) + 4 + 2 * ((count + 1) & ~1)
        handler = chained = None
        if flags & UNW_FLAG_CHAININFO:
            blob, _ = self.read_rva(after, 12)
            if len(blob) == 12:
                chained = struct.unpack("<III", blob)
        elif flags & (UNW_FLAG_EHANDLER | UNW_FLAG_UHANDLER):
            blob, _ = self.read_rva(after, 4)
            if len(blob) == 4:
                handler = struct.unpack("<I", blob)[0]
        return version, flags, prolog, count, handler, frame, sec, chained

    def entry(self, rva):
        """(entry_rva, chunk (begin, end, unwind), chain [begins]) for `rva`, or None. The entry is the
        begin of the last RUNTIME_FUNCTION in the CHAININFO chain, i.e. the real function start."""
        chunk = self.lookup(rva)
        if chunk is None:
            return None
        chain = [chunk[0]]
        cur = chunk
        for _ in range(16):  # chains are short; the cap only guards against a malformed loop
            info = self.unwind_info(cur[2])
            if info is None or info[7] is None:
                break
            cur = info[7]
            chain.append(cur[0])
        return cur[0], chunk, chain


def flag_names(flags):
    names = []
    if flags & UNW_FLAG_EHANDLER:
        names.append("EHANDLER")
    if flags & UNW_FLAG_UHANDLER:
        names.append("UHANDLER")
    if flags & UNW_FLAG_CHAININFO:
        names.append("CHAININFO")
    return ",".join(names) or "none"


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
                extra = ""
                if u and u[4]:
                    extra = f" handler=0x{u[4]:x}"
                if u and u[7]:
                    extra = f" chunk-of=0x{u[7][0]:x}"
                print(f"  0x{begin:x}..0x{end:x}  size=0x{end - begin:x}  unwind=0x{unwind:x}{extra}")
        print(f"TOTAL={n}")
        return 0

    rc = 0
    for text in argv[1:]:
        rva = pe.rva_of(int(text, 16))
        print(f"== 0x{rva:x} (VA 0x{pe.va_of(rva):x})")
        hit = pe.entry(rva)
        if hit is None:
            print("   no RUNTIME_FUNCTION covers this RVA (leaf function, thunk, or not code)")
            rc = 1
            continue
        entry, (begin, end, unwind), chain = hit
        print(f"   .pdata  begin=0x{begin:x}  end=0x{end:x}  size=0x{end - begin:x}  unwind=0x{unwind:x}")
        u = pe.unwind_info(unwind)
        if u is None:
            print("   UNWIND_INFO unreadable")
        else:
            version, flags, prolog, count, handler, frame, sec, chained = u
            print(f"   unwind version={version} flags=0x{flags:x} ({flag_names(flags)}) "
                  f"prolog=0x{prolog:x} codes={count} frame_reg={frame:#x} in {sec}")
            if handler:
                print(f"   handler RVA 0x{handler:x}  (VA 0x{pe.va_of(handler):x})")
        via = "" if len(chain) == 1 else "   (chained: " + " -> ".join(f"0x{c:x}" for c in chain) + ")"
        print(f"   ENTRY  0x{entry:x}  (VA 0x{pe.va_of(entry):x}){via}")
    return rc


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
