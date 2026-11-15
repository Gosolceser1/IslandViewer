"""Small questions about a capture, answered headlessly.

  RD_CAPTURE=<file.rdc> RD_OUT=<dir> RD_DO=<what> [...] qrenderdoc.exe --python tools/capture/rd_inspect.py

RD_DO is one of:
  usage     RD_RESOURCES="id,id": every event that uses each resource, and how
  calls     RD_CALLS="Clear,Copy": the full parameters of the first call of
            each matching API function (from the structured call stream)
  disasm    RD_EVENTS="id,id": each bound stage's bytecode (<event>_<stage>.dxbc)
            and disassembly (<event>_<stage>.txt)
  textures  RD_RESOURCES="id,id" [RD_EVENT=eid]: each texture saved as DDS
            (all mips/slices) as it is after RD_EVENT (default: frame end)
  writers   RD_TARGET=<texture id> [RD_GRID=16x12]: on a grid of pixels, which
            events wrote the target most (what to look at for a region)
Output: RD_OUT/inspect_<what>.log and the files named above.
"""
import os, collections, traceback
import renderdoc as rd

CAP = os.environ["RD_CAPTURE"]; OUT = os.environ["RD_OUT"]; DO = os.environ["RD_DO"]
os.makedirs(OUT, exist_ok=True)
LOG = open(os.path.join(OUT, "inspect_%s.log" % DO), "w")
def say(*a): LOG.write(" ".join(str(x) for x in a) + "\n"); LOG.flush()
def ids(var): return [int(x) for x in os.environ.get(var, "").split(",") if x]

def show(o, depth=0):
    n = o.NumChildren(); val = ""
    try:
        bt = o.type.basetype
        if bt == rd.SDBasic.Resource: val = "Res%d" % int(o.AsResourceId())
        elif bt in (rd.SDBasic.UnsignedInteger, rd.SDBasic.Enum): val = str(o.data.basic.u)
        elif bt == rd.SDBasic.SignedInteger: val = str(o.data.basic.i)
        elif bt == rd.SDBasic.Float: val = str(o.data.basic.d)
        elif bt == rd.SDBasic.Boolean: val = str(o.data.basic.b)
        elif bt == rd.SDBasic.String: val = o.data.str
    except Exception:
        val = "?"
    say("  " * depth + o.name, ":", o.type.name, val)
    if depth < 6:
        for i in range(n): show(o.GetChild(i), depth + 1)

try:
    cap = rd.OpenCaptureFile(); cap.OpenFile(CAP, "", None)
    res, ctrl = cap.OpenCapture(rd.ReplayOptions(), None); say("replay", res)
    sf = ctrl.GetStructuredFile()
    acts = []
    def walk(a):
        for x in a: acts.append(x); walk(x.children)
    walk(ctrl.GetRootActions())
    by_event = {a.eventId: a for a in acts}
    everything = {int(t.resourceId): t.resourceId for t in ctrl.GetTextures()}
    everything.update({int(b.resourceId): b.resourceId for b in ctrl.GetBuffers()})

    if DO == "usage":
        for rid in ids("RD_RESOURCES"):
            for u in ctrl.GetUsage(everything[rid]):
                a = by_event.get(u.eventId)
                say(rid, u.eventId, str(u.usage).split(".")[-1], a.GetName(sf)[:80] if a else "")
    elif DO == "calls":
        wanted = [c for c in os.environ.get("RD_CALLS", "").split(",") if c]
        seen = set()
        for a in acts:
            name = a.GetName(sf).split("(")[0]
            hit = next((w for w in wanted if w in name), None)
            if hit and name not in seen and a.events:
                seen.add(name)
                say("==", a.eventId, name)
                show(sf.chunks[a.events[-1].chunkIndex])
    elif DO == "disasm":
        target = ctrl.GetDisassemblyTargets(True)[0]
        for ev in ids("RD_EVENTS"):
            ctrl.SetFrameEvent(ev, True)
            pipe = ctrl.GetPipelineState()
            for st, tag in ((rd.ShaderStage.Vertex, "vs"), (rd.ShaderStage.Hull, "hs"), (rd.ShaderStage.Domain, "ds"),
                            (rd.ShaderStage.Geometry, "gs"), (rd.ShaderStage.Pixel, "ps"), (rd.ShaderStage.Compute, "cs")):
                refl = pipe.GetShaderReflection(st)
                if refl is None: continue
                base = os.path.join(OUT, "%d_%s" % (ev, tag))
                open(base + ".dxbc", "wb").write(bytes(refl.rawBytes))
                obj = pipe.GetComputePipelineObject() if tag == "cs" else pipe.GetGraphicsPipelineObject()
                open(base + ".txt", "w").write(ctrl.DisassembleShader(obj, refl, target))
                say(ev, tag, "shader", int(refl.resourceId), len(refl.rawBytes), "bytes")
    elif DO == "textures":
        # RD_EVENT: the texture's contents after that event (default: the
        # end of the frame).
        ctrl.SetFrameEvent(int(os.environ.get("RD_EVENT", acts[-1].eventId)), True)
        for rid in ids("RD_RESOURCES"):
            s = rd.TextureSave(); s.resourceId = everything[rid]; s.destType = rd.FileType.DDS
            s.mip = -1; s.slice.sliceIndex = -1; s.alpha = rd.AlphaMapping.Preserve
            say(rid, ctrl.SaveTexture(s, os.path.join(OUT, "%d.dds" % rid)))
    elif DO == "writers":
        ctrl.SetFrameEvent(acts[-1].eventId, True)
        rid = everything[int(os.environ["RD_TARGET"])]
        tex = next(t for t in ctrl.GetTextures() if t.resourceId == rid)
        gx, gy = (int(v) for v in os.environ.get("RD_GRID", "16x12").split("x"))
        count = collections.Counter()
        for j in range(1, gy):
            for i in range(1, gx):
                for m in ctrl.PixelHistory(rid, i * tex.width // gx, j * tex.height // gy, rd.Subresource(0, 0, 0), rd.CompType.Typeless):
                    if m.Passed(): count[m.eventId] += 1
        for ev, n in count.most_common(40):
            a = by_event.get(ev)
            say(ev, n, a.GetName(sf)[:80] if a else "")
    else:
        say("unknown RD_DO", DO)
    ctrl.Shutdown(); cap.Shutdown()
except Exception:
    say(traceback.format_exc())
os._exit(0)
