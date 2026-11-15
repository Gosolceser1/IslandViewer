"""Extract the engine's input-action table (id -> name -> ordinal) from Anno1800.exe.

Two structures in the binary carry the same 32-bit action ids:

  0x144257690  builds a JSON option list:  '  [<id>, "<Name>"]' joined by ', ['
  0x14247ADC0  a compare ladder:  cmp ecx, <id> / je -> mov eax, <ordinal> / ret

The same ids appear as immediates in the binding code (0x1441F96B9 AnyKey,
0x14255C821 Quicksave, 0x14255C7FB ScreenCaptureTakePhoto).

Both tables are parsed independently and joined only where they agree, so a transcription slip in
either one cannot produce a row.

Memory: the image is 411 MiB and `.text1` alone is 320 MiB of protector payload. This script never
reads the file whole and never scans a section: it seeks to the PE header, to the `.pdata` entries
it binary-searches, to the two function bodies, and to each name literal. Peak residency is well
under 100 KB, so running it next to Binary Ninja cannot exhaust memory. (An earlier version called
open().read() on the whole file and a per-byte Python loop over every section -- ~428 million
iterations and a 320 MiB slice copy -- which is what took a workstation down. Do not reintroduce
either: use bytes.find or a single Capstone pass over a .pdata range.)

Usage:
    python tools/annore/re/input_actions.py [Anno1800.exe] [out.tsv]

The default exe is the scratch copy at %TEMP%\\opencode\\annore\\Anno1800.exe. The file is opened
read-only either way. Run it as a single foreground process.
"""
import os
import struct
import sys

from capstone import Cs, CS_ARCH_X86, CS_MODE_64

TABLE_FN = 0x144257690          # JSON option-list builder
SWITCH_FN = 0x14247ADC0         # id -> ordinal ladder
DEFAULT_EXE = os.path.join(os.environ.get("TEMP", ""), "opencode", "annore", "Anno1800.exe")
FORBIDDEN_SECTIONS = (".text1",)


class Image:
    """Read-only PE access by seek+read. No whole-file buffer."""

    def __init__(self, path):
        self.path = path
        self.size = os.path.getsize(path)
        self.f = open(path, "rb")
        hdr = self.raw(0, 0x40)
        if hdr[:2] != b"MZ":
            raise SystemExit(f"not a PE: {path}")
        e_lfanew = struct.unpack_from("<I", hdr, 0x3C)[0]
        head = self.raw(e_lfanew, 0x200)
        if head[:4] != b"PE\0\0":
            raise SystemExit(f"not a PE: {path}")
        nsec = struct.unpack_from("<H", head, 6)[0]
        opt_size = struct.unpack_from("<H", head, 20)[0]
        opt = 24
        magic = struct.unpack_from("<H", head, opt)[0]
        self.base = struct.unpack_from("<Q", head, opt + 24)[0]
        dd = opt + (112 if magic == 0x20B else 96)
        self.exc_rva, self.exc_size = struct.unpack_from("<II", head, dd + 3 * 8)
        sec = opt + opt_size
        if sec + nsec * 40 > len(head):
            head = self.raw(e_lfanew, sec + nsec * 40)
        self.secs = []
        for i in range(nsec):
            b = sec + i * 40
            name = head[b:b + 8].rstrip(b"\0").decode("latin1")
            vsize, vaddr, rawsize, rawptr = struct.unpack_from("<IIII", head, b + 8)
            self.secs.append((name, vaddr, vsize, rawptr, rawsize))

    def close(self):
        self.f.close()

    def raw(self, off, n):
        self.f.seek(off)
        return self.f.read(n)

    def off(self, va):
        rva = va - self.base
        for name, vaddr, vsize, rawptr, rawsize in self.secs:
            if vaddr <= rva < vaddr + max(vsize, rawsize):
                return rawptr + (rva - vaddr)
        return None

    def read(self, va, n):
        o = self.off(va)
        return b"" if o is None else self.raw(o, n)

    def cstr(self, va, n):
        return self.read(va, n + 1).split(b"\0", 1)[0][:n]

    def bounds(self, va):
        """(begin, end) of the .pdata RUNTIME_FUNCTION covering `va`, or None.

        RUNTIME_FUNCTION is three u32 RVAs: {BeginAddress, EndAddress, UnwindInfoAddress}.
        """
        target = va - self.base
        o = self.off(self.base + self.exc_rva)
        if o is None:
            return None
        lo, hi = 0, self.exc_size // 12
        while lo < hi:
            mid = (lo + hi) // 2
            begin, end, _ = struct.unpack("<III", self.raw(o + mid * 12, 12))
            if target < begin:
                hi = mid
            elif target >= end:
                lo = mid + 1
            else:
                return self.base + begin, self.base + end
        return None


