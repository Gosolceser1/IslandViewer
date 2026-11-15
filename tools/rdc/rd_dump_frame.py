"""Dump a whole captured frame for replaying it natively, every action in
event order (work/GAME-SHADERS-PLAN.md step 2).

  RD_CAPTURE=<file.rdc> RD_OUT=<dir> qrenderdoc.exe --python tools/capture/rd_dump_frame.py
  optional RD_FIRST / RD_LAST: dump only actions in that event range.

Writes into RD_OUT:
  frame.json   resources (format, size, mips, slices, samples, dimension,
               how the frame uses each), root signatures, pipelines, shader
               files, and one entry per action: draws (direct, and the
               draws RenderDoc decodes out of ExecuteIndirect), dispatches,
               clears, copies, resolves, present.
  shaders/<id>.dxbc            shipped bytecode, as bound
  start/<id>_<mip>_<slice>_s<k>.bin   every texture and GPU-written buffer
               as it was before the frame first used it
  blobs/<sha1>.bin             CPU-written data each action read (constant
               buffers, vertex and index ranges, read-only buffers),
               deduplicated by content

Data the GPU writes during the frame is not dumped per action: the replay
produces it. A draw RenderDoc decodes from ExecuteIndirect takes the decoded
arguments (a captured input, flagged `indirect` in its entry).
"""
import os, json, hashlib, traceback, collections
import renderdoc as rd

CAP = os.environ["RD_CAPTURE"]; OUT = os.environ["RD_OUT"]
FIRST = int(os.environ.get("RD_FIRST", "0")); LAST = int(os.environ.get("RD_LAST", str(1 << 31)))
for d in ("shaders", "start", "blobs"):
    os.makedirs(os.path.join(OUT, d), exist_ok=True)
LOG = open(OUT + "/dump.log", "w")
def say(*a): LOG.write(" ".join(str(x) for x in a) + "\n"); LOG.flush()

def plain(o, depth=0):
    if depth > 5: return str(o)
    if isinstance(o, (int, float, str, bool)) or o is None: return o
    if isinstance(o, bytes): return o.hex()
    if isinstance(o, (list, tuple)): return [plain(x, depth + 1) for x in o]
    if hasattr(o, "__len__") and hasattr(o, "__getitem__") and type(o).__module__ in ("renderdoc", "builtins") and not hasattr(o, "keys"):
        try: return [plain(o[i], depth + 1) for i in range(len(o))]
        except Exception: pass
    out = {}
    for k in dir(o):
        if k.startswith("_") or k in ("this", "thisown"): continue
        try: v = getattr(o, k)
        except Exception: continue
        if callable(v): continue
        if type(v).__name__ == "ResourceId": v = int(v)
        out[k] = plain(v, depth + 1)
    return out if out else str(o)

def chunk_fields(o):
    """A structured chunk as nested dicts and lists."""
    n = o.NumChildren()
    try:
        bt = o.type.basetype
    except Exception:
        bt = None
    if n == 0:
        try:
            if bt == rd.SDBasic.Resource: return int(o.AsResourceId())
            if bt in (rd.SDBasic.UnsignedInteger, rd.SDBasic.Enum): return o.data.basic.u
            if bt == rd.SDBasic.SignedInteger: return o.data.basic.i
            if bt == rd.SDBasic.Float: return o.data.basic.d
            if bt == rd.SDBasic.Boolean: return o.data.basic.b
            if bt == rd.SDBasic.String: return o.data.str
        except Exception:
            return None
        return None
    kids = [o.GetChild(i) for i in range(n)]
    if bt == rd.SDBasic.Array or all(k.name == "$el" for k in kids):
        return [chunk_fields(k) for k in kids]
    return {k.name: chunk_fields(k) for k in kids}

def blob(data):
    data = bytes(data)
    h = hashlib.sha1(data).hexdigest()
    path = os.path.join(OUT, "blobs", h + ".bin")
    if not os.path.exists(path):
        open(path, "wb").write(data)
    return h

