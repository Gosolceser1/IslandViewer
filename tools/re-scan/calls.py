import os, re, struct, sys

# Direct callers of a function in the shipped Anno1800.exe: E8 rel32 (call) and E9 rel32 (jmp thunk) whose target is
# the address, scanned over every executable section.
#
#   python -I tools/re-scan/calls.py 0x141db24b0

HERE = os.path.dirname(os.path.abspath(__file__))
data = open(os.path.join(HERE, "..", "Anno1800.exe"), "rb").read()
pe = struct.unpack_from("<I", data, 0x3C)[0]
opt = pe + 24
count = struct.unpack_from("<H", data, pe + 6)[0]
size = struct.unpack_from("<H", data, pe + 20)[0]
BASE = 0x140000000
for target_text in sys.argv[1:]:
    target = int(target_text, 16)
    for i in range(count):
        name, vsize, va, rsize, roff = struct.unpack_from("<8sIIII", data, opt + size + i * 40)
        if not name.startswith(b".text"):
            continue
        section = data[roff:roff + rsize]
        for m in re.finditer(rb"[\xe8\xe9]", section):
            o = m.start()
            if o + 5 > len(section):
                continue
            rel = struct.unpack_from("<i", section, o + 1)[0]
            if BASE + va + o + 5 + rel == target:
                print("call" if section[o] == 0xE8 else "jmp ", hex(BASE + va + o))
