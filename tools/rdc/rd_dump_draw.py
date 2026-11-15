"""Dump everything one captured draw consumes, for replaying it natively
(vendor/gpui-editor-kit/src/native.rs, work/GAME-SHADERS-PLAN.md step 1).

  RD_CAPTURE=<file.rdc> RD_EVENT=<eventId> RD_OUT=<dir> qrenderdoc.exe --python tools/capture/rd_dump_draw.py

Writes into RD_OUT:
  draw.json         draw arguments, vertex/index buffers, viewport, scissor,
                    stencil reference, and every descriptor the shaders read
                    (stage, kind, space, register, resource, view)
  res_<id>.json     each texture's format, size, mips, slices, samples
  res_<id>_<mip>_<slice>.bin   its subresources as RenderDoc reads them
  buf_<id>_<offset>_<size>.bin buffer ranges (vertex, index, constant, structured)
  target_<id>_pre.bin / _post.bin  render target sample 0 before and after
"""
import os, json, traceback
import renderdoc as rd

CAP = os.environ["RD_CAPTURE"]; OUT = os.environ["RD_OUT"]; EV = int(os.environ["RD_EVENT"])
os.makedirs(OUT, exist_ok=True)
LOG = open(OUT + "/dump.log", "w")
def say(*a): LOG.write(" ".join(str(x) for x in a) + "\n"); LOG.flush()

def walk(acts, out):
    for a in acts:
        out.append(a); walk(a.children, out)

