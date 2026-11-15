"""Watch a game running under RenderDoc and extend each capture the user
takes into a burst, without touching the game's window.

  RD_OUT=<dir> [RD_BURST=3] [RD_MINUTES=30] qrenderdoc.exe --python tools/capture/rd_watch.py

Connects to the first RenderDoc-injected process on this machine (start the
game with `renderdoccmd capture -c <dir>/<name> <exe>` so captures land in
<dir>). Every capture the user triggers with RenderDoc's in-game key is
followed by RD_BURST more consecutive frames, triggered through the target
control connection. Logs each capture's frame number and path to
RD_OUT/watch.log and exits when the game does or after RD_MINUTES.
"""
import os, time, traceback
import renderdoc as rd

OUT = os.environ["RD_OUT"]; BURST = int(os.environ.get("RD_BURST", "3")); MINUTES = float(os.environ.get("RD_MINUTES", "30"))
os.makedirs(OUT, exist_ok=True)
LOG = open(os.path.join(OUT, "watch.log"), "a")
def say(*a): LOG.write(time.strftime("%H:%M:%S ") + " ".join(str(x) for x in a) + "\n"); LOG.flush()

try:
    deadline = time.time() + MINUTES * 60
    tc = None
    while tc is None and time.time() < deadline:
        ident = rd.EnumerateRemoteTargets("localhost", 0)
        if ident:
            tc = rd.CreateTargetControl("localhost", ident, "rd_watch", True)
            if tc is not None and not tc.Connected():
                tc = None
        if tc is None:
            time.sleep(2)
    if tc is None:
        say("no RenderDoc target appeared")
    else:
        say("connected to", tc.GetTarget(), "pid", tc.GetPID(), "api", tc.GetAPI())
        own = 0   # captures still expected from our own burst
        while tc.Connected() and time.time() < deadline:
            msg = tc.ReceiveMessage(None)
            if msg.type == rd.TargetControlMessageType.NewCapture:
                c = msg.newCapture
                say("capture frame", c.frameNumber, "bytes", c.byteSize, c.path, "(burst)" if own else "(user)")
                if own:
                    own -= 1
                else:
                    tc.TriggerCapture(BURST)
                    own = BURST
            elif msg.type == rd.TargetControlMessageType.Disconnected:
                break
            elif msg.type == rd.TargetControlMessageType.Noop:
                time.sleep(0.2)
        say("done")
        tc.Shutdown()
except Exception:
    say(traceback.format_exc())
os._exit(0)
