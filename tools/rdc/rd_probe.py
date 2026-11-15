# API probe: print the shape of the objects the pipeline-state API returns for one event.
#   RD_CAPTURE=<rdc> RD_EVENT=<id> qrenderdoc.exe --python tools/rdc/rd_probe.py
import os, json
import renderdoc as rd

CAP = os.environ["RD_CAPTURE"]
EV = int(os.environ.get("RD_EVENT", "0"))
OUT = os.environ.get("RD_OUT") or os.path.dirname(CAP)
LOG = open(os.path.join(OUT, "probe.log"), "w", encoding="utf-8")


def say(*a):
    LOG.write(" ".join(str(x) for x in a) + "\n")
    LOG.flush()


try:
    cap = rd.OpenCaptureFile()
    cap.OpenFile(CAP, "", None)
    res, ctrl = cap.OpenCapture(rd.ReplayOptions(), None)
    ctrl.SetFrameEvent(EV, True)
    pipe = ctrl.GetPipelineState()
    for st in (rd.ShaderStage.Pixel, rd.ShaderStage.Compute):
        refl = pipe.GetShaderReflection(st)
        if refl is None:
            continue
        say("stage", st, "readonly count", len(refl.readOnlyResources),
            "rw", len(refl.readWriteResources))
        ro = pipe.GetReadOnlyResources(st)
        say("  GetReadOnlyResources ->", len(ro))
        if ro:
            say("  first type", type(ro[0]), "attrs", [a for a in dir(ro[0]) if not a.startswith("_")])
        rw = pipe.GetReadWriteResources(st)
        say("  GetReadWriteResources ->", len(rw))
        if rw:
            say("  first type", type(rw[0]), "attrs", [a for a in dir(rw[0]) if not a.startswith("_")])
        for i, r in enumerate(refl.readOnlyResources[:40]):
            say("  refl ro", i, r.name, "bind", r.fixedBindNumber, "space", r.fixedBindSetOrSpace,
                "array", r.bindArraySize, "type", r.descriptorType)
        used = pipe.GetAllUsedDescriptors(True)
        say("  GetAllUsedDescriptors ->", len(used))
        accs = {}
        for u in used:
            t = str(u.access.type).split(".")[-1]
            accs[t] = accs.get(t, 0) + 1
        say("  access types", json.dumps(accs))
    ctrl.Shutdown()
    cap.Shutdown()
except Exception:
    import traceback
    say(traceback.format_exc())
LOG.close()
os._exit(0)
