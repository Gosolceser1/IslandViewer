# One event's complete binding set, headless: every shader stage's constant blocks (with their
# values), SRVs, UAVs and the render targets.
#
#   $env:RD_CAPTURE = "<capture.rdc>"
#   $env:RD_EVENT   = "9801"           # may be a comma list
#   $env:RD_OUT     = "<dir>"          # optional, defaults to the capture's folder
#   "C:/Program Files/RenderDoc/qrenderdoc.exe" --python tools/rdc/rd_event.py
#
# Writes <dir>/<capture>.event-<id>.json (one per event) and <dir>/<capture>.events.log.
#
# This is the cross-reference tool: the exe says which constant a function writes, the capture says
# which value reached which register on which pipeline. Neither is used alone.
import json, os, traceback
import renderdoc as rd

CAP = os.environ["RD_CAPTURE"]
EVENTS = [int(x) for x in os.environ.get("RD_EVENT", "").split(",") if x.strip()]
OUTDIR = os.environ.get("RD_OUT") or os.path.dirname(CAP)
os.makedirs(OUTDIR, exist_ok=True)
STEM = os.path.join(OUTDIR, os.path.basename(CAP))
LOG = open(STEM + ".events.log", "a", encoding="utf-8")


def say(*a):
    LOG.write(" ".join(str(x) for x in a) + "\n")
    LOG.flush()


def vals(v):
    if len(v.members):
        return {m.name: vals(m) for m in v.members}
    n = max(1, v.rows * v.columns)
    if v.type in (rd.VarType.UInt, rd.VarType.Bool):
        return list(v.value.u32v[:n])
    if v.type == rd.VarType.SInt:
        return list(v.value.s32v[:n])
    return [round(x, 7) for x in v.value.f32v[:n]]


STAGES = [rd.ShaderStage.Vertex, rd.ShaderStage.Hull, rd.ShaderStage.Domain,
          rd.ShaderStage.Geometry, rd.ShaderStage.Pixel, rd.ShaderStage.Compute]
STAGE_KEY = {rd.ShaderStage.Vertex: "vs", rd.ShaderStage.Hull: "hs", rd.ShaderStage.Domain: "ds",
             rd.ShaderStage.Geometry: "gs", rd.ShaderStage.Pixel: "ps", rd.ShaderStage.Compute: "cs"}


def walk(acts):
    for a in acts:
        yield a
        yield from walk(a.children)


try:
    cap = rd.OpenCaptureFile()
    say("open", cap.OpenFile(CAP, "", None))
    res, ctrl = cap.OpenCapture(rd.ReplayOptions(), None)
    say("replay", res)
    names = {}
    for r in ctrl.GetResources():
        try:
            names[r.resourceId] = ctrl.GetResourceDescription(r.resourceId).name or ""
        except Exception:
            names[r.resourceId] = ""
    textures = {t.resourceId: t for t in ctrl.GetTextures()}
    by_id = {a.eventId: a for a in walk(ctrl.GetRootActions())}

    def describe(rid):
        d = {"id": int(rid), "name": names.get(rid, "")}
        t = textures.get(rid)
        if t is not None:
            d.update({"w": t.width, "h": t.height, "depth": t.depth, "array": t.arraysize,
                      "mips": t.mips, "samples": t.msSamp, "format": str(t.format.Name()),
                      "dim": str(t.type).split(".")[-1]})
        return d

    for eid in EVENTS:
        say("at", eid)
        ctrl.SetFrameEvent(eid, True)
        pipe = ctrl.GetPipelineState()
        sf = ctrl.GetStructuredFile()
        act = by_id.get(eid)
        doc = {"event": eid, "call": act.GetName(sf) if act else "",
               "dispatch": list(act.dispatchDimension) if act else [],
               "indices": act.numIndices if act else 0,
               "instances": act.numInstances if act else 0,
               "stages": {}}
        refls = {s: pipe.GetShaderReflection(s) for s in STAGES}
        cbs = {s: {} for s in STAGES}
        for s in STAGES:
            if refls[s] is None:
                continue
            doc["stages"][STAGE_KEY[s]] = {
                "shader": int(refls[s].resourceId),
                "entry": pipe.GetShaderEntryPoint(s),
                "cbuffers": {}, "srvs": [], "uavs": [],
            }
            obj = pipe.GetComputePipelineObject() if s == rd.ShaderStage.Compute else pipe.GetGraphicsPipelineObject()
            for i, cb in enumerate(refls[s].constantBlocks):
                b = pipe.GetConstantBlock(s, i, 0)
                d = b.descriptor if hasattr(b, "descriptor") else b
                item = {"buffer": describe(d.resource), "off": d.byteOffset, "size": d.byteSize}
                try:
                    vs = ctrl.GetCBufferVariableContents(obj, refls[s].resourceId, s,
                                                         doc["stages"][STAGE_KEY[s]]["entry"], i,
                                                         d.resource, d.byteOffset, d.byteSize)
                    item["values"] = {v.name: vals(v) for v in vs}
                except Exception as e:
                    item["valuesError"] = repr(e)
                doc["stages"][STAGE_KEY[s]]["cbuffers"][cb.name] = item
        for used in pipe.GetAllUsedDescriptors(True):
            acc, desc = used.access, used.descriptor
            s = acc.stage
            if s not in doc["stages"]:
                continue
            cat = rd.CategoryForDescriptorType(acc.type)
            stage = doc["stages"][STAGE_KEY[s]]
            if cat == rd.DescriptorCategory.ConstantBlock:
                continue  # already captured with values
            if cat == rd.DescriptorCategory.ReadOnlyResource:
                r = refls[s].readOnlyResources[acc.index]
                stage["srvs"].append({"name": r.name, "space": r.fixedBindSetOrSpace,
                                      "register": r.fixedBindNumber + acc.arrayElement,
                                      "viewFormat": str(desc.format.Name()),
                                      "firstMip": desc.firstMip, "numMips": desc.numMips,
                                      "res": describe(desc.resource)})
            elif cat == rd.DescriptorCategory.ReadWriteResource:
                r = refls[s].readWriteResources[acc.index]
                stage["uavs"].append({"name": r.name, "space": r.fixedBindSetOrSpace,
                                      "register": r.fixedBindNumber + acc.arrayElement,
                                      "viewFormat": str(desc.format.Name()),
                                      "firstMip": desc.firstMip, "numMips": desc.numMips,
                                      "res": describe(desc.resource)})
        try:
            doc["targets"] = [describe(o.resource) for o in pipe.GetOutputTargets() if int(o.resource) != 0]
            depth = pipe.GetDepthTarget().resource
            doc["depth"] = describe(depth) if int(depth) != 0 else None
        except Exception as e:
            say("targets", eid, repr(e))
        path = "%s.event-%d.json" % (STEM, eid)
        json.dump(doc, open(path, "w", encoding="utf-8"), indent=1)
        say("wrote", path)
    say("done")
    ctrl.Shutdown()
    cap.Shutdown()
except Exception:
    say(traceback.format_exc())
LOG.close()
os._exit(0)
