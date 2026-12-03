import re
import struct
import sys

# Every RIP-relative reference to the given addresses in the shipped Anno1800.exe (Anno 1800 only).
# Any ModRM with mod=00 rm=101 ([rip+disp32]) counts, whatever the opcode, and the instruction may carry an
# immediate after the displacement (0, 1, 2 or 4 bytes), e.g. `mov qword [rip+x], 0` = 48 C7 05 disp32 imm32.
# rr.py only knows a fixed opcode list and misses those forms (it did not see the destructor clear 0x141ec1e10 of
# the underwater builder singleton 0x1462bc700). A hit is reported when target <= rip+disp < target+8.
#
#   python -I tools/re-scan/ripref.py 0x1462bc700 [0x1462bc740 ...]
#
# Output: target, immediate size k (decoded from the opcode), ModRM address, the bytes from 3 before the ModRM to the end of the instruction
# (the opcode is the byte(s) just before the ModRM: 89 = store, 8B = load, C7 = store immediate, ...).
# Fast: it only tests positions whose displacement high half can reach the target (64 KB windows).

import os

def imm_size(data, modrm):
    """Immediate bytes after the displacement, from the opcode before the ModRM (66 prefix = 16-bit operand)."""
    op = data[modrm - 1]
    wide16 = 0x66 in data[modrm - 4:modrm - 1]
    if data[modrm - 2] == 0x0F or (data[modrm - 3] == 0x0F and data[modrm - 2] in (0x3A,)):
        # SSE/two-byte forms with an imm8: 0F 70/71/72/73/C2/C4/C5/C6, 0F 3A xx.
        return 1 if (data[modrm - 3] == 0x0F and data[modrm - 2] == 0x3A) or op in (0x70, 0x71, 0x72, 0x73, 0xC2, 0xC4, 0xC5, 0xC6, 0xBA) else 0
    if op in (0xC7, 0x81, 0x69):
        return 2 if wide16 else 4
    if op in (0xC6, 0x80, 0x83, 0xC0, 0xC1, 0x6B):
        return 1
    return 0


HERE = os.path.dirname(os.path.abspath(__file__))
d = open(os.path.join(HERE, "..", "Anno1800.exe"), "rb").read()
pe = struct.unpack_from("<I", d, 0x3C)[0]
opt = pe + 24
n = struct.unpack_from("<H", d, pe + 6)[0]
sz = struct.unpack_from("<H", d, pe + 20)[0]
secs = [struct.unpack_from("<8sIIII", d, opt + sz + i * 40) for i in range(n)]
B = 0x140000000
CH = 0x8000
targets = [int(x, 16) for x in sys.argv[1:]]
for nm, vs, va, rs, ro in secs:
    if not nm.startswith(b".text"):
        continue
    for t in targets:
        seen = set()
        for c0 in range(0, rs, CH):
            c1 = min(rs, c0 + CH)
            highs = set()
            for p in (c0, c1):
                for k in (0, 4):
                    highs.add(((t - (B + va + p + 5 + k)) & 0xFFFFFFFF) >> 16)
            for hi in highs:
                for m in re.finditer(re.escape(struct.pack("<H", hi)), d[ro + c0 + 3:ro + c1 + 3]):
                    p = c0 + m.start()
                    if p in seen or (d[ro + p] & 0xC7) != 0x05:
                        continue
                    disp = struct.unpack_from("<i", d, ro + p + 1)[0]
                    k = imm_size(d, ro + p)
                    if t <= B + va + p + 5 + k + disp < t + 8:
                        seen.add(p)
                        print(hex(t), "k=%d" % k, "modrm@", hex(B + va + p), d[ro + p - 3:ro + p + 5 + k].hex())
