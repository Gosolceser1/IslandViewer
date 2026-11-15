"""Why a pixel has its value: every fragment that touched it, and the
shader's own output for one event through RenderDoc's shader debugger.

  RD_CAPTURE=<file.rdc> RD_TARGET=<texture id> RD_PIXELS="x,y;x,y" RD_OUT=<dir>
  [RD_EVENT=<eventId>]  [RD_SAMPLE=0]
  qrenderdoc.exe --python tools/capture/rd_pixel.py

Writes RD_OUT/pixel.log:
  - pixel history of each pixel on RD_TARGET (sample RD_SAMPLE): event,
    primitive, passed or which test failed, shader output, value after;
  - with RD_EVENT: the pixel shader at that event run in RenderDoc's
    software debugger, and its final outputs. The debugger emulates the
    shader on the inputs RenderDoc reports; a gap between it and the GPU's
    output means an input or sampler differs from what is reported.
"""
import os, traceback
import renderdoc as rd

CAP = os.environ["RD_CAPTURE"]; OUT = os.environ["RD_OUT"]
TARGET = int(os.environ["RD_TARGET"]); EVENT = int(os.environ.get("RD_EVENT", "0"))
SAMPLE = int(os.environ.get("RD_SAMPLE", "0"))
PIXELS = [tuple(int(v) for v in p.split(",")) for p in os.environ["RD_PIXELS"].split(";") if p]
os.makedirs(OUT, exist_ok=True)
LOG = open(os.path.join(OUT, "pixel.log"), "w")
def say(*a): LOG.write(" ".join(str(x) for x in a) + "\n"); LOG.flush()
def col(v): return [round(v.col.floatValue[i], 6) for i in range(4)]

try:
    cap = rd.OpenCaptureFile(); cap.OpenFile(CAP, "", None)
    res, ctrl = cap.OpenCapture(rd.ReplayOptions(), None); say("replay", res)
    acts = []
    def walk(a):
        for x in a: acts.append(x); walk(x.children)
    walk(ctrl.GetRootActions())
    ctrl.SetFrameEvent(acts[-1].eventId, True)
    target = next(t for t in ctrl.GetTextures() if int(t.resourceId) == TARGET)
    for x, y in PIXELS:
        say("== pixel", x, y)
        for m in ctrl.PixelHistory(target.resourceId, x, y, rd.Subresource(0, 0, SAMPLE), rd.CompType.Typeless):
            if EVENT and m.eventId != EVENT: continue
            say("  event", m.eventId, "prim", m.primitiveID, "passed", m.Passed(),
                "depthFail", m.depthTestFailed, "stencilFail", m.stencilTestFailed,
                "shaderOut", col(m.shaderOut), "post", col(m.postMod), "depth", round(m.postMod.depth, 7))
    if EVENT:
        ctrl.SetFrameEvent(EVENT, True)
        for x, y in PIXELS:
            inputs = rd.DebugPixelInputs(); inputs.sample = SAMPLE
            trace = ctrl.DebugPixel(x, y, inputs)
            if trace is None or trace.debugger is None:
                say("debug", x, y, "no trace"); continue
            outputs = {}
            while True:
                states = ctrl.ContinueDebug(trace.debugger)
                if not states: break
                for st in states:
                    for ch in st.changes:
                        v = ch.after
                        if v.name.startswith("o") or "SV_" in v.name:
                            outputs[v.name] = [v.value.f32v[i] for i in range(v.columns)]
            say("debug", x, y, outputs)
            ctrl.FreeTrace(trace)
    ctrl.Shutdown(); cap.Shutdown()
except Exception:
    say(traceback.format_exc())
os._exit(0)
