"""Dump a function's complete decompilation (paginated) to a file.

Usage: python dump_full.py <view> <address> <outfile>
"""
import sys

sys.path.insert(0, r"C:\Users\vadim\Desktop\IslandEditor-Old\tools\annore")
from bn_step import BnMcp

view, address, out = sys.argv[1], sys.argv[2], sys.argv[3]
m = BnMcp()
m.connect()
m.call("bn_binary_view_set_active", {"binaryView": view})

chunks = []
offset = 0
while True:
    txt = m.call("bn_function_decompile", {"function": address, "offset": offset, "limit": 200})
    body = txt.split("````bn-pseudoc")[-1]
    chunks.append(body)
    nxt = None
    for line in txt.splitlines():
        if line.startswith("nextOffset:"):
            v = line.split(":", 1)[1].strip()
            nxt = None if v in ("null", "") else int(v)
    if nxt is None:
        break
    offset = nxt

text = "".join(chunks)
with open(out, "w", encoding="utf-8") as fh:
    fh.write(text)
print(f"{address}: {len(text.splitlines())} lines -> {out}")
