"""Find inland draws (pixel shader reads cbInlandWater) among the last RD_TAIL draws of a capture (fast on captures with
thousands of prop draws). Writes RD_OUT/inland_tail.log with each hit's event and output targets.

  RD_CAPTURE=<file.rdc> RD_OUT=<dir> [RD_TAIL=600]  qrenderdoc.exe --python rd_find_inland_tail.py
"""
import os, traceback
import renderdoc as rd

CAP = os.environ["RD_CAPTURE"]; OUT = os.environ["RD_OUT"]; TAIL = int(os.environ.get("RD_TAIL", "600"))
os.makedirs(OUT, exist_ok=True)
LOG = open(os.path.join(OUT, "inland_tail.log"), "w")
def say(*a): LOG.write(" ".join(str(x) for x in a) + "\n"); LOG.flush()
def walk(actions):
    for a in actions:
        yield a
        yield from walk(a.children)
try:
    cap = rd.OpenCaptureFile(); cap.OpenFile(CAP, "", None)
    res, ctrl = cap.OpenCapture(rd.ReplayOptions(), None)
    draws = [a for a in walk(ctrl.GetRootActions()) if a.flags & rd.ActionFlags.Drawcall]
    for a in draws[-TAIL:]:
        ctrl.SetFrameEvent(a.eventId, False)
        refl = ctrl.GetPipelineState().GetShaderReflection(rd.ShaderStage.Pixel)
        if refl is not None and any("InlandWater" in cb.name for cb in refl.constantBlocks):
            say("inland", a.eventId, "outputs", [str(o) for o in a.outputs if o != rd.ResourceId.Null()], "indices", a.numIndices)
    say("done", len(draws), "draws, tail", TAIL)
    ctrl.Shutdown(); cap.Shutdown()
except BaseException:
    say(traceback.format_exc())
os._exit(0)
