"""Name the rdsdk class registrars from the class-name LEA they load, and fix two wrong names.

A registrar loads its class name and then passes its length to the registration call. The name is
only applied when the length operand equals len(class name), so the pairing is evidence-based.
"""
import re
import sys

sys.path.insert(0, r"C:\Users\vadim\Desktop\IslandEditor-Old\tools\annore")
from bn_step import BnMcp

CANDIDATES = [
    "0x1440ea2f0", "0x1440ea750", "0x1440eabb0", "0x1440eb010",
    "0x1440eb470", "0x1440eb8d0", "0x1440ebd30", "0x1440ec190",
    "0x1440e8370",
]
FIXES = [
    ("0x1440e8370", "rdsdk_register_BezierPath"),
    ("0x14a3c40f0", "bezier_bounds_recompute"),
]

m = BnMcp()
m.connect()
m.call("bn_binary_view_set_active", {"binaryView": "view_1"})

for addr in CANDIDATES:
    txt = m.call("bn_function_disassembly", {"function": addr, "limit": 500})
    lines = [l for l in txt.splitlines() if l.startswith("0x")]
    name = None
    length = None
    for line in lines:
        m2 = re.search(r'\{"([A-Za-z][A-Za-z0-9_]*)"\}', line)
        if m2:
            name = m2.group(1)
        m3 = re.search(r"r8d, 0x([0-9a-f]+)", line)
        if m3 and name:
            length = int(m3.group(1), 16)
            break
    if not name:
        print(f"{addr}: no class-name LEA found")
        continue
    ok = length == len(name)
    print(f"{addr}: name={name!r} len_op={length} strlen={len(name)} {'OK' if ok else 'MISMATCH'}")
    if ok:
        sym = f"rdsdk_register_{name}"
        try:
            m.call("bn_symbol_define", {"symbol": addr, "name": sym})
            print(f"   -> {sym}")
        except Exception as exc:
            print(f"   define failed: {str(exc)[:90]}")

print("\n--- fixes ---")
for addr, name in FIXES:
    old = None
    info = m.call("bn_function_info", {"function": addr})
    for line in info.splitlines():
        if "| Name |" in line:
            old = line.split("|")[2].strip()
    if old and old != name:
        try:
            m.call("bn_symbol_rename", {"symbol": old, "newName": name})
            print(f"{addr}: {old} -> {name}")
        except Exception as exc:
            print(f"{addr}: rename failed {str(exc)[:90]}")
    else:
        print(f"{addr}: already {name}")
