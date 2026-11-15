"""Per-field summary of every water constant block found in the two existing capture extractions.

For each block: how many bindings, how many distinct value sets, and for each field the distinct
values (or, when there are many, the count plus min/max). This is the compact form the report needs;
`recover-missing-water-blocks.py` prints the full per-event detail.
"""
import collections
import json
import os
import sys

WANT = {"cbInlandWater", "cbWaterReflection", "cbWaterPhysicalWaves", "cbFFTPerCall",
        "cbOceanFFTPerCall", "cbWater", "cbOceanFFT", "cbWaterEffects"}
DIR = sys.argv[1] if len(sys.argv) > 1 else r"C:\Users\vadim\Desktop\anno-editor-trunk\work\captures"
MAX_SHOW = 6


def flatten(values, prefix=""):
    out = {}
    for k, v in values.items():
        name = prefix + k
        if isinstance(v, dict):
            out.update(flatten(v, name + "."))
        else:
            out[name] = v
    return out


for name in sorted(n for n in os.listdir(DIR) if n.endswith(".blocks.jsonl")):
    per_block = collections.defaultdict(lambda: {"bindings": 0, "signatures": set(),
                                                 "fields": collections.defaultdict(list)})
    for line in open(os.path.join(DIR, name), encoding="utf-8", errors="replace"):
        try:
            d = json.loads(line)
        except Exception:
            continue
        block = d.get("block")
        if block not in WANT:
            continue
        flat = flatten(d.get("values", {}))
        sig = json.dumps(flat, sort_keys=True)
        e = per_block[block]
        e["bindings"] += 1
        e["signatures"].add(sig)
        for field, value in flat.items():
            e["fields"][field].append(value)

    if not per_block:
        continue
    print("== %s" % name[: -len(".blocks.jsonl")])
    for block in sorted(per_block):
        e = per_block[block]
        print("  %-24s %4d binding(s)  %3d distinct set(s)" % (block, e["bindings"], len(e["signatures"])))
        for field in sorted(e["fields"]):
            values = e["fields"][field]
            uniq = []
            for v in values:
                key = json.dumps(v, sort_keys=True)
                if key not in [json.dumps(u, sort_keys=True) for u in uniq]:
                    uniq.append(v)
            if len(uniq) <= MAX_SHOW:
                shown = " | ".join(json.dumps(u, separators=(",", ":")) for u in uniq)
            else:
                numeric = [u for u in uniq if isinstance(u, (int, float))]
                if numeric and len(numeric) == len(uniq):
                    shown = "%d distinct: %s .. %s" % (len(uniq), min(numeric), max(numeric))
                else:
                    shown = "%d distinct (first: %s)" % (len(uniq), json.dumps(uniq[0], separators=(",", ":")))
            print("      %-30s %s" % (field, shown[:170]))
    print()