try:
    cap = rd.OpenCaptureFile(); cap.OpenFile(CAP, "", None)
    res, ctrl = cap.OpenCapture(rd.ReplayOptions(), None); say("replay", res)
    sf = ctrl.GetStructuredFile()
    acts = []
    def walk(a):
        for x in a:
            acts.append(x); walk(x.children)
    walk(ctrl.GetRootActions())
    leaves = [a for a in acts if not a.children and FIRST <= a.eventId <= LAST]
    textures = {int(t.resourceId): t for t in ctrl.GetTextures()}
    buffers = {int(b.resourceId): b for b in ctrl.GetBuffers()}
    tex_ids = {t.resourceId: int(t.resourceId) for t in ctrl.GetTextures()}
    F = rd.ActionFlags
    stages = {rd.ShaderStage.Vertex: "vs", rd.ShaderStage.Hull: "hs", rd.ShaderStage.Domain: "ds",
              rd.ShaderStage.Geometry: "gs", rd.ShaderStage.Pixel: "ps", rd.ShaderStage.Compute: "cs"}

    # How the frame uses each resource: which events write it.
    # GPU writes. CPU writes (upload rings rewritten all frame) are not:
    # what an action read from such a buffer is dumped at that action.
    WRITES = ("ColorTarget", "DepthStencilTarget", "RWResource", "CopyDst", "ResolveDst", "Clear", "GenMips", "Discard")
    usage = {}
    for rid_i in list(textures) + list(buffers):
        rid = (textures.get(rid_i) or buffers.get(rid_i)).resourceId
        events = []
        for u in ctrl.GetUsage(rid):
            if not (FIRST <= u.eventId <= LAST): continue
            name = str(u.usage).split(".")[-1]
            if name == "Barrier": continue
            events.append((u.eventId, name, any(w in name for w in WRITES)))
        if events:
            usage[rid_i] = events
    say("resources used", len(usage))

    def usage_written(rid_i):
        return any(w for _, _, w in usage.get(rid_i, []))

    resources = {}
    def describe(rid_i):
        if rid_i in resources: return
        if rid_i in textures:
            t = textures[rid_i]
            resources[rid_i] = {"kind": "texture", "format": t.format.Name(), "width": t.width, "height": t.height,
                                "depth": t.depth, "mips": t.mips, "slices": t.arraysize, "samples": t.msSamp,
                                "cubemap": bool(t.cubemap), "dim": str(t.type).split(".")[-1],
                                "creationFlags": int(t.creationFlags)}
        elif rid_i in buffers:
            b = buffers[rid_i]
            resources[rid_i] = {"kind": "buffer", "size": b.length, "creationFlags": int(b.creationFlags)}
        if rid_i in usage:
            resources[rid_i]["gpuWritten"] = any(w for _, _, w in usage[rid_i])
            resources[rid_i]["cpuWritten"] = any(n == "CPUWrite" for _, n, _ in usage[rid_i])
            resources[rid_i]["usages"] = sorted(set(n for _, n, _ in usage[rid_i]))
            resources[rid_i]["firstUse"] = min(e for e, _, _ in usage[rid_i])

    shaders, rootsigs, pipelines = {}, {}, {}
    actions = []
    for n, a in enumerate(leaves):
        name = a.GetName(sf)
        call = name.split("(")[0]
        entry = {"event": a.eventId, "call": call}
        f = a.flags
        chunk = sf.chunks[a.events[-1].chunkIndex] if a.events else None
        if f & (F.Drawcall | F.Dispatch):
            ctrl.SetFrameEvent(a.eventId, False)
            pipe = ctrl.GetPipelineState(); d12 = ctrl.GetD3D12PipelineState()
            entry["kind"] = "dispatch" if f & F.Dispatch else "draw"
            entry["indirect"] = bool(f & F.Indirect) or "Indirect" in call
            entry["args"] = {"numIndices": a.numIndices, "numInstances": a.numInstances, "indexOffset": a.indexOffset,
                             "baseVertex": a.baseVertex, "vertexOffset": a.vertexOffset, "instanceOffset": a.instanceOffset,
                             "indexed": bool(f & F.Indexed) or "Indexed" in call,
                             "dispatch": list(a.dispatchDimension)}
            pid = int(d12.pipelineResourceId); entry["pipeline"] = pid
            rs = d12.rootSignature; rsid = int(rs.resourceId); entry["rootSignature"] = rsid
            if rsid not in rootsigs:
                rootsigs[rsid] = {"parameters": plain(rs.parameters), "staticSamplers": plain(rs.staticSamplers)}
            refls = {}
            for st, tag in stages.items():
                r = pipe.GetShaderReflection(st)
                if r is None: continue
                refls[st] = r
                sid = int(r.resourceId)
                if sid not in shaders:
                    open(os.path.join(OUT, "shaders", "%d.dxbc" % sid), "wb").write(bytes(r.rawBytes))
                    shaders[sid] = {"stage": tag, "entry": r.entryPoint}
            entry["shaders"] = {stages[s]: int(r.resourceId) for s, r in refls.items()}
            if pid not in pipelines:
                pipelines[pid] = {"inputAssembly": plain(d12.inputAssembly), "rasterizer": plain(d12.rasterizer),
                                  "outputMerger": plain(d12.outputMerger)}
            # Root parameters' current values: constants, root descriptors.
            params = []
            for i, p in enumerate(rs.parameters):
                params.append({"constants": bytes(p.constants).hex(), "resource": int(p.descriptor.resource),
                               "byteOffset": p.descriptor.byteOffset, "byteSize": p.descriptor.byteSize})
            entry["rootParams"] = params
            binds = []
            for used in pipe.GetAllUsedDescriptors(True):
                acc, desc = used.access, used.descriptor
                refl = refls.get(acc.stage)
                if refl is None: continue
                cat = rd.CategoryForDescriptorType(acc.type)
                if cat == rd.DescriptorCategory.ConstantBlock:
                    r = refl.constantBlocks[acc.index]; kind = "cbv"; size = r.byteSize
                elif cat == rd.DescriptorCategory.ReadOnlyResource:
                    r = refl.readOnlyResources[acc.index]; kind = "srv"; size = desc.byteSize
                elif cat == rd.DescriptorCategory.ReadWriteResource:
                    r = refl.readWriteResources[acc.index]; kind = "uav"; size = desc.byteSize
                else:
                    continue
                rid_i = int(desc.resource)
                b = {"stage": stages[acc.stage], "kind": kind, "name": r.name, "space": r.fixedBindSetOrSpace,
                     "register": r.fixedBindNumber + acc.arrayElement, "resource": rid_i,
                     "viewFormat": desc.format.Name(), "firstMip": desc.firstMip, "numMips": desc.numMips,
                     "firstSlice": desc.firstSlice, "numSlices": desc.numSlices,
                     "textureType": str(desc.textureType).split(".")[-1], "byteOffset": desc.byteOffset,
                     "byteSize": desc.byteSize, "elementByteSize": desc.elementByteSize, "minLODClamp": desc.minLODClamp}
                if rid_i:
                    describe(rid_i)
                    # CPU-written buffer data is read at this event.
                    if rid_i in buffers and not resources[rid_i].get("gpuWritten"):
                        length = buffers[rid_i].length
                        size = min(size if size and size < 2**63 else length, length - desc.byteOffset)
                        if kind == "cbv": size = min(size, max(r.byteSize, 16)) if hasattr(r, "byteSize") else min(size, 65536)
                        b["blob"] = blob(ctrl.GetBufferData(desc.resource, desc.byteOffset, size))
                        b["blobSize"] = size
                binds.append(b)
            entry["bindings"] = binds
            if entry["kind"] == "draw":
                entry["topology"] = str(pipe.GetPrimitiveTopology()).split(".")[-1]
                entry["viewports"] = [[v.x, v.y, v.width, v.height, v.minDepth, v.maxDepth] for v in d12.rasterizer.viewports]
                entry["scissors"] = [[s.x, s.y, s.width, s.height] for s in d12.rasterizer.scissors]
                om = d12.outputMerger
                entry["stencilRef"] = om.depthStencilState.frontFace.reference
                entry["blendFactor"] = list(om.blendState.blendFactor)
                entry["targets"] = [{"resource": int(t.resource), "viewFormat": t.format.Name(), "mip": t.firstMip,
                                     "slice": t.firstSlice, "slices": t.numSlices, "dim": str(t.textureType).split(".")[-1]}
                                    for t in om.renderTargets if int(t.resource)]
                dt = om.depthTarget
                entry["depthTarget"] = ({"resource": int(dt.resource), "viewFormat": dt.format.Name(), "mip": dt.firstMip,
                                         "slice": dt.firstSlice, "dim": str(dt.textureType).split(".")[-1],
                                         "readOnlyDepth": om.depthReadOnly, "readOnlyStencil": om.stencilReadOnly}
                                        if int(dt.resource) else None)
                for t in entry["targets"]: describe(t["resource"])
                if entry["depthTarget"]: describe(entry["depthTarget"]["resource"])
                vbs = []
                for i, vb in enumerate(pipe.GetVBuffers()):
                    rid_i = int(vb.resourceId)
                    if not rid_i: continue
                    describe(rid_i)
                    v = {"slot": i, "stride": vb.byteStride, "resource": rid_i, "offset": vb.byteOffset, "size": vb.byteSize}
                    if not resources[rid_i].get("gpuWritten"):
                        size = min(vb.byteSize, buffers[rid_i].length - vb.byteOffset)
                        v["blob"] = blob(ctrl.GetBufferData(vb.resourceId, vb.byteOffset, size)); v["size"] = size
                    vbs.append(v)
                entry["vertexBuffers"] = vbs
                ib = pipe.GetIBuffer()
                if int(ib.resourceId):
                    rid_i = int(ib.resourceId); describe(rid_i)
                    i_ = {"stride": ib.byteStride, "resource": rid_i, "offset": ib.byteOffset, "size": ib.byteSize}
                    if not resources[rid_i].get("gpuWritten"):
                        size = min(ib.byteSize, buffers[rid_i].length - ib.byteOffset)
                        i_["blob"] = blob(ctrl.GetBufferData(ib.resourceId, ib.byteOffset, size)); i_["size"] = size
                    entry["indexBuffer"] = i_
        elif f & F.Clear:
            entry["kind"] = "clear"; entry["params"] = chunk_fields(chunk) if chunk else None
        elif f & F.Resolve:
            entry["kind"] = "resolve"; entry["params"] = chunk_fields(chunk) if chunk else None
        elif f & F.Copy:
            entry["kind"] = "copy"; entry["params"] = chunk_fields(chunk) if chunk else None
            # A copy out of a buffer the GPU does not write takes the source
            # bytes as they are at this action (upload rings change all frame).
            p = entry["params"] or {}
            src = p.get("pSrcBuffer") or (p.get("src") or {}).get("pResource") or p.get("pSrcResource")
            if src and src in buffers and not usage_written(src):
                ctrl.SetFrameEvent(a.eventId, False)
                if "NumBytes" in p:
                    entry["srcBlob"] = blob(ctrl.GetBufferData(buffers[src].resourceId, p["SrcOffset"], p["NumBytes"]))
                else:
                    # Texture copy from a placed footprint: the bytes it spans.
                    fp = p["src"]["PlacedFootprint"]
                    size = fp["Footprint"]["RowPitch"] * max(1, fp["Footprint"]["Height"]) * max(1, fp["Footprint"]["Depth"])
                    size = min(size, buffers[src].length - fp["Offset"])
                    entry["srcBlob"] = blob(ctrl.GetBufferData(buffers[src].resourceId, fp["Offset"], size))
        elif f & F.Present:
            entry["kind"] = "present"; entry["resource"] = int(a.copyDestination) or None
            entry["outputs"] = [int(x) for x in a.outputs if int(x)]
        else:
            entry["kind"] = "other"
        # Every resource a clear, copy or resolve names.
        if entry["kind"] in ("clear", "copy", "resolve"):
            for x in [int(a.copySource), int(a.copyDestination)] + [int(o) for o in a.outputs] + [int(a.depthOut)]:
                if x: describe(x)
        actions.append(entry)
        if n % 100 == 0:
            say("action", n, "of", len(leaves), "event", a.eventId)

    # Starting contents: every texture, and every GPU-written buffer, as it
    # was right before the frame first used it.
    by_event = collections.defaultdict(list)
    first_leaf = leaves[0].eventId if leaves else 0
    all_events = sorted(x.eventId for x in acts)
    def before(e):
        prev = [x for x in all_events if x < e]
        return prev[-1] if prev else e
    for rid_i, meta in resources.items():
        if meta["kind"] == "texture" or meta.get("gpuWritten"):
            by_event[before(meta.get("firstUse", first_leaf))].append(rid_i)
    saved = 0
    for e in sorted(by_event):
        ctrl.SetFrameEvent(e, True)
        for rid_i in by_event[e]:
            meta = resources[rid_i]
            files = []
            if meta["kind"] == "texture":
                t = textures[rid_i]
                for mip in range(t.mips):
                    for sl in range(t.arraysize):
                        for s in range(max(1, t.msSamp)):
                            data = ctrl.GetTextureData(t.resourceId, rd.Subresource(mip, sl, s))
                            name = "%d_%d_%d_s%d.bin" % (rid_i, mip, sl, s)
                            open(os.path.join(OUT, "start", name), "wb").write(bytes(data))
                            files.append({"mip": mip, "slice": sl, "sample": s, "file": name, "bytes": len(data)})
            else:
                b = buffers[rid_i]
                data = ctrl.GetBufferData(b.resourceId, 0, b.length)
                name = "%d_0_0_s0.bin" % rid_i
                open(os.path.join(OUT, "start", name), "wb").write(bytes(data))
                files.append({"file": name, "bytes": len(data)})
            meta["start"] = files
            saved += 1
        say("starting contents at event", e, len(by_event[e]), "resources; total", saved)

    # Optional: GPU-written textures as they are after the last dumped
    # action, to compare a replay against (RD_END=all, or ids "616,767").
    end_sel = os.environ.get("RD_END", "")
    if end_sel and leaves:
        os.makedirs(os.path.join(OUT, "end"), exist_ok=True)
        ctrl.SetFrameEvent(leaves[-1].eventId, True)
        wanted = [r for r, m in resources.items() if m["kind"] == "texture" and m.get("gpuWritten")] if end_sel == "all"             else [int(x) for x in end_sel.split(",") if x]
        for rid_i in wanted:
            if rid_i not in textures: continue
            t = textures[rid_i]; files = []
            for mip in range(t.mips):
                for sl in range(t.arraysize):
                    data = ctrl.GetTextureData(t.resourceId, rd.Subresource(mip, sl, 0))
                    name = "%d_%d_%d_s0.bin" % (rid_i, mip, sl)
                    open(os.path.join(OUT, "end", name), "wb").write(bytes(data))
                    files.append({"mip": mip, "slice": sl, "sample": 0, "file": name, "bytes": len(data)})
            resources.setdefault(rid_i, {})["end"] = files
        say("end contents", len(wanted))

    json.dump({"capture": CAP, "first": FIRST, "last": LAST, "resources": resources, "rootSignatures": rootsigs,
               "pipelines": pipelines, "shaders": shaders, "actions": actions},
              open(OUT + "/frame.json", "w"), indent=1, default=str)
    say("ok", len(actions), "actions,", len(resources), "resources,", len(pipelines), "pipelines,", len(shaders), "shaders")
    ctrl.Shutdown(); cap.Shutdown()
except Exception:
    say(traceback.format_exc())
os._exit(0)
