# Water-only extraction from a RenderDoc capture, headless.
#
#   $env:RD_CAPTURE = "<capture.rdc>"
#   qrenderdoc.exe --python tools/capture/rd_water.py
#
# Writes next to the capture:
#   <capture>.water.jsonl        one JSON object per water *event*: event, call, targets, the full
#                                named values of every water constant block bound there, and which
#                                water resource put the event on the list
#   <capture>.water.textures.json every water-named texture with format/size/mips
#   <capture>.water.log          progress, one line per event before it is touched, errors, "done"
#
# Why event selection by resource usage: replaying every action of a 700 MB capture and calling
# SetFrameEvent on each stalled after 10 events in the first attempt. GetUsage() answers "which
# events touch this texture" without moving the frame event, so only the water events are replayed.
import json, os, traceback
import renderdoc as rd

CAP = os.environ["RD_CAPTURE"]
_OUTDIR = os.environ.get("RD_OUT") or os.path.dirname(CAP)
os.makedirs(_OUTDIR, exist_ok=True)
STEM = os.path.join(_OUTDIR, os.path.basename(CAP))
OUT, LOG, TEX = STEM + ".water.jsonl", STEM + ".water.log", STEM + ".water.textures.json"

WANT_BLOCKS = {
    "cbWater", "cbWaterEffects", "cbWaterPhysicalWaves", "cbWaterReflection",
    "cbOceanFFT", "cbOceanFFTPerCall", "cbFFTPerCall", "cbInlandWater",
}
STAGES = [rd.ShaderStage.Vertex, rd.ShaderStage.Hull, rd.ShaderStage.Domain,
          rd.ShaderStage.Pixel, rd.ShaderStage.Compute]


def is_water(name):
    low = (name or "").lower()
    return any(t in low for t in ("water", "ocean", "fft", "wave", "foam", "shore", "reflection"))


log = open(LOG, "a", encoding="utf-8")
def say(*a):
    log.write(" ".join(str(x) for x in a) + "\n"); log.flush()

def vals(v):
    if len(v.members):
        return {m.name: vals(m) for m in v.members}
    n = max(1, v.rows * v.columns)
    if v.type in (rd.VarType.UInt, rd.VarType.Bool):
        return list(v.value.u32v[:n])
    if v.type == rd.VarType.SInt:
        return list(v.value.s32v[:n])
    return [round(x, 7) for x in v.value.f32v[:n]]

