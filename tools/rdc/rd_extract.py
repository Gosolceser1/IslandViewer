# Full, crash-tolerant extraction of a RenderDoc capture, headless.
#
#   set RD_CAPTURE=<capture.rdc>   [RD_SKIP=eid,eid] [RD_LAST=eid: stop after this event]
#   qrenderdoc.exe --python tools/capture/rd_extract.py
#
# Writes next to the capture:
#   <capture>.draws.jsonl     one JSON object per draw/dispatch, appended as it
#                             goes (event, call, targets, per-stage shader id,
#                             constant blocks by reference, bound resources by
#                             name, counts; post-domain-shader vertex sample
#                             for tessellated draws)
#   <capture>.blocks.jsonl    each distinct constant block's full named values,
#                             once (key = shader id, block, buffer, offset)
#   <capture>.resources.json  every texture/buffer: name, size, format, mips
#   <capture>.extract.log     "at <eid>" before each draw, errors, "done"
# Re-running resumes after the last event already in draws.jsonl.
import json, os, struct, traceback
import renderdoc as rd

CAP = os.environ["RD_CAPTURE"]
SKIP = set(int(x) for x in os.environ.get("RD_SKIP", "").split(",") if x)
LAST = int(os.environ.get("RD_LAST", "0")) or None
DRAWS, BLOCKS, RES, LOG = CAP + ".draws.jsonl", CAP + ".blocks.jsonl", CAP + ".resources.json", CAP + ".extract.log"
STAGES = [rd.ShaderStage.Vertex, rd.ShaderStage.Hull, rd.ShaderStage.Domain, rd.ShaderStage.Pixel, rd.ShaderStage.Compute]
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

def walk(acts, out):
    for a in acts:
        if a.flags & (rd.ActionFlags.Drawcall | rd.ActionFlags.Dispatch):
            out.append(a)
        walk(a.children, out)

def done_events():
    s = set(); keys = set()
    if os.path.exists(DRAWS):
        for line in open(DRAWS, encoding="utf-8"):
            try: s.add(json.loads(line)["event"])
            except Exception: pass
    if os.path.exists(BLOCKS):
        for line in open(BLOCKS, encoding="utf-8"):
            try: keys.add(json.loads(line)["key"])
            except Exception: pass
    return s, keys

try:
    cap = rd.OpenCaptureFile(); say("open", cap.OpenFile(CAP, "", None))
    res, ctrl = cap.OpenCapture(rd.ReplayOptions(), None); say("replay", res)
    names = {r.resourceId: r.name for r in ctrl.GetResources()}
    if not os.path.exists(RES):
        tex = [{"id": str(t.resourceId), "name": names.get(t.resourceId, ""), "w": t.width, "h": t.height, "d": t.depth,
                "array": t.arraysize, "mips": t.mips, "format": str(t.format.Name()), "dim": str(t.type)} for t in ctrl.GetTextures()]
        bufs = [{"id": str(b.resourceId), "name": names.get(b.resourceId, ""), "bytes": b.length} for b in ctrl.GetBuffers()]
        json.dump({"textures": tex, "buffers": bufs}, open(RES, "w"), indent=0)
    sf = ctrl.GetStructuredFile()
    acts = []; walk(ctrl.GetRootActions(), acts); say("draws", len(acts))
    have, keys = done_events()
    df = open(DRAWS, "a", encoding="utf-8"); bf = open(BLOCKS, "a", encoding="utf-8")
    for a in acts:
        if a.eventId in have or a.eventId in SKIP:
            continue
        if LAST and a.eventId > LAST:
            break
        say("at", a.eventId)
        ctrl.SetFrameEvent(a.eventId, True)
        pipe = ctrl.GetPipelineState()
        row = {"event": a.eventId, "call": a.GetName(sf), "indices": a.numIndices, "instances": a.numInstances,
               "dispatch": list(a.dispatchDimension), "stages": {}}
        try:
            row["targets"] = [names.get(o.resource if hasattr(o, "resource") else o.resourceId, "") for o in pipe.GetOutputTargets()]
            dt = pipe.GetDepthTarget(); row["depth"] = names.get(dt.resource if hasattr(dt, "resource") else dt.resourceId, "")
        except Exception as e:
            say("targets", a.eventId, repr(e))
        for st in STAGES:
            refl = pipe.GetShaderReflection(st)
            if refl is None:
                continue
            sn = str(st).split(".")[-1]
            stage = {"shader": str(refl.resourceId), "blocks": {}, "resources": []}
            obj = pipe.GetComputePipelineObject() if st == rd.ShaderStage.Compute else pipe.GetGraphicsPipelineObject()
            for i, cb in enumerate(refl.constantBlocks):
                try:
                    b = pipe.GetConstantBlock(st, i, 0); d = b.descriptor if hasattr(b, "descriptor") else b
                    key = "%s|%s|%s|%d" % (refl.resourceId, cb.name, d.resource, d.byteOffset)
                    if key not in keys:
                        vs = ctrl.GetCBufferVariableContents(obj, refl.resourceId, st, pipe.GetShaderEntryPoint(st), i,
                                                             d.resource, d.byteOffset, d.byteSize)
                        bf.write(json.dumps({"key": key, "block": cb.name, "event": a.eventId,
                                             "values": {v.name: vals(v) for v in vs}}) + "\n"); bf.flush()
                        keys.add(key)
                    stage["blocks"][cb.name] = key
                except Exception as e:
                    say("cb", a.eventId, cb.name, repr(e))
            try:
                for k, r in enumerate(pipe.GetReadOnlyResources(st, True)):
                    rid = r.descriptor.resource if hasattr(r, "descriptor") else r.resources[0].resourceId
                    slot = refl.readOnlyResources[k].name if k < len(refl.readOnlyResources) else str(k)
                    stage["resources"].append([slot, names.get(rid, str(rid))])
            except Exception as e:
                say("ro", a.eventId, repr(e))
            row["stages"][sn] = stage
        if "Domain" in row["stages"]:
            try:
                post = ctrl.GetPostVSData(0, 0, rd.MeshDataStage.GSOut)
                row["post_ds"] = {"vertices": post.numIndices, "stride": post.vertexByteStride}
                if post.vertexByteStride:
                    n = min(post.numIndices, 512)
                    raw = ctrl.GetBufferData(post.vertexResourceId, post.vertexByteOffset, n * post.vertexByteStride)
                    row["post_ds"]["sample"] = [[round(x, 4) for x in struct.unpack_from("<4f", raw, k * post.vertexByteStride)]
                                                for k in range(n)]
            except Exception as e:
                say("post", a.eventId, repr(e))
        df.write(json.dumps(row) + "\n"); df.flush()
    say("done")
    ctrl.Shutdown(); cap.Shutdown()
except Exception:
    say(traceback.format_exc())
log.close(); os._exit(0)