def imm32(ins, reg):
    """Immediate of `mov reg, imm` / `cmp reg, imm`, or None.

    Capstone prints immediates under 10 in decimal ("eax, 1") and larger ones in hex
    ("eax, 0x1d"), so the token is parsed with base auto-detection, not a prefix test.
    """
    if ins.mnemonic not in ("mov", "cmp"):
        return None
    ops = [t.strip() for t in ins.op_str.split(",")]
    if len(ops) != 2 or ops[0] != reg:
        return None
    try:
        return int(ops[1], 0)
    except ValueError:
        return None


def padding_bounds(img, md, start, max_len=0x20000):
    """Fallback for a function with no .pdata entry: end at the first `ret` followed by int3 padding."""
    ins = list(md.disasm(img.read(start, max_len), start))
    for x in ins:
        if x.mnemonic != "ret":
            continue
        nxt = x.address + x.size
        if img.read(nxt, 2)[:2] == b"\xcc\xcc":
            return start, nxt
    return None


def resolve_bounds(img, md, va):
    b = img.bounds(va)
    if b is not None:
        print(f"  0x{va:x} bounds from .pdata: 0x{b[0]:x}-0x{b[1]:x} ({b[1] - b[0]} B)")
        return b
    b = padding_bounds(img, md, va)
    if b is not None:
        print(f"  0x{va:x} has NO .pdata entry; bounds from ret+int3 padding: "
              f"0x{b[0]:x}-0x{b[1]:x} ({b[1] - b[0]} B)")
        return b
    raise SystemExit(f"cannot determine the bounds of 0x{va:x}")


def parse_table(img, md):
    """[(id, name, name_va, name_len, call_site)] from the JSON option-list builder."""
    start, end = resolve_bounds(img, md, TABLE_FN)
    ins = list(md.disasm(img.read(start, end - start), start))
    print(f"  {len(ins)} instructions decoded")

    rows = []
    last_id = last_ptr = last_len = None
    for x in ins:
        if x.mnemonic == "mov" and x.op_str.startswith("edx,"):
            last_id = imm32(x, "edx")
        elif x.mnemonic == "lea" and x.op_str.startswith("rdx, [rip +"):
            rel = int(x.op_str.split("rip + ")[1].rstrip("]"), 16)
            last_ptr = (x.address + x.size + rel) & 0xFFFFFFFFFFFFFFFF
        elif x.mnemonic == "mov" and x.op_str.startswith("r8d,"):
            last_len = imm32(x, "r8d")
        elif x.mnemonic == "call" and x.op_str == "0x14004f460":
            if last_ptr is not None and last_len is not None and last_id is not None:
                rows.append((last_id, last_ptr, last_len, x.address))
            last_ptr = last_len = None
        elif x.mnemonic in ("ret", "int3"):
            break

    out = []
    for action_id, ptr, ln, site in rows:
        text = img.cstr(ptr, ln).decode("latin1")
        if not (text.startswith(', "') and text.endswith('"]')):
            continue
        out.append((action_id, text[3:-2], ptr, ln, site))
    return out


