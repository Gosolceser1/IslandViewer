import os
import re
import struct
import sys

# Reference finder over the shipped Anno1800.exe.
#
#   python -I tools/re-scan/rr.py 0x14550f920
#
# Scans every executable section (.text and .text1). The original scan only
# covered REX-prefixed integer loads/LEAs, so it missed SSE loads such as
#   MOVAPS XMM0,xmmword ptr [0x14550f920] = 0F 28 05 20 F9 50 45
# where 0F 28 05 is RIP-relative. Both families are scanned here. Absolute
# [disp32] can only name an address whose value fits in 32 bits (sign-extended),
# so it is only attempted for such targets; these engine addresses do not.

HERE = os.path.dirname(os.path.abspath(__file__))
EXE = os.path.join(HERE, "..", "Anno1800.exe")
BASE = 0x140000000

data = open(EXE, "rb").read()
pe = struct.unpack_from("<I", data, 0x3C)[0]
opt = pe + 24
section_count = struct.unpack_from("<H", data, pe + 6)[0]
optional_size = struct.unpack_from("<H", data, pe + 20)[0]
sections = [struct.unpack_from("<8sIIII", data, opt + optional_size + i * 40) for i in range(section_count)]

target = int(sys.argv[1], 16)
needle32 = struct.pack("<I", target) if target <= 0xFFFFFFFF else None
needle64 = struct.pack("<Q", target)

# (regex, displacement offset, instruction length). ModRM mod=00 rm=101 is the
# RIP-relative form: 05/0d/15/1d/25/2d/35/3d.
RIP_FORMS = [
    (rb"[\x48\x4c][\x8b\x8d\x89][\x05\x0d\x15\x1d\x25\x2d\x35\x3d]", 3, 7),  # mov/lea r64
    (rb"\x0f[\x10\x11\x28\x29][\x05\x0d\x15\x1d\x25\x2d\x35\x3d]", 3, 7),    # movups/movaps
    (rb"\xf3\x0f[\x10\x11][\x05\x0d\x15\x1d\x25\x2d\x35\x3d]", 4, 8),        # movss
    (rb"\xf2\x0f[\x10\x11][\x05\x0d\x15\x1d\x25\x2d\x35\x3d]", 4, 8),        # movsd
    (rb"\x66\x0f[\x6f\x7f][\x05\x0d\x15\x1d\x25\x2d\x35\x3d]", 4, 8),        # movdqa
    (rb"\x66\x0f[\x10\x11][\x05\x0d\x15\x1d\x25\x2d\x35\x3d]", 4, 8),        # movupd
]

for name, virtual_size, virtual_address, raw_size, raw_offset in sections:
    if not name.startswith(b".text"):
        continue
    section = data[raw_offset:raw_offset + raw_size]
    for pattern, displacement_at, length in RIP_FORMS:
        for match in re.finditer(pattern, section):
            displacement = struct.unpack_from("<i", section, match.start() + displacement_at)[0]
            instruction_end = BASE + virtual_address + match.start() + length
            if instruction_end + displacement == target:
                print("rip", hex(BASE + virtual_address + match.start()), section[match.start():match.start() + length].hex())

    # Absolute [disp32] with SIB base=101 (0x25); only meaningful for addresses
    # that fit in a signed disp32.
    if needle32 is not None:
        start = 0
        while True:
            index = section.find(needle32, start)
            if index < 0:
                break
            if index >= 2 and section[index - 2] == 0x04 and section[index - 1] == 0x25:
                instruction = max(0, index - 6)
                print("abs32", hex(BASE + virtual_address + instruction), section[instruction:index + 4].hex())
            start = index + 1

    # MOV r64, imm64 (REX.W B8..BF).
    for match in re.finditer(rb"[\x48\x49][\xb8-\xbf]", section):
        if match.start() + 10 <= len(section) and section[match.start() + 2:match.start() + 10] == needle64:
            print("imm64", hex(BASE + virtual_address + match.start()), section[match.start():match.start() + 10].hex())
