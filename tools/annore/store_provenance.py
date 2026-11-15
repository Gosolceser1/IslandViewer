"""Print the instructions leading up to a store site, with loads of a global marked.

    .\\tools\\annore\\ghidra.ps1 --game 1800 py-query tools\\annore\\store_provenance.py 1462bc5e8 141c913ff 141dc4307

Why: `find_field_sites.py` finds *candidate* writers of `[global+off]`, but a store only writes the
field when its **base register actually holds the global's value**.  This prints the 30 instructions
before each site in the same function, marking every load of `global` (and its register), so the
base's provenance is read instead of assumed.  Read-only.
"""
import re
import sys

s = session  # noqa: F821

global_va = int(sys.argv[1], 16)
sites = [int(a, 16) for a in sys.argv[2:]]
BACK = 30

for site in sites:
    f = s.function_before(site)
    if f is None:
        print(f"== 0x{site:x}  no containing function")
        continue
    entry = f.getEntryPoint()
    rng = s.function_range(site)
    if rng is None:
        print(f"== 0x{site:x}  no range")
        continue
    _f, lo, hi = rng
    rows = s.disasm(lo, hi, max_instructions=3000)
    idx = None
    for i, (address, _t, _fn) in enumerate(rows):
        if int(address, 16) == site:
            idx = i
            break
    print(f"== 0x{site:x}  in function {s.hex(entry.getOffset())} "
          f"(.pdata/flow range {s.hex(lo.getOffset())}..{s.hex(hi.getOffset())})")
    if idx is None:
        print("   site not decoded in this function's range (check --entry extent)")
        print("   last instructions of the range:")
        for address, text, _fn in rows[-6:]:
            print(f"     {address}  {text}")
        continue
    start = max(0, idx - BACK)
    for address, text, _fn in rows[start:idx + 2]:
        note = ""
        if f"0X{global_va:X}" in text.upper():
            note = "   <== references the global"
        mark = "   <== SITE" if int(address, 16) == site else ""
        print(f"   {address}  {text}{note}{mark}")
