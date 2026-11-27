"""Read one pixel of every frame-sized texture at the end of a capture, and of the colour targets at chosen events, so
a pixel's value can be followed stage by stage (scene HDR -> post -> back buffer) and two captures compared.

  RD_CAPTURE=<file.rdc> RD_OUT=<dir> RD_PIXEL=x,y [RD_SIZE=w,h] [RD_EVENTS=e1,e2]  qrenderdoc.exe --python rd_pick_stages.py
Writes RD_OUT/stages.log.
"""
import os, traceback
import renderdoc as rd

CAP = os.environ["RD_CAPTURE"]; OUT = os.environ["RD_OUT"]
X, Y = (int(v) for v in os.environ["RD_PIXEL"].split(","))
SIZE = tuple(int(v) for v in os.environ["RD_SIZE"].split(",")) if os.environ.get("RD_SIZE") else None
EVENTS = [int(e) for e in os.environ.get("RD_EVENTS", "").split(",") if e]
os.makedirs(OUT, exist_ok=True)
LOG = open(os.path.join(OUT, "stages.log"), "w")
def say(*a): LOG.write(" ".join(str(x) for x in a) + "\n"); LOG.flush()

def walk(actions):
    for a in actions:
        yield a
        yield from walk(a.children)

try:
    cap = rd.OpenCaptureFile(); cap.OpenFile(CAP, "", None)
    res, ctrl = cap.OpenCapture(rd.ReplayOptions(), None)
    acts = list(walk(ctrl.GetRootActions()))
    last = acts[-1].eventId
    textures = ctrl.GetTextures()
    if SIZE is None:
        sw = max((t for t in textures if t.creationFlags & rd.TextureCategory.SwapBuffer), key=lambda t: t.width, default=None)
        SIZE = (sw.width, sw.height) if sw else (0, 0)
    say("pixel", X, Y, "size", SIZE, "last event", last, "actions", len(acts))
    def pick(t, ev):
        ctrl.SetFrameEvent(ev, True)
        v = ctrl.PickPixel(t.resourceId, X, Y, rd.Subresource(0, 0, 0), rd.CompType.Typeless)
        return [round(x, 5) for x in v.floatValue]
    for t in textures:
        if (t.width, t.height) == SIZE and t.dimension == 2 and not (t.creationFlags & rd.TextureCategory.DepthTarget):
            say("end", str(t.resourceId), str(t.format.Name()), str(t.creationFlags), pick(t, last))
    for ev in EVENTS:
        ctrl.SetFrameEvent(ev, True)
        for o in ctrl.GetPipelineState().GetOutputTargets():
            if o.resource != rd.ResourceId.Null():
                t = [x for x in textures if x.resourceId == o.resource][0]
                if X < t.width and Y < t.height:
                    say("event", ev, str(t.resourceId), str(t.format.Name()), pick(t, ev))
    ctrl.Shutdown(); cap.Shutdown()
except BaseException:
    say(traceback.format_exc())
os._exit(0)