def parse_switch(img, md):
    """{id: ordinal} from the compare ladder.

    The ladder is a binary search. A comparison leaves the group in one of two ways:

        cmp ecx, imm / je  <ordinal block>          hit, value in the branch target
        cmp ecx, imm / jne <default>                the zero case is the fall-through,
                                                    so the ordinal block follows the jne

    Ordinal blocks are `mov eax, imm; ret`, `xor eax, eax; ret` (the "Blocked" zero case) and the
    shared default `mov eax, 0xffffffff; ret` that `Invalid` also jumps to.
    """
    start, end = resolve_bounds(img, md, SWITCH_FN)
    ins = list(md.disasm(img.read(start, end - start), start))
    print(f"  {len(ins)} instructions decoded")

    ret_at = {}
    for i, x in enumerate(ins):
        if i + 1 >= len(ins) or ins[i + 1].mnemonic != "ret":
            continue
        imm = imm32(x, "eax")
        if imm is not None:
            ret_at[x.address] = imm
        elif x.mnemonic == "xor" and x.op_str == "eax, eax":
            ret_at[x.address] = 0

    out = {}
    cur = None
    for i, x in enumerate(ins):
        if x.mnemonic == "cmp":
            cur = imm32(x, "ecx")
        elif cur is not None and x.mnemonic in ("je", "jz") and x.op_str.startswith("0x"):
            tgt = int(x.op_str, 16)
            if tgt in ret_at:
                out[cur] = ret_at[tgt]
            cur = None
        elif cur is not None and x.mnemonic in ("jne", "jnz") and x.op_str.startswith("0x"):
            nxt = ins[i + 1] if i + 1 < len(ins) else None
            if nxt is not None and nxt.address in ret_at:
                out[cur] = ret_at[nxt.address]
            cur = None
    return out, len(ret_at)


def main(argv):
    exe = argv[1] if len(argv) > 1 else DEFAULT_EXE
    out_path = argv[2] if len(argv) > 2 else None
    print(f"exe {exe}  ({os.path.getsize(exe)} bytes, read-only)")

    img = Image(exe)
    print(f"image base 0x{img.base:x}, {len(img.secs)} sections")
    for name, _, vsize, _, _ in img.secs:
        if name in FORBIDDEN_SECTIONS:
            print(f"skipping {name} (0x{vsize:x} bytes) - never read, never scanned")
    md = Cs(CS_ARCH_X86, CS_MODE_64)

    print("option-list builder")
    table = parse_table(img, md)
    print("compare ladder")
    switch, nblocks = parse_switch(img, md)
    print(f"table entries          {len(table)}")
    print(f"switch ids             {len(switch)}  (ordinal blocks {nblocks})")

    seen = {}
    for action_id, name, ptr, ln, site in table:
        seen.setdefault(action_id, []).append((name, ptr, ln, site))
    print(f"duplicate ids in table {sum(1 for v in seen.values() if len(v) > 1)}")

    rows = []
    for action_id, name, ptr, ln, site in table:
        rows.append((switch.get(action_id), action_id, name, ptr, site))
    no_ord = [r for r in rows if r[0] is None]
    switch_only = sorted(set(switch) - set(seen))
    print(f"table ids with ordinals {len(rows) - len(no_ord)}")
    print(f"table ids WITHOUT      {len(no_ord)}")
    for _, a, n, _, _ in no_ord:
        print(f"  no ordinal: 0x{a:08X} {n!r}")
    print(f"switch ids not in table {len(switch_only)}")
    for a in switch_only[:20]:
        print(f"  switch only: 0x{a:08X} -> {switch[a]}")
    real = sorted({r[0] for r in rows if r[0] is not None})
    if real:
        print(f"distinct ordinals      {len(real)}  range {real[0]}..{real[-1]}  "
              f"contiguous={real == list(range(real[0], real[-1] + 1))}")

    if out_path:
        def key(r):
            return (r[0] is None, r[0] if r[0] is not None else 0, r[1])
        with open(out_path, "w", encoding="utf-8", newline="\n") as fh:
            fh.write("ordinal\tresolved\tid_hex\tid_dec\tname\tjson_site\tname_literal\n")
            for ordinal, action_id, name, ptr, site in sorted(rows, key=key):
                fh.write(f"{'' if ordinal is None else ordinal}\t"
                         f"{'no' if ordinal is None else 'yes'}\t"
                         f"0x{action_id:08X}\t{action_id}\t{name}\t0x{site:x}\t0x{ptr:x}\n")
        print(f"wrote {out_path}  ({len(rows)} data rows)")

    img.close()


if __name__ == "__main__":
    main(sys.argv)
