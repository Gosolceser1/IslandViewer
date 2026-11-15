"""Recover the water blocks that a single-frame replay never showed, from the captures we already have.

`rd_extract.py` wrote `<capture>.blocks.jsonl` for two frames in an earlier session: one JSON object
per distinct constant block binding, keyed by `shader|block|buffer|offset`, carrying the `event` and
the block's **full named values**. Those files contain five water blocks that the one frame I replayed
(`frame12456`) never bound:

    cbInlandWater  cbWaterReflection  cbWaterPhysicalWaves  cbFFTPerCall  cbOceanFFTPerCall

So the "never seen bound" claim in WATER-POPULATION §3 is true only of that one frame. This script
reads the two existing extractions and prints every distinct value set, with the events and the draw
call that used it. No replay, no capture tool.

    python recover-missing-water-blocks.py <capture-dir>
"""
import collections
import json
import os
import sys

WANT = {
    "cbInlandWater", "cbWaterReflection", "cbWaterPhysicalWaves", "cbFFTPerCall",
    "cbOceanFFTPerCall", "cbWater", "cbOceanFFT", "cbWaterEffects",
}
DIR = sys.argv[1] if len(sys.argv) > 1 else r"C:\Users\vadim\Desktop\anno-editor-trunk\work\captures"


def calls(path):
    """event -> (call name, indices, dispatch dims) from the matching draws.jsonl."""
    out = {}
    if not os.path.exists(path):
        return out
    for line in open(path, encoding="utf-8", errors="replace"):
        try:
            d = json.loads(line)
        except Exception:
            continue
        out[d["event"]] = (d.get("call", ""), d.get("indices", 0), tuple(d.get("dispatch", [0, 0, 0])))
    return out


for name in sorted(os.listdir(DIR)):
    if not name.endswith(".blocks.jsonl"):
        continue
    base = name[: -len(".blocks.jsonl")]
    drawn = calls(os.path.join(DIR, base + ".draws.jsonl"))
    found = collections.defaultdict(lambda: collections.defaultdict(list))
    for line in open(os.path.join(DIR, name), encoding="utf-8", errors="replace"):
        try:
            d = json.loads(line)
        except Exception:
            continue
        block = d.get("block")
        if block not in WANT:
            continue
        signature = json.dumps(d.get("values", {}), sort_keys=True)
        found[block][signature].append(d.get("event"))

    if not found:
        continue
    print("== %s" % base)
    for block in sorted(found):
        print("  %s  (%d distinct value set(s))" % (block, len(found[block])))
        for signature, events in sorted(found[block].items(), key=lambda kv: -len(kv[1])):
            first = events[0]
            call, indices, dispatch = drawn.get(first, ("?", 0, (0, 0, 0)))
            print("    %d event(s), first %d  %s  indices=%d dispatch=%s" % (len(events), first, call, indices, dispatch))
            values = json.loads(signature)
            for field in sorted(values):
                print("       %-28s %s" % (field, json.dumps(values[field], separators=(",", ":"))[:150]))
    print()
