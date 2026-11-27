"""Anno 1800 river pixel probe (game capture or viewer capture, same output format, so the two can be diffed).

  RD_CAPTURE=<file.rdc> RD_OUT=<dir> RD_PIXEL=x,y [RD_EVENT=<inland draw>]  qrenderdoc.exe --python rd_river_probe.py

1. Finds the inland draws (pixel shader reads cbInlandWater). Without RD_EVENT, pixel history on the last inland draw's
   target picks the inland event that last wrote RD_PIXEL.
2. At that event prints every variable of every constant block the pixel shader reads, by name (probe.log).
3. Runs the pixel shader at RD_PIXEL in RenderDoc's shader debugger and logs each texture-read instruction with its
   operand values, plus the final output.
"""
import os, re, traceback
import renderdoc as rd

CAP = os.environ["RD_CAPTURE"]; OUT = os.environ["RD_OUT"]
X, Y = (int(v) for v in os.environ["RD_PIXEL"].split(","))
EVENT = int(os.environ.get("RD_EVENT", "0"))
os.makedirs(OUT, exist_ok=True)
LOG = open(os.path.join(OUT, "probe.log"), "w")
def say(*a): LOG.write(" ".join(str(x) for x in a) + "\n"); LOG.flush()

def walk(actions):
    for a in actions:
        yield a
        yield from walk(a.children)

def value_text(v):
    if v.members:
        return "{" + ", ".join(m.name + "=" + value_text(m) for m in v.members) + "}"
    n = v.rows * v.columns
    if n == 0:
        return "?"
    vals = [v.value.f32v[i] for i in range(n)]
    if v.type in (rd.VarType.UInt, rd.VarType.SInt, rd.VarType.Bool):
        vals = [v.value.u32v[i] for i in range(n)]
    return "(" + ", ".join(("%.6g" % x) if isinstance(x, float) else str(x) for x in vals) + ")"

