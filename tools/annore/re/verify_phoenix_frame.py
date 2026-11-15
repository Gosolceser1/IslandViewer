"""Machine-level rebuild of the 155-entry registry built by FUN_1400010b0.

Result of the two failed attempts, and the reason they failed:

  * 0x1400010b2  48 8D AC 24 30 F7 FF FF   lea rbp,[rsp-0x8d0]
    The function establishes its own frame pointer, and every record store is RBP-relative.
    A parser that only looks at `[rsp+disp]` sees 6 entries (the first few, before the switch
    to RBP) and nothing else.
  * The record layout is  { u32 id; u32 pad; char* name }  -  the id comes first and the name
    at +8.  The earlier pairing used decompiler declaration order and paired the name with the
    *next* entry's id, which is why the 5 entries it did find looked shifted by one.

This script reads the instructions with Capstone, normalises every frame-relative store to an
offset from the entry RSP (`[rbp+d]` -> `d + 0x8d0`), records id stores (4-byte immediates) and
name stores (8-byte register values whose register was loaded by `lea reg,[rip+str]`), and pairs
`id@off` with `name@off+8`.
"""
import struct
import sys

from capstone import CS_ARCH_X86, CS_MODE_64, Cs
from capstone.x86 import (
    X86_OP_IMM,
    X86_OP_MEM,
    X86_OP_REG,
    X86_REG_RBP,
    X86_REG_RIP,
    X86_REG_RSP,
)

BASE = 0x140000000
# 0x1400010b0  push rbp                     rsp = entry-8
# 0x1400010b2  lea rbp,[rsp-0x8d0]          rbp = entry-8-0x8d0
# 0x1400010ba  sub rsp,0x9d0                rsp = entry-8-0x9d0
# => rbp = rsp + 0x9d0 - 0x8d0 = rsp + 0x100
FRAME_DISP = 0x100
FRAME_LEA = 0x8D0  # displacement in  lea rbp,[rsp-0x8d0]

exe, tsv = sys.argv[1], sys.argv[2]
out = sys.argv[3] if len(sys.argv) > 3 else None
b = open(exe, "rb").read()

e = struct.unpack_from("<I", b, 0x3C)[0]
coff = e + 4
nsec = struct.unpack_from("<H", b, coff + 2)[0]
opt = coff + 20
opt_size = struct.unpack_from("<H", b, coff + 16)[0]
magic = struct.unpack_from("<H", b, opt)[0]
dd = opt + (0x70 if magic == 0x20B else 0x60)
pdata_rva, pdata_size = struct.unpack_from("<II", b, dd + 3 * 8)
secs = []
table = opt + opt_size
for i in range(nsec):
    o = table + i * 40
    name = b[o:o + 8].split(b"\0")[0].decode("ascii", "ignore")
    vsize, va, rawsize, rawptr = struct.unpack_from("<IIII", b, o + 8)
    secs.append((name, va, max(vsize, rawsize), rawptr, rawsize))


def va_off(va):
    for _n, sva, vsz, rawptr, rawsize in secs:
        if sva <= va - BASE < sva + vsz:
            return rawptr + (va - BASE - sva)
    return None


def in_section(va):
    return va_off(va) is not None


def cstr(va):
    o = va_off(va)
    if o is None:
        return None
    end = b.find(b"\0", o)
    return b[o:end].decode("ascii", "ignore") if 0 <= end - o < 512 else None


po = va_off(pdata_rva + BASE)
begin = end = None
for i in range(pdata_size // 12):
    b0, e0, _u = struct.unpack_from("<III", b, po + i * 12)
    if b0 + BASE == 0x1400010b0:
        begin, end = b0 + BASE, e0 + BASE
        break
assert begin, "builder not found in .pdata"
print(f"builder {begin:#x}..{end:#x}  {end - begin} bytes")
fo = va_off(begin)
code = b[fo:fo + (end - begin)]

md = Cs(CS_ARCH_X86, CS_MODE_64)
md.detail = True

regs = {}
id_at = {}
name_at = {}
frame_ok = False
for insn in md.disasm(code, begin):
    m = insn.mnemonic
    ops = insn.operands

    if m == "lea" and len(ops) == 2 and ops[0].type == X86_OP_REG and ops[1].type == X86_OP_MEM:
        src = ops[1]
        if src.mem.base == X86_REG_RIP:
            regs[ops[0].reg] = insn.address + insn.size + src.mem.disp
            continue
        if ops[0].reg == X86_REG_RBP and src.mem.base == X86_REG_RSP:
            frame_ok = src.mem.disp == -FRAME_LEA
        continue

    if m in ("call", "xor", "pop", "add", "sub") and ops and ops[0].type == X86_OP_REG:
        regs.pop(ops[0].reg, None)
        continue
    if m == "xor" and len(ops) == 2 and ops[0].type == X86_OP_REG and ops[0].reg == ops[1].reg:
        regs.pop(ops[0].reg, None)
        continue

    if m != "mov" or len(ops) != 2:
        continue
    dst, src = ops
    if dst.type != X86_OP_MEM:
        continue
    if dst.mem.base == X86_REG_RSP:
        off = dst.mem.disp
    elif dst.mem.base == X86_REG_RBP and frame_ok:
        off = dst.mem.disp + FRAME_DISP
    else:
        continue
    if src.type == X86_OP_REG and src.reg in regs and dst.size == 8:
        name_at[off] = regs[src.reg]
    elif src.type == X86_OP_IMM and dst.size == 4:
        id_at[off] = src.imm & 0xFFFFFFFF

print(f"frame pointer established: {frame_ok}")
print(f"id stores {len(id_at)}   name stores {len(name_at)}")

pairs = []
for off, idv in sorted(id_at.items()):
    target = name_at.get(off + 8)
    if target is None:
        continue
    nm = cstr(target)
    if nm is None:
        continue
    pairs.append((idv, nm, off, target))

print(f"paired {len(pairs)}")

rows = [line.rstrip("\n").split("\t") for line in open(tsv, encoding="utf-8")]
if rows and rows[0][0] in ("id", "order"):
    hdr, rows = rows[0], rows[1:]
    if hdr[0] == "order":                    # published registry TSV (6 columns)
        decomp = {int(p[2], 16): p[3] for p in rows}
    else:                                    # phoenix_table.py output (3 columns)
        decomp = {int(p[0], 16): p[1] for p in rows}
else:
    decomp = {int(p[0], 16): p[1] for p in rows}

raw = {i: n for i, n, _o, _t in pairs}
same = sum(1 for i, n in raw.items() if decomp.get(i) == n)
print(f"identical id->name: {same} of {len(raw)} machine-read; {len(decomp)} decompiled")
for i, n in raw.items():
    if decomp.get(i) != n:
        print(f"  machine 0x{i:08x} {n!r}   decompiled {decomp.get(i)!r}")
missing = [(i, n) for i, n in decomp.items() if raw.get(i) != n]
print("decompiled entries not reproduced:", len(missing))
for i, n in missing[:12]:
    print(f"  0x{i:08x} {n!r}")

if out:
    with open(out, "w", encoding="utf-8", newline="\n") as fh:
        fh.write("order\tframe_offset\tid\tname\tstring_address\n")
        for k, (idv, nm, off, target) in enumerate(pairs):
            fh.write(f"{k}\t0x{off:x}\t0x{idv:08x}\t{nm}\t0x{target:x}\n")
    print("wrote", out)
