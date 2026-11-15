"""Identify the three binding-plumbing helpers by the strings and metatable keys they load."""
import re
import sys

sys.path.insert(0, r"C:\Users\vadim\Desktop\IslandEditor-Old\tools\annore")
from bn_step import BnMcp

ADDRS = ["0x140e7d450", "0x140e7bef0", "0x140e7bb40", "0x140e7d8d0", "0x140e7bb40"]

m = BnMcp()
m.connect()
m.call("bn_binary_view_set_active", {"binaryView": "view_1"})

for addr in ADDRS:
    txt = m.call("bn_function_disassembly", {"function": addr, "limit": 900})
    lines = [l for l in txt.splitlines() if l.startswith("0x")]
    strs = sorted(set(re.findall(r'\{"([ -~]{2,40})"\}', txt)))
    datas = sorted(set(re.findall(r"data_([0-9a-f]+)", txt)))[:6]
    print(f"== {addr}  insns={len(lines)}")
    print(f"   strings: {strs[:10]}")
    print(f"   data   : {datas}")
