"""Which region is this water capture, and how far is the runtime block from the document?

Inputs:
  <capture>.water.jsonl   from tools/rd_water.py
  water-regions-1800.csv  from docs/anno1800/water/data

The engine's `cbWater.cWaterColorDeep/Shallow` are the only water colours a shader reads, so a
capture is matched to the document profile that is closest to them — both raw and after an
sRGB→linear conversion, because the documents are authored colours and the block's values are the
ones the shader uses (the conversion is a hypothesis, printed as a column, never assumed).

    python compare-water-captures.py <capture.water.jsonl> [more.jsonl ...]
"""
import csv
import json
import os
import sys

REGIONS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "water-regions-1800.csv")


def srgb_to_linear(x):
    return x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4


def triple(text):
    parts = [p for p in text.replace("|", " ").split() if p]
    out = []
    for i in range(0, len(parts) - 2, 3):
        out.append(tuple(float(v) for v in parts[i:i + 3]))
    return out


docs = []
for row in csv.DictReader(open(REGIONS, encoding="utf-8")):
    for deep in triple(row["waterDeep"]):
        for shallow in triple(row["waterShallow"]):
            docs.append({"region": row["region"], "name": row["ambientNames"], "deep": deep,
                         "shallow": shallow, "viewDepth": row["viewDepth"]})
# The region CSV keeps distinct values per column, so the cartesian product overstates the
# combinations; matching is per-triple so that does not affect the closest pair, only the label.

for path in sys.argv[1:]:
    rows = [json.loads(line) for line in open(path, encoding="utf-8") if line.strip()]
    samples = []
    for r in rows:
        for key, vals in r["blocks"].items():
            if key.endswith(".cbWater") and "cWaterColorDeep" in vals:
                samples.append((r["event"], key, tuple(vals["cWaterColorDeep"]), tuple(vals["cWaterColorShallow"])))
    print("== %s  (%d water actions, %d cbWater sample(s))" % (os.path.basename(path), len(rows), len(samples)))
    if not samples:
        print("   no cbWater values recorded")
        continue
    for event, key, deep, shallow in samples[:3]:
        print("   event %-6d %s" % (event, key))
        print("     deep    %s   shallow %s" % (["%.6f" % v for v in deep], ["%.6f" % v for v in shallow]))
        for mode, f in (("raw", lambda v: v), ("srgb->linear", srgb_to_linear)):
            sd = min(docs, key=lambda d: max(abs(f(a) - b) for a, b in zip(d["deep"], deep)))
            ss = min(docs, key=lambda d: max(abs(f(a) - b) for a, b in zip(d["shallow"], shallow)))
            ed = max(abs(f(a) - b) for a, b in zip(sd["deep"], deep))
            es = max(abs(f(a) - b) for a, b in zip(ss["shallow"], shallow))
            print("     %-12s deep    best %-12s %-32s max|Δ| %.6f" % (mode, sd["region"], sd["name"], ed))
            print("     %-12s shallow best %-12s %-32s max|Δ| %.6f" % (mode, ss["region"], ss["name"], es))
    print()
