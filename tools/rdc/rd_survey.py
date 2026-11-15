import os, traceback, collections
import renderdoc as rd
CAP = os.environ["RD_CAPTURE"]; OUT = os.environ["RD_OUT"]
LOG = open(OUT + "/survey.log", "w")
def say(*a): LOG.write(" ".join(str(x) for x in a) + "\n"); LOG.flush()
try:
    cap = rd.OpenCaptureFile(); cap.OpenFile(CAP, "", None)
    res, ctrl = cap.OpenCapture(rd.ReplayOptions(), None); say("replay", res)
    sf = ctrl.GetStructuredFile()
    acts = []
    def walk(a):
        for x in a: acts.append(x); walk(x.children)
    walk(ctrl.GetRootActions())
    kinds = collections.Counter(); calls = collections.Counter()
    F = rd.ActionFlags
    leaf = [a for a in acts if not a.children]
    for a in leaf:
        f = a.flags
        k = ("Drawcall" if f & F.Drawcall else "") + ("Dispatch" if f & F.Dispatch else "") + ("Copy" if f & F.Copy else "") + ("Clear" if f & F.Clear else "") + ("Resolve" if f & F.Resolve else "") + ("Indirect" if f & F.Indirect else "") + ("Present" if f & F.Present else "") + ("PassBoundary" if f & (F.BeginPass | F.EndPass) else "")
        kinds[k or "other"] += 1
        calls[a.GetName(sf).split("(")[0]] += 1
    say("actions", len(acts), "leaves", len(leaf))
    for k, n in kinds.most_common(): say(" kind", k, n)
    for k, n in calls.most_common(40): say(" call", k, n)
    # Distinct shaders, pipelines, root signatures over draws and dispatches.
    shaders = set(); psos = set(); roots = set(); queues = collections.Counter()
    for a in leaf:
        if not (a.flags & (F.Drawcall | F.Dispatch)): continue
        ctrl.SetFrameEvent(a.eventId, False)
        d = ctrl.GetD3D12PipelineState()
        psos.add(int(d.pipelineResourceId)); roots.add(int(d.rootSignature.resourceId))
        for st in (d.vertexShader, d.hullShader, d.domainShader, d.geometryShader, d.pixelShader, d.computeShader):
            if int(st.resourceId): shaders.add(int(st.resourceId))
    say("pipelines", len(psos), "root signatures", len(roots), sorted(roots), "shaders", len(shaders))
    say("textures", len(ctrl.GetTextures()), "buffers", len(ctrl.GetBuffers()))
    ctrl.Shutdown(); cap.Shutdown()
except Exception:
    say(traceback.format_exc())
os._exit(0)
