# py-query script: every instruction that STORES to (with --any: also reads) [reg + <offset>] (any base register), for fields written
# through `this` that the global-load scan (`field-writers`) cannot reach.
#
#   tools\annore\ghidra.ps1 py-query tools\annore\ghidra_scripts\field_stores.py <hex offset> [--game 1800]
#
# Byte-level prefilter over the PE's executable sections: opcodes 0x89 (mov r/m, r), 0x88 (mov r/m8, r8),
# 0xC7 (mov r/m, imm32), 0xC6 (mov r/m8, imm8), 0x0F 0x11 / 0x0F 0x29 (movups/movaps store) with a ModRM of mod=10 (disp32)
# whose disp32 equals the offset. Every candidate is then disassembled by Ghidra at its start (with a REX/66/F3 prefix
# when present) and kept only if Ghidra's text shows a store to `+ 0x<offset>]`. Prints site, instruction, .pdata function.
import re
import struct
import sys

off = int(sys.argv[1], 16)
# --any: also loads/compares/arithmetic that READ [reg + offset] (any opcode with a ModRM disp32 = offset)
any_access = "--any" in sys.argv[2:]
pe = session.pe
mm = pe._mm
disp = struct.pack("<i", off)
store_ops = {0x89: 1, 0x88: 1, 0xC7: 1, 0xC6: 1}
hits = []
for name, va, raw, size in pe.exec_sections:
    blob = mm[raw:raw + size]
    i = blob.find(disp)
    while i != -1:
        # ModRM at i-1, opcode at i-2 (or i-3 for 0F xx)
        if i >= 2:
            modrm = blob[i - 1]
            if (modrm >> 6) == 2 and (modrm & 7) != 4:
                op = blob[i - 2]
                start = None
                if i >= 3 and blob[i - 3] == 0x0F and (any_access or op in (0x11, 0x29)):
                    start = i - 3   # two-byte opcode 0F xx (movss/movups/comiss/...)
                elif op in store_ops or any_access:
                    start = i - 2
                if start is not None:
                    while start > 0 and (0x40 <= blob[start - 1] <= 0x4F or blob[start - 1] in (0x66, 0xF3, 0xF2)):
                        start -= 1
                    hits.append(va + start)
        i = blob.find(disp, i + 1)

needle = f"+ 0x{off:x}]"
kept = 0
for site in hits:
    rows = session.disasm(hex(site), hex(site + 16), max_instructions=1)
    if not rows:
        continue
    addr, text, _fn = rows[0]
    dest = text.split(",")[0]
    if (any_access and needle in text) or (needle in dest and not text.startswith(("CMP", "TEST"))):
        entry = session.pdata_entry(int(addr, 16))
        fn = f"0x{entry[0]:x}" if entry else "no .pdata"
        print(f"STORE {addr}  {text:60s} in {fn}")
        kept += 1
print(f"candidates {len(hits)}  stores {kept}  offset {off:#x}")
