# Small aggregation/analysis pass over the two probe outputs.
# Usage: python -I docs\anno117\scripts\rda_descriptor_aggregate.py

import csv
import json
import os
import struct

BASE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "audit")
GAME = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\maindata"
HEADER, FIRST_POS, DESC, ENTRY, PATH = 792, 784, 32, 560, 520
DS = struct.Struct("<IIQQQ")

with open(os.path.join(BASE, "rda-descriptor-chain.json"), encoding="utf-8") as fh:
    probe = json.load(fh)

rows = probe["archives"]
blocks_hist = {}
for r in rows:
    blocks_hist[r["blocks"]] = blocks_hist.get(r["blocks"], 0) + 1

out = {
    "archives": len(rows),
    "blocks_hist": dict(sorted(blocks_hist.items())),
    "archives_one_block": sum(1 for r in rows if r["blocks"] == 1),
    "archives_multi_block": sum(1 for r in rows if r["blocks"] > 1),
    "first_desc_792": sum(1 for r in rows if r["first_desc"] == 792),
    "first_desc_gt_792": sum(1 for r in rows if r["first_desc"] > 792),
    "blocks_min": min(r["blocks"] for r in rows),
    "blocks_max": max(r["blocks"] for r in rows),
    "entries_raw": sum(r["entries_raw"] for r in rows),
    "entries_live_sized": sum(r["entries_live"] for r in rows),
    "entries_in_live_blocks": sum(r["entries_raw"] for r in rows)
                               - sum(v for k, v in probe["total"]["flag_hist"].items() if int(k) & 8),
    "tombstone_blocks": sum(v for k, v in probe["total"]["flag_hist"].items() if int(k) & 8),
    "empty_blocks": sum(r["empty_blocks"] for r in rows),
    "member_bytes": sum(r["member_bytes"] for r in rows),
    "padding_bytes": sum(r["padding_bytes"] for r in rows),
    "dir_bytes": sum(r["dir_bytes"] for r in rows),
    "desc_bytes": sum(r["desc_bytes"] for r in rows),
    "header_bytes": HEADER * len(rows),
    "size_sum": sum(r["bytes"] for r in rows),
    "budget_delta_all": [r["budget_delta"] for r in rows if r["budget_delta"] != 0],
    "chain_end_ok": sum(1 for r in rows if r["chain_end_ok"]),
    "zero_length_entries_total": sum(r["zero_length_entries"] for r in rows),
    "csize_range": [min(r["csize_min"] for r in rows), max(r["csize_max"] for r in rows)],
    "usize_range": [min(r["usize_min"] for r in rows), max(r["usize_max"] for r in rows)],
    "next_range": [min(r["next_min"] for r in rows), max(r["next_max"] for r in rows)],
    "blocks_with_count_zero": sum(r["empty_blocks"] for r in rows),
}

# Where do u64 descriptor fields other than +0x18 land inside the block's own member region?
print(json.dumps(out, indent=1))
with open(os.path.join(BASE, "rda-descriptor-aggregate.json"), "w", encoding="utf-8") as fh:
    json.dump(out, fh, indent=1)
