import os
import re
import struct
import sys

# Stores to [reg + offset] in the shipped Anno1800.exe, any width: integer mov (89 / 88 / C7 / C6) and SSE stores
# (movss F3 0F 11, movsd F2 0F 11, movups 0F 11, movaps 0F 29, movq 66 0F D6, movlps 0F 13, movhps 0F 17), with an
# 8-bit or 32-bit displacement and an optional REX prefix. st.py only matched integer stores with a 32-bit
# displacement, so SSE fields such as a 2x3 matrix at +0x40..+0x5c never showed up.
#
#   python -I tools/re-scan/fst.py <offset> <lo> <hi>
#   python -I tools/re-scan/fst.py 0x5c 0x141dc0000 0x141e00000

HERE = os.path.dirname(os.path.abspath(__file__))
data = open(os.path.join(HERE, "..", "Anno1800.exe"), "rb").read()
pe = struct.unpack_from("<I", data, 0x3C)[0]
opt = pe + 24
count = struct.unpack_from("<H", data, pe + 6)[0]
size = struct.unpack_from("<H", data, pe + 20)[0]
BASE = 0x140000000

offset = int(sys.argv[1], 16)
lo, hi = int(sys.argv[2], 16), int(sys.argv[3], 16)

OPCODES = [
    (b"\x89", "mov"), (b"\x88", "mov8"), (b"\xc7", "movimm"), (b"\xc6", "movimm8"),
    (b"\xf3\x0f\x11", "movss"), (b"\xf2\x0f\x11", "movsd"), (b"\x0f\x11", "movups"), (b"\x0f\x29", "movaps"),
    (b"\x66\x0f\xd6", "movq"), (b"\x0f\x13", "movlps"), (b"\x0f\x17", "movhps"),
]

for i in range(count):
    name, vsize, va, rsize, roff = struct.unpack_from("<8sIIII", data, opt + size + i * 40)
    if not name.startswith(b".text"):
        continue
    start = max(lo, BASE + va) - (BASE + va)
    end = min(hi, BASE + va + rsize) - (BASE + va)
    if end <= start:
        continue
    section = data[roff:roff + rsize]
    for o in range(start, end):
        for opcode, label in OPCODES:
            # Optional REX between a mandatory prefix (66/F2/F3) and 0F, or before a one-byte opcode.
            p = o
            if opcode[0] in (0x66, 0xF2, 0xF3):
                if section[p] != opcode[0]:
                    continue
                p += 1
                if 0x40 <= section[p] <= 0x4F:
                    p += 1
                rest = opcode[1:]
            else:
                if 0x40 <= section[p] <= 0x4F:
                    p += 1
                rest = opcode
            if section[p:p + len(rest)] != rest:
                continue
            q = p + len(rest)
            if q >= len(section):
                continue
            modrm = section[q]
            mod, rm = modrm >> 6, modrm & 7
            if mod == 3:
                continue
            if label.startswith("movimm") and (modrm >> 3) & 7 != 0:
                continue
            d = q + 1 + (1 if rm == 4 else 0)
            if mod == 1 and section[d] == (offset & 0xFF) and offset < 0x80:
                print(label, hex(BASE + va + o), section[o:d + 1].hex())
            elif mod == 2 and struct.unpack_from("<i", section, d)[0] == offset:
                print(label, hex(BASE + va + o), section[o:d + 4].hex())
