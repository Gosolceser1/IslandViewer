"""Scan a list of functions for accesses to given structure offsets.

    .\\tools\\annore\\ghidra.ps1 --game 1800 py-query tools\\annore\\fn_offsets.py 90,198,bc 141c56d0 141c6870 ...

Prints, per function, every decoded instruction whose text mentions one of the offsets as
`+ 0xNN]`, so a candidate "apply" method (reads the tier array at +0x198, writes the active tier at
+0x90) can be told apart from unrelated methods without reading whole bodies.  Read-only.
"""
import sys

s = session  # noqa: F821

offsets = [o.strip().lower().lstrip("0x") for o in sys.argv[1].split(",")]
targets = sys.argv[2:]
needles = [f"+ 0x{o}]".upper() for o in offsets]

print(f"offsets {offsets}  functions={len(targets)}")
for text in targets:
    value = int(text, 16)
    lo = s.addr(value)
    hi = lo.add(0x400)          # 1 KiB window: enough for these small virtual methods
    rows = s.disasm(lo, hi, max_instructions=600)
    hits = [(a, t) for a, t, _f in rows if any(n in t.upper() for n in needles)]
    print(f"== 0x{value:x}  ({len(rows)} instructions, {len(hits)} matching rows)")
    for a, t in hits:
        print(f"   {a}  {t}")
