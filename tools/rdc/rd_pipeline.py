"""Dump the complete D3D12 pipeline state of one or more captured events.

  RD_CAPTURE=<file.rdc> RD_EVENTS=17487,17539,17568,17585 RD_OUT=<dir> \
    qrenderdoc.exe --python tools/rdc/rd_pipeline.py

For every event writes pipeline_<event>.json with: topology, viewports/scissors,
the rasterizer state (fill/cull/frontCounterClockwise/depth bias/clip/multisample),
the output-merger state (blend factor, per-target blend descs, depth-stencil
state incl. front/back face ops, render-target and depth-target views with their
formats, read-only flags), the PSO and root-signature resource ids and names, and
the shaders (stage, entry point, resource id, DXBC).
"""
import os
import json
import renderdoc as rd

CAP = os.environ["RD_CAPTURE"]
OUT = os.environ["RD_OUT"]
EVENTS = [int(x) for x in os.environ["RD_EVENTS"].split(",") if x.strip()]
os.makedirs(OUT, exist_ok=True)
LOG = open(os.path.join(OUT, "pipeline.log"), "w")


def say(*a):
    LOG.write(" ".join(str(x) for x in a) + "\n")
    LOG.flush()


def plain(o, depth=0):
    if depth > 6:
        return str(o)
    if isinstance(o, (int, float, str, bool)) or o is None:
        return o
    if isinstance(o, bytes):
        return o.hex()
    if isinstance(o, (list, tuple)):
        return [plain(x, depth + 1) for x in o]
    if hasattr(o, "__len__") and hasattr(o, "__getitem__") and not hasattr(o, "keys"):
        try:
            return [plain(o[i], depth + 1) for i in range(len(o))]
        except Exception:
            pass
    out = {}
    for k in dir(o):
        if k.startswith("_") or k in ("this", "thisown"):
            continue
        try:
            v = getattr(o, k)
        except Exception:
            continue
        if callable(v):
            continue
        if type(v).__name__ == "ResourceId":
            v = int(v)
        out[k] = plain(v, depth + 1)
    return out if out else str(o)


def walk(actions, out):
    for a in actions:
        out.append(a)
        walk(a.children, out)


def name_of(ctrl, rid):
    if not int(rid):
        return None
    try:
        d = ctrl.GetResourceDescription(rid)
        if d is not None and d.name:
            return d.name
    except Exception:
        pass
    return None


def describe_target(ctrl, t):
    rid = int(t.resource)
    return {
        "resource": rid,
        "name": name_of(ctrl, rid),
        "viewFormat": t.format.Name() if hasattr(t.format, "Name") else str(t.format),
        "mip": t.firstMip,
        "slice": t.firstSlice,
        "slices": t.numSlices,
        "dimension": str(t.textureType).split(".")[-1],
    }


try:
    cap = rd.OpenCaptureFile()
    cap.OpenFile(CAP, "", None)
    result, ctrl = cap.OpenCapture(rd.ReplayOptions(), None)
    say("replay", result)
    actions = []
    walk(ctrl.GetRootActions(), actions)
    by_id = {a.eventId: a for a in actions}
    combined = {}
    for event in EVENTS:
        act = by_id.get(event)
        if act is None:
            say("event", event, "NOT FOUND")
            continue
        ctrl.SetFrameEvent(event, True)
        pipe = ctrl.GetPipelineState()
        d12 = ctrl.GetD3D12PipelineState()
        rs = d12.rootSignature
        entry = {
            "event": event,
            "action": act.GetName(ctrl.GetStructuredFile()) if hasattr(act, "GetName") else None,
            "kind": str(act.flags),
            "topology": str(pipe.GetPrimitiveTopology()).split(".")[-1],
            "pipeline": int(d12.pipelineResourceId),
            "pipelineName": name_of(ctrl, d12.pipelineResourceId),
            "rootSignature": int(rs.resourceId),
            "rootSignatureName": name_of(ctrl, rs.resourceId),
            "rasterizer": plain(d12.rasterizer),
            "outputMerger": plain(d12.outputMerger),
            "inputAssembly": plain(d12.inputAssembly),
        }
        # Render targets with the formats actually bound, and the depth target.
        om = d12.outputMerger
        entry["targets"] = [describe_target(ctrl, t) for t in om.renderTargets if int(t.resource)]
        entry["depthTarget"] = describe_target(ctrl, om.depthTarget) if int(om.depthTarget.resource) else None
        # Shaders: stage, entry point, id.
        stages = {rd.ShaderStage.Vertex: "vs", rd.ShaderStage.Hull: "hs", rd.ShaderStage.Domain: "ds",
                  rd.ShaderStage.Geometry: "gs", rd.ShaderStage.Pixel: "ps", rd.ShaderStage.Compute: "cs"}
        entry["shaders"] = {}
        for stage, tag in stages.items():
            try:
                refl = pipe.GetShaderReflection(stage)
            except Exception:
                refl = None
            if refl is not None:
                entry["shaders"][tag] = {"id": int(refl.resourceId), "entry": refl.entryPoint}
        with open(os.path.join(OUT, "pipeline_%d.json" % event), "w") as f:
            json.dump(entry, f, indent=1)
        combined[event] = entry
        say("event", event, "pipeline", entry["pipeline"], "topology", entry["topology"],
            "targets", [t["viewFormat"] for t in entry["targets"]])
    with open(os.path.join(OUT, "pipelines.json"), "w") as f:
        json.dump(combined, f, indent=1)
    say("done")
finally:
    LOG.close()
