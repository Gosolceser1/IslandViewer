"""Anno 1800: list the draws whose pixel shader reads cbInlandWater (psRiver/psLake), with their outputs, and save
the final colour of the last inland draw's render target as PNG, so a river pixel can be picked for rd_debug_trace.

  RD_CAPTURE=<file.rdc> RD_OUT=<dir>  qrenderdoc.exe --python tools/rdc/anno1800/rd_find_inland.py
Writes RD_OUT/inland.log and RD_OUT/inland_target.png (the target after the last inland draw).
"""
import os, traceback
import renderdoc as rd

CAP = os.environ["RD_CAPTURE"]; OUT = os.environ["RD_OUT"]
os.makedirs(OUT, exist_ok=True)
LOG = open(os.path.join(OUT, "inland.log"), "w")
def say(*a): LOG.write(" ".join(str(x) for x in a) + "\n"); LOG.flush()

def walk(actions):
    for a in actions:
        yield a
        yield from walk(a.children)

try:
    cap = rd.OpenCaptureFile(); cap.OpenFile(CAP, "", None)
    res, ctrl = cap.OpenCapture(rd.ReplayOptions(), None)
    sf = ctrl.GetStructuredFile()
    hits = []
    for a in walk(ctrl.GetRootActions()):
        if not (a.flags & rd.ActionFlags.Drawcall):
            continue
        ctrl.SetFrameEvent(a.eventId, False)
        pipe = ctrl.GetPipelineState()
        refl = pipe.GetShaderReflection(rd.ShaderStage.Pixel)
        if refl is None:
            continue
        blocks = [cb.name for cb in refl.constantBlocks]
        if any("InlandWater" in b for b in blocks):
            outs = [str(o.resource) for o in pipe.GetOutputTargets() if o.resource != rd.ResourceId.Null()]
            hits.append((a.eventId, outs))
            say("inland draw", a.eventId, a.GetName(sf)[:60], "indices", a.numIndices, "instances", a.numInstances,
                "ps", str(refl.resourceId), "entry", refl.entryPoint, "blocks", ",".join(blocks), "targets", ",".join(outs),
                "srvs", ",".join(r.name for r in refl.readOnlyResources)[:400])
    say("total inland draws", len(hits))
    if hits:
        ev, outs = hits[-1]
        ctrl.SetFrameEvent(ev, True)
        pipe = ctrl.GetPipelineState()
        target = [o.resource for o in pipe.GetOutputTargets() if o.resource != rd.ResourceId.Null()][0]
        tex = [t for t in ctrl.GetTextures() if t.resourceId == target][0]
        say("target", str(target), tex.width, "x", tex.height, str(tex.format.Name()))
        save = rd.TextureSave(); save.resourceId = target; save.destType = rd.FileType.PNG
        save.alpha = rd.AlphaMapping.Discard
        ctrl.SaveTexture(save, os.path.join(OUT, "inland_target.png"))
        say("saved inland_target.png after event", ev)
    ctrl.Shutdown(); cap.Shutdown()
except Exception:
    say(traceback.format_exc())
os._exit(0)
