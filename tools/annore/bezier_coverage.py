"""Coverage audit: which callees of the core BezierPath functions are not dumped?"""
import os
import re
import sys

sys.path.insert(0, r"C:\Users\vadim\Desktop\IslandEditor-Old\tools\annore")
from bn_step import BnMcp

CORE = ["0x1440e8370", "0x1440d2f70", "0x14227e3b0", "0x14227e2a0", "0x14227ebb0",
        "0x1440d6400", "0x14227e4c0", "0x14227f480", "0x14a3c4d40", "0x144bf4de0"]

dumped = set()
for folder in (r"docs\anno117\decompiled", r"docs\anno1800\decompiled"):
    for f in os.listdir(folder):
        m = re.search(r"0x([0-9a-f]{6,})", f)
        if m:
            dumped.add(int(m.group(1), 16))

m = BnMcp()
m.connect()
m.call("bn_binary_view_set_active", {"binaryView": "view_1"})

callees = {}
for fn in CORE:
    try:
        t = m.call("bn_function_callees", {"function": fn})
    except Exception:
        continue
    for line in t.splitlines():
        if not line.startswith("| 0x"):
            continue
        parts = [c.strip() for c in line.split("|")]
        if len(parts) < 4:
            continue
        tgt = parts[3].split(" ")[0] if parts[3] else ""
        if not tgt.startswith("0x"):
            continue
        callees.setdefault(int(tgt, 16), set()).add(fn)

missing = sorted(a for a in callees if a not in dumped)
print(f"dumped functions: {len(dumped)}")
print(f"distinct callees of core: {len(callees)}")
print(f"callees NOT dumped: {len(missing)}")
for a in missing:
    print(f"  0x{a:x}   called by {sorted(callees[a])[:2]}")
