# py-query (Anno 117, ghproj_117): for every address in the decompiled/ file set,
# find the covering .pdata RUNTIME_FUNCTION, disassemble it, save Ghidra's decompilation.
import os, re, sys, bisect, struct
import pefile

OUT = sys.argv[1]
DOCS = sys.argv[2]
os.makedirs(OUT, exist_ok=True)
addrs = sorted({int(m.group(1), 16) for f in os.listdir(DOCS)
                for m in [re.search(r'_0x([0-9a-f]+)\.c$', f)] if m})
exe = program.getExecutablePath()
if exe.startswith('/') and ':' in exe[:4]:
    exe = exe[1:]
pe = pefile.PE(exe, fast_load=True)
base = pe.OPTIONAL_HEADER.ImageBase
d = pe.OPTIONAL_HEADER.DATA_DIRECTORY[3]
raw = pe.get_data(d.VirtualAddress, d.Size)
ents = [struct.unpack_from('<III', raw, i) for i in range(0, len(raw) - 11, 12)]
begins = [e[0] for e in ents]
out(f"pdata entries={len(ents)} dir RVA={d.VirtualAddress:#x} size={d.Size:#x}")
rows = []
for a in addrs:
    rva = a - base
    i = bisect.bisect_right(begins, rva) - 1
    b, e, u = ents[i] if i >= 0 else (0, 0, 0)
    covered = b <= rva < e
    exact = covered and b == rva
    # unwind version check (low 3 bits == 1) on the entry used
    try:
        uv = pe.get_data(u & ~3, 1)[0] & 7 if covered else -1
    except Exception:
        uv = -2
    start, end = (base + b, base + e) if covered else (a, a + 0x40)
    ins = s.disasm(start, end, max_instructions=20000)
    with open(os.path.join(OUT, f"{a:x}.asm"), 'w', encoding='utf-8') as fh:
        for r in ins:
            fh.write(f"{r[0]}\t{r[1]}\n")
    c = ''
    try:
        c = s.decompile(a, create=True, timeout=120)
    except Exception as exc:
        c = f'DECOMPILE FAILED: {exc}'
    with open(os.path.join(OUT, f"{a:x}.ghidra.c"), 'w', encoding='utf-8') as fh:
        fh.write(str(c))
    rows.append((a, covered, exact, b + base if covered else 0, e + base if covered else 0, uv, len(ins)))
    out(f"{a:#x}\tpdata_cover={covered}\texact_begin={exact}\tentry={base+b:#x}..{base+e:#x}\tunwind_v={uv}\tinsns={len(ins)}\tcbytes={len(str(c))}")
