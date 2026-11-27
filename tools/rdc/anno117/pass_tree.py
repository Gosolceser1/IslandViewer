"""Ordered pass tree of one capture: every draw/dispatch with its pass path. No per-event replay.

  RD_CAPTURE=<file.rdc> RD_OUT=<dir> [RD_REGION=celtic]
  qrenderdoc.exe --python tools/rdc/anno117/pass_tree.py

Reads the action list only — no `SetFrameEvent`, no constant blocks — so it is the cheap structural
pass used to compare the water pass order and draw counts *across* a capture set. For values and
formats use the full extractor (`rd_water_117.py`) instead.

Writes <out>/pass_tree.csv: region, event, kind (draw|dispatch), indices, instances, dispatch_x/y/z,
pass. Prints a per-pass summary (count, first/last eid, draw/dispatch split).
"""
import csv
import json
import os

import renderdoc as rd

CAP = os.environ["RD_CAPTURE"]
OUT = os.environ["RD_OUT"]
REGION = os.environ.get("RD_REGION", "celtic")
os.makedirs(OUT, exist_ok=True)

cap = rd.OpenCaptureFile()
print("open", cap.OpenFile(CAP, "", None), flush=True)
res, ctrl = cap.OpenCapture(rd.ReplayOptions(), None)
print("replay", res, flush=True)

rows = []
def walk(acts, path):
    for a in acts:
        here = path + [a.GetName(ctrl.GetStructuredFile())]
        if a.flags & (rd.ActionFlags.Drawcall | rd.ActionFlags.Dispatch):
            disp = bool(a.flags & rd.ActionFlags.Dispatch)
            dim = tuple(a.dispatchDimension) if disp else ("", "", "")
            rows.append((a.eventId, "dispatch" if disp else "draw", a.numIndices, a.numInstances,
                         dim[0], dim[1], dim[2], " / ".join(here[:-1])))
        if len(a.children):
            walk(a.children, here)

walk(ctrl.GetRootActions(), [])
rows.sort()

csv_path = os.path.join(OUT, "pass_tree.csv")
with open(csv_path, "w", newline="", encoding="utf-8") as f:
    w = csv.writer(f)
    w.writerow(["region", "event", "kind", "indices", "instances", "dispatch_x", "dispatch_y",
                "dispatch_z", "pass"])
    for e, kind, idx, inst, dx, dy, dz, pas in rows:
        w.writerow([REGION, e, kind, idx, inst, dx, dy, dz, pas])

groups = {}
order = []
for e, kind, idx, inst, dx, dy, dz, pas in rows:
    if pas not in groups:
        groups[pas] = []
        order.append(pas)
    groups[pas].append((e, kind))

print("actions %d, passes %d -> %s" % (len(rows), len(order), csv_path), flush=True)
for pas in order:
    g = groups[pas]
    d = sum(1 for _, k in g if k == "draw")
    print("%6d..%-6d %4d (%4d draw %3d disp)  %s" % (g[0][0], g[-1][0], len(g), d, len(g) - d, pas))

ctrl.Shutdown()
cap.Shutdown()
os._exit(0)
