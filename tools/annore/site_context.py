"""Print the instructions after each given address, with string targets of LEA/MOV annotated.

py-query script:  ghidra.ps1 --project <p> py-query tools\\annore\\site_context.py <n> <addr> [<addr>...]
<n> = number of instructions to print after each address. Read-only.
"""
import re
import sys

s = session  # noqa: F821
count = int(sys.argv[1])
addrs = [int(a, 16) for a in sys.argv[2:]]


def text_at(p):
    try:
        b = bytes(s.bytes_at(p, 72))
    except Exception:
        return ""
    if len(b) > 3 and b[1] == 0 and 32 <= b[0] < 127:
        t = b.decode("utf-16-le", "ignore").split("\x00")[0]
    else:
        t = b.split(b"\x00")[0].decode("latin-1")
    return t if len(t) >= 3 and all(32 <= ord(c) < 127 for c in t) else ""


for a in addrs:
    print(f"== 0x{a:x}")
    rows = s.disasm(hex(a), hex(a + count * 8))[:count]
    for x, t, f in rows:
        note = ""
        m = re.search(r"\[0x(14[0-9a-f]{7})\]", t)
        if m:
            txt = text_at(int(m.group(1), 16))
            if txt:
                note = f"   ; '{txt[:60]}'"
        print(f"   {x} {t}{note}")
