"""List instructions in an address range that access [reg+<off>] for the given offsets.

py-query script:  ghidra.ps1 --project <p> py-query tools\\annore\\scan_field.py <start> <end> <off> [<off>...]
Disassembles the range linearly (read-only) and prints matching instructions. Linear sweep can
mis-align inside data; treat hits as leads and confirm with site_context.
"""
import re
import sys

s = session  # noqa: F821
start, end = int(sys.argv[1], 16), int(sys.argv[2], 16)
offs = [int(o, 16) for o in sys.argv[3:]]
pat = re.compile(r"\[(R[A-Z0-9]+) \+ 0x(" + "|".join(f"{o:x}" for o in offs) + r")\]", re.I)
STEP = 0x4000
a = start
hits = 0
while a < end:
    rows = s.disasm(hex(a), hex(min(a + STEP, end)))
    for x, t, f in rows:
        if pat.search(t) and ("SS" in t.split()[0] or "SD" in t.split()[0]):
            print(f"  {x} {t}")
            hits += 1
    a += STEP
print(f"{hits} hit(s)")
