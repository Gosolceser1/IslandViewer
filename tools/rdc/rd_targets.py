"""Which render-target sets a capture draws into, without stepping the replay.

  RD_CAPTURE=<file.rdc> RD_OUT=<dir> qrenderdoc.exe --python tools/capture/rd_targets.py

For every distinct set of colour outputs (from the action list alone): the
targets' sizes and formats, how many draws use it, and the first and last
event. Fast way to tell whether a capture holds a pass at all (e.g. the
terrain bake: several small square targets at once). Also counts dispatches.
Output: RD_OUT/<capture name>.targets.log
"""
import os, collections, traceback
import renderdoc as rd

CAP = os.environ["RD_CAPTURE"]; OUT = os.environ["RD_OUT"]
os.makedirs(OUT, exist_ok=True)
LOG = open(os.path.join(OUT, os.path.basename(CAP) + ".targets.log"), "w")
def say(*a): LOG.write(" ".join(str(x) for x in a) + "\n"); LOG.flush()

try:
    cap = rd.OpenCaptureFile(); cap.OpenFile(CAP, "", None)
    res, ctrl = cap.OpenCapture(rd.ReplayOptions(), None); say("replay", res)
    tex = {int(t.resourceId): t for t in ctrl.GetTextures()}
    sets = collections.OrderedDict()
    dispatches = 0
    def walk(acts):
        global dispatches
        for a in acts:
            if a.flags & rd.ActionFlags.Dispatch:
                dispatches += 1
            if a.flags & rd.ActionFlags.Drawcall:
                key = tuple(int(o) for o in a.outputs if int(o) != 0) + (("d", int(a.depthOut)),)
                e = sets.setdefault(key, [0, a.eventId, a.eventId])
                e[0] += 1; e[2] = a.eventId
            walk(a.children)
    walk(ctrl.GetRootActions())
    say("dispatches", dispatches, "target sets", len(sets))
    for key, (n, first, last) in sets.items():
        desc = []
        for k in key:
            if isinstance(k, tuple):
                t = tex.get(k[1])
                desc.append("depth %s" % ("%dx%d %s" % (t.width, t.height, t.format.Name()) if t else "none"))
            else:
                t = tex.get(k)
                desc.append("%d: %dx%d[%d] %s" % (k, t.width, t.height, t.arraysize, t.format.Name()) if t else str(k))
        say("draws %5d events %6d..%6d | %s" % (n, first, last, " | ".join(desc)))
    say("done")
except Exception:
    say(traceback.format_exc())
os._exit(0)
