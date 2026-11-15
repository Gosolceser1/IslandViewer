"""Match each rdsdk registrar to its class name by requiring len(name) == the r8d immediate."""
import re
import sys

sys.path.insert(0, r"C:\Users\vadim\Desktop\IslandEditor-Old\tools\annore")
from bn_step import BnMcp

CANDS = ["0x1440ea750", "0x1440eabb0", "0x1440eb010", "0x1440eb470", "0x1440eb8d0", "0x1440ec190"]

m = BnMcp()
m.connect()
m.call("bn_binary_view_set_active", {"binaryView": "view_1"})

for addr in CANDS:
    txt = m.call("bn_function_disassembly", {"function": addr, "limit": 500})
    lines = [l for l in txt.splitlines() if l.startswith("0x")]
    names = []
    for i, line in enumerate(lines):
        mm = re.search(r'\{"([A-Za-z][A-Za-z0-9_]*)"\}', line)
        if mm:
            names.append((i, mm.group(1), line))
    lens = []
    for i, line in enumerate(lines):
        mm = re.search(r"r8d, 0x([0-9a-f]+)", line)
        if mm:
            lens.append((i, int(mm.group(1), 16)))
    match = None
    for ni, nm, _ in names:
        for li, lv in lens:
            if li > ni and li - ni <= 14 and lv == len(nm):
                match = nm
                break
        if match:
            break
    print(f"{addr}: class-name candidate = {match}")
    if match:
        try:
            m.call("bn_symbol_define", {"symbol": addr, "name": f"rdsdk_register_{match}"})
            print(f"   -> rdsdk_register_{match}")
        except Exception as exc:
            print(f"   define failed: {str(exc)[:90]}")