try:
    cap = rd.OpenCaptureFile(); cap.OpenFile(CAP, "", None)
    res, ctrl = cap.OpenCapture(rd.ReplayOptions(), None)
    inland = [EVENT] if EVENT else []
    if os.environ.get("RD_FAST") == "1" and EVENT == 0:
        # Fast path for captures with thousands of draws: pixel history on every colour render target, then only the
        # events that touched RD_PIXEL are inspected for a pixel shader reading cbInlandWater.
        checked = {}
        textures = ctrl.GetTextures()
        say("textures", len(textures))
        for tex in textures:
            if X >= tex.width or Y >= tex.height or tex.dimension != 2 or tex.arraysize != 1:
                continue
            history = ctrl.PixelHistory(tex.resourceId, X, Y, rd.Subresource(0, 0, 0), rd.CompType.Typeless)
            if history:
                say("target", str(tex.resourceId), tex.width, "x", tex.height, str(tex.format.Name()), "flags", str(tex.creationFlags), "history", len(history))
            for m in history:
                if m.eventId in checked:
                    continue
                ctrl.SetFrameEvent(m.eventId, False)
                refl = ctrl.GetPipelineState().GetShaderReflection(rd.ShaderStage.Pixel)
                hit = refl is not None and any("InlandWater" in cb.name for cb in refl.constantBlocks)
                checked[m.eventId] = hit
                if hit and m.Passed():
                    inland.append(m.eventId)
                    say("history", m.eventId, "target", str(tex.resourceId), "passed", "shader", list(m.shaderOut.col.floatValue),
                        "post", list(m.postMod.col.floatValue))
        inland = sorted(set(inland))
        say("inland events touching pixel", inland)
        if not inland:
            raise SystemExit("no inland draw touched pixel %d,%d" % (X, Y))
        EVENT = inland[-1]
    for a in ([] if inland else walk(ctrl.GetRootActions())):
        if not (a.flags & rd.ActionFlags.Drawcall):
            continue
        ctrl.SetFrameEvent(a.eventId, False)
        refl = ctrl.GetPipelineState().GetShaderReflection(rd.ShaderStage.Pixel)
        if refl is not None and any("InlandWater" in cb.name for cb in refl.constantBlocks):
            inland.append(a.eventId)
    say("inland events", inland)
    if not inland:
        raise SystemExit("no inland draw")
    if EVENT == 0:
        ctrl.SetFrameEvent(inland[-1], True)
        target = [o.resource for o in ctrl.GetPipelineState().GetOutputTargets() if o.resource != rd.ResourceId.Null()][0]
        writers = [m for m in ctrl.PixelHistory(target, X, Y, rd.Subresource(0, 0, 0), rd.CompType.Typeless)
                   if m.eventId in inland and m.Passed()]
        for m in ctrl.PixelHistory(target, X, Y, rd.Subresource(0, 0, 0), rd.CompType.Typeless):
            say("history", m.eventId, "passed" if m.Passed() else "failed", "pre", list(m.preMod.col.floatValue),
                "shader", list(m.shaderOut.col.floatValue), "post", list(m.postMod.col.floatValue))
        if not writers:
            raise SystemExit("no inland draw wrote pixel %d,%d" % (X, Y))
        EVENT = writers[-1].eventId
    say("probe event", EVENT, "pixel", X, Y)
    ctrl.SetFrameEvent(EVENT, True)
    pipe = ctrl.GetPipelineState()
    refl = pipe.GetShaderReflection(rd.ShaderStage.Pixel)
    entry = pipe.GetShaderEntryPoint(rd.ShaderStage.Pixel)
    shader = pipe.GetShader(rd.ShaderStage.Pixel)
    pobj = pipe.GetGraphicsPipelineObject()
    blocks = pipe.GetConstantBlocks(rd.ShaderStage.Pixel)
    for i, cb in enumerate(refl.constantBlocks):
        bind = blocks[i] if i < len(blocks) else None
        if bind is None:
            continue
        b = bind.descriptor
        vars_ = ctrl.GetCBufferVariableContents(pobj, shader, rd.ShaderStage.Pixel, entry, i, b.resource, b.byteOffset, b.byteSize)
        for v in vars_:
            say("cb", cb.name, v.name, value_text(v))
    for r in refl.readOnlyResources:
        say("srv", r.name, "reg", r.fixedBindNumber, "space", r.fixedBindSetOrSpace, "type", str(r.textureType))
    # Shader debugger: every texture read with its operands.
    target_dis = ctrl.GetDisassemblyTargets(True)[0]
    dis = ctrl.DisassembleShader(pobj, refl, target_dis)
    lines = {}
    for l in dis.splitlines():
        m = re.match(r"\s*(\d+):\s*(.*)", l)
        if m:
            lines[int(m.group(1))] = m.group(2).strip()
    inputs = rd.DebugPixelInputs(); inputs.sample = 0
    trace = ctrl.DebugPixel(X, Y, inputs)
    if trace is None or trace.debugger is None:
        say("no debug trace")
    else:
        for inp in trace.inputs:
            say("input", inp.name, value_text(inp))
        prev = None
        last = None
        while True:
            states = ctrl.ContinueDebug(trace.debugger)
            if not states:
                break
            for st in states:
                if prev is not None:
                    text = lines.get(prev, "?")
                    if re.search(r"\b(sample|gather|ld|resinfo)", text):
                        changes = "; ".join(c.after.name + "=" + value_text(c.after) for c in st.changes if c.after.name)
                        say("tex", prev, text, "=>", changes)
                prev = st.nextInstruction
                last = st
        if last is not None:
            for c in last.changes:
                if c.after.name:
                    say("last-change", c.after.name, value_text(c.after))
        if hasattr(ctrl, "FreeTrace"):
            ctrl.FreeTrace(trace)
    ctrl.Shutdown(); cap.Shutdown()
except BaseException:
    say(traceback.format_exc())
os._exit(0)
