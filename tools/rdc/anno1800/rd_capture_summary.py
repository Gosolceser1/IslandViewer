"""Summarise a capture: draw/dispatch counts, and every 2D texture at least 512 wide with its flags and samples."""
import os, traceback
import renderdoc as rd
CAP = os.environ["RD_CAPTURE"]; OUT = os.environ["RD_OUT"]
os.makedirs(OUT, exist_ok=True)
LOG = open(os.path.join(OUT, "summary.log"), "w")
def say(*a): LOG.write(" ".join(str(x) for x in a) + "\n"); LOG.flush()
def walk(actions):
    for a in actions:
        yield a
        yield from walk(a.children)
try:
    cap = rd.OpenCaptureFile(); cap.OpenFile(CAP, "", None)
    res, ctrl = cap.OpenCapture(rd.ReplayOptions(), None)
    sf = ctrl.GetStructuredFile()
    acts = list(walk(ctrl.GetRootActions()))
    draws = [a for a in acts if a.flags & rd.ActionFlags.Drawcall]
    disp = [a for a in acts if a.flags & rd.ActionFlags.Dispatch]
    say("actions", len(acts), "draws", len(draws), "dispatches", len(disp))
    for a in draws[:5] + draws[-5:]:
        say("draw", a.eventId, a.GetName(sf)[:80], "outputs", [str(o) for o in a.outputs if o != rd.ResourceId.Null()])
    for t in ctrl.GetTextures():
        if t.width >= 512 and t.dimension == 2:
            say("tex", str(t.resourceId), t.width, "x", t.height, "arr", t.arraysize, "ms", t.msSamp, str(t.format.Name()), str(t.creationFlags))
    ctrl.Shutdown(); cap.Shutdown()
except BaseException:
    say(traceback.format_exc())
os._exit(0)