try:
    cap = rd.OpenCaptureFile()
    say("open", cap.OpenFile(CAP, "", None))
    res, ctrl = cap.OpenCapture(rd.ReplayOptions(), None)
    say("replay", res)
    # Friendly names live on the resource *description*, not on ActionDescription/ResourceDescription
    # lists: this is the same call named_dump.py used to attribute textures by slot name.
    names = {}
    for r in ctrl.GetResources():
        try:
            names[r.resourceId] = ctrl.GetResourceDescription(r.resourceId).name or ""
        except Exception:
            names[r.resourceId] = ""
    textures = [t for t in ctrl.GetTextures() if is_water(names.get(t.resourceId, ""))]
    say("water textures", len(textures))
    json.dump({"driver": cap.DriverName(),
               "textures": [{"id": str(t.resourceId), "name": names.get(t.resourceId, ""),
                             "w": t.width, "h": t.height, "array": t.arraysize, "mips": t.mips,
                             "format": str(t.format.Name())} for t in textures]},
              open(TEX, "w"), indent=1)

    # Events that touch a water texture, and why. A usage of Unused means the resource was not
    # tracked at load time, so it contributes nothing (documented in the python API reference).
    events, why = set(), {}
    for t in textures:
        try:
            for u in ctrl.GetUsage(t.resourceId):
                if u.usage == rd.ResourceUsage.Unused:
                    continue
                events.add(u.eventId)
                why.setdefault(u.eventId, []).append("%s:%s" % (names.get(t.resourceId, ""), str(u.usage).split(".")[-1]))
        except Exception as e:
            say("usage", t.resourceId, repr(e))
    ordered = sorted(events)

    # The name-based selection can be empty (a big capture names only some resources), so every
    # dispatch and every action whose API name mentions water is added: the FFT chain is a set of
    # dispatches, and a water draw is worth a SetFrameEvent even if its targets are unnamed.
    def walk(acts):
        for a in acts:
            if a.flags & (rd.ActionFlags.Drawcall | rd.ActionFlags.Dispatch):
                yield a
            yield from walk(a.children)

    extra = 0
    action_by_id = {}
    for a in walk(ctrl.GetRootActions()):
        action_by_id[a.eventId] = a
        nm = ""
        try:
            nm = a.GetName(ctrl.GetStructuredFile()) or ""
        except Exception:
            pass
        if (a.flags & (rd.ActionFlags.Drawcall | rd.ActionFlags.Dispatch)) or is_water(nm):
            if a.eventId not in events:
                events.add(a.eventId)
                why.setdefault(a.eventId, []).append("action")
                extra += 1
    ordered = sorted(events)
    say("candidate events", len(ordered), "(+%d dispatch/name)" % extra)

    # Resumable: one action of a big capture can take minutes to replay, so each event is logged
    # before it is touched, events already in the output are skipped on the next run, and RD_SKIP
    # can name an event to leave out. The first attempt, without this, stalled after 10 events and
    # lost the run.
    done = set()
    if os.path.exists(OUT):
        for line in open(OUT, encoding="utf-8"):
            try:
                done.add(json.loads(line)["event"])
            except Exception:
                pass
    skip = set(int(x) for x in os.environ.get("RD_SKIP", "").split(",") if x)
    ordered = [e for e in ordered if e not in done and e not in skip]
    say("remaining", len(ordered), "done", len(done), "skipped", len(skip))

    df = open(OUT, "a", encoding="utf-8")
    hits = 0
    for eid in ordered:
        say("at", eid)
        try:
            ctrl.SetFrameEvent(eid, True)
            pipe = ctrl.GetPipelineState()
            sf = ctrl.GetStructuredFile()
            act = action_by_id.get(eid)
            blocks = {}
            for st in STAGES:
                refl = pipe.GetShaderReflection(st)
                if refl is None:
                    continue
                obj = pipe.GetComputePipelineObject() if st == rd.ShaderStage.Compute else pipe.GetGraphicsPipelineObject()
                for i, cb in enumerate(refl.constantBlocks):
                    if cb.name not in WANT_BLOCKS:
                        continue
                    b = pipe.GetConstantBlock(st, i, 0)
                    d = b.descriptor if hasattr(b, "descriptor") else b
                    vs = ctrl.GetCBufferVariableContents(obj, refl.resourceId, st, pipe.GetShaderEntryPoint(st),
                                                         i, d.resource, d.byteOffset, d.byteSize)
                    blocks["%s.%s" % (str(st).split(".")[-1], cb.name)] = {v.name: vals(v) for v in vs}
            row = {"event": eid, "call": act.GetName(sf) if act else "",
                   "indices": act.numIndices if act else 0, "instances": act.numInstances if act else 0,
                   "dispatch": list(act.dispatchDimension) if act else [0, 0, 0],
                   "because": why.get(eid, []), "blocks": blocks}
            try:
                outs = pipe.GetOutputTargets()
                row["targets"] = [{"name": names.get(o.resource if hasattr(o, "resource") else o.resourceId, ""),
                                   "format": str(o.format.Name()) if hasattr(o, "format") else ""}
                                  for o in outs]
            except Exception as e:
                say("targets", eid, repr(e))
            df.write(json.dumps(row) + "\n"); df.flush()
            if blocks:
                hits += 1
        except Exception as e:
            say("event", eid, repr(e))
    df.close()
    say("water blocks captured on", hits, "of", len(ordered), "event(s)")
    say("done")
    ctrl.Shutdown(); cap.Shutdown()
except Exception:
    say(traceback.format_exc())
log.close()
os._exit(0)
