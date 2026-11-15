"""Batch-dump the complete decompilation of a list of functions, with a manifest."""
import os
import sys

sys.path.insert(0, r"C:\Users\vadim\Desktop\IslandEditor-Old\tools\annore")
from bn_step import BnMcp

VIEW = sys.argv[1]
OUTDIR = sys.argv[2]
ADDRS = sys.argv[3:]
LABELS = {
    "0x1440e8370": "bezier_reader",
    "0x1440d2f70": "bezier_script_binding",
    "0x143b3a010": "asset_schema_builder",
    "0x14272c2e0": "assign_default_profile",
    "0x14227e330": "addpoint_thunk",
    "0x14227e3b0": "addpoint_impl",
    "0x144bf4de0": "value_dispatch",
    "0x14227e2a0": "reset",
    "0x142280980": "reset_helper",
    "0x142280c80": "vector_grow",
    "0x14227ebb0": "addpoint_post",
    "0x14227e570": "addpoint_helper",
    "0x144bf4c90": "value_type3",
    "0x144bf4d70": "value_type5",
    "0x144bf3ce0": "value_convert",
    "0x144bf5410": "value_compare",
    "0x144be9730": "member_lookup_byname",
    "0x144be8a90": "member_fetch",
    "0x144be98c0": "method_register",
    "0x144bea080": "method_register2",
    "0x140e7d8d0": "resolve_member",
    "0x140e7d450": "resolve_helper",
    "0x140e7bef0": "resolve_helper2",
    "0x140e7bb40": "resolve_helper3",
    "0x140b940a0": "value_call",
    "0x140b93a00": "value_call2",
}

m = BnMcp()
m.connect()
m.call("bn_binary_view_set_active", {"binaryView": VIEW})
os.makedirs(OUTDIR, exist_ok=True)

manifest = []
for addr in ADDRS:
    label = LABELS.get(addr, "func")
    out = os.path.join(OUTDIR, f"bezier_{label}_{addr.replace('0x','0x')}.c")
    chunks = []
    offset = 0
    info_lines = 0
    while True:
        txt = m.call("bn_function_decompile", {"function": addr, "offset": offset, "limit": 200})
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
    lines = len(text.splitlines())
    manifest.append((addr, label, lines, os.path.basename(out)))
    print(f"{addr} {label:22s} {lines:5d} lines -> {os.path.basename(out)}", flush=True)

print("\nMANIFEST")
for addr, label, lines, name in manifest:
    print(f"| `{addr}` | {label} | {lines} | `{name}` |")
