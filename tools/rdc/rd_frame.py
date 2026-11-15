# Saves a capture's final presented image as PNG, headless:
#   set RD_CAPTURE=<capture.rdc>
#   qrenderdoc.exe --python tools/capture/rd_frame.py
# Writes <capture>.frame.png and <capture>.frame.log.
import os, traceback
import renderdoc as rd

CAP = os.environ["RD_CAPTURE"]
LOG = open(CAP + ".frame.log", "w")
def say(*a):
    LOG.write(" ".join(str(x) for x in a) + "\n"); LOG.flush()

def walk(acts, out):
    for a in acts:
        out.append(a)
        walk(a.children, out)

try:
    cap = rd.OpenCaptureFile(); cap.OpenFile(CAP, "", None)
    res, ctrl = cap.OpenCapture(rd.ReplayOptions(), None); say("replay", res)
    acts = []; walk(ctrl.GetRootActions(), acts)
    # The last present, else the last action.
    present = [a for a in acts if a.flags & rd.ActionFlags.Present]
    last = present[-1] if present else acts[-1]
    ctrl.SetFrameEvent(last.eventId, True)
    target = last.copyDestination if last.flags & rd.ActionFlags.Present else rd.ResourceId.Null()
    if target == rd.ResourceId.Null():
        outs = [o for o in ctrl.GetPipelineState().GetOutputTargets() if o.resource != rd.ResourceId.Null()]
        target = outs[0].resource if outs else rd.ResourceId.Null()
    # Fall back to the largest RGBA8 swapchain-like texture.
    if target == rd.ResourceId.Null():
        tex = sorted(ctrl.GetTextures(), key=lambda t: t.width * t.height, reverse=True)
        target = tex[0].resourceId
    say("event", last.eventId, "target", target)
    s = rd.TextureSave()
    s.resourceId = target
    s.destType = rd.FileType.PNG
    s.alpha = rd.AlphaMapping.Discard
    say("save", ctrl.SaveTexture(s, CAP + ".frame.png"))
    ctrl.Shutdown(); cap.Shutdown()
    say("done")
except Exception:
    say(traceback.format_exc())
LOG.close(); os._exit(0)
