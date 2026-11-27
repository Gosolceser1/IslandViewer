"""Mine one Anno 117 water capture: the full marker/region tree with event ranges and draw/dispatch
counts, every draw inside the water markers, and - for one representative draw per water marker - the
complete bound state: PSO, shaders, constant blocks WITH VALUES, SRV/UAV bindings with the resources'
descriptions, render targets, depth target, input assembler buffers, and (small, CPU-written) vertex
and index buffer contents.

  RD_CAPTURE=<file.rdc> RD_OUT=<dir> qrenderdoc.exe --python tools/rdc/rd_inventory.py

Writes RD_OUT/<capture>.json, checked into docs/audit/captures117/. Event seeks are ascending, so the
replay is incremental; a 6 GB capture costs its open plus one replay per water marker.
"""
import os
import json
import bisect
import traceback
import renderdoc as rd

CAP = os.environ["RD_CAPTURE"]
OUT = os.environ["RD_OUT"]
os.makedirs(OUT, exist_ok=True)
name = os.path.splitext(os.path.basename(CAP))[0]
LOG = open(os.path.join(OUT, name + ".log"), "w")


def say(*a):
    LOG.write(" ".join(str(x) for x in a) + "\n")
    LOG.flush()


STAGES = [rd.ShaderStage.Vertex, rd.ShaderStage.Hull, rd.ShaderStage.Domain,
          rd.ShaderStage.Geometry, rd.ShaderStage.Pixel, rd.ShaderStage.Compute]
STAGE_KEY = {rd.ShaderStage.Vertex: "vs", rd.ShaderStage.Hull: "hs", rd.ShaderStage.Domain: "ds",
             rd.ShaderStage.Geometry: "gs", rd.ShaderStage.Pixel: "ps", rd.ShaderStage.Compute: "cs"}


def walk(acts, depth=0):
    for a in acts:
        yield depth, a
        yield from walk(a.children, depth + 1)


def flag_bit(nm):
    return getattr(rd.ActionFlags, nm, 0)


# RenderDoc 1.47 no longer has ActionFlags.Marker; a region is a PushMarker action and its draws are
# its subtree, so the markers are found from the tree, not from a flat "next marker" scan.
MARKER_FLAGS = flag_bit("PushMarker") | flag_bit("PopMarker") | flag_bit("SetMarker")


def flags_of(a):
    return [f for f in ("Drawcall", "Dispatch", "PushMarker", "PopMarker", "SetMarker", "Clear",
                        "Copy", "Resolve", "Present") if a.flags & flag_bit(f)]


def is_water(text):
    low = text.lower()
    return any(t in low for t in ("water", "inland", "ocean", "lake", "river", "waterfall", "wetness",
                                  "foam", "reflection", "spray", "churn", "wave"))


def vals(v):
    if len(v.members):
        return {m.name: vals(m) for m in v.members}
    n = max(1, v.rows * v.columns)
    if v.type in (rd.VarType.UInt, rd.VarType.Bool):
        return list(v.value.u32v[:n])
    if v.type == rd.VarType.SInt:
        return list(v.value.s32v[:n])
    return [round(x, 7) for x in v.value.f32v[:n]]


BlobLimit = 256 * 1024


