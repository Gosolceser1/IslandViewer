"""Find every site in an image that touches `[<global> + <offset>]`.

    .\\tools\\annore\\ghidra.ps1 --game 1800 py-query tools\\annore\\find_field_sites.py 1462bc5e8 bc
    .\\tools\\annore\\ghidra.ps1 --game 1800 py-query tools\\annore\\find_field_sites.py 1462bc5e8 90 --lea

Why: a settings field's *reader* is easy (one `MOV reg,[singleton]` then `[reg+off]`), but the
**writer** is what names the field, and the writer is often reached from a function that only loads
the singleton once at the top.  Listing xrefs are empty in these projects (imported without
analysis), so this walks the bytes:

1. scan every executable block for a RIP-relative reference to `<global>` (exact 4-byte displacement);
2. resolve each site to its containing function and de-duplicate;
3. disassemble each function from its ENTRY (a real boundary) and print every instruction that
   mentions `+ <offset>]` — stores, loads and `LEA`s alike;
4. flag the rows whose base register was loaded from `<global>` earlier in the same function.

Options
    --lea      also print `LEA reg,[base+off]` rows (address-of sites: memcpy destinations etc.)
    --all      print every function's rows even when no row matches (diagnostic for the search)
    --store    only rows whose mnemonic stores to memory (MOV/MOVSS/VMOV*/ANDPS/ORPS/...)

Output per row: `site  instruction   [func]  base=<reg from global?>`
"""
import re
import struct
import sys

s = session  # noqa: F821

pos, opts = [], set()
for a in sys.argv[1:]:
    if a in ("--lea", "--all", "--store"):
        opts.add(a)
    else:
        pos.append(a)
global_va = int(pos[0], 16)
offset = int(pos[1], 16)

pe = s.pe
mm = pe._mm
# Reuse the wrapper's own RIP-relative decoder set, but keep the raw bytes.
ops = pe._RIP_OPS
modrm = pe._RIP_MODRM
if isinstance(ops, bytes) and b"\\x" in ops:
    ops = bytes.fromhex(ops.decode().replace("\\x", ""))
if isinstance(modrm, bytes) and b"\\x" in modrm:
    modrm = bytes.fromhex(modrm.decode().replace("\\x", ""))
rx = re.compile(b"[" + re.escape(ops) + b"][" + re.escape(modrm) + b"]")

sites = []
for _name, va, raw, size in pe.exec_sections:
    blob = mm[raw:raw + size]
    for m in rx.finditer(blob):
        i = m.start()
        if i + 6 > len(blob):
            break
        disp = struct.unpack_from("<i", blob, i + 2)[0]
        if va + i + 6 + disp == global_va:
            sites.append(va + (i - 1 if i >= 1 and 0x40 <= blob[i - 1] <= 0x4F else i))

print(f"global 0x{global_va:x}  offset +0x{offset:x}  rip-rel sites={len(sites)}")

funcs = {}
for site in sites:
    f = s.function_before(site)
    if f is None:
        funcs.setdefault(None, []).append(site)
    else:
        funcs.setdefault(f.getEntryPoint().getOffset(), []).append(site)

STORE_OPS = ("MOV", "ANDPS", "ORPS", "XORPS", "ADDSS", "SUBSS", "MULSS", "VMOV", "MOVNT", "STOS")
needle = f"+ 0x{offset:x}]"
needle_upper = needle.upper()
hits = 0
for entry in sorted(k for k in funcs if k is not None):
    rng = s.function_range(entry)
    if rng is None:
        continue
    _f, lo, hi = rng
    rows = s.disasm(lo, hi, max_instructions=3000)
    # reg -> "GLOBAL" when it holds the address in <global_va>; propagate through MOV reg,reg
    prov = {}
    out = []
    for address, text, _fn in rows:
        t = text.upper()
        mg = re.match(r"MOV ([A-Z0-9]+),QWORD PTR \[0X([0-9A-F]+)\]", t)
        if mg:
            if int(mg.group(2), 16) == global_va:
                prov[mg.group(1)] = "GLOBAL"
            else:
                prov.pop(mg.group(1), None)
        else:
            mr = re.match(r"MOV ([A-Z0-9]+),([A-Z0-9]+)$", t)
            if mr and mr.group(2) in prov:
                prov[mr.group(1)] = prov[mr.group(2)]
            elif mr:
                prov.pop(mr.group(1), None)
            elif re.match(r"(LEA|XOR|MOVSS|MOVSD|MOVUPS|VMOV|CALL|POP|ADD|SUB) ", t) and \
                    t.split()[0] in ("LEA", "XOR", "POP", "ADD", "SUB"):
                # any other write to a register invalidates its provenance conservatively
                mr2 = re.match(r"[A-Z0-9]+ ([A-Z0-9]+),", t)
                if mr2 and mr2.group(1) in prov:
                    prov.pop(mr2.group(1), None)
        if needle_upper in t:
            base = None
            mb = re.search(r"\[([A-Z0-9]+)", t)
            if mb:
                base = mb.group(1)
            is_store = t.split()[0].startswith(STORE_OPS) and "PTR [" in t
            is_lea = t.startswith("LEA ")
            if is_lea and "--lea" not in opts:
                continue
            if "--store" in opts and not is_store:
                continue
            out.append((address, text, base, is_store, is_lea, prov.get(base or "", "") == "GLOBAL"))
    for address, text, base, is_store, is_lea, from_global in out:
        hits += 1
        kind = "store" if is_store else ("lea" if is_lea else "load/other")
        print(f"  {address}  {text:<52} [{s.hex(entry)}] {kind:<10} "
              f"base={base} {'FROM-GLOBAL' if from_global else ''}")

print(f"rows={hits}  functions-referencing-global={len([k for k in funcs if k is not None])}")
