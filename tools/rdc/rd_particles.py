# Particle draws from a RenderDoc capture, headless.
#
#   $env:RD_CAPTURE = "<capture.rdc>"
#   & "C:\Program Files\RenderDoc\qrenderdoc.exe" --python tools\rdc\rd_particles.py
#
# Writes <capture>.particles.jsonl: one object per candidate draw with
#   event, topology, numIndices, numInstances, entry points, the named values of every
#   constant block whose name contains "Particle", and the bound output targets.
#
# Selection: the engine's particle technique is one quad (6 vertices, no index buffer) drawn
# `ParticleCount` times, so a particle draw is `numIndices == 6 and numInstances > 1`
# (particle.fx:737-784). That is a cheap prefilter over the action list; grading the shader entry
# point confirms it. Replaying every action of a 2.4 GB capture is not affordable, so only the
# prefiltered events get a SetFrameEvent.
#
# RD_EVENT=1,2 forces extra events (comma list) when a targeted look is needed.
import json, os, traceback
import renderdoc as rd

CAP = os.environ["RD_CAPTURE"]
_OUTDIR = os.environ.get("RD_OUT") or os.path.dirname(CAP)
os.makedirs(_OUTDIR, exist_ok=True)
STEM = os.path.join(_OUTDIR, os.path.basename(CAP))
OUT, LOG = STEM + ".particles.jsonl", STEM + ".particles.log"

STAGES = [rd.ShaderStage.Vertex, rd.ShaderStage.Hull, rd.ShaderStage.Domain, rd.ShaderStage.Pixel]

log = open(LOG, "a", encoding="utf-8")


def say(*a):
    log.write(" ".join(str(x) for x in a) + "\n")
    log.flush()


def vals(v):
    if len(v.members):
        return {m.name: vals(m) for m in v.members}
    n = max(1, v.rows * v.columns)
    if v.type in (rd.VarType.UInt, rd.VarType.Bool):
        return list(v.value.u32v[:n])
    if v.type == rd.VarType.SInt:
        return list(v.value.s32v[:n])
    return [round(x, 7) for x in v.value.f32v[:n]]


def walk(acts):
    for a in acts:
        if a.flags & (rd.ActionFlags.Drawcall | rd.ActionFlags.Dispatch):
            yield a
        yield from walk(a.children)


try:
    cap = rd.OpenCaptureFile()
    say("open", cap.OpenFile(CAP, "", None))
    res, ctrl = cap.OpenCapture(rd.ReplayOptions(), None)
    say("replay", res)

    forced = set(int(x) for x in os.environ.get("RD_EVENT", "").split(",") if x)
    actions = [a for a in walk(ctrl.GetRootActions())
               if (a.flags & rd.ActionFlags.Drawcall) and (a.numIndices == 6 and a.numInstances > 1)]
    by_id = {a.eventId: a for a in actions}
    say("prefiltered quad-instance draws", len(actions))
    for eid in forced:
        if eid not in by_id:
            by_id[eid] = None
    ordered = sorted(by_id)
    say("candidates", len(ordered))

    sf = ctrl.GetStructuredFile()
    df = open(OUT, "a", encoding="utf-8")
    hits = 0
    for eid in ordered:
        say("at", eid)
        try:
            ctrl.SetFrameEvent(eid, True)
            pipe = ctrl.GetPipelineState()
            act = by_id[eid]
            entries, blocks = {}, {}
            obj = pipe.GetGraphicsPipelineObject()
            for st in STAGES:
                refl = pipe.GetShaderReflection(st)
                if refl is None:
                    continue
                try:
                    entries[str(st).split(".")[-1]] = pipe.GetShaderEntryPoint(st)
                except Exception:
                    entries[str(st).split(".")[-1]] = ""
                for i, cb in enumerate(refl.constantBlocks):
                    if "particle" not in (cb.name or "").lower():
                        continue
                    b = pipe.GetConstantBlock(st, i, 0)
                    d = b.descriptor if hasattr(b, "descriptor") else b
                    vs = ctrl.GetCBufferVariableContents(obj, refl.resourceId, st, pipe.GetShaderEntryPoint(st),
                                                         i, d.resource, d.byteOffset, d.byteSize)
                    blocks["%s.%s" % (str(st).split(".")[-1], cb.name)] = {v.name: vals(v) for v in vs}
            row = {"event": eid,
                   "call": act.GetName(sf) if act else "",
                   "indices": act.numIndices if act else 0,
                   "instances": act.numInstances if act else 0,
                   "entry": entries,
                   "blocks": blocks}
            try:
                outs = pipe.GetOutputTargets()
                row["targets"] = [{"format": str(o.format.Name()) if hasattr(o, "format") else ""} for o in outs]
            except Exception as e:
                say("targets", eid, repr(e))
            df.write(json.dumps(row) + "\n")
            df.flush()
            if blocks:
                hits += 1
        except Exception as e:
            say("event", eid, repr(e))
    df.close()
    say("particle blocks captured on", hits, "of", len(ordered), "event(s)")
    say("done")
    ctrl.Shutdown()
    cap.Shutdown()
except Exception:
    say(traceback.format_exc())
log.close()
os._exit(0)
