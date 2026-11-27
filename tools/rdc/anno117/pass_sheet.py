"""Build the water pass sheet (CSV + console summary) from a finished dump.

  python pass_sheet2.py <out_dir> [--csv <path>]

Reads <out_dir>/events.jsonl (all actions), <out_dir>/water.jsonl (water events
with blocks) and <out_dir>/pipelines.json (pipeline state). Writes one row per
pass that contains at least one water event, in frame order:

  pass, first_eid, last_eid, events, draws, dispatches, pipelines,
  rt_formats, depth_format, cb_blocks, srv_names

Console prints the ordered sheet plus, per pass, the distinct constant blocks.
"""
import json
import os
import sys

out = sys.argv[1]
csv_path = None
if "--csv" in sys.argv:
    csv_path = sys.argv[sys.argv.index("--csv") + 1]
# Region of the capture set. Required for every row: an Anno 117 water value belongs to the region
# that was captured (ambient document), never to another one. Default is the 2026-11-15 set.
region = "celtic"
if "--region" in sys.argv:
    region = sys.argv[sys.argv.index("--region") + 1]

water = []
with open(os.path.join(out, "water.jsonl"), "r", encoding="utf-8", errors="replace") as f:
    for line in f:
        line = line.strip()
        if line:
            water.append(json.loads(line))
water.sort(key=lambda r: r["event"])
pipes = {}
pp = os.path.join(out, "pipelines.json")
if os.path.exists(pp):
    pipes = {int(k): v for k, v in json.load(open(pp)).items()}
allrows = []
with open(os.path.join(out, "events.jsonl"), "r", encoding="utf-8", errors="replace") as f:
    for line in f:
        line = line.strip()
        if line:
            allrows.append(json.loads(line))
allrows.sort(key=lambda r: r["event"])

groups = {}
order = []
for r in water:
    key = r["pass"]
    if key not in groups:
        groups[key] = []
        order.append(key)
    groups[key].append(r)

def fmt_of(pid):
    st = pipes.get(pid, {})
    tg = st.get("targets") or []
    return ",".join("%s:%s" % (t.get("id"), t.get("format")) for t in tg) or "none"

rows = []
for key in order:
    grp = groups[key]
    draws = sum(1 for r in grp if r["dispatch"] is None)
    disps = len(grp) - draws
    pids = sorted({r["pipeline"] for r in grp})
    cbs = sorted({c.split(".", 1)[-1] for r in grp for c in r["cbs"]})
    srvs = sorted({n for r in grp for _, n, _ in r["srv"]})
    rtf = sorted({fmt_of(r["pipeline"]) for r in grp})
    depth = grp[0]["depth"]
    rows.append(dict(pass_=key, first=grp[0]["event"], last=grp[-1]["event"], n=len(grp),
                     draws=draws, disps=disps, pipes=pids,
                     rt=" | ".join(rtf), depth=depth, cbs=cbs, srvs=srvs,
                     why=sorted({w for r in grp for w in r.get("why", [])})))

for r in rows:
    print("%6d..%-6d %4d ev (%4d draw %3d disp)  %s" % (r["first"], r["last"], r["n"], r["draws"], r["disps"], r["pass_"]))
    print("        cb: %s" % ", ".join(r["cbs"]))
    print("        rt: %s" % r["rt"])
    print("        srv(%d): %s" % (len(r["srvs"]), ", ".join(r["srvs"])[:260]))

if csv_path:
    import csv as _csv
    with open(csv_path, "w", newline="", encoding="utf-8") as f:
        w = _csv.writer(f)
        w.writerow(["region", "pass", "first_eid", "last_eid", "events", "draws", "dispatches",
                    "pipelines", "rt_formats", "depth_target", "cb_blocks", "srv_names", "why"])
        for r in rows:
            w.writerow([region, r["pass_"], r["first"], r["last"], r["n"], r["draws"], r["disps"],
                        ";".join(map(str, r["pipes"])), r["rt"], r["depth"],
                        ";".join(r["cbs"]), ";".join(r["srvs"]), ";".join(r["why"])])
    print("\nwrote", csv_path, "region", region)