try:
    cap = rd.OpenCaptureFile(); cap.OpenFile(CAP, "", None)
    res, ctrl = cap.OpenCapture(rd.ReplayOptions(), None); say("replay", res)
    acts = []; walk(ctrl.GetRootActions(), acts)
    by_id = {a.eventId: a for a in acts}
    act = by_id[EV]
    prev = max(a.eventId for a in acts if a.eventId < EV)
    textures = {t.resourceId: t for t in ctrl.GetTextures()}
    buffers = {b.resourceId: b for b in ctrl.GetBuffers()}

    ctrl.SetFrameEvent(EV, True)
    pipe = ctrl.GetPipelineState()
    d12 = ctrl.GetD3D12PipelineState()
    doc = {"event": EV,
           "draw": {"numIndices": act.numIndices, "numInstances": act.numInstances,
                    "indexOffset": act.indexOffset, "baseVertex": act.baseVertex,
                    "vertexOffset": act.vertexOffset, "instanceOffset": act.instanceOffset,
                    "indexed": bool(act.flags & rd.ActionFlags.Indexed)},
           "topology": str(pipe.GetPrimitiveTopology())}

    saved_buffers = set()
    def save_buffer(rid, offset, size):
        rid_i = int(rid)
        b = buffers.get(rid)
        if b is not None and size in (0, 2**64 - 1) or (b is not None and offset + size > b.length):
            size = b.length - offset
        name = "buf_%d_%d_%d.bin" % (rid_i, offset, size)
        if name not in saved_buffers:
            data = ctrl.GetBufferData(rid, offset, size)
            open(OUT + "/" + name, "wb").write(bytes(data))
            saved_buffers.add(name)
        return name

    saved_textures = set()
    def save_texture(rid):
        rid_i = int(rid)
        if rid_i in saved_textures: return
        t = textures[rid]
        slices = t.arraysize * (6 if t.cubemap else 1) if t.depth <= 1 else 1
        meta = {"id": rid_i, "format": t.format.Name(), "width": t.width, "height": t.height,
                "depth": t.depth, "mips": t.mips, "slices": t.arraysize, "cubemap": bool(t.cubemap),
                "samples": t.msSamp, "dim": str(t.type)}
        files = []
        for mip in range(t.mips):
            for sl in range(t.arraysize):
                data = ctrl.GetTextureData(rid, rd.Subresource(mip, sl, 0))
                name = "res_%d_%d_%d.bin" % (rid_i, mip, sl)
                open(OUT + "/" + name, "wb").write(bytes(data))
                files.append({"mip": mip, "slice": sl, "file": name, "bytes": len(data)})
        meta["subresources"] = files
        json.dump(meta, open(OUT + "/res_%d.json" % rid_i, "w"), indent=1)
        saved_textures.add(rid_i)

    # Vertex and index buffers.
    vbs = []
    for i, vb in enumerate(pipe.GetVBuffers()):
        if int(vb.resourceId) == 0: continue
        vbs.append({"slot": i, "stride": vb.byteStride, "offset": vb.byteOffset, "size": vb.byteSize,
                    "file": save_buffer(vb.resourceId, vb.byteOffset, vb.byteSize)})
    doc["vertexBuffers"] = vbs
    ib = pipe.GetIBuffer()
    if int(ib.resourceId) != 0:
        doc["indexBuffer"] = {"stride": ib.byteStride, "offset": ib.byteOffset, "size": ib.byteSize,
                              "file": save_buffer(ib.resourceId, ib.byteOffset, ib.byteSize)}

    vp = pipe.GetViewport(0)
    doc["viewport"] = [vp.x, vp.y, vp.width, vp.height, vp.minDepth, vp.maxDepth]
    sc = pipe.GetScissor(0)
    doc["scissor"] = [sc.x, sc.y, sc.width, sc.height]
    om = d12.outputMerger.depthStencilState
    doc["stencil"] = {"ref": om.frontFace.reference,
                      "front": [str(om.frontFace.function), str(om.frontFace.passOperation),
                                str(om.frontFace.failOperation), str(om.frontFace.depthFailOperation)],
                      "readMask": om.frontFace.compareMask, "writeMask": om.frontFace.writeMask}

    # Every descriptor the shaders read, by stage, with its register.
    stages = {rd.ShaderStage.Vertex: "vs", rd.ShaderStage.Hull: "hs", rd.ShaderStage.Domain: "ds",
              rd.ShaderStage.Geometry: "gs", rd.ShaderStage.Pixel: "ps"}
    refls = {s: pipe.GetShaderReflection(s) for s in stages}
    doc["shaders"] = {stages[s]: int(r.resourceId) for s, r in refls.items() if r is not None}
    binds = []
    for used in pipe.GetAllUsedDescriptors(True):
        acc, desc = used.access, used.descriptor
        refl = refls.get(acc.stage)
        if refl is None: continue
        cat = rd.CategoryForDescriptorType(acc.type)
        if cat == rd.DescriptorCategory.ConstantBlock:
            r = refl.constantBlocks[acc.index]; kind = "cbv"
        elif cat == rd.DescriptorCategory.ReadOnlyResource:
            r = refl.readOnlyResources[acc.index]; kind = "srv"
        elif cat == rd.DescriptorCategory.ReadWriteResource:
            r = refl.readWriteResources[acc.index]; kind = "uav"
        elif cat == rd.DescriptorCategory.Sampler:
            continue  # static samplers, in the root signature
        else:
            continue
        entry = {"stage": stages[acc.stage], "kind": kind, "name": r.name,
                 "space": r.fixedBindSetOrSpace, "register": r.fixedBindNumber + acc.arrayElement,
                 "resource": int(desc.resource), "viewFormat": desc.format.Name(),
                 "firstMip": desc.firstMip, "numMips": desc.numMips,
                 "firstSlice": desc.firstSlice, "numSlices": desc.numSlices,
                 "textureType": str(desc.textureType), "byteOffset": desc.byteOffset,
                 "byteSize": desc.byteSize, "elementByteSize": desc.elementByteSize,
                 "minLODClamp": desc.minLODClamp}
        if int(desc.resource) != 0:
            if desc.resource in textures:
                save_texture(desc.resource)
            elif desc.resource in buffers:
                entry["file"] = save_buffer(desc.resource, desc.byteOffset, desc.byteSize)
        binds.append(entry)
    doc["bindings"] = binds

    # Targets: sample 0 after this draw, then before it.
    out_targets = [o.resource for o in pipe.GetOutputTargets() if int(o.resource) != 0]
    doc["targets"] = []
    for rid in out_targets:
        t = textures[rid]
        data = ctrl.GetTextureData(rid, rd.Subresource(0, 0, 0))
        open(OUT + "/target_%d_post.bin" % int(rid), "wb").write(bytes(data))
        doc["targets"].append({"id": int(rid), "format": t.format.Name(), "width": t.width,
                               "height": t.height, "samples": t.msSamp})
    depth = pipe.GetDepthTarget().resource
    if int(depth) != 0:
        t = textures[depth]
        doc["depthTarget"] = {"id": int(depth), "format": t.format.Name(), "width": t.width,
                              "height": t.height, "samples": t.msSamp}
    ctrl.SetFrameEvent(prev, True)
    for rid in out_targets:
        data = ctrl.GetTextureData(rid, rd.Subresource(0, 0, 0))
        open(OUT + "/target_%d_pre.bin" % int(rid), "wb").write(bytes(data))
        # Every sample, to restore an MSAA target exactly.
        for k in range(max(1, textures[rid].msSamp)):
            data = ctrl.GetTextureData(rid, rd.Subresource(0, 0, k))
            open(OUT + "/target_%d_pre_s%d.bin" % (int(rid), k), "wb").write(bytes(data))
    if int(depth) != 0:
        # D32S8 reads as 8 bytes a texel: depth float, stencil byte, padding.
        for k in range(max(1, textures[depth].msSamp)):
            data = ctrl.GetTextureData(depth, rd.Subresource(0, 0, k))
            open(OUT + "/depth_%d_pre_s%d.bin" % (int(depth), k), "wb").write(bytes(data))

    json.dump(doc, open(OUT + "/draw.json", "w"), indent=1)
    say("ok", len(binds), "bindings,", len(saved_textures), "textures,", len(saved_buffers), "buffers")
    ctrl.Shutdown(); cap.Shutdown()
except Exception:
    say(traceback.format_exc())
os._exit(0)