try:
    cap = rd.OpenCaptureFile()
    cap.OpenFile(CAP, "", None)
    result, ctrl = cap.OpenCapture(rd.ReplayOptions(), None)
    say("replay", result)
    sf = ctrl.GetStructuredFile()
    names = {}
    for r in ctrl.GetResources():
        try:
            names[r.resourceId] = ctrl.GetResourceDescription(r.resourceId).name or ""
        except Exception:
            names[r.resourceId] = ""
    textures = {t.resourceId: t for t in ctrl.GetTextures()}
    buffers = {b.resourceId: b for b in ctrl.GetBuffers()}

    def describe(rid):
        d = {"id": int(rid), "name": names.get(rid, "")}
        t = textures.get(rid)
        if t is not None:
            d.update({"kind": "texture", "w": t.width, "h": t.height, "depth": t.depth,
                      "array": t.arraysize, "mips": t.mips, "samples": t.msSamp,
                      "format": str(t.format.Name()), "dim": str(t.type).split(".")[-1]})
        b = buffers.get(rid)
        if b is not None:
            d.update({"kind": "buffer", "bytes": b.length})
        return d

    actions = list(walk(ctrl.GetRootActions()))

    def subtree(a):
        """(first event, last event, draws, dispatches) of an action and every descendant."""
        first = last = a.eventId
        draws = 1 if a.flags & flag_bit("Drawcall") else 0
        dispatches = 1 if a.flags & flag_bit("Dispatch") else 0
        for c in a.children:
            cf, cl, cd, cdp = subtree(c)
            first, last = min(first, cf), max(last, cl)
            draws += cd
            dispatches += cdp
        return first, last, draws, dispatches

    markers = []
    for depth, a in walk(ctrl.GetRootActions()):
        if not (a.flags & MARKER_FLAGS):
            continue
        first, last, draws, dispatches = subtree(a)
        try:
            nm = a.GetName(sf)
        except Exception:
            nm = None
        markers.append({"depth": depth, "event": a.eventId, "name": nm,
                        "range": [first, last], "draws": draws, "dispatches": dispatches})
    markers.sort(key=lambda m: m["event"])
    draws = {a.eventId: (depth, a) for depth, a in actions}
    draw_events = sorted(eid for eid, (depth, a) in draws.items() if a.flags & flag_bit("Drawcall"))
    for m in markers:
        start, end = m["range"]
        lo = bisect.bisect_left(draw_events, start)
        hi = bisect.bisect_right(draw_events, end)
        if is_water(m["name"] or ""):
            m["drawEvents"] = [{"event": eid, "name": draws[eid][1].GetName(sf)} for eid in draw_events[lo:hi]]

    water = [m for m in markers if is_water(m["name"] or "")]
    samples = {}
    for m in water:
        start, end = m["range"]
        target = next((a for eid, (depth, a) in sorted(draws.items())
                       if start <= eid <= end and a.flags & (rd.ActionFlags.Drawcall | rd.ActionFlags.Dispatch)), None)
        if target is None:
            continue
        eid = target.eventId
        try:
            ctrl.SetFrameEvent(eid, True)
            pipe = ctrl.GetPipelineState()
            d12 = ctrl.GetD3D12PipelineState()
            doc = {"marker": m["name"], "event": eid,
                   "call": target.GetName(sf),
                   "topology": str(pipe.GetPrimitiveTopology()).split(".")[-1],
                   "indices": target.numIndices, "instances": target.numInstances,
                   "dispatch": list(target.dispatchDimension), "stages": {}}
            if d12 is not None:
                doc["pipeline"] = int(d12.pipelineResourceId)
                doc["rootSignature"] = int(d12.rootSignature.resourceId)
            refls = {s: pipe.GetShaderReflection(s) for s in STAGES}
            for s in STAGES:
                if refls[s] is None:
                    continue
                entry = pipe.GetShaderEntryPoint(s)
                st = {"shader": int(refls[s].resourceId), "entry": entry,
                      "cbuffers": {}, "srvs": [], "uavs": []}
                obj = pipe.GetComputePipelineObject() if s == rd.ShaderStage.Compute else pipe.GetGraphicsPipelineObject()
                for i, cb in enumerate(refls[s].constantBlocks):
                    try:
                        b = pipe.GetConstantBlock(s, i, 0)
                        desc = b.descriptor if hasattr(b, "descriptor") else b
                        item = {"buffer": describe(desc.resource), "off": desc.byteOffset, "size": desc.byteSize}
                        try:
                            variables = ctrl.GetCBufferVariableContents(obj, refls[s].resourceId, s, entry, i,
                                                                        desc.resource, desc.byteOffset, desc.byteSize)
                            item["values"] = {v.name: vals(v) for v in variables}
                        except Exception as e:
                            item["valuesError"] = repr(e)
                        st["cbuffers"][cb.name] = item
                    except Exception as e:
                        st["cbuffers"][cb.name] = {"error": repr(e)}
                doc["stages"][STAGE_KEY[s]] = st
            for used in pipe.GetAllUsedDescriptors(True):
                acc, desc = used.access, used.descriptor
                s = acc.stage
                if s not in refls or refls[s] is None or STAGE_KEY[s] not in doc["stages"]:
                    continue
                cat = rd.CategoryForDescriptorType(acc.type)
                if cat == rd.DescriptorCategory.ConstantBlock:
                    continue
                st = doc["stages"][STAGE_KEY[s]]
                try:
                    if cat == rd.DescriptorCategory.ReadOnlyResource:
                        r = refls[s].readOnlyResources[acc.index]
                        st["srvs"].append({"name": r.name, "space": r.fixedBindSetOrSpace,
                                           "register": r.fixedBindNumber + acc.arrayElement,
                                           "viewFormat": str(desc.format.Name()),
                                           "firstMip": desc.firstMip, "numMips": desc.numMips,
                                           "res": describe(desc.resource)})
                    elif cat == rd.DescriptorCategory.ReadWriteResource:
                        r = refls[s].readWriteResources[acc.index]
                        st["uavs"].append({"name": r.name, "space": r.fixedBindSetOrSpace,
                                           "register": r.fixedBindNumber + acc.arrayElement,
                                           "viewFormat": str(desc.format.Name()),
                                           "firstMip": desc.firstMip, "numMips": desc.numMips,
                                           "res": describe(desc.resource)})
                except Exception:
                    pass
            try:
                doc["targets"] = [describe(o.resource) for o in pipe.GetOutputTargets() if int(o.resource) != 0]
                dt = pipe.GetDepthTarget().resource
                doc["depth"] = describe(dt) if int(dt) != 0 else None
            except Exception as e:
                doc["targetsError"] = repr(e)
            try:
                doc["vbuffers"] = [{"slot": i, "resource": describe(vb.resourceId),
                                    "offset": vb.byteOffset, "stride": vb.byteStride,
                                    "size": vb.byteSize, "format": str(vb.format.Name())}
                                   for i, vb in enumerate(pipe.GetVBuffers()) if int(vb.resourceId)]
                ib = pipe.GetIBuffer()
                doc["ibuffer"] = ({"resource": describe(ib.resourceId), "offset": ib.byteOffset,
                                   "stride": ib.byteStride, "size": ib.byteSize,
                                   "format": str(ib.format.Name())} if int(ib.resourceId) else None)
                if doc["ibuffer"] and doc["ibuffer"]["size"] <= BlobLimit:
                    try:
                        doc["ibuffer"]["blob"] = bytes(ctrl.GetBufferData(ib.resourceId, ib.byteOffset, ib.byteSize)).hex()
                    except Exception as e:
                        doc["ibuffer"]["blobError"] = repr(e)
                # Small CPU-written vertex buffers are the shipped vertex data (48 B inland records).
                doc["vbuffers"] = []
                for vb in pipe.GetVBuffers():
                    if not int(vb.resourceId):
                        continue
                    item = {"slot": len(doc["vbuffers"]), "resource": describe(vb.resourceId),
                            "offset": vb.byteOffset, "stride": vb.byteStride,
                            "size": vb.byteSize, "format": str(vb.format.Name())}
                    if item["resource"].get("kind") == "buffer" and item["size"] <= BlobLimit:
                        try:
                            item["blob"] = bytes(ctrl.GetBufferData(vb.resourceId, vb.byteOffset, vb.byteSize)).hex()
                        except Exception as e:
                            item["blobError"] = repr(e)
                    doc["vbuffers"].append(item)
            except Exception as e:
                doc["buffersError"] = repr(e)
            samples[str(eid)] = doc
        except Exception:
            samples[str(eid)] = {"marker": m["name"], "event": eid, "error": traceback.format_exc()}
    doc = {
        "capture": name, "bytes": os.path.getsize(CAP), "actions": len(actions),
        "draws": sum(1 for depth, a in actions if a.flags & rd.ActionFlags.Drawcall),
        "dispatches": sum(1 for depth, a in actions if a.flags & rd.ActionFlags.Dispatch),
        "markers": markers, "waterMarkers": [m for m in water], "waterSamples": samples,
    }
    # Atomic: the final name appears only when the whole document is on disk. A runner that polls
    # for it must never see a half-written file (a killed dump left 12 truncated JSONs on 2026-11-17).
    path = os.path.join(OUT, name + ".json")
    tmp = path + ".tmp"
    with open(tmp, "w") as f:
        json.dump(doc, f, indent=1)
        f.flush()
        os.fsync(f.fileno())
    os.replace(tmp, path)
    say("capture", name, "actions", len(actions), "markers", len(markers), "water", len(water), "->", path)
    say("done")
    ctrl.Shutdown()
    cap.Shutdown()
except Exception:
    say(traceback.format_exc())
LOG.close()
os._exit(0)
